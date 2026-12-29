using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>A harbour battery at the precise point occupied by the stationary combat target.</summary>
public partial class FortView : Node3D
{
    private readonly Node3D stone = new();
    private readonly Node3D[] guns = new Node3D[4];
    private readonly Label3D name = new()
    {
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FixedSize = true, NoDepthTest = true,
        Font = Ui.Heading, FontSize = 36, OutlineSize = 8, OutlineModulate = new Color("1f1710", 0.92f),
        Modulate = Ui.PaperLight, PixelSize = 0.00062f,
    };
    private readonly Sprite3D colours = new()
    {
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, PixelSize = 0.06f,
        AlphaCut = SpriteBase3D.AlphaCutMode.Discard,
    };
    private readonly MeshInstance3D sector = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    private static readonly Color Boundary = new("b4573c");
    private Nation nation;
    private bool dressed, clearFlag;

    public FortView(Vec2 at, double heading, double halfArc, double range, float foundation)
    {
        Position = at.ToScene();
        AddChild(stone);
        stone.Position = new Vector3(0, foundation, 0);
        stone.RotationDegrees = new Vector3(0, (float)-heading, 0);
        Build();
        AddChild(name);
        name.Position = new Vector3(0, foundation + 42, 0);
        AddChild(sector);
        sector.Mesh = Sector(heading, halfArc, range);
        sector.Visible = false;
    }

    public void Show(string title, Nation ruler, double gunShare, bool defeated, bool drawArc)
    {
        if (!dressed || nation != ruler || clearFlag != Options.Now.ClearFlags)
        {
            (dressed, nation, clearFlag) = (true, ruler, Options.Now.ClearFlags);
            colours.Texture = Flags.Of(ruler);
        }

        var ready = defeated ? 0 : (int)Math.Ceiling(Math.Clamp(gunShare, 0, 1) * guns.Length);
        for (var i = 0; i < guns.Length; i++)
        {
            guns[i].RotationDegrees = i < ready ? Vector3.Zero : new Vector3(18, i % 2 == 0 ? 25 : -25, 17);
            guns[i].Position = new Vector3(19 * (i - 1.5f), 9.5f, i < ready ? -14 : -12);
        }

        name.Visible = drawArc || defeated;
        name.Text = defeated ? $"{title} · silenced" : title;
        sector.Visible = drawArc && !defeated && ready > 0;
        sector.Position = new Vector3(0, Swell.Top + 0.25f, 0);
    }

