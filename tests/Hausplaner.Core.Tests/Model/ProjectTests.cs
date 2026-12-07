using Hausplaner.Core.Model;

namespace Hausplaner.Core.Tests.Model;

public class ProjectTests
{
    [Fact]
    public void NewProject_HasCurrentFormatVersionAndNoLevels()
    {
        var project = new Project();

        Assert.Equal(Project.CurrentFormatVersion, project.FormatVersion);
        Assert.Equal("Neues Haus", project.Name);
        Assert.Empty(project.Levels);
    }

    [Fact]
    public void NewLevel_HasDocumentedDefaultsInMillimetres()
    {
        var level = new Level { Id = "l_eg" };

        Assert.Equal("EG", level.Name);
        Assert.Equal(0, level.Elevation);
        Assert.Equal(2500, level.WallHeight);
        Assert.Equal(200, level.SlabThickness);
    }

    [Fact]
    public void Levels_CanBeAdded()
    {
        var project = new Project();
        project.Levels.Add(new Level { Id = "l_eg", Name = "EG" });
        project.Levels.Add(new Level { Id = "l_og", Name = "OG", Elevation = 2700 });

        Assert.Collection(project.Levels,
            l => Assert.Equal("l_eg", l.Id),
            l => Assert.Equal(2700, l.Elevation));
    }
}
