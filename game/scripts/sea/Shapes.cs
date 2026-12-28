using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Builds placeholder meshes in code. All shapes are our own and will be replaced by final art.</summary>
public static class Shapes
{
    public static StandardMaterial3D Paint(string colour, bool twoSided = false) => new()
    {
        AlbedoColor = new Color(colour),
        Roughness = 0.85f,
        DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Toon,
        CullMode = twoSided ? BaseMaterial3D.CullModeEnum.Disabled : BaseMaterial3D.CullModeEnum.Back,
    };

    /// <summary>Flat-shaded mesh from corners listed three at a time.</summary>
    public static ArrayMesh Facets(IEnumerable<Vector3> corners, Material material)
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        tool.SetSmoothGroup(uint.MaxValue);
        foreach (var corner in corners) tool.AddVertex(corner);
        tool.GenerateNormals();
        tool.SetMaterial(material);
        return tool.Commit();
    }

    public static MeshInstance3D Add(this Node3D parent, Mesh mesh, Vector3 at = default, Material? material = null)
    {
        var node = new MeshInstance3D { Mesh = mesh, Position = at };
        if (material is not null) node.MaterialOverride = material;
        parent.AddChild(node);
        return node;
    }

    public static Node3D Island(IslandData data)
    {
        const int around = 48;
        (float Out, float Up)[] rings = [(1.05f, -0.06f), (1f, 0.02f), (0.9f, 0.1f), (0.66f, 0.38f), (0.4f, 0.72f), (0.16f, 1f)];
        var random = new SimRandom((ulong)Math.Abs(data.X * 7 + data.Z * 13));
        var bumps = Enumerable.Range(0, around).Select(_ => (float)random.Range(0.86, 1.14)).ToArray();

        Vector3 Corner(int ring, int i)
        {
            i %= around;
            var bearing = i * 360.0 / around;
            var (reach, up) = rings[ring];
            var lump = ring > 2 ? bumps[(i + ring * 5) % around] : 1;
            return Vec2.FromBearing(bearing, data.ShoreAt(bearing) * reach * lump).ToScene((float)data.Height * up * lump);
        }

        var sand = new List<Vector3>();
        var green = new List<Vector3>();
        for (var ring = 0; ring < rings.Length - 1; ring++)
            for (var i = 0; i < around; i++)
                (ring < 2 ? sand : green).AddRange([
                    Corner(ring, i), Corner(ring + 1, i), Corner(ring, i + 1),
                    Corner(ring, i + 1), Corner(ring + 1, i), Corner(ring + 1, i + 1)]);
        var top = new Vector3(0, (float)data.Height * 1.05f, 0);
        for (var i = 0; i < around; i++) green.AddRange([Corner(rings.Length - 1, i), top, Corner(rings.Length - 1, i + 1)]);

        var node = new Node3D { Name = data.Name.ToPascalCase(), Position = new Vec2(data.X, data.Z).ToScene() };
        node.Add(Facets(sand, Paint("e8cf94", twoSided: true)));
        node.Add(Facets(green, Paint("6f9d58", twoSided: true)));
        return node;
    }
}
