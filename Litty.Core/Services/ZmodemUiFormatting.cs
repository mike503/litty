namespace Litty.Core.Services;

/// <summary>SecureCRT-style ZMODEM status text helpers (pure / unit-testable).</summary>
public static class ZmodemUiFormatting
{
    public const string StartBanner = "Starting zmodem transfer.  Press Ctrl+C to cancel.";

    public static string TransferringBanner(string fileName) =>
        $"Transferring {fileName}...";

    public static string CancelledRemovedPartial(string fileName) =>
        $"ZMODEM cancelled – removed partial {fileName}";

    public static string SavedMessage(string fileName, long bytes) =>
        $"ZMODEM saved {fileName} ({FormatSize(bytes)})";

    public static string SentMessage(string fileName, long bytes) =>
        $"ZMODEM sent {fileName} ({FormatSize(bytes)})";

    /// <summary>
    /// SecureCRT column layout, e.g.
    /// <c>28%     41349 KB   18084 KB/sec    00:00:02       0 Errors</c>
    /// </summary>
    public static string FormatProgressLine(
        double percent,
        long bytes,
        double bytesPerSecond,
        TimeSpan elapsed,
        int errors)
    {
        var pct = $"{Math.Clamp(percent, 0, 100):0}%";
        var kb = Math.Max(0, (long)Math.Round(bytes / 1024.0));
        var kbSec = Math.Max(0, (long)Math.Round(bytesPerSecond / 1024.0));
        var time = elapsed < TimeSpan.Zero
            ? "00:00:00"
            : elapsed.ToString(@"hh\:mm\:ss");

        // pct left in 4 cols; KB / KB/sec right-aligned; fixed gaps like SecureCRT.
        return $"{pct,-4}  {kb,8} KB  {kbSec,7} KB/sec    {time}       {errors} Errors";
    }

    public static string FormatSize(long bytes)
    {
        if (bytes < 1024)
            return $"{bytes} B";
        if (bytes < 1024 * 1024)
            return $"{bytes / 1024.0:0.##} KB";
        if (bytes < 1024L * 1024 * 1024)
            return $"{bytes / (1024.0 * 1024):0.##} MB";
        return $"{bytes / (1024.0 * 1024 * 1024):0.##} GB";
    }

    public static string SanitizeFileName(string name)
    {
        var leaf = Path.GetFileName(name.Replace('\\', '/').Trim());
        if (string.IsNullOrWhiteSpace(leaf) || leaf is "." or "..")
            return "download.bin";

        foreach (var c in Path.GetInvalidFileNameChars())
            leaf = leaf.Replace(c, '_');

        var chars = leaf.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (chars[i] < 0x20 || chars[i] > 0x7e)
                chars[i] = '_';
        }

        leaf = new string(chars);
        return string.IsNullOrWhiteSpace(leaf) ? "download.bin" : leaf;
    }
}
