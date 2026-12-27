using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;
using Hausplaner.Core.Serialization;

namespace Hausplaner.Core.Tests.Geometry;

public class WallAlignTests
{
    private static (double MinX, double MinY, double MaxX, double MaxY) Bounds(IEnumerable<PointD> points)
    {
        var list = points.ToList();
        return (list.Min(p => p.X), list.Min(p => p.Y), list.Max(p => p.X), list.Max(p => p.Y));
    }

    [Theory]
    [InlineData(WallAlign.Left, 0, 200)]
    [InlineData(WallAlign.Right, -200, 0)]
    [InlineData(WallAlign.Center, -100, 100)]
    public void FreeWall_BodyLiesOnTheChosenSide(WallAlign align, double minY, double maxY)
    {
        var plan = new Plan();
        plan.Stack.Execute(new AddWallCommand(plan.Project, plan.Level.Id, new(0, 0), new(1000, 0), 200, align: align));

        var poly = WallOutlines.Compute(plan.Level).Walls[plan.Level.Walls[0].Id];

        Assert.Equal((0, minY, 1000, maxY), Bounds(poly));
    }

    [Theory]
    [InlineData(WallAlign.Center, true, -100, 175)]
    [InlineData(WallAlign.Center, false, -175, 100)]
    [InlineData(WallAlign.Left, true, 0, 275)]
    [InlineData(WallAlign.Left, false, -75, 200)]
    [InlineData(WallAlign.Right, true, -200, 75)]
    [InlineData(WallAlign.Right, false, -275, 0)]
    public void ThickenToOneSide_OtherFaceStays(WallAlign align, bool left, double minY, double maxY)
    {
        var plan = new Plan();
        plan.Stack.Execute(new AddWallCommand(plan.Project, plan.Level.Id, new(0, 0), new(1000, 0), 200, align: align));
        var id = plan.Level.Walls[0].Id;

        Assert.True(plan.Stack.Execute(new ThickenWallCommand(plan.Project, plan.Level.Id, id, 75, left)));

        Assert.Equal(275, plan.Level.Walls[0].Thickness);
        Assert.Equal((0, minY, 1000, maxY), Bounds(WallOutlines.Compute(plan.Level).Walls[id]));
        plan.Stack.Undo();
        Assert.Equal((200, 0), (plan.Level.Walls[0].Thickness, plan.Level.Walls[0].Bias));
    }

    [Fact]
    public void Thicken_ThenThin_BackToTheStart_AndNotBelowTheOtherSide()
    {
        var plan = new Plan();
        plan.Stack.Execute(new AddWallCommand(plan.Project, plan.Level.Id, new(0, 0), new(1000, 0), 200));
        var id = plan.Level.Walls[0].Id;

        Assert.True(plan.Stack.Execute(new ThickenWallCommand(plan.Project, plan.Level.Id, id, 150, left: true)));
        Assert.True(plan.Stack.Execute(new ThickenWallCommand(plan.Project, plan.Level.Id, id, -150, left: true)));
        Assert.Equal((200, 0), (plan.Level.Walls[0].Thickness, plan.Level.Walls[0].Bias));
        // The left half is 100 mm: thinning it by more would put the face past the axis's other side.
        Assert.False(plan.Stack.Execute(new ThickenWallCommand(plan.Project, plan.Level.Id, id, -150, left: true)));
    }

    [Fact]
    public void ThickenedWall_RoundTrips_AndWorksOnReversedWalls()
    {
        var plan = new Plan();
        plan.Stack.Execute(new AddWallCommand(plan.Project, plan.Level.Id, new(0, 0), new(4000, 0), 240));
        var id = plan.Level.Walls[0].Id;
        plan.Stack.Execute(new ThickenWallCommand(plan.Project, plan.Level.Id, id, 125, left: false));
        var before = WallOutlines.Compute(plan.Level).Walls[id];

        var loaded = ProjectSerializer.Deserialize(ProjectSerializer.Serialize(plan.Project));
        Assert.Equal(plan.Level.Walls[0], loaded.Levels[0].Walls[0]);

        // A wall drawn on into the same line joins the piece; drawn the other way round it must match the mirrored bias.
        plan.Stack.Execute(new AddWallCommand(plan.Project, plan.Level.Id, new(6000, 0), new(4000, 0), 240));
        var piece = plan.Level.Walls.Single(w => w.Id != id).Id;
        Assert.True(plan.Stack.Execute(new ThickenWallCommand(plan.Project, plan.Level.Id, piece, 125, left: true)));
        Assert.Equal((0, -245, 6000, 120), Bounds(WallOutlines.Compute(plan.Level).Walls.Values.SelectMany(p => p)));
        Assert.Equal(-245, Bounds(before).MinY);
    }

