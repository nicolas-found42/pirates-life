using Godot;
using OnTheAccount.Sim;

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
    private MeshInstance3D paleCloud = null!, darkCloud = null!;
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
        var cloud = CloudTexture();
        paleCloud = AddCloud(cloud);
        darkCloud = AddCloud(cloud);
        Options.Changed += ApplyGraphicsOptions;
        ApplyGraphicsOptions();
        Show(0.3f, 0, 0, 1, Vector3.Zero, 10);
    }

    public override void _ExitTree() => Options.Changed -= ApplyGraphicsOptions;

    private void ApplyGraphicsOptions()
    {
        var opt = Options.Now;
        air.AdjustmentEnabled = true;
        air.AdjustmentBrightness = (float)Math.Clamp(opt.Brightness, 0.5, 1.8);
        sun.ShadowEnabled = opt.Shadows && !opt.SlowMachine;
    }

    private MeshInstance3D AddCloud(Texture2D texture)
    {
        var cloud = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(2, 1) },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoTexture = texture,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                BillboardKeepScale = true,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        AddChild(cloud);
        return cloud;
    }

    /// <summary>Shows each cloud over the patch of sea its winds affect.</summary>
    public void ShowClouds(Weather? weather)
    {
        SetCloud(paleCloud, weather?.FairSquall, new Color("eff9fa"), .42f);
        SetCloud(darkCloud, weather?.Storm, new Color("596778"), .52f);
    }

    private void SetCloud(MeshInstance3D view, Storm? cloud, Color colour, float altitude)
    {
        view.Visible = cloud is { Power: > 0 };
        if (cloud is null || !view.Visible) return;
        var radius = (float)cloud.Radius;
        view.Position = cloud.Position.ToScene(radius * altitude + 22);
        view.Scale = new Vector3(radius, radius * .65f, radius);
        var light = colour.Lerp(new Color("516683"), darkness * .64f);
        ((StandardMaterial3D)view.MaterialOverride).AlbedoColor = new Color(light, (float)cloud.Power * .95f);
    }

    private static readonly (float X, float Y, float Width, float Height)[] Billows =
    [
        (-.72f, .05f, .24f, .19f), (-.54f, .13f, .33f, .28f),
        (-.25f, .02f, .32f, .39f), (-.02f, -.02f, .39f, .49f),
        (.25f, -.16f, .38f, .51f), (.52f, .04f, .34f, .35f),
        (.72f, .08f, .23f, .24f), (.89f, .14f, .10f, .14f),
    ];

    private static Texture2D CloudTexture()
    {
        const int width = 256, height = 128;
        var pixels = new byte[width * height * 4];
        var noise = new FastNoiseLite { Seed = 43171, Frequency = .047f, FractalOctaves = 4 };
        for (var row = 0; row < height; row++)
        for (var col = 0; col < width; col++)
        {
            var x = 2f * col / (width - 1) - 1;
            var y = 2f * row / (height - 1) - 1;
            var billow = 0f;
            foreach (var (cx, cy, dx, dy) in Billows)
            {
                var u = (x - cx) / dx;
                var v = (y - cy) / dy;
                billow = Mathf.Max(billow, 1 - Mathf.Sqrt(u * u + v * v));
            }
            var grain = noise.GetNoise2D(col, row);
            var edge = Mathf.SmoothStep(.0f, .23f, billow + grain * .24f - .04f);
            var shade = Mathf.Clamp(.84f - y * .29f + .16f * grain + .1f * billow, .58f, 1);
            var pixel = (row * width + col) * 4;
            pixels[pixel] = pixels[pixel + 1] = pixels[pixel + 2] = (byte)(shade * 255);
            pixels[pixel + 3] = (byte)(edge * 255);
        }
        return ImageTexture.CreateFromImage(Image.CreateFromData(width, height, false, Image.Format.Rgba8, pixels));
    }

    /// <param name="hour">0 to 1 from one sunrise to the next.</param>
    /// <param name="dark">0 by day and 1 at night.</param>
    /// <param name="rough">0 in fair weather and 1 in the middle of a storm.</param>
    /// <param name="sight">Share of ordinary sight left.</param>
    public void Show(float hour, float dark, float rough, float sight, Vector3 around, float delta, double windFrom = 90, double windStrength = 1)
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
        if (rain.ProcessMaterial is ParticleProcessMaterial material)
        {
            // World-space downwind rain slant stays consistent across overhead and chase camera switches.
            var downwind = Vec2.FromBearing(windFrom + 180);
            var slant = Mathf.Clamp((float)windStrength * (0.14f + 0.24f * fury), 0f, 0.45f);
            material.Direction = new Vector3((float)downwind.X * slant, -1f, (float)downwind.Z * slant).Normalized();
        }
    }
}
