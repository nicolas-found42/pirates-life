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
    [Limits(0, 1)] public double MasterVolume { get; set; } = 1.0;
    public bool Muted { get; set; }
    [Limits(0, 1)] public double Music { get; set; } = 0.7;
    [Limits(0, 1)] public double Effects { get; set; } = 0.9;
    [Limits(0, 1)] public double Surroundings { get; set; } = 0.7;

    /// <summary>Display brightness / gamma adjustment (UI-07).</summary>
    [Limits(0.5, 1.8)] public double Brightness { get; set; } = 1.0;

    /// <summary>Graphics quality tiers (0 = Low, 1 = Medium, 2 = High) and slow-machine mode (UI-06).</summary>
    [Limits(0, 2)] public int WaterDetail { get; set; } = 2;
    [Limits(0, 2)] public int ObjectDetail { get; set; } = 2;
    public bool Shadows { get; set; } = true;
    public bool SlowMachine { get; set; }

    /// <summary>Optional on-screen clickable command keypad under sail (UI-02).</summary>
    public bool CommandKeypad { get; set; }
    public bool CompactKeyboard { get; set; }

    /// <summary>Preferred windowed resolution (0 = native/auto) (UI-08).</summary>
    public int ResolutionWidth { get; set; }
    public int ResolutionHeight { get; set; }

    /// <summary>Optional user-imported flag and sail emblem artwork paths (UI-05).</summary>
    public string? CustomFlagPath { get; set; }
    public string? CustomSailPath { get; set; }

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

    private static Vector2I? initialWindowSize;
    private static bool explicitResolutionApplied;
    private static (bool Full, int Width, int Height, int Screen)? appliedDisplay;

    public static void Apply()
    {
        Ui.Scale = (float)Now.TextSize;
        var screen = DisplayServer.WindowGetCurrentScreen();
        var request = (Now.FullScreen, Now.ResolutionWidth, Now.ResolutionHeight, screen);
        if (!DevCapture.Rehearsing && DisplayServer.GetName() != "headless" && appliedDisplay != request)
        {
            appliedDisplay = request;
            initialWindowSize ??= DisplayServer.WindowGetSize();
            var wanted = Now.FullScreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed;
            if (DisplayServer.WindowGetMode() != wanted && (Now.FullScreen || DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen)) DisplayServer.WindowSetMode(wanted);
            if (!Now.FullScreen)
            {
                if (Now.ResolutionWidth >= 800 && Now.ResolutionHeight >= 600)
                {
                    var usable = DisplayServer.ScreenGetUsableRect(screen).Size;
                    var target = new Vector2I(Now.ResolutionWidth, Now.ResolutionHeight);
                    if (usable.X > 0 && usable.Y > 0) target = target.Min(usable);
                    if (DisplayServer.WindowGetSize() != target) DisplayServer.WindowSetSize(target);
                    explicitResolutionApplied = true;
                }
                else if (Now.ResolutionWidth == 0 && Now.ResolutionHeight == 0 && explicitResolutionApplied)
                {
                    var usable = DisplayServer.ScreenGetUsableRect(screen).Size;
                    var automatic = initialWindowSize ?? new Vector2I(1440, 900);
                    if (usable.X > 0 && usable.Y > 0) automatic = automatic.Min(usable);
                    if (DisplayServer.WindowGetSize() != automatic) DisplayServer.WindowSetSize(automatic);
                    explicitResolutionApplied = false;
                }
            }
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
