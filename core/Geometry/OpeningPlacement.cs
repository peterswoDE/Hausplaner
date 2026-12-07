using Hausplaner.Core.Model;

namespace Hausplaner.Core.Geometry;

/// <summary>Position of an opening in plan: centre on the axis, wall direction and normal (left of A→B).</summary>
public readonly record struct OpeningFrame(PointD Center, PointD Direction, PointD Normal, double HalfWidth, double Thickness)
{
    /// <summary>Point at <paramref name="along"/> mm along the wall from the centre and <paramref name="across"/> mm to the left.</summary>
    public PointD At(double along, double across) => Center + Direction * along + Normal * across;
}

/// <summary>Where openings may sit on a wall (docs/03-datenmodell.md → Opening), and picking them.</summary>
public static class OpeningPlacement
{
    public static OpeningFrame Frame(Level level, Opening opening)
    {
        var wall = level.GetWall(opening.WallId);
        var a = level.GetNode(wall.A).Position.ToPointD();
        var b = level.GetNode(wall.B).Position.ToPointD();
        var dir = (b - a).Normalized();
        return new OpeningFrame(a + dir * opening.Offset + dir.Left * wall.CenterOffset, dir, dir.Left, opening.Width / 2.0, wall.Thickness);
    }

    /// <summary>
    /// Allowed range of centre offsets for an opening of <paramref name="width"/> on the wall: it must stay clear of the
    /// walls joining at either end (half their thickness). Null if the wall is too short.
    /// </summary>
    public static (int Min, int Max)? Range(Level level, Wall wall, int width)
    {
        var length = WallGraph.Length(level, wall);
        var min = Margin(level, wall, wall.A) + (width + 1) / 2;
        var max = length - Margin(level, wall, wall.B) - (width + 1) / 2;
        return min <= max ? (min, max) : null;
    }

    private static int Margin(Level level, Wall wall, string nodeId)
    {
        var others = level.WallsAt(nodeId).Where(w => w.Id != wall.Id).ToList();
        return others.Count == 0 ? 0 : (others.Max(w => w.Thickness) + 1) / 2;
    }

    /// <summary>
    /// Valid centre offset nearest to <paramref name="desired"/> (clamped into <see cref="Range"/>), or null if the wall
    /// is too short or the opening would overlap another opening on the wall.
    /// </summary>
    public static int? Place(Level level, string wallId, int desired, int width, string? ignoreOpeningId = null)
    {
        if (width <= 0 || level.FindWall(wallId) is not { } wall || Range(level, wall, width) is not { } range) return null;
        var offset = Math.Clamp(desired, range.Min, range.Max);
        foreach (var o in level.Openings)
        {
            if (o.WallId != wallId || o.Id == ignoreOpeningId) continue;
            if (Math.Abs(o.Offset - offset) * 2 < o.Width + width) return null;
        }
        return offset;
    }

    /// <summary>Offset of the point's projection onto the wall axis (mm from node A, may be outside the wall).</summary>
    public static double OffsetAlong(Level level, Wall wall, PointD p)
    {
        var a = level.GetNode(wall.A).Position.ToPointD();
        var b = level.GetNode(wall.B).Position.ToPointD();
        return SegmentMath.ProjectParameter(p, a, b) * PointD.Distance(a, b);
    }

    /// <summary>Opening whose gap in the wall contains the point (with tolerance).</summary>
    public static Opening? OpeningAt(Level level, PointD p, double tolerance)
    {
        foreach (var o in level.Openings)
        {
            var f = Frame(level, o);
            var d = p - f.Center;
            if (Math.Abs(PointD.Dot(d, f.Direction)) <= f.HalfWidth + tolerance
                && Math.Abs(PointD.Dot(d, f.Normal)) <= f.Thickness / 2 + tolerance)
                return o;
        }
        return null;
    }
}
