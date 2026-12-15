using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Serialization;

namespace Hausplaner.Core.Tests.Geometry;

public class SunPositionTests
{
    [Fact]
    public void Noon_IsInTheSouth_HighInSummer_LowInWinter()
    {
        var summer = SunPosition.Compute(SunPosition.DayOfYear(6), 12);
        var winter = SunPosition.Compute(SunPosition.DayOfYear(12), 12);
        Assert.Equal(180, summer.Azimuth, 0);
        Assert.InRange(summer.Elevation, 61, 63); // 90 − 51 + 23.4
        Assert.InRange(winter.Elevation, 15, 16.5); // 90 − 51 − 23.4
    }

    [Fact]
    public void Morning_IsEast_Evening_IsWest_Night_IsBelowTheHorizon()
    {
        var day = SunPosition.DayOfYear(3);
        Assert.InRange(SunPosition.Compute(day, 8).Azimuth, 100, 135);
        Assert.InRange(SunPosition.Compute(day, 16).Azimuth, 225, 260);
        Assert.False(SunPosition.Compute(day, 0).IsUp);
    }

    [Fact]
    public void Direction_FollowsTheNorthAngle()
    {
        var noon = SunPosition.Compute(SunPosition.DayOfYear(6), 12);
        var (x, y, z) = SunPosition.Direction(noon, 0);
        Assert.True(y < -0.4 && Math.Abs(x) < 1e-6 && z > 0.8); // south = −Y when north is up
        var (x90, y90, _) = SunPosition.Direction(noon, 90); // north points left → south points right
        Assert.True(x90 > 0.4 && Math.Abs(y90) < 1e-6);
    }

    [Fact]
    public void NorthAngle_IsUndoable_AndSaved()
    {
        var plan = new Plan();
        Assert.True(plan.Stack.Execute(new SetNorthAngleCommand(plan.Project, -30)));
        Assert.Equal(330, plan.Project.Settings.NorthAngle);
        Assert.Equal(330, ProjectSerializer.Deserialize(ProjectSerializer.Serialize(plan.Project)).Settings.NorthAngle);
        plan.Stack.Undo();
        Assert.Equal(0, plan.Project.Settings.NorthAngle);
    }
}
