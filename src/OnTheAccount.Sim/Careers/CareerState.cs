namespace OnTheAccount.Sim;

public enum Trade { Merchant, Warship, Pirate }

/// <summary>A ship somewhere on the map, sailing from one place to another for a reason.</summary>
public sealed class Vessel
{
    internal Passage.LegSailing Sailing;

    public required int Id { get; init; }
    public required string Name { get; set; }
    public required string Kind { get; set; }
    public required Nation Nation { get; init; }
    public required Trade Trade { get; init; }
    public required string Temper { get; set; }
    public required string From { get; set; }
    public required string To { get; set; }

    /// <summary>The rest of her way there, and the metres of it she has sailed. Empty while she lies in port.</summary>
    public required Vec2[] Way { get; set; }
    public required double Along { get; set; }
    public required Vec2 Position { get; set; }
    public required Dictionary<Good, double> Cargo { get; init; }
    public required double Gold { get; set; }
    public required double Crew { get; set; }
    public required int Guns { get; set; }
    public required double Hull { get; set; }
    public required double Sails { get; set; }

    /// <summary>The day she sails again. Only means something in port.</summary>
    public required double SailsOn { get; set; }

    /// <summary>The day she departed on her current passage. Null while lying in port or in legacy saves.</summary>
    public double? SailedOn { get; set; }

    /// <summary>In port, or gone beyond the map, when true.</summary>
    public required bool Lying { get; set; }

    /// <summary>Her ship while she is near the player, and -1 while she is only a mark on the chart.</summary>
    public required int Ship { get; set; }

    public Dispatch? Dispatch { get; set; }
    public string? Passenger { get; set; }

    /// <summary>Sent out to find the captain.</summary>
    public bool Hunting { get; set; }

    /// <summary>True once the captain has heard that she was sent.</summary>
    public bool Told { get; set; }

    /// <summary>The ship she is lying in wait for.</summary>
    public int? Prey { get; set; }

    /// <summary>What she has noticed about your colours, and how much it takes before she is sure.</summary>
    public double Doubt { get; set; }
    public double Wits { get; set; } = 1;

    /// <summary>You have attacked her, or let her go, since she was last in port. Nobody is thanked twice for that.</summary>
    public string? MinorHavenCall { get; set; }
    public double MinorHavenAfter { get; set; }
    public string? PatrolHarbour { get; set; }
    public double PatrolUntil { get; set; }
    public bool Harried { get; set; }
    public bool Spared { get; set; }
    public double Laden => Cargo.Values.Sum();
}

/// <summary>The changing side of a town.</summary>
public sealed class Port
{
    /// <summary>Only changes of flag belong in the save. The opening charter lives on the chart.</summary>
    public Nation? Ruler { get; set; }
    public bool AssaultPlans { get; set; }
    public double AssaultUntil { get; set; }
    public double AssaultAlarmUntil { get; set; }
    public double DefenceLoss { get; set; }
    public int Population { get; set; }
    public int Garrison { get; set; }
    public int Fort { get; set; }
    public double Wealth { get; set; }
    public string Governor { get; set; } = "";
    public double TreatyUntil { get; set; }
    public double StormUntil { get; set; }
    public double MalariaUntil { get; set; }
    public double SugarBonus { get; set; }
    public bool HasHolyRelic { get; set; }
    public Dictionary<Good, double> RaidUntil { get; init; } = [];

    /// <summary>How much trouble you have made off this coast. It fades.</summary>
    public double Heat { get; set; }
    public Leaning Leaning { get; set; }
    public List<Overdue> Expected { get; init; } = [];
    public double Inspection { get; set; }
    public bool TavernGuardSettled { get; set; }
    public string Tidings { get; set; } = "";
    public double TidingsUntil { get; set; }
    public int Visits { get; set; }
    public int Deliveries { get; set; }
    public Dictionary<string, Report> Post { get; init; } = [];
    public required Dictionary<Good, double> Stores { get; init; }
    public int? CannonStock { get; set; }
    public int CannonStockDay { get; set; }
    public required double Purse { get; set; }
    public required double Men { get; set; }

    /// <summary>The last cargo of each good to come in, for explaining the price.</summary>
    public required Dictionary<Good, Landing> Landings { get; init; }

    /// <summary>The day you last bought each good here. A shortage of your own making is nobody's favour.</summary>
    public Dictionary<Good, double> Drawn { get; init; } = [];

    /// <summary>True once the merchant has given a penniless captain something to eat on this visit.</summary>
    public required bool Charity { get; set; }
}

public sealed record Landing(double Day, string Ship, double Tons);

/// <summary>A captured ship that sails with you.</summary>
public sealed partial class Prize
{
    /// <summary>Officer id. An uncommanded prize travels in tow and is sold at division.</summary>
    public string? Captain { get; set; }
    public required string Name { get; set; }
    public required string Kind { get; init; }
    public required double Hull { get; set; }
    public required double Sails { get; set; }
    public required int Guns { get; set; }
    public required int Ship { get; set; }
}

