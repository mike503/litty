using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Litty.App.Dialogs;
using Litty.App.ViewModels;
using Litty.Core.Models;
using Litty.Core.Services;
using Microsoft.Win32;
using XtermSharp;
using XtermSharp.Options;
using XtermSharp.Rendering.Configuration;
using XtermSharp.Rendering.Themes;
using XtermSharp.Snapshots;

namespace Litty.App.Windows;

public partial class TerminalWindow : Window
{
    private static double FontSizeDip => TerminalDefaults.FontSizeDip;

    private static readonly ImageSource ConnectedIcon = LoadIcon("connected.png");
    private static readonly ImageSource DisconnectedIcon = LoadIcon("disconnected.png");

    private readonly HostKeyStore _hostKeys;
    private readonly SecretVault _vault;
    private readonly LauncherViewModel _launcher;

    private SessionDefinition? _session;
    private string? _password;
    private string? _sessionDisplayName;
    private SessionDefinition? _reconnectSession;
    private string? _reconnectPassword;
    private Terminal? _terminal;
    private SshSessionConnection? _connection;
    private CancellationTokenSource? _cts;
    private int _cols = 80;
    private int _rows = 24;
    private bool _connecting;
    private bool _sizeHooked;
    private bool _loaded;
    private bool _isFullScreen;
    private bool _userDisconnect;
    private bool _handlingDisconnect;
    private CancellationTokenSource? _reconnectCts;
    private WindowState _preFullScreenState;
    private WindowStyle _preFullScreenStyle;
    private ResizeMode _preFullScreenResize;
    private SessionDefinition? _pendingSession;
    private string? _pendingPassword;
    private ZmodemTransferSession? _zmodem;
    private DispatcherTimer? _zmodemTimer;
    private DispatcherTimer? _zmodemProgressTimer;
    private DispatcherTimer? _lockKeyTimer;
    private bool _zmodemStarting;
    private bool _zmodemProgressLineOpen;
    private bool _zmodemBlankBeforeProgress;
    private string? _lastZmodemProgressLine;
    private bool _zmodemCancelFromCtrlC;
    private readonly object _zmodemProgressCoalesce = new();
    private readonly SemaphoreSlim _zmodemUiLock = new(1, 1);
    private string? _zmodemPendingProgress;
    private bool _zmodemProgressWriteQueued;

    public TerminalWindow(
        HostKeyStore hostKeys,
        SecretVault vault,
        LauncherViewModel launcher)
    {
        InitializeComponent();
        _hostKeys = hostKeys;
        _vault = vault;
        _launcher = launcher;
        DataContext = _launcher;
        ShowInTaskbar = true;
        UpdateChrome(connected: false);
        StatusReady.Text = "Not connected";
        Activated += (_, _) => UpdateLockKeyIndicators();
        SourceInitialized += (_, _) => StartLockKeyTimer();
    }

    public bool IsSessionActive => _connection?.IsConnected == true;

    /// <summary>True when this window can take a new session without opening another window.</summary>
    public bool IsAvailableForSession => !IsSessionActive && !_connecting;

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (_loaded)
            return;
        _loaded = true;

        _terminal = new Terminal(new TerminalOptions
        {
            Columns = _cols,
            Rows = _rows,
            Scrollback = TerminalDefaults.ScrollbackLines,
            FontFamily = TerminalDefaults.FontFamily,
            FontSize = FontSizeDip,
            ScrollOnUserInput = TerminalDefaults.ScrollOnUserInput,
            ConvertEol = false,
        });

        TerminalView.Terminal = _terminal;
        TerminalView.FontFamily = new FontFamily(TerminalDefaults.FontFamily);
        TerminalView.FontSize = FontSizeDip;
        TerminalView.Padding = new Thickness(3);
        TerminalView.TerminalTheme = TerminalTheme.Default;
        SetCursorBlink(false);

        _terminal.Data += Terminal_OnData;
        _terminal.Binary += Terminal_OnBinary;
        _terminal.TitleChanged += (_, args) =>
        {
            Dispatcher.Invoke(() =>
            {
                if (!IsSessionActive || string.IsNullOrWhiteSpace(args.Title))
                    return;
                Title = $"{args.Title} - {AppVersion.ProductTitle}";
            });
        };

        UpdateSizeStatus();

