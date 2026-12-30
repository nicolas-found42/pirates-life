using System.Security.Cryptography;
using System.Text;

namespace OnTheAccount.Sim;

/// <summary>One individual clickable achievement recap shown on retirement and the career roll (END-08).</summary>
public sealed record AchievementRecap(
    string Category,
    string Title,
    string Detail,
    DateOnly? Date = null,
    int? CeremonyId = null);

/// <summary>A completed captain's record, independent of the original save slot.</summary>
public sealed record CareerRollEntry(
    string Captain, string Title, string? Occupation, DateOnly Date, int Age, double Score,
    int Voyages, double Fortune, CaptainProfile Profile, FameLine[] Fame)
{
    public string? Residence { get; init; }
    public Difficulty? FinalDifficulty { get; init; }
    public string? OccupationReason { get; init; }
    public string[]? Companions { get; init; }
    public int LandAcres { get; init; }
    public double ProtectedSavings { get; init; }
    public AchievementRecap[]? Achievements { get; init; }
}

/// <summary>The best completed careers in a local directory. Each career leaves a single durable record.</summary>
public sealed class CareerRoll(string path)
{
    public static readonly (string Source, double Weight)[] CanonicalSources =
    [
        ("Wealth", 20),
        ("Main story", 20),
        ("Rank", 15),
        ("Rivals", 15),
        ("Treasure and legends", 10),
        ("Relationships and officers", 10),
        ("Hideout", 10),
    ];

    public static IReadOnlyList<FameLine> NormalizedFame(CareerRollEntry entry)
    {
        var bySource = entry.Fame.ToDictionary(line => line.Source, StringComparer.Ordinal);
        return CanonicalSources.Select(spec =>
            bySource.TryGetValue(spec.Source, out var found) ? found : new FameLine(spec.Source, 0, spec.Weight)).ToArray();
    }

    public static string DifficultyLabel(Difficulty? difficulty) => difficulty switch
    {
        Difficulty.Landsman => "Landsman",
        Difficulty.AbleSeaman => "Able Seaman",
        Difficulty.SeaDog => "Sea Dog",
        Difficulty.Terror => "Terror",
        _ => "Unrecorded in this entry",
    };

    public IReadOnlyList<CareerRollEntry> Top(int count = 12)
    {
        if (count <= 0 || !Directory.Exists(path)) return [];
        return Directory.EnumerateFiles(path, "*.retired")
            .Order(StringComparer.Ordinal)
            .Select(Read)
            .OfType<CareerRollEntry>()
            .OrderByDescending(entry => entry.Score)
            .ThenBy(entry => entry.Captain, StringComparer.OrdinalIgnoreCase)
            .ThenBy(entry => entry.Date)
            .ThenBy(entry => entry.Title, StringComparer.Ordinal)
            .Take(count)
            .ToArray();
    }

    public void Record(Career career)
    {
        if (career.Epilogue is not { } ending) return;
        var entry = new CareerRollEntry(career.State.Captain, ending.Title, ending.Occupation,
            ending.Date, ending.Age, ending.Score, career.State.Deeds.Voyages, career.Company.Fortune,
            career.State.Profile, career.Fame.ToArray())
        {
            Residence = ending.Residence,
            FinalDifficulty = career.State.Difficulty,
            OccupationReason = ending.OccupationReason,
            Companions = ending.Companions,
            LandAcres = ending.LandAcres,
            ProtectedSavings = ending.ProtectedSavings,
            Achievements = career.AchievementRecaps().ToArray(),
        };
        // Old completed saves have no ID. Hash only the original 10-field entry shape
        // so reopening a pre-Stage-17 retired save matches its existing filename instead
        // of writing a duplicate record.
        var legacyEntry = new
        {
            entry.Captain,
            entry.Title,
            entry.Occupation,
            entry.Date,
            entry.Age,
            entry.Score,
            entry.Voyages,
            entry.Fortune,
            entry.Profile,
            entry.Fame,
        };
        // Preserve the original ending shape for the fallback key of older saves.
        var originalEnding = new
        {
            ending.Title, ending.Lines, ending.Score, ending.Age, ending.Date, ending.Automatic,
            ending.Occupation, ending.Residence, ending.Companions, ending.LandAcres, ending.ProtectedSavings,
        };
        var key = career.State.RecordId?.ToString("N") ?? Convert.ToHexStringLower(SHA256.HashData(
            Encoding.UTF8.GetBytes(DataFile.Write(new { entry = legacyEntry, ending = originalEnding, career.State.Luck, career.World.Tick }))));
        Directory.CreateDirectory(path);
        var record = Path.Combine(path, key + ".retired");
        if (AlreadyRecorded(record)) return;
        if (career.State.RecordId is null)
        {
            var includingNewFields = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
                DataFile.Write(new { entry = legacyEntry, ending, career.State.Luck, career.World.Tick }))));
            if (AlreadyRecorded(Path.Combine(path, includingNewFields + ".retired"))) return;
        }

        // Use a different temporary path for each writer. Publishing an existing
        // career a second time must leave its original record intact.
        var temporary = Path.Combine(path, Guid.NewGuid().ToString("N") + ".part");
        try
        {
            var bytes = Encoding.UTF8.GetBytes(DataFile.Write(entry));
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
            {
                file.Write(bytes);
                file.Flush(flushToDisk: true);
            }

            try { File.Move(temporary, record); }
            catch (IOException) when (File.Exists(record)) { }
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    /// <summary>Clear the roll and retain empty identity markers to prevent old saves repopulating it.</summary>
    public void Clear()
    {
        if (!Directory.Exists(path)) return;
        foreach (var record in Directory.EnumerateFiles(path, "*.retired"))
        {
            using (File.Open(Path.ChangeExtension(record, ".cleared"), FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite)) { }
            File.Delete(record);
        }
    }

    private static bool AlreadyRecorded(string file) =>
        File.Exists(file) || File.Exists(Path.ChangeExtension(file, ".cleared"));

    private static CareerRollEntry? Read(string file)
    {
        try
        {
            var record = DataFile.Parse<CareerRollEntry>(File.ReadAllText(file), Path.GetFileName(file));
            return Valid(record) ? record : null;
        }
        catch (DataFileException) { return null; }
        catch (FileNotFoundException) { return null; }
    }

    private static bool Valid(CareerRollEntry record)
    {
        if (string.IsNullOrWhiteSpace(record.Captain) || string.IsNullOrWhiteSpace(record.Title)
            || record.Profile is not { Portrait: >= 0 and < 3 } profile || !Enum.IsDefined(profile.Gender)
            || profile.Nation is not (Nation.England or Nation.France or Nation.Spain or Nation.Netherlands)
            || !Enum.IsDefined(profile.Specialty) || record.Age is < 20 or > 52
            || !double.IsFinite(record.Fortune) || record.Fortune < 0 || record.Voyages < 0
            || record.Score is not (>= 0 and <= 150.000000001)
            || record.Fame is not { Length: 7 }) return false;

        var total = 0.0;
        foreach (var line in record.Fame)
        {
            if (line is null || string.IsNullOrWhiteSpace(line.Source) || line.Weight is not (10 or 15 or 20)
                || line.Earned is not (>= 0 and <= 30.000000001) || line.Earned > line.Weight * 1.5 + 1e-9)
                return false;
            total += line.Earned;
        }
        return Math.Abs(total - record.Score) < 1e-9;
    }
}
