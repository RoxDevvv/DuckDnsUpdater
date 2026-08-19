using System.Drawing;
using System.Windows;
using System.Windows.Forms;

namespace DuckDnsUpdater.Services;

public class TrayService : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly Action _showWindow;
    private readonly Action _forceUpdate;
    private readonly Action _exitApp;
    private readonly Action<Action> _invokeOnUi;
    private readonly Func<string> _getDomain;
    private readonly Action<string> _showIp;

    public TrayService(Action showWindow, Action forceUpdate, Action exitApp, Action<Action> invokeOnUi,
                       Func<string> getDomain, Action<string> showIp)
    {
        _showWindow = showWindow;
        _forceUpdate = forceUpdate;
        _exitApp = exitApp;
        _invokeOnUi = invokeOnUi;
        _getDomain = getDomain;
        _showIp = showIp;

        var menu = new ContextMenuStrip();
        menu.Items.Add("Open DuckDNS Updater", null, (_, _) => _showWindow());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Force Update Now", null, (_, _) => _forceUpdate());
        menu.Items.Add("Copy Domain", null, (_, _) => CopyDomain());
        menu.Items.Add("What's My IP?", null, (_, _) => WhatIsMyIp());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => _exitApp());
        menu.ShowImageMargin = false;

        _icon = new NotifyIcon
        {
            Icon = LoadLogoIcon(),
            Text = "DuckDNS Updater",
            ContextMenuStrip = menu,
            Visible = true
        };

        _icon.DoubleClick += (_, _) => _showWindow();
    }

    public void ShowBalloon(string title, string message, ToolTipIcon kind = ToolTipIcon.Info)
    {
        _icon.ShowBalloonTip(4000, title, message, kind);
    }

    public void SetStatusText(string text)
    {
        _icon.Text = text.Length <= 63 ? text : text[..63];
    }

    private void CopyDomain()
    {
        _invokeOnUi(() =>
        {
            var domain = _getDomain();
            if (string.IsNullOrEmpty(domain))
            {
                System.Windows.MessageBox.Show(
                    "No domain configured yet. Open the app, enter your domain and click Save & Apply first.",
                    "DuckDNS Updater", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
                return;
            }
            System.Windows.Clipboard.SetText(domain);
            _icon.ShowBalloonTip(2000, "DuckDNS Updater", $"Copied: {domain}", ToolTipIcon.Info);
        });
    }

    private void WhatIsMyIp()
    {
        var svc = new DuckDnsService();
        Task.Run(async () =>
        {
            var ip = await svc.GetPublicIpAsync();
            _invokeOnUi(() => _showIp(ip));
        });
    }

    private static Icon LoadLogoIcon()
    {
        try
        {
            var uri = new Uri("pack://application:,,,/duck.ico", UriKind.Absolute);
            using var stream = System.Windows.Application.GetResourceStream(uri)?.Stream;
            return stream != null ? new Icon(stream) : SystemIcons.Application;
        }
        catch
        {
            return SystemIcons.Application;
        }
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}