        if (_pendingSession is not null)
        {
            var session = _pendingSession;
            var password = _pendingPassword;
            _pendingSession = null;
            _pendingPassword = null;
            await StartSessionAsync(session, password);
            return;
        }

        await WriteLocalBannerAsync("File → Connect or use the toolbar.");
        await HideCursorAsync();
    }

    public void ShowConnectDialog()
    {
        var dlg = new ConnectDialog(_launcher) { Owner = this };
        if (dlg.ShowDialog() != true || dlg.ChosenSession is null)
            return;

        _ = StartSessionAsync(dlg.ChosenSession, dlg.ChosenPassword);
    }

    public async Task StartSessionAsync(SessionDefinition session, string? password)
    {
        // Prefer any idle session window (including this one) before spawning another.
        if (!IsAvailableForSession)
        {
            var idle = Application.Current.Windows
                .OfType<TerminalWindow>()
                .FirstOrDefault(w => !ReferenceEquals(w, this) && w.IsAvailableForSession);

            if (idle is not null)
            {
                idle.Activate();
                await idle.StartSessionAsync(session, password);
                return;
            }

            var child = new TerminalWindow(_hostKeys, _vault, _launcher)
            {
                // No Owner — independent taskbar / Alt+Tab entry.
                ShowInTaskbar = true,
            };
            child._pendingSession = session;
            child._pendingPassword = password;
            child.Show();
            child.Activate();
            return;
        }

        if (_terminal is null)
        {
            _pendingSession = session;
            _pendingPassword = password;
            return;
        }

        CancelReconnectCountdown();
        DisposeConnection();

        _session = session;
        _password = password;
        _reconnectSession = CloneSession(session);
        _reconnectPassword = password;
        _sessionDisplayName = session.Name;
        StatusEmulation.Text = SessionStatusFormatting.FormatEmulation(session.TerminalType);
        UpdateChrome(connected: false);

        await ConnectAsync();
    }

    private async Task ConnectAsync()
    {
        if (_connecting || _terminal is null || _session is null)
            return;

        _connecting = true;
        _userDisconnect = false;
        _cts = new CancellationTokenSource();
        StatusReady.Text = "Connecting…";
        StatusCipher.Text = SessionStatusFormatting.DisconnectedCipher;
        SetCursorBlink(true);
        await ShowCursorAsync();

        try
        {
            var request = new SshConnectRequest
            {
                Session = _session,
                Password = _password,
                Columns = (uint)_cols,
                Rows = (uint)_rows,
                HostKeyPrompt = PromptHostKey,
            };

            var connection = await Task.Run(
                () => SshSessionConnection.Connect(request, _hostKeys, _cts.Token),
                _cts.Token);

            _connection = connection;
            connection.DataReceived += Connection_DataReceived;
            connection.ErrorOccurred += (_, ex) =>
            {
                var captured = connection;
                Dispatcher.InvokeAsync(async () =>
                {
                    if (!ReferenceEquals(_connection, captured))
                        return;
                    await HandleUnexpectedDisconnectAsync($"Error: {ex.Message}");
                });
            };
            connection.Closed += (_, _) =>
            {
                var captured = connection;
                Dispatcher.InvokeAsync(async () =>
                {
                    if (!ReferenceEquals(_connection, captured))
                        return;
                    await HandleUnexpectedDisconnectAsync("Connection closed by remote host.");
                });
            };

            StatusCipher.Text = connection.StatusCipher;
            StatusReady.Text = "Ready";
            UpdateChrome(connected: true);
        }
        catch (Exception ex)
        {
            // Clear before auto-reconnect countdown so StartSessionAsync sees IsAvailableForSession.
            _connecting = false;
            var retry = !_userDisconnect && _launcher.AutoReconnect && _reconnectSession is not null;
            await MarkDisconnectedAsync($"Connection failed: {ex.Message}", offerAutoReconnect: retry);
            if (!retry)
                MessageBox.Show(this, ex.Message, "Connection Failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _connecting = false;
        }
    }

    private async Task HandleUnexpectedDisconnectAsync(string message)
    {
        if (_userDisconnect || _handlingDisconnect)
            return;

        _handlingDisconnect = true;
        try
        {
            await MarkDisconnectedAsync(message, offerAutoReconnect: true);
        }
        finally
        {
            _handlingDisconnect = false;
        }
    }

    private HostKeyPromptResult PromptHostKey(string host, int port, string algorithm, string fingerprint)
    {
        return Dispatcher.Invoke(() =>
        {
            var decision = _hostKeys.Evaluate(host, port, algorithm, fingerprint);
            var message = decision == HostKeyDecision.Mismatch
                ? $"WARNING: host key for {host}:{port} does not match the saved key.\n\nAlgorithm: {algorithm}\nSHA256: {fingerprint}\n\nAccept and replace the saved key?"
                : $"Unknown host key for {host}:{port}.\n\nAlgorithm: {algorithm}\nSHA256: {fingerprint}\n\nTrust and save this host key?";

            var result = MessageBox.Show(
                this,
                message,
                "Host Key Verification",
                MessageBoxButton.YesNo,
                decision == HostKeyDecision.Mismatch ? MessageBoxImage.Warning : MessageBoxImage.Question);

            return result == MessageBoxResult.Yes
                ? HostKeyPromptResult.AcceptAndSave
                : HostKeyPromptResult.Reject;
        });
    }

    private void Connection_DataReceived(object? sender, byte[] data)
    {
        if (data.Length == 0)
            return;

        var copy = data.ToArray();

        // Hot path: keep ZMODEM off the UI thread so the window stays responsive.
        var zmodem = _zmodem;
        if (zmodem is not null)
        {
            if (zmodem.IsCompleted)
            {
                _ = Dispatcher.BeginInvoke(() => EndZmodem(preserveStatus: true));
                return;
            }

            zmodem.FeedPeerBytes(copy);
            return;
        }

        _ = Dispatcher.InvokeAsync(async () => await HandleIncomingBytesAsync(copy));
    }

    private async Task HandleIncomingBytesAsync(byte[] data)
    {
        if (_zmodem is not null)
        {
            if (_zmodem.IsCompleted)
                EndZmodem(preserveStatus: true);
            else
                _zmodem.FeedPeerBytes(data);
            return;
        }

        if (_zmodemStarting)
            return;

        var detection = ZmodemDetector.Detect(data);
        if (detection == ZmodemDetection.ReceiveOffer)
        {
            StartZmodemReceive(data);
            return;
        }

        if (detection == ZmodemDetection.SendOffer)
        {
            await StartZmodemSendAsync(data);
            return;
        }

        if (_terminal is null)
            return;
        await _terminal.WriteAsync(data);
    }

    private void Terminal_OnData(object? sender, XtermSharp.Events.TerminalDataEventArgs e)
    {
        if (_connection is null)
            return;
        _connection.Write(e.Data);
    }

    private void Terminal_OnBinary(object? sender, XtermSharp.Events.TerminalDataEventArgs e)
    {
        if (_connection is null || string.IsNullOrEmpty(e.Data))
            return;
        _connection.Write(Encoding.Latin1.GetBytes(e.Data));
    }

    private async void TerminalView_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_terminal is null)
            return;
        if (TerminalView.ActualWidth <= 1 || TerminalView.ActualHeight <= 1)
            return;

        var pad = TerminalView.Padding;
        var contentWidth = Math.Max(1, TerminalView.ActualWidth - pad.Left - pad.Right);
        var contentHeight = Math.Max(1, TerminalView.ActualHeight - pad.Top - pad.Bottom);

        var (cellWidth, cellHeight) = MeasureCellSize();
        var cols = Math.Max(20, (int)Math.Floor(contentWidth / cellWidth));
        var rows = Math.Max(5, (int)Math.Floor(contentHeight / cellHeight));
        if (cols == _cols && rows == _rows && _sizeHooked)
            return;

        _cols = cols;
        _rows = rows;
        _sizeHooked = true;
        UpdateSizeStatus();
        await _terminal.ResizeAsync(cols, rows);
        _connection?.Resize((uint)cols, (uint)rows);
    }

    private (double Width, double Height) MeasureCellSize()
    {
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var typeface = new Typeface(
            new FontFamily(TerminalDefaults.FontFamily),
            FontStyles.Normal,
            FontWeights.Normal,
            FontStretches.Normal);

        var text = new FormattedText(
            "W",
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            typeface,
            FontSizeDip,
            Brushes.White,
            dpi);

        var width = Math.Max(1.0, text.WidthIncludingTrailingWhitespace);
        var height = Math.Max(width, Math.Ceiling(FontSizeDip * 1.25));
        return (width, height);
    }

    private void UpdateSizeStatus() =>
        StatusSize.Text = SessionStatusFormatting.FormatSize(_rows, _cols);

    private void UpdateChrome(bool connected)
    {
        var name = string.IsNullOrWhiteSpace(_sessionDisplayName) ? null : _sessionDisplayName;
        if (connected && name is not null)
            Title = $"{name} - {AppVersion.ProductTitle}";
        else if (name is not null)
            Title = $"{name} - not connected - {AppVersion.ProductTitle}";
        else
            Title = $"{AppVersion.ProductTitle} - not connected";

        Icon = connected ? ConnectedIcon : DisconnectedIcon;
        DisconnectButton.IsEnabled = connected;
        MenuDisconnect.IsEnabled = connected;
    }

    private async void TerminalView_SelectionChanged(object sender, EventArgs e)
    {
        if (TerminalInputRouting.OnSelectionChanged(TerminalView.HasSelection) != TerminalInputAction.CopySelection)
            return;
        try
        {
            await TerminalView.CopySelectionAsync();
        }
        catch
        {
            // Clipboard can fail if another app locks it.
        }
    }

    private async void TerminalView_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (TerminalInputRouting.OnRightClick() == TerminalInputAction.Paste)
            await PasteFromClipboardAsync();
    }

    private async void Window_PreviewKeyDown(object sender, KeyEventArgs e) =>
        await HandlePreviewKeyAsync(e);

    private async void TerminalView_PreviewKeyDown(object sender, KeyEventArgs e) =>
        await HandlePreviewKeyAsync(e);

    private async Task HandlePreviewKeyAsync(KeyEventArgs e)
    {
        if (e.Handled)
            return;

        UpdateLockKeyIndicators();

        var action = TerminalInputRouting.OnKey(
            MapKey(e.Key),
            MapModifiers(Keyboard.Modifiers),
            new TerminalInputContext(
                ZmodemActive: _zmodem is not null,
                SessionAvailableForReconnect: IsAvailableForSession,
                HasReconnectSession: _reconnectSession is not null,
                HasSelection: TerminalView.HasSelection));

        switch (action)
        {
            case TerminalInputAction.CancelZmodem:
                e.Handled = true;
                _zmodemCancelFromCtrlC = e.Key == Key.C;
                CancelZmodem("Cancelled by user.");
                return;
            case TerminalInputAction.SendCtrlA:
                e.Handled = true;
                if (IsSessionActive)
                    _connection?.Write("\u0001");
                return;
            case TerminalInputAction.ShowConnect:
                e.Handled = true;
                ShowConnectDialog();
                return;
            case TerminalInputAction.ToggleFullScreen:
                e.Handled = true;
                ToggleFullScreen();
                return;
            case TerminalInputAction.Reconnect:
                e.Handled = true;
                await StartSessionAsync(_reconnectSession!, _reconnectPassword);
                return;
            case TerminalInputAction.Paste:
                e.Handled = true;
                await PasteFromClipboardAsync();
                return;
        }
    }

    private static TerminalKey MapKey(Key key) => key switch
    {
        Key.Escape => TerminalKey.Escape,
        Key.C => TerminalKey.C,
        Key.A => TerminalKey.A,
        // Key.Enter and Key.Return are the same value in WPF.
        Key.Enter => TerminalKey.Enter,
        Key.Insert => TerminalKey.Insert,
        _ => TerminalKey.None,
    };

    private static TerminalModifiers MapModifiers(ModifierKeys mods)
    {
        var result = TerminalModifiers.None;
        if (mods.HasFlag(ModifierKeys.Control)) result |= TerminalModifiers.Control;
        if (mods.HasFlag(ModifierKeys.Alt)) result |= TerminalModifiers.Alt;
        if (mods.HasFlag(ModifierKeys.Shift)) result |= TerminalModifiers.Shift;
        if (mods.HasFlag(ModifierKeys.Windows)) result |= TerminalModifiers.Windows;
        return result;
    }

    private async void CopyAllScrollback_Click(object sender, RoutedEventArgs e)
    {
        if (_terminal is null)
            return;

        try
        {
            var snapshot = await _terminal.GetSnapshotAsync(SnapshotScope.ActiveBuffer);
            var sb = new StringBuilder();
            foreach (var line in snapshot.ActiveBuffer.Lines)
                sb.AppendLine(line.TranslateToString(trimRight: true));

            var text = sb.ToString().TrimEnd();
            if (string.IsNullOrEmpty(text))
                return;
            Clipboard.SetText(text);
            StatusReady.Text = "Scrollback copied";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Copy Scrollback", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void Reset_Click(object sender, RoutedEventArgs e)
    {
        if (_terminal is null)
            return;

        try
        {
            await _terminal.ResetAsync();
            await _terminal.ClearAsync();

            if (IsSessionActive)
            {
                _connection?.Write("\u001bc");
                SetCursorBlink(true);
                await ShowCursorAsync();
            }
            else
            {
                SetCursorBlink(false);
                await HideCursorAsync();
                await WriteLocalBannerAsync("Terminal reset.");
            }

            StatusReady.Text = IsSessionActive ? "Ready" : "Not connected";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Reset", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void Paste_Click(object sender, RoutedEventArgs e) =>
        await PasteFromClipboardAsync();

    private async Task PasteFromClipboardAsync()
    {
        if (!IsSessionActive)
            return;
        try
        {
            await TerminalView.PasteAsync();
        }
        catch
        {
            // Ignore empty/locked clipboard.
        }
    }

    private void ConnectMenu_Click(object sender, RoutedEventArgs e) => ShowConnectDialog();

    private void TransferFolder_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new TransferFolderDialog(_launcher.TransferFolder) { Owner = this };
        if (dlg.ShowDialog() == true)
            _launcher.TransferFolder = dlg.SelectedFolder;
    }

    private void FullScreen_Click(object sender, RoutedEventArgs e) => ToggleFullScreen();

    private void ToggleFullScreen()
    {
        if (!_isFullScreen)
        {
            _preFullScreenState = WindowState;
            _preFullScreenStyle = WindowStyle;
            _preFullScreenResize = ResizeMode;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Maximized;
            _isFullScreen = true;
        }
        else
        {
            WindowStyle = _preFullScreenStyle;
            ResizeMode = _preFullScreenResize;
            WindowState = _preFullScreenState;
            _isFullScreen = false;
        }
    }

    private async void ScrollToBottom_Click(object sender, RoutedEventArgs e)
    {
        if (_terminal is not null)
            await _terminal.ScrollToBottomAsync();
    }

    private async void Disconnect_Click(object sender, RoutedEventArgs e)
    {
        _userDisconnect = true;
        CancelReconnectCountdown();
        EndZmodem();
        DisposeConnection();
        await MarkDisconnectedAsync("Disconnected.", offerAutoReconnect: false);
    }

    private async Task MarkDisconnectedAsync(string message, bool offerAutoReconnect)
    {
        EndZmodem();
        DisposeConnection();
        StatusReady.Text = "Not connected";
        StatusCipher.Text = SessionStatusFormatting.DisconnectedCipher;
        _session = null;
        _password = null;
        UpdateChrome(connected: false);
        SetCursorBlink(false);
        await HideCursorAsync();
        await WriteLocalBannerAsync(message);
        TerminalView.Focus();

        if (!ReconnectCountdown.ShouldStart(
                offerAutoReconnect,
                _launcher.AutoReconnect,
                _reconnectSession is not null,
                _userDisconnect))
        {
            return;
        }

        CancelReconnectCountdown();
        _reconnectCts = new CancellationTokenSource();
        var token = _reconnectCts.Token;

        try
        {
            await ReconnectCountdown.RunAsync(
                status =>
                {
                    StatusReady.Text = status;
                    return Task.CompletedTask;
                },
                async ct =>
                {
                    if (!_userDisconnect && _reconnectSession is not null && !_connecting)
                        await StartSessionAsync(_reconnectSession, _reconnectPassword);
                },
                token);
        }
        catch (OperationCanceledException)
        {
            if (!_userDisconnect)
                StatusReady.Text = ReconnectCountdown.IdleStatus;
        }
    }

    private void CancelReconnectCountdown()
    {
        try { _reconnectCts?.Cancel(); } catch { /* ignore */ }
        _reconnectCts?.Dispose();
        _reconnectCts = null;
    }

    private void StartZmodemReceive(byte[] initialBytes)
    {
        if (_connection is null || _zmodem is not null)
            return;

        var folder = EnsureTransferFolder();
        ResetZmodemUiState();
        var connection = _connection;
        _zmodem = new ZmodemTransferSession(
            ZmodemRole.Receive,
            folder,
            bytes => connection.Write(bytes),
            OnZmodemProgress);
        StartZmodemTimer();
        StatusReady.Text = "ZMODEM receiving…";
        _zmodem.Start(initialBytes);
    }

    private async Task StartZmodemSendAsync(byte[] initialBytes)
    {
        if (_connection is null || _zmodem is not null || _zmodemStarting)
            return;

        _zmodemStarting = true;
        try
        {
            var folder = EnsureTransferFolder();
            var dlg = new OpenFileDialog
            {
                Title = "ZMODEM upload — select file(s)",
                Multiselect = true,
                InitialDirectory = folder,
                CheckFileExists = true,
            };
            if (dlg.ShowDialog(this) != true || dlg.FileNames.Length == 0)
            {
                _connection.Write(new byte[] { 0x18, 0x18, 0x18, 0x18, 0x18, 0x18, 0x18, 0x18 });
                StatusReady.Text = "ZMODEM upload cancelled.";
                await WriteLocalBannerAsync("ZMODEM upload cancelled.");
                if (_terminal is not null)
                    await _terminal.WriteAsync(initialBytes);
                return;
            }

            ResetZmodemUiState();
            var connection = _connection;
            _zmodem = new ZmodemTransferSession(
                ZmodemRole.Send,
                folder,
                bytes => connection.Write(bytes),
                OnZmodemProgress,
                dlg.FileNames);
            StartZmodemTimer();
            StatusReady.Text = "ZMODEM sending…";
            _zmodem.Start(initialBytes);
        }
        finally
        {
            _zmodemStarting = false;
        }
    }

    private void ResetZmodemUiState()
    {
        _zmodemProgressLineOpen = false;
        _zmodemBlankBeforeProgress = false;
        _lastZmodemProgressLine = null;
        _zmodemCancelFromCtrlC = false;
        _zmodemPendingProgress = null;
        _zmodemProgressWriteQueued = false;
    }

    private void OnZmodemProgress(ZmodemProgressInfo info)
    {
        // Progress arrives from the ZMODEM worker thread.
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => OnZmodemProgress(info), DispatcherPriority.Background);
            return;
        }

        StatusReady.Text = info.IsFinal
            ? info.Message
            : info.Percent is { } p
                ? $"ZMODEM {p:0}%  {FormatStatusSpeed(info.BytesPerSecond)}"
                : $"ZMODEM {FormatStatusSize(info.BytesTransferred)}  {FormatStatusSpeed(info.BytesPerSecond)}";

        if (info.IsFinal)
        {
            _ = FinishZmodemUiAsync(info);
            return;
        }

        if (!info.UpdateProgressLine)
        {
            if (!string.Equals(_lastZmodemProgressLine, info.Message, StringComparison.Ordinal))
            {
                _lastZmodemProgressLine = info.Message;
                _ = WriteZmodemBannerAsync(info.Message);
            }

            return;
        }

        // Coalesce rapid progress updates onto one serialized writer (prevents CR races).
        lock (_zmodemProgressCoalesce)
        {
            _zmodemPendingProgress = info.StatusLine;
            if (_zmodemProgressWriteQueued)
                return;
            _zmodemProgressWriteQueued = true;
        }

        _ = DrainZmodemProgressWritesAsync();
    }

    private async Task DrainZmodemProgressWritesAsync()
    {
        try
        {
            while (true)
            {
                string? line;
                lock (_zmodemProgressCoalesce)
                {
                    line = _zmodemPendingProgress;
                    _zmodemPendingProgress = null;
                    if (line is null)
                    {
                        _zmodemProgressWriteQueued = false;
                        return;
                    }
                }

                if (!string.Equals(_lastZmodemProgressLine, line, StringComparison.Ordinal)
                    || !_zmodemProgressLineOpen)
                {
                    _lastZmodemProgressLine = line;
                    await WriteZmodemProgressLineAsync(line);
                }
            }
        }
        catch
        {
            lock (_zmodemProgressCoalesce)
                _zmodemProgressWriteQueued = false;
        }
    }

    private async Task WriteZmodemBannerAsync(string text)
    {
        if (_terminal is null)
            return;

        await _zmodemUiLock.WaitAsync();
        try
        {
            if (_zmodemProgressLineOpen)
            {
                await _terminal.WriteAsync("\r\n\u001b[0m");
                _zmodemProgressLineOpen = false;
            }

            await _terminal.WriteAsync("\u001b[33m*** " + text + "\u001b[0m\r\n");
            _zmodemBlankBeforeProgress = true;
        }
        finally
        {
            _zmodemUiLock.Release();
        }
    }

    private async Task WriteZmodemProgressLineAsync(string text)
    {
        if (_terminal is null)
            return;

        await _zmodemUiLock.WaitAsync();
        try
        {
            // \r + erase entire line is more reliable than erase-to-EOL alone.
            if (!_zmodemProgressLineOpen)
            {
                if (_zmodemBlankBeforeProgress)
                {
                    await _terminal.WriteAsync("\r\n");
                    _zmodemBlankBeforeProgress = false;
                }

                await _terminal.WriteAsync("\u001b[33m" + text + "\u001b[0m");
                _zmodemProgressLineOpen = true;
            }
            else
            {
                await _terminal.WriteAsync("\r\x1b[2K\x1b[33m" + text + "\x1b[0m");
            }
        }
        finally
        {
            _zmodemUiLock.Release();
        }
    }

    private async Task FinishZmodemUiAsync(ZmodemProgressInfo info)
    {
        await _zmodemUiLock.WaitAsync();
        try
        {
            // Drop any coalesced progress still pending.
            _zmodemPendingProgress = null;
            _zmodemProgressWriteQueued = false;

            if (_terminal is not null)
            {
                if (info.Success && !string.IsNullOrWhiteSpace(info.StatusLine))
                {
                    if (_zmodemProgressLineOpen)
                        await _terminal.WriteAsync("\r\x1b[2K\x1b[33m" + info.StatusLine + "\x1b[0m\r\n\r\n");
                    else
                        await _terminal.WriteAsync("\r\n\x1b[33m" + info.StatusLine + "\x1b[0m\r\n\r\n");
                }
                else
                {
                    // Always break off the progress line before the failure/cancel banner.
                    if (_zmodemProgressLineOpen)
                        await _terminal.WriteAsync("\r\n\x1b[0m");
                    await _terminal.WriteAsync("\x1b[33m*** " + info.Message + "\x1b[0m\r\n");
                    if (_zmodemCancelFromCtrlC)
                        await _terminal.WriteAsync("^C\r\n");
                    await _terminal.WriteAsync("\r\n");
                }
            }
        }
        finally
        {
            _zmodemUiLock.Release();
        }

        ResetZmodemUiState();
        EndZmodem(preserveStatus: true);
    }

    private void CancelZmodem(string reason)
    {
        if (_zmodem is null)
            return;
        _zmodem.Cancel(reason);
        if (_zmodem is not null && _zmodem.IsCompleted)
            EndZmodem(preserveStatus: true);
    }

    private string EnsureTransferFolder()
    {
        var folder = _launcher.TransferFolder;
        Directory.CreateDirectory(folder);
        return folder;
    }

    private void StartZmodemTimer()
    {
        _zmodemTimer?.Stop();
        _zmodemProgressTimer?.Stop();
        _zmodemTimer = null;

        // UI-only refresh. Protocol idle timeouts live in the ZMODEM worker.
        _zmodemProgressTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _zmodemProgressTimer.Tick += (_, _) =>
        {
            if (_zmodem is null)
                return;
            if (_zmodem.IsCompleted)
            {
                EndZmodem(preserveStatus: true);
                return;
            }

            _zmodem.RefreshProgress();
        };
        _zmodemProgressTimer.Start();
    }

    private void EndZmodem(bool preserveStatus = false)
    {
        _zmodemTimer?.Stop();
        _zmodemTimer = null;
        _zmodemProgressTimer?.Stop();
        _zmodemProgressTimer = null;
        _zmodem?.Dispose();
        _zmodem = null;
        _zmodemStarting = false;
        _zmodemProgressLineOpen = false;
        if (!preserveStatus
            && IsSessionActive
            && StatusReady.Text.StartsWith("ZMODEM", StringComparison.OrdinalIgnoreCase))
            StatusReady.Text = "Ready";
    }

    private static string FormatStatusSize(long bytes)
    {
        if (bytes < 1024)
            return $"{bytes} B";
        if (bytes < 1024 * 1024)
            return $"{bytes / 1024.0:0.#} KB";
        return $"{bytes / (1024.0 * 1024):0.##} MB";
    }

    private static string FormatStatusSpeed(double bytesPerSecond)
    {
        if (bytesPerSecond <= 0)
            return "—/s";
        return $"{FormatStatusSize((long)bytesPerSecond)}/s";
    }

    private void StartLockKeyTimer()
    {
        UpdateLockKeyIndicators();
        _lockKeyTimer?.Stop();
        _lockKeyTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _lockKeyTimer.Tick += (_, _) => UpdateLockKeyIndicators();
        _lockKeyTimer.Start();
    }

    private void UpdateLockKeyIndicators()
    {
        SetLockLabel(StatusCap, IsKeyToggled(0x14)); // VK_CAPITAL
        SetLockLabel(StatusNum, IsKeyToggled(0x90)); // VK_NUMLOCK
    }

    private static void SetLockLabel(System.Windows.Controls.TextBlock label, bool on)
    {
        label.Foreground = on
            ? new SolidColorBrush(Color.FromRgb(0x20, 0x20, 0x20))
            : new SolidColorBrush(Color.FromRgb(0xA0, 0xA0, 0xA0));
    }

    private static bool IsKeyToggled(int virtualKey) =>
        (GetKeyState(virtualKey) & 1) != 0;

    [DllImport("user32.dll")]
    private static extern short GetKeyState(int nVirtKey);

    private static SessionDefinition CloneSession(SessionDefinition source) => new()
    {
        Id = source.Id,
        Name = source.Name,
        Folder = source.Folder,
        Host = source.Host,
        Port = source.Port,
        Username = source.Username,
        AuthMethod = source.AuthMethod,
        PrivateKeyPath = source.PrivateKeyPath,
        EncryptedPassword = source.EncryptedPassword,
        SavePassword = source.SavePassword,
        KeepAliveSeconds = source.KeepAliveSeconds,
        TerminalType = source.TerminalType,
        UpdatedAt = source.UpdatedAt,
    };

    private void SetCursorBlink(bool enabled)
    {
        TerminalView.RenderOptions = new TerminalRenderOptions
        {
            FontFamily = TerminalDefaults.FontFamily,
            FontSize = FontSizeDip,
            CursorBlink = enabled,
            CursorStyle = TerminalCursorStyle.Block,
            DrawBoldTextInBrightColors = true,
        };
    }

    private async Task HideCursorAsync()
    {
        if (_terminal is not null)
            await _terminal.WriteAsync("\u001b[?25l");
    }

    private async Task ShowCursorAsync()
    {
        if (_terminal is not null)
            await _terminal.WriteAsync("\u001b[?25h");
    }

    private async Task WriteLocalBannerAsync(string message)
    {
        if (_terminal is null)
            return;
        await _terminal.WriteAsync($"\r\n\u001b[33m*** {message}\u001b[0m\r\n");
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        _userDisconnect = true;
        CancelReconnectCountdown();
        _lockKeyTimer?.Stop();
        EndZmodem();
        DisposeConnection();
        if (_terminal is not null)
        {
            _terminal.Data -= Terminal_OnData;
            _terminal.Binary -= Terminal_OnBinary;
            _ = _terminal.DisposeAsync().AsTask();
            _terminal = null;
        }
    }

    private void DisposeConnection()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;

        if (_connection is not null)
        {
            _connection.Dispose();
            _connection = null;
        }
    }

    private static ImageSource LoadIcon(string fileName)
    {
        var uri = new Uri($"pack://application:,,,/Assets/Icons/{fileName}", UriKind.Absolute);
        var image = new BitmapImage();
        image.BeginInit();
        image.UriSource = uri;
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.EndInit();
        image.Freeze();
        return image;
    }
}
