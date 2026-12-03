using Litty.Core.Services;

namespace Litty.Tests;

public class AppSettingsStoreTests
{
    [Fact]
    public void Defaults_and_persistence_round_trip()
    {
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, "settings.json");
        var store = new AppSettingsStore(path);

        Assert.True(store.ShowConnectOnStartup);
        Assert.False(store.AutoReconnect);
        Assert.False(string.IsNullOrWhiteSpace(store.TransferFolder));

        store.ShowConnectOnStartup = false;
        store.AutoReconnect = true;
        store.TransferFolder = Path.Combine(dir.Path, "xfers");

        var reloaded = new AppSettingsStore(path);
        Assert.False(reloaded.ShowConnectOnStartup);
        Assert.True(reloaded.AutoReconnect);
        Assert.Equal(Path.Combine(dir.Path, "xfers"), reloaded.TransferFolder);
    }

    [Fact]
    public void Empty_transfer_folder_falls_back_to_default()
    {
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, "settings.json");
        var store = new AppSettingsStore(path);
        store.TransferFolder = "   ";
        Assert.Equal(AppPaths.DefaultTransferDirectory(), store.TransferFolder);
    }

    [Fact]
    public void Corrupt_settings_file_falls_back_to_defaults()
    {
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, "settings.json");
        File.WriteAllText(path, "{ not json");
        var store = new AppSettingsStore(path);
        Assert.True(store.ShowConnectOnStartup);
        Assert.False(store.AutoReconnect);
    }

    [Fact]
    public void Show_connect_on_startup_can_be_disabled()
    {
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, "settings.json");
        var store = new AppSettingsStore(path);
        Assert.True(store.ShowConnectOnStartup);
        store.ShowConnectOnStartup = false;
        Assert.False(new AppSettingsStore(path).ShowConnectOnStartup);
    }
}
