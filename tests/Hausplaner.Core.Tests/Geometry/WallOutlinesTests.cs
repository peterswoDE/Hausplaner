using Hausplaner.Core.Geometry;

namespace Hausplaner.Core.Tests.Geometry;

public class WallOutlinesTests
{
    private static void AssertPolygon(PointD[] actual, params (double X, double Y)[] expected)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i].X, actual[i].X, 6);
            Assert.Equal(expected[i].Y, actual[i].Y, 6);
        }
    }

    private static double SignedArea(PointD[] poly)
    {
        double sum = 0;
        for (var i = 0; i < poly.Length; i++) sum += PointD.Cross(poly[i], poly[(i + 1) % poly.Length]);
        return sum / 2;
    }

    [Fact]
    public void FreeWall_HasSquareEnds_CounterClockwise()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 1000, 0, 200);

        var poly = WallOutlines.Compute(plan.Level).Walls[plan.Level.Walls[0].Id];

        AssertPolygon(poly, (0, -100), (1000, -100), (1000, 100), (0, 100));
        Assert.True(SignedArea(poly) > 0);
    }

    [Fact]
    public void LCorner_IsMitred()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 1000, 0, 200);
        plan.Wall(0, 0, 0, 1000, 200);
        var outlines = WallOutlines.Compute(plan.Level).Walls;

        var horizontal = outlines[plan.Level.Walls[0].Id];
        var vertical = outlines[plan.Level.Walls[1].Id];

        AssertPolygon(horizontal, (-100, -100), (1000, -100), (1000, 100), (100, 100));
        Assert.Contains(vertical, p => Math.Abs(p.X + 100) < 1e-6 && Math.Abs(p.Y + 100) < 1e-6);
        Assert.Contains(vertical, p => Math.Abs(p.X - 100) < 1e-6 && Math.Abs(p.Y - 100) < 1e-6);
    }

    [Fact]
    public void CollinearWalls_JoinStraight()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 1000, 0, 200);
        plan.Wall(1000, 0, 2000, 0, 200);

        var poly = WallOutlines.Compute(plan.Level).Walls[plan.Level.Walls[0].Id];

        AssertPolygon(poly, (0, -100), (1000, -100), (1000, 100), (0, 100));
    }

    [Fact]
    public void TJunction_StemEndsAtFaceOfThroughWall()
    {
        var plan = new Plan();
        plan.Wall(-1000, 0, 1000, 0, 200);
        plan.Wall(0, 0, 0, 1000, 100);
        var stem = plan.Level.Walls.Single(w => plan.HasWallId(w.Id, 0, 0, 0, 1000));

        var poly = WallOutlines.Compute(plan.Level).Walls[stem.Id];

        // At the junction the stem's corners lie on the through wall's face (y = 100).
        AssertPolygon(poly, (50, 100), (50, 1000), (-50, 1000), (-50, 100));
        var leftHalf = plan.Level.Walls.Single(w => plan.HasWallId(w.Id, -1000, 0, 0, 0));
        Assert.Contains(WallOutlines.Compute(plan.Level).Walls[leftHalf.Id], p => Math.Abs(p.Y + 100) < 1e-6 && Math.Abs(p.X) < 1e-6);
    }

    [Fact]
    public void AllPolygonsOfARoomAreCounterClockwise()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 5000, 0);
        plan.Wall(5000, 0, 5000, 4000);
        plan.Wall(5000, 4000, 0, 4000, 115);
        plan.Wall(0, 4000, 0, 0);
        plan.Wall(2000, 0, 2000, 4000, 115);

        Assert.All(WallOutlines.Compute(plan.Level).Walls.Values, poly => Assert.True(SignedArea(poly) > 0));
    }

    [Fact]
    public void LCorner_NeedsNoHub()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 1000, 0, 200);
        plan.Wall(0, 0, 0, 1000, 200);

        Assert.Empty(WallOutlines.Compute(plan.Level).Hubs.Values);
    }

    [Fact]
    public void TJunction_HubFillsTheJointOfTheThroughWall()
    {
        var plan = new Plan();
        plan.Wall(-1000, 0, 1000, 0, 200);
        plan.Wall(0, 0, 0, 1000, 100);

        var hub = Assert.Single(WallOutlines.Compute(plan.Level).Hubs.Values);

        Assert.True(SignedArea(hub) > 0);
        // Hub reaches the through wall's far face and spans the stem's width on the near face.
        Assert.Contains(hub, p => Math.Abs(p.X) < 1e-6 && Math.Abs(p.Y + 100) < 1e-6);
        Assert.Contains(hub, p => Math.Abs(p.X - 50) < 1e-6 && Math.Abs(p.Y - 100) < 1e-6);
        Assert.Contains(hub, p => Math.Abs(p.X + 50) < 1e-6 && Math.Abs(p.Y - 100) < 1e-6);
    }

    [Fact]
    public void Crossing_HasOneHub()
    {
        var plan = new Plan();
        plan.Wall(-1000, 0, 1000, 0, 200);
        plan.Wall(0, -1000, 0, 1000, 200);

        var hub = Assert.Single(WallOutlines.Compute(plan.Level).Hubs.Values);
        Assert.True(SignedArea(hub) > 0);
    }
}
