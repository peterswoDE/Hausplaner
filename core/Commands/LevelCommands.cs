using Hausplaner.Core.Model;

namespace Hausplaner.Core.Commands;

/// <summary>
/// Base for commands that change the list of levels or their heights. Captures name and heights of all levels plus
/// the list order, so undo restores exactly; levels above an edited one are re-stacked (<see cref="Project.Restack"/>).
/// </summary>
public abstract class ProjectLevelsCommand(Project project) : ICommand
{
    private State? _before;
    private State? _after;

    protected Project Project => project;
    public string? LevelId => null; // affects the whole project (all levels may move)
    public abstract string Description { get; }

    public bool Do()
    {
        if (_after is not null)
        {
            _after.Restore(project);
            return true;
        }
        var before = State.Capture(project);
        if (!Apply())
        {
            before.Restore(project);
            return false;
        }
        project.Restack();
        var after = State.Capture(project);
        if (after.SameAs(before))
        {
            before.Restore(project);
            return false;
        }
        (_before, _after) = (before, after);
        return true;
    }

    public void Undo() => (_before ?? throw new InvalidOperationException("Command was not executed.")).Restore(project);

    protected abstract bool Apply();

    private sealed record LevelProps(Level Level, string Name, int Elevation, int WallHeight, int SlabThickness);

    private sealed record State(LevelProps[] Levels)
    {
        public static State Capture(Project p) =>
            new(p.Levels.Select(l => new LevelProps(l, l.Name, l.Elevation, l.WallHeight, l.SlabThickness)).ToArray());

        public void Restore(Project p)
        {
            foreach (var l in p.Levels.ToList()) p.RemoveLevel(l);
            foreach (var props in Levels)
            {
                var l = props.Level;
                (l.Name, l.Elevation, l.WallHeight, l.SlabThickness) = (props.Name, props.Elevation, props.WallHeight, props.SlabThickness);
                p.AddLevel(l);
            }
        }

        public bool SameAs(State other) => Levels.SequenceEqual(other.Levels);
    }
}

/// <summary>
/// Adds a storey on top of the house. It starts at the top of the level below and takes over that level's
/// exterior and load-bearing walls (docs/03-datenmodell.md → Level); everything else is drawn anew.
/// </summary>
public sealed class AddLevelCommand(Project project) : ProjectLevelsCommand(project)
{
    public override string Description => "Geschoss anlegen";

    /// <summary>Id of the new level (after a successful <see cref="ICommand.Do"/>).</summary>
    public string? NewLevelId { get; private set; }

    protected override bool Apply()
    {
        var below = Project.Levels[^1];
        var level = new Level(Project.NewLevelId())
        {
            Name = NextName(Project), WallHeight = below.WallHeight, SlabThickness = below.SlabThickness,
        };
        CopyOuterWalls(below, level);
        Project.AddLevel(level);
        NewLevelId = level.Id;
        return true;
    }

    /// <summary>Copies the exterior and load-bearing walls of <paramref name="from"/> into the empty level <paramref name="to"/>.</summary>
    internal static void CopyOuterWalls(Level from, Level to)
    {
        var exterior = ExteriorWalls(from);
        foreach (var w in from.Walls.Where(w => w.LoadBearing || exterior.Contains(w.Id)))
        {
            var a = from.GetNode(w.A).Position;
            var b = from.GetNode(w.B).Position;
            to.WallList.Add(new Wall(to.NewId("w"), LevelEditCommand.NodeAt(to, a), LevelEditCommand.NodeAt(to, b),
                w.Thickness, LoadBearing: w.LoadBearing, Align: w.Align, Locked: w.Locked, Material: w.Material, Bias: w.Bias));
        }
        Geometry.WallGraph.Normalize(to);
        Geometry.WallGraph.MergeCollinear(to);
    }

