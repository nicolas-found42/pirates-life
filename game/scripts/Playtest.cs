using Godot;
using OnTheAccount.Sim;
using FileAccess = Godot.FileAccess;

namespace OnTheAccount.Game;

/// <summary>Keeps a record of each playthrough in Godot's user folder, for deciding what to change.</summary>
public static class Playtest
{
    public static void Save(string name, string[] headings, params object[] row)
    {
        if (DevCapture.Argument("capture") is not null) return; // not a person playing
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
}
