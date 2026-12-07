using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Commands;

/// <summary>
/// Base for commands that edit a level's wall graph. The first <see cref="Do"/> applies the edit,
/// normalizes the graph (splits, merges, see <see cref="WallGraph"/>) and stores before/after snapshots;
/// undo and redo restore those snapshots, so ids stay stable.
/// </summary>
public abstract class LevelEditCommand : ICommand
{
    private readonly Project _project;
    private LevelGeometry? _before;
    private LevelGeometry? _after;

    protected LevelEditCommand(Project project, string levelId)
    {
        _project = project;
        LevelId = levelId;
    }

    public string? LevelId { get; }
    public abstract string Description { get; }

    public bool Do()
    {
        var level = _project.GetLevel(LevelId!);
        if (_after is not null)
        {
            level.Restore(_after);
            return true;
        }

        var before = level.Capture();
        if (!Apply(level))
        {
            level.Restore(before);
            return false;
        }
        WallGraph.Normalize(level);
        var after = level.Capture();
        if (after.SameAs(before))
        {
            level.Restore(before);
            return false;
        }
        _before = before;
        _after = after;
        return true;
    }

    public void Undo()
    {
        if (_before is null) throw new InvalidOperationException("Command was not executed.");
        _project.GetLevel(LevelId!).Restore(_before);
    }

    /// <summary>Applies the raw edit. Return false to abort without changes.</summary>
    protected abstract bool Apply(Level level);

    protected static string NodeAt(Level level, Point2 p)
    {
        var existing = level.NodeList.Find(n => n.Position == p);
        if (existing is not null) return existing.Id;
        var node = new WallNode(level.NewId("n"), p.X, p.Y);
        level.NodeList.Add(node);
        return node.Id;
    }
}
