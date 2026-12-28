using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>
/// Draws one ship from the rules library: chunky placeholder hull, sails that swing and fill with the
/// wind, a pennant and a wake. The bow points along -Z, so a heading of 0 is north.
/// </summary>
public partial class ShipView : Node3D
{
    private const int WakePoints = 60;

    private sealed record Canvas(Node3D Yard, MeshInstance3D Cloth, bool Square);

    private readonly Ship ship;
    private readonly string look;
    private readonly string hullColour;
    private readonly Node3D body = new();
    private readonly List<Canvas> sails = [];
    private readonly Node3D pennant = new();
    private readonly Label3D tag = new()
    {
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FixedSize = true, NoDepthTest = true,
        PixelSize = 0.0007f, FontSize = 40, OutlineSize = 14, Modulate = Ui.Paper, OutlineModulate = Ui.Ink,
    };
    private readonly ImmediateMesh wakeMesh = new();
    private readonly List<(Vector3 At, Vector3 Side, float Strength)> wake = [];
    private MeshInstance3D wakeNode = null!;
    private Vec2 before, after;
    private double headingBefore, headingAfter;
    private float swing, fill = 1, heel, sunk;
    private MeshInstance3D? flag;

    public ShipView(Ship ship, string look, string hullColour)
    {
        this.ship = ship;
        this.look = look;
        this.hullColour = hullColour;
        Remember();
        Remember();
    }

    public Ship Ship => ship;

    /// <summary>Floating name above the ship. Empty hides it.</summary>
    public string Tag { set => tag.Text = value; }

