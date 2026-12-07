using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Tests.Geometry;

public class FloorLayoutTests
{
    // Living room 8 × 5 m (axis), walls 200 mm → floor from 100 to 7900 / 100 to 4900.
    private static Plan LivingRoom()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 8000, 5000, 200);
        return plan;
    }

    private static double AreaAt(RoomFloor floor, int height) => floor.Regions.Where(r => r.Height == height).Sum(r => r.Area);

    private static double RiserLength(RoomFloor floor, int low, int high) =>
        floor.Risers.Where(r => r.Low == low && r.High == high).Sum(r => r.Length);

    [Fact]
    public void NoZones_IsOneFlatRegion()
    {
        var floor = Assert.Single(LivingRoom().Floors());

        var region = Assert.Single(floor.Regions);
        Assert.Equal(0, region.Height);
        Assert.Equal(7800.0 * 4800, region.Area, 0);
        Assert.Empty(floor.Risers);
    }

    [Fact]
    public void Podest170InCorner_OneStepOnTheFreeEdgesOnly()
    {
        var plan = LivingRoom();
        plan.Zone(5000, 3000, 8000, 5000, 170); // reaches under the walls in the corner

        var floor = Assert.Single(plan.Floors());

        Assert.Equal(2900.0 * 1900, AreaAt(floor, 170), 0); // clipped to the inner wall faces
        Assert.Equal(7800.0 * 4800 - 2900.0 * 1900, AreaAt(floor, 0), 0);
        Assert.Equal(2900 + 1900, RiserLength(floor, 0, 170), 0); // no riser along the walls
        Assert.Equal(2, floor.Risers.Count);
        Assert.All(floor.Risers, r => Assert.True(FloorLayout.HeightAt(plan.Level.FloorZones, (r.A + r.B) * 0.5 + r.TowardLow * 50) == 0));
        Assert.Empty(floor.Warnings);
    }

    [Fact]
    public void SittingPit450_ThreeEqualStepsBuiltIntoThePit()
    {
        var plan = LivingRoom();
        plan.Zone(2500, 1000, 5500, 4000, -450); // 3 × 3 m in the middle

        var floor = Assert.Single(plan.Floors());

        // ceil(450 / 180) = 3 steps of 150 mm; two treads of 280 mm inside the pit.
        Assert.Equal(new[] { -450, -300, -150, 0 }, floor.Regions.Select(r => r.Height).Distinct().OrderBy(h => h));
        Assert.Equal(3000.0 * 3000 - 2440.0 * 2440, AreaAt(floor, -150), 0);
        Assert.Equal(2440.0 * 2440 - 1880.0 * 1880, AreaAt(floor, -300), 0);
        Assert.Equal(1880.0 * 1880, AreaAt(floor, -450), 0);
        Assert.Equal(4 * 3000, RiserLength(floor, -150, 0), 0);
        Assert.Equal(4 * 2440, RiserLength(floor, -300, -150), 0);
        Assert.Equal(4 * 1880, RiserLength(floor, -450, -300), 0);
        Assert.All(floor.Regions.Where(r => r.Height < 0), r => Assert.Equal(r.Height == -450 ? false : true, r.IsStep));
        Assert.Empty(floor.Warnings);
    }

    [Fact]
    public void PitTooSmallForSteps_WarnsAndUsesVerticalEdge()
    {
        var plan = LivingRoom();
        var zone = plan.Zone(3000, 2000, 4000, 3000, -450); // 1 m: two treads on each side do not fit

        var floor = Assert.Single(plan.Floors());

        var warning = Assert.Single(floor.Warnings);
        Assert.Equal(zone, warning.ZoneId);
        Assert.Contains("Kein Platz", warning.Message);
        Assert.Equal(4 * 1000, RiserLength(floor, -450, 0), 0);
        Assert.DoesNotContain(floor.Regions, r => r.IsStep);
    }

    [Fact]
    public void HighPodestWithSteps_StepsGoOutwardIntoTheLowerFloor()
    {
        var plan = LivingRoom();
        plan.Zone(3000, 2000, 5000, 3000, 400); // free-standing in the middle

        var floor = Assert.Single(plan.Floors());

        // ceil(400 / 180) = 3 → heights 400, 267, 133, 0; treads around the podest (mitred corners).
        Assert.Equal(new[] { 0, 133, 267, 400 }, floor.Regions.Select(r => r.Height).Distinct().OrderBy(h => h));
        Assert.Equal(2000.0 * 1000, AreaAt(floor, 400), 0);
        Assert.Equal(2560.0 * 1560 - 2000.0 * 1000, AreaAt(floor, 267), 0);
        Assert.Equal(3120.0 * 2120 - 2560.0 * 1560, AreaAt(floor, 133), 0);
    }

    [Fact]
    public void WallEdgeStyle_NeverMakesSteps()
    {
        var plan = LivingRoom();
        plan.Zone(0, 0, 4000, 5000, 600, EdgeStyle.Wall); // split level

        var floor = Assert.Single(plan.Floors());

        Assert.Equal(2, floor.Regions.Count);
        Assert.Equal(4800, RiserLength(floor, 0, 600), 0);
        Assert.Empty(floor.Warnings);
    }

    [Fact]
    public void StackedZones_LaterZoneWins()
    {
        var plan = LivingRoom();
        plan.Zone(1000, 1000, 5000, 4000, 170);
        plan.Zone(2000, 2000, 3000, 3000, 340);

        var floor = Assert.Single(plan.Floors());

        Assert.Equal(1000.0 * 1000, AreaAt(floor, 340), 0);
        Assert.Equal(4000.0 * 3000 - 1000.0 * 1000, AreaAt(floor, 170), 0);
        Assert.Equal(4000, RiserLength(floor, 170, 340), 0);
        Assert.Equal(2 * (4000 + 3000), RiserLength(floor, 0, 170), 0);
        Assert.Equal(340, FloorLayout.HeightAt(plan.Level.FloorZones, new PointD(2500, 2500)));
        Assert.Equal(170, FloorLayout.HeightAt(plan.Level.FloorZones, new PointD(1500, 1500)));
        Assert.Equal(0, FloorLayout.HeightAt(plan.Level.FloorZones, new PointD(500, 500)));
    }

    [Fact]
    public void ZoneAcrossRoomBoundary_IsClippedPerRoom_NoFloorUnderWalls()
    {
        var plan = LivingRoom();
        plan.Wall(4000, 0, 4000, 5000, 200); // two rooms
        plan.Zone(3000, 1000, 5000, 2000, 170); // spans the middle wall

        var floors = plan.Floors();

        Assert.Equal(2, floors.Count);
        Assert.All(floors, f => Assert.Equal(900.0 * 1000, AreaAt(f, 170), 0)); // 1000 minus half the wall
        Assert.All(floors, f => Assert.Equal(1000 + 900 * 2, RiserLength(f, 0, 170), 0));
    }

    [Fact]
    public void SunkenZoneAtWall_GetsSkirtUpToTheLevelFloor()
    {
        var plan = LivingRoom();
        plan.Zone(0, 0, 3000, 2000, -150); // in the corner, one step deep

        var floor = Assert.Single(plan.Floors());

        // Free edges (2900 + 1900) plus skirts along the two inner wall faces (x = 100, y = 100).
        Assert.Equal(2 * (2900 + 1900), RiserLength(floor, -150, 0), 0);
        static bool OnWallFace(Riser r) => (r.A.X == 100 && r.B.X == 100) || (r.A.Y == 100 && r.B.Y == 100);
        Assert.Equal(2900 + 1900, floor.Risers.Where(OnWallFace).Sum(r => r.Length), 0);
    }

    [Fact]
    public void ZoneAt_ReturnsTopMostZone()
    {
        var plan = LivingRoom();
        var a = plan.Zone(1000, 1000, 5000, 4000, 170);
        var b = plan.Zone(2000, 2000, 3000, 3000, 340);

        Assert.Equal(b, FloorLayout.ZoneAt(plan.Level.FloorZones, new PointD(2500, 2500))!.Id);
        Assert.Equal(a, FloorLayout.ZoneAt(plan.Level.FloorZones, new PointD(4500, 3500))!.Id);
        Assert.Null(FloorLayout.ZoneAt(plan.Level.FloorZones, new PointD(500, 500)));
    }

    [Fact]
    public void Triangles_CoverEachRegion()
    {
        var plan = LivingRoom();
        plan.Zone(2500, 1000, 5500, 4000, -450);

        foreach (var region in Assert.Single(plan.Floors()).Regions)
        {
            double sum = 0;
            for (var i = 0; i < region.Triangles.Length; i += 3)
                sum += Polygons.SignedArea(region.Triangles[i..(i + 3)]);
            Assert.Equal(region.Area, sum, 0);
        }
    }
}