    /// <summary>Walls with a room on exactly one side: the outer walls of the house (and of inner courtyards).</summary>
    internal static HashSet<string> ExteriorWalls(Level level)
    {
        var rooms = Geometry.RoomDetection.Detect(level);
        var result = new HashSet<string>();
        foreach (var w in level.Walls)
        {
            var a = level.GetNode(w.A).Position.ToPointD();
            var b = level.GetNode(w.B).Position.ToPointD();
            var d = b - a;
            var length = Math.Sqrt(d.X * d.X + d.Y * d.Y);
            if (length < 1) continue;
            var mid = (a + b) * 0.5;
            var n = new Geometry.PointD(-d.Y / length * 10, d.X / length * 10);
            var left = rooms.Any(r => Geometry.Polygons.Contains(r.Axis, mid + n));
            var right = rooms.Any(r => Geometry.Polygons.Contains(r.Axis, mid - n));
            if (left != right) result.Add(w.Id);
        }
        return result;
    }

    /// <summary>EG → OG → 2. OG → 3. OG …</summary>
    private static string NextName(Project project)
    {
        var count = project.Levels.Count(l => !project.IsBasement(l)); // above-ground levels below the new one
        var names = project.Levels.Select(l => l.Name).ToHashSet();
        var name = count == 1 ? "OG" : $"{count}. OG";
        for (var i = count + 1; names.Contains(name); i++) name = $"{i}. OG";
        return name;
    }
}

/// <summary>
/// Adds a basement below the lowest level (KG, 2. KG …). It ends where the level above starts and takes over that
/// level's exterior and load-bearing walls; the ground floor keeps its elevation.
/// </summary>
public sealed class AddBasementCommand(Project project) : ProjectLevelsCommand(project)
{
    public override string Description => "Keller anlegen";

    /// <summary>Id of the new level (after a successful <see cref="ICommand.Do"/>).</summary>
    public string? NewLevelId { get; private set; }

    protected override bool Apply()
    {
        var above = Project.Levels[0];
        var basements = Project.Levels.Count(Project.IsBasement);
        var names = Project.Levels.Select(l => l.Name).ToHashSet();
        var name = basements == 0 ? "KG" : $"{basements + 1}. KG";
        for (var n = basements + 2; names.Contains(name); n++) name = $"{n}. KG";
        var level = new Level(Project.NewLevelId())
        {
            Name = name, WallHeight = above.WallHeight, SlabThickness = above.SlabThickness,
        };
        level.Elevation = above.Elevation - level.WallHeight - level.SlabThickness;
        AddLevelCommand.CopyOuterWalls(above, level);
        Project.InsertLevel(0, level);
        NewLevelId = level.Id;
        return true;
    }
}

/// <summary>Deletes a storey with everything on it; the levels above move down. The last level cannot be deleted.</summary>
public sealed class DeleteLevelCommand(Project project, string levelId) : ProjectLevelsCommand(project)
{
    public override string Description => "Geschoss löschen";

    protected override bool Apply()
    {
        if (Project.Levels.Count <= 1 || Project.Levels.FirstOrDefault(l => l.Id == levelId) is not { } level) return false;
        var wasGround = level == Project.GroundLevel;
        var i = Project.RemoveLevel(level);
        // Deleting the ground floor: the level above (or else the one below) becomes the ground floor.
        if (wasGround) Project.Levels[Math.Min(i, Project.Levels.Count - 1)].Elevation = level.Elevation;
        return true;
    }
}

/// <summary>Renames a storey or changes its wall height / slab thickness; levels above are re-stacked.</summary>
public sealed class SetLevelCommand(Project project, string levelId, string? name = null, int? wallHeight = null, int? slabThickness = null)
    : ProjectLevelsCommand(project)
{
    public override string Description => name is not null ? "Geschoss umbenennen" : "Geschosshöhe ändern";

    protected override bool Apply()
    {
        var level = Project.GetLevel(levelId);
        if (wallHeight is <= 0 || slabThickness is < 0) return false;
        if (name is not null && string.IsNullOrWhiteSpace(name)) return false;
        level.Name = name?.Trim() ?? level.Name;
        level.WallHeight = wallHeight ?? level.WallHeight;
        level.SlabThickness = slabThickness ?? level.SlabThickness;
        return true;
    }
}
