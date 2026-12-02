using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading.Channels;
using Zmodem.Protocol;

namespace Litty.Core.Services;

public sealed class ZmodemProgressInfo
{
    public required string StatusLine { get; init; }
    public required string Message { get; init; }
    public string? FileName { get; init; }
    public long BytesTransferred { get; init; }
    public long? TotalBytes { get; init; }
    public double? Percent { get; init; }
    public double BytesPerSecond { get; init; }
    public TimeSpan Elapsed { get; init; }
    public int ErrorCount { get; init; }
    public bool IsFinal { get; init; }
    public bool Success { get; init; }
    public bool Cancelled { get; init; }
    /// <summary>When true, UI should rewrite the single progress line (SecureCRT-style).</summary>
    public bool UpdateProgressLine { get; init; }
}

/// <summary>
/// ZMODEM receive/send session. Protocol + disk I/O run on a worker thread so the UI stays responsive.
/// </summary>
public sealed class ZmodemTransferSession : IDisposable
{
    // Keep Standard/1K for lrzsz compatibility. Streaming is negotiated and falls back safely.
    private static readonly ZModemOptions ProtocolOptions = new(
        blockSize: 1024,
        maxRetries: 30,
        useCrc32: true,
        flowControl: ZModemFlowControl.Streaming,
        acknowledgementInterval: 4096,
        windowSize: 16384);

    private static readonly TimeSpan PeerIdleTimeout = TimeSpan.FromSeconds(8);

