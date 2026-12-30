using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>
/// Shows a <see cref="Sim.World"/> in 3D and feeds it the player's helm and sails. The career and each prototype
/// build on this and add their own rules, camera and display.
/// </summary>
public abstract partial class SeaStage : Node3D
{
    private readonly ShaderMaterial water = new() { Shader = GD.Load<Shader>("res://shaders/sea.gdshader") };
    private readonly Dictionary<int, ShipView> views = [];
    private readonly List<Command> pending = [];
    private readonly Dictionary<string, Town> towns = [];
    private Land? land;
    private Func<string, Nation>? flag;
    private Vec2? lastSurvey;
    private (string Look, Livery Livery)[] looks = [];
    private MeshInstance3D sea = null!;
    private Vector2 windOffset;
    private double unspent;

    protected static Tuning Data => Feeling.Now.Tuning;
    protected static IReadOnlyDictionary<string, ShipClass> Classes => Feeling.Now.Ships;
    protected Sim.World World { get; private set; } = null!;
    protected CameraRig Rig { get; } = new();
    protected Sky Sky { get; } = new();
    protected CanvasLayer Hud { get; } = new();
    protected Ship Player => World.Player;

    /// <summary>Seconds since the scene opened, for everything that sways.</summary>
    protected float Clock { get; private set; }

    /// <summary>The sliders, if this prototype has any. They borrow the D-pad while open.</summary>
    protected TuningPanel? Dials { get; set; }

    /// <summary>Freezes the rules without changing their clock, for example behind a fade or a menu.</summary>
    protected bool Frozen { get; set; }

    protected static SeaData LoadSea(string name) => GameData.Load<Dictionary<string, SeaData>>("seas.json")[name];

    protected void Send(Command command) => pending.Add(command);

    public override void _Ready()
    {
        AddChild(Sky);
        sea = this.Add(new PlaneMesh { Size = new Vector2(12000, 12000), SubdivideDepth = SeaDivisions(), SubdivideWidth = SeaDivisions() }, material: water);
        sea.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        AddChild(Rig);
        AddChild(Hud);
        Options.Changed += ApplySeaQuality;
    }

    public override void _ExitTree() => Options.Changed -= ApplySeaQuality;

    private static int SeaDivisions() => Options.Now.SlowMachine ? 96 : Options.Now.WaterDetail switch { 0 => 96, 1 => 200, _ => 400 };

    private void ApplySeaQuality()
    {
        if (sea?.Mesh is PlaneMesh plane)
        {
            var div = SeaDivisions();
            plane.SubdivideDepth = div;
            plane.SubdivideWidth = div;
        }
    }

    /// <summary>Puts a world on stage, replacing any earlier one. Looks are for its ships, in order.</summary>
    protected void Open(Sim.World world, params (string Look, string Colour)[] ships)
    {
        looks = [.. ships.Select((s, i) => (s.Look, new Livery(new Color(s.Colour), i == 0 ? Flags.Yours : Flags.Of(Nation.England))))];
        foreach (var child in GetChildren())
            if (child is ShipView || child.HasMeta("island")) child.QueueFree();
        views.Clear();
        pending.Clear();
        World = world;

        foreach (var data in world.Sea.Islands)
        {
            var island = Shapes.Island(data);
            island.SetMeta("island", true);
            AddChild(island);
        }

        MeetShips();
        water.SetShaderParameter("islands", world.Sea.Islands.Select(i => new Vector4((float)i.X, (float)i.Z, (float)i.Radius, (float)i.Shoal)).ToArray());
        water.SetShaderParameter("island_roughness", world.Sea.Islands.Select(i => (float)i.Roughness).ToArray());
        water.SetShaderParameter("island_count", world.Sea.Islands.Length);
    }

    /// <summary>Raises the land of a chart, builds its towns and colours the water by its depths.</summary>
    private Func<string, bool>? townActive;

    protected void Raise(Chart chart, Func<string, Nation> nation, Func<string, bool>? active = null)
    {
        var pixels = new byte[chart.Columns * chart.Rows * 2 * sizeof(float)];
        var values = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(pixels.AsSpan());
        for (var i = 0; i < chart.Shore.Length; i++)
            (values[2 * i], values[2 * i + 1]) = (chart.Shore[i], chart.Shoal[i]);
        var depths = Image.CreateFromData(chart.Columns, chart.Rows, false, Image.Format.Rgf, pixels);
        water.SetShaderParameter("chart", ImageTexture.CreateFromImage(depths));
        water.SetShaderParameter("chart_origin", new Vector2((float)chart.Left, (float)chart.Top));
        water.SetShaderParameter("chart_cell", Chart.Cell);
        water.SetShaderParameter("charted", true);

        land = new Land(chart, World);
        flag = nation;
        townActive = active;
        AddChild(land);
        AddChild(new Wildlife(chart, World, Sky));
        SurveyTowns();
    }

    // The furthest visible buildings are 1,500 m away. Keep an extra band loaded
    // so doubling back across a boundary never rebuilds the town every frame.
    private void SurveyTowns()
    {
        if (land is null || flag is null || World.Sea.Chart is not { } chart) return;
        var at = Player.Position;
        if (lastSurvey is { } last && (at - last).Length < 64) return;
        lastSurvey = at;
        foreach (var (key, harbour) in chart.Map.Harbours)
        {
            if (townActive is not null && !townActive(key)) continue;
            var range = (harbour.Town() - at).Length;
            if (range > 2600 && towns.Remove(key, out var gone)) gone.QueueFree();
            if (range > 2100 || towns.ContainsKey(key)) continue;
            var town = new Town(harbour, flag(key), chart, land);
            towns.Add(key, town);
            AddChild(town);
        }
    }

