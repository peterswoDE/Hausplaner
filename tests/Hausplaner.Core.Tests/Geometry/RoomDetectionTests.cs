using Hausplaner.Core.Geometry;

namespace Hausplaner.Core.Tests.Geometry;

public class RoomDetectionTests
{
    private static IReadOnlyList<Room> Rooms(Plan plan) => RoomDetection.Detect(plan.Level);

    [Fact]
    public void Rectangle_IsOneRoomWithNetArea()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 5000, 4000);

        var room = Assert.Single(Rooms(plan));

        Assert.Equal(4760.0 * 3760.0, room.Area, 0);
        Assert.Equal(4, room.WallIds.Count);
        Assert.True(Polygons.SignedArea(room.Floor[0]) > 0);
        Assert.True(room.Contains(new PointD(2500, 2000)));
        Assert.False(room.Contains(new PointD(6000, 2000)));
        Assert.True(Polygons.Contains(room.Floor, room.LabelPoint));
    }

    [Fact]
    public void OpenChain_IsNoRoom()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 5000, 0);
        plan.Wall(5000, 0, 5000, 4000);
        plan.Wall(5000, 4000, 0, 4000);

        Assert.Empty(Rooms(plan));
    }

    [Fact]
    public void LShape_IsOneRoom()
    {
        var plan = new Plan();
        int[][] pts = [[0, 0], [6000, 0], [6000, 3000], [3000, 3000], [3000, 6000], [0, 6000]];
        for (var i = 0; i < pts.Length; i++)
            plan.Wall(pts[i][0], pts[i][1], pts[(i + 1) % pts.Length][0], pts[(i + 1) % pts.Length][1], 200);

        var room = Assert.Single(Rooms(plan));

        // Inner L: bottom band 5800 × 2800 plus upper arm 2800 × 3000.
        var inner = (5800.0 * 2800) + (2800.0 * 3000);
        Assert.Equal(inner, room.Area, 0);
        Assert.Equal(6, room.WallIds.Count);
        Assert.True(Polygons.Contains(room.Floor, room.LabelPoint));
    }

    [Fact]
    public void TJunctionWall_SplitsIntoTwoRooms()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 8000, 5000);
        plan.Wall(3000, 0, 3000, 5000, 115);

        var rooms = Rooms(plan).OrderBy(r => r.LabelPoint.X).ToList();

        Assert.Equal(2, rooms.Count);
        Assert.Equal((3000 - 120 - 57.5) * 4760, rooms[0].Area, 0);
        Assert.Equal((5000 - 120 - 57.5) * 4760, rooms[1].Area, 0);
    }

    [Fact]
    public void RoomInRoom_IslandIsHoleOfOuterRoom()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 10000, 10000, 200);
        plan.Rect(4000, 4000, 6000, 6000, 200);

        var rooms = Rooms(plan).OrderByDescending(r => r.Area).ToList();

        Assert.Equal(2, rooms.Count);
        Assert.Equal(9800.0 * 9800 - 2200.0 * 2200, rooms[0].Area, 0);
        Assert.Equal(1800.0 * 1800, rooms[1].Area, 0);
        Assert.False(rooms[0].Contains(new PointD(5000, 5000)));
        Assert.Same(rooms[1], RoomDetection.RoomAt(rooms, new PointD(5000, 5000)));
        Assert.Same(rooms[0], RoomDetection.RoomAt(rooms, new PointD(2000, 2000)));
        Assert.True(Polygons.Contains(rooms[0].Floor, rooms[0].LabelPoint));
    }

    [Fact]
    public void DanglingWall_DoesNotSplitRoom_ButReducesArea()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 6000, 4000, 200);
        plan.Wall(3000, 0, 3000, 2000, 100);

        var room = Assert.Single(Rooms(plan));

        // The stub reaches from the inner face (y = 100) to its square end (y = 2000).
        Assert.Equal(5800.0 * 3800 - 100.0 * 1900, room.Area, 0);
    }

    [Fact]
    public void LabelPoint_KeepsClearOfWallsStickingIntoTheRoom()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 6000, 5000);
        plan.Wall(0, 2500, 3500, 2500, 240);

        var room = Assert.Single(Rooms(plan));

        Assert.True(Polygons.Contains(room.Floor, room.LabelPoint));
        var stubDistance = SegmentMath.DistanceToSegment(room.LabelPoint, new PointD(0, 2500), new PointD(3500, 2500));
        Assert.True(stubDistance > 900, $"label {room.LabelPoint} only {stubDistance:0} mm from the stub wall");
    }

    [Fact]
    public void LabelPoint_OfRectangle_IsCentred()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 5000, 4000);

        var p = Assert.Single(Rooms(plan)).LabelPoint;

        Assert.Equal(2500, p.X, 0);
        Assert.InRange(p.Y, 1700, 2300);
    }

    [Fact]
    public void SeparateHouses_AreSeparateRooms()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 3000, 3000);
        plan.Rect(5000, 0, 8000, 3000);

        Assert.Equal(2, Rooms(plan).Count);
    }

    [Fact]
    public void FloorTriangles_CoverTheFloorArea()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 10000, 10000, 200);
        plan.Rect(4000, 4000, 6000, 6000, 200);

        foreach (var room in Rooms(plan))
        {
            Assert.Equal(0, room.FloorTriangles.Length % 3);
            double sum = 0;
            for (var i = 0; i < room.FloorTriangles.Length; i += 3)
                sum += Math.Abs(Polygons.SignedArea(room.FloorTriangles[i..(i + 3)]));
            Assert.Equal(room.Area, sum, 0);
        }
    }

    [Fact]
    public void SlantedWall_RoomIsDetected()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 5000, 0);
        plan.Wall(5000, 0, 2500, 4000);
        plan.Wall(2500, 4000, 0, 0);

        var room = Assert.Single(Rooms(plan));
        Assert.True(room.Area > 0 && room.Area < 5000.0 * 4000 / 2);
    }
}
