using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>The chart sets the waterline. A finer mesh follows it round the bays and up the hills.</summary>
public partial class Land(Chart chart) : Node3D
{
    private const int Piece = 64;
    private const float Step = (float)Chart.Cell / 2;
    private readonly HarbourData[] towns = [.. chart.Map.Harbours.Values];
    private readonly Dictionary<string, Mesh> stock = [];
    private readonly List<(string Name, Vec2 Spot, float Radius)> landmarks = [];

    public override void _Ready()
    {
        var paint = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/land.gdshader") };
        foreach (var kind in new[] { "sand", "grass", "scrub", "forest", "earth", "rock" })
            paint.SetShaderParameter(kind, Art.Picture($"textures/{kind}_colour.jpg"));
        paint.SetShaderParameter("mottling", Art.Picture("textures/foam.jpg"));
        paint.SetShaderParameter("stone_normal", Art.Picture("textures/rock_normal.jpg"));
        FindLandmarks();
        var pieces = from row in Enumerable.Range(0, (2 * (chart.Rows - 1) + Piece - 1) / Piece)
                     from column in Enumerable.Range(0, (2 * (chart.Columns - 1) + Piece - 1) / Piece)
                     select (column, row);
        foreach (var mesh in pieces.AsParallel().AsOrdered().Select(p => Raise(p.column * Piece, p.row * Piece)).ToArray())
        {
            if (mesh.Indices.Count == 0) continue;
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = mesh.Points;
            arrays[(int)Mesh.ArrayType.Normal] = mesh.Normals;
            arrays[(int)Mesh.ArrayType.TexUV] = mesh.Cover;
            arrays[(int)Mesh.ArrayType.TexUV2] = mesh.Streets;
            arrays[(int)Mesh.ArrayType.Index] = mesh.Indices.ToArray();
            var built = new ArrayMesh();
            built.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            built.SurfaceSetMaterial(0, paint);
            AddChild(new MeshInstance3D { Mesh = built });
            foreach (var (name, spots) in mesh.Plants)
            {
                var range = name switch { "grass" or "driftwood" => 390, "tree_clump" => 590, "palm" or "rocks" => 1150, _ => 690 };
                Plant(name, spots, range);
                if (name == "tree_clump") Plant("grove_far", spots, 1550, range);
            }
        }
        foreach (var (name, at, _) in landmarks)
        {
            var model = Model(name);
            model.Position = at.ToScene(HeightAt(at) - 0.4f);
            model.RotationDegrees = new Vector3(0, (float)-chart.Seaward(at).Bearing, 0);
            AddChild(model);
        }
        PlaceWrecks();
    }