    /// <summary>What a ship looks like: her model and her colours.</summary>
    protected virtual (string Look, Livery Livery) LookOf(Ship ship) => looks[ship.Id];

    protected ShipView ViewOf(Ship ship) => views[ship.Id];

    /// <summary>How well a ship can be seen, from 0 to 1.</summary>
    protected virtual float SeenFrom(Ship ship) => 1;

    /// <summary>Puts new ships on stage and takes away those that have gone.</summary>
    private void MeetShips()
    {
        foreach (var gone in views.Keys.Where(id => World.Find(id) is null).ToArray())
        {
            views[gone].QueueFree();
            views.Remove(gone);
        }

        foreach (var ship in World.Ships)
        {
            if (ship.IsBattery) continue; // The fixed emplacement has its own shore model.
            if (views.TryGetValue(ship.Id, out var known) && known.Ship == ship) continue;
            known?.QueueFree();
            var (look, livery) = LookOf(ship);
            AddChild(views[ship.Id] = new ShipView(ship, look, livery));
        }
    }

    protected virtual int TravelPace => 1;

    public override void _Process(double delta)
    {
        if (Leaving()) return;
        ReadInput((float)delta);
        if (!Frozen) unspent = Math.Min(unspent + delta * TravelPace, 0.15);
        else unspent = 0;
        while (unspent >= Sim.World.TickSeconds)
        {
            unspent -= Sim.World.TickSeconds;
            Advance([.. pending]);
            pending.Clear();
            MeetShips();
            foreach (var view in views.Values) view.Remember();
            foreach (var happened in World.Events.ToArray()) OnEvent(happened);
            if (Frozen) unspent = 0;
        }

        if (Frozen) MeetShips();
        var frame = (float)delta;
        Clock += frame;
        var blend = Frozen ? 1 : (float)(unspent / Sim.World.TickSeconds);
        var fury = (float)(World.Weather?.Fury(Player.Position) ?? 0);
        Swell.Now = Mathf.Lerp(Swell.Now, 0.8f + 1.5f * fury, 1 - Mathf.Exp(-frame));
        foreach (var view in views.Values)
        {
            view.Visible = SeenFrom(view.Ship) > 0;
            if (view.Visible)
                view.Show(blend, Clock, Swell.Now, World.Wind.From, World.WindAt(view.Ship.Position), frame, view.Position.DistanceTo(Rig.Eye));
        }

        var focus = Focus(frame);
        Rig.Follow(focus, frame, (float)Player.Heading);
        // Move the water in whole cells so its corners never swim under the camera.
        sea.Position = new Vector3(Mathf.Snapped(focus.X, 60), 0, Mathf.Snapped(focus.Z, 60));
        Sky.Show((float)(World.Weather?.Hour ?? 0.32), (float)(World.Weather?.Darkness ?? 0), fury, (float)World.Clearness, focus, frame, World.Wind.From, World.WindAt(Player.Position));
        Sky.ShowClouds(World.Weather);
        Rig.Horizon(Sky.FogEnd);
        SurveyTowns();
        foreach (var (key, town) in towns) town.Fly(World.Wind.From, Clock, Player.Position, flag!(key));
        ShowWater(frame);
        ShowHud(frame);
    }

    /// <summary>Goes back to the menu when asked. True when the scene is over.</summary>
    protected virtual bool Leaving()
    {
        if (Playtest.Running || !Controls.JustPressed("back")) return false;
        GetTree().ChangeSceneToFile("res://main.tscn");
        return true;
    }

    /// <summary>Runs one tick of the rules.</summary>
    protected virtual void Advance(Command[] commands) => World.Step(commands);

    /// <summary>What the camera looks at.</summary>
    protected virtual Vector3 Focus(float delta) => ViewOf(Player).Position;

    protected virtual void OnEvent(WorldEvent happened) { }

    protected abstract void ShowHud(float delta);

    protected virtual float ExtraHelm => 0f;

    protected virtual void ReadInput(float delta)
    {
        var helm = Mathf.Clamp(Controls.Axis("helm_port", "helm_starboard") + ExtraHelm, -1f, 1f);
        Send(new Command.SetHelm(Player.Id, helm));
        if (Controls.Pad && Dials is { Visible: true }) return;
        if (Controls.JustPressed("sail_full")) Send(new Command.SetSail(Player.Id, Sail.Full));
        if (Controls.JustPressed("sail_reduced")) Send(new Command.SetSail(Player.Id, Sail.Reduced));
    }

    private void ShowWater(float delta)
    {
        var to = Vec2.FromBearing(World.Wind.From + 180);
        var wind = new Vector2((float)to.X, (float)to.Z);
        var strength = World.WindAt(Player.Position);
        windOffset += wind * (float)strength * 14 * delta;
        water.SetShaderParameter("clock", Clock);
        water.SetShaderParameter("wave_height", Swell.Now);
        water.SetShaderParameter("wind_to", wind);
        water.SetShaderParameter("wind_strength", strength);
        water.SetShaderParameter("wind_offset", windOffset);
        water.SetShaderParameter("gusts", World.Wind.Gusts.Select(g => g.Position.ToScene((float)g.Radius)).Select(v => new Vector3(v.X, v.Z, v.Y)).ToArray());
        water.SetShaderParameter("gust_count", World.Wind.Gusts.Count);
        water.SetShaderParameter("storm", World.Weather?.Storm is { } storm ? new Vector4((float)storm.Position.X, (float)storm.Position.Z, (float)storm.Radius, (float)storm.Power) : Vector4.Zero);
    }
}
