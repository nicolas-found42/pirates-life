using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>The chart sets the waterline. A finer mesh follows it round the bays and up the hills.</summary>
public partial class Land(Chart chart, World world) : Node3D
{
    private const int Piece = 64;
    private const float Step = (float)Chart.Cell / 2;
    private readonly HarbourData[] towns = [.. chart.Map.Harbours.Values];
    private readonly Dictionary<string, Mesh> stock = [];
    private readonly Vec2[] clearings = [.. chart.Map.Landmarks.Where(m => !m.Offshore()).Select(m => m.Spot()),
        .. chart.Map.Harbours.Values.Where(t => t.Inland.HasValue).Select(t => t.Inland!.Value)];

    private readonly Dictionary<(int X, int Z), Node3D> pieces = [];
    private readonly Queue<(int X, int Z)> waiting = [];
    private (int X, int Z) centre;
    private ShaderMaterial paint = null!;
    private const int Radius = 7;

    public override void _Ready()
    {
        paint = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/land.gdshader") };
        foreach (var kind in new[] { "sand", "grass", "scrub", "forest", "earth", "rock" })
            paint.SetShaderParameter(kind, Art.Picture($"textures/{kind}_colour.jpg"));
        paint.SetShaderParameter("mottling", Art.Picture("textures/foam.jpg"));
        paint.SetShaderParameter("stone_normal", Art.Picture("textures/rock_normal.jpg"));
        Survey();
        foreach (var (tile, mesh) in waiting.AsParallel().AsOrdered().Select(t => (t, Raise(t.X * Piece, t.Z * Piece))).ToArray())
            ShowPiece(tile, mesh);
        waiting.Clear();
    }

    private (int X, int Z) Tile => ((int)((world.Player.Position.X - chart.Left) / (Piece * Step)),
        (int)((world.Player.Position.Z - chart.Top) / (Piece * Step)));

    // Shore distance is a lower bound on the distance to every piece of dry ground.
    // Only build tiles near the camera. Never upload a whole new row in a single frame.
    private void Survey()
    {
        centre = Tile;
        int Distance((int X, int Z) t) => Math.Max(Math.Abs(t.X - centre.X), Math.Abs(t.Z - centre.Z));
        foreach (var key in pieces.Keys.Where(t => Distance(t) > Radius + 1).ToArray())
        {
            pieces[key].QueueFree();
            pieces.Remove(key);
        }
        waiting.Clear();
        for (var z = centre.Z - Radius; z <= centre.Z + Radius; z++)
            for (var x = centre.X - Radius; x <= centre.X + Radius; x++)
            {
                if (x < 0 || z < 0 || x * Piece >= 2 * (chart.Columns - 1) || z * Piece >= 2 * (chart.Rows - 1) || pieces.ContainsKey((x, z))) continue;
                var mid = new Vec2(chart.Left + (x + .5) * Piece * Step, chart.Top + (z + .5) * Piece * Step);
                if (chart.FromShore(mid) <= Piece * Step * .71 + 18 ||
                    chart.Map.Landmarks.Any(m => m.Offshore() && (m.Spot() - mid).Length <= Piece * Step * .71))
                    waiting.Enqueue((x, z));
            }
    }

    public override void _Process(double delta)
    {
        if (Tile != centre) Survey();
        if (waiting.TryDequeue(out var tile)) ShowPiece(tile, Raise(tile.X * Piece, tile.Z * Piece));
    }

