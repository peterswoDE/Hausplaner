using Hausplaner.Core.Model;
using Clipper = Clipper2Lib.Clipper;
using CPathD = Clipper2Lib.PathD;
using CPathsD = Clipper2Lib.PathsD;
using FillRule = Clipper2Lib.FillRule;

namespace Hausplaner.Core.Geometry;

/// <summary>
/// One flat roof surface: its plan region (counter-clockwise) and the height of the underside (mm above the level's
/// floor) rising with <see cref="Slope"/> from the eaves line through <see cref="Origin"/> in direction <see cref="Inward"/>.
/// </summary>
public sealed record RoofPlane(PointD[] Region, PointD Origin, PointD Inward, double Slope, double EaveMm)
{
    public double HeightAt(PointD p) => EaveMm + Slope * PointD.Dot(p - Origin, Inward);
}

/// <summary>Derived geometry of a roof (see <see cref="RoofLayout.Compute"/>).</summary>
/// <param name="Outline">Roof edge including the overhang, counter-clockwise.</param>
/// <param name="Lines">Ridge and hip lines for the floor plan.</param>
/// <param name="EaveMm">Underside height at the eaves line (mm above the level's floor).</param>
/// <param name="RidgeMm">Highest point of the underside.</param>
/// <param name="ThicknessMm">Vertical thickness (top surface = underside + this).</param>
public sealed record RoofGeometry(Roof Roof, PointD[] Outline, IReadOnlyList<RoofPlane> Planes,
    IReadOnlyList<(PointD A, PointD B)> Lines, double EaveMm, double RidgeMm, double ThicknessMm)
{
    private const double Tolerance = 0.5;

    /// <summary>Highest point of the top surface (the ridge as seen from outside).</summary>
    public double TopMm => RidgeMm + ThicknessMm;

    public bool Covers(PointD p) =>
        p.X >= Outline[0].X - Tolerance && p.X <= Outline[2].X + Tolerance && p.Y >= Outline[0].Y - Tolerance && p.Y <= Outline[2].Y + Tolerance;

    /// <summary>Height of the underside at a plan point (also outside the outline, as the planes continue).</summary>
    public double UndersideAt(PointD p) => Planes.Min(plane => plane.HeightAt(p));

    /// <summary>
    /// Fractions in (0, 1) along a→b where the underside's slope changes (ridge and hip lines) or the segment
    /// crosses the roof edge, sorted.
    /// </summary>
    public IReadOnlyList<double> Breaks(PointD a, PointD b)
    {
        var result = new List<double>();
        for (var i = 0; i < Planes.Count; i++)
            for (var j = i + 1; j < Planes.Count; j++)
            {
                var d0 = Planes[i].HeightAt(a) - Planes[j].HeightAt(a);
                var d1 = Planes[i].HeightAt(b) - Planes[j].HeightAt(b);
                if (Math.Abs(d0 - d1) < 1e-9) continue;
                var t = d0 / (d0 - d1);
                if (t > 1e-9 && t < 1 - 1e-9) result.Add(t);
            }
        // Edge crossings: x and y bounds of the outline.
        void Cross(double a0, double a1, double bound)
        {
            if (Math.Abs(a1 - a0) < 1e-9) return;
            var t = (bound - a0) / (a1 - a0);
            if (t > 1e-9 && t < 1 - 1e-9) result.Add(t);
        }
        Cross(a.X, b.X, Outline[0].X);
        Cross(a.X, b.X, Outline[2].X);
        Cross(a.Y, b.Y, Outline[0].Y);
        Cross(a.Y, b.Y, Outline[2].Y);
        result.Sort();
        return result;
    }
}

