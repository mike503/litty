using System.Text.Json;

namespace Litty.Core.Services;

public sealed class HostKeyStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly string _path;
    private readonly object _gate = new();
    private Dictionary<string, HostKeyRecord> _entries = new(StringComparer.OrdinalIgnoreCase);

    public HostKeyStore(string? path = null)
    {
        _path = path ?? AppPaths.KnownHostsPath();
        Reload();
    }

    public void Reload()
    {
        lock (_gate)
        {
            if (!File.Exists(_path))
            {
                _entries = new(StringComparer.OrdinalIgnoreCase);
                return;
            }

            var json = File.ReadAllText(_path);
            var list = JsonSerializer.Deserialize<List<HostKeyRecord>>(json, JsonOptions) ?? [];
            _entries = list.ToDictionary(e => Key(e.Host, e.Port), e => e, StringComparer.OrdinalIgnoreCase);
        }
    }

    public HostKeyDecision Evaluate(string host, int port, string algorithm, string sha256Fingerprint)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(Key(host, port), out var existing))
                return HostKeyDecision.Unknown;

            if (string.Equals(existing.Algorithm, algorithm, StringComparison.OrdinalIgnoreCase)
                && string.Equals(existing.Sha256Fingerprint, sha256Fingerprint, StringComparison.Ordinal))
                return HostKeyDecision.Trusted;

            return HostKeyDecision.Mismatch;
        }
    }

    public void Trust(string host, int port, string algorithm, string sha256Fingerprint)
    {
        lock (_gate)
        {
            _entries[Key(host, port)] = new HostKeyRecord
            {
                Host = host,
                Port = port,
                Algorithm = algorithm,
                Sha256Fingerprint = sha256Fingerprint,
                TrustedAt = DateTimeOffset.UtcNow,
            };
            PersistUnlocked();
        }
    }

    private void PersistUnlocked()
    {
        var json = JsonSerializer.Serialize(_entries.Values.OrderBy(e => e.Host).ThenBy(e => e.Port), JsonOptions);
        var dir = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(_path, json);
    }

    private static string Key(string host, int port) => $"{host}:{port}";
}

public enum HostKeyDecision
{
    Unknown,
    Trusted,
    Mismatch,
}

public sealed class HostKeyRecord
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 22;
    public string Algorithm { get; set; } = "";
    public string Sha256Fingerprint { get; set; } = "";
    public DateTimeOffset TrustedAt { get; set; }
}
