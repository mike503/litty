using Litty.Core.Models;
using Litty.Core.Services;

namespace Litty.Tests;

public class SessionStoreTests
{
    [Fact]
    public void Upsert_get_delete_and_reload()
    {
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, "sessions.json");
        var store = new SessionStore(path);

        var session = new SessionDefinition
        {
            Name = "lab",
            Host = "10.0.0.5",
            Port = 2222,
            Username = "mike",
            Folder = "Work",
            KeepAliveSeconds = 30,
        };
        store.Upsert(session);

        Assert.Single(store.Sessions);
        Assert.Equal("lab", store.Get(session.Id)?.Name);

        session.Name = "lab-renamed";
        store.Upsert(session);
        Assert.Single(store.Sessions);
        Assert.Equal("lab-renamed", store.Get(session.Id)?.Name);

        var reloaded = new SessionStore(path);
        Assert.Single(reloaded.Sessions);
        Assert.Equal(2222, reloaded.Sessions[0].Port);
        Assert.Equal("Work", reloaded.Sessions[0].Folder);

        Assert.True(reloaded.Delete(session.Id));
        Assert.Empty(reloaded.Sessions);
        Assert.False(reloaded.Delete(session.Id));
    }
}
