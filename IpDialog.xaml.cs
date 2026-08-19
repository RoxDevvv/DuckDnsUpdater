using System.Windows;
using System.Windows.Threading;

namespace DuckDnsUpdater;

public partial class IpDialog : Window
{
    private readonly string _ip;

    public IpDialog(string ip)
    {
        InitializeComponent();
        _ip = ip;
        TxtIp.Text = string.IsNullOrEmpty(ip) ? "Unavailable" : ip;
        BtnCopy.IsEnabled = !string.IsNullOrEmpty(ip);
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        System.Windows.Clipboard.SetText(_ip);
        TxtHint.Text = "Copied to clipboard!";
        TxtHint.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x3D, 0xDC, 0x84));

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.4) };
        timer.Tick += (_, _) =>
        {
            TxtHint.Text = " ";
            timer.Stop();
        };
        timer.Start();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }
}