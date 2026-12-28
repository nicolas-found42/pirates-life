using Godot;

namespace OnTheAccount.Game;

/// <summary>Every action in one place, for keyboard and controller.</summary>
public static class Controls
{
    private static readonly (string Action, Key[] Keys, JoyButton[] Buttons, (JoyAxis Axis, float Way)[] Axes)[] Map =
    [
        ("helm_port", [Key.A, Key.Left], [], [(JoyAxis.LeftX, -1)]),
        ("helm_starboard", [Key.D, Key.Right], [], [(JoyAxis.LeftX, 1)]),
        ("sail_full", [Key.W, Key.Up], [JoyButton.DpadUp], []),
        ("sail_reduced", [Key.S, Key.Down], [JoyButton.DpadDown], []),
        ("camera_left", [Key.Q], [], [(JoyAxis.RightX, -1)]),
        ("camera_right", [Key.E], [], [(JoyAxis.RightX, 1)]),
        ("camera_in", [Key.R], [], [(JoyAxis.RightY, -1)]),
        ("camera_out", [Key.F], [], [(JoyAxis.RightY, 1)]),
        ("next_ship", [Key.Tab], [JoyButton.Y], []),
        ("pace", [Key.P], [JoyButton.X], []),
        ("fire", [Key.Space], [JoyButton.RightShoulder], [(JoyAxis.TriggerRight, 1)]),
        ("shot_round", [Key.Key1], [], []),
        ("shot_chain", [Key.Key2], [], []),
        ("shot_grape", [Key.Key3], [], []),
        ("shot_next", [Key.X], [JoyButton.X], []),
        ("choice_1", [Key.Key1], [], []),
        ("choice_2", [Key.Key2], [], []),
        ("choice_3", [Key.Key3], [], []),
        ("choice_4", [Key.Key4], [], []),
        ("figures", [Key.I], [JoyButton.X], []),
        ("again", [Key.Enter], [JoyButton.A], []),
        ("chase", [Key.C], [JoyButton.LeftShoulder], []),
        ("switch_view", [Key.V], [JoyButton.B], []),
        ("tuning", [Key.T], [JoyButton.Back], []),
        ("back", [Key.Escape], [JoyButton.Start], []),
    ];

    public static void Register()
    {
        // Space fires guns, so it must never press a button that has just appeared.
        foreach (var press in InputMap.ActionGetEvents("ui_accept").OfType<InputEventKey>().Where(k => k.Keycode == Key.Space || k.PhysicalKeycode == Key.Space).ToArray())
            InputMap.ActionEraseEvent("ui_accept", press);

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
