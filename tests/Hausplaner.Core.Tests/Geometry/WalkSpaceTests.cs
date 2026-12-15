using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Tests.Geometry;

public class WalkSpaceTests
{
    /// <summary>Two rooms 0–4000 and 4000–8000 (y 0–5000), a door in the middle of the dividing wall.</summary>
    private static Plan TwoRooms()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 8000, 5000);
        plan.Wall(4000, 0, 4000, 5000, 115);
        Assert.NotNull(plan.Door(plan.WallBetween(4000, 0, 4000, 5000), 2500));
        return plan;
    }

    [Fact]
    public void Walker_PassesTheDoor_ButNotTheWall()
    {
        var plan = TwoRooms();
        var space = WalkSpace.Build(plan.Project);

        var (through, h) = space.Move(new PointD(2000, 2500), 0, new PointD(4000, 0));
        Assert.Equal(6000, through.X, 3);
        Assert.Equal(0, h);

        var (blocked, _) = space.Move(new PointD(2000, 1000), 0, new PointD(4000, 0));
        Assert.True(blocked.X < 4000 - 57 - WalkSpace.Radius + 1, $"stopped at {blocked}");
        Assert.True(blocked.X > 3500);
    }

    [Fact]
    public void Walker_SlidesAlongAWall()
    {
        var space = WalkSpace.Build(TwoRooms().Project);
        var (p, _) = space.Move(new PointD(2000, 1000), 0, new PointD(3000, 1000));
        Assert.True(p.Y > 1900, $"slid to {p}"); // the X part is blocked, Y continues
    }

    [Fact]
    public void Walker_StepsOntoLowPodiums_ButNotOntoHighOnes()
    {
        var plan = TwoRooms();
        plan.Zone(1000, 3000, 3000, 4500, 170);
        plan.Zone(1000, 500, 3000, 2000, 700, EdgeStyle.Wall);
        var space = WalkSpace.Build(plan.Project);

        var (_, onPodium) = space.Move(new PointD(2000, 2500), 0, new PointD(0, 1200));
        Assert.Equal(170, onPodium);

        var (p, h) = space.Move(new PointD(2000, 2500), 0, new PointD(0, -1200));
        Assert.Equal(0, h);
        Assert.True(p.Y > 2000 - 1, $"walked onto the high podium: {p}");
    }

    [Fact]
    public void Walker_ClimbsTheStairToTheLevelAbove()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 10000, 5000);
        Assert.True(plan.Stack.Execute(new AddLevelCommand(plan.Project)));
        var climb = StairLayout.ClimbHeight(plan.Level);
        var length = StairLayout.SuggestLastLength([new Point2(1500, 2500)], 1000, climb, plan.Project.Settings);
        Assert.True(plan.Stack.Execute(new AddStairCommand(plan.Project, plan.Level.Id,
            [new Point2(1500, 2500), new Point2(1500 + length, 2500)], 1000)));
        var space = WalkSpace.Build(plan.Project);

        var (p, h) = space.Move(new PointD(800, 2500), 0, new PointD(length + 1500, 0));
        Assert.Equal(plan.Project.Levels[1].Elevation, h);
        Assert.True(p.X > 1500 + length + 500, $"stopped at {p}");

        // Back down the same way.
        var (_, down) = space.Move(p, h, new PointD(-(length + 1500), 0));
        Assert.Equal(0, down);
    }

    [Fact]
    public void Start_PicksTheLargestRoom_WhenThePreferredPointIsInAWall()
    {
        var plan = TwoRooms();
        var space = WalkSpace.Build(plan.Project);
        var (p, h) = space.Start(plan.Level, new PointD(4000, 1000));
        Assert.Equal(0, h);
        Assert.False(space.Collides(p, h));
    }
}
