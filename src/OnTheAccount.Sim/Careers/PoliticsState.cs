namespace OnTheAccount.Sim;

/// <summary>How two nations stand in these waters.</summary>
public sealed class Pact
{
    public required Nation A { get; init; }
    public required Nation B { get; init; }

    /// <summary>What Europe has ordered.</summary>
    public required bool Crown { get; set; }

    /// <summary>What the governors here have agreed instead, until the day given.</summary>
    public bool? Local { get; set; }
    public double Until { get; set; }

    /// <summary>The day the present state began.</summary>
    public double Since { get; set; }

    /// <summary>What the captain believes.</summary>
    public bool Heard { get; set; }
    public double? HeardOn { get; set; }
    public double? HeardUntil { get; set; }
    /// <summary>True when a war/peace change has been reported to the captain but not yet briefed in an audience.</summary>
    public bool NewlyHeard { get; set; }

    [System.Text.Json.Serialization.JsonIgnore] public bool War => Local ?? Crown;
    public bool Between(Nation a, Nation b) => A == a && B == b || A == b && B == a;
}

/// <summary>A declaration or a treaty on its way.</summary>
/// <param name="Local">Agreed between governors, and lasting only this many days. 0 comes from Europe and lasts.</param>
/// <param name="Lost">Couriers that never arrived.</param>
public sealed record Decree(Nation By, Nation With, bool War, double Local = 0, int Lost = 0);

/// <summary>A decree waiting for a ship.</summary>
public sealed record Unsent(double Due, Decree Decree);

/// <summary>Two nations that both hold you high have gone to war, and one of them will be disappointed.</summary>
public sealed record Divided(Nation A, Nation B, double Until, bool Told = false);

/// <summary>Where a nation last heard of you.</summary>
public sealed record Sighting(Vec2 At, double Day);

/// <summary>A standing-changing action remembered for the crown's next governor audience recap.</summary>
public sealed record ServiceNote(double Day, bool Favorable, string Action, double Delta);

/// <summary>What is between you and one nation, apart from its opinion of you.</summary>
public sealed class Service
{
    /// <summary>0 without a commission, and otherwise a place in the list of ranks counted from 1.</summary>
    public int Rank { get; set; }

    /// <summary>Highest rank ever reached with this crown so land grants are awarded once per step.</summary>
    public int HighestRank { get; set; }

    /// <summary>Landed estate granted by this crown, in units of 50 acres (CROWN-01).</summary>
    public int LandAcres { get; set; }

    /// <summary>What last changed its mind about you.</summary>
    public string Why { get; set; } = "";

    /// <summary>Standing-changing merits and offenses logged since the last governor audience for this crown.</summary>
    public List<ServiceNote> PendingNotes { get; init; } = [];

    /// <summary>Points lost in lawful raids, some of which peace forgives.</summary>
    public double Lawful { get; set; }
    public Sighting? Seen { get; set; }

    /// <summary>The day the next hunter may sail.</summary>
    public double HunterAfter { get; set; }

    public int Fines { get; set; }
    public bool Envoy { get; set; }

    /// <summary>You have promised to leave their ships alone until this day, and may be offered no other pardon before the second.</summary>
    public double PardonUntil { get; set; }
    public double NextPardon { get; set; }

    public double SupportAfter { get; set; }
    public double NameAfter { get; set; }
}

/// <summary>What sort of governor you spoke for.</summary>
public enum Leaning { None, Trader, Soldier, Friend }

/// <summary>A warship that sails with you.</summary>
public sealed record Consort(int Vessel, double Until);
