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
