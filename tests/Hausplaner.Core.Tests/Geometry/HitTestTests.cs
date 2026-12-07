using Hausplaner.Core.Geometry;

namespace Hausplaner.Core.Tests.Geometry;

public class HitTestTests
{
    [Fact]
    public void WallAt_FindsWallWithinHalfThickness()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 4000, 0, 240);

        Assert.NotNull(HitTest.WallAt(plan.Level, new PointD(2000, 110), 0));
        Assert.Null(HitTest.WallAt(plan.Level, new PointD(2000, 200), 0));
    }

    [Fact]
    public void NodeAt_PicksClosestNode()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 100, 0);

        Assert.Equal(plan.Node(100, 0).Id, HitTest.NodeAt(plan.Level, new PointD(70, 0), 80)!.Id);
        Assert.Null(HitTest.NodeAt(plan.Level, new PointD(50, 300), 80));
    }
}
