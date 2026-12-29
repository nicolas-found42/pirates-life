namespace OnTheAccount.Sim;

public enum RivalStatus { Active, Captured, Lost, Retired, Recruited }
public enum RivalGoal { Raid, Trade, Hide, Repair, Ally, Feud, Hunt }

public sealed class RivalRelation
{
    [Limits(0, 100)] public double Respect { get; set; }
    [Limits(0, 100)] public double Fear { get; set; }
    [Limits(0, 100)] public double Grudge { get; set; }
}

public sealed partial class Rival
{
    public required string Id { get; init; }
    public string? ProfileKey { get; init; }
    public string? Alias { get; init; }
    public int? Vessel { get; set; }
    public RivalStatus Status { get; set; }
    public RivalGoal Goal { get; set; }
    public required string Home { get; set; }
    public string? Port { get; set; }
    public string? Other { get; set; }
    public Nation? Patron { get; set; }
    [Limits(0, 2e9)] public double Fortune { get; set; }
    public int Prizes { get; set; }
    public int CitiesSacked { get; set; }
    public int Trips { get; set; }
    public int RaidsSincePort { get; set; }
    public int Refits { get; set; }
    public int Hires { get; set; }
    public double Started { get; init; }
    public double ReviewOn { get; set; }
    public double LastSeenPlayer { get; set; } = -1;
    public string? PlayerOff { get; set; }
    public RivalRelation ToPlayer { get; init; } = new();
    public Dictionary<string, RivalRelation> Relations { get; init; } = [];
}

public sealed record RivalProfile
{
    public required string Name { get; init; }
    public required string Ship { get; init; }
    public required string Kind { get; init; }
    public required string Home { get; init; }
    public required string Description { get; init; }
    public required bool History { get; init; }
    public bool ClassicNine { get; init; }
    public string HistoricalEra { get; init; } = "";
    [Limits(1690, 1722)] public required int Year { get; init; }
    [Limits(0, 10)] public required int Boldness { get; init; }
    [Limits(0, 10)] public required int Cruelty { get; init; }
    [Limits(0, 10)] public required int Cunning { get; init; }
    [Limits(0, 10)] public required int Loyalty { get; init; }
    [Limits(0, 10)] public required int Showmanship { get; init; }
    public Nation? Origin { get; init; }
    public Nation? Patron { get; init; }
    public string[] CrewNames { get; init; } = [];
    public string FaceOffTemperament { get; init; } = "steady";
    [Limits(0, 100000)] public double Fortune { get; init; } = 450;
    [Limits(500, 100000)] public double RetirementFortune { get; init; } = 4800;
}

public sealed record RivalTuning
{
    public required Dictionary<string, RivalProfile> Cast { get; init; }

    public void Validate(IReadOnlyDictionary<string, TownData> towns, IReadOnlyDictionary<string, ShipClass> ships)
    {
        if (!Cast.Values.Any(profile => !profile.History && profile.Year == 1690))
            throw new DataFileException("career.json", "rivals.cast", "needs an invented captain for replacement crews");
        foreach (var (id, profile) in Cast)
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(profile.Name) || string.IsNullOrWhiteSpace(profile.Ship) ||
                string.IsNullOrWhiteSpace(profile.Description) || !ships.ContainsKey(profile.Kind) ||
                !towns.TryGetValue(profile.Home, out var home) || !home.Haven ||
                profile.FaceOffTemperament is not ("steady" or "proud" or "cautious" or "hunter" or "wily") ||
                profile.CrewNames.Any(string.IsNullOrWhiteSpace))
                throw new DataFileException("career.json", $"rivals.cast.{id}", "needs a captain, ship, haven and recognized temperament");
    }

    [Limits(20, 45)] public int Month { get; init; } = 30;
    [Limits(60, 700)] public int SailRange { get; init; } = 250;
    [Limits(1, 30)] public int CrewCost { get; init; } = 5;
    [Limits(.02, .45)] public double RepairCost { get; init; } = .22;
    [Limits(2, 50)] public double RecruitShare { get; init; } = 14;
}

public sealed partial record CareerData
{
    public required RivalTuning Rivals { get; init; }
}

public sealed partial class CareerState
{
    public List<Rival> Rivals { get; init; } = [];
    public ulong RivalLuck { get; set; }
    public int NextRival { get; set; } = 1;
}

public sealed record RivalChronicle(string RivalId, double Day, string Text);

public sealed partial class CareerState
{
    public List<RivalChronicle> RivalChronicle { get; init; } = [];
}
