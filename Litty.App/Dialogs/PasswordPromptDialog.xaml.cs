using System.Windows;

namespace Litty.App.Dialogs;

public partial class PasswordPromptDialog : Window
{
    public string? Password { get; private set; }
    public bool SavePassword => SaveBox.IsChecked == true;

    public PasswordPromptDialog(string prompt, bool allowSave)
    {
        InitializeComponent();
        PromptText.Text = prompt;
        SaveBox.Visibility = allowSave ? Visibility.Visible : Visibility.Collapsed;
        Loaded += (_, _) => PasswordBox.Focus();
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        Password = PasswordBox.Password;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