    [Fact]
    public void SetAlign_ResetsTheOneSidedThickening()
    {
        var plan = new Plan();
        plan.Stack.Execute(new AddWallCommand(plan.Project, plan.Level.Id, new(0, 0), new(1000, 0), 200));
        var id = plan.Level.Walls[0].Id;
        plan.Stack.Execute(new ThickenWallCommand(plan.Project, plan.Level.Id, id, 100, left: true));

        plan.Stack.Execute(new SetWallAlignCommand(plan.Project, plan.Level.Id, [id], WallAlign.Left));

        Assert.Equal((0, 0, 1000, 300), Bounds(WallOutlines.Compute(plan.Level).Walls[id]));
    }

    [Theory]
    [InlineData(0, 0, 6000, 4000)]
    [InlineData(6000, 4000, 0, 0)] // drawn the other way round: same result
    [InlineData(0, 4000, 6000, 0)]
    public void RectangleInside_RectangleIsTheOuterFace(int x1, int y1, int x2, int y2)
    {
        var plan = new Plan();
        plan.Stack.Execute(new AddRectangleCommand(plan.Project, plan.Level.Id, new(x1, y1), new(x2, y2), 365, align: RectangleAlign.Inside));

        var footprint = WallOutlines.Compute(plan.Level);

        Assert.Equal((0, 0, 6000, 4000), Bounds(footprint.Walls.Values.SelectMany(p => p)));
        var room = Assert.Single(RoomDetection.Detect(plan.Level, footprint));
        Assert.Equal((6000 - 730) * (4000 - 730) / 1e6, room.Area / 1e6, 3);
    }

    [Fact]
    public void RectangleOutside_RectangleIsTheInnerFace()
    {
        var plan = new Plan();
        plan.Stack.Execute(new AddRectangleCommand(plan.Project, plan.Level.Id, new(0, 0), new(5000, 4000), 240, align: RectangleAlign.Outside));

        var room = Assert.Single(RoomDetection.Detect(plan.Level));

        Assert.Equal(20.0, room.Area / 1e6, 3);
    }

    [Fact]
    public void ThickerWall_KeepsItsAlignedFaceFlush()
    {
        var plan = new Plan();
        plan.Stack.Execute(new AddRectangleCommand(plan.Project, plan.Level.Id, new(0, 0), new(6000, 4000), 240, align: RectangleAlign.Inside));
        var south = plan.WallBetween(0, 0, 6000, 0);

        plan.Stack.Execute(new SetWallThicknessCommand(plan.Project, plan.Level.Id, [south.Id], 490));

        var footprint = WallOutlines.Compute(plan.Level);
        Assert.Equal((0, 0, 6000, 4000), Bounds(footprint.Walls.Values.SelectMany(p => p)));
        Assert.Equal(490, Bounds(footprint.Walls[south.Id]).MaxY, 6);
    }

    [Fact]
    public void DifferentThicknesses_MeetFlushAtTheOuterCorner()
    {
        // L corner: 365 mm wall along x and 240 mm wall along y, both with the outer face on the axis.
        var plan = new Plan();
        plan.Stack.Execute(new AddWallCommand(plan.Project, plan.Level.Id, new(0, 0), new(4000, 0), 365, align: WallAlign.Left));
        plan.Stack.Execute(new AddWallCommand(plan.Project, plan.Level.Id, new(0, 3000), new(0, 0), 240, align: WallAlign.Left));

        var footprint = WallOutlines.Compute(plan.Level);
        var x = footprint.Walls[plan.WallBetween(0, 0, 4000, 0).Id];
        var y = footprint.Walls[plan.WallBetween(0, 3000, 0, 0).Id];

        Assert.Equal((0, 0), (Bounds(x).MinX, Bounds(x).MinY));
        Assert.Equal((0, 0), (Bounds(y).MinX, Bounds(y).MinY));
        Assert.Contains(x, p => p.X == 240 && p.Y == 365); // inner mitre corner
    }

    [Fact]
    public void OpeningFrame_SitsInTheMiddleOfTheBody()
    {
        var plan = new Plan();
        plan.Stack.Execute(new AddWallCommand(plan.Project, plan.Level.Id, new(0, 0), new(4000, 0), 300, align: WallAlign.Right));
        var door = plan.Door(plan.Level.Walls[0], 2000)!;

        var frame = OpeningPlacement.Frame(plan.Level, plan.Level.Openings.Single(o => o.Id == door));

        Assert.Equal(-150, frame.Center.Y, 6);
        Assert.Equal(plan.Level.Walls[0].Id, HitTest.WallAt(plan.Level, new PointD(1000, -280), 0)?.Id);
        Assert.Null(HitTest.WallAt(plan.Level, new PointD(1000, 100), 0));
    }

