namespace Hausplaner.Core.Geometry;

/// <summary>Basic segment and line computations.</summary>
public static class SegmentMath
{
    /// <summary>Parameter t (0..1 inside) of the projection of <paramref name="p"/> onto segment a-b.</summary>
    public static double ProjectParameter(PointD p, PointD a, PointD b)
    {
        var ab = b - a;
        var len2 = PointD.Dot(ab, ab);
        return len2 == 0 ? 0 : PointD.Dot(p - a, ab) / len2;
    }

    public static PointD ClosestPoint(PointD p, PointD a, PointD b)
    {
        var t = Math.Clamp(ProjectParameter(p, a, b), 0, 1);
        return a + (b - a) * t;
    }

    public static double DistanceToSegment(PointD p, PointD a, PointD b) => PointD.Distance(p, ClosestPoint(p, a, b));

    /// <summary>Intersection of the infinite lines p + s·u and q + t·v; null if (nearly) parallel.</summary>
    public static PointD? IntersectLines(PointD p, PointD u, PointD q, PointD v)
    {
        var den = PointD.Cross(u, v);
        if (Math.Abs(den) < 1e-9 * u.Length * v.Length) return null;
        var s = PointD.Cross(q - p, v) / den;
        return p + u * s;
    }

    /// <summary>
    /// True if segments a-b and c-d cross at a single point strictly inside both (exact integer test).
    /// Touching at an end point or collinear overlap is not a proper crossing.
    /// </summary>
    public static bool ProperlyIntersect(Point2 a, Point2 b, Point2 c, Point2 d)
    {
        var o1 = Math.Sign(Point2.Cross(b - a, c - a));
        var o2 = Math.Sign(Point2.Cross(b - a, d - a));
        var o3 = Math.Sign(Point2.Cross(d - c, a - c));
        var o4 = Math.Sign(Point2.Cross(d - c, b - c));
        return o1 * o2 < 0 && o3 * o4 < 0;
    }

    /// <summary>Intersection point of two properly intersecting segments, in floating point.</summary>
    public static PointD IntersectionPoint(Point2 a, Point2 b, Point2 c, Point2 d)
    {
        var r = b - a;
        var s = d - c;
        var t = (double)Point2.Cross(c - a, s) / Point2.Cross(r, s);
        return a.ToPointD() + r.ToPointD() * t;
    }
}