    private readonly object _gate = new();
    private readonly string _transferFolder;
    private readonly Action<byte[]> _sendToPeer;
    private readonly Action<ZmodemProgressInfo> _progress;
    private readonly ConcurrentQueue<Action> _appQueue = new();
    private readonly Channel<byte[]> _inbound = Channel.CreateUnbounded<byte[]>(
        new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });
    private readonly CancellationTokenSource _workerCts = new();
    private readonly Stopwatch _fileWatch = new();
    private readonly Stopwatch _speedWatch = new();
    private readonly Task _workerTask;

    private ZModemReceiver? _receiver;
    private ZModemSender? _sender;
    private FileStream? _file;
    private string? _currentPath;
    private string? _currentFileName;
    private long? _expectedLength;
    private long _bytesTransferred;
    private long _bytesAtSpeedSample;
    private double _bytesPerSecond;
    private byte[]? _sendBuffer;
    private bool _currentFileCommitted;
    private bool _partialNeedsCleanup;
    private bool _completed;
    private bool _disposed;
    private bool _success;
    private bool _cancelled;
    private bool _started;
    private string _finalMessage = "";
    private int _uploadIndex = -1;
    private int _errorCount;
    private int _flushCounter;
    private DateTime _lastProgressUi = DateTime.MinValue;

    public ZmodemTransferSession(
        ZmodemRole role,
        string transferFolder,
        Action<byte[]> sendToPeer,
        Action<ZmodemProgressInfo> progress,
        IReadOnlyList<string>? uploadPaths = null)
    {
        Role = role;
        _transferFolder = transferFolder;
        _sendToPeer = sendToPeer;
        _progress = progress;
        UploadPaths = uploadPaths ?? Array.Empty<string>();
        Directory.CreateDirectory(_transferFolder);
        _workerTask = Task.Run(() => WorkerLoopAsync(_workerCts.Token));
    }

    public ZmodemRole Role { get; }
    public IReadOnlyList<string> UploadPaths { get; }
    public bool IsCompleted => _completed;
    public bool Succeeded => _completed && _success;
    public bool WasCancelled => _cancelled;

    public void Start(byte[]? initialPeerBytes = null)
    {
        lock (_gate)
        {
            if (_started || _completed)
                return;
            _started = true;

            if (Role == ZmodemRole.Receive)
            {
                _receiver = new ZModemReceiver(ProtocolOptions);
                Dispatch(_receiver, new ZModemEvent.StartRequested());
            }
            else
            {
                _sender = new ZModemSender(ProtocolOptions);
                Dispatch(_sender, new ZModemEvent.StartRequested());
            }
        }

        DrainAppQueue();
        EmitBanner(ZmodemUiFormatting.StartBanner);

        if (initialPeerBytes is { Length: > 0 })
            FeedPeerBytes(initialPeerBytes);
    }

    /// <summary>Thread-safe: enqueue peer bytes for the worker (never blocks the UI).</summary>
    public void FeedPeerBytes(byte[] bytes)
    {
        if (bytes.Length == 0 || _completed || _disposed)
            return;
        _inbound.Writer.TryWrite(bytes);
    }

    /// <summary>
    /// Legacy no-op. Idle peer timeouts are handled inside the worker so they never
    /// interleave with in-flight data (that used to reset the decoder mid-transfer).
    /// </summary>
    public void TickTimeout()
    {
    }

    public void RefreshProgress()
    {
        if (_completed || _disposed || !_fileWatch.IsRunning)
            return;
        ReportProgress(force: true, final: false);
    }

    public void Cancel(string reason = "Cancelled by user.")
    {
        if (_completed || _disposed)
            return;

        _cancelled = true;
        try { _sendToPeer(ZModemCodec.EncodeCancellation()); } catch { /* ignore */ }

        lock (_gate)
        {
            if (_completed)
                return;
            if (_receiver is not null)
                Dispatch(_receiver, new ZModemEvent.CancelRequested(reason));
            else if (_sender is not null)
                Dispatch(_sender, new ZModemEvent.CancelRequested(reason));
        }

        DrainAppQueue();
        Finish(success: false, cancelled: true, message: $"Transfer cancelled.");
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        try { _inbound.Writer.TryComplete(); } catch { /* ignore */ }
        try { _workerCts.Cancel(); } catch { /* ignore */ }

        try
        {
            _workerTask.Wait(TimeSpan.FromSeconds(2));
        }
        catch
        {
            // ignore
        }

        if (!_completed)
        {
            _cancelled = true;
            CleanupPartialFiles(alsoAbortPeer: false);
        }

        CloseFile(deletePartial: false);
        _workerCts.Dispose();
    }

    private async Task WorkerLoopAsync(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested && !_completed)
            {
                using var idleCts = CancellationTokenSource.CreateLinkedTokenSource(token);
                idleCts.CancelAfter(PeerIdleTimeout);

                try
                {
                    while (await _inbound.Reader.WaitToReadAsync(idleCts.Token).ConfigureAwait(false))
                    {
                        while (_inbound.Reader.TryRead(out var chunk))
                        {
                            if (_completed)
                                return;
                            if (chunk.Length == 0)
                                continue;

                            lock (_gate)
                            {
                                if (_completed)
                                    return;
                                if (_receiver is not null)
                                    Dispatch(_receiver, new ZModemEvent.PeerBytesReceived(chunk));
                                else if (_sender is not null)
                                    Dispatch(_sender, new ZModemEvent.PeerBytesReceived(chunk));

                                SyncErrorCountFromEngine();
                            }

                            DrainAppQueue();
                        }

                        // Fresh data arrived — reset idle clock by recreating the wait CTS.
                        break;
                    }
                }
                catch (OperationCanceledException) when (!token.IsCancellationRequested)
                {
                    // Truly idle: no peer bytes for PeerIdleTimeout.
                    if (_completed || !_started)
                        continue;

                    lock (_gate)
                    {
                        if (_completed)
                            return;
                        if (_receiver is not null)
                            Dispatch(_receiver, new ZModemEvent.TimeoutElapsed());
                        else if (_sender is not null)
                            Dispatch(_sender, new ZModemEvent.TimeoutElapsed());
                        SyncErrorCountFromEngine();
                    }

                    DrainAppQueue();
                    ReportProgress(force: true, final: false);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // shutdown
        }
        catch (Exception ex)
        {
            Finish(success: false, cancelled: false, message: $"ZMODEM failed: {ex.Message}");
        }
    }

    private void SyncErrorCountFromEngine()
    {
        var retries = _receiver?.Snapshot.RetryCount ?? _sender?.Snapshot.RetryCount ?? 0;
        if (retries > _errorCount)
            _errorCount = retries;
    }

    private void Dispatch(ZModemSession engine, ZModemEvent ev)
    {
        foreach (var action in engine.Advance(ev).Actions)
            HandleAction(action);
    }

    private void HandleAction(ZModemAction action)
    {
        switch (action)
        {
            case ZModemAction.SendBytes send:
                _sendToPeer(send.Bytes);
                break;

            case ZModemAction.OfferFileHeader offer:
                _appQueue.Enqueue(() => AcceptIncomingFile(offer));
                break;

            case ZModemAction.DeliverDataBlock deliver:
                _appQueue.Enqueue(() => WriteIncomingBlock(deliver));
                break;

            case ZModemAction.FileCompleted completed:
                _appQueue.Enqueue(() => CompleteIncomingFile(completed));
                break;

            case ZModemAction.RequestFileHeader:
                _appQueue.Enqueue(ProvideNextUploadHeader);
                break;

            case ZModemAction.RequestDataBlock request:
                _appQueue.Enqueue(() => ProvideUploadBlock(request));
                break;

            case ZModemAction.Complete:
                // Ignore late Complete after we already cancelled/failed.
                if (!_completed)
                {
                    Finish(
                        success: true,
                        cancelled: false,
                        message: Role == ZmodemRole.Receive
                            ? "ZMODEM receive complete."
                            : "ZMODEM send complete.");
                }
                break;

            case ZModemAction.Fail fail:
                _errorCount++;
                if (!_completed)
                    Finish(success: false, cancelled: false, message: $"ZMODEM failed: {fail.Reason}");
                break;

            case ZModemAction.Cancel cancel:
                // Peer/protocol cancel after a committed file is teardown noise — don't undo success.
                if (_completed)
                    break;
                if (_currentFileCommitted && Role == ZmodemRole.Receive)
                {
                    Finish(success: true, cancelled: false, message: "ZMODEM receive complete.");
                    break;
                }

                _cancelled = true;
                Finish(success: false, cancelled: true, message: cancel.Reason);
                break;

            case ZModemAction.FileSkipped:
                break;
        }
    }

    private void DrainAppQueue()
    {
        while (_appQueue.TryDequeue(out var work))
        {
            lock (_gate)
                work();
        }
    }

    private void AcceptIncomingFile(ZModemAction.OfferFileHeader offer)
    {
        CloseFile(deletePartial: false);
        var safe = ZmodemUiFormatting.SanitizeFileName(offer.File.FileName);
        _currentFileName = safe;
        _currentPath = Path.Combine(_transferFolder, safe);
        _expectedLength = offer.File.FileSize > 0 ? offer.File.FileSize : null;
        _bytesTransferred = 0;
        _bytesAtSpeedSample = 0;
        _bytesPerSecond = 0;
        _currentFileCommitted = false;
        _partialNeedsCleanup = true;
        _flushCounter = 0;
        _fileWatch.Restart();
        _speedWatch.Restart();

        try
        {
            _file = new FileStream(
                _currentPath,
                FileMode.Create,
                FileAccess.ReadWrite,
                FileShare.Read,
                bufferSize: 256 * 1024,
                FileOptions.SequentialScan);
        }
        catch (Exception ex)
        {
            Finish(success: false, cancelled: false, message: $"ZMODEM failed to create file: {ex.Message}");
            return;
        }

        EmitBanner(ZmodemUiFormatting.TransferringBanner(safe));
        ReportProgress(force: true, final: false);
        if (_receiver is not null)
            Dispatch(_receiver, new ZModemEvent.FileAccepted(0));
    }

    private void WriteIncomingBlock(ZModemAction.DeliverDataBlock deliver)
    {
        if (_file is null)
        {
            _errorCount++;
            if (_receiver is not null)
                Dispatch(_receiver, new ZModemEvent.DataBlockRejected());
            return;
        }

        try
        {
            _file.Position = deliver.Offset;
            _file.Write(deliver.Payload, 0, deliver.Payload.Length);
            _flushCounter++;
            // Don't fsync every block — that froze the UI/IO path.
            if (_flushCounter % 32 == 0)
                _file.Flush(false);

            _bytesTransferred = Math.Max(_bytesTransferred, deliver.Offset + deliver.Payload.Length);
            UpdateSpeedSample();
            ReportProgress(force: false, final: false);
            if (_receiver is not null)
                Dispatch(_receiver, new ZModemEvent.DataBlockAccepted());
        }
        catch
        {
            _errorCount++;
            if (_receiver is not null)
                Dispatch(_receiver, new ZModemEvent.DataBlockRejected());
        }
    }

    private void CompleteIncomingFile(ZModemAction.FileCompleted completed)
    {
        if (_file is not null)
        {
            _file.SetLength(completed.Length);
            _file.Flush(true);
        }

        _bytesTransferred = completed.Length;
        _expectedLength = completed.Length;
        _currentFileCommitted = true;
        _partialNeedsCleanup = false;
        ReportProgress(force: true, final: false);
        CloseFile(deletePartial: false);
    }

    private void ProvideNextUploadHeader()
    {
        _uploadIndex++;
        CloseFile(deletePartial: false);
        _sendBuffer = null;

        if (_uploadIndex >= UploadPaths.Count)
        {
            if (_sender is not null)
                Dispatch(_sender, new ZModemEvent.NoMoreFiles());
            return;
        }

        var path = UploadPaths[_uploadIndex];
        var info = new FileInfo(path);
        if (!info.Exists)
        {
            if (_sender is not null)
                Dispatch(_sender, new ZModemEvent.NoMoreFiles());
            Finish(success: false, cancelled: false, message: $"ZMODEM upload missing file: {path}");
            return;
        }

        _currentPath = path;
        _currentFileName = ZmodemUiFormatting.SanitizeFileName(info.Name);
        _expectedLength = info.Length;
        _bytesTransferred = 0;
        _bytesAtSpeedSample = 0;
        _bytesPerSecond = 0;
        _currentFileCommitted = false;
        _partialNeedsCleanup = true;
        _fileWatch.Restart();
        _speedWatch.Restart();

        try
        {
            _sendBuffer = File.ReadAllBytes(path);
        }
        catch (Exception ex)
        {
            Finish(success: false, cancelled: false, message: $"ZMODEM failed to read file: {ex.Message}");
            return;
        }

        EmitBanner(ZmodemUiFormatting.TransferringBanner(_currentFileName));
        ReportProgress(force: true, final: false);
        if (_sender is not null)
        {
            Dispatch(_sender, new ZModemEvent.FileHeaderReady(
                new ZModemFileDescriptor(
                    _currentFileName,
                    (uint)Math.Min(uint.MaxValue, info.Length))));
        }
    }

    private void ProvideUploadBlock(ZModemAction.RequestDataBlock request)
    {
        if (_sendBuffer is null || _sender is null)
            return;

        var offset = (int)Math.Min(request.Offset, (uint)_sendBuffer.Length);
        var length = Math.Min(request.MaxLength, _sendBuffer.Length - offset);
        var slice = length <= 0
            ? Array.Empty<byte>()
            : _sendBuffer.AsSpan(offset, length).ToArray();

        _bytesTransferred = Math.Max(_bytesTransferred, offset + slice.Length);
        UpdateSpeedSample();
        ReportProgress(force: false, final: false);
        Dispatch(_sender, new ZModemEvent.DataBlockReady(request.Offset, slice));
    }

    private void Finish(bool success, bool cancelled, string message)
    {
        if (_completed)
            return;

        _completed = true;
        _success = success;
        _cancelled = cancelled || (_cancelled && !success);
        _finalMessage = message;

        if (!success)
            CleanupPartialFiles(alsoAbortPeer: true);

        CloseFile(deletePartial: false);
        ReportProgress(force: true, final: true);
        try { _inbound.Writer.TryComplete(); } catch { /* ignore */ }
    }

    private void CleanupPartialFiles(bool alsoAbortPeer)
    {
        if (!_partialNeedsCleanup || _currentFileCommitted)
            return;

        if (Role == ZmodemRole.Receive)
        {
            var path = _currentPath;
            CloseFile(deletePartial: false);
            TryDeleteLocal(path);
        }
        else if (Role == ZmodemRole.Send && alsoAbortPeer)
        {
            CloseFile(deletePartial: false);
            if (!string.IsNullOrWhiteSpace(_currentFileName))
                TryDeleteRemotePartial(_currentFileName);
        }
    }

    private void TryDeleteRemotePartial(string fileName)
    {
        var escaped = fileName.Replace("'", "'\\''");
        var cmd = $"\nrm -f -- '{escaped}' 2>/dev/null\n";
        try { _sendToPeer(System.Text.Encoding.UTF8.GetBytes(cmd)); } catch { /* ignore */ }
    }

    private static void TryDeleteLocal(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // ignore
        }
    }

    private void CloseFile(bool deletePartial)
    {
        var path = _currentPath;
        var shouldDelete = deletePartial && Role == ZmodemRole.Receive && _partialNeedsCleanup && !_currentFileCommitted;

        try { _file?.Dispose(); } catch { /* ignore */ }
        _file = null;
        _sendBuffer = null;

        if (shouldDelete)
            TryDeleteLocal(path);

        if (Role == ZmodemRole.Receive)
            _currentPath = null;
    }

    private void UpdateSpeedSample()
    {
        var elapsed = _speedWatch.Elapsed.TotalSeconds;
        if (elapsed < 0.2)
            return;

        var delta = _bytesTransferred - _bytesAtSpeedSample;
        _bytesPerSecond = delta / elapsed;
        _bytesAtSpeedSample = _bytesTransferred;
        _speedWatch.Restart();
    }

    private void EmitBanner(string text)
    {
        _progress(new ZmodemProgressInfo
        {
            StatusLine = text,
            Message = text,
            FileName = _currentFileName,
            BytesTransferred = _bytesTransferred,
            TotalBytes = _expectedLength,
            Percent = null,
            BytesPerSecond = _bytesPerSecond,
            Elapsed = _fileWatch.Elapsed,
            ErrorCount = _errorCount,
            IsFinal = false,
            Success = false,
            Cancelled = false,
            UpdateProgressLine = false,
        });
    }

    private void ReportProgress(bool force, bool final)
    {
        if (!force && !final)
        {
            var now = DateTime.UtcNow;
            if ((now - _lastProgressUi).TotalMilliseconds < 200)
                return;
            _lastProgressUi = now;
        }

        if (_bytesPerSecond <= 0 && _fileWatch.IsRunning && _fileWatch.Elapsed.TotalSeconds > 0.2)
            _bytesPerSecond = _bytesTransferred / Math.Max(_fileWatch.Elapsed.TotalSeconds, 0.001);

        double? percent = null;
        if (_expectedLength is > 0)
            percent = Math.Min(100.0, 100.0 * _bytesTransferred / _expectedLength.Value);

        var elapsed = _fileWatch.IsRunning || _fileWatch.ElapsedTicks > 0
            ? _fileWatch.Elapsed
            : TimeSpan.Zero;

        string statusLine;
        string message;

        if (final)
        {
            if (_success)
            {
                var name = _currentFileName ?? "file";
                message = Role == ZmodemRole.Receive
                    ? ZmodemUiFormatting.SavedMessage(name, _bytesTransferred)
                    : ZmodemUiFormatting.SentMessage(name, _bytesTransferred);
                statusLine = ZmodemUiFormatting.FormatProgressLine(
                    100, _bytesTransferred, _bytesPerSecond, elapsed, _errorCount);
            }
            else if (_cancelled)
            {
                var name = _currentFileName;
                message = string.IsNullOrWhiteSpace(name)
                    ? "ZMODEM cancelled."
                    : _partialNeedsCleanup && !_currentFileCommitted
                        ? ZmodemUiFormatting.CancelledRemovedPartial(name)
                        : $"ZMODEM cancelled ({name}).";
                statusLine = message;
            }
            else
            {
                message = string.IsNullOrWhiteSpace(_finalMessage) ? "ZMODEM failed." : _finalMessage;
                statusLine = message;
            }
        }
        else
        {
            statusLine = ZmodemUiFormatting.FormatProgressLine(
                percent ?? 0,
                _bytesTransferred,
                _bytesPerSecond,
                elapsed,
                _errorCount);
            message = statusLine;
        }

        _progress(new ZmodemProgressInfo
        {
            StatusLine = statusLine,
            Message = message,
            FileName = _currentFileName,
            BytesTransferred = _bytesTransferred,
            TotalBytes = _expectedLength,
            Percent = percent,
            BytesPerSecond = _bytesPerSecond,
            Elapsed = elapsed,
            ErrorCount = _errorCount,
            IsFinal = final,
            Success = _success,
            Cancelled = _cancelled,
            UpdateProgressLine = !final || _success,
        });
    }

}

