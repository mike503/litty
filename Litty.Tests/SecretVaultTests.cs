using System.Security.Cryptography;
using Litty.Core.Services;

namespace Litty.Tests;

public class SecretVaultTests
{
    [Fact]
    public void Create_unlock_encrypt_decrypt_and_reject_bad_password()
    {
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, "vault.bin");

        using (var vault = new SecretVault(path))
        {
            Assert.False(vault.Exists);
            vault.Create("correct horse battery");
            Assert.True(vault.Exists);
            Assert.True(vault.IsUnlocked);

            var sealedPw = vault.Encrypt("s3cret");
            Assert.Equal("s3cret", vault.Decrypt(sealedPw));
            File.WriteAllText(Path.Combine(dir.Path, "sealed.txt"), sealedPw);
            vault.Lock();
            Assert.False(vault.IsUnlocked);
        }

        var sealedFromDisk = File.ReadAllText(Path.Combine(dir.Path, "sealed.txt"));
        using (var vault = new SecretVault(path))
        {
            Assert.False(vault.Unlock("wrong"));
            Assert.False(vault.IsUnlocked);
            Assert.True(vault.Unlock("correct horse battery"));
            Assert.Equal("s3cret", vault.Decrypt(sealedFromDisk));
        }
    }

    [Fact]
    public void Encrypt_decrypt_while_locked_fail()
    {
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, "vault.bin");
        using var vault = new SecretVault(path);
        vault.Create("pw");
        var sealedPw = vault.Encrypt("x");
        vault.Lock();
        Assert.Throws<InvalidOperationException>(() => vault.Encrypt("y"));
        Assert.Throws<InvalidOperationException>(() => vault.Decrypt(sealedPw));
    }

    [Fact]
    public void Empty_master_password_rejected_on_create()
    {
        using var dir = new TempDir();
        using var vault = new SecretVault(Path.Combine(dir.Path, "vault.bin"));
        Assert.ThrowsAny<Exception>(() => vault.Create(""));
        Assert.ThrowsAny<Exception>(() => vault.Create("   "));
    }

    [Fact]
    public void Garbage_sealed_payload_fails_decrypt()
    {
        using var dir = new TempDir();
        using var vault = new SecretVault(Path.Combine(dir.Path, "vault.bin"));
        vault.Create("pw");
        Assert.ThrowsAny<CryptographicException>(() => vault.Decrypt(Convert.ToBase64String(new byte[] { 1, 2, 3 })));
        Assert.ThrowsAny<FormatException>(() => vault.Decrypt("not-base64!!!"));
    }
}
