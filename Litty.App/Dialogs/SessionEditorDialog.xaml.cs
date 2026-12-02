using System.Windows;
using System.Windows.Controls;
using Litty.Core.Models;
using Litty.Core.Services;
using Microsoft.Win32;

namespace Litty.App.Dialogs;

public partial class SessionEditorDialog : Window
{
    private readonly SecretVault _vault;
    private readonly SessionDefinition _session;
    private readonly bool _hadSavedPassword;

    public SessionDefinition? Result { get; private set; }
    public string? PlainPassword { get; private set; }

    public SessionEditorDialog(SessionDefinition session, SecretVault vault)
    {
        InitializeComponent();
        _vault = vault;
        _session = session;
        _hadSavedPassword = !string.IsNullOrEmpty(session.EncryptedPassword);

        NameBox.Text = session.Name;
        FolderBox.Text = session.Folder;
        HostBox.Text = session.Host;
        PortBox.Text = session.Port.ToString();
        UserBox.Text = session.Username;
        KeyPathBox.Text = session.PrivateKeyPath ?? "";
        KeepAliveBox.Text = session.KeepAliveSeconds.ToString();
        SavePasswordBox.IsChecked = session.SavePassword;

        AuthBox.SelectedIndex = session.AuthMethod == AuthMethod.PublicKey ? 1 : 0;
        UpdateAuthVisibility();

        if (_hadSavedPassword)
            PasswordBox.Password = "********";

        Title = string.IsNullOrWhiteSpace(session.Name) ? "New Session" : $"Session: {session.Name}";
    }

    private void AuthBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateAuthVisibility();

    private void UpdateAuthVisibility()
    {
        // SelectionChanged can fire during InitializeComponent before named controls exist.
        if (KeyLabel is null || KeyPanel is null || PasswordLabel is null || SavePasswordBox is null)
            return;

        var isKey = AuthBox.SelectedItem is ComboBoxItem { Tag: "PublicKey" };
        KeyLabel.Visibility = KeyPanel.Visibility = isKey ? Visibility.Visible : Visibility.Collapsed;
        PasswordLabel.Text = isKey ? "Key passphrase" : "Password";
        SavePasswordBox.Visibility = isKey ? Visibility.Collapsed : Visibility.Visible;
        if (isKey)
            SavePasswordBox.IsChecked = false;
    }

    private void BrowseKey_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Select private key",
            Filter = "Key files (*.pem;*.ppk;*.key)|*.pem;*.ppk;*.key|All files (*.*)|*.*",
        };
        if (dlg.ShowDialog(this) == true)
            KeyPathBox.Text = dlg.FileName;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Visibility = Visibility.Collapsed;

        if (string.IsNullOrWhiteSpace(NameBox.Text))
        {
            ShowError("Name is required.");
            return;
        }

        if (string.IsNullOrWhiteSpace(HostBox.Text))
        {
            ShowError("Host is required.");
            return;
        }

        if (!int.TryParse(PortBox.Text.Trim(), out var port) || port is < 1 or > 65535)
        {
            ShowError("Port must be 1–65535.");
            return;
        }

        if (string.IsNullOrWhiteSpace(UserBox.Text))
        {
            ShowError("Username is required.");
            return;
        }

        if (!int.TryParse(KeepAliveBox.Text.Trim(), out var keepAlive) || keepAlive < 0)
        {
            ShowError("Keepalive must be 0 or greater.");
            return;
        }

        var isKey = AuthBox.SelectedItem is ComboBoxItem { Tag: "PublicKey" };
        if (isKey && string.IsNullOrWhiteSpace(KeyPathBox.Text))
        {
            ShowError("Private key path is required.");
            return;
        }

        var passwordTyped = PasswordBox.Password;
        var passwordUnchanged = _hadSavedPassword && passwordTyped == "********";
        string? plain = null;
        string? encrypted = _session.EncryptedPassword;
        var savePassword = SavePasswordBox.IsChecked == true && !isKey;

        if (!passwordUnchanged)
        {
            plain = passwordTyped;
            if (savePassword && !string.IsNullOrEmpty(plain))
                encrypted = _vault.Encrypt(plain);
            else if (!savePassword)
                encrypted = null;
        }
        else if (!savePassword)
        {
            encrypted = null;
        }

        Result = new SessionDefinition
        {
            Id = _session.Id,
            Name = NameBox.Text.Trim(),
            Folder = FolderBox.Text.Trim(),
            Host = HostBox.Text.Trim(),
            Port = port,
            Username = UserBox.Text.Trim(),
            AuthMethod = isKey ? AuthMethod.PublicKey : AuthMethod.Password,
            PrivateKeyPath = isKey ? KeyPathBox.Text.Trim() : null,
            EncryptedPassword = encrypted,
            SavePassword = savePassword && !string.IsNullOrEmpty(encrypted),
            KeepAliveSeconds = keepAlive,
            TerminalType = _session.TerminalType,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        PlainPassword = passwordUnchanged ? null : plain;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }
}
