namespace OnTheAccount.Sim;

public sealed partial record CareerData
{
    public required OfficerTuning Officers { get; init; }
}

public sealed partial class CareerState
{
    public List<string> DepartedOfficers { get; init; } = [];
    public OfficerDispute? OfficerDispute { get; set; }
    public double NextOfficerDispute { get; set; }
}

public sealed partial class Officer
{
    public OfficerQuest Quest { get; set; }
    public double WarnedUntil { get; set; }
    public double NextBonus { get; set; }
}

public enum OfficerQuest { Unoffered, Promised, Ready, Fulfilled, Abandoned }

public sealed record OfficerAction(string Key, string Title, string? Closed = null);

public sealed record OfficerDispute(string Cautious, string Reckless, double Until);

public sealed record OfficerTuning
{
    public required Dictionary<string, OfficerProfile> Roster { get; init; }
    [Limits(0, 0.2)] public required double CooperSavingPerSkill { get; init; }
    [Limits(0.5, 5)] public required double CookMoralePerSkill { get; init; }
    [Limits(0.001, 0.01)] public required double HullPatchPerSkill { get; init; }
    [Limits(0.001, 0.01)] public required double SailPatchPerSkill { get; init; }
    [Limits(1, 90)] public required double WarnBelow { get; init; }
    [Limits(1, 100)] public required double ReassuredAt { get; init; }
    [Limits(1, 365)] public required double WarningDays { get; init; }
    [Limits(1, 10000)] public required int Bonus { get; init; }
    [Limits(1, 365)] public required double BonusDays { get; init; }
    [Limits(1, 100)] public required double BonusLoyalty { get; init; }
    [Limits(1, 100)] public required double Danger { get; init; }
    [Limits(1, 365)] public required double FirstDisputeDays { get; init; }
    [Limits(1, 365)] public required double DisputeDays { get; init; }
    [Limits(1, 2000)] public required double DisputeRest { get; init; }

    internal void Validate(IReadOnlyDictionary<string, TownData> towns)
    {
        if (!Roster.Values.Where(p => !p.Passenger).Select(p => p.Job).ToHashSet().SetEquals(Enum.GetValues<Job>()) ||
            ReassuredAt <= WarnBelow)
            throw new DataFileException("career.json", "officers", "needs a tavern candidate for every job and a recovery point above the warning");
        foreach (var (id, officer) in Roster)
            if (string.IsNullOrWhiteSpace(id) || !Enum.IsDefined(officer.Job) || !Enum.IsDefined(officer.Temperament) || !towns.ContainsKey(officer.HireAt) ||
                !towns.ContainsKey(officer.AskAt) || (officer.SettleAt is null ? officer.Job != Job.Boatswain : !towns.ContainsKey(officer.SettleAt)) ||
                (officer.Good is { } good ? !Enum.IsDefined(good) || officer.Tons == 0 : officer.Tons != 0) ||
                new[] { officer.Name, officer.Bio, officer.Goal, officer.Lead, officer.Next, officer.Ask, officer.Settle, officer.Done }.Any(string.IsNullOrWhiteSpace))
                throw new DataFileException("career.json", $"officers.roster.{id}", "has an incomplete officer, port or goal");
    }
}

public sealed record OfficerProfile
{
    public required string Name { get; init; }
    public required Job Job { get; init; }
    public required Disposition Temperament { get; init; }
    [Limits(1, 3)] public required int Skill { get; init; }
    [Limits(0, 10000)] public required int Fee { get; init; }
    [Limits(1, 100)] public required double Loyalty { get; init; }
    public required string HireAt { get; init; }
    public bool Passenger { get; init; }
    public required string Bio { get; init; }
    public required string Goal { get; init; }
    public required string AskAt { get; init; }
    public string? SettleAt { get; init; }
    [Limits(0, 10000)] public int Cost { get; init; }
    public Good? Good { get; init; }
    [Limits(0, 500)] public int Tons { get; init; }
    public required string Lead { get; init; }
    public required string Next { get; init; }
    public required string Ask { get; init; }
    public required string Settle { get; init; }
    public required string Done { get; init; }
}
