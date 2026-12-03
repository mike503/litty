using Litty.Core.Services;

namespace Litty.Tests;

public class ReconnectCountdownTests
{
    [Fact]
    public void ShouldStart_requires_offer_setting_session_and_not_user_disconnect()
    {
        Assert.True(ReconnectCountdown.ShouldStart(true, true, true, false));
        Assert.False(ReconnectCountdown.ShouldStart(false, true, true, false));
        Assert.False(ReconnectCountdown.ShouldStart(true, false, true, false));
        Assert.False(ReconnectCountdown.ShouldStart(true, true, false, false));
        Assert.False(ReconnectCountdown.ShouldStart(true, true, true, true));
    }

    [Fact]
    public void Tick_and_firing_status_text()
    {
        Assert.Equal("Reconnecting in 3...", ReconnectCountdown.TickStatus(3));
        Assert.Equal("Reconnecting...", ReconnectCountdown.FiringStatus);
        Assert.Equal("Not connected", ReconnectCountdown.IdleStatus);
    }

    [Fact]
    public async Task RunAsync_counts_down_then_reconnects()
    {
        var statuses = new List<string>();
        var fired = false;

        await ReconnectCountdown.RunAsync(
            status =>
            {
                statuses.Add(status);
                return Task.CompletedTask;
            },
            _ =>
            {
                fired = true;
                return Task.CompletedTask;
            },
            CancellationToken.None,
            seconds: 3,
            delayAsync: (_, _) => Task.CompletedTask);

        Assert.Equal(
            ["Reconnecting in 3...", "Reconnecting in 2...", "Reconnecting in 1...", "Reconnecting..."],
            statuses);
        Assert.True(fired);
    }

    [Fact]
    public async Task RunAsync_cancel_mid_countdown_does_not_reconnect()
    {
        using var cts = new CancellationTokenSource();
        var fired = false;
        var statuses = new List<string>();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            ReconnectCountdown.RunAsync(
                status =>
                {
                    statuses.Add(status);
                    if (statuses.Count == 1)
                        cts.Cancel();
                    return Task.CompletedTask;
                },
                _ =>
                {
                    fired = true;
                    return Task.CompletedTask;
                },
                cts.Token,
                seconds: 3,
                delayAsync: (_, ct) =>
                {
                    ct.ThrowIfCancellationRequested();
                    return Task.CompletedTask;
                }));

        Assert.False(fired);
        Assert.Contains("Reconnecting in 3...", statuses);
    }
}
