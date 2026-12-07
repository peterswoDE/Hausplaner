using Clipper2Lib;
using CPathD = Clipper2Lib.PathD;
using CPathsD = Clipper2Lib.PathsD;
using CPointD = Clipper2Lib.PointD;

namespace Hausplaner.Core.Geometry;

/// <summary>Triangulation of polygons with holes (Clipper2, constrained Delaunay).</summary>
public static class Triangulation
{
    /// <summary>
    /// Triangulates the area described by the paths (outer boundaries counter-clockwise, holes clockwise).
    /// Returns three points per triangle, every triangle counter-clockwise; empty if triangulation fails.
    /// </summary>
    public static PointD[] Triangulate(IReadOnlyList<IReadOnlyList<PointD>> paths)
    {
        var input = new CPathsD(paths.Select(p => new CPathD(p.Select(q => new CPointD(q.X, q.Y)))));
        if (Clipper.Triangulate(input, 3, out var triangles, true) != TriangulateResult.success) return [];
        var result = new List<PointD>(triangles.Count * 3);
        foreach (var t in triangles)
        {
            if (t.Count != 3) continue;
            var a = new PointD(t[0].x, t[0].y);
            var b = new PointD(t[1].x, t[1].y);
            var c = new PointD(t[2].x, t[2].y);
            var cross = PointD.Cross(b - a, c - a);
            if (Math.Abs(cross) < 1e-9) continue;
            if (cross > 0) result.AddRange([a, b, c]);
            else result.AddRange([a, c, b]);
        }
        return result.ToArray();
    }
}
