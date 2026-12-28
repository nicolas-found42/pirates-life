using Godot;
using OnTheAccount.Sim;
using FileAccess = Godot.FileAccess;

namespace OnTheAccount.Game;

/// <summary>The one <see cref="Feel"/> that every prototype shares, kept in Godot's user folder between sessions.</summary>
public static class Feeling
{
    public static Feel Now { get; } = Load();

    /// <summary>A capture uses the starting values and never touches the player's own, unless `--feel=` names a file.</summary>
    private static string? Path => DevCapture.Argument("feel") ?? (DevCapture.Argument("capture") is null ? "user://feel.json" : null);

    public static void Save()
    {
        if (Path is null) return;
        using (var file = FileAccess.Open($"{Path}.new", FileAccess.ModeFlags.Write))
        {
            if (file is null || !file.StoreString(DataFile.Write(Now.File)))
            {
                GD.PushWarning($"Could not save your tuning: {FileAccess.GetOpenError()}");
                return;
            }
        }

        DirAccess.RenameAbsolute($"{Path}.new", Path);
    }

    private static Feel Load()
    {
        var feel = new Feel(GameData.Load<Tuning>("tuning.json"), GameData.Load<Dictionary<string, ShipClass>>("ships.json"));
        if (Path is null || !FileAccess.FileExists(Path)) return feel;
        try
        {
            feel.Restore(DataFile.Parse<FeelFile>(FileAccess.GetFileAsString(Path), Path));
        }
        catch (DataFileException e)
        {
            DirAccess.RenameAbsolute(Path, $"{Path}.unreadable");
            GD.PushWarning($"Using the starting values. {e.Message}");
        }

        return feel;
    }
}
