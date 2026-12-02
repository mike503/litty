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

        IEnumerable<SessionDefinition> query = _sessions.Sessions;
        if (!string.IsNullOrWhiteSpace(FilterText))
        {
            var filter = FilterText.Trim();
            query = query.Where(s =>
                s.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || s.Host.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || s.Username.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || s.Folder.Contains(filter, StringComparison.OrdinalIgnoreCase));
        }

        var sessions = query.OrderBy(s => s.Folder).ThenBy(s => s.Name).ToList();
        var root = new SessionTreeNode("Sessions");
        var folders = new Dictionary<string, SessionTreeNode>(StringComparer.OrdinalIgnoreCase);

        foreach (var session in sessions)
        {
            SessionTreeNode parent = root;
            var folderName = string.IsNullOrWhiteSpace(session.Folder) ? null : session.Folder.Trim();
            if (folderName is not null)
            {
                if (!folders.TryGetValue(folderName, out var folderNode))
                {
                    folderNode = new SessionTreeNode(folderName);
                    folders[folderName] = folderNode;
                    root.Children.Add(folderNode);
                }
                parent = folderNode;
            }

            parent.Children.Add(new SessionTreeNode(session.Name, session));
        }

        TreeRoots.Add(root);
        SelectedNode = FindById(root, selectedId) ?? FirstSession(root);
        StatusText = $"{sessions.Count} session(s)";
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
        SelectedNode = FindById(TreeRoots[0], session.Id);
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

    private static SessionTreeNode? FindById(SessionTreeNode node, Guid? id)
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

    private static SessionTreeNode? FirstSession(SessionTreeNode node)
    {
        if (!node.IsFolder && node.Session is not null)
            return node;
        foreach (var child in node.Children)
        {
            var found = FirstSession(child);
            if (found is not null)
                return found;
        }
        return null;
    }
}
