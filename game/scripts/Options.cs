using Godot;
using OnTheAccount.Sim;
using FileAccess = Godot.FileAccess;

namespace OnTheAccount.Game;

/// <summary>Everything the player can set, kept in Godot's user folder.</summary>
public sealed record OptionsFile
{
    /// <summary>Multiplies the size of all text.</summary>
    [Limits(0.8, 2)] public double TextSize { get; set; } = 1;

    /// <summary>Uses colours that everyone can tell apart, and bolder patterns.</summary>
    public bool ClearFlags { get; set; }

    /// <summary>No shaking, no flashes and no sweeping camera.</summary>
    public bool CalmCamera { get; set; }

    /// <summary>Shows the figures behind what happens.</summary>
    public bool Figures { get; set; }
    public bool Teaching { get; set; } = true;
    public bool FullScreen { get; set; }
    [Limits(0, 1)] public double Music { get; set; } = 0.7;
    [Limits(0, 1)] public double Effects { get; set; } = 0.9;
    [Limits(0, 1)] public double Surroundings { get; set; } = 0.7;

    /// <summary>Lessons already learnt, so they are never given twice.</summary>
    public List<string> Learnt { get; init; } = [];

    /// <summary>Keys and buttons that were changed, by action.</summary>
    public Dictionary<string, Binding> Controls { get; init; } = [];
}

public static class Options
{
    /// <summary>A capture starts from the defaults and never touches the player's own.</summary>
    private static readonly string? Path = !DevCapture.Rehearsing ? "user://options.json" : null;

    public static OptionsFile Now { get; private set; } = Load();

    /// <summary>Raised after anything changes.</summary>
    public static event Action? Changed;

    public static void Change(Action<OptionsFile> change)
    {
        change(Now);
        Save();
        Apply();
    }

    public static void Apply()
    {
        Ui.Scale = (float)Now.TextSize;
        if (!DevCapture.Rehearsing)
        {
            var wanted = Now.FullScreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed;
            if (DisplayServer.WindowGetMode() != wanted && (Now.FullScreen || DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen)) DisplayServer.WindowSetMode(wanted);
        }

        Changed?.Invoke();
    }

    public static bool Learn(string lesson)
    {
        if (Now.Learnt.Contains(lesson)) return false;
        Now.Learnt.Add(lesson);
        Save();
        return true;
    }

    private static void Save()
    {
        if (Path is null) return;
        using (var file = FileAccess.Open($"{Path}.new", FileAccess.ModeFlags.Write))
        {
            if (file is null || !file.StoreString(DataFile.Write(Now)))
            {
                GD.PushWarning($"Could not save your options: {FileAccess.GetOpenError()}");
                return;
            }
        }

        DirAccess.RenameAbsolute($"{Path}.new", Path);
    }

    private static OptionsFile Load()
    {
        if (DevCapture.Argument("options") is { } given) return DataFile.Parse<OptionsFile>(given, "--options");
        if (Path is null || !FileAccess.FileExists(Path)) return new OptionsFile { Teaching = Path is not null };
        try
        {
            return DataFile.Parse<OptionsFile>(FileAccess.GetFileAsString(Path), Path);
        }
        catch (DataFileException e)
        {
            DirAccess.RenameAbsolute(Path, $"{Path}.unreadable");
            GD.PushWarning($"Using the ordinary options. {e.Message}");
            return new OptionsFile();
        }
    }
}
