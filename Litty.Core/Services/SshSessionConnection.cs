using System.Text;
using Litty.Core.Models;
using Renci.SshNet;
using Renci.SshNet.Common;

namespace Litty.Core.Services;

public sealed class SshConnectRequest
{
    public required SessionDefinition Session { get; init; }
    public string? Password { get; init; }
    public uint Columns { get; init; } = 80;
    public uint Rows { get; init; } = 24;
    public Func<string, int, string, string, HostKeyPromptResult>? HostKeyPrompt { get; init; }
}

public enum HostKeyPromptResult
{
    Reject,
    AcceptOnce,
    AcceptAndSave,
}

public sealed class SshSessionConnection : IDisposable
{
    private readonly SshClient _client;
    private readonly ShellStream _shell;
    private readonly object _writeGate = new();
    private bool _disposed;

    private SshSessionConnection(SshClient client, ShellStream shell, string encryption)
    {
        _client = client;
        _shell = shell;
        Encryption = encryption;
        Protocol = "ssh2";
    }

    public string Protocol { get; }
    public string Encryption { get; }
    public string StatusCipher => $"{Protocol}: {Encryption}";
    public bool IsConnected => !_disposed && _client.IsConnected;

    public event EventHandler<byte[]>? DataReceived;
    public event EventHandler<Exception>? ErrorOccurred;
    public event EventHandler? Closed;

    public static SshSessionConnection Connect(
        SshConnectRequest request,
        HostKeyStore hostKeys,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(hostKeys);

        var session = request.Session;
        var authMethods = BuildAuthMethods(session, request.Password);
        var connectionInfo = new ConnectionInfo(session.Host, session.Port, session.Username, authMethods)
        {
            Timeout = TimeSpan.FromSeconds(20),
            Encoding = Encoding.UTF8,
        };

        var client = new SshClient(connectionInfo);
        var keepAlive = Math.Max(0, session.KeepAliveSeconds);
        client.KeepAliveInterval = keepAlive > 0
            ? TimeSpan.FromSeconds(keepAlive)
            : TimeSpan.FromMilliseconds(-1);

        client.HostKeyReceived += (_, e) =>
        {
            var fingerprint = e.FingerPrintSHA256;
            var decision = hostKeys.Evaluate(session.Host, session.Port, e.HostKeyName, fingerprint);
            switch (decision)
            {
                case HostKeyDecision.Trusted:
                    e.CanTrust = true;
                    break;
                case HostKeyDecision.Mismatch:
                {
                    var prompt = request.HostKeyPrompt?.Invoke(
                        session.Host,
                        session.Port,
                        e.HostKeyName,
                        fingerprint) ?? HostKeyPromptResult.Reject;
                    e.CanTrust = prompt is HostKeyPromptResult.AcceptOnce or HostKeyPromptResult.AcceptAndSave;
                    if (prompt == HostKeyPromptResult.AcceptAndSave)
                        hostKeys.Trust(session.Host, session.Port, e.HostKeyName, fingerprint);
                    break;
                }
                default:
                {
                    var prompt = request.HostKeyPrompt?.Invoke(
                        session.Host,
                        session.Port,
                        e.HostKeyName,
                        fingerprint) ?? HostKeyPromptResult.AcceptAndSave;
                    e.CanTrust = prompt is HostKeyPromptResult.AcceptOnce or HostKeyPromptResult.AcceptAndSave;
                    if (prompt == HostKeyPromptResult.AcceptAndSave)
                        hostKeys.Trust(session.Host, session.Port, e.HostKeyName, fingerprint);
                    break;
                }
            }
        };

        cancellationToken.ThrowIfCancellationRequested();
        client.Connect();

        var term = string.IsNullOrWhiteSpace(session.TerminalType) ? "xterm-256color" : session.TerminalType;
        var shell = client.CreateShellStream(
            term,
            request.Columns,
            request.Rows,
            request.Columns * 8,
            request.Rows * 16,
            1024 * 64);

        var encryption = string.IsNullOrWhiteSpace(client.ConnectionInfo.CurrentClientEncryption)
            ? "unknown"
            : client.ConnectionInfo.CurrentClientEncryption;

        var connection = new SshSessionConnection(client, shell, encryption);
        connection.AttachShellEvents();
        return connection;
    }

    public void Write(string data)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (string.IsNullOrEmpty(data))
            return;
        lock (_writeGate)
        {
            _shell.Write(data);
            _shell.Flush();
        }
    }

    public void Write(ReadOnlySpan<byte> data)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (data.IsEmpty)
            return;
        lock (_writeGate)
        {
            _shell.Write(data);
            _shell.Flush();
        }
    }

    public void Resize(uint columns, uint rows)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (columns == 0 || rows == 0)
            return;
        _shell.ChangeWindowSize(columns, rows, columns * 8, rows * 16);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        try { _shell.Dispose(); } catch { /* ignore */ }
        try
        {
            if (_client.IsConnected)
                _client.Disconnect();
        }
        catch { /* ignore */ }
        try { _client.Dispose(); } catch { /* ignore */ }
    }

    private void AttachShellEvents()
    {
        _shell.DataReceived += (_, e) =>
        {
            if (e.Data is { Length: > 0 })
                DataReceived?.Invoke(this, e.Data);
        };
        _shell.ErrorOccurred += (_, e) => ErrorOccurred?.Invoke(this, e.Exception ?? new Exception("Shell error."));
        _shell.Closed += (_, _) => Closed?.Invoke(this, EventArgs.Empty);

        // TCP/session aborts (e.g. remote kill -9) often surface here as well as on the shell.
        _client.ErrorOccurred += (_, e) =>
            ErrorOccurred?.Invoke(this, e.Exception ?? new Exception("SSH connection error."));
    }

    private static AuthenticationMethod[] BuildAuthMethods(SessionDefinition session, string? password)
    {
        if (session.AuthMethod == AuthMethod.PublicKey)
        {
            if (string.IsNullOrWhiteSpace(session.PrivateKeyPath) || !File.Exists(session.PrivateKeyPath))
                throw new InvalidOperationException("Private key file was not found.");

            PrivateKeyFile keyFile = string.IsNullOrEmpty(password)
                ? new PrivateKeyFile(session.PrivateKeyPath)
                : new PrivateKeyFile(session.PrivateKeyPath, password);

            return [new PrivateKeyAuthenticationMethod(session.Username, keyFile)];
        }

        if (string.IsNullOrEmpty(password))
            throw new InvalidOperationException("Password is required.");

        return [new PasswordAuthenticationMethod(session.Username, password)];
    }
}
