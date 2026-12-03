namespace Litty.Core.Services;

public sealed record SessionEditorInput(
    string Name,
    string Host,
    string PortText,
    string Username,
    string KeepAliveText,
    bool UsePublicKey,
    string PrivateKeyPath);

public sealed record SessionEditorValidationResult(bool Ok, string? Error = null, int Port = 0, int KeepAliveSeconds = 0);

public static class SessionEditorValidation
{
    public static SessionEditorValidationResult Validate(SessionEditorInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Name))
            return new(false, "Name is required.");

        if (string.IsNullOrWhiteSpace(input.Host))
            return new(false, "Host is required.");

        if (!int.TryParse(input.PortText.Trim(), out var port) || port is < 1 or > 65535)
            return new(false, "Port must be 1-65535.");

        if (string.IsNullOrWhiteSpace(input.Username))
            return new(false, "Username is required.");

        if (!int.TryParse(input.KeepAliveText.Trim(), out var keepAlive) || keepAlive < 0)
            return new(false, "Keepalive must be 0 or greater.");

        if (input.UsePublicKey && string.IsNullOrWhiteSpace(input.PrivateKeyPath))
            return new(false, "Private key path is required.");

        return new(true, null, port, keepAlive);
    }
}
