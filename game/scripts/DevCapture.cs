using Godot;

namespace OnTheAccount.Game;

/// <summary>
/// Development helper for checking the game without a person at the keyboard.
/// `-- --scene=handling --keys=D@1-3,S@4 --shots=2,5 --capture=/path/shot` holds D from 1 to 3 seconds,
/// taps S at 4, saves /path/shot-1.png and /path/shot-2.png, prints the frame rate and quits.
/// Add `--speed=5` to run the game five times faster.
/// </summary>
public static class DevCapture
{
    public static string? Argument(string name)
    {
        var prefix = $"--{name}=";
        return OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(prefix))?[prefix.Length..];
    }

    public static async void AttachIfRequested(SceneTree tree)
    {
        if (Argument("capture") is not { } path) return;
        foreach (var press in (Argument("keys") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)) Press(tree, press);

        if (Argument("speed") is { } speed) Engine.TimeScale = speed.ToFloat();

        var shots = (Argument("shots") ?? "2").Split(',').Select(s => (double)s.ToFloat()).ToArray();
        var began = Time.GetTicksMsec();
        var frames = Engine.GetFramesDrawn();
        for (var i = 0; i < shots.Length; i++)
        {
            await Until(tree, began + shots[i] * 1000);
            await tree.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            tree.Root.GetTexture().GetImage().SavePng($"{path}-{i + 1}.png");
        }

        var seconds = (Time.GetTicksMsec() - began) / 1000.0;
        GD.Print($"captured {shots.Length}, {(Engine.GetFramesDrawn() - frames) / seconds:0} frames per second");
        tree.Quit();
    }

    private static async void Press(SceneTree tree, string press)
    {
        var began = Time.GetTicksMsec();
        var (key, times) = (press.Split('@')[0], press.Split('@')[1].Split('-'));
        var code = OS.FindKeycodeFromString(key);
        await Until(tree, began + times[0].ToFloat() * 1000);
        Input.ParseInputEvent(new InputEventKey { Keycode = code, PhysicalKeycode = code, Pressed = true });
        await Until(tree, began + (times.Length > 1 ? times[1].ToFloat() : times[0].ToFloat() + 0.1) * 1000);
        Input.ParseInputEvent(new InputEventKey { Keycode = code, PhysicalKeycode = code, Pressed = false });
    }

    private static async Task Until(SceneTree tree, double milliseconds)
    {
        while (Time.GetTicksMsec() < milliseconds) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
    }
}
