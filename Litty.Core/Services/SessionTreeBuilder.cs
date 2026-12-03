using Litty.Core.Models;

namespace Litty.Core.Services;

public sealed class SessionTreeNodeData
{
    public SessionTreeNodeData(string title, SessionDefinition? session = null)
    {
        Title = title;
        Session = session;
    }

    public string Title { get; }
    public SessionDefinition? Session { get; }
    public bool IsFolder => Session is null;
    public List<SessionTreeNodeData> Children { get; } = [];
}

public static class SessionTreeBuilder
{
    public static bool MatchesFilter(SessionDefinition session, string? filter)
    {
        if (string.IsNullOrWhiteSpace(filter))
            return true;

        var needle = filter.Trim();
        return session.Name.Contains(needle, StringComparison.OrdinalIgnoreCase)
            || session.Host.Contains(needle, StringComparison.OrdinalIgnoreCase)
            || session.Username.Contains(needle, StringComparison.OrdinalIgnoreCase)
            || session.Folder.Contains(needle, StringComparison.OrdinalIgnoreCase);
    }

    public static SessionTreeNodeData Build(IEnumerable<SessionDefinition> sessions, string? filter = null)
    {
        var filtered = sessions
            .Where(s => MatchesFilter(s, filter))
            .OrderBy(s => s.Folder)
            .ThenBy(s => s.Name)
            .ToList();

        var root = new SessionTreeNodeData("Sessions");
        var folders = new Dictionary<string, SessionTreeNodeData>(StringComparer.OrdinalIgnoreCase);

        foreach (var session in filtered)
        {
            var parent = root;
            var folderName = string.IsNullOrWhiteSpace(session.Folder) ? null : session.Folder.Trim();
            if (folderName is not null)
            {
                if (!folders.TryGetValue(folderName, out var folderNode))
                {
                    folderNode = new SessionTreeNodeData(folderName);
                    folders[folderName] = folderNode;
                    root.Children.Add(folderNode);
                }

                parent = folderNode;
            }

            parent.Children.Add(new SessionTreeNodeData(session.Name, session));
        }

        return root;
    }

    public static SessionDefinition? FirstSession(SessionTreeNodeData node)
    {
        if (!node.IsFolder && node.Session is not null)
            return node.Session;

        foreach (var child in node.Children)
        {
            var found = FirstSession(child);
            if (found is not null)
                return found;
        }

        return null;
    }

    public static SessionTreeNodeData? FindById(SessionTreeNodeData node, Guid? id)
    {
        if (id is null)
            return null;
        if (node.Session?.Id == id)
            return node;

        foreach (var child in node.Children)
        {
            var found = FindById(child, id);
            if (found is not null)
                return found;
        }

        return null;
    }
}
