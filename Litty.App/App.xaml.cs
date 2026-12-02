using System.Windows;
using Litty.App.Dialogs;
using Litty.App.ViewModels;
using Litty.App.Windows;
using Litty.Core.Services;

namespace Litty.App;

public partial class App : Application
{
    private SecretVault? _vault;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Keep alive across the master-password dialog. WPF would otherwise treat that
        // dialog as MainWindow and shut down as soon as it closes.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        DispatcherUnhandledException += (_, args) =>
        {
            MessageBox.Show(args.Exception.ToString(), "litty error", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };

        _vault = new SecretVault();
        var unlock = new MasterPasswordDialog(_vault);

        if (unlock.ShowDialog() != true || !_vault.IsUnlocked)
        {
            Shutdown();
            return;
        }

        var sessions = new SessionStore();
        var hostKeys = new HostKeyStore();
        var settings = new AppSettingsStore();
        var launcherVm = new LauncherViewModel(sessions, _vault, settings);

        var main = new TerminalWindow(hostKeys, _vault, launcherVm);
        MainWindow = main;
        // Each session window is independent on the taskbar; exit when the last one closes.
        ShutdownMode = ShutdownMode.OnLastWindowClose;
        main.Show();

        if (settings.ShowConnectOnStartup)
            main.ShowConnectDialog();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _vault?.Dispose();
        base.OnExit(e);
    }
}
