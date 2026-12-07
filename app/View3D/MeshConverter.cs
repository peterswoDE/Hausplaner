using Godot;
using Hausplaner.Core.Meshing;

namespace Hausplaner.App.View3D;

/// <summary>Translates neutral <see cref="MeshData"/> from the core into Godot meshes.</summary>
public static class MeshConverter
{
    public static MeshInstance3D ToInstance(MeshData data)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = data.Positions.Select(p => new Vector3(p.X, p.Y, p.Z)).ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = data.Normals.Select(n => new Vector3(n.X, n.Y, n.Z)).ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = data.Uvs.Select(u => new Vector2(u.X, u.Y)).ToArray();
        // The core winds front faces counter-clockwise (glTF); Godot expects clockwise.
        var indices = new int[data.Indices.Length];
        for (var i = 0; i < indices.Length; i += 3)
        {
            indices[i] = data.Indices[i];
            indices[i + 1] = data.Indices[i + 2];
            indices[i + 2] = data.Indices[i + 1];
        }
        arrays[(int)Mesh.ArrayType.Index] = indices;

        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        mesh.SurfaceSetMaterial(0, Materials.Get(data.MaterialKey));
        return new MeshInstance3D { Name = data.Name.ValidateNodeName(), Mesh = mesh };
    }
}
