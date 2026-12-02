using Litty.Core.Services;

namespace Litty.Tests;

public class ZmodemUiFormattingTests
{
    [Fact]
    public void Progress_line_matches_securecrt_columns()
    {
        var line = ZmodemUiFormatting.FormatProgressLine(
            28,
            41349L * 1024,
            18084L * 1024,
            TimeSpan.FromSeconds(2),
            0);

        Assert.Contains("28%", line);
        Assert.Contains("41349 KB", line);
        Assert.Contains("18084 KB/sec", line);
        Assert.Contains("00:00:02", line);
        Assert.Contains("0 Errors", line);
        Assert.DoesNotContain(",", line);
    }

    [Fact]
    public void Zero_progress_line()
    {
        var line = ZmodemUiFormatting.FormatProgressLine(0, 0, 0, TimeSpan.Zero, 0);
        Assert.StartsWith("0%", line);
        Assert.Contains("0 KB", line);
        Assert.Contains("0 KB/sec", line);
        Assert.Contains("00:00:00", line);
    }

    [Fact]
    public void Banners_and_cancel_copy()
    {
        Assert.Equal(
            "Starting zmodem transfer.  Press Ctrl+C to cancel.",
            ZmodemUiFormatting.StartBanner);
        Assert.Equal(
            "Transferring demo.bin...",
            ZmodemUiFormatting.TransferringBanner("demo.bin"));
        Assert.Equal(
            "ZMODEM cancelled – removed partial demo.bin",
            ZmodemUiFormatting.CancelledRemovedPartial("demo.bin"));
    }

    [Theory]
    [InlineData(@"C:\tmp\foo\bar.txt", "bar.txt")]
    [InlineData("../evil.txt", "evil.txt")]
    [InlineData("", "download.bin")]
    [InlineData("a\nb", "a_b")]
    public void Sanitize_file_name(string input, string expected)
    {
        Assert.Equal(expected, ZmodemUiFormatting.SanitizeFileName(input));
    }
}
