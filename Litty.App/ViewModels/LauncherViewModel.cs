using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Litty.Core.Models;
using Litty.Core.Services;

namespace Litty.App.ViewModels;

public partial class LauncherViewModel : ObservableObject
{
    private readonly SessionStore _sessions;
    private readonly SecretVault _vault;
    private readonly AppSettingsStore _settings;

    public LauncherViewModel(SessionStore sessions, SecretVault vault, AppSettingsStore settings)
    {
        _sessions = sessions;
        _vault = vault;
        _settings = settings;
        Reload();
    }

    public ObservableCollection<SessionTreeNode> TreeRoots { get; } = [];

    [ObservableProperty] private SessionTreeNode? _selectedNode;
    [ObservableProperty] private string _filterText = "";
    [ObservableProperty] private string _quickHost = "";
    [ObservableProperty] private string _statusText = "Ready";

    public bool ShowConnectOnStartup
    {
        get => _settings.ShowConnectOnStartup;
        set
        {
            if (_settings.ShowConnectOnStartup == value)
                return;
            _settings.ShowConnectOnStartup = value;
            OnPropertyChanged();
        }
    }

    public bool AutoReconnect
    {
        get => _settings.AutoReconnect;
        set
        {
            if (_settings.AutoReconnect == value)
                return;
            _settings.AutoReconnect = value;
            OnPropertyChanged();
        }
    }

    public string TransferFolder
    {
        get => _settings.TransferFolder;
        set
        {
            if (string.Equals(_settings.TransferFolder, value, StringComparison.OrdinalIgnoreCase))
                return;
            _settings.TransferFolder = value;
            OnPropertyChanged();
        }
    }

    public SessionDefinition? SelectedSession =>
        SelectedNode is { IsFolder: false, Session: { } session } ? session : null;

    partial void OnFilterTextChanged(string value) => Reload();

    public void Reload()
    {
        var selectedId = SelectedSession?.Id;
        TreeRoots.Clear();

        var dataRoot = SessionTreeBuilder.Build(_sessions.Sessions, FilterText);
        var root = ToUiNode(dataRoot);
        TreeRoots.Add(root);

        var restore = selectedId is Guid id
            ? FindUiById(root, id)
            : FirstUiSession(root);
        SelectedNode = restore;
        StatusText = $"{CountSessions(dataRoot)} session(s)";
    }

    public SessionDefinition CreateBlank() => new()
    {
        Name = "New Session",
        Username = Environment.UserName,
    };

    public void SaveSession(SessionDefinition session)
    {
        _sessions.Upsert(session);
        Reload();
        SelectedNode = FindUiById(TreeRoots[0], session.Id);
    }

    public void DeleteSelected()
    {
        if (SelectedSession is null)
            return;
        _sessions.Delete(SelectedSession.Id);
        Reload();
    }

    public string? TryDecryptPassword(SessionDefinition session)
    {
        if (string.IsNullOrEmpty(session.EncryptedPassword) || !_vault.IsUnlocked)
            return null;
        try
        {
            return _vault.Decrypt(session.EncryptedPassword);
        }
        catch
        {
            return null;
        }
    }

    public void RememberPassword(SessionDefinition session, string password)
    {
        session.EncryptedPassword = _vault.Encrypt(password);
        session.SavePassword = true;
        _sessions.Upsert(session);
        Reload();
    }

    public SecretVault Vault => _vault;

    private static SessionTreeNode ToUiNode(SessionTreeNodeData data)
    {
        var node = data.Session is null
            ? new SessionTreeNode(data.Title)
            : new SessionTreeNode(data.Title, data.Session);
        foreach (var child in data.Children)
            node.Children.Add(ToUiNode(child));
        return node;
    }

    private static int CountSessions(SessionTreeNodeData node)
    {
        var count = node.Session is null ? 0 : 1;
        foreach (var child in node.Children)
            count += CountSessions(child);
        return count;
    }

    private static SessionTreeNode? FindUiById(SessionTreeNode node, Guid id)
    {
        if (node.Session?.Id == id)
            return node;
        foreach (var child in node.Children)
        {
            var found = FindUiById(child, id);
            if (found is not null)
                return found;
        }
        return null;
    }

    private static SessionTreeNode? FirstUiSession(SessionTreeNode node)
    {
        if (!node.IsFolder && node.Session is not null)
            return node;
        foreach (var child in node.Children)
        {
            var found = FirstUiSession(child);
            if (found is not null)
                return found;
        }
        return null;
    }
}
