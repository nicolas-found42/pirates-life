using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Starts, saves and opens careers.</summary>
public static class Session
{
    private static CareerRules? rules;

    /// <summary>Uses the player's own tuning from the prototypes, so what they settled on there carries over.</summary>
    public static CareerRules Rules => rules is { } known && known.Tuning.Sailing == Feeling.Now.Tuning.Sailing && known.Tuning.Gunnery == Feeling.Now.Tuning.Gunnery ? known
        : rules = new CareerRules(GameData.Load<CareerData>("career.json"), Feeling.Now.Tuning, GameData.Load<WeatherTuning>("weather.json"), Feeling.Now.Ships,
            GameData.Load<Dictionary<string, Temperament>>("temperaments.json"), GameData.Load<BoardingData>("boardings.json").Tuning, rules?.Chart ?? new Chart(GameData.Load<MapData>("map.json")));

    // A capture keeps its saves and completed career records in a folder of its own.
    private static readonly string SaveDirectory = DevCapture.Argument("saves") ?? Path.Combine(
        !DevCapture.Rehearsing ? OS.GetUserDataDir() : Path.Combine(Path.GetTempPath(), "on-the-account-capture"), "saves");
    public static SaveFolder Saves { get; } = new(SaveDirectory);
    public static CareerRoll Roll { get; } = new(Path.Combine(SaveDirectory, "retirement-roll"));

    public static string AutomaticName(Career career) => career.State.SingleSave ? career.SaveNamespace : $"{career.SaveNamespace} - latest";
    public static string QuickSaveName(Career career) => $"{career.SaveNamespace} - quicksave";
    public static string DatedName(Career career) => Saves.NewSlot($"{career.SaveNamespace} - {career.Date:d MMMM yyyy}");

    public static string? BeforeBattle(Career career) => career.State.SingleSave || !career.CanSave
        ? null : Save(career, $"{career.SaveNamespace} - before battle");

    /// <summary>True when a captain of this name already has a save.</summary>
    public static bool Taken(string captain)
    {
        var stem = SaveFolder.FileStem(captain);
        return Saves.All.Any(s => string.Equals(s.Name.Normalize(), stem, StringComparison.OrdinalIgnoreCase)
            || s.Name.Normalize().StartsWith($"{stem} - ", StringComparison.OrdinalIgnoreCase));
    }

    public static string FirstFreeName()
    {
        var start = Rules.Data.Start;
        return start.OtherNames.Prepend(start.Captain).FirstOrDefault(n => !Taken(n)) ?? "";
    }

    /// <summary>Saves a career.</summary>
    /// <returns>What went wrong, or null.</returns>
    public static string? Save(Career career, string name)
    {
        if (!career.CanSave) return "You can't save in the middle of a fight or a scene.";
        try
        {
            career.AssignCareerRecord();
            Saves.Write(name, career.Save());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return $"The save could not be written. {e.Message}";
        }

        RememberRetirement(career);
        return null;
    }

    /// <exception cref="DataFileException">The save is damaged. The message is fit to show.</exception>
    public static Career Open(string name, bool previous = false)
    {
        var career = Career.Load(Rules, Saves.Read(name, previous), name);
        RememberRetirement(career);
        return career;
    }

    /// <summary>Opens a career directly from an OS file path (.career or .json) (UI-04).</summary>
    public static Career OpenFile(string filePath)
    {
        var career = ReadFileCareer(filePath);
        AdoptOpenedCareer(career);
        return career;
    }

    internal static Career ReadFileCareer(string path)
    {
        if (Path.GetExtension(path).Equals(".pirates_savegame", StringComparison.OrdinalIgnoreCase))
            throw new DataFileException(Path.GetFileName(path), "(whole file)", "The original PC game’s saves are incompatible with On the Account.");
        return Career.Load(Rules, SaveFolder.ReadFile(path), Path.GetFileName(path));
    }

    internal static string DocumentProblem(DataFileException error) => error.Field switch
    {
        "version" => $"The save version {error.Problem.TrimEnd('.')}.",
        "(whole file)" when error.Problem.StartsWith("The original PC game", StringComparison.Ordinal) => error.Problem,
        _ => "The document is damaged, unreadable, or is not an On the Account career.",
    };

    internal static void AdoptOpenedCareer(Career incoming)
    {
        incoming.AssignImportedCareer();
        RememberRetirement(incoming);
    }

    public static string? QuickSave(Career career) =>
        career.State.SingleSave ? "This career keeps one save, which updates by itself." : Save(career, QuickSaveName(career));

    public static Career? QuickLoad(Career career)
    {
        if (career.State.SingleSave) return null;
        var slot = QuickSaveName(career);
        return Saves.Exists(slot) ? Open(slot) : null;
    }

    private static void RememberRetirement(Career career)
    {
        if (!career.Retired) return;
        try
        {
            Roll.Record(career);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A roll write can be retried when opening the finished career. Keep its playable backup intact.
            GD.PushWarning($"The retirement roll could not record {career.State.Captain}. {e.Message}");
        }
    }
}
