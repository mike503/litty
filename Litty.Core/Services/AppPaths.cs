namespace Litty.Core.Services;

public static class AppPaths
{
    public static string RootDirectory()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var path = Path.Combine(local, "litty");
        TryAdoptLegacyFolder(path,
            Path.Combine(local, "sesh"),
            Path.Combine(local, "CustomSsh"));

        Directory.CreateDirectory(path);
        return path;
    }

    public static string SessionsPath() => Path.Combine(RootDirectory(), "sessions.json");
    public static string KnownHostsPath() => Path.Combine(RootDirectory(), "known_hosts.json");
    public static string VaultPath() => Path.Combine(RootDirectory(), "vault.bin");

    public static string DefaultTransferDirectory()
    {
        var downloads = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Downloads");
        var path = Path.Combine(downloads, "litty");
        TryAdoptLegacyFolder(path,
            Path.Combine(downloads, "sesh"),
            Path.Combine(downloads, "CustomSsh"));

        Directory.CreateDirectory(path);
        return path;
    }

    private static void TryAdoptLegacyFolder(string path, params string[] legacyFolders)
    {
        if (Directory.Exists(path))
            return;

        foreach (var legacy in legacyFolders)
        {
            if (!Directory.Exists(legacy))
                continue;
            try
            {
                Directory.Move(legacy, path);
                return;
            }
            catch
            {
                // try next legacy name
            }
        }
    }
}
