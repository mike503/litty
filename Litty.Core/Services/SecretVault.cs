using System.Security.Cryptography;
using System.Text;

namespace Litty.Core.Services;

/// <summary>
/// Master-password vault. Session passwords are AES-GCM sealed with a key derived via PBKDF2.
/// </summary>
public sealed class SecretVault : IDisposable
{
    private const int SaltSize = 16;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int KeySize = 32;
    private const int Iterations = 200_000;
    private const byte Version = 1;

    private readonly string _path;
    private byte[]? _key;
    private byte[]? _salt;

    public SecretVault(string? path = null)
    {
        _path = path ?? AppPaths.VaultPath();
    }

    public bool Exists => File.Exists(_path);
    public bool IsUnlocked => _key is not null;

    public void Create(string masterPassword)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(masterPassword);
        _salt = RandomNumberGenerator.GetBytes(SaltSize);
        _key = DeriveKey(masterPassword, _salt);
        PersistVerifier();
    }

    public bool Unlock(string masterPassword)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(masterPassword);
        if (!File.Exists(_path))
            return false;

        var blob = File.ReadAllBytes(_path);
        if (blob.Length < 1 + SaltSize + NonceSize + TagSize + 1)
            return false;

        var offset = 0;
        if (blob[offset++] != Version)
            return false;

        _salt = blob.AsSpan(offset, SaltSize).ToArray();
        offset += SaltSize;
        var nonce = blob.AsSpan(offset, NonceSize).ToArray();
        offset += NonceSize;
        var tag = blob.AsSpan(offset, TagSize).ToArray();
        offset += TagSize;
        var cipher = blob.AsSpan(offset).ToArray();

        var key = DeriveKey(masterPassword, _salt);
        var plain = new byte[cipher.Length];
        try
        {
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(nonce, cipher, tag, plain);
            var magic = Encoding.UTF8.GetString(plain);
            // Accept prior product magics once, then rewrite verifier as litty.
            if (magic is not ("litty.Vault.v1" or "sesh.Vault.v1" or "CustomSsh.Vault.v1" or "Litty.Vault.v1"))
            {
                CryptographicOperations.ZeroMemory(key);
                return false;
            }

            _key = key;
            if (magic != "litty.Vault.v1")
                PersistVerifier();
            return true;
        }
        catch (CryptographicException)
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(plain);
            return false;
        }
    }

    public string Encrypt(string plaintext)
    {
        EnsureUnlocked();
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var plain = Encoding.UTF8.GetBytes(plaintext);
        var cipher = new byte[plain.Length];
        var tag = new byte[TagSize];
        using var aes = new AesGcm(_key!, TagSize);
        aes.Encrypt(nonce, plain, cipher, tag);
        CryptographicOperations.ZeroMemory(plain);

        var payload = new byte[NonceSize + TagSize + cipher.Length];
        Buffer.BlockCopy(nonce, 0, payload, 0, NonceSize);
        Buffer.BlockCopy(tag, 0, payload, NonceSize, TagSize);
        Buffer.BlockCopy(cipher, 0, payload, NonceSize + TagSize, cipher.Length);
        return Convert.ToBase64String(payload);
    }

    public string Decrypt(string sealedPayload)
    {
        EnsureUnlocked();
        var payload = Convert.FromBase64String(sealedPayload);
        if (payload.Length < NonceSize + TagSize)
            throw new CryptographicException("Invalid sealed payload.");

        var nonce = payload.AsSpan(0, NonceSize);
        var tag = payload.AsSpan(NonceSize, TagSize);
        var cipher = payload.AsSpan(NonceSize + TagSize);
        var plain = new byte[cipher.Length];
        using var aes = new AesGcm(_key!, TagSize);
        aes.Decrypt(nonce, cipher, tag, plain);
        var text = Encoding.UTF8.GetString(plain);
        CryptographicOperations.ZeroMemory(plain);
        return text;
    }

    public void Lock()
    {
        if (_key is not null)
        {
            CryptographicOperations.ZeroMemory(_key);
            _key = null;
        }
    }

    public void Dispose() => Lock();

    private void PersistVerifier()
    {
        EnsureUnlocked();
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var plain = Encoding.UTF8.GetBytes("litty.Vault.v1");
        var cipher = new byte[plain.Length];
        var tag = new byte[TagSize];
        using var aes = new AesGcm(_key!, TagSize);
        aes.Encrypt(nonce, plain, cipher, tag);

        var blob = new byte[1 + SaltSize + NonceSize + TagSize + cipher.Length];
        var offset = 0;
        blob[offset++] = Version;
        Buffer.BlockCopy(_salt!, 0, blob, offset, SaltSize);
        offset += SaltSize;
        Buffer.BlockCopy(nonce, 0, blob, offset, NonceSize);
        offset += NonceSize;
        Buffer.BlockCopy(tag, 0, blob, offset, TagSize);
        offset += TagSize;
        Buffer.BlockCopy(cipher, 0, blob, offset, cipher.Length);

        var dir = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllBytes(_path, blob);
    }

    private void EnsureUnlocked()
    {
        if (_key is null)
            throw new InvalidOperationException("Vault is locked.");
    }

    private static byte[] DeriveKey(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password),
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            KeySize);
}
