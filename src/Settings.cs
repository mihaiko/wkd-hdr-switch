// settings.json read/write. Atomic-ish: write to a .tmp first, then File.Move
// to replace, so a crash mid-write can't corrupt the existing file.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace WkdHdrSwitch;

public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 1;
    public List<string> MonitorOrder { get; set; } = new();
    public Dictionary<string, string> MonitorAliases { get; set; } = new();
    public List<HotkeyBinding> Hotkeys { get; set; } = new();
}

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    Converters = new[]
    {
        typeof(JsonStringEnumConverter<HdrAction>),
        typeof(JsonStringEnumConverter<BindingKind>),
        typeof(JsonStringEnumConverter<Keys>),
    })]
[JsonSerializable(typeof(AppSettings))]
internal partial class SettingsJsonContext : JsonSerializerContext { }

public static class SettingsStore
{
    public static string DataDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WkdHdrSwitch");

    private static string FilePath        => Path.Combine(DataDir, "settings.json");
    private static string FirstRunMarker  => Path.Combine(DataDir, ".first-run-done");

    public static AppSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new AppSettings();
            var json = File.ReadAllText(FilePath);
            var s = JsonSerializer.Deserialize(json, SettingsJsonContext.Default.AppSettings);
            return s ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public static void Save(AppSettings settings)
    {
        Directory.CreateDirectory(DataDir);
        var json = JsonSerializer.Serialize(settings, SettingsJsonContext.Default.AppSettings);
        var temp = FilePath + ".tmp";
        File.WriteAllText(temp, json);
        File.Move(temp, FilePath, overwrite: true);
    }

    public static bool WasEverConfigured() => File.Exists(FirstRunMarker);

    public static void MarkConfigured()
    {
        Directory.CreateDirectory(DataDir);
        File.WriteAllText(FirstRunMarker, DateTime.UtcNow.ToString("O"));
    }
}
