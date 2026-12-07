using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using DuckDnsUpdater.Models;
using DuckDnsUpdater.Services;

namespace DuckDnsUpdater;

public partial class MainWindow : Window
{
    private readonly AppSettings _settings;
    private readonly DuckDnsService _service;
    private readonly TrayService _tray;
    private readonly DispatcherTimer _timer;
    private readonly ObservableCollection<string> _activity = new();

    private int _secondsElapsed;
    private bool _isUpdating;
    private string _publicIp = "";
    private string _duckDnsIp = "";
    private DateTime _lastUpdate = DateTime.MinValue;
    private DateTime? _lastError;
    private string _lastResultDetail = "";
    private int _refreshSeconds;

    public MainWindow(TrayService tray)
    {
        InitializeComponent();
        _tray = tray;
        _settings = AppSettings.Load();
        _service = new DuckDnsService();
        ActivityList.ItemsSource = _activity;

        LoadSettingsIntoUi();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += Timer_Tick;
        _timer.Start();

        _ = RunUpdateCycleAsync();
    }

    private int RefreshSeconds =>
        _settings.IsConfigured ? Math.Max(1, _settings.RefreshMinutes) * 60 : _refreshSeconds;

    private void LoadSettingsIntoUi()
    {
        TxtDomain.Text = string.Join(", ", _settings.Domains);
        TxtToken.Text = _settings.Token;
        TxtTokenHidden.Password = _settings.Token;
        SelectRefresh(_settings.RefreshMinutes);
        ChkNotify.IsChecked = _settings.ShowUpdateNotifications;
        ChkTray.IsChecked = _settings.MinimizeToTray;
        ChkStartup.IsChecked = _service.IsStartupEnabled() || _settings.StartWithWindows;
        _refreshSeconds = Math.Max(1, _settings.RefreshMinutes) * 60;
        UpdateDomainSuffixText();
    }

    private void SelectRefresh(int minutes)
    {
        var items = new[] { 1, 5, 10, 15, 30, 60 };
        var idx = Array.IndexOf(items, minutes);
        CboRefresh.SelectedIndex = idx >= 0 ? idx : 1;
    }

    private int SelectedRefreshMinutes()
    {
        return CboRefresh.SelectedIndex switch
        {
            0 => 1,
            1 => 5,
            2 => 10,
            3 => 15,
            4 => 30,
            5 => 60,
            _ => 5
        };
    }

    private void Timer_Tick(object? sender, EventArgs e)
    {
        _secondsElapsed++;
        UpdateCountdownText();
        if (_settings.IsConfigured && !_isUpdating && _secondsElapsed >= RefreshSeconds)
        {
            _secondsElapsed = 0;
            _ = RunUpdateCycleAsync();
        }
    }

    private void UpdateCountdownText()
    {
        if (!_settings.IsConfigured)
        {
            TxtNextUpdate.Text = "—";
            return;
        }
        var remaining = Math.Max(0, RefreshSeconds - _secondsElapsed);
        var ts = TimeSpan.FromSeconds(remaining);
        TxtNextUpdate.Text = ts.TotalHours >= 1
            ? $"{(int)ts.TotalHours}h {ts.Minutes}m {ts.Seconds}s"
            : $"{ts.Minutes}m {ts.Seconds}s";
    }

