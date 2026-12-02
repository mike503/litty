using System.IO;
using System.Windows;
using Litty.Core.Services;
using Microsoft.Win32;

namespace Litty.App.Dialogs;

public partial class TransferFolderDialog : Window
{
    public TransferFolderDialog(string currentFolder)
    {
        InitializeComponent();
        FolderBox.Text = string.IsNullOrWhiteSpace(currentFolder)
            ? AppPaths.DefaultTransferDirectory()
            : currentFolder;
    }

    public string SelectedFolder => FolderBox.Text.Trim();

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog
        {
            Title = "ZMODEM transfer folder",
            Multiselect = false,
            InitialDirectory = Directory.Exists(SelectedFolder)
                ? SelectedFolder
                : AppPaths.DefaultTransferDirectory(),
        };
        if (dlg.ShowDialog(this) == true && !string.IsNullOrWhiteSpace(dlg.FolderName))
            FolderBox.Text = dlg.FolderName;
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(SelectedFolder))
        {
            MessageBox.Show(this, "Choose a folder.", "Transfer Folder",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            Directory.CreateDirectory(SelectedFolder);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Transfer Folder",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
