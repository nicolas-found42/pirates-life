using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>
/// The islands, raised from the same chart that the rules steer by, so a beach is always where a ship would ground.
/// Built in square pieces, which lets the engine skip those that are out of view.
/// </summary>
public partial class Land(Chart chart) : Node3D
{
    private const int Piece = 40;
    private const float Buried = -5;

    private static readonly Color Sand = new("ecd7a0"), Grass = new("93b865"), Woods = new("5f9152"), Deep = new("477c4b"), Rock = new("a39a86");
    private readonly HarbourData[] towns = [.. chart.Map.Harbours.Values];

    public override void _Ready()
    {
        var paint = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.9f, DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Toon, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        paint.VertexColorIsSrgb = true;
        var pieces = from row in Enumerable.Range(0, (chart.Rows - 1) / Piece + 1) from column in Enumerable.Range(0, (chart.Columns - 1) / Piece + 1) select (column, row);
        foreach (var (mesh, palms, trees) in pieces.AsParallel().AsOrdered().Select(p => Raise(p.column * Piece, p.row * Piece)).ToArray())
        {
            if (mesh.Corners.Count == 0) continue;
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = mesh.Corners.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = mesh.Normals.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = mesh.Colours.ToArray();
            var built = new ArrayMesh();
            built.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            built.SurfaceSetMaterial(0, paint);
            AddChild(new MeshInstance3D { Mesh = built });
            Plant("towns/palm", palms);
            Plant("towns/tree_clump", trees);
        }
    }

    /// <summary>Height of the ground in metres above the sea. Below 0 is under water.</summary>
    public float HeightAt(Vec2 at) => HeightAt(at, (float)-chart.FromShore(at));

    private float HeightAt(Vec2 at, float inland)
    {
        if (inland < 0) return Mathf.Max(Buried - 1, inland * 0.4f);
        var (x, z) = ((float)at.X, (float)at.Z);
        var beach = 2.4f * (1 - Mathf.Exp(-inland / 8));
        var rolling = Mathf.SmoothStep(8, 80, inland) * (4 + 20 * Noise(x / 85, z / 85) + 7 * Noise(x / 26, z / 26));
        var peaks = 0f;
        foreach (var peak in chart.Map.Peaks)
        {
            var away = (at - new Vec2(peak.X, peak.Z)).Length / peak.Radius;
            if (away < 1.6) peaks += (float)(peak.Height * Math.Exp(-away * away * 3)) * (0.72f + 0.5f * Noise(x / 40, z / 40));
        }

        var height = beach + rolling + peaks * Mathf.SmoothStep(12, 90, inland);
        // Towns stand on level ground.
        foreach (var town in towns)
        {
            var away = (float)(at - town.Town()).Length;
            if (away < 130) height = Mathf.Lerp(Mathf.Min(height, beach + 0.6f), height, Mathf.SmoothStep(62, 130, away));
        }

        return height;
    }

    private sealed record Ground(List<Vector3> Corners, List<Vector3> Normals, List<Color> Colours);

    private (Ground Mesh, List<Transform3D> Palms, List<Transform3D> Trees) Raise(int left, int top)
    {
        var (width, height) = (Math.Min(Piece, chart.Columns - 1 - left), Math.Min(Piece, chart.Rows - 1 - top));
        var ground = new Ground([], [], []);
        List<Transform3D> palms = [], trees = [];
        if (width <= 0 || height <= 0) return (ground, palms, trees);
        var random = new SimRandom((ulong)(left * 7919 + top + 1));
        var points = new Vector3[(width + 1) * (height + 1)];
        for (var r = 0; r <= height; r++)
            for (var c = 0; c <= width; c++)
            {
                var at = new Vec2(chart.Left + (left + c) * Chart.Cell, chart.Top + (top + r) * Chart.Cell);
                points[r * (width + 1) + c] = at.ToScene(HeightAt(at, -chart.Shore[(top + r) * chart.Columns + left + c]));
            }

        void Face(Vector3 a, Vector3 b, Vector3 c)
        {
            if (a.Y <= Buried && b.Y <= Buried && c.Y <= Buried) return;
            var normal = (c - a).Cross(b - a).Normalized();
            var middle = (a + b + c) / 3;
            var woods = Noise(middle.X / 60 + 40, middle.Z / 60);
            var colour = middle.Y < 1.9f ? Sand
                : normal.Y < 0.72f || middle.Y > 105 ? Rock
                : Grass.Lerp(Woods, Mathf.SmoothStep(0.35f, 0.6f, woods)).Lerp(Deep, Mathf.SmoothStep(18, 60, middle.Y));
            colour = colour.Darkened(0.1f * Noise(middle.X / 9, middle.Z / 9));
            foreach (var corner in (Vector3[])[a, b, c])
            {
                ground.Corners.Add(corner);
                ground.Normals.Add(normal);
                ground.Colours.Add(colour);
            }
        }

        for (var r = 0; r < height; r++)
            for (var c = 0; c < width; c++)
            {
                var i = r * (width + 1) + c;
                var (nw, ne, sw, se) = (points[i], points[i + 1], points[i + width + 1], points[i + width + 2]);
                if (((left + c + top + r) & 1) == 0) { Face(nw, ne, sw); Face(ne, se, sw); }
                else { Face(nw, ne, se); Face(nw, se, sw); }

                if (nw.Y < 1.6f || towns.Any(t => (new Vec2(nw.X, nw.Z) - t.Town()).Length < 78)) continue;
                var chance = random.NextDouble();
                var spot = nw + new Vector3((float)random.Range(1, 7), -0.3f, (float)random.Range(1, 7));
                var turn = Basis.FromEuler(new Vector3(0, (float)random.Range(0, Math.Tau), 0)).Scaled(Vector3.One * (float)random.Range(0.8, 1.35));
                if (nw.Y < 5 && chance < 0.085) palms.Add(new Transform3D(turn, spot));
                else if (nw.Y is >= 5 and < 95 && chance < 0.05 + 0.28 * Mathf.SmoothStep(0.35f, 0.65f, Noise(nw.X / 60 + 40, nw.Z / 60))) trees.Add(new Transform3D(turn, spot));
            }

        return (ground, palms, trees);
    }

    private void Plant(string what, List<Transform3D> spots)
    {
        if (spots.Count == 0) return;
        var model = Art.Model(what);
        foreach (var part in Art.Meshes(model))
        {
            var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = part.Mesh, InstanceCount = spots.Count };
            for (var i = 0; i < spots.Count; i++) many.SetInstanceTransform(i, spots[i] * part.Transform);
            AddChild(new MultiMeshInstance3D { Multimesh = many, VisibilityRangeEnd = 1500 });
        }

        model.Free();
    }

    private static float Hash(int x, int z)
    {
        var h = (uint)(x * 374761393 + z * 668265263);
        h = (h ^ (h >> 13)) * 1274126177;
        return ((h ^ (h >> 16)) & 0xffff) / 65535f;
    }

    private static float Noise(float x, float z)
    {
        var (i, k) = ((int)MathF.Floor(x), (int)MathF.Floor(z));
        var (u, v) = (x - i, z - k);
        (u, v) = (u * u * (3 - 2 * u), v * v * (3 - 2 * v));
        return Mathf.Lerp(Mathf.Lerp(Hash(i, k), Hash(i + 1, k), u), Mathf.Lerp(Hash(i, k + 1), Hash(i + 1, k + 1), u), v);
    }
}
