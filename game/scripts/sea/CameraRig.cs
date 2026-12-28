using Godot;

namespace OnTheAccount.Game;

/// <summary>Tilted camera that follows a point. Rotates and zooms with mouse, keys or right stick.</summary>
public partial class CameraRig : Node3D
{
    private readonly Camera3D camera = new() { Fov = 42, Near = 1, Far = 9000 };
    private bool dragging;
    private float shownDistance, shownTilt, framingZoom = 1;

    public float Yaw { get; set; }
    public float Tilt { get; set; } = 48;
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

    /// <summary>Far enough back to see two ships this many metres apart.</summary>
    public static float ToSeeBoth(float gap) => Mathf.Clamp(gap * 1.5f + 90, 190, 640);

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

    public void Follow(Vector3 target, float delta)
    {
        Yaw += (Input.GetAxis("camera_left", "camera_right")) * 90 * delta;
        Zoom(1 + Input.GetAxis("camera_in", "camera_out") * delta * 1.4f);
        var ease = 1 - Mathf.Exp(-delta * 3 / EaseSeconds);
        shownDistance = Mathf.Lerp(shownDistance, Wanted, ease);
        shownTilt = Mathf.Lerp(shownTilt, Tilt, ease);

        Position = target with { Y = 0 };
        Rotation = new Vector3(0, Mathf.DegToRad(-Yaw), 0);
        var tilt = Mathf.DegToRad(shownTilt);
        camera.Position = new Vector3(0, Mathf.Sin(tilt), Mathf.Cos(tilt)) * shownDistance;
        camera.Rotation = new Vector3(-tilt, 0, 0);
    }

    private void Zoom(float by)
    {
        if (Framing is null) Distance = Mathf.Clamp(Distance * by, DistanceLimits.X, DistanceLimits.Y);
        else framingZoom = Mathf.Clamp(framingZoom * by, 0.5f, 1.8f);
    }
}
