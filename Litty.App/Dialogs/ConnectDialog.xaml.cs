using System.Windows;
using System.Windows.Input;
using Litty.App.ViewModels;
using Litty.Core.Models;
using Litty.Core.Services;

namespace Litty.App.Dialogs;

public partial class ConnectDialog : Window
{
    private readonly LauncherViewModel _vm;

    public SessionDefinition? ChosenSession { get; private set; }
    public string? ChosenPassword { get; private set; }

    public ConnectDialog(LauncherViewModel viewModel)
    {
        InitializeComponent();
        _vm = viewModel;
        DataContext = _vm;
        _vm.Reload();
    }

    private void SessionTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        _vm.SelectedNode = e.NewValue as SessionTreeNode;
    }

    private void SessionTree_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_vm.SelectedSession is not null)
            TryAccept();
    }

    private void New_Click(object sender, RoutedEventArgs e)
    {
        var draft = _vm.CreateBlank();
        var dlg = new SessionEditorDialog(draft, _vm.Vault) { Owner = this };
        if (dlg.ShowDialog() == true && dlg.Result is not null)
            _vm.SaveSession(dlg.Result);
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.SelectedSession is null)
            return;

        var dlg = new SessionEditorDialog(_vm.SelectedSession, _vm.Vault) { Owner = this };
        if (dlg.ShowDialog() == true && dlg.Result is not null)
            _vm.SaveSession(dlg.Result);
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.SelectedSession is null)
            return;

        var name = _vm.SelectedSession.Name;
        var confirm = MessageBox.Show(
            this,
            $"Delete session \"{name}\"?",
            "Delete Session",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (confirm == MessageBoxResult.Yes)
            _vm.DeleteSelected();
    }

    private void Connect_Click(object sender, RoutedEventArgs e) => TryAccept();

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void TryAccept()
    {
        var session = _vm.SelectedSession;
        if (session is null)
        {
            MessageBox.Show(this, "Select a session first.", "Connect", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string? password;
        if (session.AuthMethod == AuthMethod.Password)
        {
            password = _vm.TryDecryptPassword(session);
            if (string.IsNullOrEmpty(password))
            {
                var prompt = new PasswordPromptDialog(
                    $"Password for {session.Username}@{session.Host}:",
                    allowSave: true)
                {
                    Owner = this,
                };
                if (prompt.ShowDialog() != true)
                    return;

                password = prompt.Password;
                if (prompt.SavePassword && !string.IsNullOrEmpty(password))
                    _vm.RememberPassword(session, password);
            }
        }
        else
        {
            password = null;
            if (!string.IsNullOrWhiteSpace(session.PrivateKeyPath)
                && PrivateKeyProbe.RequiresPassphrase(session.PrivateKeyPath))
            {
                var prompt = new PasswordPromptDialog(
                    $"Passphrase for key:\n{session.PrivateKeyPath}",
                    allowSave: false)
                {
                    Owner = this,
                };
                if (prompt.ShowDialog() != true)
                    return;
                password = string.IsNullOrEmpty(prompt.Password) ? null : prompt.Password;
            }
        }

        ChosenSession = session;
        ChosenPassword = password;
        DialogResult = true;
    }
}
