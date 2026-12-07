using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Commands;

/// <summary>Draws a pipe run (two or more points) or places a downpipe (one point).</summary>
public sealed class AddPipeCommand(Project project, string levelId, PipeKind kind, IReadOnlyList<Point2> path)
    : LevelEditCommand(project, levelId)
{
    private readonly Point2[] _path = path.ToArray();

    public override string Description => _path.Length == 1 ? "Fallleitung setzen" : "Leitung zeichnen";

    public string? PipeId { get; private set; }

    protected override bool Apply(Level level)
    {
        if (Pipe.Validate(kind, _path) is not null) return false;
        var pipe = new Pipe(level.NewId("p"), kind, _path);
        PipeId = pipe.Id;
        level.PipeList.Add(pipe);
        return true;
    }
}

/// <summary>Changes what a pipe carries.</summary>
public sealed class SetPipeKindCommand(Project project, string levelId, string pipeId, PipeKind kind)
    : LevelEditCommand(project, levelId)
{
    public override string Description => "Leitungsart ändern";

    protected override bool Apply(Level level)
    {
        var i = level.PipeList.FindIndex(p => p.Id == pipeId);
        if (i < 0 || !Enum.IsDefined(kind)) return false;
        level.PipeList[i] = level.PipeList[i] with { Kind = kind };
        return true;
    }
}

/// <summary>Moves a whole pipe by an offset.</summary>
public sealed class MovePipeCommand(Project project, string levelId, string pipeId, Point2 offset)
    : LevelEditCommand(project, levelId)
{
    public override string Description => "Leitung verschieben";

    protected override bool Apply(Level level)
    {
        var i = level.PipeList.FindIndex(p => p.Id == pipeId);
        if (i < 0 || offset == new Point2(0, 0)) return false;
        var pipe = level.PipeList[i];
        level.PipeList[i] = pipe with { Path = pipe.Path.Select(p => p + offset).ToArray() };
        return true;
    }
}
