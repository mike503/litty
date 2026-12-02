using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Litty.Core.Models;

namespace Litty.App.ViewModels;

public partial class SessionTreeNode : ObservableObject
{
    public SessionTreeNode(string title, SessionDefinition? session = null)
    {
        Title = title;
        Session = session;
        IsFolder = session is null;
    }

    public string Title { get; }
    public SessionDefinition? Session { get; }
    public bool IsFolder { get; }
    public ObservableCollection<SessionTreeNode> Children { get; } = [];

    // Segoe MDL2 Assets
    public string IconGlyph => IsFolder ? "\uE8B7" : "\uE7F4";
}
