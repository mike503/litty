using Litty.Core.Models;
using Litty.Core.Services;

namespace Litty.Tests;

public class SshKeepAliveTests
{
    [Fact]
    public void Default_session_keepalive_is_60()
    {
        Assert.Equal(60, SshKeepAlive.DefaultSeconds);
        Assert.Equal(SshKeepAlive.DefaultSeconds, new SessionDefinition().KeepAliveSeconds);
    }

    [Fact]
    public void Interval_maps_positive_seconds()
    {
        Assert.Equal(TimeSpan.FromSeconds(60), SshKeepAlive.ToInterval(60));
        Assert.Equal(TimeSpan.FromSeconds(15), SshKeepAlive.ToInterval(15));
    }

    [Fact]
    public void Interval_zero_or_negative_disables()
    {
        Assert.Equal(TimeSpan.FromMilliseconds(-1), SshKeepAlive.ToInterval(0));
        Assert.Equal(TimeSpan.FromMilliseconds(-1), SshKeepAlive.ToInterval(-5));
    }
}
