namespace OnTheAccount.Sim;

public enum CruiseTask { Trade, Raid, Scout, Guard }
public enum CruisePhase { Outbound, Working, Homeward, Waiting, Distress }

/// <summary>A prize underway on independent orders. She owns this berth until she comes back or is lost.</summary>
public sealed class Cruise
{
    public required Prize Prize { get; init; }
    public required CruiseTask Task { get; init; }
    public required string Origin { get; init; }
    public required string Destination { get; init; }
    public required string Port { get; set; }
    public required Vec2 Position { get; set; }
    public Vec2[] Way { get; set; } = [];
    public double Along { get; set; }
    public CruisePhase Phase { get; set; }
    public double WorkUntil { get; set; }
    public double ThreatAfter { get; set; }
    public double GuardAfter { get; set; }
    public double RescueBy { get; set; }
    public double Earnings { get; set; }
    public Good? Freight { get; init; }
    public int FreightTons { get; set; }
    public double MerchantShare { get; set; }
    public Report? Letter { get; set; }
    public List<CruiseSighting> Sightings { get; init; } = [];
    public int Repelled { get; set; }
    public bool Finished { get; set; }
}

public sealed record CruiseSighting(int Vessel, string Name, Nation Nation, string HeadingFor, Vec2 Position, double Day);

public sealed partial class CareerState
{
    public List<Cruise> Cruises { get; init; } = [];
    public List<CruiseSighting> ScoutSightings { get; init; } = [];
}

public sealed partial record CareerData
{
    public required CruiseTuning Cruises { get; init; }
}

public sealed record CruiseTuning
{
    /// <summary>Metres between ships when a captain can hear orders or accept aid.</summary>
    [Limits(30, 150)] public required double Alongside { get; init; }

    /// <summary>Only a ship within this range can attack or screen an assignment.</summary>
    [Limits(100, 1500)] public required double EncounterRange { get; init; }
    [Limits(100, 1500)] public required double GuardRange { get; init; }

    [Limits(5, 150)] public required double RescueDays { get; init; }
    [Limits(3, 60)] public required double RaidDays { get; init; }
    [Limits(1, 14)] public required double AshoreDays { get; init; }

    /// <summary>Chance an eligible patrol gives battle during a day's work.</summary>
    [Limits(0, 1)] public required double TradeRisk { get; init; }
    [Limits(0, 1)] public required double RaidRisk { get; init; }
    [Limits(0, 1)] public required double ScoutRisk { get; init; }
    [Limits(0, 1)] public required double GuardRisk { get; init; }
    [Limits(0, 1)] public required double RaidChance { get; init; }

    /// <summary>Share of the merchant's proceeds received by the fleet for carrying freight.</summary>
    [Limits(.01, .8)] public required double FreightFee { get; init; }
}
