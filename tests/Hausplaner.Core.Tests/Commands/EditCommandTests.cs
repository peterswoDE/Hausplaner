using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Tests.Commands;

public class EditCommandTests
{
    [Fact]
    public void UndoRedo_RestoresExactStateWithStableIds()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 6000, 0);
        var afterFirst = plan.Level.Walls.ToList();
        plan.Wall(2000, -1000, 2000, 3000);
        var afterSecond = (plan.Level.Nodes.ToList(), plan.Level.Walls.ToList());

        Assert.True(plan.Stack.Undo());
        Assert.Equal(afterFirst, plan.Level.Walls);

        Assert.True(plan.Stack.Redo());
        Assert.Equal(afterSecond.Item1, plan.Level.Nodes);
        Assert.Equal(afterSecond.Item2, plan.Level.Walls);

        plan.Stack.Undo();
        plan.Stack.Undo();
        Assert.Empty(plan.Level.Walls);
        Assert.Empty(plan.Level.Nodes);
        Assert.False(plan.Stack.CanUndo);
    }

    [Fact]
    public void NewCommandAfterUndo_ClearsRedo()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 1000, 0);
        plan.Stack.Undo();

        plan.Wall(0, 0, 0, 1000);

        Assert.False(plan.Stack.CanRedo);
    }

    [Fact]
    public void Changed_IsRaisedWithLevelId()
    {
        var plan = new Plan();
        var changes = new List<ModelChange>();
        plan.Stack.Changed += changes.Add;

        plan.Wall(0, 0, 1000, 0);
        plan.Stack.Undo();
        plan.Stack.Redo();

        Assert.Equal(3, changes.Count);
        Assert.All(changes, c => Assert.Equal(plan.Level.Id, c.LevelId));
    }

    [Fact]
    public void Clear_ForgetsHistoryAndNotifies()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 1000, 0);
        plan.Stack.Undo();
        var notified = false;
        plan.Stack.Changed += _ => notified = true;

        plan.Stack.Clear();

        Assert.False(plan.Stack.CanUndo);
        Assert.False(plan.Stack.CanRedo);
        Assert.True(notified);
    }

    [Fact]
    public void MoveNode_MovesConnectedWallEnds()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 4000, 0);
        plan.Wall(4000, 0, 4000, 3000);
        var corner = plan.Node(4000, 0);

        Assert.True(plan.Stack.Execute(new MoveNodesCommand(plan.Project, plan.Level.Id, [corner.Id], new Point2(500, -200))));

        Assert.True(plan.HasWall(0, 0, 4500, -200));
        Assert.True(plan.HasWall(4500, -200, 4000, 3000));
    }

    [Fact]
    public void MoveNode_OntoOtherNode_Merges()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 4000, 0);
        plan.Wall(4100, 100, 4100, 3000);
        var loose = plan.Node(4100, 100);

        plan.Stack.Execute(new MoveNodesCommand(plan.Project, plan.Level.Id, [loose.Id], new Point2(-100, -100)));

        Assert.Equal(3, plan.Level.Nodes.Count);
        Assert.Equal(2, plan.Level.WallsAt(plan.Node(4000, 0).Id).Count());
        plan.AssertInvariants();
    }

    [Fact]
    public void MoveNode_CollapsingAWall_IsRejected()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 1000, 0);

        Assert.False(plan.Stack.Execute(
            new MoveNodesCommand(plan.Project, plan.Level.Id, [plan.Node(1000, 0).Id], new Point2(-1000, 0))));

        Assert.True(plan.HasWall(0, 0, 1000, 0));
    }

    [Fact]
    public void MoveNode_CreatingACrossing_SplitsWalls()
    {
        var plan = new Plan();
        plan.Wall(0, 2000, 4000, 2000);
        plan.Wall(1000, 0, 1000, 1000);

        plan.Stack.Execute(new MoveNodesCommand(plan.Project, plan.Level.Id, [plan.Node(1000, 1000).Id], new Point2(0, 2000)));

        Assert.Equal(4, plan.Level.Walls.Count);
        plan.AssertInvariants();
    }

    [Fact]
    public void Amend_DragProducesSingleUndoStep()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 1000, 0);
        var nodeId = plan.Node(1000, 0).Id;

        ICommand? drag = null;
        foreach (var dx in new[] { 100, 200, 300 })
        {
            var cmd = new MoveNodesCommand(plan.Project, plan.Level.Id, [nodeId], new Point2(dx, 0));
            drag = plan.Stack.Amend(drag, cmd) ? cmd : null;
        }

        Assert.True(plan.HasWall(0, 0, 1300, 0));
        plan.Stack.Undo();
        Assert.True(plan.HasWall(0, 0, 1000, 0));
        Assert.Equal("Wand zeichnen", plan.Stack.UndoDescription);
    }

    [Fact]
    public void Amend_BackToStart_LeavesNoUndoStep()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 1000, 0);
        var nodeId = plan.Node(1000, 0).Id;
        var first = new MoveNodesCommand(plan.Project, plan.Level.Id, [nodeId], new Point2(100, 0));
        plan.Stack.Execute(first);

        Assert.False(plan.Stack.Amend(first, new MoveNodesCommand(plan.Project, plan.Level.Id, [nodeId], new Point2(0, 0))));

        Assert.True(plan.HasWall(0, 0, 1000, 0));
        plan.Stack.Undo();
        Assert.Empty(plan.Level.Walls);
    }

    [Fact]
    public void DeleteWall_RemovesOrphanNodes()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 1000, 0);
        plan.Wall(1000, 0, 1000, 1000);
        var wall = plan.Level.Walls.Single(w => plan.HasWallId(w.Id, 1000, 0, 1000, 1000));

        plan.Stack.Execute(new DeleteElementsCommand(plan.Project, plan.Level.Id, [wall.Id], []));

        Assert.Single(plan.Level.Walls);
        Assert.Equal(2, plan.Level.Nodes.Count);
        plan.Stack.Undo();
        Assert.Equal(2, plan.Level.Walls.Count);
    }

    [Fact]
    public void DeleteTWall_JoinsTheSplitWallAgain()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 6000, 0);
        plan.Wall(2000, 0, 2000, 3000);
        var t = plan.Level.Walls.Single(w => plan.HasWallId(w.Id, 2000, 0, 2000, 3000));

        plan.Stack.Execute(new DeleteElementsCommand(plan.Project, plan.Level.Id, [t.Id], []));

        Assert.Single(plan.Level.Walls);
        Assert.True(plan.HasWall(0, 0, 6000, 0));
        Assert.Equal(2, plan.Level.Nodes.Count);
        plan.AssertInvariants();
        plan.Stack.Undo();
        Assert.Equal(3, plan.Level.Walls.Count);
    }

    [Fact]
    public void DeleteTWall_KeepsOpeningsOfBothPiecesInPlace()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 6000, 0);
        plan.Wall(2000, 0, 2000, 3000);
        var left = plan.Level.Walls.Single(w => plan.HasWallId(w.Id, 0, 0, 2000, 0));
        var right = plan.Level.Walls.Single(w => plan.HasWallId(w.Id, 2000, 0, 6000, 0));
        var t = plan.Level.Walls.Single(w => plan.HasWallId(w.Id, 2000, 0, 2000, 3000));
        plan.Stack.Execute(new AddOpeningCommand(plan.Project, plan.Level.Id, left.Id, OpeningKind.Door, 1000, 885, 2010, 0));
        plan.Stack.Execute(new AddOpeningCommand(plan.Project, plan.Level.Id, right.Id, OpeningKind.Window, 2000, 1010, 1260, 900));

        plan.Stack.Execute(new DeleteElementsCommand(plan.Project, plan.Level.Id, [t.Id], []));

        var wall = Assert.Single(plan.Level.Walls);
        var a = plan.Level.GetNode(wall.A).Position;
        // Centres in plan coordinates stay at x = 1000 (door) and x = 4000 (window).
        int X(Opening o) => a.X == 0 ? o.Offset : 6000 - o.Offset;
        Assert.Equal(1000, X(plan.Level.Openings.Single(o => o.Kind == OpeningKind.Door)));
        Assert.Equal(4000, X(plan.Level.Openings.Single(o => o.Kind == OpeningKind.Window)));
        Assert.All(plan.Level.Openings, o => Assert.Equal(wall.Id, o.WallId));
    }

    [Fact]
    public void DeleteTWall_DoesNotJoinWallsOfDifferentThickness()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 2000, 0, 240);
        plan.Wall(2000, 0, 6000, 0, 115);
        plan.Wall(2000, 0, 2000, 3000);
        var t = plan.Level.Walls.Single(w => plan.HasWallId(w.Id, 2000, 0, 2000, 3000));

        plan.Stack.Execute(new DeleteElementsCommand(plan.Project, plan.Level.Id, [t.Id], []));

        Assert.Equal(2, plan.Level.Walls.Count);
    }

    [Fact]
    public void DeleteNode_RemovesItsWalls()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 1000, 0);
        plan.Wall(1000, 0, 1000, 1000);
        plan.Wall(3000, 0, 4000, 0);

        plan.Stack.Execute(new DeleteElementsCommand(plan.Project, plan.Level.Id, [], [plan.Node(1000, 0).Id]));

        Assert.Single(plan.Level.Walls);
        plan.AssertInvariants();
    }

    [Fact]
    public void SetThickness_ChangesOnlySelectedWalls()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 1000, 0, 240);
        plan.Wall(1000, 0, 1000, 1000, 240);
        var id = plan.Level.Walls[0].Id;

        plan.Stack.Execute(new SetWallThicknessCommand(plan.Project, plan.Level.Id, [id], 115));

        Assert.Equal(115, plan.Level.FindWall(id)!.Thickness);
        Assert.Equal(240, plan.Level.Walls[1].Thickness);
        Assert.False(plan.Stack.Execute(new SetWallThicknessCommand(plan.Project, plan.Level.Id, [id], 115)));
    }
}
