using Godot;

namespace OnTheAccount.Game;

/// <summary>A key and a controller button chosen by the player. Null leaves the ordinary one.</summary>
public sealed record Binding
{
    public string? Key { get; init; }

    /// <summary>A button such as "X", or an axis and a direction such as "LeftX-".</summary>
    public string? Pad { get; init; }
}

/// <summary>Every action in one place, for keyboard and controller.</summary>
public static class Controls
{
    /// <summary>Whether the player last used a controller, so the screen can name the right buttons.</summary>
    public static bool Pad { get; set; }

    /// <summary>Goes up whenever a control changes, so hints know to look again.</summary>
    public static int Version { get; private set; }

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
        ("{L1}", "L1", "LB"), ("{L3}", "L3", "left stick press"), ("{R3}", "R3", "right stick press"), ("{R1}", "R1", "RB"), ("{R2}", "R2", "RT"), ("{L2}", "L2", "LT"), ("{Menu}", "Options", "Menu"), ("{View}", "Create", "View"),
    ];

    private sealed record Act(string Action, Key[] Keys, JoyButton[] Buttons, (JoyAxis Axis, float Way)[] Axes);

    private static readonly Act[] Map =
    [
        new("helm_port", [Key.A, Key.Left], [], [(JoyAxis.LeftX, -1)]),
        new("helm_starboard", [Key.D, Key.Right], [], [(JoyAxis.LeftX, 1)]),
        new("sail_full", [Key.W, Key.Up], [JoyButton.DpadUp], []),
        new("sail_reduced", [Key.S, Key.Down], [JoyButton.DpadDown], []),
        new("camera_left", [Key.Q], [], [(JoyAxis.RightX, -1)]),
        new("camera_right", [Key.E], [], [(JoyAxis.RightX, 1)]),
        new("camera_in", [Key.Z], [], [(JoyAxis.RightY, -1)]),
        new("camera_out", [Key.X], [], [(JoyAxis.RightY, 1)]),
        new("next_ship", [Key.Tab], [JoyButton.Y], []),
        new("next_captain", [Key.Tab], [JoyButton.LeftShoulder], []),
        new("pace", [Key.P], [JoyButton.X], []),
        new("fire", [Key.Space], [JoyButton.A, JoyButton.RightShoulder], [(JoyAxis.TriggerRight, 1)]),
        new("shot_round", [Key.Key1, Key.R], [JoyButton.X], []),
        new("shot_chain", [Key.Key2, Key.C], [JoyButton.Y], []),
        new("shot_grape", [Key.Key3, Key.G], [JoyButton.B], []),
        new("choice_1", [Key.Key1], [], []),
        new("choice_2", [Key.Key2], [], []),
        new("choice_3", [Key.Key3], [], []),
        new("choice_4", [Key.Key4], [], []),
        new("figures", [Key.I], [JoyButton.X], []),
        new("again", [Key.Enter], [JoyButton.RightStick], []),
        new("chase", [Key.C], [JoyButton.LeftShoulder], []),
        new("switch_view", [Key.V], [JoyButton.B], []),
        new("tuning", [Key.T], [JoyButton.Back], []),
        new("tuning_swap", [Key.Backspace], [JoyButton.LeftStick], []),
        new("row_up", [], [JoyButton.DpadUp], []),
        new("row_down", [], [JoyButton.DpadDown], []),
        new("value_down", [], [JoyButton.DpadLeft], []),
        new("value_up", [], [JoyButton.DpadRight], []),
        new("target", [Key.Tab], [JoyButton.DpadRight], []),
        new("attack", [Key.F], [JoyButton.X], []),
        new("port", [Key.Enter], [JoyButton.LeftShoulder], []),
        new("chart", [Key.M], [JoyButton.Back], []),
        new("passage", [Key.H], [JoyButton.Y], []),
        new("papers", [Key.J], [JoyButton.DpadLeft], []),
        new("fleet", [Key.L], [], []),
        new("rivals", [Key.N], [], []),
        new("fort", [Key.U], [JoyButton.B], []),
        new("colours", [Key.K], [], [(JoyAxis.TriggerLeft, 1)]),
        new("detail", [Key.I], [JoyButton.RightStick], []),
        new("halt", [Key.P], [JoyButton.LeftStick], []),
        new("tab_left", [Key.Bracketleft], [JoyButton.LeftShoulder], []),
        new("tab_right", [Key.Bracketright], [JoyButton.RightShoulder], []),
        new("back", [Key.Escape], [JoyButton.Start], []),
    ];

    /// <summary>What can be changed in the options, with a name for each and when it is used.</summary>
    public static readonly (string Action, string Title, string When)[] Changeable =
    [
        ("helm_port", "Steer to port", "sailing and fighting"), ("helm_starboard", "Steer to starboard", "sailing and fighting"),
        ("sail_full", "Full sail", "sailing and fighting"), ("sail_reduced", "Reduced sail", "sailing and fighting"),
        ("fire", "Fire", "sailing and fighting"), ("shot_round", "Load round shot", "fighting"), ("shot_chain", "Load chain shot", "fighting"), ("shot_grape", "Load grape shot", "fighting"),
        ("target", "Next ship", "sailing and fighting"), ("attack", "Go after her", "sailing"), ("port", "Put into port", "sailing and fighting"),
        ("passage", "Follow chart course", "sailing"),
        ("chart", "Chart", "sailing and fighting"), ("papers", "Ship's papers", "sailing and fighting"), ("fleet", "Fleet", "sailing and fighting"),
        ("rivals", "Rival captains", "sailing and fighting"), ("fort", "Harbour defences", "sailing"),
        ("colours", "Colours", "sailing and fighting"), ("detail", "Show the figures", "everywhere"), ("halt", "Pause", "sailing and fighting"),
        ("camera_left", "Turn camera left", "sailing and fighting"), ("camera_right", "Turn camera right", "sailing and fighting"), ("camera_in", "Zoom in", "sailing and fighting"), ("camera_out", "Zoom out", "sailing and fighting"),
        ("back", "Menu", "everywhere"),
    ];

    public static void Register()
    {
        // Space fires guns, so it must never press a button that has just appeared.
        foreach (var press in InputMap.ActionGetEvents("ui_accept").OfType<InputEventKey>().Where(k => k.Keycode == Key.Space || k.PhysicalKeycode == Key.Space).ToArray())
            InputMap.ActionEraseEvent("ui_accept", press);

        // Godot gives menus the D-pad and left stick, but no button to press what they reach or to go back.
        foreach (var (action, button) in new[] { ("ui_accept", JoyButton.A), ("ui_cancel", JoyButton.B) })
        {
            var press = new InputEventJoypadButton { ButtonIndex = button, Device = -1 };
            if (!InputMap.ActionHasEvent(action, press)) InputMap.ActionAddEvent(action, press);
        }

        foreach (var act in Map) Bind(act);
        Version++;
    }

    /// <summary>Changes one key or button. Null for both goes back to the ordinary ones.</summary>
    public static void Change(string action, string? key, string? pad)
    {
        Options.Change(o =>
        {
            var now = o.Controls.GetValueOrDefault(action);
            if (key is null && pad is null) o.Controls.Remove(action);
            else o.Controls[action] = new Binding { Key = key ?? now?.Key, Pad = pad ?? now?.Pad };
        });
        Bind(Map.First(a => a.Action == action));
        Version++;
    }

    public static void ChangeNothing()
    {
        Options.Change(o => o.Controls.Clear());
        foreach (var act in Map) Bind(act);
        Version++;
    }

    private static void Bind(Act act)
    {
        if (!InputMap.HasAction(act.Action)) InputMap.AddAction(act.Action, 0.2f);
        InputMap.ActionEraseEvents(act.Action);
        var chosen = Options.Now.Controls.GetValueOrDefault(act.Action);
        if (chosen?.Key is { } key && Enum.TryParse<Key>(key, out var code)) InputMap.ActionAddEvent(act.Action, new InputEventKey { PhysicalKeycode = code });
        else foreach (var usual in act.Keys) InputMap.ActionAddEvent(act.Action, new InputEventKey { PhysicalKeycode = usual });

        if (chosen?.Pad is { } pad && FromPad(pad) is { } press)
        {
            InputMap.ActionAddEvent(act.Action, press);
            return;
        }

        foreach (var button in act.Buttons) InputMap.ActionAddEvent(act.Action, new InputEventJoypadButton { ButtonIndex = button, Device = -1 });
        foreach (var (axis, way) in act.Axes) InputMap.ActionAddEvent(act.Action, new InputEventJoypadMotion { Axis = axis, AxisValue = way, Device = -1 });
    }

    private static InputEvent? FromPad(string name) =>
        name[^1] is '+' or '-' ? Enum.TryParse<JoyAxis>(name[..^1], out var axis) ? new InputEventJoypadMotion { Axis = axis, AxisValue = name[^1] == '-' ? -1 : 1, Device = -1 } : null
            : Enum.TryParse<JoyButton>(name, out var button) ? new InputEventJoypadButton { ButtonIndex = button, Device = -1 } : null;

    /// <summary>How a press is written down in the options. Null when it is neither key nor button.</summary>
    public static (string? Key, string? Pad) Written(InputEvent input) => input switch
    {
        InputEventKey { Pressed: true, Echo: false } key => ((key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode).ToString(), null),
        InputEventJoypadButton { Pressed: true } button => (null, button.ButtonIndex.ToString()),
        InputEventJoypadMotion motion when Mathf.Abs(motion.AxisValue) > 0.7f => (null, $"{motion.Axis}{(motion.AxisValue < 0 ? '-' : '+')}"),
        _ => (null, null),
    };

    /// <summary>Actions used at the same time as this one that share its key or button.</summary>
    public static IEnumerable<string> Clashes(string action, bool pad)
    {
        var mine = Changeable.First(c => c.Action == action);
        var name = pad ? PadName(action) : KeyName(action);
        return Changeable.Where(c => c.Action != action && (c.When.Split(" and ").Intersect(mine.When.Split(" and ")).Any() || "everywhere" == c.When || "everywhere" == mine.When)
            && (pad ? PadName(c.Action) : KeyName(c.Action)) == name).Select(c => c.Title);
    }

    public static string KeyName(string action) => InputMap.ActionGetEvents(action).OfType<InputEventKey>().FirstOrDefault() is not { } key ? "none"
        : key.PhysicalKeycode switch
        {
            Key.Bracketleft => "[", Key.Bracketright => "]", Key.Escape => "Esc", Key.Key1 => "1", Key.Key2 => "2", Key.Key3 => "3", Key.Key4 => "4",
            // Letters move about between keyboard layouts, so name what is printed on this one.
            var code => OS.GetKeycodeString(DisplayServer.GetName() == "headless" ? code : DisplayServer.KeyboardGetKeycodeFromPhysical(code)),
        };

    public static string PadName(string action)
    {
        var press = InputMap.ActionGetEvents(action).FirstOrDefault(e => e is InputEventJoypadButton or InputEventJoypadMotion);
        return Named(press switch
        {
            InputEventJoypadButton button => button.ButtonIndex switch
            {
                JoyButton.A => "{A}", JoyButton.B => "{B}", JoyButton.X => "{X}", JoyButton.Y => "{Y}", JoyButton.LeftShoulder => "{L1}", JoyButton.RightShoulder => "{R1}",
                JoyButton.LeftStick => "{L3}", JoyButton.RightStick => "{R3}", JoyButton.Back => "{View}", JoyButton.Start => "{Menu}",
                JoyButton.DpadUp => "D-pad up", JoyButton.DpadDown => "D-pad down", JoyButton.DpadLeft => "D-pad left", JoyButton.DpadRight => "D-pad right", var other => other.ToString(),
            },
            InputEventJoypadMotion motion => motion.Axis switch
            {
                JoyAxis.LeftX => motion.AxisValue < 0 ? "Left stick left" : "Left stick right", JoyAxis.LeftY => motion.AxisValue < 0 ? "Left stick up" : "Left stick down",
                JoyAxis.RightX => motion.AxisValue < 0 ? "Right stick left" : "Right stick right", JoyAxis.RightY => motion.AxisValue < 0 ? "Right stick up" : "Right stick down",
                JoyAxis.TriggerLeft => "{L2}", _ => "{R2}",
            },
            _ => "none",
        });
    }

    /// <summary>Puts the present key or button in place of each [action], and names controller buttons.</summary>
    public static string Fill(string hint)
    {
        foreach (var act in Map)
            if (hint.Contains($"[{act.Action}]")) hint = hint.Replace($"[{act.Action}]", Pad ? PadName(act.Action) : KeyName(act.Action));
        return Pad ? Named(hint) : hint;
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
