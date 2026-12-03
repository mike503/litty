using Litty.Core.Services;

namespace Litty.Tests;

public class SessionStatusFormattingTests
{
    [Fact]
    public void Cipher_size_emulation_and_lock_labels()
    {
        Assert.Equal("ssh2: aes256-ctr", SessionStatusFormatting.FormatCipher("ssh2", "aes256-ctr"));
        Assert.Equal("24 Rows, 80 Cols", SessionStatusFormatting.FormatSize(24, 80));
        Assert.Equal("Xterm", SessionStatusFormatting.FormatEmulation(null));
        Assert.Equal("Xterm", SessionStatusFormatting.FormatEmulation("  "));
        Assert.Equal("xterm-256color", SessionStatusFormatting.FormatEmulation("xterm-256color"));
        Assert.Equal("ssh2: -", SessionStatusFormatting.DisconnectedCipher);
        Assert.Equal("CAP", SessionStatusFormatting.FormatLockLabel("cap", on: true));
        Assert.Equal("cap", SessionStatusFormatting.FormatLockLabel("CAP", on: false));
        Assert.Equal("NUM", SessionStatusFormatting.FormatLockLabel("num", on: true));
        Assert.Equal("num", SessionStatusFormatting.FormatLockLabel("NUM", on: false));
    }
}