    internal static Node3D Model(string name)
    {
        var model = Art.Model($"towns/{name}");
        foreach (var mesh in Art.Meshes(model))
            for (var i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
                if (mesh.Mesh.SurfaceGetMaterial(i) is BaseMaterial3D { ResourceName: "pane", EmissionEnabled: false } pane)
                {
                    pane.EmissionEnabled = true;
                    pane.Emission = new Color("ffb14a");
                    pane.EmissionEnergyMultiplier = 0.35f;
                    pane.EmissionTexture = pane.AlbedoTexture;
                }
                else if (mesh.Mesh.SurfaceGetMaterial(i) is BaseMaterial3D { ResourceName: "leaves", AlbedoTexture: null } leaves)
                {
                    leaves.AlbedoTexture = Art.Picture("textures/leaves.png");
                    leaves.Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor;
                    leaves.AlphaScissorThreshold = 0.34f;
                    leaves.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
                    leaves.DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Burley;
                    leaves.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic;
                }
        return model;
    }

    private void FindLandmarks()
    {
        // Walk the coast in chart order. Keep the whole footprint on dry ground and the approach clear of forest.
        (string Name, float Radius)[] marks = [("rock_arch", 26), ("skull_rock", 26), ("cabin", 10), ("waterfall", 26),
                                              ("dead_tree", 12), ("idol", 30), ("stack", 26), ("beached_hulk", 17)];
        for (var i = 0; i < marks.Length; i++)
        {
            var (name, radius) = marks[i];
            var anchor = new Vec2(chart.Map.West + (i % 4 + 0.5) * (chart.Map.East - chart.Map.West) / 4, i < 4 ? -520 : 540);
            var best = double.MaxValue;
            var chosen = anchor;
            for (var k = 0; k < chart.Shore.Length; k++)
            {
                var inland = -chart.Shore[k];
                if (inland < radius || inland > radius + 5) continue;
                var at = new Vec2(chart.Left + k % chart.Columns * Chart.Cell, chart.Top + k / chart.Columns * Chart.Cell);
                var score = (at - anchor).Length + HeightAt(at) * 12;
                if (chart.Outside(at) || score >= best || towns.Any(t => (t.Town() - at).Length < 205)
                    || landmarks.Any(m => (m.Spot - at).Length < 310) || chart.FromShore(at + chart.Seaward(at) * (radius + 18)) < 6) continue;
                (chosen, best) = (at, score);
            }
            if (best < double.MaxValue) landmarks.Add((name, chosen, radius));
        }
    }

    private void PlaceWrecks()
    {
        // Some banks surround an island. Try a neighbouring bank if the centre is dry.
        var placed = 0;
        foreach (var group in chart.Map.Banks.Chunk(3))
        {
            var bank = group.FirstOrDefault(b =>
            {
                var centre = new Vec2(b.X, b.Z);
                return chart.FromShoal(centre) <= -20 && chart.FromShore(centre) >= 22;
            });
            if (bank is null) continue;
            var index = placed++;
            var name = $"ships/wreck_{index % 3 + 1}";
            if (!Art.HasModel(name)) continue;
            var at = new Vec2(bank.X, bank.Z);
            var wreck = Art.Model(name);
            wreck.Position = at.ToScene(-0.5f);
            wreck.Rotation = new Vector3(0, index * 4.08f, 0.18f);
            AddChild(wreck);
        }
    }

    public float HeightAt(Vec2 at) => HeightAt(at, (float)-chart.FromShore(at));

    private float HeightAt(Vec2 at, float inland)
    {
        if (inland < 0) return Mathf.Max(-7, inland * 0.47f);
        var (x, z) = ((float)at.X, (float)at.Z);
        var beach = 2.6f * (1 - Mathf.Exp(-inland / 7));
        var ridge = 1 - Mathf.Abs(2 * Noise(x / 48, z / 48) - 1);
        var headland = Mathf.SmoothStep(0.57f, 0.86f, Noise(x / 100, z / 100));
        var rolling = Mathf.SmoothStep(8, 96, inland) * (3 + 21 * Noise(x / 85, z / 85) + 8 * ridge);
        var bluff = Mathf.SmoothStep(2, 19, inland) * headland * (19 + 7 * ridge);
        var peaks = 0f;
        foreach (var peak in chart.Map.Peaks)
        {
            var away = (at - new Vec2(peak.X, peak.Z)).Length / peak.Radius;
            if (away < 1.6) peaks += (float)(peak.Height * Math.Exp(-away * away * 2.7)) * (0.68f + 0.29f * ridge + 0.14f * Noise(x / 21, z / 21));
        }
        var height = beach + bluff + rolling + peaks * Mathf.SmoothStep(15, 95, inland);
        foreach (var town in towns)
        {
            var away = (float)(at - town.Town()).Length;
            if (away < 158) height = Mathf.Lerp(beach, height, Mathf.SmoothStep(115, 158, away));
        }
        return height;
    }

    private sealed record Ground(Vector3[] Points, Vector3[] Normals, Vector2[] Cover, Vector2[] Streets)
    {
        public List<int> Indices { get; } = [];
        public Dictionary<string, List<Transform3D>> Plants { get; } = [];
    }

    private Ground Raise(int left, int top)
    {
        int width = Math.Min(Piece, 2 * (chart.Columns - 1) - left), height = Math.Min(Piece, 2 * (chart.Rows - 1) - top);
        var count = (width + 1) * (height + 1);
        var ground = new Ground(new Vector3[count], new Vector3[count], new Vector2[count], new Vector2[count]);
        var random = new SimRandom((ulong)(left * 7919 + top + 1));
        var stride = width + 3;
        var heights = new float[stride * (height + 3)];
        Vec2 At(int c, int r) => new(chart.Left + (left + c) * Step, chart.Top + (top + r) * Step);
        // A one-point border gives matching normals where two meshes meet.
        for (var r = -1; r <= height + 1; r++)
            for (var c = -1; c <= width + 1; c++) heights[(r + 1) * stride + c + 1] = HeightAt(At(c, r));

        for (var r = 0; r <= height; r++)
            for (var c = 0; c <= width; c++)
            {
                var i = r * (width + 1) + c;
                var k = (r + 1) * stride + c + 1;
                var at = At(c, r);
                var h = heights[k];
                ground.Points[i] = at.ToScene(h);
                if (h <= -6) continue;
                var normal = new Vector3(heights[k - 1] - heights[k + 1], 2 * Step, heights[k - stride] - heights[k + stride]).Normalized();
                ground.Normals[i] = normal;
                var woods = Noise((float)at.X / 65 + 40, (float)at.Z / 65);
                ground.Cover[i] = new Vector2(woods, 0);
                var nearest = 175.0;
                ground.Streets[i] = new Vector2(190, 190);
                foreach (var town in towns)
                {
                    var d = at - town.Town();
                    if (d.Length >= nearest) continue;
                    nearest = d.Length;
                    var way = Vec2.FromBearing(town.Seaward);
                    ground.Streets[i] = new Vector2((float)(d.Z * way.X - d.X * way.Z), (float)(-d.X * way.X - d.Z * way.Z));
                }
                if (c == width || r == height) continue;
                ground.Indices.AddRange([i, i + 1, i + width + 1, i + 1, i + width + 2, i + width + 1]);
                if (h < 0.65f || h > 107 || nearest < 112 || normal.Y < 0.67f || (c % 2 + r % 2 != 0)) continue;
                var spot = at + new Vec2(random.Range(0, 7), random.Range(0, 7));
                if (landmarks.Any(mark => (mark.Spot - spot).Length < mark.Radius + 8)) continue;
                var y = HeightAt(spot);
                if (y < 0.45f) continue;
                var roll = random.NextDouble();
                var kind = y switch
                {
                    < 1.75f => roll < .055 ? "driftwood" : roll < .15 ? "mangrove" : roll < .26 ? "rocks" : null,
                    < 4 => roll < .17 ? "palm" : roll < .23 ? "banana" : roll < .35 ? "sea_grape" : roll < .45 ? "grass" : null,
                    _ when normal.Y < .8 => roll < .2 ? "rocks" : null,
                    _ when woods < .32 => roll < .08 ? "cactus" : roll < .28 ? "grass" : roll < .34 ? "rocks" : null,
                    _ => roll < .07 + .46 * woods ? "tree_clump" : roll < .53 ? "bush" : roll < .63 ? "grass" : null,
                };
                if (kind is null) continue;
                var turn = new Basis(Vector3.Up, (float)random.Range(0, Math.Tau)).Scaled(Vector3.One * (float)random.Range(.72, 1.37));
                if (!ground.Plants.TryGetValue(kind, out var list)) ground.Plants[kind] = list = [];
                list.Add(new Transform3D(turn, spot.ToScene(y - 0.36f)));
            }
        return ground;
    }

    private void Plant(string name, List<Transform3D> spots, float end, float begin = 0)
    {
        if (!stock.TryGetValue(name, out var mesh))
        {
            var model = Model(name);
            stock[name] = mesh = Art.Meshes(model).Single().Mesh;
            model.Free();
        }
        var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = spots.Count };
        for (var i = 0; i < spots.Count; i++) many.SetInstanceTransform(i, spots[i]);
        AddChild(new MultiMeshInstance3D
        {
            Multimesh = many, VisibilityRangeBegin = begin, VisibilityRangeEnd = end,
            VisibilityRangeBeginMargin = begin > 0 ? 42 : 0, VisibilityRangeEndMargin = 42,
            VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self,
            CastShadow = name is "grass" or "grove_far" or "bush" ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On,
        });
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
