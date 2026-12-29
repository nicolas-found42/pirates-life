using Godot;

namespace OnTheAccount.Game;

/// <summary>Light, haze and weather over the sea: the sun crossing the sky, moonlit nights, rain and lightning.</summary>
public partial class Sky : Node3D
{
    private readonly Godot.Environment air = new()
    {
        BackgroundMode = Godot.Environment.BGMode.Color,
        AmbientLightSource = Godot.Environment.AmbientSource.Color,
        FogEnabled = true,
        FogMode = Godot.Environment.FogModeEnum.Depth,
        TonemapMode = Godot.Environment.ToneMapper.Filmic,
    };
    private readonly DirectionalLight3D sun = new() { ShadowEnabled = true, DirectionalShadowMaxDistance = 1100, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits };
    private GpuParticles3D rain = null!;
    private float darkness, fury, clearness = 1, flash, untilFlash = 4;

    /// <summary>Raised when lightning strikes, with seconds until its thunder.</summary>
    public event Action<float>? Lightning;

    internal bool Daylight => darkness < 0.4f;
    internal float FogEnd => air.FogDepthEnd;

    public override void _Ready()
    {
        var sea = GD.Load<Shader>("res://shaders/sea.gdshader");
        foreach (var name in new[] { "ripples", "seabed", "froth" })
            sea.SetDefaultTextureParameter(name, Art.Picture($"textures/{(name == "froth" ? "foam" : name)}.jpg"));
        AddChild(new WorldEnvironment { Environment = air });
        AddChild(sun);
        rain = new GpuParticles3D
        {
            Amount = 2600, Lifetime = 0.9, Emitting = false, VisibilityAabb = new Aabb(new Vector3(-200, -120, -200), new Vector3(400, 240, 400)),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            DrawPass1 = new QuadMesh
            {
                Size = new Vector2(0.22f, 9),
                Material = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = new Color(0.8f, 0.9f, 1, 0.32f),
                    BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY, DisableFog = true,
                },
            },
            ProcessMaterial = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(170, 5, 170), Direction = Vector3.Down, Spread = 2,
                InitialVelocityMin = 130, InitialVelocityMax = 170, Gravity = Vector3.Zero,
            },
        };
        AddChild(rain);
        Show(0.3f, 0, 0, 1, Vector3.Zero, 10);
    }

    /// <param name="hour">0 to 1 from one sunrise to the next.</param>
    /// <param name="dark">0 by day and 1 at night.</param>
    /// <param name="rough">0 in fair weather and 1 in the middle of a storm.</param>
    /// <param name="sight">Share of ordinary sight left.</param>
    public void Show(float hour, float dark, float rough, float sight, Vector3 around, float delta)
    {
        var ease = 1 - Mathf.Exp(-delta * 1.8f);
        darkness = Mathf.Lerp(darkness, dark, ease);
        fury = Mathf.Lerp(fury, rough, ease);
        clearness = Mathf.Lerp(clearness, sight, ease);

        // The sun rises in the east, crosses the south and sets in the west. The moon stands still behind you.
        var day = Mathf.Clamp(hour / 0.64f, 0, 1);
        var low = Mathf.Pow(Mathf.Abs(day - 0.5f) * 2, 2.5f) * (1 - darkness);
        var height = Mathf.Lerp(Mathf.Lerp(62, 22, low), 55, darkness);
        var from = Mathf.Lerp(Mathf.Lerp(80, 280, day), 210, darkness);
        sun.RotationDegrees = new Vector3(-height, 180 - from, 0);
        sun.LightColor = new Color("fff0d2").Lerp(new Color("ffb776"), low * 0.8f).Lerp(new Color("9db9ff"), darkness);
        sun.LightEnergy = Mathf.Lerp(1.25f, 0.5f, darkness) * (1 - 0.55f * fury);

        flash = Mathf.Max(0, flash - delta * 3.5f);
        if (fury > 0.35f && (untilFlash -= delta) < 0)
        {
            untilFlash = GD.Randf() * 7 + 3;
            if (!Options.Now.CalmCamera) flash = 1;
            Lightning?.Invoke(GD.Randf() * 1.6f + 0.2f);
        }

        var haze = new Color("bfe3e6").Lerp(new Color("f3cfa4"), low * 0.7f).Lerp(new Color("8a9ea6"), fury * 0.85f).Lerp(new Color("1b3350"), darkness * 0.93f);
        air.BackgroundColor = air.FogLightColor = haze.Lerp(Colors.White, flash * 0.35f);
        air.AmbientLightColor = new Color("cfe6ee").Lerp(new Color("ffe2c0"), low * 0.5f).Lerp(new Color("6f92c8"), darkness);
        air.AmbientLightEnergy = Mathf.Lerp(0.55f, 0.62f, darkness) * (1 - 0.2f * fury) + flash * 1.1f;
        air.FogDepthBegin = Mathf.Lerp(180, 1100, Mathf.Clamp((clearness - 0.3f) / 0.7f, 0, 1));
        air.FogDepthEnd = Mathf.Lerp(900, 3600, Mathf.Clamp((clearness - 0.3f) / 0.7f, 0, 1));

        rain.Position = around + Vector3.Up * 105;
        rain.Emitting = fury > 0.12f;
        rain.AmountRatio = Mathf.Clamp(fury * 1.2f, 0.05f, 1);
    }
}
