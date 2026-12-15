using System.Text.Json;

namespace Hausplaner.App.Persistence;

/// <summary>
/// Settings of the app itself (not of a project), stored in %APPDATA%/Hausplaner/einstellungen.json:
/// the three wall thickness presets of the panel and the update check (docs/07-release.md).
/// </summary>
public sealed class AppSettings
{
    public static readonly int[] DefaultWallPresets = [240, 115, 365];

    public int[] WallPresets { get; set; } = [.. DefaultWallPresets];

    /// <summary>Look for a new version once a day after the start.</summary>
    public bool CheckForUpdates { get; set; } = true;

    /// <summary>Own manifest address instead of the built-in one (e.g. for testing); null = built-in.</summary>
    public string? UpdateUrl { get; set; }

    public DateTime? LastUpdateCheck { get; set; }

    /// <summary>Version the user chose to skip; the automatic check stays quiet about it.</summary>
    public string? SkippedVersion { get; set; }

    private static string FilePath =>
        Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData), "Hausplaner", "einstellungen.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath) && JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) is { } loaded
                && loaded.WallPresets is { Length: 3 } presets && presets.All(t => t is >= 50 and <= 1000))
                return loaded;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            Godot.GD.PushWarning($"Einstellungen nicht lesbar: {e.Message}");
        }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Godot.GD.PushWarning($"Einstellungen nicht gespeichert: {e.Message}");
        }
    }
}
