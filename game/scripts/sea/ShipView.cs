using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <param name="Stripe">Colour painted along the hull.</param>
public sealed record Livery(Color Stripe, Texture2D Flag, Texture2D? CustomSail = null)
{
    public static Livery Yours => new(new Color("a8472c"), Flags.Yours, Flags.CustomSail);
    public static Livery Of(Nation nation) => new(Flags.Stripe(nation), Flags.Of(nation));
}

/// <summary>
/// Draws one ship from the rules library: her model, sails that swing, fill and tear, damage, a flag and a wake. The bow points along -Z, so a heading of 0 is north.
/// </summary>
public partial class ShipView : Node3D
{
    private const float MastFallSeconds = 1.65f;
    private static readonly CylinderMesh SpareStaff = new()
    {
        TopRadius = 0.075f, BottomRadius = 0.11f, Height = 1, RadialSegments = 6, Rings = 0,
        Material = new StandardMaterial3D { AlbedoColor = new Color("75533c"), Roughness = 0.88f },
    };

    private enum RigState { Standing, Falling, Down }

    private sealed record Canvas(Node3D Yard, Node3D Whole, Node3D Torn, string Kind);

    private readonly Ship ship;
    private readonly string kind;
    private Livery livery;
    private readonly Node3D body = new();
    private Dressed near = null!, far = null!;
    private readonly Label3D tag = new()
    {
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FixedSize = true, NoDepthTest = true,
        PixelSize = 0.00046f, FontSize = 38, OutlineSize = 8, LineSpacing = -4, Modulate = Ui.PaperLight, OutlineModulate = new Color("1f1710", 0.90f), Font = Ui.Heading,
    };
    private readonly ImmediateMesh wakeMesh = new();
    private readonly WakeTrail wake = new();
    private MeshInstance3D wakeNode = null!;
    private Vec2 before, after;
    private double headingBefore, headingAfter;
    private float swing, fill = 1, heel, sunk, set = 1;
    private bool surrendered;
    private bool dismasted;
    private bool distant;
    private float fallUntil, fallSide = 1, lastShown = float.NegativeInfinity;

    public ShipView(Ship ship, string kind, Livery livery)
    {
        this.ship = ship;
        this.kind = kind;
        this.livery = livery;
        dismasted = ship.Dismasted;
        Remember();
        Remember();
    }

    public Ship Ship => ship;
    public Vector3 TagPosition => tag.GlobalPosition;

    /// <summary>Floating name above the ship. Empty hides it.</summary>
    public string Tag { set => tag.Text = value; }
    public Color TagColour { set => tag.Modulate = value; }

    /// <summary>Changes her colours, for example when she becomes your flagship.</summary>
    public Livery Livery
    {
        get => livery;
        set
        {
            if (livery == value) return;
            livery = value;
            foreach (var dressed in (Dressed[])[near, far])
            {
                Art.Repaint(dressed.Root, "band", m => m.AlbedoColor = value.Stripe);
                Fly(dressed, surrendered ? Flags.White : value.Flag);
                PaintSails(dressed, value.CustomSail);
            }
        }
    }

    public override void _Ready()
    {
        AddChild(body);
        AddChild(tag);
        tag.Position = Vector3.Up * (float)ship.Class.Length * 1.25f;
        (near, far) = (Dress(kind), Dress($"{kind}_far"));
        far.Root.Visible = false;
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
        // A ship that was put somewhere else must not be seen flying there.
        if ((after - before).Length > 60) (before, headingBefore) = (after, headingAfter);
    }

    /// <param name="blend">0 is the previous tick and 1 is the latest.</param>
    public void Show(float blend, float clock, float waveHeight, double windFrom, double windStrength, float delta, float distance = 0)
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

        var lodLimit = Options.Now.SlowMachine ? 220f : Options.Now.ObjectDetail switch { 0 => 240f, 1 => 380f, _ => 480f };
        // A little overlap prevents a ship bobbing across the threshold from
        // alternating between two silhouettes every frame.
        distant = distant ? distance > lodLimit - 16 : distance > lodLimit + 16;
        var dressed = distant ? far : near;
        (near.Root.Visible, far.Root.Visible) = (dressed == near, dressed == far);

        ShowRig(dressed, beam, clock, delta);

        // The damaged rig sheds most of its canvas before it goes over the side.
        var canvas = dressed.Sails;
        for (var i = 0; i < canvas.Length; i++)
        {
            var goes = (float)i / canvas.Length * 0.9f;
            canvas[i].Whole.Visible = ship.Sails > goes + (i == 0 ? 0.12f : 0.06f);
            canvas[i].Torn.Visible = !canvas[i].Whole.Visible && (i == 0 || ship.Sails > goes - 0.14f);
        }

        for (var i = 0; i < 3; i++) dressed.Wrecks[i].Visible = ship.Hull < 0.72 - i * 0.24;
        if (surrendered != (ship.Fate != Fate.Afloat))
        {
            surrendered = !surrendered;
            foreach (var each in (Dressed[])[near, far]) Fly(each, surrendered ? Flags.White : livery.Flag);
        }

