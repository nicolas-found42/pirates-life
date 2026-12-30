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
    private static (bool Full, int Width, int Height, int Screen, Rect2I Usable)? appliedDisplay;
    private static bool watchingDisplay;

    public static void Apply()
    {
        Ui.Scale = (float)Now.TextSize;
        if (!DevCapture.Rehearsing && DisplayServer.GetName() != "headless")
        {
            ApplyDisplay();
            if (!watchingDisplay && Engine.GetMainLoop() is SceneTree tree)
            {
                tree.ProcessFrame += CheckDisplay;
                watchingDisplay = true;
            }
        }

        Changed?.Invoke();
    }

    private static void CheckDisplay()
    {
        if (Engine.GetProcessFrames() % 30 == 0) ApplyDisplay();
    }

    private static void ApplyDisplay()
    {
        var screen = DisplayServer.WindowGetCurrentScreen();
        if (screen < 0) return;
        var usable = DisplayServer.ScreenGetUsableRect(screen);
        var request = (Now.FullScreen, Now.ResolutionWidth, Now.ResolutionHeight, screen, usable);
        if (appliedDisplay == request) return;
        appliedDisplay = request;

        initialWindowSize ??= DisplayServer.WindowGetSize();
        var currentMode = DisplayServer.WindowGetMode();
        if (Now.FullScreen)
        {
            if (currentMode != DisplayServer.WindowMode.Fullscreen) DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
            return;
        }

        var explicitResolution = WindowSizing.IsExplicit(Now.ResolutionWidth, Now.ResolutionHeight);
        var leftFullscreen = currentMode is DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen;
        if (leftFullscreen || (explicitResolution && currentMode == DisplayServer.WindowMode.Maximized))
            DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);

        // A preferred window keeps its original size on disk. Refit on each display move.
        // Automatic windows keep manual sizes unless the player is leaving an explicit mode.
        var startup = initialWindowSize.Value;
        var measured = DisplayServer.WindowGetSize();
        var decoration = (DisplayServer.WindowGetSizeWithDecorations() - measured).Max(Vector2I.Zero);
        var workingArea = usable.Size - decoration;
        var fallback = explicitResolutionApplied || leftFullscreen ? startup : measured;
        var (width, height) = WindowSizing.Fit(Now.ResolutionWidth, Now.ResolutionHeight,
            fallback.X, fallback.Y, workingArea.X, workingArea.Y);
        var size = new Vector2I(width, height);
        if (currentMode != DisplayServer.WindowMode.Maximized || explicitResolution)
        {
            if (measured != size) DisplayServer.WindowSetSize(size);
            if (workingArea.X > 0 && workingArea.Y > 0)
            {
                var frame = DisplayServer.WindowGetPositionWithDecorations();
                var position = frame.Clamp(usable.Position, usable.End - size - decoration);
                if (position != frame)
                    DisplayServer.WindowSetPosition(DisplayServer.WindowGetPosition() + position - frame);
            }
        }
        explicitResolutionApplied = explicitResolution;
    }

    public static bool Learn(string lesson)
    {
        if (Now.Learnt.Contains(lesson)) return false;
        Now.Learnt.Add(lesson);
        Save();
        return true;
    }

    private static void Save() => SaveFile(Now);

    private static void SaveFile(OptionsFile fileData)
    {
        if (Path is null) return;
        using (var file = FileAccess.Open($"{Path}.new", FileAccess.ModeFlags.Write))
        {
            if (file is null || !file.StoreString(DataFile.Write(fileData)))
            {
                GD.PushWarning($"Could not save your options: {FileAccess.GetOpenError()}");
                return;
            }
        }

        DirAccess.RenameAbsolute($"{Path}.new", Path);
    }

    private static OptionsFile Load()
    {
        OptionsFile loaded;
        if (DevCapture.Argument("options") is { } given)
            loaded = DataFile.Parse<OptionsFile>(given, "--options");
        else if (Path is null || !FileAccess.FileExists(Path))
            loaded = new OptionsFile { Teaching = Path is not null };
        else
        {
            try
            {
                loaded = DataFile.Parse<OptionsFile>(FileAccess.GetFileAsString(Path), Path);
            }
            catch (DataFileException e)
            {
                DirAccess.RenameAbsolute(Path, $"{Path}.unreadable");
                GD.PushWarning($"Using the ordinary options. {e.Message}");
                loaded = new OptionsFile();
            }
        }

        var recovery = WindowSizing.InspectRecoveryArgs(OS.GetCmdlineArgs().Concat(OS.GetCmdlineUserArgs()));
        if (recovery.Active)
        {
            loaded.FullScreen = false;
            loaded.ResolutionWidth = WindowSizing.SafeWidth;
            loaded.ResolutionHeight = WindowSizing.SafeHeight;
            loaded.TextSize = 1;
            if (recovery.LowCost) loaded.SlowMachine = true;
            SaveFile(loaded);
        }

        return loaded;
    }
}