    public override void _Ready()
    {
        AddChild(body);
        AddChild(tag);
        tag.Position = Vector3.Up * (float)ship.Class.Length * 1.25f;
        Build();
        wakeNode = new MeshInstance3D
        {
            Mesh = wakeMesh,
            TopLevel = true,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                VertexColorUseAsAlbedo = true,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            },
        };
        AddChild(wakeNode);
    }

    /// <summary>Call after each rules tick, so drawing can blend between ticks.</summary>
    public void Remember()
    {
        (before, headingBefore) = (after, headingAfter);
        (after, headingAfter) = (ship.Position, ship.Heading);
    }

    /// <param name="blend">0 is the previous tick and 1 is the latest.</param>
    public void Show(float blend, float clock, float waveHeight, double windFrom, double windStrength, float delta)
    {
        var x = Mathf.Lerp((float)before.X, (float)after.X, blend);
        var z = Mathf.Lerp((float)before.Z, (float)after.Z, blend);
        var heading = headingBefore + Angles.Wrap180(headingAfter - headingBefore) * blend;
        var yaw = Mathf.DegToRad((float)-heading);
        var ahead = Vec2.FromBearing(heading, ship.Class.Length * 0.4).ToScene();
        var here = Swell.HeightAt(x, z, clock, waveHeight);
        var bow = Swell.HeightAt(x + ahead.X, z + ahead.Z, clock, waveHeight);

        Position = new Vector3(x, here, z);
        Rotation = new Vector3(0, yaw, 0);

        // Positive when the wind comes over the starboard side.
        var side = (float)Angles.Wrap180(windFrom - heading);
        var share = (float)ship.Class.WindShare(Mathf.Abs(side));
        var reduced = ship.Sail == Sail.Reduced;
        var beam = Mathf.Sin(Mathf.DegToRad(side));
        var lean = beam * (reduced ? 4 : 9) * (float)windStrength + (float)ship.TurnSpeed * 0.12f;
        heel = Mathf.Lerp(heel, lean, 1 - Mathf.Exp(-delta * 2.5f));
        body.Rotation = new Vector3((bow - here) / ((float)ship.Class.Length * 0.4f), 0, Mathf.DegToRad(heel));

        // Whole sails go as the rigging is cut up, always leaving a scrap to steer by.
        for (var i = 0; i < sails.Count; i++)
            sails[i].Cloth.Visible = i == 0 || ship.Sails > (float)i / sails.Count * 0.9f;
        if (ship.Fate != Fate.Afloat) flag!.MaterialOverride = Shapes.Paint("fbf7ea", twoSided: true);
        if (ship.Fate == Fate.Sunk)
        {
            sunk += delta;
            body.Position = Vector3.Down * sunk * sunk * 0.6f;
            body.Rotation += new Vector3(Mathf.Min(0.5f, sunk * 0.05f), 0, Mathf.Min(0.6f, sunk * 0.08f));
        }

        Trim(side, share, reduced, clock, delta);
        pennant.Rotation = new Vector3(0, Mathf.DegToRad(180 - side) + Mathf.Sin(clock * 9) * 0.12f, 0);
        DrawWake();
    }

    private void Trim(float side, float share, bool reduced, float clock, float delta)
    {
        var ease = 1 - Mathf.Exp(-delta * 3);
        var filled = share < 0.05f ? 0.12f + 0.1f * Mathf.Sin(clock * 14) : 0.45f + 0.55f * share;
        fill = Mathf.Lerp(fill, filled, ease * 2);
        // Fore-and-aft sails swing out to the side away from the wind.
        swing = Mathf.Lerp(swing, -Mathf.Sign(side) * Mathf.Remap(Mathf.Abs(side), 0, 180, 4, 78), ease);

        foreach (var (yard, cloth, square) in sails)
        {
            yard.Rotation = new Vector3(0, square
                ? Mathf.DegToRad(Mathf.Clamp(-(side - Mathf.Sign(side) * 180) * 0.5f, -48, 48))
                : Mathf.DegToRad(-swing), 0);
            cloth.Scale = new Vector3(square ? 1 : fill * -Mathf.Sign(side), reduced ? 0.55f : 1, square ? fill : 1);
        }
    }

    private void DrawWake()
    {
        var length = (float)ship.Class.Length;
        var back = GlobalBasis.Z;
        var stern = (GlobalPosition + back * length * 0.45f) with { Y = 0 };
        if (wake.Count == 0 || wake[^1].At.DistanceTo(stern) > length * 0.18f)
        {
            wake.Add((stern, GlobalBasis.X, Mathf.Clamp((float)(ship.Speed / ship.Class.Speed), 0, 1)));
            if (wake.Count > WakePoints) wake.RemoveAt(0);
        }

        wakeMesh.ClearSurfaces();
        if (wake.Count < 3) return;
        wakeMesh.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip);
        for (var i = 0; i < wake.Count; i++)
        {
            var age = 1 - i / (float)(wake.Count - 1);
            var (at, across, strength) = wake[i];
            var half = (across * length * (0.08f + 0.24f * age)) with { Y = 0 };
            var middle = at with { Y = 1.1f }; // just above the swell
            wakeMesh.SurfaceSetColor(new Color(0.93f, 0.98f, 0.95f, (1 - age) * 0.55f * strength));
            wakeMesh.SurfaceAddVertex(middle + half);
            wakeMesh.SurfaceSetColor(new Color(0.93f, 0.98f, 0.95f, (1 - age) * 0.55f * strength));
            wakeMesh.SurfaceAddVertex(middle - half);
        }

        wakeMesh.SurfaceEnd();
    }

    private void Build()
    {
        var l = (float)ship.Class.Length;
        switch (look)
        {
            case "sloop":
                Hull(l, l * 0.27f, l * 0.15f, 0.12f);
                ForeAndAft(-0.06f * l, l * 0.98f, l * 0.52f, l * 0.62f);
                Jib(-0.5f * l, -0.08f * l, l * 0.72f);
                break;
            case "brigantine":
                Hull(l, l * 0.25f, l * 0.16f, 0.16f);
                SquareRig(-0.2f * l, l * 0.95f, l * 0.48f, 3);
                ForeAndAft(0.14f * l, l * 0.86f, l * 0.36f, l * 0.52f);
                Jib(-0.52f * l, -0.22f * l, l * 0.6f);
                break;
            default:
                Hull(l, l * 0.32f, l * 0.21f, 0.34f);
                SquareRig(-0.27f * l, l * 0.8f, l * 0.46f, 2);
                SquareRig(0.02f * l, l * 0.92f, l * 0.54f, 3);
                SquareRig(0.29f * l, l * 0.68f, l * 0.36f, 2);
                break;
        }
    }

    /// <summary>A lofted hull with a raised stern.</summary>
    private void Hull(float length, float width, float height, float sternRise)
    {
        // Along the hull from bow to stern: position, half-width, deck height, keel depth.
        (float Z, float Half, float Deck, float Keel)[] ribs =
        [
            (-0.5f, 0.02f, 1.25f, 0.1f), (-0.36f, 0.6f, 1.08f, -0.35f), (-0.12f, 0.98f, 0.95f, -0.5f),
            (0.16f, 1f, 0.95f, -0.5f), (0.36f, 0.86f, 1f + sternRise, -0.42f), (0.48f, 0.7f, 1.12f + sternRise * 1.6f, -0.2f),
        ];
        Vector3 Point(int rib, float side, bool deck)
        {
            var r = ribs[rib];
            return new Vector3(side * r.Half * width / 2 * (deck ? 1 : 0.45f), height * (deck ? r.Deck : r.Keel), r.Z * length);
        }

        List<Vector3> planks = [], deckTop = [];
        for (var i = 0; i < ribs.Length - 1; i++)
        {
            foreach (var s in (float[])[-1, 1])
                planks.AddRange([Point(i, s, true), Point(i + 1, s, true), Point(i, s, false), Point(i, s, false), Point(i + 1, s, true), Point(i + 1, s, false)]);
            var drop = Vector3.Down * height * 0.12f;
            deckTop.AddRange([Point(i, -1, true) + drop, Point(i, 1, true) + drop, Point(i + 1, -1, true) + drop, Point(i, 1, true) + drop, Point(i + 1, 1, true) + drop, Point(i + 1, -1, true) + drop]);
        }

        var last = ribs.Length - 1;
        planks.AddRange([Point(last, -1, true), Point(last, 1, true), Point(last, -1, false), Point(last, 1, true), Point(last, 1, false), Point(last, -1, false)]);
        body.Add(Shapes.Facets(planks, Shapes.Paint(hullColour, twoSided: true)));
        body.Add(Shapes.Facets(deckTop, Shapes.Paint("d9b27c", twoSided: true)));
        var sprit = body.Add(new CylinderMesh { TopRadius = 0.15f, BottomRadius = 0.35f, Height = length * 0.24f, RadialSegments = 6 },
            new Vector3(0, height * 1.45f, -0.58f * length), Shapes.Paint("7a4f2e"));
        sprit.RotationDegrees = new Vector3(-68, 0, 0);
    }

    private void Mast(float z, float height)
    {
        body.Add(new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.5f, Height = height, RadialSegments = 6 },
            new Vector3(0, height / 2, z), Shapes.Paint("7a4f2e"));
        if (pennant.GetParent() is not null) return;
        pennant.Position = new Vector3(0, height, z);
        body.AddChild(pennant);
        // Streams along -Z before it is turned to follow the wind.
        flag = pennant.Add(Shapes.Facets([new(0, 0.9f, 0), new(0, -0.9f, 0), new(0, 0, -7)], Shapes.Paint("d8432f", twoSided: true)));
    }

    private void SquareRig(float z, float mast, float width, int count)
    {
        Mast(z, mast);
        var bottom = mast * 0.26f;
        var each = (mast * 0.94f - bottom) / count;
        for (var i = 0; i < count; i++)
        {
            var w = width * (1 - 0.16f * i);
            var yard = new Node3D { Position = new Vector3(0, bottom + each * (i + 1), z) };
            body.AddChild(yard);
            yard.Add(new BoxMesh { Size = new Vector3(w * 1.08f, 0.35f, 0.35f) }, material: Shapes.Paint("7a4f2e"));
            sails.Add(new Canvas(yard, yard.Add(Cloth(6, 4, (u, v) =>
                new Vector3((u - 0.5f) * w * (1 + 0.1f * v), -v * each * 0.92f, -Mathf.Sin(u * Mathf.Pi) * Mathf.Sin((0.15f + 0.8f * v) * Mathf.Pi) * w * 0.26f))), true));
        }
    }

    private void ForeAndAft(float z, float mast, float boom, float hoist)
    {
        Mast(z, mast);
        var yard = new Node3D { Position = new Vector3(0, mast * 0.24f + hoist, z) };
        body.AddChild(yard);
        yard.Add(new BoxMesh { Size = new Vector3(0.35f, 0.35f, boom) }, new Vector3(0, -hoist, boom / 2), Shapes.Paint("7a4f2e"));
        sails.Add(new Canvas(yard, yard.Add(Cloth(6, 5, (u, v) =>
            new Vector3(Mathf.Sin(u * Mathf.Pi) * Mathf.Sin((0.2f + 0.7f * v) * Mathf.Pi) * boom * 0.2f, -v * hoist, 0.4f + u * boom * (0.5f + 0.48f * v)))), false));
    }

    private void Jib(float bow, float mastZ, float height)
    {
        var length = mastZ - bow;
        var yard = new Node3D { Position = new Vector3(0, height, bow) };
        body.AddChild(yard);
        sails.Add(new Canvas(yard, yard.Add(Cloth(4, 4, (u, v) =>
            new Vector3(Mathf.Sin(u * Mathf.Pi) * v * length * 0.2f, -v * height * 0.72f, length * (0.95f * (1 - v) + u * v * 0.95f)))), false));
    }

    private static ArrayMesh Cloth(int across, int down, Func<float, float, Vector3> shape)
    {
        var corners = new List<Vector3>();
        for (var i = 0; i < across; i++)
            for (var j = 0; j < down; j++)
            {
                Vector3 P(int a, int b) => shape(a / (float)across, b / (float)down);
                corners.AddRange([P(i, j), P(i + 1, j), P(i, j + 1), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1)]);
            }

        return Shapes.Facets(corners, Shapes.Paint("f4ead2", twoSided: true));
    }
}
