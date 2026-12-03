using Litty.Core.Models;
using Renci.SshNet;

namespace Litty.Core.Services;

public static class SshAuthMethods
{
    public static AuthenticationMethod[] Build(SessionDefinition session, string? password)
    {
        ArgumentNullException.ThrowIfNull(session);

        if (session.AuthMethod == AuthMethod.PublicKey)
        {
            if (string.IsNullOrWhiteSpace(session.PrivateKeyPath) || !File.Exists(session.PrivateKeyPath))
                throw new InvalidOperationException("Private key file was not found.");

            PrivateKeyFile keyFile = string.IsNullOrEmpty(password)
                ? new PrivateKeyFile(session.PrivateKeyPath)
                : new PrivateKeyFile(session.PrivateKeyPath, password);

            return [new PrivateKeyAuthenticationMethod(session.Username, keyFile)];
        }

        if (string.IsNullOrEmpty(password))
            throw new InvalidOperationException("Password is required.");

        return [new PasswordAuthenticationMethod(session.Username, password)];
    }
}
