using Litty.Core.Services;

namespace Litty.Tests;

public class SessionEditorValidationTests
{
    private static SessionEditorInput Valid(Action<SessionEditorInputBuilder>? tweak = null)
    {
        var b = new SessionEditorInputBuilder();
        tweak?.Invoke(b);
        return b.Build();
    }

    [Fact]
    public void Accepts_valid_password_session()
    {
        var result = SessionEditorValidation.Validate(Valid());
        Assert.True(result.Ok);
        Assert.Equal(22, result.Port);
        Assert.Equal(60, result.KeepAliveSeconds);
    }

    [Fact]
    public void Rejects_missing_name_host_user()
    {
        Assert.Equal("Name is required.", SessionEditorValidation.Validate(Valid(b => b.Name = "  ")).Error);
        Assert.Equal("Host is required.", SessionEditorValidation.Validate(Valid(b => b.Host = "")).Error);
        Assert.Equal("Username is required.", SessionEditorValidation.Validate(Valid(b => b.Username = "")).Error);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("65536")]
    [InlineData("nope")]
    public void Rejects_bad_ports(string port)
    {
        var result = SessionEditorValidation.Validate(Valid(b => b.PortText = port));
        Assert.False(result.Ok);
        Assert.Equal("Port must be 1-65535.", result.Error);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("x")]
    public void Rejects_bad_keepalive(string keepAlive)
    {
        var result = SessionEditorValidation.Validate(Valid(b => b.KeepAliveText = keepAlive));
        Assert.False(result.Ok);
        Assert.Equal("Keepalive must be 0 or greater.", result.Error);
    }

    [Fact]
    public void Accepts_zero_keepalive_disabled()
    {
        var result = SessionEditorValidation.Validate(Valid(b => b.KeepAliveText = "0"));
        Assert.True(result.Ok);
        Assert.Equal(0, result.KeepAliveSeconds);
    }

    [Fact]
    public void Public_key_requires_path()
    {
        var result = SessionEditorValidation.Validate(Valid(b =>
        {
            b.UsePublicKey = true;
            b.PrivateKeyPath = " ";
        }));
        Assert.False(result.Ok);
        Assert.Equal("Private key path is required.", result.Error);
    }

    [Fact]
    public void Public_key_with_path_passes()
    {
        var result = SessionEditorValidation.Validate(Valid(b =>
        {
            b.UsePublicKey = true;
            b.PrivateKeyPath = @"C:\keys\id_ed25519";
        }));
        Assert.True(result.Ok);
    }

    private sealed class SessionEditorInputBuilder
    {
        public string Name { get; set; } = "Box";
        public string Host { get; set; } = "host";
        public string PortText { get; set; } = "22";
        public string Username { get; set; } = "user";
        public string KeepAliveText { get; set; } = "60";
        public bool UsePublicKey { get; set; }
        public string PrivateKeyPath { get; set; } = "";

        public SessionEditorInput Build() =>
            new(Name, Host, PortText, Username, KeepAliveText, UsePublicKey, PrivateKeyPath);
    }
}
