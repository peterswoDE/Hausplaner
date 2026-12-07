using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Tests;

/// <summary>Small fixture: a project with one level and a command stack.</summary>
internal sealed class Plan
{
    public Project Project { get; } = Project.CreateNew();
    public CommandStack Stack { get; } = new();
    public Level Level => Project.Levels[0];

    public bool Wall(int x1, int y1, int x2, int y2, int thickness = 240) =>
        Stack.Execute(new AddWallCommand(Project, Level.Id, new Point2(x1, y1), new Point2(x2, y2), thickness));

    public WallNode Node(int x, int y) => Level.Nodes.Single(n => n.X == x && n.Y == y);

    public bool HasWall(int x1, int y1, int x2, int y2) => Level.Walls.Any(w =>
    {
        var a = Level.GetNode(w.A).Position;
        var b = Level.GetNode(w.B).Position;
        var p = new Point2(x1, y1);
        var q = new Point2(x2, y2);
        return (a == p && b == q) || (a == q && b == p);
    });

    /// <summary>Checks the graph invariants of docs/03-datenmodell.md.</summary>
    public void AssertInvariants()
    {
        var level = Level;
        Assert.Equal(level.Nodes.Count, level.Nodes.Select(n => n.Position).Distinct().Count());
        Assert.Equal(level.Nodes.Count, level.Nodes.Select(n => n.Id).Distinct().Count());
        Assert.Equal(level.Walls.Count, level.Walls.Select(w => w.Id).Distinct().Count());
        foreach (var w in level.Walls)
        {
            Assert.NotEqual(level.GetNode(w.A).Position, level.GetNode(w.B).Position);
        }
        Assert.All(level.Nodes, n => Assert.Contains(level.Walls, w => w.Touches(n.Id)));
        var pairs = level.Walls.Select(w => string.CompareOrdinal(w.A, w.B) < 0 ? (w.A, w.B) : (w.B, w.A)).ToList();
        Assert.Equal(pairs.Count, pairs.Distinct().Count());
        for (var i = 0; i < level.Walls.Count; i++)
        for (var j = i + 1; j < level.Walls.Count; j++)
        {
            var w1 = level.Walls[i];
            var w2 = level.Walls[j];
            Assert.False(SegmentMath.ProperlyIntersect(
                level.GetNode(w1.A).Position, level.GetNode(w1.B).Position,
                level.GetNode(w2.A).Position, level.GetNode(w2.B).Position), $"{w1.Id} crosses {w2.Id}");
        }
    }
}

internal static class PlanExtensions
{
    public static bool HasWallId(this Plan plan, string wallId, int x1, int y1, int x2, int y2)
    {
        var w = plan.Level.FindWall(wallId)!;
        var a = plan.Level.GetNode(w.A);
        var b = plan.Level.GetNode(w.B);
        return (a.X == x1 && a.Y == y1 && b.X == x2 && b.Y == y2) || (a.X == x2 && a.Y == y2 && b.X == x1 && b.Y == y1);
    }
}

internal static class PlanShapes
{
    /// <summary>Closed rectangle of four walls.</summary>
    public static void Rect(this Plan plan, int x1, int y1, int x2, int y2, int thickness = 240)
    {
        plan.Wall(x1, y1, x2, y1, thickness);
        plan.Wall(x2, y1, x2, y2, thickness);
        plan.Wall(x2, y2, x1, y2, thickness);
        plan.Wall(x1, y2, x1, y1, thickness);
    }
}

internal static class PlanZones
{
    /// <summary>Adds a rectangular floor zone and returns its id.</summary>
    public static string Zone(this Plan plan, int x1, int y1, int x2, int y2, int height,
        Hausplaner.Core.Model.EdgeStyle style = Hausplaner.Core.Model.EdgeStyle.Steps)
    {
        var cmd = new Hausplaner.Core.Commands.AddFloorZoneCommand(plan.Project, plan.Level.Id,
            [new(x1, y1), new(x2, y1), new(x2, y2), new(x1, y2)], height, style);
        Assert.True(plan.Stack.Execute(cmd));
        return cmd.ZoneId!;
    }

    public static IReadOnlyList<Hausplaner.Core.Geometry.RoomFloor> Floors(this Plan plan) =>
        Hausplaner.Core.Geometry.FloorLayout.ComputeAll(
            Hausplaner.Core.Geometry.RoomDetection.Detect(plan.Level), plan.Level, plan.Project.Settings);
}

internal static class PlanOpenings
{
    /// <summary>The wall between two points (either direction).</summary>
    public static Wall WallBetween(this Plan plan, int x1, int y1, int x2, int y2)
    {
        var a = plan.Node(x1, y1).Id;
        var b = plan.Node(x2, y2).Id;
        return plan.Level.Walls.Single(w => (w.A == a && w.B == b) || (w.A == b && w.B == a));
    }

    public static string? Door(this Plan plan, Wall wall, int offset, int width = Opening.DefaultDoorWidth)
    {
        var cmd = new Hausplaner.Core.Commands.AddOpeningCommand(plan.Project, plan.Level.Id, wall.Id, OpeningKind.Door,
            offset, width, Opening.DefaultDoorHeight, 0);
        return plan.Stack.Execute(cmd) ? cmd.OpeningId : null;
    }

    public static string? Window(this Plan plan, Wall wall, int offset, int width = Opening.DefaultWindowWidth)
    {
        var cmd = new Hausplaner.Core.Commands.AddOpeningCommand(plan.Project, plan.Level.Id, wall.Id, OpeningKind.Window,
            offset, width, Opening.DefaultWindowHeight, Opening.DefaultWindowSill);
        return plan.Stack.Execute(cmd) ? cmd.OpeningId : null;
    }
}
