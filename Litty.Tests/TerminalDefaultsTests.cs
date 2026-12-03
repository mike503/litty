using Litty.Core.Models;
using Litty.Core.Services;

namespace Litty.Tests;

public class TerminalDefaultsTests
{
    [Fact]
    public void Matches_readme_terminal_defaults()
    {
        Assert.Equal("Consolas", TerminalDefaults.FontFamily);
        Assert.Equal(10.0, TerminalDefaults.FontSizePoints);
        Assert.Equal(5000, TerminalDefaults.ScrollbackLines);
        Assert.True(TerminalDefaults.ScrollOnUserInput);
        Assert.Equal("xterm-256color", TerminalDefaults.TerminalType);
        Assert.Equal("UTF-8", TerminalDefaults.EncodingName);
        Assert.Equal(10.0 * 96.0 / 72.0, TerminalDefaults.FontSizeDip);
    }

    [Fact]
    public void New_session_uses_xterm_256color()
    {
        Assert.Equal(TerminalDefaults.TerminalType, new SessionDefinition().TerminalType);
    }

    [Theory]
    [InlineData(null, "xterm-256color")]
    [InlineData("", "xterm-256color")]
    [InlineData("   ", "xterm-256color")]
    [InlineData("vt100", "vt100")]
    public void ResolveTerminalType_falls_back_when_blank(string? input, string expected)
    {
        Assert.Equal(expected, TerminalDefaults.ResolveTerminalType(input));
    }
}