        if (ship.Fate == Fate.Sunk)
        {
            sunk += delta;
            body.Position = Vector3.Down * sunk * sunk * 0.6f;
            body.Rotation += new Vector3(Mathf.Min(0.5f, sunk * 0.05f), 0, Mathf.Min(0.6f, sunk * 0.08f));
        }

        Trim(canvas, side, share, clock, delta);
        dressed.Flag.Rotation = new Vector3(0, Mathf.DegToRad(180 - side) + Mathf.Sin(clock * 9) * 0.12f, 0);
        if (dressed.RigCondition == RigState.Falling)
            dressed.Flag.Basis = dressed.Rig.Basis * dressed.Flag.Basis;
        DrawWake();
    }

    private void ShowRig(Dressed dressed, float beam, float clock, float delta)
    {
        if (dismasted != ship.Dismasted)
        {
            dismasted = ship.Dismasted;
            // Full falling-mast animation plays at High object detail (ART-09).
            var animateFall = Options.Now.ObjectDetail >= 2 && !Options.Now.SlowMachine;
            var onScreen = clock - lastShown <= delta + 0.002f;
            fallUntil = dismasted && onScreen && animateFall ? clock + MastFallSeconds : clock;
            fallSide = beam < 0 ? -1 : 1;
        }
        lastShown = clock;

        var condition = !dismasted ? RigState.Standing : clock < fallUntil ? RigState.Falling : RigState.Down;
        if (dressed.RigCondition != condition)
        {
            dressed.RigCondition = condition;
            dressed.Rig.Visible = condition != RigState.Down;
            dressed.Staff.Visible = condition == RigState.Down;
            dressed.Flag.Scale = condition == RigState.Down ? Vector3.One * 0.64f : Vector3.One;
            if (condition == RigState.Standing)
            {
                dressed.Rig.Position = dressed.RigRest;
                dressed.Rig.Rotation = Vector3.Zero;
                dressed.Flag.Position = dressed.FlagRest;
            }
            else if (condition == RigState.Down)
                dressed.Flag.Position = dressed.Staff.Position + Vector3.Up * (dressed.Staff.Scale.Y * 0.5f);
        }
        if (condition != RigState.Falling) return;

        var progress = Mathf.Clamp(1 - (fallUntil - clock) / MastFallSeconds, 0, 1);
        var settle = Mathf.Max(0, (progress - 0.58f) / 0.42f);
        var length = (float)ship.Class.Length;
        // The stays pull the yards with the masts as the connected rig tips, breaks free and sinks.
        dressed.Rig.Rotation = new Vector3(-0.16f, 0, fallSide * 1.85f) * progress * progress;
        dressed.Rig.Position = dressed.RigRest + new Vector3(-fallSide * length * 0.19f, -length * 0.56f, 0) * settle * settle;
        dressed.Flag.Position = dressed.Rig.Transform * (dressed.FlagRest - dressed.RigRest);
    }

    private void Trim(Canvas[] canvas, float side, float share, float clock, float delta)
    {
        var ease = 1 - Mathf.Exp(-delta * 3);
        var filled = share < 0.05f ? 0.12f + 0.1f * Mathf.Sin(clock * 14) : 0.45f + 0.55f * share;
        fill = Mathf.Lerp(fill, filled, ease * 2);
        set = Mathf.Lerp(0.5f, 1, (float)ship.SailSet);
        // Fore-and-aft sails swing out to the side away from the wind.
        swing = Mathf.Lerp(swing, -Mathf.Sign(side) * Mathf.Remap(Mathf.Abs(side), 0, 180, 4, 78), ease);

        foreach (var (yard, whole, torn, rig) in canvas)
        {
            var turn = rig switch
            {
                "square" => Mathf.Clamp(-(side - Mathf.Sign(side) * 180) * 0.5f, -48, 48),
                "jib" => Mathf.Clamp(-swing * 0.5f, -28, 28),
                _ => -swing,
            };
            yard.Rotation = yard.Rotation with { Y = Mathf.DegToRad(turn) };
            // The sloping yard and boom have to follow their canvas as it comes in.
            if (rig == "fore") yard.Scale = new Vector3(1, set, 1);
            whole.Scale = torn.Scale = rig == "square" ? new Vector3(1, set, fill) : new Vector3(fill * (side > 0 ? -1 : 1), rig == "fore" ? 1 : set, 1);
        }
    }

    private void DrawWake()
    {
        var length = (float)ship.Class.Length;
        var heading = Mathf.RadToDeg(-Rotation.Y);
        wake.Record(new Vec2(GlobalPosition.X, GlobalPosition.Z), heading, ship.Speed, ship.Class);
        var samples = wake.RenderSamples();

        wakeMesh.ClearSurfaces();
        if (samples.Count < 2) return;
        wakeMesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        (Vector3 Left, Vector3 Middle, Vector3 Right, Color Colour)? last = null;
        for (var i = 0; i < samples.Count; i++)
        {
            var age = 1 - i / (float)(samples.Count - 1);
            var sample = samples[i];
            var across = new Vector3((float)sample.Across.X, 0, (float)sample.Across.Z);
            var half = across * (float)WakeTrail.HalfWidth(length, age);
            var middle = new Vector3((float)sample.Position.X, Swell.Top, (float)sample.Position.Z);
            var alpha = (float)WakeTrail.Alpha(age, sample.Strength);
            // Bright down the middle and nothing at the sides, so it melts into the water.
            var now = (Left: middle - half, Middle: middle, Right: middle + half, Colour: new Color(0.93f, 0.98f, 0.95f, alpha));
            if (last is { } was)
                foreach (var (from, to) in ((Vector3, Vector3)[])[(was.Left, now.Left), (was.Right, now.Right)])
                {
                    Put(from, was.Colour with { A = 0 });
                    Put(was.Middle, was.Colour);
                    Put(now.Middle, now.Colour);
                    Put(from, was.Colour with { A = 0 });
                    Put(now.Middle, now.Colour);
                    Put(to, now.Colour with { A = 0 });
                }

            last = now;
        }

        void Put(Vector3 corner, Color colour)
        {
            wakeMesh.SurfaceSetColor(colour);
            wakeMesh.SurfaceAddVertex(corner);
        }

        wakeMesh.SurfaceEnd();
    }

    /// <summary>One of the two models of a ship: the full one, and a plainer one for a distance.</summary>
    private sealed class Dressed
    {
        public required Node3D Root { get; init; }
        public required Canvas[] Sails { get; init; }
        public required Node3D Rig { get; init; }
        public required Vector3 RigRest { get; init; }
        public required MeshInstance3D Staff { get; init; }
        public required Vector3 FlagRest { get; init; }
        public RigState RigCondition { get; set; }
        public required Node3D Flag { get; init; }
        public required Node3D[] Wrecks { get; init; }
    }

    private Dressed Dress(string model)
    {
        var root = Art.Model($"ships/{model}");
        body.AddChild(root);
        Art.Repaint(root, "band", m => m.AlbedoColor = livery.Stripe);
        List<Canvas> found = [];
        for (var i = 0; root.FindChild($"Yard_{i}", owned: false) is Node3D yard; i++)
        {
            var kind = yard.GetMeta("extras").AsGodotDictionary()["kind"].AsString();
            var torn = yard.GetNode<Node3D>($"Torn_{i}");
            torn.Visible = false;
            found.Add(new Canvas(yard, yard.GetNode<Node3D>($"Sail_{i}"), torn, kind));
        }

        var flag = (Node3D)root.FindChild("Flag", owned: false);
        if (flag.GetParent() != root) flag.Reparent(root);
        var length = (float)ship.Class.Length;
        var rig = new Node3D { Position = new Vector3(0, length * 0.12f, flag.Position.Z) };
        root.AddChild(rig);
        root.FindChild("Rigging", owned: false).Reparent(rig);
        foreach (var canvas in found)
        {
            // A jib's stay gives its hinge the right angle. Keep both parts together.
            var support = canvas.Kind == "jib" ? canvas.Yard.GetParent<Node3D>() : canvas.Yard;
            support.Reparent(rig);
        }
        var staff = new MeshInstance3D
        {
            Mesh = SpareStaff,
            Position = new Vector3(0, length * 0.16f, flag.Position.Z),
            Scale = new Vector3(1, length * 0.22f, 1),
            Visible = false,
        };
        root.AddChild(staff);
        var wrecks = Enumerable.Range(0, 3).Select(i => (Node3D)root.FindChild($"Wreck_{i}", owned: false)).ToArray();
        foreach (var wreck in wrecks) wreck.Visible = false;
        var dressed = new Dressed
        {
            Root = root, Sails = [.. found], Flag = flag, FlagRest = flag.Position,
            Rig = rig, RigRest = rig.Position, Staff = staff,
            Wrecks = wrecks,
        };
        Fly(dressed, livery.Flag);
        if (livery.CustomSail is not null) PaintSails(dressed, livery.CustomSail);
        return dressed;
    }

    private static void PaintSails(Dressed dressed, Texture2D? sailArt)
    {
        foreach (var canvas in dressed.Sails)
        {
            if (sailArt is not null)
                Art.Repaint(canvas.Whole, "sail", m => (m.AlbedoTexture, m.AlbedoColor) = (sailArt, Colors.White));
            else
                foreach (var mesh in Art.Meshes(canvas.Whole))
                    for (var i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
                        if (mesh.Mesh.SurfaceGetMaterial(i) is BaseMaterial3D found && found.ResourceName == "sail")
                            mesh.SetSurfaceOverrideMaterial(i, null);
        }
    }

    private static void Fly(Dressed dressed, Texture2D flag) => Art.Repaint(dressed.Flag, "flag", m =>
        (m.AlbedoTexture, m.AlbedoColor, m.VertexColorUseAsAlbedo, m.CullMode) = (flag, Colors.White, false, BaseMaterial3D.CullModeEnum.Disabled));
}
