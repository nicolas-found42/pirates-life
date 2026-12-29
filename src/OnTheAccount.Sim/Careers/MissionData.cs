namespace OnTheAccount.Sim;

public enum Errand
{
    /// <summary>See a ship safely in.</summary>
    Escort,

    /// <summary>Carry somebody's cargo.</summary>
    Freight,

    /// <summary>Carry terms from one governor to another.</summary>
    Envoy,

    /// <summary>Find a warship or a pirate, and take or sink her.</summary>
    Hunt,

    /// <summary>Stop a ship before she gets in.</summary>
    Intercept,

    /// <summary>Lie off an enemy port and let nobody in.</summary>
    Blockade,

    /// <summary>Bring what a town has run short of.</summary>
    Supply,

    /// <summary>Fetch the people off a lost ship.</summary>
    Rescue,
}

public enum Giver { Governor, Merchant, Tavern, Officer }

public enum Progress { Offered, Taken, Done, Failed }

/// <summary>Something you have been asked to do. It always concerns a ship, a shortage or a loss that is really there.</summary>
public sealed class Mission
{
    public required int Id { get; init; }
    public required Errand Kind { get; init; }
    public required Giver Giver { get; set; }
    public string? Sponsor { get; set; }

    /// <summary>Who thanks you for it. Pirates stand for the brethren in the havens.</summary>
    public required Nation For { get; init; }

    /// <summary>The port it was offered in, and where it takes you.</summary>
    public required string From { get; init; }
    public required string To { get; init; }
    public required string Title { get; init; }
    public required string Story { get; init; }

    /// <summary>The ship it concerns, and what she is called when she is gone.</summary>
    public int? Vessel { get; init; }
    public string Ship { get; init; } = "";
    public Good? Cargo { get; init; }
    public double Tons { get; init; }

    /// <summary>Where to look, and the day that was known.</summary>
    public Vec2? Spot { get; set; }
    public double SpotDay { get; set; }

    /// <summary>The nation it is aimed at, when there is one.</summary>
    public Nation? Against { get; init; }

    /// <summary>What a courier or an envoy carries.</summary>
    public Decree? Decree { get; init; }
    public required double Pay { get; init; }
    public required double Standing { get; init; }

    /// <summary>Time for the whole job, including the return trip. Castaways may need picking up sooner.</summary>
    public required double Days { get; init; }
    public double Until { get; set; }
    public Progress State { get; set; }

    /// <summary>Tons of the cargo asked for that you bought from the very town that wants them.</summary>
    public double Drawn { get; set; }

    /// <summary>Days on station, or 1 with the castaways aboard.</summary>
    public double Along { get; set; }

    /// <summary>Metres the convoy has sailed, and how many of them we guarded.</summary>
    public double Sailed { get; set; }
    public double Guarded { get; set; }
    public string? EscortOutcome { get; set; }
}

/// <summary>People left on a beach when a ship was lost.</summary>
/// <param name="Place">The landmark they are at.</param>
public sealed record Castaways(string Ship, Nation Nation, string Place, double Day, int People);

public sealed record ErrandTuning
{
    /// <summary>Pesos and standing for doing it, before rank and distance.</summary>
    [Limits(0, 100000)] public required double Pay { get; init; }
    [Limits(0, 100)] public required double Standing { get; init; }
}

public sealed record MissionTuning
{
    public required Dictionary<Errand, ErrandTuning> Errands { get; init; }

    /// <summary>Offers in one place at once, and how many you can have in hand.</summary>
    [Limits(0, 10)] public required int Offers { get; init; }
    [Limits(1, 20)] public required int Most { get; init; }

    /// <summary>How far off, in metres, a mission can take you.</summary>
    [Limits(100, 20000)] public required double Reach { get; init; }

    /// <summary>Extra pesos for each metre to sail.</summary>
    [Limits(0, 10)] public required double PayPerMetre { get; init; }

    /// <summary>Metres a slow captain covers in a day, and days on top of that for everything else.</summary>
    [Limits(1, 1000)] public required double MetresPerDay { get; init; }
    [Limits(0, 1000)] public required double SpareDays { get; init; }

    /// <summary>What dropping a mission costs with whoever gave it.</summary>
    [Limits(0, 100)] public required double Dropped { get; init; }

    /// <summary>Share of the pay for a ship that got in without you.</summary>
    [Limits(0, 1)] public required double WithoutYou { get; init; }

    /// <summary>How near you must be to a ship to count as being with her.</summary>
    [Limits(10, 5000)] public required double Company { get; init; }

    /// <summary>Where raiders wait, measured from the port she is bound for, and the range they come out from.</summary>
    [Limits(100, 5000)] public required double Lurk { get; init; }
    [Limits(100, 5000)] public required double Pounce { get; init; }

    /// <summary>Seconds alongside before a raider has taken her.</summary>
    [Limits(1, 120)] public required double TakeSeconds { get; init; }

    /// <summary>How near counts as a blockade, and the days it has to last.</summary>
    [Limits(50, 3000)] public required double Station { get; init; }
    [Limits(1, 365)] public required double StationDays { get; init; }

    /// <summary>How near a beach the boat has to be sent from.</summary>
    [Limits(20, 500)] public required double Boat { get; init; }

    /// <summary>Days after which there is nobody left on a beach.</summary>
    [Limits(1, 1000)] public required double CastawayDays { get; init; }

    /// <summary>Days before a town asks for something you bought there.</summary>
    [Limits(0, 1000)] public required double DrawnDays { get; init; }
}
