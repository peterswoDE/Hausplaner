namespace Hausplaner.Core.Model;

/// <summary>Root of a house design. All lengths in integer millimetres (see docs/03-datenmodell.md).</summary>
public sealed class Project
{
    public const int CurrentFormatVersion = 1;

    private readonly List<Level> _levels = new();

    public int FormatVersion { get; internal set; } = CurrentFormatVersion;
    public string Name { get; internal set; } = "Neues Haus";
    public ProjectSettings Settings { get; internal set; } = new();
    public IReadOnlyList<Level> Levels => _levels;

    /// <summary>Creates an empty project with a single ground floor ("EG").</summary>
    public static Project CreateNew()
    {
        var project = new Project();
        project._levels.Add(new Level("l_eg") { Name = "EG" });
        return project;
    }

    public Level GetLevel(string levelId) =>
        _levels.FirstOrDefault(l => l.Id == levelId)
        ?? throw new KeyNotFoundException($"Level '{levelId}' not found.");

    internal void AddLevel(Level level) => _levels.Add(level);
}
