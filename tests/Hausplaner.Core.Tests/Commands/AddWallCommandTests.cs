namespace Hausplaner.Core.Tests.Commands;

public class AddWallCommandTests
{
    [Fact]
    public void SingleWall_CreatesTwoNodesAndOneWall()
    {
        var plan = new Plan();

        Assert.True(plan.Wall(0, 0, 4000, 0, thickness: 115));

        Assert.Equal(2, plan.Level.Nodes.Count);
        var wall = Assert.Single(plan.Level.Walls);
        Assert.Equal(115, wall.Thickness);
        Assert.True(plan.HasWall(0, 0, 4000, 0));
    }

    [Fact]
    public void ZeroLengthWall_IsRejectedAndNotUndoable()
    {
        var plan = new Plan();

        Assert.False(plan.Wall(100, 100, 100, 100));

        Assert.Empty(plan.Level.Walls);
        Assert.False(plan.Stack.CanUndo);
    }

    [Fact]
    public void DuplicateWall_IsNoChange()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 4000, 0);

        Assert.False(plan.Wall(4000, 0, 0, 0));

        Assert.Single(plan.Level.Walls);
    }

    [Fact]
    public void Chain_SharesNodes_AndClosedRectangleHasFourNodes()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 5000, 0);
        plan.Wall(5000, 0, 5000, 4000);
        plan.Wall(5000, 4000, 0, 4000);
        plan.Wall(0, 4000, 0, 0);

        Assert.Equal(4, plan.Level.Nodes.Count);
        Assert.Equal(4, plan.Level.Walls.Count);
        Assert.Equal(2, plan.Level.WallsAt(plan.Node(0, 0).Id).Count());
        plan.AssertInvariants();
    }

    [Fact]
    public void TJunction_SplitsExistingWall()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 6000, 0);

        plan.Wall(2000, 0, 2000, 3000);

        Assert.Equal(3, plan.Level.Walls.Count);
        Assert.True(plan.HasWall(0, 0, 2000, 0));
        Assert.True(plan.HasWall(2000, 0, 6000, 0));
        Assert.True(plan.HasWall(2000, 0, 2000, 3000));
        Assert.Equal(3, plan.Level.WallsAt(plan.Node(2000, 0).Id).Count());
        plan.AssertInvariants();
    }

    [Fact]
    public void TJunction_NewWallPassesThroughExistingEndNode_SplitsNewWall()
    {
        var plan = new Plan();
        plan.Wall(2000, 0, 2000, 3000);

        plan.Wall(0, 0, 6000, 0);

        Assert.Equal(3, plan.Level.Walls.Count);
        Assert.Equal(3, plan.Level.WallsAt(plan.Node(2000, 0).Id).Count());
        plan.AssertInvariants();
    }

    [Fact]
    public void Crossing_SplitsBothWallsAtSharedNode()
    {
        var plan = new Plan();
        plan.Wall(0, 2000, 4000, 2000);

        plan.Wall(1000, 0, 1000, 5000);

        Assert.Equal(4, plan.Level.Walls.Count);
        Assert.Equal(5, plan.Level.Nodes.Count);
        Assert.Equal(4, plan.Level.WallsAt(plan.Node(1000, 2000).Id).Count());
        plan.AssertInvariants();
    }

    [Fact]
    public void SlantedCrossing_IsRoundedToMillimetre()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 3000, 1000);

        plan.Wall(0, 1000, 3000, 0); // exact crossing at (1500, 500)
        plan.Wall(0, 333, 3000, 333); // crosses both slanted halves at non-integer points

        plan.AssertInvariants();
        Assert.Contains(plan.Level.Nodes, n => n.X == 1500 && n.Y == 500);
        Assert.Contains(plan.Level.Nodes, n => n.X == 999 && n.Y == 333); // 999.0 exactly
        Assert.Contains(plan.Level.Nodes, n => n.X == 2001 && n.Y == 333); // 2001.0 exactly
    }

    [Fact]
    public void CollinearOverlap_DoesNotCreateDuplicates()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 5000, 0);

        plan.Wall(2000, 0, 8000, 0);

        Assert.Equal(3, plan.Level.Walls.Count);
        Assert.True(plan.HasWall(0, 0, 2000, 0));
        Assert.True(plan.HasWall(2000, 0, 5000, 0));
        Assert.True(plan.HasWall(5000, 0, 8000, 0));
        plan.AssertInvariants();
    }

    [Fact]
    public void CollinearContained_SplitsExistingWall()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 5000, 0);

        plan.Wall(1000, 0, 3000, 0);

        Assert.Equal(3, plan.Level.Walls.Count);
        plan.AssertInvariants();
    }

    [Fact]
    public void CollinearCovered_ByExistingWalls_IsNoChange()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 5000, 0);
        plan.Wall(2000, 0, 2000, 3000);

        Assert.False(plan.Wall(0, 0, 5000, 0));
        Assert.Equal(3, plan.Level.Walls.Count);
    }

    [Fact]
    public void ExistingWallKeepsItsThickness_WhenOverdrawn()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 5000, 0, thickness: 240);

        plan.Wall(0, 0, 8000, 0, thickness: 115);

        Assert.Equal(240, plan.Level.Walls.Single(w => plan.HasWallId(w.Id, 0, 0, 5000, 0)).Thickness);
        Assert.Equal(115, plan.Level.Walls.Single(w => plan.HasWallId(w.Id, 5000, 0, 8000, 0)).Thickness);
    }

    [Fact]
    public void Island_WallsNotConnectedStaySeparate()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 1000, 0);
        plan.Wall(3000, 3000, 4000, 3000);

        Assert.Equal(2, plan.Level.Walls.Count);
        Assert.Equal(4, plan.Level.Nodes.Count);
    }
}
