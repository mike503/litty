using System.Diagnostics;
using Litty.Core.Models;
using Litty.Core.Services;
using Renci.SshNet;

namespace Litty.Tests;

public class SshAuthMethodsTests
{
    [Fact]
    public void Password_auth_builds_password_method()
    {
        var session = new SessionDefinition
        {
            Username = "alice",
            AuthMethod = AuthMethod.Password,
        };

        var methods = SshAuthMethods.Build(session, "s3cret");
        var method = Assert.IsType<PasswordAuthenticationMethod>(Assert.Single(methods));
        Assert.Equal("alice", method.Username);
    }

    [Fact]
    public void Password_auth_without_password_fails()
    {
        var session = new SessionDefinition { AuthMethod = AuthMethod.Password, Username = "alice" };
        var ex = Assert.Throws<InvalidOperationException>(() => SshAuthMethods.Build(session, null));
        Assert.Contains("Password is required", ex.Message);
        Assert.Throws<InvalidOperationException>(() => SshAuthMethods.Build(session, ""));
    }

    [Fact]
    public void Public_key_missing_path_fails()
    {
        var session = new SessionDefinition
        {
            AuthMethod = AuthMethod.PublicKey,
            Username = "alice",
            PrivateKeyPath = null,
        };
        var ex = Assert.Throws<InvalidOperationException>(() => SshAuthMethods.Build(session, null));
        Assert.Contains("Private key file was not found", ex.Message);
    }

    [Fact]
    public void Public_key_missing_file_fails()
    {
        using var dir = new TempDir();
        var session = new SessionDefinition
        {
            AuthMethod = AuthMethod.PublicKey,
            Username = "alice",
            PrivateKeyPath = Path.Combine(dir.Path, "no-such-key"),
        };
        Assert.Throws<InvalidOperationException>(() => SshAuthMethods.Build(session, null));
    }

    [Fact]
    public void Public_key_unencrypted_builds_private_key_method()
    {
        using var dir = new TempDir();
        var keyPath = Path.Combine(dir.Path, "id_ed25519");
        GenerateUnencryptedOpenSshKey(keyPath);

        var session = new SessionDefinition
        {
            AuthMethod = AuthMethod.PublicKey,
            Username = "alice",
            PrivateKeyPath = keyPath,
        };

        var methods = SshAuthMethods.Build(session, null);
        Assert.IsType<PrivateKeyAuthenticationMethod>(Assert.Single(methods));
    }

    internal static void GenerateUnencryptedOpenSshKey(string path)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "ssh-keygen",
            Arguments = $"-t ed25519 -f \"{path}\" -N \"\" -q",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("ssh-keygen failed to start");
        proc.WaitForExit(15_000);
        if (proc.ExitCode != 0 || !File.Exists(path))
            throw new InvalidOperationException($"ssh-keygen failed: {proc.StandardError.ReadToEnd()}");
    }
}
