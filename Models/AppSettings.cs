using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DuckDnsUpdater.Models;

public class AppSettings
{
    /// <summary>
    /// One or more DuckDNS subdomains, separated by commas (e.g. "vidlab, audiolab").
    /// Kept as a single string so settings files from older versions load unchanged.
    /// </summary>
    public string Domain { get; set; } = "";
    public string Token { get; set; } = "";
    public int RefreshMinutes { get; set; } = 5;
    public bool ShowUpdateNotifications { get; set; } = true;
    public bool MinimizeToTray { get; set; } = true;
    public bool StartWithWindows { get; set; } = false;

    [JsonIgnore]
    public string ConfigPath { get; private set; } = "";

    [JsonIgnore]
    public IReadOnlyList<string> Domains => ParseDomains(Domain);

    [JsonIgnore]
    public bool IsConfigured => Domains.Count > 0 && Token.Trim().Length > 0;

    /// <summary>
    /// Turns "vidlab, audiolab.duckdns.org; other" into ["vidlab", "audiolab", "other"].
    /// </summary>
    public static IReadOnlyList<string> ParseDomains(string text)
    {
        return text
            .Split(new[] { ',', ';', ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(d => d.Trim().TrimEnd('.').ToLowerInvariant())
            .Select(d => d.EndsWith(".duckdns.org") ? d[..^".duckdns.org".Length] : d)
            .Where(d => d.Length > 0)
            .Distinct()
            .ToList();
    }

    public static AppSettings Load()
    {
        var path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "DuckDnsUpdater", "settings.json");

        try
        {
            if (File.Exists(path))
            {
                var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), JsonOpts);
                if (s != null)
                {
                    s.ConfigPath = path;
                    return s;
                }
            }
        }
        catch
        {
            // corrupted config -> start fresh
        }

        return new AppSettings { ConfigPath = path };
    }

    public void Save()
    {
        try
        {
            var dir = Path.GetDirectoryName(ConfigPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(ConfigPath, JsonSerializer.Serialize(this, JsonOpts));
        }
        catch
        {
            // ignore persistence failures
        }
    }

    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };
}