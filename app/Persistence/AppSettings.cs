using System.Text.Json;

namespace Hausplaner.App.Persistence;

/// <summary>
/// Settings of the app itself (not of a project), stored in %APPDATA%/Hausplaner/einstellungen.json:
/// the three wall thickness presets of the panel, the update check (docs/07-release.md), dimensions on/off and recent files.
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

    /// <summary>Exterior dimension chains and room sizes in the floor plan (and its export).</summary>
    public bool ShowDimensions { get; set; } = true;

    /// <summary>Recently opened or saved files, newest first.</summary>
    public List<string> RecentFiles { get; set; } = [];

    public const int MaxRecentFiles = 8;

    /// <summary>Puts a file at the top of <see cref="RecentFiles"/> and saves the settings.</summary>
    public void AddRecent(string path)
    {
        RecentFiles.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        RecentFiles.Insert(0, path);
        if (RecentFiles.Count > MaxRecentFiles) RecentFiles.RemoveRange(MaxRecentFiles, RecentFiles.Count - MaxRecentFiles);
        Save();
    }

    public void RemoveRecent(string path)
    {
        if (RecentFiles.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase)) > 0) Save();
    }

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
