namespace Hausplaner.Core.Meshing;

/// <summary>3D vector in metres. Frame: X right (east), Y up, Z = −plan Y (north is −Z), as in Godot and glTF.</summary>
public readonly record struct Vec3(float X, float Y, float Z)
{
    public static Vec3 operator +(Vec3 a, Vec3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vec3 operator -(Vec3 a, Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vec3 Cross(Vec3 a, Vec3 b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
    public static float Dot(Vec3 a, Vec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    public float Length => MathF.Sqrt(Dot(this, this));
    public override string ToString() => FormattableString.Invariant($"({X:0.###}, {Y:0.###}, {Z:0.###})");
}

public readonly record struct Vec2(float X, float Y);

/// <summary>
/// Engine-neutral triangle mesh (flat shaded, one vertex per face corner).
/// Triangles are counter-clockwise when seen from the front (glTF convention); Godot needs the order reversed.
/// UVs are in metres, so tiling textures keep their real size.
/// </summary>
/// <param name="Name">Readable name for export, e.g. <c>EG_Wand_w12</c>.</param>
/// <param name="MaterialKey">Material preset key, see <see cref="MaterialKeys"/>.</param>
public sealed record MeshData(string Name, string MaterialKey, Vec3[] Positions, Vec3[] Normals, Vec2[] Uvs, int[] Indices)
{
    public int TriangleCount => Indices.Length / 3;
}

/// <summary>Material presets known to the app (docs/06-rendering.md).</summary>
public static class MaterialKeys
{
    public const string Wall = "wall";
    /// <summary>Top face of walls: the "cut" seen from above, dark like the floor plan.</summary>
    public const string WallCut = "wall_cut";
    public const string Floor = "floor";
    public const string Ground = "ground";
    /// <summary>Window frames and door frames.</summary>
    public const string Frame = "frame";
    public const string Glass = "glass";
    public const string DoorLeaf = "door";
    /// <summary>Garage door panels.</summary>
    public const string Gate = "gate";
    /// <summary>Ceiling slab between storeys.</summary>
    public const string Slab = "slab";
    public const string Stair = "stair";
    /// <summary>Pitched roof covering (tiles).</summary>
    public const string Roof = "roof";
    /// <summary>Flat roof covering (gravel).</summary>
    public const string RoofFlat = "roof_flat";
    /// <summary>Roof underside and edges (wood).</summary>
    public const string RoofUnder = "roof_under";
}
