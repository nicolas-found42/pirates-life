namespace OnTheAccount.Sim;

public enum SettlementKind { European, Mission, Village, Haven }

public enum SettlementProsperity { Poor, Modest, Prosperous }

public enum SettlementJobKind { SupplyProvisions, SupplyCloth, MayorDispatch }

public sealed class SettlementJob
{
    public required SettlementJobKind Kind { get; init; }
    public required string TargetPort { get; init; }
    public Good? Cargo { get; init; }
    public int Tons { get; init; }
    public int Pay { get; init; }
    public bool Accepted { get; set; }
    public bool Completed { get; set; }
}

/// <summary>A visitable minor coastal community whose position varies by career seed.</summary>
public sealed class Settlement
{
    public required string Mark { get; init; }
    public required string Name { get; init; }
    public required SettlementKind Kind { get; set; }
    public required Nation Nation { get; set; }
    public required string Leader { get; set; }
    public SettlementProsperity Prosperity { get; set; } = SettlementProsperity.Poor;
    public double Purse { get; set; }
    public double Provisions { get; set; }
    public Good Staple { get; set; }
    public double StapleStock { get; set; }
    public int Recruits { get; set; }
    public int? CannonStock { get; set; }
    public Dictionary<Good, int> TradeStocks { get; init; } = [];

    /// <summary>Small European settlements enforce crown merchant refusal unevenly.</summary>
    public bool StrictTrade { get; init; }
    public bool Discovered { get; set; }
    public bool HasHolyRelic { get; set; }
    public bool RelicInTransit { get; set; }
    public double LastVisitDay { get; set; } = -1;
    public double IntercededUntil { get; set; }
    public double CharityUntil { get; set; }
    public double RaidCooldownUntil { get; set; }
    public double CivicEscortUntil { get; set; }
    public double HealedOnDay { get; set; } = -1;
    public SettlementJob? Job { get; set; }
}

public sealed record SettlementQuote(Good Good, double Buy, double Sell, double Stock, string? Refusal);

/// <summary>Property saved by loyal crew members when the captain is imprisoned.</summary>
public sealed class CrewStash
{
    public required string Port { get; init; }
    public required double Gold { get; init; }
    public required List<Fitting> Fittings { get; init; }
    public required Dictionary<Good, double> Cargo { get; init; }
    public Prize? Prize { get; init; }
    public required double SavedDay { get; init; }
}

public sealed partial class CareerState
{
    public List<Settlement> Settlements { get; init; } = [];
    public bool RelicsSeeded { get; set; }
    public CrewStash? CrewStash { get; set; }
}
