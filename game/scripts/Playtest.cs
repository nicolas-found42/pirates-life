using Godot;
using OnTheAccount.Sim;
using FileAccess = Godot.FileAccess;

namespace OnTheAccount.Game;

/// <summary>
/// Runs the guided playtest and keeps its records in Godot's user folder. While <see cref="Running"/>,
/// the prototypes ask nothing themselves: all the questions come at the end.
/// </summary>
public static class Playtest
{
    private static PlaytestLog? log;
    private static bool looked;

    public static PlaytestGuide Guide { get; } = GameData.Load<PlaytestGuide>("playtest.json");

    /// <summary>Whether a prototype is being played as part of the playtest, not on its own.</summary>
    public static bool Running { get; set; }

    /// <summary>The playtest in progress or just finished, if there is one.</summary>
    public static PlaytestLog? Log
    {
        get
        {
            if (!looked) log = Read();
            looked = true;
            return log;
        }
    }

    public static PlaytestPart Now => Guide.Parts[Log!.Part];

    /// <summary>A capture is not a person playing, so it only keeps a log where `--log=` says.</summary>
    private static string? LogPath => DevCapture.Argument("log") ?? (DevCapture.Argument("capture") is null ? "user://playtest.json" : null);

    public static void Start(SceneTree tree)
    {
        (log, looked) = (new PlaytestLog { Started = DateTime.Now }, true);
        Save();
        Continue(tree);
    }

    /// <summary>Opens the page for the next part, or the questions after the last one.</summary>
    public static void Continue(SceneTree tree)
    {
        Running = false;
        if (Log is null) Start(tree);
        else Prototypes.Show(tree, Log.Part < Guide.Parts.Length ? new PartPage() : new QuestionPage());
    }

    public static void GoTo(SceneTree tree, int part)
    {
        Log!.Part = part;
        Save();
        Continue(tree);
    }

    public static void Next(SceneTree tree) => GoTo(tree, Log!.Part + 1);

    /// <summary>What <see cref="Next"/> leads to.</summary>
    public static string NextName => Log!.Part + 1 < Guide.Parts.Length ? $"Go on to part {Log.Part + 2}" : "Go on to the questions";

    public static void Play(SceneTree tree)
    {
        Running = true;
        var prototype = Prototypes.All[Now.Key].Make();
        prototype.AddChild(new PlaytestStrip());
        Prototypes.Show(tree, prototype);
    }

    public static void Count(string what, double by = 1)
    {
        if (Running) Log!.Of(Now).Count(what, by);
    }

    public static double Counted(string what) => Running ? Log!.Of(Now).Counts.GetValueOrDefault(what) : 0;

    /// <summary>Whether one goal of this part is met.</summary>
    public static bool Met(string goal) => Running && Counted(goal) >= Now.Goals.First(g => g.Key == goal).Target;

    public static void Changed(string name, string from, string to)
    {
        if (Running) Log!.Of(Now).Changes[name] = $"{from} to {to}";
    }

    public static void Save()
    {
        if (LogPath is { } path && Log is not null) Write(path, DataFile.Write(Log));
        if (Log is { Finished: true }) SaveAnswers();
    }

    /// <summary>Marks the playtest as finished. Returns where the answers are, or null if they couldn't be written.</summary>
    public static string? Finish()
    {
        Log!.Finished = true;
        Save();
        return SaveAnswers();
    }

    private static string? SaveAnswers()
    {
        if (LogPath is null) return null;
        var path = $"{LogPath.GetBaseDir()}/stage-0-answers-{Log!.Started:yyyy-MM-dd-HHmm}.md".Replace("user:///", "user://");
        return Write(path, Log.Report(Guide)) ? ProjectSettings.GlobalizePath(path) : null;
    }

    /// <summary>Adds a row to a CSV file, one row for each fight or boarding.</summary>
    public static void Record(string name, string[] headings, params object[] row)
    {
        if (DevCapture.Argument("capture") is not null) return;
        var path = $"user://{name}.csv";
        var fresh = !FileAccess.FileExists(path);
        using var file = FileAccess.Open(path, fresh ? FileAccess.ModeFlags.Write : FileAccess.ModeFlags.ReadWrite);
        if (file is null)
        {
            GD.PushWarning($"Could not write {path}: {FileAccess.GetOpenError()}");
            return;
        }

        if (fresh) file.StoreLine(Csv.Row(["when", .. headings]));
        file.SeekEnd();
        file.StoreLine(Csv.Row([DateTime.Now.ToString("yyyy-MM-dd HH:mm"), .. row]));
    }

    private static PlaytestLog? Read()
    {
        if (LogPath is not { } path || !FileAccess.FileExists(path)) return null;
        try
        {
            return DataFile.Parse<PlaytestLog>(FileAccess.GetFileAsString(path), path);
        }
        catch (DataFileException e)
        {
            // Keep the unreadable file, so nobody's answers are written over.
            DirAccess.RenameAbsolute(path, $"{path}.unreadable");
            GD.PushWarning(e.Message);
            return null;
        }
    }

    /// <summary>Writes beside the file and then swaps, so a crash can't leave half of one.</summary>
    private static bool Write(string path, string text)
    {
        using (var file = FileAccess.Open($"{path}.new", FileAccess.ModeFlags.Write))
        {
            if (file is null || !file.StoreString(text))
            {
                GD.PushWarning($"Could not write {path}: {FileAccess.GetOpenError()}");
                return false;
            }
        }

        return DirAccess.RenameAbsolute($"{path}.new", path) == Error.Ok;
    }
}
