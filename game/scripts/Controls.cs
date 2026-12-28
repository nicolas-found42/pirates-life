using Godot;

namespace OnTheAccount.Game;

/// <summary>Every action in one place, for keyboard and controller.</summary>
public static class Controls
{
    /// <summary>Whether the player last used a controller, so the screen can name the right buttons.</summary>
    public static bool Pad { get; set; }

    /// <summary>Swaps {A}, {R1} and so on for the names printed on the connected controller.</summary>
    public static string Named(string hint)
    {
        var name = Input.GetConnectedJoypads() is [var first, ..] ? Input.GetJoyName(first) : "";
        var sony = !name.Contains("Xbox") && !name.Contains("Nintendo") && !name.Contains("Joy-Con");
        foreach (var (token, playStation, other) in Names) hint = hint.Replace(token, sony ? playStation : other);
        return hint;
    }

    private static readonly (string Token, string PlayStation, string Other)[] Names =
    [
        ("{A}", "Cross", "A"), ("{B}", "Circle", "B"), ("{X}", "Square", "X"), ("{Y}", "Triangle", "Y"),
        ("{L1}", "L1", "LB"), ("{L3}", "L3", "left stick press"), ("{R3}", "R3", "right stick press"), ("{R1}", "R1", "RB"), ("{R2}", "R2", "RT"), ("{Menu}", "Options", "Menu"), ("{View}", "Create", "View"),
    ];

    private static readonly (string Action, Key[] Keys, JoyButton[] Buttons, (JoyAxis Axis, float Way)[] Axes)[] Map =
    [
        ("helm_port", [Key.A, Key.Left], [], [(JoyAxis.LeftX, -1)]),
        ("helm_starboard", [Key.D, Key.Right], [], [(JoyAxis.LeftX, 1)]),
        ("sail_full", [Key.W, Key.Up], [JoyButton.DpadUp], []),
        ("sail_reduced", [Key.S, Key.Down], [JoyButton.DpadDown], []),
        ("camera_left", [Key.Q], [], [(JoyAxis.RightX, -1)]),
        ("camera_right", [Key.E], [], [(JoyAxis.RightX, 1)]),
        ("camera_in", [Key.Z], [], [(JoyAxis.RightY, -1)]),
        ("camera_out", [Key.X], [], [(JoyAxis.RightY, 1)]),
        ("next_ship", [Key.Tab], [JoyButton.Y], []),
        ("next_captain", [Key.Tab], [JoyButton.LeftShoulder], []),
        ("pace", [Key.P], [JoyButton.X], []),
        ("fire", [Key.Space], [JoyButton.A, JoyButton.RightShoulder], [(JoyAxis.TriggerRight, 1)]),
        ("shot_round", [Key.Key1, Key.R], [JoyButton.X], []),
        ("shot_chain", [Key.Key2, Key.C], [JoyButton.Y], []),
        ("shot_grape", [Key.Key3, Key.G], [JoyButton.B], []),
        ("choice_1", [Key.Key1], [], []),
        ("choice_2", [Key.Key2], [], []),
        ("choice_3", [Key.Key3], [], []),
        ("choice_4", [Key.Key4], [], []),
        ("figures", [Key.I], [JoyButton.X], []),
        ("again", [Key.Enter], [JoyButton.RightStick], []),
        ("chase", [Key.C], [JoyButton.LeftShoulder], []),
        ("switch_view", [Key.V], [JoyButton.B], []),
        ("tuning", [Key.T], [JoyButton.Back], []),
        ("tuning_swap", [Key.Backspace], [JoyButton.LeftStick], []),
        ("row_up", [], [JoyButton.DpadUp], []),
        ("row_down", [], [JoyButton.DpadDown], []),
        ("value_down", [], [JoyButton.DpadLeft], []),
        ("value_up", [], [JoyButton.DpadRight], []),
        ("back", [Key.Escape], [JoyButton.Start], []),
    ];

    public static void Register()
    {
        // Space fires guns, so it must never press a button that has just appeared.
        foreach (var press in InputMap.ActionGetEvents("ui_accept").OfType<InputEventKey>().Where(k => k.Keycode == Key.Space || k.PhysicalKeycode == Key.Space).ToArray())
            InputMap.ActionEraseEvent("ui_accept", press);

        // Godot gives menus the D-pad and left stick, but no button to press what they reach.
        var confirm = new InputEventJoypadButton { ButtonIndex = JoyButton.A, Device = -1 };
        if (!InputMap.ActionHasEvent("ui_accept", confirm)) InputMap.ActionAddEvent("ui_accept", confirm);

        foreach (var (action, keys, buttons, axes) in Map)
        {
            if (InputMap.HasAction(action)) continue;
            InputMap.AddAction(action, 0.2f);
            foreach (var key in keys) InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = key });
            foreach (var button in buttons) InputMap.ActionAddEvent(action, new InputEventJoypadButton { ButtonIndex = button, Device = -1 });
            foreach (var (axis, way) in axes) InputMap.ActionAddEvent(action, new InputEventJoypadMotion { Axis = axis, AxisValue = way, Device = -1 });
        }
    }
}

/// <summary>Notices which device was used last. Lives for as long as the game does.</summary>
public partial class DeviceWatch : Node
{
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Use(Input.GetConnectedJoypads().Count > 0);
    }

    public override void _Input(InputEvent input)
    {
        if (input is InputEventJoypadButton || input is InputEventJoypadMotion motion && Mathf.Abs(motion.AxisValue) > 0.5f) Use(true);
        else if (input is InputEventKey or InputEventMouseButton || input is InputEventMouseMotion moved && moved.Relative.Length() > 6) Use(false);
    }

    private static void Use(bool pad)
    {
        Controls.Pad = pad;
        Input.MouseMode = pad ? Input.MouseModeEnum.Hidden : Input.MouseModeEnum.Visible;
    }
}
