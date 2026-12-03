namespace Litty.Core.Services;

public static class TerminalDefaults
{
    public const string FontFamily = "Consolas";
    public const double FontSizePoints = 10.0;
    public const int ScrollbackLines = 5000;
    public const bool ScrollOnUserInput = true;
    public const string TerminalType = "xterm-256color";
    public const string EncodingName = "UTF-8";
    public const uint DefaultColumns = 80;
    public const uint DefaultRows = 24;

    /// <summary>WPF DIP size for <see cref="FontSizePoints"/> at 96 DPI.</summary>
    public static double FontSizeDip => FontSizePoints * 96.0 / 72.0;

    public static string ResolveTerminalType(string? configured) =>
        string.IsNullOrWhiteSpace(configured) ? TerminalType : configured.Trim();
}
