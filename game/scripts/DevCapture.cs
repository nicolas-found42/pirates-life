using Godot;

namespace OnTheAccount.Game;

/// <summary>
/// Development helper for checking the game without a person at the keyboard.
/// `-- --scene=handling --keys=D@1-3,S@4 --shots=2,5 --capture=/path/shot` holds D from 1 to 3 seconds,
/// taps S at 4, saves /path/shot-1.png and /path/shot-2.png, prints the frame rate and quits.
/// `pad.A` and `pad.LeftX-` press a controller button or push a stick instead, and `unplug` drops the controller.
/// Add `--speed=5` to run the game five times faster.
/// </summary>
public static class DevCapture
{
    public static string? Argument(string name)
    {
        var prefix = $"--{name}=";
        return OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(prefix))?[prefix.Length..];
    }

    /// <summary>True when nobody is playing, so the player's own options, saves and answers must be left alone.</summary>
    public static bool Rehearsing { get; } = Argument("capture") is not null || Argument("scene") == "stress";

    // Movie Maker encodes faster or slower than real time. Time the controls and
    // stills against the recorded frames so they agree on a fast and a slow Mac.
    private static readonly int MovieFps = Argument("movie-fps")?.ToInt() ?? 0;
    private static double Now => MovieFps > 0 ? Engine.GetFramesDrawn() * 1000.0 / MovieFps : Time.GetTicksMsec();

    public static async void AttachIfRequested(SceneTree tree)
    {
        if (Argument("capture") is not { } path) return;
        foreach (var press in (Argument("keys") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)) Press(tree, press);

        if (Argument("speed") is { } speed) Engine.TimeScale = speed.ToFloat();

        var shots = (Argument("shots") ?? "2").Split(',').Select(s => (double)s.ToFloat()).ToArray();
        var began = Now;
        var started = Time.GetTicksMsec();
        var frames = Engine.GetFramesDrawn();
        for (var i = 0; i < shots.Length; i++)
        {
            await Until(tree, began + shots[i] * 1000);
            await tree.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            tree.Root.GetTexture().GetImage().SavePng($"{path}-{i + 1}.png");
        }

        var seconds = (Time.GetTicksMsec() - started) / 1000.0;
        GD.Print($"captured {shots.Length}, {(Engine.GetFramesDrawn() - frames) / seconds:0} frames per second");
        Sound.Finish(tree);
    }

    private static async void Press(SceneTree tree, string press)
    {
        var began = Now;
        var (key, times) = (press.Split('@')[0], press.Split('@')[1].Split('-'));
        await Until(tree, began + times[0].ToFloat() * 1000);
        if (key == "unplug")
        {
            Input.Singleton.EmitSignal(Input.SignalName.JoyConnectionChanged, 0, false);
            return;
        }

        Input.ParseInputEvent(Event(key, true));
        await Until(tree, began + (times.Length > 1 ? times[1].ToFloat() : times[0].ToFloat() + 0.1) * 1000);
        Input.ParseInputEvent(Event(key, false));
    }

    private static InputEvent Event(string name, bool pressed)
    {
        if (!name.StartsWith("pad."))
        {
            var code = OS.FindKeycodeFromString(name);
            return new InputEventKey { Keycode = code, PhysicalKeycode = code, Unicode = name.Length == 1 ? name.ToLowerInvariant()[0] : 0, Pressed = pressed };
        }

        name = name[4..];
        return name[^1] is '+' or '-'
            ? new InputEventJoypadMotion { Axis = Enum.Parse<JoyAxis>(name[..^1]), AxisValue = !pressed ? 0 : name[^1] == '-' ? -1 : 1 }
            : new InputEventJoypadButton { ButtonIndex = Enum.Parse<JoyButton>(name), Pressed = pressed };
    }

    private static async Task Until(SceneTree tree, double milliseconds)
    {
        while (Now < milliseconds) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
    }
}