    private void ShowPiece((int X, int Z) tile, Ground mesh)
    {
        var group = pieces[tile] = new Node3D();
        AddChild(group);
        foreach (var mark in chart.Map.Landmarks)
            if ((int)((mark.X - chart.Left) / (Piece * Step)) == tile.X && (int)((mark.Z - chart.Top) / (Piece * Step)) == tile.Z)
                PlaceMark(group, mark);
        if (mesh.Indices.Count == 0) return;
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
        group.AddChild(new MeshInstance3D { Mesh = built });
        foreach (var (name, spots) in mesh.Plants)
        {
            var range = name switch { "grass" or "driftwood" => 390, "tree_clump" => 590, "palm" or "rocks" => 1150, _ => 690 };
            Plant(group, name, spots, range);
            if (name == "tree_clump") Plant(group, "grove_far", spots, 1550, range);
        }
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

    private void PlaceMark(Node3D group, LandmarkData mark)
    {
        var at = mark.Spot();
        var facing = chart.Seaward(at).Bearing;
        void Put(string name, double right = 0, double inland = 0, double turn = 0)
        {
            var spot = at + Vec2.FromBearing(facing + 90, right) - Vec2.FromBearing(facing, inland);
            var model = mark.Kind == "Shipwreck" ? Art.Model($"ships/{name}") : Model(name);
            model.Position = spot.ToScene(mark.Offshore() ? -.5f : HeightAt(spot) - .18f);
            model.RotationDegrees = new Vector3(0, (float)-(facing + turn), mark.Kind == "Shipwreck" ? 10 : 0);
            group.AddChild(model);
        }

        group.AddChild(new Label3D
        {
            Text = mark.Name, Position = at.ToScene(HeightAt(at) + (mark.Offshore() ? 13 : 35)),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FixedSize = true, PixelSize = .00073f,
            FontSize = 33, OutlineSize = 7, Modulate = Ui.PaperLight, OutlineModulate = new Color("1f1710", 0.90f),
            Font = Ui.Heading, VisibilityRangeEnd = 410,
        });
        switch (mark.Model)
        {
            case "three_snags": Put("dead_tree", -3); Put("bare_tree", 4, 1, 120); break;
            case "two_palms": Put("palm", -2); Put("palm", 2, 1, 140); break;
            case "ruins": Put("old_temple", -10); Put("temple_wall", 10, 4, 45); break;
            case "reef": Put("rocks"); Put("rocks", -6, 3, 123); break;
            default:
                Put(mark.Model);
                if (mark.Kind is not ("Landmark" or "Shipwreck"))
                {
                    Put("shack", 14, 6, -20);
                    Put("palm_clump", -13, -7);
                    Put(mark.Kind == "Village" ? "shack" : "garden", -14, 9, 55);
                }
                break;
        }
    }

    public float HeightAt(Vec2 at) => HeightAt(at, (float)-chart.FromShore(at));

    private float HeightAt(Vec2 at, float inland, HarbourData[]? nearby = null, PeakData[]? peaksHere = null, Vec2[]? sites = null)
    {
        if (inland < 0) return Mathf.Max(-7, inland * 0.47f);
        var (x, z) = ((float)at.X, (float)at.Z);
        var beach = 2.6f * (1 - Mathf.Exp(-inland / 7));
        var ridge = 1 - Mathf.Abs(2 * Noise(x / 48, z / 48) - 1);
        var headland = Mathf.SmoothStep(0.57f, 0.86f, Noise(x / 100, z / 100));
        var rolling = Mathf.SmoothStep(8, 96, inland) * (3 + 21 * Noise(x / 85, z / 85) + 8 * ridge);
        var bluff = Mathf.SmoothStep(2, 19, inland) * headland * (19 + 7 * ridge);
        var peaks = 0f;
        foreach (var peak in peaksHere ?? chart.Map.Peaks)
        {
            var away = (at - new Vec2(peak.X, peak.Z)).Length / peak.Radius;
            if (away < 1.6) peaks += (float)(peak.Height * Math.Exp(-away * away * 2.7)) * (0.68f + 0.29f * ridge + 0.14f * Noise(x / 21, z / 21));
        }
        var height = beach + bluff + rolling + peaks * Mathf.SmoothStep(15, 95, inland);
        foreach (var town in nearby ?? towns)
        {
            var away = (float)(at - town.Town()).Length;
            if (away < 158) height = Mathf.Lerp(beach, height, Mathf.SmoothStep(115, 158, away));
        }
        foreach (var site in sites ?? clearings)
        {
            var away = (float)(at - site).Length;
            if (away < 49) height = Mathf.Lerp(beach, height, Mathf.SmoothStep(24, 49, away));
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
        var mid = At(width / 2, height / 2);
        var nearby = towns.Where(t => (t.Town() - mid).Length < 380).ToArray();
        var sites = clearings.Where(p => (p - mid).Length < 260).ToArray();
        var peaks = chart.Map.Peaks.Where(p => (new Vec2(p.X, p.Z) - mid).Length < 200 + 1.6 * p.Radius).ToArray();
        float Surface(Vec2 at) => HeightAt(at, (float)-chart.FromShore(at), nearby, peaks, sites);
        // A one-point border gives matching normals where two meshes meet.
        for (var r = -1; r <= height + 1; r++)
            for (var c = -1; c <= width + 1; c++) heights[(r + 1) * stride + c + 1] = Surface(At(c, r));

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
                foreach (var town in nearby ?? towns)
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
                if (sites.Any(site => (site - spot).Length < 33)) continue;
                var y = Surface(spot);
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

    private void Plant(Node3D group, string name, List<Transform3D> spots, float end, float begin = 0)
    {
        if (!stock.TryGetValue(name, out var mesh))
        {
            var model = Model(name);
            stock[name] = mesh = Art.Meshes(model).Single().Mesh;
            model.Free();
        }
        var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = spots.Count };
        for (var i = 0; i < spots.Count; i++) many.SetInstanceTransform(i, spots[i]);
        group.AddChild(new MultiMeshInstance3D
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
