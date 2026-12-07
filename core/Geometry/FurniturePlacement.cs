using Hausplaner.Core.Model;

namespace Hausplaner.Core.Geometry;

/// <summary>Footprints of furniture and placement with the back against a wall.</summary>
public static class FurniturePlacement
{
    /// <summary>Distance (mm) from the furniture's back to a wall face within which it snaps to the wall.</summary>
    public const double SnapDistance = 400;

    /// <summary>Local (x across, y back) → plan point.</summary>
    public static PointD ToPlan(PointD centre, int rotation, double x, double y)
    {
        var a = rotation * Math.PI / 180;
        var (c, s) = (Math.Cos(a), Math.Sin(a));
        return new PointD(centre.X + x * c - y * s, centre.Y + x * s + y * c);
    }

    public static PointD[] Footprint(Furniture f) =>
        Rectangle(f.Position.ToPointD(), f.Rotation, -f.Width / 2.0, f.Width / 2.0, -f.Depth / 2.0, f.Depth / 2.0);

    /// <summary>Rotated rectangle of local extents, counter-clockwise.</summary>
    public static PointD[] Rectangle(PointD centre, int rotation, double x0, double x1, double y0, double y1) =>
    [
        ToPlan(centre, rotation, x0, y0), ToPlan(centre, rotation, x1, y0),
        ToPlan(centre, rotation, x1, y1), ToPlan(centre, rotation, x0, y1),
    ];

    public static bool Contains(Furniture f, PointD p) => Polygons.Contains(Footprint(f), p);

    /// <summary>Top-most piece of furniture at a point (the last one drawn), or null.</summary>
    public static Furniture? At(Level level, PointD p) => level.Furniture.LastOrDefault(f => Contains(f, p));

    /// <summary>
    /// If the point is near a wall face (seen from the room side), the centre and rotation that put the furniture's back
    /// flush against that face, centred on the point's projection; otherwise null.
    /// </summary>
    public static (Point2 Centre, int Rotation)? SnapToWall(WallFootprint footprint, PointD p, int depth)
    {
        (double Distance, PointD Centre, int Rotation)? best = null;
        foreach (var polygon in footprint.Walls.Values)
            for (var i = 0; i < polygon.Length; i++)
            {
                var (a, b) = (polygon[i], polygon[(i + 1) % polygon.Length]);
                var length = PointD.Distance(a, b);
                if (length < 200) continue; // wall ends, not faces
                var t = SegmentMath.ProjectParameter(p, a, b);
                if (t < 0 || t > 1) continue;
                var outward = (b - a).Normalized().Right; // polygons are counter-clockwise
                var foot = a + (b - a) * t;
                var side = PointD.Dot(p - foot, outward);
                if (side <= 0) continue; // inside the wall or behind it
                var gap = Math.Abs(side - depth / 2.0); // the cursor is the furniture's centre
                if (gap > SnapDistance) continue;
                if (best is { } current && current.Distance <= gap) continue;
                var rotation = (int)Math.Round(Math.Atan2(outward.X, -outward.Y) * 180 / Math.PI);
                best = (gap, foot + outward * (depth / 2.0), Furniture.NormalizeRotation(rotation));
            }
        return best is { } hit ? (Point2.Round(hit.Centre), hit.Rotation) : null;
    }
}
