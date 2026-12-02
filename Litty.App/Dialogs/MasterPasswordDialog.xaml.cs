using System.Windows;
using Litty.Core.Services;

namespace Litty.App.Dialogs;

public partial class MasterPasswordDialog : Window
{
    private readonly SecretVault _vault;
    private readonly bool _isCreate;

    public MasterPasswordDialog(SecretVault vault)
    {
        InitializeComponent();
        _vault = vault;
        _isCreate = !vault.Exists;

        if (_isCreate)
        {
            Title = "Create Master Password";
            PromptText.Text =
                "Create a master password to encrypt saved session passwords. " +
                "You will need this each time litty starts.";
            ConfirmPanel.Visibility = Visibility.Visible;
        }
        else
        {
            Title = "Unlock litty";
            PromptText.Text = "Enter your master password to unlock saved session passwords.";
        }

        Loaded += (_, _) => PasswordBox.Focus();
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Visibility = Visibility.Collapsed;
        var password = PasswordBox.Password;

        if (string.IsNullOrWhiteSpace(password))
        {
            ShowError("Password cannot be empty.");
            return;
        }

        if (_isCreate)
        {
            if (password != ConfirmBox.Password)
            {
                ShowError("Passwords do not match.");
                return;
            }

            _vault.Create(password);
            DialogResult = true;
            return;
        }

        if (!_vault.Unlock(password))
        {
            ShowError("Incorrect master password.");
            PasswordBox.Clear();
            PasswordBox.Focus();
            return;
        }

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }
}