public enum ZmodemRole
{
    Receive,
    Send,
}

public static class ZmodemDetector
{
    private static readonly byte[] ZrqinitHex = [0x2a, 0x2a, 0x18, (byte)'B', (byte)'0', (byte)'0'];
    private static readonly byte[] ZrinitHex = [0x2a, 0x2a, 0x18, (byte)'B', (byte)'0', (byte)'1'];

    public static ZmodemDetection Detect(ReadOnlySpan<byte> buffer)
    {
        if (IndexOf(buffer, ZrqinitHex) >= 0)
            return ZmodemDetection.ReceiveOffer;

        if (IndexOf(buffer, ZrinitHex) >= 0)
            return ZmodemDetection.SendOffer;

        var text = System.Text.Encoding.ASCII.GetString(buffer);
        if (text.Contains("rz waiting to receive", StringComparison.OrdinalIgnoreCase)
            || text.Contains("**B01", StringComparison.Ordinal))
            return ZmodemDetection.SendOffer;

        if (text.Contains("**B00", StringComparison.Ordinal))
            return ZmodemDetection.ReceiveOffer;

        return ZmodemDetection.None;
    }

    private static int IndexOf(ReadOnlySpan<byte> haystack, ReadOnlySpan<byte> needle)
    {
        if (needle.Length == 0 || haystack.Length < needle.Length)
            return -1;
        for (var i = 0; i <= haystack.Length - needle.Length; i++)
        {
            if (haystack.Slice(i, needle.Length).SequenceEqual(needle))
                return i;
        }
        return -1;
    }
}

public enum ZmodemDetection
{
    None,
    ReceiveOffer,
    SendOffer,
}
