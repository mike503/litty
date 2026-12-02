using System.Text.Json;
using System.Text.Json.Serialization;
using Litty.Core.Models;

namespace Litty.Core.Services;

public sealed class SessionStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _path;
    private readonly object _gate = new();
    private List<SessionDefinition> _sessions = [];

    public SessionStore(string? path = null)
    {
        _path = path ?? AppPaths.SessionsPath();
        Reload();
    }

    public IReadOnlyList<SessionDefinition> Sessions
    {
        get
        {
            lock (_gate)
                return _sessions.Select(Clone).ToList();
        }
    }

    public void Reload()
    {
        lock (_gate)
        {
            if (!File.Exists(_path))
            {
                _sessions = [];
                return;
            }

            var json = File.ReadAllText(_path);
            _sessions = JsonSerializer.Deserialize<List<SessionDefinition>>(json, JsonOptions) ?? [];
        }
    }

    public SessionDefinition? Get(Guid id)
    {
        lock (_gate)
            return _sessions.FirstOrDefault(s => s.Id == id) is { } found ? Clone(found) : null;
    }

    public void Upsert(SessionDefinition session)
    {
        ArgumentNullException.ThrowIfNull(session);
        session.UpdatedAt = DateTimeOffset.UtcNow;

        lock (_gate)
        {
            var index = _sessions.FindIndex(s => s.Id == session.Id);
            if (index >= 0)
                _sessions[index] = Clone(session);
            else
                _sessions.Add(Clone(session));

            PersistUnlocked();
        }
    }

    public bool Delete(Guid id)
    {
        lock (_gate)
        {
            var removed = _sessions.RemoveAll(s => s.Id == id) > 0;
            if (removed)
                PersistUnlocked();
            return removed;
        }
    }

    private void PersistUnlocked()
    {
        var json = JsonSerializer.Serialize(_sessions.OrderBy(s => s.Folder).ThenBy(s => s.Name), JsonOptions);
        var dir = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(_path, json);
    }

    private static SessionDefinition Clone(SessionDefinition source) => new()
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
}
