using System.Text.Json;

namespace Litty.Core.Services;

public sealed class AppSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly string _path;
    private AppSettings _settings;

    public AppSettingsStore(string? path = null)
    {
        _path = path ?? Path.Combine(AppPaths.RootDirectory(), "settings.json");
        _settings = Load();
    }

    public bool ShowConnectOnStartup
    {
        get => _settings.ShowConnectOnStartup;
        set
        {
            _settings.ShowConnectOnStartup = value;
            Save();
        }
    }

    public bool AutoReconnect
    {
        get => _settings.AutoReconnect;
        set
        {
            _settings.AutoReconnect = value;
            Save();
        }
    }

    /// <summary>Shared folder for ZMODEM downloads and the default upload browse location.</summary>
    public string TransferFolder
    {
        get => string.IsNullOrWhiteSpace(_settings.TransferFolder)
            ? AppPaths.DefaultTransferDirectory()
            : _settings.TransferFolder;
        set
        {
            var normalized = string.IsNullOrWhiteSpace(value)
                ? AppPaths.DefaultTransferDirectory()
                : value.Trim();
            if (string.Equals(_settings.TransferFolder, normalized, StringComparison.OrdinalIgnoreCase))
                return;
            _settings.TransferFolder = normalized;
            Save();
        }
    }

    private AppSettings Load()
    {
        try
        {
            if (!File.Exists(_path))
                return new AppSettings();
            var json = File.ReadAllText(_path);
            return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    private void Save()
    {
        var dir = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(_path, JsonSerializer.Serialize(_settings, JsonOptions));
    }

    private sealed class AppSettings
    {
        public bool ShowConnectOnStartup { get; set; } = true;
        public bool AutoReconnect { get; set; }
        public string? TransferFolder { get; set; }
    }
}
