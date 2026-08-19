using System.Windows;
using DuckDnsUpdater.Services;

namespace DuckDnsUpdater;

public partial class App : System.Windows.Application
{
    private TrayService? _tray;
    private MainWindow? _window;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _tray = new TrayService(
            ShowWindow,
            () => _window?.ForceUpdateFromTray(),
            ExitApplication,
            a => _window?.Dispatcher.Invoke(a),
            () => _window?.GetFullDomain() ?? "",
            ip => _window?.ShowMyIpDialog(ip));

        _window = new MainWindow(_tray);
        _window.Show();
    }

    private void ShowWindow()
    {
        if (_window == null) return;
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Show();
        _window.Activate();
    }

    private void ExitApplication()
    {
        _tray?.Dispose();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        base.OnExit(e);
    }
}