public static class RoofLayout
{
    /// <summary>Null if the roof is valid, otherwise the reason (German, for the UI).</summary>
    public static string? Validate(Roof roof)
    {
        if (roof.Width < Roof.MinSize || roof.Depth < Roof.MinSize) return $"Das Dach muss mindestens {Roof.MinSize / 1000} m breit und tief sein.";
        if (roof.Kind != RoofKind.Flat && (roof.Pitch < Roof.MinPitch || roof.Pitch > Roof.MaxPitch))
            return $"Die Dachneigung muss zwischen {Roof.MinPitch}° und {Roof.MaxPitch}° liegen.";
        if (roof.Overhang < 0 || roof.Overhang > Roof.MaxOverhang) return "Ungültiger Dachüberstand.";
        if (roof.KneeWall < 0 || roof.KneeWall > Roof.MaxKneeWall) return "Ungültiger Kniestock.";
        return null;
    }

    public static RoofGeometry Compute(Roof roof, Level level)
    {
        var eave = (double)level.WallHeight + roof.KneeWall;
        var (rx0, ry0, rx1, ry1) = ((double)roof.Min.X, (double)roof.Min.Y, (double)roof.Max.X, (double)roof.Max.Y);
        var o = roof.Overhang;
        var (x0, y0, x1, y1) = (rx0 - o, ry0 - o, rx1 + o, ry1 + o);
        PointD P(double x, double y) => new(x, y);
        var outline = new[] { P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1) };
        var slope = roof.Kind == RoofKind.Flat ? 0 : Math.Tan(roof.Pitch * Math.PI / 180);

        // Planes by the eaves edge they rise from.
        RoofPlane South(PointD[] r) => new(r, P(rx0, ry0), P(0, 1), slope, eave);
        RoofPlane North(PointD[] r) => new(r, P(rx0, ry1), P(0, -1), slope, eave);
        RoofPlane West(PointD[] r) => new(r, P(rx0, ry0), P(1, 0), slope, eave);
        RoofPlane East(PointD[] r) => new(r, P(rx1, ry0), P(-1, 0), slope, eave);

