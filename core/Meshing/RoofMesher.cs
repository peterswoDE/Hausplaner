using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Meshing;

/// <summary>
/// A roof as a solid of constant thickness: the top surface <c>{Level}_Dach_{id}</c> (material roof or roof_flat) and
/// the underside with the edges (eaves, verges) <c>{Level}_Dach_{id}_Unterseite</c>.
/// </summary>
public static class RoofMesher
{
    public static IReadOnlyList<MeshData> Build(Level level, RoofGeometry roof)
    {
        var baseMm = (double)level.Elevation;
        var dz = roof.ThicknessMm;
        var id = roof.Roof.Id;
        var top = new MeshBuilder($"{level.Name}_Dach_{id}", roof.Roof.Kind == RoofKind.Flat ? MaterialKeys.RoofFlat : MaterialKeys.Roof);
        var under = new MeshBuilder($"{level.Name}_Dach_{id}_Unterseite", MaterialKeys.RoofUnder);
        foreach (var plane in roof.Planes)
        {
            var triangles = Triangulation.Triangulate([plane.Region]);
            top.SlopedTriangles(triangles, p => baseMm + plane.HeightAt(p) + dz, up: true);
            under.SlopedTriangles(triangles, p => baseMm + plane.HeightAt(p), up: false);
        }
        var outline = roof.Outline;
        for (var i = 0; i < outline.Length; i++)
        {
            var (p, q) = (outline[i], outline[(i + 1) % outline.Length]);
            var normal = MeshBuilder.Horizontal((q - p).Normalized().Right);
            var ts = new List<double> { 0 };
            ts.AddRange(roof.Breaks(p, q));
            ts.Add(1);
            for (var k = 0; k + 1 < ts.Count; k++)
            {
                var (a, b) = (p + (q - p) * ts[k], p + (q - p) * ts[k + 1]);
                var (ha, hb) = (baseMm + roof.UndersideAt(a), baseMm + roof.UndersideAt(b));
                var (ua, ub) = ((float)(PointD.Distance(p, a) / 1000), (float)(PointD.Distance(p, b) / 1000));
                under.QuadFacing(MeshBuilder.To3D(a, ha), MeshBuilder.To3D(b, hb), MeshBuilder.To3D(b, hb + dz), MeshBuilder.To3D(a, ha + dz), normal,
                    new Vec2(ua, (float)(ha / 1000)), new Vec2(ub, (float)(hb / 1000)), new Vec2(ub, (float)((hb + dz) / 1000)), new Vec2(ua, (float)((ha + dz) / 1000)));
            }
        }
        return [top.Build(), under.Build()];
    }
}