    private async Task RunUpdateCycleAsync(bool showForceFeedback = false)
    {
        if (!_settings.IsConfigured)
        {
            SetStatus("Not configured", "good", "Enter your domain & token and click Save & Apply.");
            return;
        }

        _isUpdating = true;
        SetStatus("Checking…", "busy", "Contacting IP providers…");
        Log("Checking for IP changes…");

        _publicIp = await _service.GetPublicIpAsync();
        TxtPublicIp.Text = string.IsNullOrEmpty(_publicIp) ? "Unknown" : _publicIp;
        TxtPublicIpMeta.Text = DateTime.Now.ToString("HH:mm:ss");

        var domains = _settings.Domains;
        var resolved = await Task.WhenAll(domains.Select(d => _service.ResolveDuckDnsIpAsync(d)));
        var current = domains.Zip(resolved, (d, ip) => (Domain: d, Ip: ip)).ToList();
        ShowDuckDnsIps(current);

        if (string.IsNullOrEmpty(_publicIp))
        {
            SetStatus("IP lookup failed", "bad", "Could not reach any IP provider.");
            Log("! Could not determine public IP.");
            _isUpdating = false;
            return;
        }

        // Force Update sends every domain; a normal cycle sends only those that are out of date.
        var toUpdate = current
            .Where(c => showForceFeedback || c.Ip != _publicIp)
            .Select(c => c.Domain)
            .ToList();

        if (toUpdate.Count == 0)
        {
            _lastUpdate = DateTime.Now;
            SetStatus("Up to date", "good", domains.Count == 1
                ? "DuckDNS already points to your current IP."
                : $"All {domains.Count} domains already point to your current IP.");
            TxtLastUpdate.Text = _lastUpdate.ToString("HH:mm:ss");
            Log("No update needed — IP unchanged: " + _publicIp);
            _isUpdating = false;
            return;
        }

        var names = string.Join(", ", toUpdate);
        var result = await _service.UpdateAsync(toUpdate, _settings.Token, _publicIp);
        switch (result)
        {
            case UpdateResult.Ok:
                _lastUpdate = DateTime.Now;
                _lastError = null;
                TxtLastUpdate.Text = _lastUpdate.ToString("HH:mm:ss");
                SetStatus("Synced", "good", $"Updated {names} to {_publicIp}.");
                Log($"Updated {names} → {_publicIp}");
                ShowDuckDnsIps(current.Select(c => toUpdate.Contains(c.Domain) ? (c.Domain, _publicIp) : c).ToList());
                if (_settings.ShowUpdateNotifications)
                    _tray.ShowBalloon("DuckDNS Updated", $"{names} now point{(toUpdate.Count == 1 ? "s" : "")} to {_publicIp}.");
                break;
            case UpdateResult.InvalidCredentials:
                _lastError = DateTime.Now;
                SetStatus("Credentials invalid", "bad", toUpdate.Count == 1
                    ? "Domain or token is wrong. Open Settings and fix it."
                    : $"DuckDNS refused the update for {names}. Check that every domain belongs to this token.");
                Log($"! DuckDNS rejected the update for {names} (KO).");
                if (_settings.ShowUpdateNotifications)
                    _tray.ShowBalloon("DuckDNS Error", "Invalid domain or token!", System.Windows.Forms.ToolTipIcon.Warning);
                break;
            default:
                _lastError = DateTime.Now;
                SetStatus("Offline", "bad", "Could not reach DuckDNS.org. Will retry on next cycle.");
                Log("! Could not reach DuckDNS.org.");
                break;
        }
        _isUpdating = false;

        if (showForceFeedback)
        {
            _tray.ShowBalloon("DuckDNS Updater", "Force update finished.");
        }
    }

    private static string FullName(string domain) => domain + ".duckdns.org";

    /// <summary>Shows the DuckDNS IP card: one IP when all domains agree, plus a line per domain.</summary>
    private void ShowDuckDnsIps(IReadOnlyList<(string Domain, string Ip)> current)
    {
        var distinct = current.Select(c => c.Ip).Distinct().ToList();
        TxtDuckDnsIp.Text = distinct.Count == 1
            ? (string.IsNullOrEmpty(distinct[0]) ? "Unresolved" : distinct[0])
            : "Mixed";
        _duckDnsIp = distinct.Count == 1 ? distinct[0] : "";

        TxtDuckDnsDomain.Text = current.Count == 1
            ? FullName(current[0].Domain)
            : string.Join(Environment.NewLine, current.Select(c =>
            {
                var ok = !string.IsNullOrEmpty(c.Ip) && c.Ip == _publicIp;
                var ip = string.IsNullOrEmpty(c.Ip) ? "unresolved" : c.Ip;
                return $"{(ok ? "✓" : "✗")}  {FullName(c.Domain)}  →  {ip}";
            }));
    }

    private void UpdateDomainSuffixText()
    {
        var domains = _settings.Domains;
        TxtDomainSuffix.Text = domains.Count == 0
            ? "Full address: myhostname.duckdns.org  (type just the subdomain; separate several with commas)"
            : (domains.Count == 1 ? "Full address: " : "Full addresses: ")
              + string.Join(", ", domains.Select(FullName))
              + "  (separate several with commas)";
    }

