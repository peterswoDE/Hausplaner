using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Tests.Commands;

public class OpeningCommandTests
{
    [Fact]
    public void AddDoor_OnFreeWall_IsUndoable()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 5000, 0);
        var wall = plan.Level.Walls[0];

        var id = plan.Door(wall, 2000);

        var door = Assert.Single(plan.Level.Openings);
        Assert.Equal((id, wall.Id, 2000, OpeningKind.Door), (door.Id, door.WallId, door.Offset, door.Kind));
        plan.Stack.Undo();
        Assert.Empty(plan.Level.Openings);
        plan.Stack.Redo();
        Assert.Equal(id, plan.Level.Openings[0].Id);
    }

    [Fact]
    public void Offset_IsClampedClearOfJoiningWalls()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 4000, 3000, 240);
        var bottom = plan.WallBetween(0, 0, 4000, 0);

        plan.Door(bottom, 0);

        // Half the joining wall (120) plus half the door (443).
        var offset = plan.Level.Openings[0].Offset;
        var fromA = bottom.A == plan.Node(0, 0).Id ? offset : 4000 - offset;
        Assert.Equal(120 + 443, fromA);
    }

    [Fact]
    public void OverlappingOpening_IsRejected_NeighbourIsAllowed()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 6000, 0);
        var wall = plan.Level.Walls[0];
        plan.Window(wall, 2000);

        Assert.Null(plan.Window(wall, 2900));                // 900 apart < 1010
        Assert.NotNull(plan.Window(wall, 2000 + 1010));      // touching is fine
        Assert.Null(plan.Door(plan.Level.Walls[0], 500, 2000)); // would overlap after clamping
    }

    [Fact]
    public void TooShortWall_RejectsOpening()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 800, 0);
        Assert.Null(plan.Door(plan.Level.Walls[0], 400));
    }

    [Fact]
    public void MoveOpening_ClampsAndRejectsOverlap()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 6000, 0);
        var wall = plan.Level.Walls[0];
        var a = plan.Window(wall, 1000)!;
        plan.Window(wall, 4000);

        Assert.True(plan.Stack.Execute(new MoveOpeningCommand(plan.Project, plan.Level.Id, a, -500)));
        Assert.Equal(505, plan.Level.FindOpening(a)!.Offset);
        Assert.False(plan.Stack.Execute(new MoveOpeningCommand(plan.Project, plan.Level.Id, a, 3600)));
    }

    [Fact]
    public void SetOpening_ChangesSizeAndSwing_RejectsTooWide()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 3000, 0);
        var id = plan.Door(plan.Level.Walls[0], 1500)!;

        Assert.True(plan.Stack.Execute(new SetOpeningCommand(plan.Project, plan.Level.Id, id, width: 1010, flip: true, hingeAtB: true)));
        var door = plan.Level.FindOpening(id)!;
        Assert.Equal((1010, true, true), (door.Width, door.Flip, door.HingeAtB));
        Assert.False(plan.Stack.Execute(new SetOpeningCommand(plan.Project, plan.Level.Id, id, width: 3100)));
    }

    [Fact]
    public void SplittingWall_MovesOpeningToThePieceWithItsCentre()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 6000, 0);
        var wall = plan.Level.Walls[0];
        var left = plan.Window(wall, 1500)!;
        var right = plan.Window(wall, 4500)!;

        plan.Wall(3000, 0, 3000, 3000); // T-junction splits the wall at x = 3000

        var l = plan.Level.FindOpening(left)!;
        var r = plan.Level.FindOpening(right)!;
        Assert.NotEqual(l.WallId, r.WallId);
        Assert.Equal(new PointD(1500, 0), OpeningPlacement.Frame(plan.Level, l).Center);
        Assert.Equal(new PointD(4500, 0), OpeningPlacement.Frame(plan.Level, r).Center);
        plan.AssertInvariants();
    }

    [Fact]
    public void DeletingWall_RemovesItsOpenings_UndoRestoresThem()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 6000, 0);
        var wall = plan.Level.Walls[0];
        plan.Window(wall, 1500);

        plan.Stack.Execute(new DeleteElementsCommand(plan.Project, plan.Level.Id, [wall.Id], []));
        Assert.Empty(plan.Level.Openings);
        plan.Stack.Undo();
        Assert.Single(plan.Level.Openings);
    }

    [Fact]
    public void DeleteOpeningOnly()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 6000, 0);
        var id = plan.Window(plan.Level.Walls[0], 1500)!;

        plan.Stack.Execute(new DeleteElementsCommand(plan.Project, plan.Level.Id, [], [], openingIds: [id]));

        Assert.Empty(plan.Level.Openings);
        Assert.Single(plan.Level.Walls);
    }

    [Fact]
    public void ShorteningWall_ClampsOpeningOntoIt()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 6000, 0);
        var id = plan.Window(plan.Level.Walls[0], 5000)!;

        plan.Stack.Execute(new MoveNodesCommand(plan.Project, plan.Level.Id, [plan.Node(6000, 0).Id], new Point2(-3000, 0)));

        Assert.Equal(3000 - 505, plan.Level.FindOpening(id)!.Offset);
    }

    [Fact]
    public void OpeningAt_FindsTheGap()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 6000, 0);
        var id = plan.Window(plan.Level.Walls[0], 3000)!;

        Assert.Equal(id, OpeningPlacement.OpeningAt(plan.Level, new PointD(3400, 100), 0)?.Id);
        Assert.Null(OpeningPlacement.OpeningAt(plan.Level, new PointD(3600, 0), 0));
        Assert.Null(OpeningPlacement.OpeningAt(plan.Level, new PointD(3000, 200), 0));
    }
}
