namespace OnTheAccount.Sim;

public enum Gender { Woman, Man }
public enum Specialty { None, Gunnery, Navigation, Medicine, Charm, Cunning }
public enum Difficulty { Landsman, AbleSeaman, SeaDog, Terror }

/// <summary>Personal background, independent of any current commission or flag.</summary>
public sealed record CaptainProfile(Gender Gender, int Portrait, Nation Nation, Specialty Specialty)
{
    internal static readonly CaptainProfile Original = new(Gender.Man, 0, Nation.France, Specialty.None);
}

public sealed partial class CareerState
{
    // Earlier saves predate the choice of specialty. Keep their existing abilities.
    public CaptainProfile Profile { get; init; } = CaptainProfile.Original;
    public Difficulty Difficulty { get; set; } = Difficulty.AbleSeaman;
}

public sealed partial class Career
{
    /// <summary>The largest working yard under the captain's home flag at embarkation.</summary>
    public static string HomePort(CareerRules rules, Nation nation, int? startYear = null)
    {
        var era = FindEra(startYear ?? rules.Data.Start.Year);
        Nation EffectiveRuler(string port, TownData town) =>
            era?.SovereignOverrides.FirstOrDefault(o => o.Port == port) is { Port: not null } over ? over.Ruler : town.Nation;

        return rules.Data.Towns.Where(pair => EffectiveRuler(pair.Key, pair.Value) == nation && !pair.Value.Haven &&
            HarbourOpenAtStart(pair.Key, era?.Year ?? rules.Data.Start.Year) && rules.Chart.Map.Harbours.ContainsKey(pair.Key))
            .OrderByDescending(pair => pair.Value.Yard > 0)
            .ThenByDescending(pair => pair.Value.Population)
            .ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => pair.Key)
            .FirstOrDefault() ?? rules.Data.Start.Port;
    }

    /// <summary>The crew compares its shares with the length of this particular voyage.</summary>
    public Difficulty? SuggestedDifficulty(Division payout)
    {
        if (payout.Chest + payout.Extra < 1) return null;
        var ratio = payout.Each / Math.Max(20, payout.Expected);
        if (ratio >= 1.5 && State.Difficulty < Difficulty.Terror) return State.Difficulty + 1;
        if (ratio < .6 && State.Difficulty > Difficulty.Landsman) return State.Difficulty - 1;
        return null;
    }

    public static readonly DateOnly LastDay = new(1722, 12, 31);
    public static DateOnly LastDayFor(int startYear) => new(startYear + 32, 12, 31);
    public int Age => 20 + Math.Clamp(Date.Year - StartYear, 0, 32);

    // The last playable instant still belongs to December. An encounter already
    // in progress can be settled without advancing the calendar into a new year.
    private static double LastInstant(int startYear) =>
        Math.BitDecrement((double)(LastDayFor(startYear).DayNumber + 1 - new DateOnly(startYear, 3, 1).DayNumber));

    /// <summary>Check once an action has applied all of its consequences, including rewards earned on the final day.</summary>
    public bool FinishIfDue()
    {
        if (!Retired && Day >= World.DayLimit && CanSave) SealCareer(automatic: true);
        return Retired;
    }

    public double FameMultiplier => MultiplierFor(State.Difficulty);

    public static double MultiplierFor(Difficulty difficulty) => difficulty switch
    {
        Difficulty.Landsman => .75,
        Difficulty.AbleSeaman => 1,
        Difficulty.SeaDog => 1.25,
        Difficulty.Terror => 1.5,
        _ => throw new ArgumentOutOfRangeException(nameof(difficulty)),
    };

    public Reply ChangeDifficulty(Difficulty difficulty)
    {
        if (!Enum.IsDefined(difficulty)) return Reply.No("Choose a difficulty from the list.");
        if (FinishIfDue()) return Reply.No("Your career is over.");
        if (!CanSave) return Reply.No("Finish the encounter before changing difficulty.");
        if (difficulty == State.Difficulty) return Reply.Yes("The difficulty is unchanged.");
        RecordFame();
        State.Difficulty = difficulty;
        ApplyCaptainEffects();
        var name = difficulty switch { Difficulty.AbleSeaman => "Able Seaman", Difficulty.SeaDog => "Sea Dog", _ => difficulty.ToString() };
        var text = $"Now sailing on {name}. Future fame earns ×{FameMultiplier:0.##}.";
        Note(LogKind.Crew, text);
        return Reply.Yes(text);
    }

    private static bool ValidCaptain(CaptainProfile profile, Difficulty difficulty) =>
        profile is { Portrait: >= 0 and < 3 } && Enum.IsDefined(profile.Gender) && IsCrown(profile.Nation)
        && Enum.IsDefined(profile.Specialty) && Enum.IsDefined(difficulty);
}
