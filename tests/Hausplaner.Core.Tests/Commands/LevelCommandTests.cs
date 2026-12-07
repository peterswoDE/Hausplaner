using Hausplaner.Core.Commands;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Tests.Commands;

public class LevelCommandTests
{
    [Fact]
    public void AddLevel_StacksOnTop_CopiesExteriorWallsButNotPlainInteriorWalls()
    {
        var plan = new Plan();
        plan.Stack.Execute(new AddRectangleCommand(plan.Project, plan.Level.Id, new(0, 0), new(8000, 5000), 240, loadBearing: true));
        plan.Wall(3000, 0, 3000, 5000, 115); // interior, not load-bearing
        var cmd = new AddLevelCommand(plan.Project);

        Assert.True(plan.Stack.Execute(cmd));

        var og = plan.Project.GetLevel(cmd.NewLevelId!);
        Assert.Equal(("OG", 2700), (og.Name, og.Elevation));
        Assert.Equal(4, og.Walls.Count);
        Assert.All(og.Walls, w => Assert.True(w.LoadBearing && w.Thickness == 240));
        Assert.Equal(plan.Level.Nodes.Where(n => n.X != 3000).Select(n => n.Position).OrderBy(p => p.X).ThenBy(p => p.Y),
            og.Nodes.Select(n => n.Position).OrderBy(p => p.X).ThenBy(p => p.Y));

        plan.Stack.Undo();
        Assert.Single(plan.Project.Levels);
        plan.Stack.Redo();
        Assert.Same(og, plan.Project.Levels[1]);
    }

    [Fact]
    public void AddLevel_CopiesExteriorWallsThatAreNotLoadBearing_AndLoadBearingInteriorWalls()
    {
        var plan = new Plan();
        plan.Stack.Execute(new AddRectangleCommand(plan.Project, plan.Level.Id, new(0, 0), new(8000, 5000), 240));
        plan.Stack.Execute(new AddWallCommand(plan.Project, plan.Level.Id, new(3000, 0), new(3000, 5000), 175, loadBearing: true));
        plan.Wall(3000, 2500, 8000, 2500, 115); // interior, not load-bearing
        var cmd = new AddLevelCommand(plan.Project);

        Assert.True(plan.Stack.Execute(cmd));

        var og = plan.Project.GetLevel(cmd.NewLevelId!);
        Assert.Equal(7, og.Walls.Count); // top and bottom stay split at the load-bearing wall
        Assert.Equal(6, og.Walls.Count(w => w.Thickness == 240 && !w.LoadBearing));
        Assert.Single(og.Walls, w => w.Thickness == 175 && w.LoadBearing);
        Assert.DoesNotContain(og.Walls, w => w.Thickness == 115);
    }

    [Fact]
    public void AddBasement_GoesBelow_GroundFloorStaysAtZero_CopiesOuterWalls()
    {
        var plan = new Plan();
        plan.Stack.Execute(new AddRectangleCommand(plan.Project, plan.Level.Id, new(0, 0), new(8000, 5000), 365, align: RectangleAlign.Inside));
        plan.Wall(3000, 0, 3000, 5000, 115); // interior, not load-bearing
        var eg = plan.Level;
        var cmd = new AddBasementCommand(plan.Project);

        Assert.True(plan.Stack.Execute(cmd));

        var kg = plan.Project.GetLevel(cmd.NewLevelId!);
        Assert.Equal([kg, eg], plan.Project.Levels);
        Assert.Equal(("KG", -2700, 0), (kg.Name, kg.Elevation, eg.Elevation));
        Assert.Same(eg, plan.Project.GroundLevel);
        Assert.True(plan.Project.IsBasement(kg));
        Assert.Equal(4, kg.Walls.Count);
        Assert.All(kg.Walls, w => Assert.Equal(365, w.Thickness));

        var og = new AddLevelCommand(plan.Project);
        plan.Stack.Execute(og);
        Assert.Equal(("OG", 2700), (plan.Project.GetLevel(og.NewLevelId!).Name, plan.Project.GetLevel(og.NewLevelId!).Elevation));

        var second = new AddBasementCommand(plan.Project);
        plan.Stack.Execute(second);
        Assert.Equal(("2. KG", -5400), (plan.Project.GetLevel(second.NewLevelId!).Name, plan.Project.GetLevel(second.NewLevelId!).Elevation));

        plan.Stack.Undo();
        plan.Stack.Undo();
        plan.Stack.Undo();
        Assert.Equal([eg], plan.Project.Levels);
        Assert.Equal(0, eg.Elevation);
    }

