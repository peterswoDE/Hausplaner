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

    /// <summary>The level directly below in stacking order (list order = bottom to top), or null.</summary>
    public Level? LevelBelow(Level level)
    {
        var i = _levels.IndexOf(level);
        return i > 0 ? _levels[i - 1] : null;
    }

    /// <summary>The level directly above in stacking order, or null.</summary>
    public Level? LevelAbove(Level level)
    {
        var i = _levels.IndexOf(level);
        return i >= 0 && i < _levels.Count - 1 ? _levels[i + 1] : null;
    }

    public Level GetLevel(string levelId) =>
        _levels.FirstOrDefault(l => l.Id == levelId)
        ?? throw new KeyNotFoundException($"Level '{levelId}' not found.");

    internal void AddLevel(Level level) => _levels.Add(level);

    internal void InsertLevel(int index, Level level) => _levels.Insert(index, level);

    internal int RemoveLevel(Level level)
    {
        var i = _levels.IndexOf(level);
        _levels.RemoveAt(i);
        return i;
    }

    internal string NewLevelId()
    {
        for (var i = 1; ; i++)
            if (_levels.All(l => l.Id != $"l{i}")) return $"l{i}";
    }

    /// <summary>
    /// The ground floor: the lowest level at or above ±0 (basements lie below it). The terrain is built at its floor;
    /// stacking starts from it.
    /// </summary>
    public Level GroundLevel => _levels.FirstOrDefault(l => l.Elevation >= 0) ?? _levels[^1];

    /// <summary>Levels below the ground floor (basements).</summary>
    public bool IsBasement(Level level) => _levels.IndexOf(level) < _levels.IndexOf(GroundLevel);

    /// <summary>
    /// Stacks the levels around the ground floor, which keeps its elevation: each level above starts where the one below
    /// ends (elevation + wall height + slab), each basement ends where the one above starts.
    /// </summary>
    internal void Restack()
    {
        var g = _levels.IndexOf(GroundLevel);
        for (var i = g + 1; i < _levels.Count; i++)
            _levels[i].Elevation = _levels[i - 1].Elevation + _levels[i - 1].WallHeight + _levels[i - 1].SlabThickness;
        for (var i = g - 1; i >= 0; i--)
            _levels[i].Elevation = _levels[i + 1].Elevation - _levels[i].WallHeight - _levels[i].SlabThickness;
    }
}
