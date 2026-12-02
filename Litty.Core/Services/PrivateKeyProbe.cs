using Renci.SshNet;

namespace Litty.Core.Services;

public static class PrivateKeyProbe
{
    /// <summary>
    /// Returns true when the key file appears to require a passphrase.
    /// </summary>
    public static bool RequiresPassphrase(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return false;

        try
        {
            // SSH.NET throws when the key is encrypted and no passphrase is supplied.
            using var _ = new PrivateKeyFile(path);
            return false;
        }
        catch (Exception)
        {
            return true;
        }
    }
}
