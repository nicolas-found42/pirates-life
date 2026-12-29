using System.Text.Json;

namespace OnTheAccount.Sim;

public sealed record SaveFile
{
    public required int Version { get; init; }
    public required CareerState Career { get; init; }
    public required WorldState World { get; init; }

    internal static SaveFile Read(string json, string name)
    {
        int version;
        try
        {
            using var document = JsonDocument.Parse(json);
            version = document.RootElement.GetProperty("version").GetInt32();
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new DataFileException(name, "(whole file)", "is damaged, or isn't a save");
        }

        if (version > Sim.Career.SaveVersion) throw new DataFileException(name, "version", $"is {version}, from a newer version of the game");
        if (version < 1) throw new DataFileException(name, "version", "is not a supported save version");
        return DataFile.Parse<SaveFile>(json, name);
    }
}

/// <summary>What is known about a save without loading it.</summary>
public sealed record SaveInfo(string Name, DateTime Written, bool HasPrevious);

/// <summary>
/// Saves in a folder. A save is written beside the old one and only then takes its place, so stopping halfway leaves
/// the old one whole. The one before it is kept too.
/// </summary>
public sealed class SaveFolder(string path)
{
    private const string Ending = ".career", Previous = ".previous", Unfinished = ".unfinished";

    public IReadOnlyList<SaveInfo> All => !Directory.Exists(path) ? [] :
        [.. new DirectoryInfo(path).GetFiles("*" + Ending).OrderByDescending(f => f.LastWriteTimeUtc)
            .Select(f => new SaveInfo(Path.GetFileNameWithoutExtension(f.Name), f.LastWriteTime, File.Exists(f.FullName + Previous)))];

    public bool Exists(string name) => File.Exists(At(name));

    /// <summary>Manual saves made on the same day should all remain in the ledger.</summary>
    public string NewSlot(string name)
    {
        if (!Exists(name)) return name;
        for (var i = 2; ; i++)
        {
            var candidate = $"{name} - {i}";
            if (!Exists(candidate)) return candidate;
        }
    }

    public string Describe(string name, int defaultYear, bool previous = false)
    {
        // Read only the ledger fields. Opening the career here would run upgrades and
        // potentially enter a finished career on the roll just from browsing saves.
        try
        {
            using var json = JsonDocument.Parse(Read(name, previous));
            var save = json.RootElement;
            var captain = save.GetProperty("career");
            var year = captain.TryGetProperty("startYear", out var start) && start.GetInt32() > 0 ? start.GetInt32() : defaultYear;
            var date = Career.OpeningDate(year).AddDays((int)Math.Floor(save.GetProperty("world").GetProperty("day").GetDouble()));
            var log = captain.GetProperty("log");
            var last = log.GetArrayLength() == 0 ? "Beginning the voyage" : log[log.GetArrayLength() - 1].GetProperty("text").GetString();
            return $"{captain.GetProperty("captain").GetString()} · {date:d MMM yyyy} · {last}";
        }
        catch (Exception e) when (e is DataFileException or JsonException or InvalidOperationException or KeyNotFoundException or ArgumentOutOfRangeException or FormatException)
        {
            return "Cannot read this record. Open for details.";
        }
    }

    public void Write(string name, string json)
    {
        Directory.CreateDirectory(path);
        var (whole, part) = (At(name), At(name) + Unfinished);
        using (var file = new FileStream(part, FileMode.Create, FileAccess.Write))
        {
            using var writer = new StreamWriter(file, leaveOpen: true);
            writer.Write(json);
            writer.Flush();
            file.Flush(flushToDisk: true);
        }

        if (File.Exists(whole)) File.Replace(part, whole, whole + Previous);
        else File.Move(part, whole);
    }

    /// <param name="previous">Reads the save before the latest one instead.</param>
    /// <exception cref="DataFileException">It is missing or damaged. The message says so plainly.</exception>
    public string Read(string name, bool previous = false)
    {
        try
        {
            return File.ReadAllText(At(name) + (previous ? Previous : ""));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new DataFileException(name, "(whole file)", $"could not be opened. {e.Message}");
        }
    }

    public static string ReadFile(string filePath)
    {
        try
        {
            return File.ReadAllText(filePath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new DataFileException(Path.GetFileName(filePath), "(whole file)", $"could not be opened. {e.Message}");
        }
    }

    public void Delete(string name)
    {
        foreach (var ending in (string[])["", Previous, Unfinished]) File.Delete(At(name) + ending);
    }

    public static string FileStem(string name) => string.Concat(name.Normalize().Select(c => char.IsLetterOrDigit(c) || c is ' ' or '-' ? c : '_'));

    private string At(string name) => Path.Combine(path, FileStem(name) + Ending);
}
