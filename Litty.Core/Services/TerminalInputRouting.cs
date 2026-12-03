namespace Litty.Core.Services;

public enum TerminalInputAction
{
    None,
    CancelZmodem,
    Paste,
    CopySelection,
    Reconnect,
    ShowConnect,
    ToggleFullScreen,
    SendCtrlA,
}

public readonly record struct TerminalInputContext(
    bool ZmodemActive,
    bool SessionAvailableForReconnect,
    bool HasReconnectSession,
    bool HasSelection);

/// <summary>Pure gesture routing for terminal keyboard/mouse shortcuts.</summary>
public static class TerminalInputRouting
{
    public static TerminalInputAction OnSelectionChanged(bool hasSelection) =>
        hasSelection ? TerminalInputAction.CopySelection : TerminalInputAction.None;

    public static TerminalInputAction OnRightClick() => TerminalInputAction.Paste;

    public static TerminalInputAction OnKey(
        TerminalKey key,
        TerminalModifiers modifiers,
        TerminalInputContext context)
    {
        if (context.ZmodemActive
            && (key == TerminalKey.Escape
                || (key == TerminalKey.C && modifiers == TerminalModifiers.Control)))
        {
            return TerminalInputAction.CancelZmodem;
        }

        if (key == TerminalKey.A && modifiers == TerminalModifiers.Control)
            return TerminalInputAction.SendCtrlA;

        if (key == TerminalKey.C && modifiers == TerminalModifiers.Alt)
            return TerminalInputAction.ShowConnect;

        if (key is TerminalKey.Enter or TerminalKey.Return && modifiers == TerminalModifiers.Alt)
            return TerminalInputAction.ToggleFullScreen;

        if (key is TerminalKey.Enter or TerminalKey.Return
            && modifiers == TerminalModifiers.None
            && context.SessionAvailableForReconnect
            && context.HasReconnectSession)
        {
            return TerminalInputAction.Reconnect;
        }

        if (key == TerminalKey.Insert && modifiers == TerminalModifiers.Shift)
            return TerminalInputAction.Paste;

        return TerminalInputAction.None;
    }
}

public enum TerminalKey
{
    None,
    Escape,
    C,
    A,
    Enter,
    Return,
    Insert,
}

[Flags]
public enum TerminalModifiers
{
    None = 0,
    Control = 1,
    Alt = 2,
    Shift = 4,
    Windows = 8,
}
