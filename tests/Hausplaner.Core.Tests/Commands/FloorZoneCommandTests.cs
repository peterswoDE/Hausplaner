using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Tests.Commands;

public class FloorZoneCommandTests
{
    [Fact]
    public void AddZone_StoresCounterClockwise_AndIsUndoable()
    {
        var plan = new Plan();
        var cmd = new AddFloorZoneCommand(plan.Project, plan.Level.Id, [new(0, 0), new(0, 1000), new(1000, 1000), new(1000, 0)], 170);

        Assert.True(plan.Stack.Execute(cmd));

        var zone = Assert.Single(plan.Level.FloorZones);
        Assert.Equal(cmd.ZoneId, zone.Id);
        Assert.True(Polygons.SignedArea2(zone.Polygon.ToList()) > 0);
        Assert.Equal(EdgeStyle.Steps, zone.EdgeStyle);
        plan.Stack.Undo();
        Assert.Empty(plan.Level.FloorZones);
        plan.Stack.Redo();
        Assert.Equal(cmd.ZoneId, plan.Level.FloorZones[0].Id);
    }

    [Theory]
    [InlineData(new[] { 0, 0, 1000, 0 })]                         // two points
    [InlineData(new[] { 0, 0, 1000, 0, 2000, 0 })]                // collinear
    [InlineData(new[] { 0, 0, 1000, 1000, 1000, 0, 0, 1000 })]    // bow tie
    public void InvalidPolygons_AreRejected(int[] coords)
    {
        var plan = new Plan();
        var points = Enumerable.Range(0, coords.Length / 2).Select(i => new Point2(coords[2 * i], coords[2 * i + 1])).ToList();

        Assert.False(plan.Stack.Execute(new AddFloorZoneCommand(plan.Project, plan.Level.Id, points, 170)));
    }

    [Fact]
    public void SetZone_ChangesHeightAndStyle()
    {
        var plan = new Plan();
        var id = plan.Zone(0, 0, 1000, 1000, 170);

        plan.Stack.Execute(new SetFloorZoneCommand(plan.Project, plan.Level.Id, id, heightOffset: -300, edgeStyle: EdgeStyle.Wall));

        Assert.Equal((-300, EdgeStyle.Wall), (plan.Level.FloorZones[0].HeightOffset, plan.Level.FloorZones[0].EdgeStyle));
        Assert.False(plan.Stack.Execute(new SetFloorZoneCommand(plan.Project, plan.Level.Id, id, heightOffset: -300)));
    }

    [Fact]
    public void MoveAndDeleteZone()
    {
        var plan = new Plan();
        var id = plan.Zone(0, 0, 1000, 1000, 170);

        plan.Stack.Execute(new MoveFloorZoneCommand(plan.Project, plan.Level.Id, id, new Point2(500, -200)));
        Assert.Equal(new Point2(500, -200), plan.Level.FloorZones[0].Polygon[0]);

        plan.Stack.Execute(new DeleteElementsCommand(plan.Project, plan.Level.Id, [], [], [id]));
        Assert.Empty(plan.Level.FloorZones);
        plan.Stack.Undo();
        Assert.Single(plan.Level.FloorZones);
    }
}
