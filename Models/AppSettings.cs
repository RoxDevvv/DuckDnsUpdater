using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DuckDnsUpdater.Models;

public class AppSettings
{
    public string Domain { get; set; } = "";
    public string Token { get; set; } = "";
    public int RefreshMinutes { get; set; } = 5;
    public bool ShowUpdateNotifications { get; set; } = true;
    public bool MinimizeToTray { get; set; } = true;
    public bool StartWithWindows { get; set; } = false;

    [JsonIgnore]
    public string ConfigPath { get; private set; } = "";

    [JsonIgnore]
    public bool IsConfigured => Domain.Trim().Length > 0 && Token.Trim().Length > 0;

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