        var planes = new List<RoofPlane>();
        var lines = new List<(PointD, PointD)>();
        var (xm, ym) = ((x0 + x1) / 2, (y0 + y1) / 2);
        switch (roof.Kind)
        {
            case RoofKind.Flat:
                planes.Add(new RoofPlane(outline, P(rx0, ry0), P(0, 1), 0, eave));
                break;
            case RoofKind.Shed:
                planes.Add(roof.RidgeAlongY
                    ? (roof.Flip ? East(outline) : West(outline))
                    : (roof.Flip ? North(outline) : South(outline)));
                break;
            case RoofKind.Gable when roof.RidgeAlongY:
                planes.Add(West([P(x0, y0), P(xm, y0), P(xm, y1), P(x0, y1)]));
                planes.Add(East([P(xm, y0), P(x1, y0), P(x1, y1), P(xm, y1)]));
                lines.Add((P(xm, y0), P(xm, y1)));
                break;
            case RoofKind.Gable:
                planes.Add(South([P(x0, y0), P(x1, y0), P(x1, ym), P(x0, ym)]));
                planes.Add(North([P(x0, ym), P(x1, ym), P(x1, y1), P(x0, y1)]));
                lines.Add((P(x0, ym), P(x1, ym)));
                break;
            case RoofKind.Hip when x1 - x0 >= y1 - y0:
            {
                var h = (y1 - y0) / 2;
                var (r0, r1) = (P(x0 + h, ym), P(x1 - h, ym));
                planes.Add(South([P(x0, y0), P(x1, y0), r1, r0]));
                planes.Add(North([r0, r1, P(x1, y1), P(x0, y1)]));
                planes.Add(West([P(x0, y0), r0, P(x0, y1)]));
                planes.Add(East([P(x1, y0), P(x1, y1), r1]));
                if (PointD.Distance(r0, r1) > 1e-6) lines.Add((r0, r1));
                lines.AddRange([(P(x0, y0), r0), (P(x0, y1), r0), (P(x1, y0), r1), (P(x1, y1), r1)]);
                break;
            }
            case RoofKind.Hip:
            {
                var h = (x1 - x0) / 2;
                var (r0, r1) = (P(xm, y0 + h), P(xm, y1 - h));
                planes.Add(West([P(x0, y0), r0, r1, P(x0, y1)]));
                planes.Add(East([r0, P(x1, y0), P(x1, y1), r1]));
                planes.Add(South([P(x0, y0), P(x1, y0), r0]));
                planes.Add(North([P(x1, y1), P(x0, y1), r1]));
                if (PointD.Distance(r0, r1) > 1e-6) lines.Add((r0, r1));
                lines.AddRange([(P(x0, y0), r0), (P(x1, y0), r0), (P(x0, y1), r1), (P(x1, y1), r1)]);
                break;
            }
        }
        var ridge = planes.SelectMany(p => p.Region).Max(p => planes.Min(q => q.HeightAt(p)));
        var thickness = roof.Kind == RoofKind.Flat ? Roof.FlatThickness : Roof.Thickness / Math.Cos(Math.Atan(slope));
        return new RoofGeometry(roof, outline, planes, lines, eave, ridge, thickness);
    }

    public static IReadOnlyList<RoofGeometry> ComputeAll(Level level) => level.Roofs.Select(r => Compute(r, level)).ToList();

    /// <summary>
    /// Walls on the eaves line of a roof: both ends within <paramref name="tolerance"/> of the same edge of the roof
    /// rectangle. They get „Bis unters Dach“ when the roof is created.
    /// </summary>
    public static IEnumerable<Wall> EaveWalls(Level level, Roof roof, int tolerance = 300)
    {
        var (x0, y0, x1, y1) = (roof.Min.X, roof.Min.Y, roof.Max.X, roof.Max.Y);
        bool OnEdge(Point2 p, int edge) => edge switch
        {
            0 => Math.Abs(p.Y - y0) <= tolerance && p.X >= x0 - tolerance && p.X <= x1 + tolerance,
            1 => Math.Abs(p.Y - y1) <= tolerance && p.X >= x0 - tolerance && p.X <= x1 + tolerance,
            2 => Math.Abs(p.X - x0) <= tolerance && p.Y >= y0 - tolerance && p.Y <= y1 + tolerance,
            _ => Math.Abs(p.X - x1) <= tolerance && p.Y >= y0 - tolerance && p.Y <= y1 + tolerance,
        };
        foreach (var wall in level.Walls)
        {
            var (a, b) = (level.GetNode(wall.A).Position, level.GetNode(wall.B).Position);
            if (Enumerable.Range(0, 4).Any(e => OnEdge(a, e) && OnEdge(b, e))) yield return wall;
        }
    }

    /// <summary>
    /// Splits a plan polygon into the parts under each roof surface (with that surface) and the rest not under any roof.
    /// </summary>
    public static (IReadOnlyList<(PointD[] Triangles, RoofPlane Plane)> Covered, PointD[] Uncovered) Split(
        IReadOnlyList<PointD> polygon, IReadOnlyList<RoofGeometry> roofs)
    {
        var subject = new CPathsD { ToPath(polygon) };
        var covered = new List<(PointD[], RoofPlane)>();
        var used = new CPathsD();
        foreach (var roof in roofs)
            foreach (var plane in roof.Planes)
            {
                var clip = new CPathsD { ToPath(plane.Region) };
                var part = Clipper.Difference(Clipper.Intersect(subject, clip, FillRule.NonZero, 3), used, FillRule.NonZero, 3);
                if (part.Count > 0) covered.Add((Triangulation.Triangulate(ToPaths(part)), plane));
                used = Clipper.Union(used, clip, FillRule.NonZero);
            }
        var rest = Clipper.Difference(subject, used, FillRule.NonZero, 3);
        return (covered, rest.Count > 0 ? Triangulation.Triangulate(ToPaths(rest)) : []);
    }

    private static CPathD ToPath(IReadOnlyList<PointD> points)
    {
        var path = new CPathD(points.Count);
        foreach (var p in points) path.Add(new Clipper2Lib.PointD(p.X, p.Y));
        return path;
    }

    private static List<IReadOnlyList<PointD>> ToPaths(CPathsD paths) =>
        paths.Select(path => (IReadOnlyList<PointD>)path.Select(c => new PointD(c.x, c.y)).ToArray()).ToList();
}