    [Fact]
    public void Joining_KeepsAlignmentAlongTheJoinedWall()
    {
        var plan = new Plan();
        plan.Stack.Execute(new AddWallCommand(plan.Project, plan.Level.Id, new(2000, 0), new(0, 0), 240, align: WallAlign.Right));
        plan.Stack.Execute(new AddWallCommand(plan.Project, plan.Level.Id, new(2000, 0), new(6000, 0), 240, align: WallAlign.Left));
        plan.Wall(2000, 0, 2000, 3000);
        var t = plan.WallBetween(2000, 0, 2000, 3000);

        plan.Stack.Execute(new DeleteElementsCommand(plan.Project, plan.Level.Id, [t.Id], []));

        var wall = Assert.Single(plan.Level.Walls);
        var footprint = WallOutlines.Compute(plan.Level);
        Assert.Equal((0, 0, 6000, 240), Bounds(footprint.Walls[wall.Id]));
    }

    [Fact]
    public void Joining_DoesNotMergeOppositeAlignments()
    {
        var plan = new Plan();
        plan.Stack.Execute(new AddWallCommand(plan.Project, plan.Level.Id, new(0, 0), new(2000, 0), 240, align: WallAlign.Left));
        plan.Stack.Execute(new AddWallCommand(plan.Project, plan.Level.Id, new(2000, 0), new(6000, 0), 240, align: WallAlign.Right));
        plan.Wall(2000, 0, 2000, 3000);
        var t = plan.WallBetween(2000, 0, 2000, 3000);

        plan.Stack.Execute(new DeleteElementsCommand(plan.Project, plan.Level.Id, [t.Id], []));

        Assert.Equal(2, plan.Level.Walls.Count);
    }

    [Fact]
    public void Align_IsSavedAndLoaded_CenterIsOmitted()
    {
        var plan = new Plan();
        plan.Stack.Execute(new AddWallCommand(plan.Project, plan.Level.Id, new(0, 0), new(1000, 0), 240, align: WallAlign.Left));
        plan.Wall(0, 1000, 1000, 1000);

        var json = ProjectSerializer.Serialize(plan.Project);
        var loaded = ProjectSerializer.Deserialize(json);

        Assert.Single(System.Text.RegularExpressions.Regex.Matches(json, "\"align\""));
        Assert.Contains("\"align\": \"left\"", json);
        Assert.Equal([WallAlign.Left, WallAlign.Center], loaded.Levels[0].Walls.OrderBy(w => loaded.Levels[0].GetNode(w.A).Y).Select(w => w.Align));
    }

    [Fact]
    public void LockedWall_AndItsNodes_CannotBeMoved_OtherWallsCan()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 4000, 0);
        plan.Wall(4000, 0, 4000, 3000);
        plan.Wall(0, 5000, 4000, 5000);
        var locked = plan.WallBetween(0, 0, 4000, 0);
        Assert.True(plan.Stack.Execute(new SetWallLockedCommand(plan.Project, plan.Level.Id, [locked.Id], true)));

        Assert.False(plan.Stack.Execute(new MoveNodesCommand(plan.Project, plan.Level.Id, [locked.A, locked.B], new Point2(0, 500))));
        Assert.False(plan.Stack.Execute(new MoveNodesCommand(plan.Project, plan.Level.Id, [plan.Node(4000, 0).Id], new Point2(100, 0))));
        Assert.True(plan.Stack.Execute(new MoveNodesCommand(plan.Project, plan.Level.Id, [plan.Node(0, 5000).Id], new Point2(0, 100))));
        Assert.True(plan.HasWall(0, 0, 4000, 0));

        var loaded = ProjectSerializer.Deserialize(ProjectSerializer.Serialize(plan.Project));
        Assert.Single(loaded.Levels[0].Walls, w => w.Locked);
    }

    [Fact]
    public void SetAlign_IsUndoable()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 1000, 0);
        var id = plan.Level.Walls[0].Id;

        Assert.True(plan.Stack.Execute(new SetWallAlignCommand(plan.Project, plan.Level.Id, [id], WallAlign.Right)));
        Assert.Equal(WallAlign.Right, plan.Level.Walls[0].Align);
        plan.Stack.Undo();
        Assert.Equal(WallAlign.Center, plan.Level.Walls[0].Align);
    }
}