    private void Build()
    {
        var masonry = new Builder(lit: true, stonework: true);
        var stoneBase = new Color("746752");
        var stoneShade = new Color("aa9472");
        var stoneDay = new Color("cabe97");
        var coping = new Color("dac9a3");
        var wood = new Color("5b4233");
        var iron = new Color("343837");

        // The batter is wider at the waterline. Projecting bastions cover the exposed corners.
        masonry.Prism([new(-42, -14), new(-36, -23), new(36, -23), new(42, -14), new(33, 21), new(-33, 21)],
            -4, 3.2f, 1, .91f, stoneBase);
        masonry.Prism([new(-35, -14), new(-27, -20), new(27, -20), new(35, -14), new(29, 19), new(-29, 19)],
            3.2f, 9, 1, .91f, stoneShade);
        masonry.Box(new Vector3(0, 9, 0), new Vector3(57, 1.4f, 35), stoneDay);
        masonry.Box(new Vector3(0, 3, -22), new Vector3(76, .55f, .9f), coping);

        var bastion = new Vector2[] { new(-9, -3), new(-6, -10), new(6, -10), new(9, -3), new(7, 7), new(-7, 7) };
        foreach (var side in new[] { -1, 1 })
        {
            var at = new Vector2(38 * side, -8);
            var corners = bastion.Select(p => p + at).ToArray();
            masonry.Prism(corners, 1.5f, 12.5f, 1.04f, .94f, stoneDay);
            for (var i = 0; i < corners.Length; i++)
            {
                var point = corners[i].Lerp(at, .13f);
                masonry.Box(new Vector3(point.X, 13, point.Y), new Vector3(4.2f, 2.2f, 3.7f), coping);
            }

            masonry.Box(new Vector3(side * 31, 10.4f, 1.5f), new Vector3(2.5f, 3.5f, 25), stoneShade);
            masonry.Box(new Vector3(side * 31, 12.3f, 1.5f), new Vector3(3.1f, .65f, 25.5f), coping);
        }

        // Gun ports are open in the forward parapet. The tiled magazine and watchtower sit behind them.
        foreach (var x in new[] { -38f, -19f, 0, 19f, 38f })
        {
            masonry.Box(new Vector3(x, 10.2f, -16.7f), new Vector3(12.7f, 3.3f, 3.2f), stoneDay);
            masonry.Box(new Vector3(x, 12, -16.7f), new Vector3(13.2f, .6f, 3.8f), coping);
        }

        for (var x = -27; x <= 27; x += 9)
        {
            var brick = x % 2 == 0 ? new Color("8d7c61") : new Color("9f8d6f");
            masonry.Box(new Vector3(x, 5.3f, -19.1f), new Vector3(7.4f, 1.2f, .56f), brick);
            masonry.Box(new Vector3(x + 3.4f, 6.85f, -18.7f), new Vector3(6.8f, 1.05f, .56f), brick);
        }

        masonry.Box(new Vector3(-15, 12.4f, 9), new Vector3(17, 7, 10.5f), stoneDay);
        masonry.Box(new Vector3(-15, 16.2f, 9), new Vector3(19, 1.4f, 12.7f), new Color("865343"));
        masonry.Box(new Vector3(-15, 15.4f, 3.65f), new Vector3(3, 2.2f, .38f), wood);
        masonry.Box(new Vector3(14, 17.5f, 11), new Vector3(13, 17, 13), stoneShade);
        masonry.Box(new Vector3(14, 23.8f, 4.5f), new Vector3(2.6f, 3.8f, .5f), wood);
        masonry.Box(new Vector3(14, 26, 11), new Vector3(15, 1.4f, 15), coping);
        for (var i = 0; i < 4; i++)
        {
            var step = i * 4 - 6;
            foreach (var side in new[] { -1, 1 })
                masonry.Box(new Vector3(14 + step, 27.8f, 11 + side * 7), new Vector3(2.4f, 2.6f, 2.4f), stoneDay);
            foreach (var side in new[] { -1, 1 })
                masonry.Box(new Vector3(14 + side * 6.8f, 27.8f, 11 + step), new Vector3(2.4f, 2.6f, 2.4f), stoneDay);
        }

        masonry.Box(new Vector3(14, 32.5f, 11), new Vector3(.65f, 11.5f, .65f), wood);
        colours.Position = new Vector3(17.9f, 35.5f, 11);
        stone.AddChild(colours);
        stone.AddChild(new MeshInstance3D { Mesh = masonry.Finish() });

        // All four emplacements share a single mesh. Crews cannot work a knocked-out piece.
        var cannon = new Builder(lit: true);
        cannon.Box(new Vector3(0, .9f, 0), new Vector3(4.9f, 1.8f, 5.7f), wood);
        cannon.Box(new Vector3(-2.25f, .55f, 1.35f), new Vector3(1.04f, 1.1f, 2.3f), iron);
        cannon.Box(new Vector3(2.25f, .55f, 1.35f), new Vector3(1.04f, 1.1f, 2.3f), iron);
        var barrel = Enumerable.Range(0, 10).Select(i => new Vector2(Mathf.Cos(i * Mathf.Tau / 10) * 1.1f, Mathf.Sin(i * Mathf.Tau / 10) * 1.1f)).ToArray();
        cannon.Prism(barrel, -1.9f, 7.2f, 1.18f, .78f, iron,
            new Transform3D(Basis.FromEuler(new Vector3(-Mathf.Pi / 2, 0, 0)), new Vector3(0, 2.45f, .4f)));
        var finish = cannon.Finish();
        for (var i = 0; i < guns.Length; i++)
        {
            guns[i] = new MeshInstance3D { Mesh = finish };
            stone.AddChild(guns[i]);
        }
    }

