using Hausplaner.Core.Geometry;

namespace Hausplaner.Core.Model;

/// <summary>End point shared by walls. Coordinates in mm, X right, Y up.</summary>
public sealed record WallNode(string Id, int X, int Y)
{
    public Point2 Position => new(X, Y);
}
