using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Tests.Geometry;

public class StairLayoutTests
{
    // Default level: 2500 wall + 200 slab = 2700 to climb; max riser 180 → 15 risers, 14 treads of 280.
    private static readonly ProjectSettings Settings = new();

    private static StairGeometry Stair(Plan plan, params Point2[] path)
    {
        var cmd = new AddStairCommand(plan.Project, plan.Level.Id, path, 1000);
        Assert.True(plan.Stack.Execute(cmd));
        return StairLayout.Compute(plan.Level.FindStair(cmd.StairId!)!, plan.Level, Settings);
    }

    [Fact]
    public void Straight_SuggestedLength_GivesFifteenRisersOf180()
    {
        var plan = new Plan();
        var length = StairLayout.SuggestLastLength([new(0, 0)], 1000, 2700, Settings);
        Assert.Equal(14 * 280, length);

        var stair = Stair(plan, new(0, 0), new(length, 0));

        Assert.Equal((15, 180.0), (stair.Risers, stair.RiserHeight));
        Assert.Equal(Enumerable.Range(1, 14).Select(k => k * 180), stair.Steps.Select(s => s.Height));
        Assert.Equal(3920.0 * 1000, stair.Footprint.Sum(p => Polygons.SignedArea(p)), 0);
        Assert.Null(stair.Warning);
        Assert.All(stair.Steps, s => Assert.True(Polygons.SignedArea(s.Polygon) > 0));
    }

    [Fact]
    public void TooShort_Warns()
    {
        var stair = Stair(new Plan(), new(0, 0), new(2800, 0));

        Assert.Equal(11, stair.Risers);
        Assert.Contains("zu kurz", stair.Warning);
    }

    [Fact]
    public void LShape_HasLandingAtTheCorner()
    {
        var plan = new Plan();
        var last = StairLayout.SuggestLastLength([new(0, 0), new(2000, 0)], 1000, 2700, Settings);
        Assert.Equal(8 * 280 + 500, last); // first flight 1500 mm → 5 treads, landing, 8 treads

        var stair = Stair(plan, new(0, 0), new(2000, 0), new(2000, last));

        Assert.Equal(15, stair.Risers);
        var landing = Assert.Single(stair.Steps, s => s.IsLanding);
        Assert.Equal(6 * 180, landing.Height);
        Assert.Equal(1000.0 * 1000, Polygons.SignedArea(landing.Polygon), 0);
        Assert.Equal(1500.0 * 1000 + 1000 * 1000 + 2240.0 * 1000, stair.Footprint.Sum(p => Polygons.SignedArea(p)), 0);
        Assert.True(stair.Steps.Zip(stair.Steps.Skip(1)).All(p => p.Second.Height > p.First.Height));
    }

    [Fact]
    public void UShape_TwoLandingsSideBySide()
    {
        var plan = new Plan();
        var stair = Stair(plan, new(0, 0), new(2500, 0), new(2500, 1000), new(500, 1000));

        Assert.Equal(2, stair.Steps.Count(s => s.IsLanding));
        Assert.Equal(1000.0 * 2000 + 2000 * 1000 + 1500 * 1000, stair.Footprint.Sum(p => Polygons.SignedArea(p)), 0);
    }

    [Theory]
    [InlineData(new[] { 0, 0, 2000, 0, 3000, 1000 })]           // 45° turn
    [InlineData(new[] { 0, 0, 400, 0, 400, 3000 })]             // first flight shorter than half the landing
    [InlineData(new[] { 0, 0, 1000, 0, 1000, 1000, 2000, 1000, 2000, 2000 })] // five points
    public void InvalidPaths_AreRejected(int[] c)
    {
        var path = Enumerable.Range(0, c.Length / 2).Select(i => new Point2(c[2 * i], c[2 * i + 1])).ToList();
        Assert.NotNull(StairLayout.Validate(path, 1000));
        var plan = new Plan();
        Assert.False(plan.Stack.Execute(new AddStairCommand(plan.Project, plan.Level.Id, path, 1000)));
    }

    [Fact]
    public void UpperFloor_GetsAHoleAboveTheStair()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 6000, 5000, 200);
        Stair(plan, new(1000, 1000), new(4920, 1000));
        var add = new AddLevelCommand(plan.Project);
        plan.Stack.Execute(add);
        var og = plan.Project.GetLevel(add.NewLevelId!);
        plan.Stack.Execute(new AddRectangleCommand(plan.Project, og.Id, new(0, 0), new(6000, 5000), 200));

        var holes = StairLayout.FloorHoles(plan.Project, og);
        var floors = FloorLayout.ComputeAll(RoomDetection.Detect(og), og, Settings, holes);

        Assert.Single(holes);
        Assert.Equal(5800.0 * 4800 - 3920 * 1000, floors.Single().Regions.Sum(r => r.Area), 0);
        Assert.Empty(StairLayout.FloorHoles(plan.Project, plan.Level));
    }

    [Fact]
    public void EditStair_MovesAndChangesWidth()
    {
        var plan = new Plan();
        var cmd = new AddStairCommand(plan.Project, plan.Level.Id, [new(0, 0), new(3920, 0)], 1000);
        plan.Stack.Execute(cmd);

        plan.Stack.Execute(new EditStairCommand(plan.Project, plan.Level.Id, cmd.StairId!, new Point2(100, 200), width: 900));

        var s = plan.Level.FindStair(cmd.StairId!)!;
        Assert.Equal((new Point2(100, 200), 900), (s.Path[0], s.Width));
        Assert.False(plan.Stack.Execute(new EditStairCommand(plan.Project, plan.Level.Id, cmd.StairId!, width: 100)));
        plan.Stack.Execute(new DeleteElementsCommand(plan.Project, plan.Level.Id, [], [], stairIds: [cmd.StairId!]));
        Assert.Empty(plan.Level.Stairs);
    }

    [Fact]
    public void FloatingStair_HasOnlyTreads_AndIsSavedAndLoaded()
    {
        var plan = new Plan();
        var geometry = Stair(plan, new(0, 0), new(14 * 280, 0));
        var id = geometry.Stair.Id;
        var solid = Hausplaner.Core.Meshing.StairMesher.Build(plan.Level, geometry);
        Assert.Contains(solid.Positions, p => p.Y < 0.001f && p.X > 3.0f); // the last step reaches down to the floor

        Assert.True(plan.Stack.Execute(new EditStairCommand(plan.Project, plan.Level.Id, id, floating: true)));
        var floating = StairLayout.Compute(plan.Level.FindStair(id)!, plan.Level, Settings);
        var mesh = Hausplaner.Core.Meshing.StairMesher.Build(plan.Level, floating);

        // Apart from the lowest tread, nothing touches the floor; each tread is 60 mm thick.
        Assert.All(mesh.Positions.Where(p => p.X > 0.3f), p => Assert.True(p.Y > 0.1f));
        var loaded = Hausplaner.Core.Serialization.ProjectSerializer.Deserialize(
            Hausplaner.Core.Serialization.ProjectSerializer.Serialize(plan.Project));
        Assert.True(loaded.Levels[0].Stairs.Single().Floating);
        plan.Stack.Undo();
        Assert.False(plan.Level.FindStair(id)!.Floating);
    }
}
