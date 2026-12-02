using System.Collections.Concurrent;
using Litty.Core.Services;
using Zmodem.Protocol;

namespace Litty.Tests;

public class ZmodemTransferSessionTests
{
    [Fact]
    public async Task Receive_writes_file_successfully()
    {
        using var dir = new TempDir();
        var payload = Enumerable.Range(0, 20_000).Select(i => (byte)(i * 17)).ToArray();
        var toSender = new ConcurrentQueue<byte[]>();
        var progress = new ConcurrentQueue<ZmodemProgressInfo>();

        using var session = new ZmodemTransferSession(
            ZmodemRole.Receive,
            dir.Path,
            bytes => toSender.Enqueue((byte[])bytes.Clone()),
            info => progress.Enqueue(info));

        session.Start();

        var sender = new ZModemSender(new ZModemOptions(useCrc32: true));
        var fileIndex = -1;
        var senderDone = false;

        void HandleSender(ZModemEvent ev)
        {
            foreach (var action in sender.Advance(ev).Actions)
            {
                switch (action)
                {
                    case ZModemAction.SendBytes send:
                        session.FeedPeerBytes(send.Bytes);
                        break;
                    case ZModemAction.RequestFileHeader:
                        fileIndex++;
                        HandleSender(fileIndex == 0
                            ? new ZModemEvent.FileHeaderReady(
                                new ZModemFileDescriptor("demo.bin", (uint)payload.Length))
                            : new ZModemEvent.NoMoreFiles());
                        break;
                    case ZModemAction.RequestDataBlock req:
                    {
                        var offset = (int)Math.Min(req.Offset, (uint)payload.Length);
                        var len = Math.Min(req.MaxLength, payload.Length - offset);
                        var slice = len <= 0 ? Array.Empty<byte>() : payload.AsSpan(offset, len).ToArray();
                        HandleSender(new ZModemEvent.DataBlockReady(req.Offset, slice));
                        break;
                    }
                    case ZModemAction.Complete:
                    case ZModemAction.Cancel:
                    case ZModemAction.Fail:
                        senderDone = true;
                        break;
                }
            }
        }

        HandleSender(new ZModemEvent.StartRequested());

        var steps = 0;
        while ((!senderDone || !session.IsCompleted) && steps++ < 100_000)
        {
            var progressed = false;
            while (toSender.TryDequeue(out var chunk))
            {
                HandleSender(new ZModemEvent.PeerBytesReceived(chunk));
                progressed = true;
            }

            if (!progressed)
                await Task.Delay(1);
        }

        Assert.True(session.Succeeded);
        var outPath = Path.Combine(dir.Path, "demo.bin");
        Assert.True(File.Exists(outPath));
        Assert.Equal(payload, await File.ReadAllBytesAsync(outPath));
        Assert.Contains(progress, p => p.Message.Contains("Starting zmodem", StringComparison.Ordinal));
        Assert.Contains(progress, p => p.Message.Contains("Transferring demo.bin", StringComparison.Ordinal));
        Assert.Contains(progress, p => p.UpdateProgressLine);
    }

    [Fact]
    public async Task Cancel_during_receive_removes_partial_file()
    {
        using var dir = new TempDir();
        var payload = Enumerable.Range(0, 200_000).Select(i => (byte)i).ToArray();
        var toSender = new ConcurrentQueue<byte[]>();
        var progress = new ConcurrentQueue<ZmodemProgressInfo>();

        using var session = new ZmodemTransferSession(
            ZmodemRole.Receive,
            dir.Path,
            bytes => toSender.Enqueue((byte[])bytes.Clone()),
            info => progress.Enqueue(info));

        session.Start();

        var sender = new ZModemSender(new ZModemOptions(useCrc32: true));
        var fileIndex = -1;
        var offered = false;
        var bytesSent = 0;
        const int maxPartialBytes = 8_192; // keep receive incomplete so Cancel can delete it

        void HandleSender(ZModemEvent ev)
        {
            foreach (var action in sender.Advance(ev).Actions)
            {
                switch (action)
                {
                    case ZModemAction.SendBytes send:
                        session.FeedPeerBytes(send.Bytes);
                        break;
                    case ZModemAction.RequestFileHeader:
                        fileIndex++;
                        if (fileIndex == 0)
                        {
                            offered = true;
                            HandleSender(new ZModemEvent.FileHeaderReady(
                                new ZModemFileDescriptor("big.bin", (uint)payload.Length)));
                        }
                        else
                        {
                            HandleSender(new ZModemEvent.NoMoreFiles());
                        }
                        break;
                    case ZModemAction.RequestDataBlock req:
                    {
                        var offset = (int)Math.Min(req.Offset, (uint)payload.Length);
                        var remainingBudget = Math.Max(0, maxPartialBytes - bytesSent);
                        var len = Math.Min(Math.Min(req.MaxLength, 512), Math.Min(payload.Length - offset, remainingBudget));
                        var slice = len <= 0 ? Array.Empty<byte>() : payload.AsSpan(offset, len).ToArray();
                        bytesSent += slice.Length;
                        HandleSender(new ZModemEvent.DataBlockReady(req.Offset, slice));
                        break;
                    }
                }
            }
        }

        HandleSender(new ZModemEvent.StartRequested());

        var partialPath = Path.Combine(dir.Path, "big.bin");
        var waitDeadline = DateTime.UtcNow.AddSeconds(5);
        while ((!offered || !File.Exists(partialPath)) && DateTime.UtcNow < waitDeadline)
        {
            while (toSender.TryDequeue(out var chunk))
                HandleSender(new ZModemEvent.PeerBytesReceived(chunk));
            await Task.Delay(1);
        }

        Assert.True(File.Exists(partialPath), "expected a partial download before cancel");
        Assert.False(session.IsCompleted, "transfer must still be in progress before cancel");

        session.Cancel("test cancel");
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!session.IsCompleted && DateTime.UtcNow < deadline)
            await Task.Delay(20);

        Assert.True(session.WasCancelled);
        Assert.False(File.Exists(partialPath), "partial download should be deleted on cancel");
        Assert.Contains(progress, p => p.IsFinal && p.Cancelled);
        Assert.Contains(progress, p => p.Message.Contains("removed partial", StringComparison.Ordinal));
    }
}
