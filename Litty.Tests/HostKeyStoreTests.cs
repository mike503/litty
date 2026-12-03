using Litty.Core.Services;

namespace Litty.Tests;

public class HostKeyStoreTests
{
    [Fact]
    public void Evaluate_unknown_then_trust_then_mismatch()
    {
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, "known_hosts.json");
        var store = new HostKeyStore(path);

        Assert.Equal(HostKeyDecision.Unknown, store.Evaluate("h", 22, "ssh-ed25519", "AAA"));
        store.Trust("h", 22, "ssh-ed25519", "AAA");
        Assert.Equal(HostKeyDecision.Trusted, store.Evaluate("h", 22, "ssh-ed25519", "AAA"));
        Assert.Equal(HostKeyDecision.Mismatch, store.Evaluate("h", 22, "ssh-ed25519", "BBB"));

        var reloaded = new HostKeyStore(path);
        Assert.Equal(HostKeyDecision.Trusted, reloaded.Evaluate("h", 22, "ssh-ed25519", "AAA"));
    }

    [Fact]
    public void Algorithm_change_is_mismatch()
    {
        using var dir = new TempDir();
        var store = new HostKeyStore(Path.Combine(dir.Path, "known_hosts.json"));
        store.Trust("h", 22, "ssh-ed25519", "AAA");
        Assert.Equal(HostKeyDecision.Mismatch, store.Evaluate("h", 22, "ssh-rsa", "AAA"));
    }

    [Fact]
    public void Trust_overwrites_previous_fingerprint()
    {
        using var dir = new TempDir();
        var store = new HostKeyStore(Path.Combine(dir.Path, "known_hosts.json"));
        store.Trust("h", 22, "ssh-ed25519", "OLD");
        store.Trust("h", 22, "ssh-ed25519", "NEW");
        Assert.Equal(HostKeyDecision.Trusted, store.Evaluate("h", 22, "ssh-ed25519", "NEW"));
        Assert.Equal(HostKeyDecision.Mismatch, store.Evaluate("h", 22, "ssh-ed25519", "OLD"));
    }
}
