using Godot;
using OnTheAccount.Sim;
using FileAccess = Godot.FileAccess;

namespace OnTheAccount.Game;

/// <summary>Loads files from res://data.</summary>
public static class GameData
{
    public static T Load<T>(string name)
    {
        var text = FileAccess.GetFileAsString($"res://data/{name}");
        if (text == "") throw new DataFileException(name, "(whole file)", $"could not be opened: {FileAccess.GetOpenError()}");
        return DataFile.Parse<T>(text, name);
    }
}
