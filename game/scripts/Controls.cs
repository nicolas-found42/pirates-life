using Godot;
using OnTheAccount.Sim;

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

    private enum Layout { PlayStation, DualSense, Letters }
    private static Layout layout;

    internal static void UseController(string name)
    {
        bool Has(string part) => name.Contains(part, StringComparison.OrdinalIgnoreCase);
        var next = Has("DualSense") || Has("PS5 Controller") ? Layout.DualSense
            : Has("Xbox") || Has("Nintendo") || Has("Joy-Con") ? Layout.Letters
            : Layout.PlayStation;
        if (layout == next) return;
        layout = next;
        Version++;
    }

    /// <summary>Use the symbols on a DualSense. Keep the spoken names beside them when assigning controls.</summary>
    public static string Named(string hint, bool describe = false)
    {
        foreach (var (token, playStation, other, symbol) in Names)
        {
            if (!hint.Contains(token)) continue;
            var label = layout == Layout.Letters ? other : playStation;
            if (layout == Layout.DualSense && symbol is not null)
                label = describe ? $"{symbol}  {playStation}" : symbol;
            hint = hint.Replace(token, label);
        }
        return hint;
    }

    private static readonly (string Token, string PlayStation, string Other, string? Symbol)[] Names =
    [
        ("{A}", "Cross", "A", "✕"), ("{B}", "Circle", "B", "○"),
        ("{X}", "Square", "X", "□"), ("{Y}", "Triangle", "Y", "△"),
        ("{L1}", "L1", "LB", null), ("{R1}", "R1", "RB", null),
        ("{L2}", "L2", "LT", null), ("{R2}", "R2", "RT", null),
        ("{L3}", "L3", "left stick press", null), ("{R3}", "R3", "right stick press", null),
        ("{Menu}", "Options", "Menu", null), ("{View}", "Create", "View", null),
    ];

    private sealed record Act(string Action, string[] Keys, JoyButton[] Buttons, (JoyAxis Axis, float Way)[] Axes);

    private static readonly Act[] Map =
    [
        new("helm_port", ["A", "Left"], [], [(JoyAxis.LeftX, -1)]),
        new("helm_starboard", ["D", "Right"], [], [(JoyAxis.LeftX, 1)]),
        new("sail_full", ["W", "Up"], [JoyButton.DpadUp], []),
        new("sail_reduced", ["S", "Down"], [JoyButton.DpadDown], []),
        new("camera_left", ["Q"], [], [(JoyAxis.RightX, -1)]),
        new("camera_right", ["E"], [], [(JoyAxis.RightX, 1)]),
        new("camera_in", ["Z"], [], [(JoyAxis.RightY, -1)]),
        new("camera_out", ["X"], [], [(JoyAxis.RightY, 1)]),
        new("chase_camera", ["V"], [JoyButton.RightShoulder], []),
        new("next_ship", ["Tab"], [JoyButton.Y], []),
        new("next_captain", ["Tab"], [JoyButton.LeftShoulder], []),
        new("pace", ["P"], [JoyButton.X], []),
        new("fire", ["Space"], [JoyButton.A], [(JoyAxis.TriggerRight, 1)]),
        new("shot_round", ["Key1", "R"], [JoyButton.X], []),
        new("shot_chain", ["Key2", "C"], [JoyButton.Y], []),
        new("shot_grape", ["Key3", "G"], [JoyButton.B], []),
        new("choice_1", ["Key1"], [], []),
        new("choice_2", ["Key2"], [], []),
        new("choice_3", ["Key3"], [], []),
        new("choice_4", ["Key4"], [], []),
        new("figures", ["I"], [JoyButton.X], []),
        new("again", ["Enter"], [JoyButton.RightStick], []),
        new("chase", ["C"], [JoyButton.LeftShoulder], []),
        new("switch_view", ["V"], [JoyButton.B], []),
        new("tuning", ["T"], [JoyButton.Back], []),
        new("tuning_swap", ["Backspace"], [JoyButton.LeftStick], []),
        new("row_up", [], [JoyButton.DpadUp], []),
        new("row_down", [], [JoyButton.DpadDown], []),
        new("value_down", [], [JoyButton.DpadLeft], []),
        new("value_up", [], [JoyButton.DpadRight], []),
        new("target", ["Tab"], [JoyButton.DpadRight], []),
        new("attack", ["F"], [JoyButton.X], []),
        new("port", ["Enter"], [JoyButton.LeftShoulder], []),
        new("chart", ["M"], [JoyButton.Back], []),
        new("passage", ["H"], [JoyButton.Y], []),
        new("papers", ["J"], [JoyButton.DpadLeft], []),
        new("logbook", ["F4"], [], []),
        new("treasure", ["F5"], [], []),
        new("encyclopedia", ["F8"], [], []),
        new("quest_log", ["F11"], [], []),
        new("quick_save", ["Shift+S"], [], []),
        new("quick_load", ["Shift+L"], [], []),
        new("fleet", ["L"], [], []),
        new("rivals", ["N"], [], []),
        new("fort", ["U"], [JoyButton.B], []),
        new("colours", ["K"], [], [(JoyAxis.TriggerLeft, 1)]),
        new("detail", ["I"], [JoyButton.RightStick], []),
        new("halt", ["P"], [JoyButton.LeftStick], []),
        new("tab_left", ["Bracketleft"], [JoyButton.LeftShoulder], []),
        new("tab_right", ["Bracketright"], [JoyButton.RightShoulder], []),
        new("back", ["Escape"], [JoyButton.Start], []),
    ];

    /// <summary>What can be changed in the options, with a name for each and when it is used.</summary>
    public static readonly (string Action, string Title, string When)[] Changeable =
    [
        ("helm_port", "Steer to port", "sailing and fighting"), ("helm_starboard", "Steer to starboard", "sailing and fighting"),
        ("sail_full", "Full sail", "sailing and fighting"), ("sail_reduced", "Reduced sail", "sailing and fighting"),
        ("fire", "Fire", "sailing and fighting"), ("shot_round", "Load round shot", "fighting"), ("shot_chain", "Load chain shot", "fighting"), ("shot_grape", "Load grape shot", "fighting"),
        ("target", "Next ship", "sailing and fighting"), ("attack", "Go after her", "sailing"), ("port", "Put into port", "sailing and fighting"),
        ("passage", "Follow chart course", "sailing"),
        ("chart", "Chart", "sailing and fighting"), ("papers", "Ship's papers", "sailing and fighting"),
        ("logbook", "Captain's log", "sailing"), ("treasure", "Active treasure", "sailing"),
        ("encyclopedia", "Pirate-o-pedia", "sailing and fighting"), ("quest_log", "Quest log", "sailing"),
        ("quick_save", "Quick-save", "sailing"), ("quick_load", "Quick-load", "sailing"),
        ("fleet", "Fleet", "sailing and fighting"), ("rivals", "Rival captains", "sailing and fighting"), ("fort", "Harbour defences", "sailing"),
        ("colours", "Colours", "sailing and fighting"), ("chase_camera", "Chase camera", "sailing and fighting"),
        ("detail", "Show the figures", "sailing and fighting"), ("halt", "Pause", "sailing and fighting"),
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
        Options.Change(o =>
        {
            o.Controls.Clear();
            o.CompactKeyboard = false;
        });
        foreach (var act in Map) Bind(act);
        Version++;
    }

    public static void UseKeyboard(bool compact)
    {
        Options.Change(o => o.CompactKeyboard = compact);
        foreach (var act in Map) Bind(act);
        Version++;
    }

    private static string[] LayoutDefaults(Act act, bool compact) => compact ? act.Action switch
    {
        "logbook" => ["Shift+O"],
        "treasure" => ["Shift+T"],
        "encyclopedia" => ["Shift+P"],
        "quest_log" => ["Shift+J"],
        "port" => ["B"],
        "shot_round" => ["R"],
        "shot_chain" => ["C"],
        "shot_grape" => ["G"],
        _ => act.Keys,
    } : act.Keys;

    private static string[] KeysFor(Act act, bool compact)
    {
        if (Options.Now.Controls.GetValueOrDefault(act.Action)?.Key is { } key && ParseKeyEvent(key) is not null) return [key];
        return LayoutDefaults(act, compact);
    }

    public static IEnumerable<string> KeyboardPreview(bool compact)
    {
        var entries = Changeable
            .Select(c =>
            {
                var act = Map.First(a => a.Action == c.Action);
                return new ControlLayoutEntry(c.Action, c.Title, c.When, LayoutDefaults(act, false), LayoutDefaults(act, true));
            })
            .ToArray();
        var custom = Options.Now.Controls
            .Where(kv => kv.Value.Key is { } key && ParseKeyEvent(key) is not null)
            .ToDictionary(kv => kv.Key, kv => kv.Value.Key);
        return ControlLayoutPreview.Build(compact, entries, custom).Select(line => line.Format());
    }

    private static bool Overlap(string a, string b)
    {
        if (a == b) return false;
        var mine = Changeable.FirstOrDefault(c => c.Action == a).When;
        var other = Changeable.FirstOrDefault(c => c.Action == b).When;
        return mine is not null && other is not null && (mine == "everywhere" || other == "everywhere"
            || mine.Split(" and ").Intersect(other.Split(" and ")).Any());
    }

    private static void Bind(Act act)
    {
        if (!InputMap.HasAction(act.Action)) InputMap.AddAction(act.Action, 0.2f);
        InputMap.ActionEraseEvents(act.Action);
        var chosen = Options.Now.Controls.GetValueOrDefault(act.Action);
        foreach (var spec in KeysFor(act, Options.Now.CompactKeyboard))
            if (ParseKeyEvent(spec) is { } keyEvent) InputMap.ActionAddEvent(act.Action, keyEvent);

        if (chosen?.Pad is { } pad && FromPad(pad) is { } press)
        {
            InputMap.ActionAddEvent(act.Action, press);
            return;
        }

        foreach (var button in act.Buttons) InputMap.ActionAddEvent(act.Action, new InputEventJoypadButton { ButtonIndex = button, Device = -1 });
        foreach (var (axis, way) in act.Axes) InputMap.ActionAddEvent(act.Action, new InputEventJoypadMotion { Axis = axis, AxisValue = way, Device = -1 });
    }

    private static InputEventKey? ParseKeyEvent(string spec)
    {
        var (keyName, shift) = KeyBindingFormat.Parse(spec);
        return Enum.TryParse<Key>(keyName, ignoreCase: true, out var code)
            ? new InputEventKey { PhysicalKeycode = code, ShiftPressed = shift }
            : null;
    }

    private static InputEvent? FromPad(string name) =>
        string.IsNullOrEmpty(name) ? null : name[^1] is '+' or '-' ? Enum.TryParse<JoyAxis>(name[..^1], out var axis) ? new InputEventJoypadMotion { Axis = axis, AxisValue = name[^1] == '-' ? -1 : 1, Device = -1 } : null
            : Enum.TryParse<JoyButton>(name, out var button) ? new InputEventJoypadButton { ButtonIndex = button, Device = -1 } : null;

    /// <summary>How a press is written down in the options (preserving Shift modifier for UI-10). Null when it is neither key nor button.</summary>
    public static (string? Key, string? Pad) Written(InputEvent input)
    {
        if (input is InputEventKey { Pressed: true, Echo: false } key)
        {
            var code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
            if (code is Key.Shift or Key.Ctrl or Key.Alt or Key.Meta) return (null, null);
            return (KeyBindingFormat.Format(code.ToString(), key.ShiftPressed), null);
        }
        return input switch
        {
            InputEventJoypadButton { Pressed: true } button => (null, button.ButtonIndex.ToString()),
            InputEventJoypadMotion motion when Mathf.Abs(motion.AxisValue) > 0.7f => (null, $"{motion.Axis}{(motion.AxisValue < 0 ? '-' : '+')}"),
            _ => (null, null),
        };
    }

    /// <summary>Actions used at the same time as this one that share its key or button.</summary>
    public static IEnumerable<string> Clashes(string action, bool pad)
    {
        var bindings = InputMap.ActionGetEvents(action).Where(e => pad ? e is InputEventJoypadButton or InputEventJoypadMotion : e is InputEventKey).ToArray();
        if (bindings.Length == 0) return [];
        return Changeable.Where(c => Overlap(action, c.Action) &&
            InputMap.ActionGetEvents(c.Action).Any(other => bindings.Any(e => e.IsMatch(other, exactMatch: true)))).Select(c => c.Title);
    }

    public static string KeyName(string action)
    {
        if (InputMap.ActionGetEvents(action).OfType<InputEventKey>().FirstOrDefault() is not { } key) return "none";
        var baseName = key.PhysicalKeycode switch
        {
            Key.Bracketleft => "[", Key.Bracketright => "]", Key.Escape => "Esc", Key.Key1 => "1", Key.Key2 => "2", Key.Key3 => "3", Key.Key4 => "4",
            var code => OS.GetKeycodeString(DisplayServer.GetName() == "headless" ? code : DisplayServer.KeyboardGetKeycodeFromPhysical(code)),
        };
        return KeyBindingFormat.Format(baseName, key.ShiftPressed);
    }

    public static string PadName(string action, bool describe = false)
    {
        var (left, right, up, down) = layout == Layout.DualSense
            ? ("←", "→", "↑", "↓") : ("left", "right", "up", "down");

        var press = InputMap.ActionGetEvents(action).FirstOrDefault(e => e is InputEventJoypadButton or InputEventJoypadMotion);
        return Named(press switch
        {
            InputEventJoypadButton button => button.ButtonIndex switch
            {
                JoyButton.A => "{A}", JoyButton.B => "{B}", JoyButton.X => "{X}", JoyButton.Y => "{Y}", JoyButton.LeftShoulder => "{L1}", JoyButton.RightShoulder => "{R1}",
                JoyButton.LeftStick => "{L3}", JoyButton.RightStick => "{R3}", JoyButton.Back => "{View}", JoyButton.Start => "{Menu}",
                JoyButton.DpadUp => $"D-pad {up}", JoyButton.DpadDown => $"D-pad {down}",
                JoyButton.DpadLeft => $"D-pad {left}", JoyButton.DpadRight => $"D-pad {right}",
                var other => other.ToString(),
            },
            InputEventJoypadMotion motion => motion.Axis switch
            {
                JoyAxis.LeftX => $"Left stick {(motion.AxisValue < 0 ? left : right)}",
                JoyAxis.LeftY => $"Left stick {(motion.AxisValue < 0 ? up : down)}",
                JoyAxis.RightX => $"Right stick {(motion.AxisValue < 0 ? left : right)}",
                JoyAxis.RightY => $"Right stick {(motion.AxisValue < 0 ? up : down)}",
                JoyAxis.TriggerLeft => "{L2}", _ => "{R2}",
            },
            _ => "none",
        }, describe);
    }

    /// <summary>True on the frame an action is pressed with exact modifier match so Shift+Key bindings never trigger unshifted actions (UI-10).</summary>
    public static bool JustPressed(string action) => Input.IsActionJustPressed(action, exactMatch: true);

    /// <summary>Continuous [-1, 1] axis using exact modifier matching so Shift+Key bindings never leak into helm or camera axes (UI-10).</summary>
    public static float Axis(string negative, string positive) =>
        Input.GetActionStrength(positive, exactMatch: true) - Input.GetActionStrength(negative, exactMatch: true);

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
    private int active = -1;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Input.JoyConnectionChanged += Connection;
        Select(Input.GetConnectedJoypads().FirstOrDefault(-1));
        Use(active >= 0);
    }

    public override void _ExitTree() => Input.JoyConnectionChanged -= Connection;

    private void Connection(long device, bool connected)
    {
        if (connected && active < 0) Select((int)device);
        if (!connected && active == device)
        {
            Select(Input.GetConnectedJoypads().FirstOrDefault(id => id != device, -1));
            if (active < 0) Use(false);
        }
    }

    private void Select(int device)
    {
        active = device;
        Controls.UseController(active >= 0 ? Input.GetJoyName(active) : "");
    }

    public override void _Input(InputEvent input)
    {
        if (input is InputEventJoypadButton { Pressed: true } || input is InputEventJoypadMotion motion && Mathf.Abs(motion.AxisValue) > 0.5f)
        {
            if (active != input.Device) Select(input.Device);
            Use(true);
        }
        else if (input is InputEventKey or InputEventMouseButton || input is InputEventMouseMotion moved && moved.Relative.Length() > 6) Use(false);
    }

    private static void Use(bool pad)
    {
        Controls.Pad = pad;
        Input.MouseMode = pad ? Input.MouseModeEnum.Hidden : Input.MouseModeEnum.Visible;
    }
}