/// <summary>Your crew and what they have earned together.</summary>
public sealed class Company
{
    /// <summary>Undivided plunder, which belongs to everyone, and your own fortune from earlier divisions.</summary>
    public required double Chest { get; set; }
    public required double Fortune { get; set; }
    /// <summary>Portion of personal fortune locked into unspendable retirement savings (END-02).</summary>
    public double ProtectedSavings { get; set; }
    public required double Morale { get; set; }

    /// <summary>The day this voyage began.</summary>
    public required double Began { get; set; }

    /// <summary>
    /// How many shares the plunder is reckoned in: the most men there have been this voyage. A dead man's share goes
    /// to his family, so losing men never makes the others richer.
    /// </summary>
    public required double Shares { get; set; }

    /// <summary>Morale gained from victories and lost with shipmates. Both fade.</summary>
    public required double Pride { get; set; }
    public required double Grief { get; set; }

    /// <summary>Days of hunger not yet made good.</summary>
    public required double Hungry { get; set; }

    /// <summary>What the last crew says about being paid by you. 1 is ordinary, and it multiplies recruits.</summary>
    public required double Repute { get; set; }

    /// <summary>The mood last reported, so a change is told once.</summary>
    public required Mood Told { get; set; }
    public required Dictionary<Good, double> Cargo { get; init; }
}

public enum Mood { Mutinous, Unhappy, Restless, Content, Eager }

public enum LogKind { Sea, Battle, Crew, Nation, Trade, Port, Name }

/// <summary>One line of what happened and why.</summary>
/// <param name="Change">The figures behind it, for the detailed view.</param>
public sealed record LogLine(double Day, LogKind Kind, string Text, string? Change = null);

public sealed record Replacement(double Day, Nation Nation, Trade Trade);
public sealed record Wreck(int Ship, long Tick);

/// <summary>Everything about a career that isn't happening on the nearby sea. Saved as it stands.</summary>
public sealed partial class CareerState
{
    public List<Officer> Officers { get; init; } = [];
    [Limits(0, 365)] public double Wound { get; set; }
    /// <summary>True once the wounded-novice governor fencing-master bout has been completed.</summary>
    public bool FencingPracticeDone { get; set; }
    public required string Captain { get; init; }
    public required string Flagship { get; set; }
    public int StartYear { get; init; }
    public double StartingFortune { get; init; }

    /// <summary>True when the career keeps one save that updates by itself.</summary>
    public required bool SingleSave { get; init; }
    public required ulong Luck { get; set; }
    public ulong RouteSeed { get; set; }
    public required int NextVessel { get; set; }

    /// <summary>Whole days that have been lived through, and how far distant ships have been moved.</summary>
    public required long Calendar { get; set; }
    public required double Moved { get; set; }
    public required Company Company { get; init; }
    public required Dictionary<Nation, double> Standing { get; init; }
    public Dictionary<Nation, Service> Service { get; init; } = [];
    public List<Pact> Pacts { get; init; } = [];

    /// <summary>Acts of the crowns that have been sent out, and decrees still waiting for a ship.</summary>
    public int History { get; set; }
    public List<Unsent> Decrees { get; init; } = [];
    public Divided? Divided { get; set; }
    public Consort? Consort { get; set; }
    public Renown Renown { get; init; } = new();
    public Ensign Flag { get; set; } = new(Colours.Own);
    public List<Mission> Missions { get; init; } = [];
    public int NextMission { get; set; } = 1;
    public List<Castaways> Castaways { get; init; } = [];
    public Dictionary<string, Report> Notebook { get; init; } = [];
    public required Dictionary<string, Port> Ports { get; init; }
    public required List<Vessel> Vessels { get; init; }
    public required List<Prize> Prizes { get; init; }
    public required List<Replacement> Replacements { get; init; }
    public required List<Wreck> Wrecks { get; init; }
    public required List<LogLine> Log { get; init; }

    /// <summary>Where the flagship has been lately, for prizes to follow.</summary>
    public required List<Vec2> Wake { get; init; }

    /// <summary>The port you are in, or none at sea.</summary>
    public string? InPort { get; set; }

    /// <summary>Nobody picks a fight with you before this day.</summary>
    public required double Peace { get; set; }
    public required double GrappleRest { get; set; }
    public required double UntilLooked { get; set; }

    /// <summary>What was achieved, for the captain's log.</summary>
    public required Deeds Deeds { get; init; }
}

public sealed class Deeds
{
    public required int Prizes { get; set; }
    public required int Sunk { get; set; }
    public required int Losses { get; set; }
    public required int Voyages { get; set; }
    public required double Plunder { get; set; }
    public int Missions { get; set; }
    public int CitiesSacked { get; set; }
}
