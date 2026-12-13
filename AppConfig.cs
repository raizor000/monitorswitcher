using System.Text.Json;

namespace MonitorSwitcher;

public sealed class DisplayPreset
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "New Preset";
    public uint HotkeyModifiers { get; set; }
    public uint HotkeyKey { get; set; }
    public string HotkeyText { get; set; } = "";
    public List<PresetMonitorConfig> Monitors { get; set; } = new();
}

public sealed class AppConfig
{
    public List<DisplayPreset> Presets { get; set; } = new();
    public bool StagedApply { get; set; } = true;
    public int StageDelayMs { get; set; } = 450;
    public bool ConfirmBeforeKeep { get; set; } = false;
    public string? LastAppliedPresetId { get; set; }
    public string Language { get; set; } = "en";
    public string Theme { get; set; } = "dark";

    private static string ConfigDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MonitorSwitcher");

    private static string ConfigPath => Path.Combine(ConfigDir, "config.json");

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true
    };

    public static AppConfig Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                string json = File.ReadAllText(ConfigPath);
                return JsonSerializer.Deserialize<AppConfig>(json, JsonOpts) ?? new AppConfig();
            }
        }
        catch
        {
            // Fallback to default config if corrupted
        }
        return new AppConfig();
    }

    public void Save()
    {
        Directory.CreateDirectory(ConfigDir);
        string json = JsonSerializer.Serialize(this, JsonOpts);
        File.WriteAllText(ConfigPath, json);
    }
}