    private void SetStatus(string text, string kind, string detail)
    {
        StatusPill.Text = text.ToUpperInvariant();
        TxtStatusDetail.Text = detail;
        _lastResultDetail = detail;

        var color = kind switch
        {
            "good" => (System.Windows.Media.Brush)new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x3D, 0xDC, 0x84)),
            "bad" => (System.Windows.Media.Brush)new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xFF, 0x5A, 0x5F)),
            "busy" => (System.Windows.Media.Brush)new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xFF, 0xC9, 0x3C)),
            _ => (System.Windows.Media.Brush)new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xA0, 0xA0, 0xAE))
        };
        StatusPill.Foreground = color;
        _tray.SetStatusText("DuckDNS Updater — " + text);
    }

    private void Log(string message)
    {
        var entry = $"[{DateTime.Now:HH:mm:ss}] {message}";
        _activity.Insert(0, entry);
        while (_activity.Count > 50) _activity.RemoveAt(_activity.Count - 1);
    }

    // ---------- UI handlers ----------

    private void TitleBar_OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }

    private void Minimize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        if (_settings.MinimizeToTray)
        {
            Hide();
            _tray.ShowBalloon("DuckDNS Updater", "Still running in the system tray. Right-click the duck to quit.", System.Windows.Forms.ToolTipIcon.Info);
        }
        else
        {
            App.Current.Shutdown();
        }
    }

    private void ToggleToken_Click(object sender, RoutedEventArgs e)
    {
        if (TxtToken.Visibility == Visibility.Visible)
        {
            TxtTokenHidden.Password = TxtToken.Text;
            TxtToken.Visibility = Visibility.Collapsed;
            TxtTokenHidden.Visibility = Visibility.Visible;
        }
        else
        {
            TxtToken.Text = TxtTokenHidden.Password;
            TxtToken.Visibility = Visibility.Visible;
            TxtTokenHidden.Visibility = Visibility.Collapsed;
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var domains = AppSettings.ParseDomains(TxtDomain.Text);
        var token = TxtToken.Visibility == Visibility.Visible ? TxtToken.Text.Trim() : TxtTokenHidden.Password.Trim();

        if (domains.Count == 0 || token.Length == 0)
        {
            System.Windows.MessageBox.Show(this, "Please enter at least one DuckDNS domain and your token.", "Missing settings",
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
            return;
        }

        _settings.Domain = string.Join(", ", domains);
        _settings.Token = token;
        _settings.RefreshMinutes = SelectedRefreshMinutes();
        _settings.ShowUpdateNotifications = ChkNotify.IsChecked == true;
        _settings.MinimizeToTray = ChkTray.IsChecked == true;
        _settings.StartWithWindows = ChkStartup.IsChecked == true;
        _settings.Save();
        _service.SetStartup(_settings.StartWithWindows);

        _secondsElapsed = 0;
        _refreshSeconds = _settings.RefreshMinutes * 60;
        TxtDomain.Text = _settings.Domain;
        UpdateDomainSuffixText();
        Log($"Settings saved ({domains.Count} domain{(domains.Count == 1 ? "" : "s")}).");

        _ = RunUpdateCycleAsync();
    }

    private void ChkStartup_Changed(object sender, RoutedEventArgs e)
    {
        _settings.StartWithWindows = ChkStartup.IsChecked == true;
        _settings.Save();
        _service.SetStartup(_settings.StartWithWindows);
        Log($"Start with Windows {(ChkStartup.IsChecked == true ? "enabled" : "disabled")}.");
    }

    private async void ForceUpdate_Click(object sender, RoutedEventArgs e)
    {
        BtnForce.IsEnabled = false;
        try
        {
            _secondsElapsed = 0;
            await RunUpdateCycleAsync(showForceFeedback: true);
        }
        finally
        {
            BtnForce.IsEnabled = true;
        }
    }

    public void ForceUpdateFromTray()
    {
        Show();
        Activate();
        _ = RunUpdateCycleAsync(showForceFeedback: true);
    }

    public string GetFullDomain()
    {
        return _settings.IsConfigured ? string.Join(", ", _settings.Domains.Select(FullName)) : "";
    }

    public void ShowMyIpDialog(string ip)
    {
        Show();
        Activate();
        var dialog = new IpDialog(ip) { Owner = this };
        dialog.ShowDialog();
    }

    private void CopyPublicIp_Click(object sender, RoutedEventArgs e)
    {
        var ip = TxtPublicIp.Text;
        if (string.IsNullOrEmpty(ip) || ip == "-" || ip == "Unknown") return;
        System.Windows.Clipboard.SetText(ip);
        ShowCopyFeedback(BtnCopyIp);
    }

    private void CopyDomain_Click(object sender, RoutedEventArgs e)
    {
        var domain = GetFullDomain();
        if (string.IsNullOrEmpty(domain)) return;
        System.Windows.Clipboard.SetText(domain);
        ShowCopyFeedback(BtnCopyDomain);
    }

    private static void ShowCopyFeedback(System.Windows.Controls.Button btn)
    {
        var original = btn.Content as string ?? "Copy";
        btn.Content = "Copied!";
        btn.IsEnabled = false;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
        timer.Tick += (_, _) =>
        {
            btn.Content = original;
            btn.IsEnabled = true;
            timer.Stop();
        };
        timer.Start();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (_settings.MinimizeToTray)
        {
            e.Cancel = true;
            Hide();
            _tray.ShowBalloon("DuckDNS Updater", "Still running in the system tray. Right-click the duck to quit.", System.Windows.Forms.ToolTipIcon.Info);
            return;
        }
        base.OnClosing(e);
    }
}