namespace Litty.Core.Services;

public static class SshKeepAlive
{
    public const int DefaultSeconds = 60;

    /// <summary>
    /// Maps session keepalive seconds to SSH.NET KeepAliveInterval.
    /// 0 (or less after clamp) disables keepalive via a negative interval.
    /// </summary>
    public static TimeSpan ToInterval(int seconds)
    {
        var keepAlive = Math.Max(0, seconds);
        return keepAlive > 0
            ? TimeSpan.FromSeconds(keepAlive)
            : TimeSpan.FromMilliseconds(-1);
    }
}
