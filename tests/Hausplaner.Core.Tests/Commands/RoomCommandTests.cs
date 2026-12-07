using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;

namespace Hausplaner.Core.Tests.Commands;

public class RoomCommandTests
{
    private static Room RoomAt(Plan plan, int x, int y) =>
        RoomDetection.RoomAt(RoomDetection.Detect(plan.Level), new PointD(x, y))!;

    private static bool Rename(Plan plan, int x, int y, string name) =>
        plan.Stack.Execute(new SetRoomNameCommand(plan.Project, plan.Level.Id, new PointD(x, y), name));

    [Fact]
    public void Rectangle_CreatesFourConnectedWalls()
    {
        var plan = new Plan();

        Assert.True(plan.Stack.Execute(new AddRectangleCommand(plan.Project, plan.Level.Id, new(5000, 4000), new(0, 0), 240)));

        Assert.Equal(4, plan.Level.Walls.Count);
        Assert.Equal(4, plan.Level.Nodes.Count);
        Assert.Single(RoomDetection.Detect(plan.Level));
        plan.Stack.Undo();
        Assert.Empty(plan.Level.Walls);
    }

    [Fact]
    public void Rectangle_AdjoiningExistingRoom_SharesWall()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 4000, 4000);

        plan.Stack.Execute(new AddRectangleCommand(plan.Project, plan.Level.Id, new(4000, 0), new(7000, 3000), 240));

        Assert.Equal(2, RoomDetection.Detect(plan.Level).Count);
        plan.AssertInvariants();
    }

    [Fact]
    public void DegenerateRectangle_IsRejected()
    {
        var plan = new Plan();

        Assert.False(plan.Stack.Execute(new AddRectangleCommand(plan.Project, plan.Level.Id, new(0, 0), new(0, 3000), 240)));
    }

    [Fact]
    public void Rename_CreatesInfoAnchoredInsideRoom_AndIsUndoable()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 5000, 4000);

        Assert.True(Rename(plan, 1000, 1000, "Wohnzimmer"));

        var room = RoomAt(plan, 1000, 1000);
        Assert.Equal("Wohnzimmer", room.DisplayName);
        var info = Assert.Single(plan.Level.RoomInfos);
        Assert.True(room.Contains(new PointD(info.AnchorX, info.AnchorY)));

        plan.Stack.Undo();
        Assert.Equal(Room.DefaultName, RoomAt(plan, 1000, 1000).DisplayName);
        Assert.Empty(plan.Level.RoomInfos);
    }

    [Fact]
    public void Rename_ExistingInfo_ChangesNameOnly()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 5000, 4000);
        Rename(plan, 1000, 1000, "Wohnzimmer");
        var before = plan.Level.RoomInfos[0];

        Rename(plan, 4000, 3000, "  Küche ");

        var after = Assert.Single(plan.Level.RoomInfos);
        Assert.Equal("Küche", after.Name);
        Assert.Equal((before.Id, before.AnchorX, before.AnchorY), (after.Id, after.AnchorX, after.AnchorY));
        Assert.False(Rename(plan, 4000, 3000, "Küche"));
    }

    [Fact]
    public void Rename_OutsideRooms_IsRejected()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 5000, 4000);

        Assert.False(Rename(plan, 9000, 9000, "Garten"));
    }

    [Fact]
    public void SplittingARoom_PartWithAnchorKeepsName()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 8000, 4000);
        Rename(plan, 4000, 2000, "Wohnen");
        var anchorX = plan.Level.RoomInfos[0].AnchorX;

        var splitX = anchorX < 4000 ? 6000 : 2000; // split away from the anchor
        plan.Wall(splitX, 0, splitX, 4000, 115);

        var named = RoomDetection.Detect(plan.Level).Where(r => r.Info is not null).ToList();
        Assert.Single(named);
        Assert.True(named[0].Contains(new PointD(anchorX, plan.Level.RoomInfos[0].AnchorY)));
        Assert.Equal(2, RoomDetection.Detect(plan.Level).Count);
    }

    [Fact]
    public void MergingRooms_FirstInfoWins()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 8000, 4000);
        plan.Wall(4000, 0, 4000, 4000, 115);
        Rename(plan, 1000, 2000, "Wohnen");
        Rename(plan, 7000, 2000, "Essen");
        var middle = plan.Level.Walls.Single(w => plan.HasWallId(w.Id, 4000, 0, 4000, 4000));

        plan.Stack.Execute(new DeleteElementsCommand(plan.Project, plan.Level.Id, [middle.Id], []));

        var room = Assert.Single(RoomDetection.Detect(plan.Level));
        Assert.Equal("Wohnen", room.DisplayName);
    }
}
