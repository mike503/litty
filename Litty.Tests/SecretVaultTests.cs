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
}
