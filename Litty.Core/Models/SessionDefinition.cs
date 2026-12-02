namespace Litty.Core.Models;

public sealed class SessionDefinition
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "New Session";
    public string Folder { get; set; } = "";
    public string Host { get; set; } = "";
    public int Port { get; set; } = 22;
    public string Username { get; set; } = "";
    public AuthMethod AuthMethod { get; set; } = AuthMethod.Password;
    public string? PrivateKeyPath { get; set; }
    public string? EncryptedPassword { get; set; }
    public bool SavePassword { get; set; }
    public int KeepAliveSeconds { get; set; } = 60;
    public string TerminalType { get; set; } = "xterm-256color";
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public enum AuthMethod
{
    Password = 0,
    PublicKey = 1,
}
