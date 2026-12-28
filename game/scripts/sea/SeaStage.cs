using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>
/// Shows a <see cref="Sim.World"/> in 3D and feeds it the player's helm and sails. Each prototype
/// builds on this and adds its own rules, camera and display.
/// </summary>
public abstract partial class SeaStage : Node3D
{
    private readonly ShaderMaterial water = new() { Shader = GD.Load<Shader>("res://shaders/sea.gdshader") };
    private readonly Dictionary<int, ShipView> views = [];
    private readonly List<Command> pending = [];
    private MeshInstance3D sea = null!;
    private Vector2 windOffset;
    private double unspent;
    private float clock;

    protected Tuning Data { get; } = GameData.Load<Tuning>("tuning.json");
    protected Dictionary<string, ShipClass> Classes { get; } = GameData.Load<Dictionary<string, ShipClass>>("ships.json");
    protected Sim.World World { get; private set; } = null!;
    protected CameraRig Rig { get; } = new();
    protected CanvasLayer Hud { get; } = new();
    protected Ship Player => World.Ships[0];

    /// <summary>The sliders, if this prototype has any. They borrow the D-pad while open.</summary>
    protected TuningPanel? Dials { get; set; }

    /// <summary>Freezes the rules without changing their clock, for example behind a fade.</summary>
    protected bool Frozen { get; set; }

    protected static SeaData LoadSea(string name) => GameData.Load<Dictionary<string, SeaData>>("seas.json")[name];

    protected void Send(Command command) => pending.Add(command);

    public override void _Ready()
    {
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color("bfe3e6"),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color("cfe6ee"),
                AmbientLightEnergy = 0.55f,
                FogEnabled = true,
                FogMode = Godot.Environment.FogModeEnum.Depth,
                FogLightColor = new Color("bfe3e6"),
                FogDepthBegin = 1500,
                FogDepthEnd = 5500,
                TonemapMode = Godot.Environment.ToneMapper.Filmic,
            },
        });
        AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-48, -35, 0),
            LightColor = new Color("fff0d2"),
            LightEnergy = 1.25f,
            ShadowEnabled = true,
            DirectionalShadowMaxDistance = 1400,
        });
        sea = this.Add(new PlaneMesh { Size = new Vector2(12000, 12000), SubdivideDepth = 400, SubdivideWidth = 400 }, material: water);
        AddChild(Rig);
        AddChild(Hud);
    }

    /// <summary>Puts a world on stage, replacing any earlier one.</summary>
    protected void Open(Sim.World world, params (string Look, string Colour)[] looks)
    {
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

        for (var i = 0; i < world.Ships.Count; i++)
        {
            var view = new ShipView(world.Ships[i], looks[i].Look, looks[i].Colour);
            views[i] = view;
            AddChild(view);
        }

        water.SetShaderParameter("islands", world.Sea.Islands.Select(i => new Vector4((float)i.X, (float)i.Z, (float)i.Radius, (float)i.Shoal)).ToArray());
        water.SetShaderParameter("island_roughness", world.Sea.Islands.Select(i => (float)i.Roughness).ToArray());
        water.SetShaderParameter("island_count", world.Sea.Islands.Length);
    }

    protected ShipView ViewOf(Ship ship) => views[ship.Id];

    public override void _Process(double delta)
    {
        if (!Playtest.Running && Input.IsActionJustPressed("back"))
        {
            GetTree().ChangeSceneToFile("res://main.tscn");
            return;
        }

        ReadInput((float)delta);
        if (!Frozen) unspent = Math.Min(unspent + delta, 0.1);
        while (unspent >= Sim.World.TickSeconds)
        {
            unspent -= Sim.World.TickSeconds;
            Advance([.. pending]);
            pending.Clear();
            foreach (var view in views.Values) view.Remember();
            foreach (var happened in World.Events) OnEvent(happened);
            if (Frozen) unspent = 0;
        }

        var frame = (float)delta;
        clock += frame;
        var blend = (float)(unspent / Sim.World.TickSeconds);
        const float waves = 0.8f;
        foreach (var view in views.Values)
            view.Show(blend, clock, waves, World.Wind.From, World.Wind.StrengthAt(view.Ship.Position, World.Tuning.Wind), frame);

        var focus = Focus(frame);
        Rig.Follow(focus, frame);
        // Move the water in whole cells so its corners never swim under the camera.
        sea.Position = new Vector3(Mathf.Snapped(focus.X, 60), 0, Mathf.Snapped(focus.Z, 60));
        ShowWater(frame, waves);
        ShowHud(frame);
    }

    /// <summary>Runs one tick of the rules.</summary>
    protected virtual void Advance(Command[] commands) => World.Step(commands);

    /// <summary>What the camera looks at.</summary>
    protected virtual Vector3 Focus(float delta) => ViewOf(Player).Position;

    protected virtual void OnEvent(WorldEvent happened) { }

    protected abstract void ShowHud(float delta);

    protected virtual void ReadInput(float delta)
    {
        Send(new Command.SetHelm(0, Input.GetAxis("helm_port", "helm_starboard")));
        if (Controls.Pad && Dials is { Visible: true }) return;
        if (Input.IsActionJustPressed("sail_full")) Send(new Command.SetSail(0, Sail.Full));
        if (Input.IsActionJustPressed("sail_reduced")) Send(new Command.SetSail(0, Sail.Reduced));
    }

    private void ShowWater(float delta, float waves)
    {
        var to = Vec2.FromBearing(World.Wind.From + 180);
        var wind = new Vector2((float)to.X, (float)to.Z);
        windOffset += wind * (float)World.Wind.Strength * 14 * delta;
        water.SetShaderParameter("clock", clock);
        water.SetShaderParameter("wave_height", waves);
        water.SetShaderParameter("wind_to", wind);
        water.SetShaderParameter("wind_strength", World.Wind.Strength);
        water.SetShaderParameter("wind_offset", windOffset);
        water.SetShaderParameter("gusts", World.Wind.Gusts.Select(g => g.Position.ToScene((float)g.Radius)).Select(v => new Vector3(v.X, v.Z, v.Y)).ToArray());
        water.SetShaderParameter("gust_count", World.Wind.Gusts.Count);
    }
}
