using Godot;

namespace OnTheAccount.Game;

/// <summary>
/// Development helper: `-- --capture=/path/shot.png --after=3` saves a picture of the window after
/// three seconds and quits.
/// </summary>
public static class DevCapture
{
    public static string? Argument(string name)
    {
        var prefix = $"--{name}=";
        return OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(prefix))?[prefix.Length..];
    }

    public static async void AttachIfRequested(Node node)
    {
        if (Argument("capture") is not { } path) return;
        var tree = node.GetTree();
        await node.ToSignal(tree.CreateTimer((Argument("after") ?? "2").ToFloat()), SceneTreeTimer.SignalName.Timeout);
        await node.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var error = node.GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"capture {path}: {error}");
        tree.Quit(error == Error.Ok ? 0 : 1);
    }
}
