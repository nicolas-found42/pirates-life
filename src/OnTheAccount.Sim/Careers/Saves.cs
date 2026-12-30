using System.Globalization;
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

    public static string ExplainProblem(DataFileException error)
    {
        if (error.Field == "(whole file)" && error.Problem.StartsWith("The original PC game", StringComparison.Ordinal))
            return "The original PC game’s saves are incompatible with On the Account. Start a new career or open an On the Account .career save.";
        if (error.Field == "version")
        {
            var detail = error.Problem.TrimEnd('.');
            return error.Problem.Contains("newer version", StringComparison.OrdinalIgnoreCase)
                ? $"This save version {detail}. Update On the Account before opening it; your other saves were not changed."
                : $"This save version {detail}. Choose another slot or recover an earlier backup.";
        }
        return "This file is damaged, unreadable, or is not an On the Account career save. Choose another slot or recover an earlier backup.";
    }

    public static string? DiagnoseFile(string filePath, string? content = null)
    {
        if (Path.GetExtension(filePath).Equals(".pirates_savegame", StringComparison.OrdinalIgnoreCase))
            return ExplainProblem(new DataFileException(Path.GetFileName(filePath), "(whole file)",
                "The original PC game’s saves are incompatible with On the Account."));
        try
        {
            var raw = content ?? SaveFolder.ReadFile(filePath);
            using var document = JsonDocument.Parse(raw);
            var version = document.RootElement.GetProperty("version").GetInt32();
            if (version > Sim.Career.SaveVersion)
                return ExplainProblem(new DataFileException(Path.GetFileName(filePath), "version",
                    $"is {version}, from a newer version of the game"));
            if (version < 1)
                return ExplainProblem(new DataFileException(Path.GetFileName(filePath), "version",
                    "is not a supported save version"));
            return null;
        }
        catch (DataFileException e)
        {
            return ExplainProblem(e);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return ExplainProblem(new DataFileException(Path.GetFileName(filePath), "(whole file)", "is damaged, or isn't a save"));
        }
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
            return $"{captain.GetProperty("captain").GetString()} · {date.ToString("d MMM yyyy", CultureInfo.InvariantCulture)} · {last}";
        }
        catch (Exception e) when (e is DataFileException or JsonException or InvalidOperationException or KeyNotFoundException or ArgumentOutOfRangeException or FormatException)
        {
            return "Cannot read this record. Open for details.";
        }
    }

    public static string SlotRole(string name, bool singleSave, bool previous = false)
    {
        if (previous) return "Earlier backup";
        if (singleSave) return "Single save";
        if (name.EndsWith(" - before battle", StringComparison.OrdinalIgnoreCase)) return "Before battle";
        if (name.EndsWith(" - quicksave", StringComparison.OrdinalIgnoreCase)) return "Quick-save";
        if (name.EndsWith(" - latest", StringComparison.OrdinalIgnoreCase)) return "Latest autosave";
        return "Manual save";
    }

    public string DescribeProgress(string name, int defaultYear, bool previous = false, Func<string, string>? placeName = null)
    {
        try
        {
            var raw = Read(name, previous);
            using var json = JsonDocument.Parse(raw);
            var save = json.RootElement;
            if (save.TryGetProperty("version", out var versionProp) && versionProp.ValueKind == JsonValueKind.Number)
            {
                var version = versionProp.GetInt32();
                if (version > Career.SaveVersion)
                    return $"From a newer version of the game (v{version}). Open for details.";
            }
            var captain = save.GetProperty("career");
            var year = captain.TryGetProperty("startYear", out var start) && start.ValueKind == JsonValueKind.Number && start.GetInt32() > 0
                ? start.GetInt32() : defaultYear;
            var world = save.GetProperty("world");
            var date = Career.OpeningDate(year).AddDays((int)Math.Floor(world.GetProperty("day").GetDouble()));
            var single = captain.TryGetProperty("singleSave", out var singleProp) && singleProp.ValueKind == JsonValueKind.True;
            var role = SlotRole(name, single, previous);
            var where = captain.TryGetProperty("inPort", out var portProp) && portProp.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(portProp.GetString())
                ? placeName?.Invoke(portProp.GetString()!) ?? portProp.GetString()!
                : "At sea";
            double cargo = 0;
            if (captain.TryGetProperty("company", out var company) && company.TryGetProperty("cargo", out var hold) && hold.ValueKind == JsonValueKind.Object)
                foreach (var item in hold.EnumerateObject())
                    if (item.Value.ValueKind == JsonValueKind.Number) cargo += item.Value.GetDouble();
            double? hull = null;
            if (world.TryGetProperty("ships", out var ships) && ships.ValueKind == JsonValueKind.Array)
                foreach (var ship in ships.EnumerateArray())
                    if (ship.TryGetProperty("id", out var idProp) && idProp.ValueKind == JsonValueKind.Number && idProp.GetInt32() == 0
                        && ship.TryGetProperty("hull", out var hullProp) && hullProp.ValueKind == JsonValueKind.Number)
                    {
                        hull = Math.Clamp(hullProp.GetDouble(), 0, 1);
                        break;
                    }
            var log = captain.GetProperty("log");
            var last = log.GetArrayLength() == 0 ? "Beginning the voyage" : log[log.GetArrayLength() - 1].GetProperty("text").GetString();
            var hullText = hull is { } h ? $" · Hull {Math.Round(h * 100).ToString("0", CultureInfo.InvariantCulture)}%" : "";
            var cargoText = $" · Cargo {Math.Round(cargo).ToString("0", CultureInfo.InvariantCulture)} t";
            return $"{role} · {captain.GetProperty("captain").GetString()} · {date.ToString("d MMM yyyy", CultureInfo.InvariantCulture)} · {where}{hullText}{cargoText} · {last}";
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
