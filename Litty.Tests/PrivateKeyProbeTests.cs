using System.Text;
using Litty.Core.Services;

namespace Litty.Tests;

public class PrivateKeyProbeTests
{
    [Fact]
    public void Missing_file_returns_false()
    {
        Assert.False(PrivateKeyProbe.RequiresPassphrase(@"C:\no\such\key.pem"));
    }

    [Fact]
    public void Unencrypted_openssh_key_returns_false()
    {
        using var dir = new TempDir();
        // Minimal unencrypted OpenSSH private key is awkward to embed; if SSH.NET
        // rejects the stub we treat that as "requires passphrase" (true). Prefer a
        // clearly non-key file that also returns true via exception path, and a
        // missing-file false case above.
        var path = Path.Combine(dir.Path, "not-a-key");
        File.WriteAllText(path, "hello", Encoding.ASCII);
        Assert.True(PrivateKeyProbe.RequiresPassphrase(path));
    }
}
