using Godot;
using System.Text.Json;

namespace OnTheAccount.Game;

/// <summary>
/// Development helper for checking the game without a person at the keyboard.
/// `-- --scene=handling --keys=D@1-3,S@4 --shots=2,5 --capture=/path/shot` holds D from 1 to 3 seconds,
/// taps S at 4, saves /path/shot-1.png and /path/shot-2.png, prints the frame rate and quits.
/// `pad.A` and `pad.LeftX-` use device 0. `pad.17.A` selects a synthetic event ID.
/// `unplug`, `pad.17.unplug` and `pad.17.replug` emit connection signals without changing OS devices.
/// `click.720.600` clicks a viewport position. `focus.Custom%20flag` moves focus to a visible menu item by prefix.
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
    // Software capture advances every simulation tick but draws only the requested stills.
    private static readonly bool StillsOnly = Argument("render-stills") == "1" && Argument("observe-ui") is not null;
    private static readonly bool ProcessClock = StillsOnly || DisplayServer.GetName() == "headless";
    private static double Now => MovieFps > 0
        ? (ProcessClock ? Engine.GetProcessFrames() : Engine.GetFramesDrawn()) * 1000.0 / MovieFps
        : Time.GetTicksMsec();

    public static async void AttachIfRequested(SceneTree tree)
    {
        if (Argument("capture") is not { } path) return;
        if (StillsOnly) RenderingServer.RenderLoopEnabled = false;
        if (Argument("trace-pads") == "1") tree.Root.CallDeferred(Node.MethodName.AddChild, new CapturePadTrace());
        foreach (var press in (Argument("keys") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)) Press(tree, press);

        if (Argument("speed") is { } speed) Engine.TimeScale = speed.ToFloat();

        var shots = (Argument("shots") ?? "2").Split(',').Select(s => (double)s.ToFloat()).ToArray();
        var observationPath = Argument("observe-ui");
        var observations = new List<object>();
        var began = Now;
        var started = Time.GetTicksMsec();
        var frames = Engine.GetFramesDrawn();
        for (var i = 0; i < shots.Length; i++)
        {
            await Until(tree, began + shots[i] * 1000);
            if (StillsOnly) RenderingServer.RenderLoopEnabled = true;
            await tree.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (StillsOnly) RenderingServer.RenderLoopEnabled = false;
            var imagePath = $"{path}-{i + 1}.png";
            using var image = tree.Root.GetTexture().GetImage();
            if (observationPath is not null && !HasVisibleDetail(image))
            {
                GD.PushError($"Empty or solid-color UI frame at {imagePath}.");
                Sound.Finish(tree, 1);
                return;
            }
            var error = image.SavePng(imagePath);
            if (observationPath is not null)
            {
                if (error != Error.Ok)
                {
                    GD.PushError($"Could not save {imagePath}: {error}.");
                    Sound.Finish(tree, 1);
                    return;
                }
                observations.Add(ObserveUi(tree));
            }
        }
        if (observationPath is not null)
            System.IO.File.WriteAllText(observationPath, JsonSerializer.Serialize(observations));

        var seconds = (Time.GetTicksMsec() - started) / 1000.0;
        if (StillsOnly)
            GD.Print($"captured {shots.Length} on {RenderingServer.GetCurrentRenderingDriverName()} using {RenderingServer.GetVideoAdapterName()}");
        else
            GD.Print($"captured {shots.Length}, {(Engine.GetFramesDrawn() - frames) / seconds:0} frames per second");
        Sound.Finish(tree);
    }

    // A failed GPU readback can return a valid black PNG with a populated UI tree.
    private static bool HasVisibleDetail(Image image)
    {
        if (image.IsEmpty()) return false;
        var first = image.GetPixel(0, 0);
        for (var y = 0; y < image.GetHeight(); y += 16)
            for (var x = 0; x < image.GetWidth(); x += 16)
                if (image.GetPixel(x, y) != first) return true;
        return false;
    }

    private static object ObserveUi(SceneTree tree)
    {
        var controls = tree.Root.FindChildren("*", "Control", true, false).OfType<Control>()
            .Where(control => control.IsVisibleInTree()).ToArray();
        if (Argument("trace-portraits") == "1")
        {
            var portraits = controls.OfType<TextureRect>().Where(InView)
                .Select(rect => rect.Texture is { } texture ? Art.PictureName(texture) : null)
                .Where(name => name?.StartsWith("portraits/career_", StringComparison.Ordinal) == true);
            GD.Print("captain-art " + JsonSerializer.Serialize(portraits));
        }
        var career = (tree.CurrentScene as CareerStage)?.Career;
        return new
        {
            buttons = controls.OfType<Button>().Select(button => new
            {
                text = button.Text, enabled = !button.Disabled, inView = InView(button),
            }).ToArray(),
            labels = controls.OfType<Label>().Select(label => new { text = label.Text, inView = InView(label) }).ToArray(),
            controller = Controls.Pad,
            purse = career?.Purse,
            dispatches = career?.State.Vessels.Where(vessel => vessel.Dispatch is not null).Select(vessel => new
            {
                purpose = vessel.Dispatch!.Purpose.ToString(),
                recipient = vessel.Dispatch.Recipient?.ToString(),
                destination = vessel.To,
            }).ToArray(),
        };
    }

    private static bool InView(Control control)
    {
        var area = control.GetGlobalRect().Intersection(control.GetViewportRect());
        for (var parent = control.GetParentControl(); parent is not null; parent = parent.GetParentControl())
            if (parent.ClipContents)
                area = area.Intersection(parent.GetGlobalRect());
        return area.HasArea();
    }

    private static async void Press(SceneTree tree, string press)
    {
        var began = Now;
        var (key, times) = (press.Split('@')[0], press.Split('@')[1].Split('-'));
        await Until(tree, began + times[0].ToFloat() * 1000);
        if (key.StartsWith("focus."))
        {
            var label = Uri.UnescapeDataString(key[6..]);
            var button = tree.Root.FindChildren("*", "Button", true, false).OfType<Button>()
                .FirstOrDefault(b => b.IsVisibleInTree() && !b.Disabled && b.Text.StartsWith(label, StringComparison.OrdinalIgnoreCase));
            if (button is null) GD.PushError($"Cannot focus {label}");
            else button.GrabFocus();
            return;
        }
        if (key == "unplug") key = "pad.unplug";
        var device = 0;
        if (key.StartsWith("pad."))
        {
            var parts = key.Split('.');
            if (parts.Length == 3)
            {
                device = int.Parse(parts[1], System.Globalization.NumberStyles.None);
                key = $"pad.{parts[2]}";
            }
            if (key is "pad.unplug" or "pad.replug")
            {
                Input.Singleton.EmitSignal(Input.SignalName.JoyConnectionChanged, device, key == "pad.replug");
                return;
            }
        }

        Input.ParseInputEvent(Event(key, true, device));
        await Until(tree, began + (times.Length > 1 ? times[1].ToFloat() : times[0].ToFloat() + 0.1) * 1000);
        Input.ParseInputEvent(Event(key, false, device));
    }

    private static InputEvent Event(string name, bool pressed, int device)
    {
        if (name.StartsWith("click."))
        {
            var parts = name.Split('.');
            var point = new Vector2(parts[1].ToInt(), parts[2].ToInt());
            return new InputEventMouseButton { ButtonIndex = MouseButton.Left, Position = point, GlobalPosition = point, Pressed = pressed };
        }
        if (!name.StartsWith("pad."))
        {
            var code = OS.FindKeycodeFromString(name);
            return new InputEventKey { Keycode = code, PhysicalKeycode = code, Unicode = name.Length == 1 ? name.ToLowerInvariant()[0] : 0, Pressed = pressed };
        }

        name = name[4..];
        return name[^1] is '+' or '-'
            ? new InputEventJoypadMotion { Device = device, Axis = Enum.Parse<JoyAxis>(name[..^1]), AxisValue = !pressed ? 0 : name[^1] == '-' ? -1 : 1 }
            : new InputEventJoypadButton { Device = device, ButtonIndex = Enum.Parse<JoyButton>(name), Pressed = pressed };
    }

    private static async Task Until(SceneTree tree, double milliseconds)
    {
        while (Now < milliseconds) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
    }
}

// Observe delivery through Godot independently of the script that requested each input.
internal partial class CapturePadTrace : Node
{
    public override void _Ready() => Input.JoyConnectionChanged += Connection;
    public override void _ExitTree() => Input.JoyConnectionChanged -= Connection;

    private static void Connection(long device, bool connected) =>
        GD.Print($"pad-event {device} {(connected ? "connected" : "disconnected")}");

    public override void _Input(InputEvent input)
    {
        if (input is InputEventJoypadButton button)
            GD.Print($"pad-event {button.Device} {button.ButtonIndex} {(button.Pressed ? "down" : "up")}");
    }
}