    [Fact]
    public void BasementHeightChange_MovesTheBasementDown_NotTheHouseUp()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 4000, 0);
        var cmd = new AddBasementCommand(plan.Project);
        plan.Stack.Execute(cmd);
        var kg = plan.Project.GetLevel(cmd.NewLevelId!);

        plan.Stack.Execute(new SetLevelCommand(plan.Project, kg.Id, wallHeight: 2300));

        Assert.Equal(-2500, kg.Elevation);
        Assert.Equal(0, plan.Project.GroundLevel.Elevation);
    }

    [Fact]
    public void DeleteBasement_KeepsGroundFloor_DeleteGroundFloor_LevelAboveTakesItsPlace()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 4000, 0);
        var eg = plan.Project.GroundLevel;
        var kg = new AddBasementCommand(plan.Project);
        plan.Stack.Execute(kg);
        var og = new AddLevelCommand(plan.Project);
        plan.Stack.Execute(og);

        plan.Stack.Execute(new DeleteLevelCommand(plan.Project, kg.NewLevelId!));
        Assert.Equal((0, 2700), (eg.Elevation, plan.Project.GetLevel(og.NewLevelId!).Elevation));

        plan.Stack.Undo();
        plan.Stack.Execute(new DeleteLevelCommand(plan.Project, eg.Id));
        Assert.Equal(0, plan.Project.GetLevel(og.NewLevelId!).Elevation);
        Assert.Equal(-2700, plan.Project.GetLevel(kg.NewLevelId!).Elevation);
    }

    [Fact]
    public void ThirdLevel_IsNamedSecondUpperFloor()
    {
        var plan = new Plan();
        plan.Stack.Execute(new AddLevelCommand(plan.Project));
        plan.Stack.Execute(new AddLevelCommand(plan.Project));

        Assert.Equal(new[] { "EG", "OG", "2. OG" }, plan.Project.Levels.Select(l => l.Name));
        Assert.Equal(new[] { 0, 2700, 5400 }, plan.Project.Levels.Select(l => l.Elevation));
    }

    [Fact]
    public void ChangingHeights_RestacksLevelsAbove_UndoRestores()
    {
        var plan = new Plan();
        plan.Stack.Execute(new AddLevelCommand(plan.Project));
        plan.Stack.Execute(new AddLevelCommand(plan.Project));

        plan.Stack.Execute(new SetLevelCommand(plan.Project, plan.Level.Id, wallHeight: 2750, slabThickness: 250));

        Assert.Equal(new[] { 0, 3000, 5700 }, plan.Project.Levels.Select(l => l.Elevation));
        plan.Stack.Undo();
        Assert.Equal(new[] { 0, 2700, 5400 }, plan.Project.Levels.Select(l => l.Elevation));
        Assert.Equal(2500, plan.Level.WallHeight);
    }

    [Fact]
    public void Rename_RejectsEmptyName()
    {
        var plan = new Plan();
        Assert.True(plan.Stack.Execute(new SetLevelCommand(plan.Project, plan.Level.Id, name: " Erdgeschoss ")));
        Assert.Equal("Erdgeschoss", plan.Level.Name);
        Assert.False(plan.Stack.Execute(new SetLevelCommand(plan.Project, plan.Level.Id, name: "  ")));
    }

    [Fact]
    public void DeleteLevel_KeepsTheLastOne_LevelsAboveMoveDown()
    {
        var plan = new Plan();
        Assert.False(plan.Stack.Execute(new DeleteLevelCommand(plan.Project, plan.Level.Id)));
        plan.Stack.Execute(new AddLevelCommand(plan.Project));
        plan.Stack.Execute(new AddLevelCommand(plan.Project));
        var og = plan.Project.Levels[1];

        plan.Stack.Execute(new DeleteLevelCommand(plan.Project, og.Id));

        Assert.Equal(new[] { 0, 2700 }, plan.Project.Levels.Select(l => l.Elevation));
        plan.Stack.Execute(new DeleteLevelCommand(plan.Project, plan.Level.Id));
        Assert.Equal(0, plan.Project.Levels[0].Elevation);
        plan.Stack.Undo();
        plan.Stack.Undo();
        Assert.Equal(new[] { "EG", "OG", "2. OG" }, plan.Project.Levels.Select(l => l.Name));
        Assert.Equal(new[] { 0, 2700, 5400 }, plan.Project.Levels.Select(l => l.Elevation));
    }

    [Fact]
    public void SetLoadBearing()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 4000, 0);
        var id = plan.Level.Walls[0].Id;

        plan.Stack.Execute(new SetWallLoadBearingCommand(plan.Project, plan.Level.Id, [id], true));

        Assert.True(plan.Level.Walls[0].LoadBearing);
        plan.Stack.Undo();
        Assert.False(plan.Level.Walls[0].LoadBearing);
    }
}
