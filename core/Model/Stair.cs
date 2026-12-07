using Hausplaner.Core.Geometry;

namespace Hausplaner.Core.Model;

/// <summary>
/// Stair from its level up to the level above (docs/03-datenmodell.md → Stairs). <see cref="Path"/> is the walking
/// axis from the bottom step to the top edge: 2 points = straight, 3 = L, 4 = U (or Z); every corner is a square landing
/// of <see cref="Width"/>, turns are 90°.
/// </summary>
public sealed record Stair(string Id, IReadOnlyList<Point2> Path, int Width)
{
    public const int DefaultWidth = 1000;
}
