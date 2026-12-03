namespace Litty.Core.Services;

public static class ReconnectCountdown
{
    public const int DefaultSeconds = 3;
    public const string FiringStatus = "Reconnecting...";
    public const string IdleStatus = "Not connected";

    public static bool ShouldStart(
        bool offerAutoReconnect,
        bool autoReconnectEnabled,
        bool hasSession,
        bool userInitiatedDisconnect) =>
        offerAutoReconnect
        && autoReconnectEnabled
        && hasSession
        && !userInitiatedDisconnect;

    public static string TickStatus(int secondsRemaining) =>
        $"Reconnecting in {secondsRemaining}...";

    /// <summary>
    /// Runs a 3-2-1 countdown then fires reconnect. Uses <paramref name="delayAsync"/> so tests can skip real waits.
    /// </summary>
    public static async Task RunAsync(
        Func<string, Task> reportStatus,
        Func<CancellationToken, Task> reconnectAsync,
        CancellationToken cancellationToken,
        int seconds = DefaultSeconds,
        Func<int, CancellationToken, Task>? delayAsync = null)
    {
        delayAsync ??= static (ms, ct) => Task.Delay(ms, ct);

        for (var remaining = seconds; remaining >= 1; remaining--)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await reportStatus(TickStatus(remaining)).ConfigureAwait(false);
            await delayAsync(1000, cancellationToken).ConfigureAwait(false);
        }

        cancellationToken.ThrowIfCancellationRequested();
        await reportStatus(FiringStatus).ConfigureAwait(false);
        await reconnectAsync(cancellationToken).ConfigureAwait(false);
    }
}
