using Hausplaner.Core.Geometry;

namespace Hausplaner.Core.Meshing;

/// <summary>
/// Top of a wall body (absolute mm): constant, or under roofs the roofs' underside („Bis unters Dach“).
/// Piecewise linear along a wall face, with breaks at ridges, hips and roof edges.
/// </summary>
internal sealed class WallTop(IReadOnlyList<RoofGeometry> roofs, double baseMm, double defaultTopMm)
{
    public static WallTop Flat(double topMm) => new([], 0, topMm);

    public double At(PointD p) => Owner(p) is { } roof ? baseMm + roof.UndersideAt(p) : defaultTopMm;

    private RoofGeometry? Owner(PointD p) => roofs.Where(r => r.Covers(p)).MaxBy(r => r.UndersideAt(p));

    /// <summary>Top line along a→b as (distance from a, height); consecutive points at the same distance form a step.</summary>
    public List<(double S, double V)> Profile(PointD a, PointD b)
    {
        var length = PointD.Distance(a, b);
        var ts = new List<double> { 0, 1 };
        foreach (var roof in roofs) ts.AddRange(roof.Breaks(a, b));
        ts = ts.Distinct().Order().ToList();
        var result = new List<(double S, double V)>();
        PointD At(double t) => a + (b - a) * t;
        for (var i = 0; i + 1 < ts.Count; i++)
        {
            var owner = Owner(At((ts[i] + ts[i + 1]) / 2));
            double H(double t) => owner is null ? defaultTopMm : baseMm + owner.UndersideAt(At(t));
            Add(ts[i] * length, H(ts[i]));
            Add(ts[i + 1] * length, H(ts[i + 1]));
        }
        return result;

        void Add(double s, double v)
        {
            if (result.Count > 0 && Math.Abs(result[^1].S - s) < 1e-6 && Math.Abs(result[^1].V - v) < 1e-6) return;
            result.Add((s, v));
        }
    }

    /// <summary>Top face of the wall body: flat outside roofs, sloped under them.</summary>
    public void Cap(MeshBuilder builder, PointD[] polygon)
    {
        if (roofs.Count == 0)
        {
            builder.HorizontalTriangles(Triangulation.Triangulate([polygon]), defaultTopMm);
            return;
        }
        var (covered, uncovered) = RoofLayout.Split(polygon, roofs);
        foreach (var (triangles, plane) in covered) builder.SlopedTriangles(triangles, p => baseMm + plane.HeightAt(p), up: true);
        if (uncovered.Length > 0) builder.HorizontalTriangles(uncovered, defaultTopMm);
    }
}
