using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Tests.Commands;

public class GroupCommandTests
{
    private static Plan House()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 5000, 4000);
        Assert.NotNull(plan.Window(plan.WallBetween(0, 0, 5000, 0), 2500));
        Assert.True(plan.Stack.Execute(new SetRoomNameCommand(plan.Project, plan.Level.Id, new PointD(2500, 2000), "Bad")));
        Assert.True(plan.Stack.Execute(new AddFurnitureCommand(plan.Project, plan.Level.Id, "bedside_table", new Point2(2000, 2000), 0, 1600, 2000, 450)));
        plan.Zone(3500, 500, 4500, 1500, 170);
        return plan;
    }

    [Fact]
    public void InRectangle_TakesOnlyWhatIsCompletelyInside()
    {
        var plan = House();
        plan.Wall(5000, 2000, 9000, 2000); // sticks out of the frame

        var set = ElementSet.InRectangle(plan.Project, plan.Level, new PointD(-500, -500), new PointD(5500, 4500));

        Assert.Equal(5, set.Walls.Count); // the rectangle, split at the T-junction, without the outer wall
        Assert.Single(set.Openings);
        Assert.Single(set.Zones);
        Assert.Single(set.Furniture);
        Assert.Empty(ElementSet.InRectangle(plan.Project, plan.Level, new PointD(100, 100), new PointD(200, 200)).Walls);
    }

    [Fact]
    public void Toggle_AddsAndRemoves()
    {
        var plan = House();
        var wall = plan.Level.Walls[0].Id;
        var set = ElementSet.Of(plan.Level, wall).Toggle(plan.Level, plan.Level.Furniture[0].Id);
        Assert.Equal(2, set.Count);
        Assert.Equal(1, set.Toggle(plan.Level, wall).Count);
        Assert.Same(set, set.Toggle(plan.Level, "nope"));
    }

    [Fact]
    public void Move_TakesEverythingAlong_AndUndoes()
    {
        var plan = House();
        var before = plan.Level.Nodes.Select(n => n.Position).OrderBy(p => p.X).ThenBy(p => p.Y).ToList();
        var set = ElementSet.InRectangle(plan.Project, plan.Level, new PointD(-500, -500), new PointD(5500, 4500));

        Assert.True(plan.Stack.Execute(new MoveElementsCommand(plan.Project, plan.Level.Id, set, new Point2(1000, 500))));

        Assert.Equal(before.Select(p => p + new Point2(1000, 500)), plan.Level.Nodes.Select(n => n.Position).OrderBy(p => p.X).ThenBy(p => p.Y));
        Assert.Equal(new Point2(3000, 2500), plan.Level.Furniture[0].Position);
        Assert.Equal(new Point2(4500, 1000), plan.Level.FloorZones[0].Polygon[0]);
        Assert.Equal("Bad", Assert.Single(RoomDetection.Detect(plan.Level)).DisplayName);
        Assert.Single(plan.Level.Openings);

        plan.Stack.Undo();
        Assert.Equal(new Point2(2000, 2000), plan.Level.Furniture[0].Position);
    }

    [Fact]
    public void Move_PartOfTheWalls_StretchesTheOthers_FixedWallsBlock()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 5000, 4000);
        var east = plan.WallBetween(5000, 0, 5000, 4000);
        Assert.True(plan.Stack.Execute(new MoveElementsCommand(plan.Project, plan.Level.Id, ElementSet.Of(plan.Level, east.Id), new Point2(1000, 0))));
        Assert.True(plan.HasWall(0, 0, 6000, 0));
        plan.AssertInvariants();

        var north = plan.WallBetween(0, 4000, 6000, 4000);
        Assert.True(plan.Stack.Execute(new SetWallLockedCommand(plan.Project, plan.Level.Id, [north.Id], true)));
        var moved = plan.WallBetween(6000, 0, 6000, 4000);
        Assert.False(plan.Stack.Execute(new MoveElementsCommand(plan.Project, plan.Level.Id, ElementSet.Of(plan.Level, moved.Id), new Point2(500, 0))));
    }

    [Fact]
    public void Paste_IntoAnotherLevel_AtTheSamePlace_KeepsOpeningsAndRoomNames()
    {
        var plan = House();
        var set = ElementSet.InRectangle(plan.Project, plan.Level, new PointD(-500, -500), new PointD(5500, 4500));
        var clip = ElementClip.From(plan.Level, set);
        var add = new AddLevelCommand(plan.Project);
        Assert.True(plan.Stack.Execute(add));
        var upper = plan.Project.GetLevel(add.NewLevelId!);

        var paste = new PasteElementsCommand(plan.Project, upper.Id, clip, default);
        Assert.True(plan.Stack.Execute(paste));

        Assert.Equal(4, upper.Walls.Count); // the copied outer walls coincide with the ones taken over
        Assert.Single(upper.Openings);
        Assert.Single(upper.Furniture);
        Assert.Single(upper.FloorZones);
        Assert.Equal("Bad", Assert.Single(RoomDetection.Detect(upper)).DisplayName);
        Assert.All(paste.Pasted.Walls, id => Assert.NotNull(upper.FindWall(id)));
        Assert.Single(paste.Pasted.Furniture);
    }

    [Fact]
    public void Paste_Shifted_IsIndependentOfTheOriginal()
    {
        var plan = House();
        var set = ElementSet.InRectangle(plan.Project, plan.Level, new PointD(-500, -500), new PointD(5500, 4500));
        var clip = ElementClip.From(plan.Level, set);
        Assert.True(plan.Stack.Execute(new DeleteElementsCommand(plan.Project, plan.Level.Id, set.Walls, [], set.Zones, set.Openings,
            furnitureIds: set.Furniture)));
        Assert.Empty(plan.Level.Walls);

        var paste = new PasteElementsCommand(plan.Project, plan.Level.Id, clip, new Point2(10000, 0));
        Assert.True(plan.Stack.Execute(paste));

        Assert.True(plan.HasWall(10000, 0, 15000, 0));
        Assert.Equal(4, paste.Pasted.Walls.Count);
        Assert.Equal(new Point2(12000, 2000), plan.Level.Furniture[0].Position);
        Assert.Equal("Bad", Assert.Single(RoomDetection.Detect(plan.Level)).DisplayName);
        Assert.Equal(new Point2(2500, 2000), clip.Centre);
        plan.AssertInvariants();
    }

    [Fact]
    public void Paste_AcrossAnExistingWall_OnlyCountsThePastedPieces()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 0, 4000);
        var clip = ElementClip.From(plan.Level, ElementSet.Of(plan.Level, plan.Level.Walls[0].Id));
        plan.Wall(-2000, 2000, 2000, 2000); // will be crossed by the pasted copy

        var paste = new PasteElementsCommand(plan.Project, plan.Level.Id, clip, new Point2(1000, 0));
        Assert.True(plan.Stack.Execute(paste));

        Assert.Equal(2, paste.Pasted.Walls.Count);
        Assert.All(paste.Pasted.Walls, id =>
        {
            var w = plan.Level.GetWall(id);
            Assert.Equal(1000, plan.Level.GetNode(w.A).X);
            Assert.Equal(1000, plan.Level.GetNode(w.B).X);
        });
    }
}
