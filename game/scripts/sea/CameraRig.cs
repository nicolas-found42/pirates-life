using Godot;

namespace OnTheAccount.Game;

/// <summary>Tilted camera that follows a point. Rotates and zooms with mouse, keys or right stick.</summary>
public partial class CameraRig : Node3D
{
    private readonly Camera3D camera = new() { Fov = 42, Near = 2, Far = 6000 };
    private bool dragging;
    private float shownDistance, shownTilt, framingZoom = 1, shake;

    public float Yaw { get; set; }
    public float Tilt { get; set; } = 48;
    public bool ChaseMode { get; set; }
    public float FocusHeight { get; set; }
    public float Distance { get; set; } = 210;
    public Vector2 DistanceLimits { get; set; } = new(70, 700);

    /// <summary>A distance chosen by the scene, such as one that fits both ships. Zooming then scales it.</summary>
    public float? Framing { get; set; }

    /// <summary>Seconds to ease to a new tilt or distance.</summary>
    public float EaseSeconds { get; set; } = 0.35f;

    public override void _Ready()
    {
        AddChild(camera);
        camera.MakeCurrent();
        Snap();
    }

    public Vector3 Eye => camera.IsInsideTree() ? camera.GlobalPosition : Vector3.Zero;
    public Vector2 OnScreen(Vector3 point) => camera.UnprojectPosition(point);

    // Only cull scenery past the end of the fog. Leave room for the last shadow cascade.
    public void Horizon(float fogEnd)
    {
        var limit = Mathf.Max(1200, Mathf.Ceil(fogEnd / 100) * 100 + 100);
        if (camera.Far != limit) camera.Far = limit;
    }

    /// <summary>Far enough back to see two ships this many metres apart.</summary>
    public static float ToSeeBoth(float gap) => Mathf.Clamp(gap * 1.5f + 90, 190, 640);

    /// <summary>The same for a camera that looks at the point between them. The screen is wider than it is high, so it matters which way they lie.</summary>
    public float ToSeeBoth(Vector3 gap)
    {
        gap = gap.Rotated(Vector3.Up, Mathf.DegToRad(Yaw));
        return Mathf.Clamp(Mathf.Max(Mathf.Abs(gap.Z) * 1.75f, Mathf.Abs(gap.X) * 1.2f) + 75, 175, 1000);
    }

    /// <summary>Shakes for a moment, unless the player asked for a calm camera.</summary>
    public void Jolt(float much)
    {
        if (!Options.Now.CalmCamera) shake = Mathf.Max(shake, much);
    }

    public void Snap() => (shownDistance, shownTilt) = (Wanted, Tilt);

    private float Wanted => Framing is { } framing ? framing * framingZoom : Distance;

    public override void _UnhandledInput(InputEvent input)
    {
        switch (input)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Right } button: dragging = button.Pressed; break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp, Pressed: true }: Zoom(0.9f); break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelDown, Pressed: true }: Zoom(1.1f); break;
            case InputEventPanGesture pan: Zoom(1 + pan.Delta.Y * 0.04f); break;
            case InputEventMagnifyGesture pinch: Zoom(1 / pinch.Factor); break;
            case InputEventMouseMotion motion when dragging:
                Yaw -= motion.Relative.X * 0.3f;
                Tilt = Mathf.Clamp(Tilt + motion.Relative.Y * 0.2f, 18, 80);
                break;
        }
    }

    public void Follow(Vector3 target, float delta, float? chaseHeading = null)
    {
        if (ChaseMode && chaseHeading is { } heading)
        {
            var diff = Mathf.Wrap(heading - Yaw, -180f, 180f);
            Yaw += diff * (1 - Mathf.Exp(-delta * 4.5f));
        }
        else
        {
            Yaw += (Input.GetAxis("camera_left", "camera_right")) * 90 * delta;
        }
        Zoom(1 + Input.GetAxis("camera_in", "camera_out") * delta * 1.4f);
        // A calm camera still has to move, but slowly enough that nothing sweeps past.
        var ease = 1 - Mathf.Exp(-delta * 3 / (Options.Now.CalmCamera ? 2.5f : EaseSeconds));
        shake = Mathf.Max(0, shake - delta * 2.2f);
        shownDistance = Mathf.Lerp(shownDistance, Wanted, ease);
        var desiredTilt = ChaseMode ? 24f : Tilt;
        shownTilt = Mathf.Lerp(shownTilt, desiredTilt, ease);

        Position = target with { Y = FocusHeight };
        Rotation = new Vector3(0, Mathf.DegToRad(-Yaw), 0);
        var tilt = Mathf.DegToRad(shownTilt);
        camera.Position = new Vector3(0, Mathf.Sin(tilt), Mathf.Cos(tilt)) * shownDistance;
        camera.Rotation = new Vector3(-tilt, 0, 0);
        if (shake > 0) camera.Position += new Vector3(GD.Randf() - 0.5f, GD.Randf() - 0.5f, 0) * shake * shake * shownDistance * 0.03f;
    }

    private void Zoom(float by)
    {
        if (Framing is null) Distance = Mathf.Clamp(Distance * by, DistanceLimits.X, DistanceLimits.Y);
        else framingZoom = Mathf.Clamp(framingZoom * by, 0.5f, 1.8f);
    }
}
