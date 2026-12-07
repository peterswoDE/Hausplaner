using Hausplaner.Core.Geometry;
using Clipper = Clipper2Lib.Clipper;
using CPathD = Clipper2Lib.PathD;
using CPathsD = Clipper2Lib.PathsD;
using CPointD = Clipper2Lib.PointD;
using FillRule = Clipper2Lib.FillRule;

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

    /// <summary>Triangles (plan, any winding) lifted to per-point heights, facing up or down.</summary>
    public void SlopedTriangles(PointD[] triangles, Func<PointD, double> heightMm, bool up)
    {
        for (var i = 0; i + 2 < triangles.Length; i += 3)
        {
            var (a, b, c) = (triangles[i], triangles[i + 1], triangles[i + 2]);
            var (pa, pb, pc) = (To3D(a, heightMm(a)), To3D(b, heightMm(b)), To3D(c, heightMm(c)));
            var n = Vec3.Cross(pb - pa, pc - pa);
            var length = n.Length;
            if (length < 1e-9f) continue;
            n = new Vec3(n.X / length, n.Y / length, n.Z / length);
            if (n.Y < 0 == up) n = new Vec3(-n.X, -n.Y, -n.Z);
            TriangleFacing(pa, pb, pc, n, Uv(a), Uv(b), Uv(c));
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

    /// <summary>Vertical faces along a plan path (outer counter-clockwise or hole clockwise), facing out of the solid.</summary>
    public void Sides(PointD[] path, double bottomMm, double topMm)
    {
        var u = 0f;
        for (var i = 0; i < path.Length; i++)
        {
            var p = path[i];
            var q = path[(i + 1) % path.Length];
            var len = (float)(PointD.Distance(p, q) / 1000);
            if (len < 1e-6f) continue;
            var n = Horizontal((q - p).Normalized().Right);
            var (v0, v1) = ((float)(bottomMm / 1000), (float)(topMm / 1000));
            QuadFacing(To3D(p, bottomMm), To3D(q, bottomMm), To3D(q, topMm), To3D(p, topMm), n,
                new Vec2(u, v0), new Vec2(u + len, v0), new Vec2(u + len, v1), new Vec2(u, v1));
            u += len;
        }
    }

    /// <summary>Triangle wound so that it faces <paramref name="normal"/>.</summary>
    public void TriangleFacing(Vec3 a, Vec3 b, Vec3 c, Vec3 normal, Vec2 ua, Vec2 ub, Vec2 uc)
    {
        if (Vec3.Dot(Vec3.Cross(b - a, c - a), normal) >= 0) Triangle(a, b, c, normal, ua, ub, uc);
        else Triangle(a, c, b, normal, ua, uc, ub);
    }

    /// <summary>Planar quad a-b-c-d (in order around the edge) facing <paramref name="normal"/>.</summary>
    public void QuadFacing(Vec3 a, Vec3 b, Vec3 c, Vec3 d, Vec3 normal, Vec2 ua, Vec2 ub, Vec2 uc, Vec2 ud)
    {
        TriangleFacing(a, b, c, normal, ua, ub, uc);
        TriangleFacing(a, c, d, normal, ua, uc, ud);
    }

    /// <summary>Plan direction → horizontal 3D normal.</summary>
    public static Vec3 Horizontal(PointD dir) => new((float)dir.X, 0, (float)-dir.Y);

    /// <summary>
    /// Box in a wall's local frame: <paramref name="origin"/> + <paramref name="dir"/>·u + <paramref name="normal"/>·n
    /// (plan mm, dir and normal unit and perpendicular), height v (mm). All six faces point outward.
    /// </summary>
    public void Box(PointD origin, PointD dir, PointD normal, double u0, double u1, double n0, double n1, double v0, double v1)
    {
        if (u1 - u0 < 1e-3 || n1 - n0 < 1e-3 || v1 - v0 < 1e-3) return;
        Vec3 P(double u, double n, double v) => To3D(origin + dir * u + normal * n, v);
        var (d, nn) = (Horizontal(dir), Horizontal(normal));
        var up = new Vec3(0, 1, 0);
        Vec3 Neg(Vec3 x) => new(-x.X, -x.Y, -x.Z);
        Vec2 Uv(double x, double y) => new((float)(x / 1000), (float)(y / 1000));
        // u faces
        QuadFacing(P(u0, n0, v0), P(u0, n1, v0), P(u0, n1, v1), P(u0, n0, v1), Neg(d), Uv(n0, v0), Uv(n1, v0), Uv(n1, v1), Uv(n0, v1));
        QuadFacing(P(u1, n0, v0), P(u1, n1, v0), P(u1, n1, v1), P(u1, n0, v1), d, Uv(n0, v0), Uv(n1, v0), Uv(n1, v1), Uv(n0, v1));
        // n faces
        QuadFacing(P(u0, n0, v0), P(u1, n0, v0), P(u1, n0, v1), P(u0, n0, v1), Neg(nn), Uv(u0, v0), Uv(u1, v0), Uv(u1, v1), Uv(u0, v1));
        QuadFacing(P(u0, n1, v0), P(u1, n1, v0), P(u1, n1, v1), P(u0, n1, v1), nn, Uv(u0, v0), Uv(u1, v0), Uv(u1, v1), Uv(u0, v1));
        // v faces
        QuadFacing(P(u0, n0, v0), P(u1, n0, v0), P(u1, n1, v0), P(u0, n1, v0), Neg(up), Uv(u0, n0), Uv(u1, n0), Uv(u1, n1), Uv(u0, n1));
        QuadFacing(P(u0, n0, v1), P(u1, n0, v1), P(u1, n1, v1), P(u0, n1, v1), up, Uv(u0, n0), Uv(u1, n0), Uv(u1, n1), Uv(u0, n1));
    }

    /// <summary>
    /// Like <see cref="Prism"/> for a wall, but the side faces along the wall axis get rectangular holes
    /// (<paramref name="holes"/> in axis offset u from <paramref name="axisA"/> and height v, mm), and every hole gets its
    /// reveals: two jambs, the lintel underside and the sill/threshold on top, across the wall thickness.
    /// </summary>
    public void WallWithHoles(PointD[] polygon, double bottomMm, WallTop wallTop, MeshBuilder top, PointD axisA, PointD dir,
        double thickness, IReadOnlyList<(double U0, double U1, double V0, double V1)> holes)
    {
        var uStart = 0f;
        for (var i = 0; i < polygon.Length; i++)
        {
            var p = polygon[i];
            var q = polygon[(i + 1) % polygon.Length];
            var length = PointD.Distance(p, q);
            if (length < 1e-3) continue;
            var e = (q - p) * (1 / length);
            var outward = Horizontal(e.Right);
            var parallel = Math.Abs(PointD.Cross(e, dir)) < 1e-3;
            var outline = new CPathD { new(0, bottomMm), new(length, bottomMm) };
            var profile = wallTop.Profile(p, q);
            for (var k = profile.Count - 1; k >= 0; k--) outline.Add(new CPointD(profile[k].S, Math.Max(profile[k].V, bottomMm)));
            var face = new CPathsD { outline };
            if (parallel)
            {
                var up = PointD.Dot(p - axisA, dir);
                var sign = PointD.Dot(e, dir) > 0 ? 1 : -1;
                var cut = new CPathsD();
                foreach (var h in holes)
                {
                    var (s0, s1) = ((h.U0 - up) * sign, (h.U1 - up) * sign);
                    if (s0 > s1) (s0, s1) = (s1, s0);
                    cut.Add(new CPathD { new(s0, h.V0), new(s1, h.V0), new(s1, h.V1), new(s0, h.V1) });
                }
                face = Clipper.Difference(face, cut, FillRule.NonZero, 3);
            }
            var tris = Triangulation.Triangulate(face.Select(path => path.Select(c => new PointD(c.x, c.y)).ToArray()).ToList<IReadOnlyList<PointD>>());
            for (var k = 0; k + 2 < tris.Length; k += 3)
            {
                Vec3 P(PointD sv) => To3D(p + e * sv.X, sv.Y);
                Vec2 Uv(PointD sv) => new((float)((uStart + sv.X) / 1000), (float)(sv.Y / 1000));
                TriangleFacing(P(tris[k]), P(tris[k + 1]), P(tris[k + 2]), outward, Uv(tris[k]), Uv(tris[k + 1]), Uv(tris[k + 2]));
            }
            uStart += (float)length;
        }
        wallTop.Cap(top, polygon);

        var normal = dir.Left;
        var half = thickness / 2;
        var d = Horizontal(dir);
        Vec3 W(double u, double n, double v) => To3D(axisA + dir * u + normal * n, v);
        Vec2 T(double x, double y) => new((float)(x / 1000), (float)(y / 1000));
        foreach (var (u0, u1, v0, v1) in holes)
        {
            // Jambs face into the opening.
            QuadFacing(W(u0, -half, v0), W(u0, half, v0), W(u0, half, v1), W(u0, -half, v1), d, T(-half, v0), T(half, v0), T(half, v1), T(-half, v1));
            QuadFacing(W(u1, -half, v0), W(u1, half, v0), W(u1, half, v1), W(u1, -half, v1), new Vec3(-d.X, 0, -d.Z), T(-half, v0), T(half, v0), T(half, v1), T(-half, v1));
            // Sill/threshold faces up, lintel faces down.
            QuadFacing(W(u0, -half, v0), W(u1, -half, v0), W(u1, half, v0), W(u0, half, v0), new Vec3(0, 1, 0), T(u0, -half), T(u1, -half), T(u1, half), T(u0, half));
            if (v1 < wallTop.At(axisA + dir * ((u0 + u1) / 2)) - 1e-3)
                QuadFacing(W(u0, -half, v1), W(u1, -half, v1), W(u1, half, v1), W(u0, half, v1), new Vec3(0, -1, 0), T(u0, -half), T(u1, -half), T(u1, half), T(u0, half));
        }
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
