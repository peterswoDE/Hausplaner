using Hausplaner.Core.Geometry;

namespace Hausplaner.Core.Meshing;

/// <summary>Accumulates flat-shaded faces into a <see cref="MeshData"/>.</summary>
internal sealed class MeshBuilder(string name, string materialKey)
{
    private readonly List<Vec3> _positions = new();
    private readonly List<Vec3> _normals = new();
    private readonly List<Vec2> _uvs = new();
    private readonly List<int> _indices = new();

    public bool IsEmpty => _indices.Count == 0;

    /// <summary>Plan point (mm) at a height (mm) → 3D metres.</summary>
    public static Vec3 To3D(PointD p, double heightMm) => new((float)(p.X / 1000), (float)(heightMm / 1000), (float)(-p.Y / 1000));

    public void Triangle(Vec3 a, Vec3 b, Vec3 c, Vec3 normal, Vec2 ua, Vec2 ub, Vec2 uc)
    {
        var i = _positions.Count;
        _positions.AddRange([a, b, c]);
        _normals.AddRange([normal, normal, normal]);
        _uvs.AddRange([ua, ub, uc]);
        _indices.AddRange([i, i + 1, i + 2]);
    }

    /// <summary>Quad a-b-c-d, counter-clockwise from the front.</summary>
    public void Quad(Vec3 a, Vec3 b, Vec3 c, Vec3 d, Vec3 normal, Vec2 ua, Vec2 ub, Vec2 uc, Vec2 ud)
    {
        Triangle(a, b, c, normal, ua, ub, uc);
        Triangle(a, c, d, normal, ua, uc, ud);
    }

    /// <summary>Horizontal surface from counter-clockwise plan triangles, facing up.</summary>
    public void HorizontalTriangles(PointD[] triangles, double heightMm)
    {
        var up = new Vec3(0, 1, 0);
        for (var i = 0; i + 2 < triangles.Length; i += 3)
        {
            var (a, b, c) = (triangles[i], triangles[i + 1], triangles[i + 2]);
            Triangle(To3D(a, heightMm), To3D(b, heightMm), To3D(c, heightMm), up, Uv(a), Uv(b), Uv(c));
        }

        static Vec2 Uv(PointD p) => new((float)(p.X / 1000), (float)(-p.Y / 1000));
    }

    /// <summary>
    /// Vertical prism over a counter-clockwise plan polygon from <paramref name="bottomMm"/> to <paramref name="topMm"/>:
    /// outward side faces plus the top face (with its own material builder, e.g. the wall cut).
    /// </summary>
    public void Prism(PointD[] polygon, double bottomMm, double topMm, MeshBuilder top)
    {
        var u = 0f;
        for (var i = 0; i < polygon.Length; i++)
        {
            var p = polygon[i];
            var q = polygon[(i + 1) % polygon.Length];
            var len = (float)(PointD.Distance(p, q) / 1000);
            if (len < 1e-6f) continue;
            var outward = (q - p).Normalized().Right; // interior is on the left of a CCW polygon
            var n = new Vec3((float)outward.X, 0, (float)-outward.Y);
            var (v0, v1) = ((float)(bottomMm / 1000), (float)(topMm / 1000));
            Quad(To3D(p, bottomMm), To3D(q, bottomMm), To3D(q, topMm), To3D(p, topMm), n,
                new Vec2(u, v0), new Vec2(u + len, v0), new Vec2(u + len, v1), new Vec2(u, v1));
            u += len;
        }
        top.HorizontalTriangles(Triangulation.Triangulate([polygon]), topMm);
    }

    /// <summary>Vertical face of a height change, facing the lower side.</summary>
    public void Riser(Riser riser, double baseMm)
    {
        var (a, b) = PointD.Dot((riser.B - riser.A).Right, riser.TowardLow) > 0 ? (riser.A, riser.B) : (riser.B, riser.A);
        var len = (float)(PointD.Distance(a, b) / 1000);
        if (len < 1e-6f || riser.High <= riser.Low) return;
        var toward = riser.TowardLow.Normalized();
        var n = new Vec3((float)toward.X, 0, (float)-toward.Y);
        var (lo, hi) = (baseMm + riser.Low, baseMm + riser.High);
        var u0 = (float)((a.X + a.Y) / 1000);
        var (v0, v1) = ((float)(lo / 1000), (float)(hi / 1000));
        Quad(To3D(a, lo), To3D(b, lo), To3D(b, hi), To3D(a, hi), n,
            new Vec2(u0, v0), new Vec2(u0 + len, v0), new Vec2(u0 + len, v1), new Vec2(u0, v1));
    }

    public MeshData Build() =>
        new(name, materialKey, _positions.ToArray(), _normals.ToArray(), _uvs.ToArray(), _indices.ToArray());
}
