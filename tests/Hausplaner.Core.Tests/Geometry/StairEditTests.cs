using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Tests.Geometry;

public class StairEditTests
{
    private static readonly ProjectSettings Settings = new();
    private static readonly Point2[] Straight = [new(0, 0), new(3920, 0)];
    private static readonly Point2[] L = [new(0, 0), new(2000, 0), new(2000, 2740)];

    private static StairGeometry Compute(params Point2[] path)
    {
        Assert.Null(StairLayout.Validate(path, 1000));
        return StairLayout.Compute(new Stair("s1", path, 1000), new Level("l1"), Settings);
    }

    [Fact]
    public void Shape_FromTurns()
    {
        Assert.Equal(StairShape.Straight, StairLayout.Shape(Straight));
        Assert.Equal(StairShape.Straight, StairLayout.Shape([new(0, 0), new(2000, 0), new(5000, 0)]));
        Assert.Equal(StairShape.L, StairLayout.Shape(L));
        Assert.Equal(StairShape.U, StairLayout.Shape([new(0, 0), new(2000, 0), new(2000, 2000), new(0, 2000)]));
        Assert.Equal(StairShape.Z, StairLayout.Shape([new(0, 0), new(2000, 0), new(2000, 2000), new(4000, 2000)]));
    }

    [Fact]
    public void Validate_AllowsStraightLandings_ButNoReversal()
    {
        Assert.Null(StairLayout.Validate([new(0, 0), new(2000, 0), new(5000, 0)], 1000));
        Assert.NotNull(StairLayout.Validate([new(0, 0), new(3000, 0), new(1500, 0)], 1000));
        Assert.NotNull(StairLayout.Validate([new(0, 0), new(2000, 0), new(3000, 500)], 1000));
    }

    [Fact]
    public void Mirror_TurnsTheOtherWay_WithSameSteps()
    {
        var mirrored = StairLayout.Mirror(L);

        Assert.Equal([new(0, 0), new(2000, 0), new(2000, -2740)], mirrored);
        Assert.Equal(Compute(L).FlightTreads, Compute(mirrored).FlightTreads);
        Assert.Equal(L, StairLayout.Mirror(mirrored));
        Assert.Equal(Straight, StairLayout.Mirror(Straight));
    }

    [Fact]
    public void Mirror_U_StaysAU()
    {
        Point2[] u = [new(0, 0), new(2000, 0), new(2000, 2000), new(0, 2000)];

        var mirrored = StairLayout.Mirror(u);

        Assert.Equal([new(0, 0), new(2000, 0), new(2000, -2000), new(0, -2000)], mirrored);
        Assert.Equal(StairShape.U, StairLayout.Shape(mirrored));
    }

    [Fact]
    public void Reverse_SwapsBottomAndTop()
    {
        var reversed = StairLayout.Reverse(L);

        Assert.Equal([new(2000, 2740), new(2000, 0), new(0, 0)], reversed);
        Assert.Equal(Compute(L).FlightTreads.Reverse(), Compute(reversed).FlightTreads);
    }

    [Fact]
    public void Rotate_QuarterTurnAroundTheMiddle()
    {
        var rotated = StairLayout.Rotate(Straight);

        Assert.Equal([new(1960, -1960), new(1960, 1960)], rotated);
        Assert.Equal(Straight, StairLayout.Rotate(StairLayout.Rotate(StairLayout.Rotate(rotated))));
        Assert.Null(StairLayout.Validate(StairLayout.Rotate(L), 1000));
    }

    [Fact]
    public void AddLanding_KeepsTheTreads_AndAddsAFlatLanding()
    {
        var withLanding = StairLayout.AddLanding(Straight, 1000)!;

        Assert.Equal([new(0, 0), new(2460, 0), new(4920, 0)], withLanding);
        var stair = Compute(withLanding);
        Assert.Equal([7, 7], stair.FlightTreads);
        var landing = Assert.Single(stair.Steps, s => s.IsLanding);
        Assert.Equal(1000.0 * 1000, Polygons.SignedArea(landing.Polygon), 0);
        Assert.Equal(16, stair.Risers);
        Assert.Null(stair.Warning);
        Assert.Equal(4920.0 * 1000, stair.Footprint.Sum(p => Polygons.SignedArea(p)), 0);
        Assert.Null(StairLayout.AddLanding(L, 1000));
    }

    [Fact]
    public void RemoveLanding_UndoesAddLanding()
    {
        var withLanding = StairLayout.AddLanding(Straight, 1000)!;

        Assert.Equal(Straight, StairLayout.RemoveLanding(withLanding, 1, 1000));
        Assert.Null(StairLayout.RemoveLanding(L, 1, 1000)); // a turn is no removable landing
    }

    [Fact]
    public void MoveLanding_InStraightRun_KeepsBothEnds()
    {
        var withLanding = StairLayout.AddLanding(Straight, 1000)!;

        var moved = StairLayout.MoveLanding(withLanding, 1, 280)!;

        Assert.Equal([new(0, 0), new(2740, 0), new(4920, 0)], moved);
        Assert.Equal([8, 6], Compute(moved).FlightTreads);
    }

    [Fact]
    public void MoveLanding_AtTurn_ShiftsTheUpperFlight_AndKeepsTheStepCount()
    {
        var moved = StairLayout.MoveLanding(L, 1, 280)!;

        Assert.Equal([new(0, 0), new(2280, 0), new(2280, 2460)], moved);
        Assert.Equal(Compute(L).Risers, Compute(moved).Risers);
        Assert.Equal([5, 8], Compute(L).FlightTreads);
        Assert.Equal([6, 7], Compute(moved).FlightTreads);
    }

    [Fact]
    public void EditStairCommand_ReplacesThePath_AndUndoes()
    {
        var plan = new Plan();
        var add = new AddStairCommand(plan.Project, plan.Level.Id, L, 1000);
        Assert.True(plan.Stack.Execute(add));

        Assert.True(plan.Stack.Execute(new EditStairCommand(plan.Project, plan.Level.Id, add.StairId!, path: StairLayout.Mirror(L), description: "Treppe spiegeln")));
        Assert.Equal(-2740, plan.Level.FindStair(add.StairId!)!.Path[2].Y);
        Assert.False(plan.Stack.Execute(new EditStairCommand(plan.Project, plan.Level.Id, add.StairId!, path: [new(0, 0), new(0, 0)])));
        plan.Stack.Undo();
        Assert.Equal(L, plan.Level.FindStair(add.StairId!)!.Path);
    }
}
