using Hausplaner.Core.Commands;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Tests.Commands;

public class WallAngleTests
{
    [Fact]
    public void SetDirection_TurnsAroundThePivot_KeepsLength_AndConnectedWallFollows()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 4000, 0);
        plan.Wall(4000, 0, 4000, 3000);
        plan.Wall(4000, 3000, 8000, 3000);
        var wall = plan.WallBetween(4000, 0, 4000, 3000);

        // From the corner (4000,0): turn the wall from 90° (up) to 120°.
        Assert.True(plan.Stack.Execute(new SetWallDirectionCommand(plan.Project, plan.Level.Id, wall.Id, plan.Node(4000, 0).Id, 120)));

        Assert.True(plan.HasWall(4000, 0, 2500, 2598));
        Assert.True(plan.HasWall(2500, 2598, 8000, 3000));
        Assert.Equal(120, SetWallDirectionCommand.Direction(plan.Level, plan.WallBetween(4000, 0, 2500, 2598), plan.Node(4000, 0).Id), 0);
        plan.Stack.Undo();
        Assert.True(plan.HasWall(4000, 0, 4000, 3000));
    }

    [Fact]
    public void SetDirection_RefusesLockedWallsAtTheMovedNode()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 4000, 0);
        plan.Wall(4000, 0, 4000, 3000);
        var other = plan.WallBetween(0, 0, 4000, 0);
        plan.Stack.Execute(new SetWallLockedCommand(plan.Project, plan.Level.Id, [other.Id], true));
        var wall = plan.WallBetween(4000, 0, 4000, 3000);

        Assert.False(plan.Stack.Execute(new SetWallDirectionCommand(plan.Project, plan.Level.Id, wall.Id, plan.Node(4000, 3000).Id, 0)));
        Assert.True(plan.Stack.Execute(new SetWallDirectionCommand(plan.Project, plan.Level.Id, wall.Id, plan.Node(4000, 0).Id, 45)));
    }

    [Fact]
    public void AlignTo_PutsAnOffsetWallOnTheReferenceLine()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 4000, 0);
        plan.Wall(5000, 30, 9000, -20); // slightly offset and kinked
        var reference = plan.WallBetween(0, 0, 4000, 0);
        var wall = plan.WallBetween(5000, 30, 9000, -20);

        Assert.True(plan.Stack.Execute(new AlignWallToCommand(plan.Project, plan.Level.Id, reference.Id, wall.Id)));

        Assert.True(plan.HasWall(5000, 0, 9000, 0));
        Assert.False(plan.Stack.Execute(new AlignWallToCommand(plan.Project, plan.Level.Id, reference.Id, plan.WallBetween(5000, 0, 9000, 0).Id)));
    }

    [Fact]
    public void AlignTo_KeepsTheSharedNode_ForNeighbouringWalls()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 4000, 0);
        plan.Wall(4000, 0, 8000, 50); // small kink at the shared node
        var reference = plan.WallBetween(0, 0, 4000, 0);

        Assert.True(plan.Stack.Execute(new AlignWallToCommand(plan.Project, plan.Level.Id, reference.Id, plan.WallBetween(4000, 0, 8000, 50).Id)));

        Assert.True(plan.HasWall(4000, 0, 8000, 0));
        plan.AssertInvariants();
    }
}
