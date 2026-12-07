using Hausplaner.Core.Model;

namespace Hausplaner.Core.Tests.Model;

public class ProjectTests
{
    [Fact]
    public void NewProject_HasCurrentFormatVersionAndGroundFloor()
    {
        var project = Project.CreateNew();

        Assert.Equal(Project.CurrentFormatVersion, project.FormatVersion);
        Assert.Equal("Neues Haus", project.Name);
        var level = Assert.Single(project.Levels);
        Assert.Equal("EG", level.Name);
        Assert.Same(level, project.GetLevel(level.Id));
    }

    [Fact]
    public void NewLevel_HasDocumentedDefaultsInMillimetres()
    {
        var level = new Level("l_eg");

        Assert.Equal(0, level.Elevation);
        Assert.Equal(2500, level.WallHeight);
        Assert.Equal(200, level.SlabThickness);
        Assert.Empty(level.Nodes);
        Assert.Empty(level.Walls);
    }

    [Fact]
    public void Points_FormatAsCoordinates()
    {
        Assert.Equal("(1, -2)", new Hausplaner.Core.Geometry.Point2(1, -2).ToString());
        Assert.Equal("(1.5, -2)", new Hausplaner.Core.Geometry.PointD(1.5, -2).ToString());
    }

    [Fact]
    public void GetLevel_UnknownId_Throws()
    {
        Assert.Throws<KeyNotFoundException>(() => Project.CreateNew().GetLevel("nope"));
    }
}
