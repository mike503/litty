using Litty.Core.Services;

namespace Litty.Tests;

public class TerminalInputRoutingTests
{
    private static TerminalInputContext Ctx(
        bool zmodem = false,
        bool available = false,
        bool hasReconnect = false,
        bool hasSelection = false) =>
        new(zmodem, available, hasReconnect, hasSelection);

    [Fact]
    public void Selection_auto_copies_when_present()
    {
        Assert.Equal(TerminalInputAction.CopySelection, TerminalInputRouting.OnSelectionChanged(true));
        Assert.Equal(TerminalInputAction.None, TerminalInputRouting.OnSelectionChanged(false));
    }

    [Fact]
    public void Right_click_pastes()
    {
        Assert.Equal(TerminalInputAction.Paste, TerminalInputRouting.OnRightClick());
    }

    [Fact]
    public void Shift_insert_pastes()
    {
        Assert.Equal(
            TerminalInputAction.Paste,
            TerminalInputRouting.OnKey(TerminalKey.Insert, TerminalModifiers.Shift, Ctx()));
    }

    [Fact]
    public void Enter_reconnects_only_when_available()
    {
        Assert.Equal(
            TerminalInputAction.Reconnect,
            TerminalInputRouting.OnKey(TerminalKey.Enter, TerminalModifiers.None, Ctx(available: true, hasReconnect: true)));
        Assert.Equal(
            TerminalInputAction.None,
            TerminalInputRouting.OnKey(TerminalKey.Enter, TerminalModifiers.None, Ctx(available: false, hasReconnect: true)));
        Assert.Equal(
            TerminalInputAction.None,
            TerminalInputRouting.OnKey(TerminalKey.Enter, TerminalModifiers.Control, Ctx(available: true, hasReconnect: true)));
    }

    [Fact]
    public void Zmodem_escape_and_ctrl_c_cancel()
    {
        Assert.Equal(
            TerminalInputAction.CancelZmodem,
            TerminalInputRouting.OnKey(TerminalKey.Escape, TerminalModifiers.None, Ctx(zmodem: true)));
        Assert.Equal(
            TerminalInputAction.CancelZmodem,
            TerminalInputRouting.OnKey(TerminalKey.C, TerminalModifiers.Control, Ctx(zmodem: true)));
        Assert.Equal(
            TerminalInputAction.None,
            TerminalInputRouting.OnKey(TerminalKey.Escape, TerminalModifiers.None, Ctx(zmodem: false)));
    }

    [Fact]
    public void Alt_c_shows_connect_alt_enter_fullscreen()
    {
        Assert.Equal(
            TerminalInputAction.ShowConnect,
            TerminalInputRouting.OnKey(TerminalKey.C, TerminalModifiers.Alt, Ctx()));
        Assert.Equal(
            TerminalInputAction.ToggleFullScreen,
            TerminalInputRouting.OnKey(TerminalKey.Enter, TerminalModifiers.Alt, Ctx()));
    }
}
