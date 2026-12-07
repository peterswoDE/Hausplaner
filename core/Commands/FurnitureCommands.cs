using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Commands;

/// <summary>Places a piece of furniture (built-in type or imported model).</summary>
public sealed class AddFurnitureCommand(Project project, string levelId, string type, Point2 position, int rotation,
    int width, int depth, int height)
    : LevelEditCommand(project, levelId)
{
    public override string Description => "Möbel platzieren";

    public string? FurnitureId { get; private set; }

    protected override bool Apply(Level level)
    {
        var furniture = new Furniture(level.NewId("m"), type, position, Furniture.NormalizeRotation(rotation), width, depth, height);
        if (FurnitureLayout.Validate(furniture) is not null) return false;
        FurnitureId = furniture.Id;
        level.FurnitureList.Add(furniture);
        return true;
    }
}

/// <summary>Replaces a piece of furniture's position, rotation or size.</summary>
public sealed class SetFurnitureCommand(Project project, string levelId, Furniture furniture, string description)
    : LevelEditCommand(project, levelId)
{
    public override string Description => description;

    protected override bool Apply(Level level)
    {
        var changed = furniture with { Rotation = Furniture.NormalizeRotation(furniture.Rotation) };
        var i = level.FurnitureList.FindIndex(f => f.Id == furniture.Id);
        if (i < 0 || FurnitureLayout.Validate(changed) is not null) return false;
        level.FurnitureList[i] = changed;
        return true;
    }
}
