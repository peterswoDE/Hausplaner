using Hausplaner.Core.Geometry;

namespace Hausplaner.Core.Tests.Geometry;

public class SnapperTests
{
    private static readonly SnapOptions Options = new(GridSize: 100, Tolerance: 150);

    [Fact]
    public void EmptyLevel_SnapsToGrid()
    {
        var plan = new Plan();

        var r = Snapper.Snap(plan.Level, new PointD(1234, -567), null, Options);

        Assert.Equal(new SnapResult(new Point2(1200, -600), SnapKind.Grid), r);
    }

    [Fact]
    public void FineGrid_SnapsTo10mm()
    {
        var r = Snapper.Snap(new Plan().Level, new PointD(1234, -567), null, Options with { GridSize = 10 });

        Assert.Equal(new Point2(1230, -570), r.Point);
    }

    [Fact]
    public void NearNode_SnapsToNode()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 1033, 0);

        var r = Snapper.Snap(plan.Level, new PointD(1100, 60), null, Options);

        Assert.Equal(SnapKind.Node, r.Kind);
        Assert.Equal(new Point2(1033, 0), r.Point);
    }

    [Fact]
    public void ExcludedNode_IsIgnored()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 1033, 0);
        var excluded = new HashSet<string> { plan.Node(1033, 0).Id };

        var r = Snapper.Snap(plan.Level, new PointD(1100, 60), null, Options, excluded);

        Assert.Equal(SnapKind.Grid, r.Kind);
    }

    [Fact]
    public void NearWallMidpoint_SnapsToMidpoint()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 3333, 0);

        var r = Snapper.Snap(plan.Level, new PointD(1700, 50), null, Options);

        Assert.Equal(SnapKind.WallMidpoint, r.Kind);
        Assert.Equal(new Point2(1667, 0), r.Point);
    }

    [Fact]
    public void NearWall_SnapsOntoAxis()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 6000, 0);

        var r = Snapper.Snap(plan.Level, new PointD(1234, 80), null, Options);

        Assert.Equal(SnapKind.Wall, r.Kind);
        Assert.Equal(new Point2(1234, 0), r.Point);
    }

    [Fact]
    public void AngleSnap_LocksToVerticalWithGridLength()
    {
        var plan = new Plan();

        var r = Snapper.Snap(plan.Level, new PointD(1060, 2440), new Point2(1000, 0), Options);

        Assert.Equal(SnapKind.Angle, r.Kind);
        Assert.Equal(new Point2(1000, 2400), r.Point);
    }

    [Fact]
    public void AngleSnap_Diagonal45()
    {
        var r = Snapper.Snap(new Plan().Level, new PointD(1450, 1400), new Point2(0, 0), Options);

        Assert.Equal(SnapKind.Angle, r.Kind);
        Assert.Equal(r.Point.X, r.Point.Y);
    }

    [Fact]
    public void AngleSnap_Off_UsesGrid()
    {
        var r = Snapper.Snap(new Plan().Level, new PointD(1060, 2440), new Point2(1000, 0), Options with { AngleSnap = false });

        Assert.Equal(new SnapResult(new Point2(1100, 2400), SnapKind.Grid), r);
    }

    [Fact]
    public void AngleRayHittingSlantedWall_SnapsToExactCrossing()
    {
        var plan = new Plan();
        plan.Wall(2000, 0, 3000, 3000); // slanted

        var r = Snapper.Snap(plan.Level, new PointD(2370, 1050), new Point2(0, 1000), Options);

        Assert.Equal(SnapKind.AngleOnWall, r.Kind);
        Assert.Equal(1000, r.Point.Y);
        Assert.Equal(2333, r.Point.X);
    }
}
