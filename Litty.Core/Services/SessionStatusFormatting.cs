namespace Litty.Core.Services;

public static class SessionStatusFormatting
{
    public const string DisconnectedCipher = "ssh2: -";
    public const string DefaultEmulation = "Xterm";

    public static string FormatCipher(string protocol, string encryption) =>
        $"{protocol}: {encryption}";

    public static string FormatSize(int rows, int cols) =>
        $"{rows} Rows, {cols} Cols";

    public static string FormatEmulation(string? terminalType) =>
        string.IsNullOrWhiteSpace(terminalType) ? DefaultEmulation : terminalType.Trim();

    public static string FormatLockLabel(string name, bool on) =>
        on ? name.ToUpperInvariant() : name.ToLowerInvariant();
}
