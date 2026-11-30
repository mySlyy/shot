using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SlyyShot.Core;

/// <summary>
/// User settings (spec 001 "Settings"), stored as JSON in %APPDATA%\SlyyShot\settings.json.
/// Keys match the Mac app's UserDefaults keys. Missing values = defaults.
/// </summary>
public sealed class SettingsData
{
    /// <summary>Where shots are saved; null = Pictures\Slyy Shot.</summary>
    [JsonPropertyName("folder")] public string? Folder { get; set; }
    [JsonPropertyName("copyToClipboard")] public bool CopyToClipboard { get; set; } = true;
    [JsonPropertyName("playSound")] public bool PlaySound { get; set; } = true;
    [JsonPropertyName("openEditor")] public bool OpenEditor { get; set; }
    [JsonPropertyName("autoUpdate")] public bool AutoUpdate { get; set; } = true;
    [JsonPropertyName("lastShotNumber")] public int LastShotNumber { get; set; }
    [JsonPropertyName("resizePercent")] public int ResizePercent { get; set; } = 75;
    [JsonPropertyName("skippedVersion")] public string? SkippedVersion { get; set; }
    [JsonPropertyName("shortcutsHintShown")] public bool ShortcutsHintShown { get; set; }
    [JsonPropertyName("cleanupAskedVersion")] public string? CleanupAskedVersion { get; set; }
    /// <summary>OPT-05: Launch at Login default (on) applied once on a new install.</summary>
    [JsonPropertyName("launchAtLoginDefaultApplied")] public bool LaunchAtLoginDefaultApplied { get; set; }

    /// <summary>
    /// SC-07: per action name; key missing = default, value null = removed by the user.
    /// </summary>
    [JsonPropertyName("shortcuts")] public Dictionary<string, Shortcut?> Shortcuts { get; set; } = new();

    public Shortcut? ShortcutFor(ShortcutAction a) =>
        Shortcuts.TryGetValue(a.ToString(), out var s) ? s : ShortcutDefaults.Default(a);

    public static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    /// <summary>Reads the file; unreadable or missing = defaults (never throws).</summary>
    public static SettingsData Load(string path)
    {
        try
        {
            if (File.Exists(path)) return JsonSerializer.Deserialize<SettingsData>(File.ReadAllText(path), Json) ?? new SettingsData();
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { }
        return new SettingsData();
    }

    /// <summary>Atomic write: temp file, then replace.</summary>
    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json));
        File.Move(tmp, path, overwrite: true);
    }
}
