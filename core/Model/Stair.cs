using Hausplaner.Core.Geometry;

namespace Hausplaner.Core.Model;

/// <summary>
/// Stair from its level up to the level above (docs/03-datenmodell.md → Stairs). <see cref="Path"/> is the walking
/// axis from the bottom step to the top edge: 2 points = straight, 3 = L, 4 = U (or Z); every corner is a square landing
/// of <see cref="Width"/>, turns are 90°. A <see cref="Floating"/> stair has only treads (no solid body underneath),
/// e.g. a cantilevered stair on a wall, and leaves the space below free.
/// </summary>
public sealed record Stair(string Id, IReadOnlyList<Point2> Path, int Width, bool Floating = false)
{
    public const int DefaultWidth = 1000;

    /// <summary>Thickness of the treads (and landings) of a floating stair (mm).</summary>
    public const int TreadThickness = 60;
}
