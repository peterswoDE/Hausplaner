namespace Hausplaner.Core.Geometry;

/// <summary>Model point in integer millimetres.</summary>
public readonly record struct Point2(int X, int Y)
{
    public static Point2 operator +(Point2 a, Point2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Point2 operator -(Point2 a, Point2 b) => new(a.X - b.X, a.Y - b.Y);

    public long LengthSquared => (long)X * X + (long)Y * Y;
    public double Length => Math.Sqrt(LengthSquared);

    public static long Dot(Point2 a, Point2 b) => (long)a.X * b.X + (long)a.Y * b.Y;
    public static long Cross(Point2 a, Point2 b) => (long)a.X * b.Y - (long)a.Y * b.X;

    public PointD ToPointD() => new(X, Y);

    /// <summary>Rounds to the nearest millimetre (ADR 0002: intersections are rounded to 1 mm).</summary>
    public static Point2 Round(PointD p) =>
        new((int)Math.Round(p.X, MidpointRounding.AwayFromZero), (int)Math.Round(p.Y, MidpointRounding.AwayFromZero));

    public override string ToString() => $"({X}, {Y})";
}

/// <summary>Floating point 2D point in millimetres, for display and derived geometry only.</summary>
public readonly record struct PointD(double X, double Y)
{
    public static PointD operator +(PointD a, PointD b) => new(a.X + b.X, a.Y + b.Y);
    public static PointD operator -(PointD a, PointD b) => new(a.X - b.X, a.Y - b.Y);
    public static PointD operator *(PointD a, double f) => new(a.X * f, a.Y * f);

    public double Length => Math.Sqrt(X * X + Y * Y);
    public PointD Normalized() { var l = Length; return l == 0 ? this : new(X / l, Y / l); }

    /// <summary>Rotated 90° counter-clockwise.</summary>
    public PointD Left => new(-Y, X);
    /// <summary>Rotated 90° clockwise.</summary>
    public PointD Right => new(Y, -X);

    public static double Dot(PointD a, PointD b) => a.X * b.X + a.Y * b.Y;
    public static double Cross(PointD a, PointD b) => a.X * b.Y - a.Y * b.X;
    public static double Distance(PointD a, PointD b) => (a - b).Length;

    // The record's generated ToString would recurse through Left/Right.
    public override string ToString() => FormattableString.Invariant($"({X:0.###}, {Y:0.###})");
}
