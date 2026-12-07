using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Windows;

namespace DuckDnsUpdater.Services;

public enum UpdateResult
{
    Ok,
    InvalidCredentials,
    Unreachable
}

public class DuckDnsService
{
    private static readonly string[] IpProviders =
    {
        "https://api.ipify.org",
        "https://checkip.amazonaws.com",
        "https://icanhazip.com",
        "https://ifconfig.me/ip"
    };

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var handler = new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All };
        var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(12) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("DuckDnsUpdater/2.0");
        client.DefaultRequestHeaders.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true };
        return client;
    }

    public async Task<string> GetPublicIpAsync()
    {
        foreach (var provider in IpProviders)
        {
            try
            {
                var raw = (await Http.GetStringAsync(provider)).Trim();
                var match = Regex.Match(raw, @"\b(\d{1,3}(?:\.\d{1,3}){3})\b");
                if (match.Success)
                {
                    var ip = match.Groups[1].Value;
                    if (IsPublicIpv4(ip)) return ip;
                }
            }
            catch
            {
                // try next provider
            }
        }
        return "";
    }

    private static bool IsPublicIpv4(string ip)
    {
        if (IPAddress.TryParse(ip, out var parsed) is false || parsed.AddressFamily != AddressFamily.InterNetwork)
            return false;
        var bytes = parsed.GetAddressBytes();
        return bytes[0] != 10 &&
               !(bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) &&
               !(bytes[0] == 192 && bytes[1] == 168) &&
               !(bytes[0] == 127) &&
               !(bytes[0] == 0) &&
               bytes[0] != 169;
    }

    public async Task<string> ResolveDuckDnsIpAsync(string domain)
    {
        try
        {
            var host = domain.Trim().TrimEnd('.') + ".duckdns.org";
            var ips = await Dns.GetHostAddressesAsync(host);
            return ips.Where(a => a.AddressFamily == AddressFamily.InterNetwork)
                      .Select(a => a.ToString()).FirstOrDefault() ?? "";
        }
        catch
        {
            return "";
        }
    }

    /// <summary>
    /// Updates one or more domains in a single call (DuckDNS accepts a comma-separated list).
    /// </summary>
    public async Task<UpdateResult> UpdateAsync(IEnumerable<string> domains, string token, string ip)
    {
        var list = string.Join(",", domains.Select(d => Uri.EscapeDataString(d.Trim())));
        var url = $"https://www.duckdns.org/update?domains={list}&token={Uri.EscapeDataString(token.Trim())}&ip={Uri.EscapeDataString(ip)}";
        try
        {
            var body = (await Http.GetStringAsync(url)).Trim();
            if (body.Equals("OK", StringComparison.OrdinalIgnoreCase)) return UpdateResult.Ok;
            if (body.Equals("KO", StringComparison.OrdinalIgnoreCase)) return UpdateResult.InvalidCredentials;
            return UpdateResult.Unreachable;
        }
        catch
        {
            return UpdateResult.Unreachable;
        }
    }

    public bool IsStartupEnabled()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Run");
            var value = key?.GetValue("DuckDnsUpdater") as string;
            return !string.IsNullOrEmpty(value);
        }
        catch
        {
            return false;
        }
    }

    public void SetStartup(bool enabled)
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Run", true);
            if (key == null) return;
            if (enabled)
            {
                var exe = Environment.ProcessPath ?? "";
                key.SetValue("DuckDnsUpdater", $"\"{exe}\"");
            }
            else
            {
                key.DeleteValue("DuckDnsUpdater", false);
            }
        }
        catch
        {
            // ignore
        }
    }
}