    private static ArrayMesh Sector(double facing, double arc, double reach)
    {
        var builder = new Builder(lit: false);
        const int slices = 32;
        var dim = new Color(Boundary, .048f);
        var rim = new Color(Boundary, .75f);
        var edge = new Color(Boundary, .58f);
        var first = facing - arc;
        Vector3 At(double bearing, double distance) => Vec2.FromBearing(bearing, distance).ToScene();
        double Angle(double i) => first + 2 * arc * i / slices;
        for (var i = 0; i < slices; i++)
        {
            builder.Triangle(Vector3.Zero, At(Angle(i), reach), At(Angle(i + 1), reach), Vector3.Up, dim);
            builder.Quad(At(Angle(i), reach - 2.6), At(Angle(i), reach), At(Angle(i + .58), reach), At(Angle(i + .58), reach - 2.6), Vector3.Up, rim);
        }

        foreach (var side in new[] { -1, 1 })
        {
            var line = facing + side * arc;
            var across = At(line + 90, 1.35);
            var outer = At(line, reach);
            builder.Quad(-across, across, outer + across, outer - across, Vector3.Up, edge);
        }
        return builder.Finish();
    }

    private sealed class Builder
    {
        private readonly SurfaceTool surface = new();
        private readonly bool textured;

        public Builder(bool lit, bool stonework = false)
        {
            textured = stonework;
            surface.Begin(Mesh.PrimitiveType.Triangles);
            var material = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                ShadingMode = lit ? BaseMaterial3D.ShadingModeEnum.PerPixel : BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = lit ? BaseMaterial3D.TransparencyEnum.Disabled : BaseMaterial3D.TransparencyEnum.Alpha,
                Roughness = .88f,
            };
            if (textured)
            {
                material.AlbedoTexture = Art.Picture("textures/stone_colour.jpg");
                material.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic;
                material.NormalTexture = Art.Picture("textures/stone_normal.jpg");
                material.NormalEnabled = true;
                material.NormalScale = .45f;
            }
            surface.SetMaterial(material);
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Color colour)
        {
            var across = textured && Math.Abs(normal.Y) < .8f ? Vector3.Up.Cross(normal).Normalized() : Vector3.Right;
            var up = textured && Math.Abs(normal.Y) < .8f ? normal.Cross(across).Normalized() : Vector3.Back;
            void Vertex(Vector3 point)
            {
                surface.SetColor(colour);
                surface.SetNormal(normal);
                if (textured) surface.SetUV(new Vector2(point.Dot(across) / 7, point.Dot(up) / 7));
                surface.AddVertex(point);
            }
            Vertex(a);
            Vertex(b);
            Vertex(c);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Color colour)
        {
            Triangle(a, b, c, normal, colour);
            Triangle(a, c, d, normal, colour);
        }

        public void Box(Vector3 at, Vector3 size, Color colour)
        {
            var (lo, hi) = (at - size / 2, at + size / 2);
            var (a, b, c, d) = (lo, new Vector3(hi.X, lo.Y, lo.Z), new Vector3(hi.X, lo.Y, hi.Z), new Vector3(lo.X, lo.Y, hi.Z));
            var rise = Vector3.Up * size.Y;
            Quad(a, b, c, d, Vector3.Down, colour);
            Quad(a + rise, d + rise, c + rise, b + rise, Vector3.Up, colour);
            Quad(a, a + rise, b + rise, b, Vector3.Forward, colour);
            Quad(b, b + rise, c + rise, c, Vector3.Right, colour);
            Quad(c, c + rise, d + rise, d, Vector3.Back, colour);
            Quad(d, d + rise, a + rise, a, Vector3.Left, colour);
        }

        public void Prism(Vector2[] edge, float bottom, float top, float foot, float crown, Color colour, Transform3D? placement = null)
        {
            var centre = edge.Aggregate(Vector2.Zero, (sum, p) => sum + p) / edge.Length;
            var pose = placement ?? Transform3D.Identity;
            Vector3 Point(Vector2 p, float level, float scale)
            {
                p = centre + (p - centre) * scale;
                return pose * new Vector3(p.X, level, p.Y);
            }
            for (var i = 0; i < edge.Length; i++)
            {
                var next = edge[(i + 1) % edge.Length];
                var a = Point(edge[i], bottom, foot);
                var b = Point(next, bottom, foot);
                var c = Point(next, top, crown);
                var d = Point(edge[i], top, crown);
                var normal = (c - a).Cross(b - a).Normalized();
                Quad(a, b, c, d, normal, colour);
                Triangle(Point(centre, top, crown), d, c, pose.Basis.Y, colour);
                Triangle(Point(centre, bottom, foot), b, a, -pose.Basis.Y, colour);
            }
        }

        public ArrayMesh Finish()
        {
            if (textured) surface.GenerateTangents();
            return surface.Commit();
        }
    }
}
