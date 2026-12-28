using Hausplaner.Core.Geometry;

namespace Hausplaner.Core.Tests.Geometry;

public class PlanDimensionsTests
{
    private static IReadOnlyList<DimensionChain> Chains(Plan plan, DimensionSide side) =>
        PlanDimensions.Compute(plan.Level).Where(c => c.Side == side).ToList();

    [Fact]
    public void EmptyLevel_HasNoDimensions() => Assert.Empty(PlanDimensions.Compute(new Plan().Level));

    [Fact]
    public void Rectangle_OnlyOverallLengths_OnAllFourSides()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 10000, 8000);

        var chains = PlanDimensions.Compute(plan.Level);

        Assert.Equal(4, chains.Count);
        var south = Assert.Single(chains, c => c.Side == DimensionSide.South);
        Assert.Equal([-120, 10120], south.Ticks);
        Assert.Equal(-120 - PlanDimensions.FirstOffset, south.Line, 3);
        Assert.Equal(10240, Assert.Single(south.Lengths), 3);
        var east = Assert.Single(chains, c => c.Side == DimensionSide.East);
        Assert.Equal([-120, 8120], east.Ticks);
        Assert.Equal(10120 + PlanDimensions.FirstOffset, east.Line, 3);
        Assert.Equal(new PointD(1, 0), east.Outward);
    }

    [Fact]
    public void Openings_OnlyOnTheSideTheyFace()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 10000, 8000);
        var south = plan.WallBetween(0, 0, 10000, 0);
        var offset = plan.Level.GetNode(south.A).X == 0 ? 3000 : 7000;
        Assert.NotNull(plan.Window(south, offset, 1000)); // window from x = 2500 to 3500
        plan.Wall(5000, 0, 5000, 8000, 115);
        Assert.NotNull(plan.Door(plan.WallBetween(5000, 0, 5000, 8000), 4000)); // inner wall: not dimensioned

        var chains = Chains(plan, DimensionSide.South);

        Assert.Equal(2, chains.Count);
        Assert.Equal([-120, 2500, 3500, 10120], chains[0].Ticks);
        Assert.Equal([-120, 10120], chains[1].Ticks);
        Assert.True(chains[1].Line < chains[0].Line, "the overall chain stands further out");
        Assert.Single(Chains(plan, DimensionSide.North));
        Assert.Single(Chains(plan, DimensionSide.West));
        Assert.Single(Chains(plan, DimensionSide.East));
    }

    [Fact]
    public void LShape_FacadeOffsetsGetTheirOwnChain()
    {
        var plan = new Plan();
        int[][] pts = [[0, 0], [6000, 0], [6000, 3000], [3000, 3000], [3000, 6000], [0, 6000]];
        for (var i = 0; i < pts.Length; i++)
            plan.Wall(pts[i][0], pts[i][1], pts[(i + 1) % pts.Length][0], pts[(i + 1) % pts.Length][1], 200);

        var north = Chains(plan, DimensionSide.North);
        var south = Chains(plan, DimensionSide.South);

        Assert.Equal(2, north.Count);
        Assert.Equal([-100, 3100, 6100], north[0].Ticks);
        Assert.Equal([-100, 6100], north[1].Ticks);
        Assert.Single(south); // the south facade is straight
        var east = Chains(plan, DimensionSide.East);
        Assert.Equal([-100, 3100, 6100], east[0].Ticks);
    }

    [Fact]
    public void RoomSize_ForRectangularRoomsOnly()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 5000, 4000);
        var size = PlanDimensions.RoomSize(Assert.Single(RoomDetection.Detect(plan.Level)));
        Assert.Equal((4760.0, 3760.0), size);

        var l = new Plan();
        int[][] pts = [[0, 0], [6000, 0], [6000, 3000], [3000, 3000], [3000, 6000], [0, 6000]];
        for (var i = 0; i < pts.Length; i++)
            l.Wall(pts[i][0], pts[i][1], pts[(i + 1) % pts.Length][0], pts[(i + 1) % pts.Length][1], 200);
        Assert.Null(PlanDimensions.RoomSize(Assert.Single(RoomDetection.Detect(l.Level))));
    }

    [Fact]
    public void AreaSummary_SumsRoomsPerLevel()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 8000, 5000);
        plan.Wall(3000, 0, 3000, 5000, 115);

        var (level, area, rooms) = Assert.Single(PlanDimensions.AreaSummary(plan.Project));

        Assert.Same(plan.Level, level);
        Assert.Equal(2, rooms);
        Assert.Equal((7760.0 - 115) * 4760.0, area, 0);
    }
}
