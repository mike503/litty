using Litty.Core.Models;
using Litty.Core.Services;

namespace Litty.Tests;

public class SessionTreeBuilderTests
{
    [Fact]
    public void Filter_matches_name_host_user_folder_case_insensitive()
    {
        var sessions = new[]
        {
            new SessionDefinition { Name = "Prod DB", Host = "db.example", Username = "ops", Folder = "Work" },
            new SessionDefinition { Name = "Home", Host = "192.168.1.2", Username = "mike", Folder = "" },
        };

        Assert.True(SessionTreeBuilder.MatchesFilter(sessions[0], "prod"));
        Assert.True(SessionTreeBuilder.MatchesFilter(sessions[0], "EXAMPLE"));
        Assert.True(SessionTreeBuilder.MatchesFilter(sessions[0], "OPS"));
        Assert.True(SessionTreeBuilder.MatchesFilter(sessions[0], "work"));
        Assert.False(SessionTreeBuilder.MatchesFilter(sessions[1], "prod"));
    }

    [Fact]
    public void Empty_filter_includes_all_and_groups_folders()
    {
        var a = new SessionDefinition { Name = "A", Host = "a", Folder = "Lab" };
        var b = new SessionDefinition { Name = "B", Host = "b", Folder = "" };
        var root = SessionTreeBuilder.Build([a, b], filter: null);

        Assert.Equal(2, root.Children.Count);
        var folder = Assert.Single(root.Children, c => c.IsFolder);
        Assert.Equal("Lab", folder.Title);
        Assert.Equal("A", Assert.Single(folder.Children).Title);
        Assert.False(Assert.Single(root.Children, c => !c.IsFolder).IsFolder);
    }

    [Fact]
    public void Filter_with_no_matches_yields_empty_tree()
    {
        var root = SessionTreeBuilder.Build(
            [new SessionDefinition { Name = "Only", Host = "h" }],
            filter: "zzz");
        Assert.Empty(root.Children);
        Assert.Null(SessionTreeBuilder.FirstSession(root));
    }

    [Fact]
    public void FirstSession_skips_folder_nodes()
    {
        var session = new SessionDefinition { Name = "Leaf", Host = "h", Folder = "Grp" };
        var root = SessionTreeBuilder.Build([session]);
        var first = SessionTreeBuilder.FirstSession(root);
        Assert.NotNull(first);
        Assert.Equal(session.Id, first!.Id);
        Assert.Null(SessionTreeBuilder.FindById(root, Guid.NewGuid()));
        Assert.NotNull(SessionTreeBuilder.FindById(root, session.Id));
    }
}
