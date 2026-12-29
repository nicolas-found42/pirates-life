namespace OnTheAccount.Sim;

public enum Good { Provisions, Sugar, Tobacco, Cloth, Luxuries, Hides, Logwood, Cocoa, Munitions }

public enum Nation { England, France, Spain, Pirates, Netherlands, Kalinago, Miskitu }

/// <summary>How a career works away from the guns. Loaded from game/data/career.json.</summary>
public sealed partial record CareerData
{
    public required StartData Start { get; init; }

    /// <summary>What the sea battles use in place of the ordinary numbers, now that there is a coast to run to.</summary>
    public required MeetingTuning Meeting { get; init; }
    public required TradeTuning Trade { get; init; }
    public required TrafficTuning Traffic { get; init; }
    public required CrewTuning Crew { get; init; }
    public required StandingTuning Standing { get; init; }
    public required YardTuning Yard { get; init; }
    public required LossTuning Loss { get; init; }
    public required Dictionary<Good, GoodData> Goods { get; init; }

    /// <summary>Pairs of nations at war when a career begins.</summary>
    public required Nation[][] Wars { get; init; }
    public required DiplomacyTuning Diplomacy { get; init; }
    public required ServiceTuning Service { get; init; }
    public required HunterTuning Hunters { get; init; }
    public required AmendsTuning Amends { get; init; }
    public required RenownTuning Renown { get; init; }
    public required MissionTuning Missions { get; init; }
    public required Dictionary<string, TownData> Towns { get; init; }

    /// <summary>Names a ship can take when she enters a nation's merchant, naval or pirate fleet.</summary>
    public required Dictionary<Nation, Dictionary<Trade, string[]>> ShipNames { get; init; }
}

public sealed record StartData
{
    public required int Year { get; init; }
    public required string Port { get; init; }
    public required string Ship { get; init; }
    public required string ShipName { get; init; }
    public required string Captain { get; init; }

    /// <summary>Names to pick from, for players who would rather not think of one.</summary>
    public required string[] OtherNames { get; init; }
    [Limits(1, 500)] public required int Crew { get; init; }
    [Limits(0, 100000)] public required double Fortune { get; init; }

    /// <summary>Tons of provisions aboard.</summary>
    [Limits(0, 100)] public required double Provisions { get; init; }

    /// <summary>Days before anyone comes looking for a fight.</summary>
    [Limits(0, 1000)] public required double Grace { get; init; }
}

public sealed record MeetingTuning
{
    [Limits(50, 3000)] public required double CommitRange { get; init; }
    [Limits(100, 5000)] public required double EscapeRange { get; init; }
    [Limits(0, 120)] public required double EscapeSeconds { get; init; }

    /// <summary>Metres from an anchorage where a ship can go in.</summary>
    [Limits(20, 300)] public required double HarbourRange { get; init; }

    /// <summary>How near another ship must be to take a side in a fight, and for a merchant to steer clear of one.</summary>
    [Limits(50, 2000)] public required double HelpRange { get; init; }

    /// <summary>Days after giving a hunter the slip, or losing a ship to one, before anyone else comes for you.</summary>
    [Limits(0, 365)] public required double QuietDays { get; init; }

    /// <summary>Seconds after breaking off a boarding before the ships can grapple again.</summary>
    [Limits(1, 60)] public required double GrappleRest { get; init; }
}

public sealed record GoodData
{
    public required string Name { get; init; }

    /// <summary>Pesos a ton with the usual amount in store.</summary>
    [Limits(1, 1000)] public required double Price { get; init; }

    /// <summary>What a ship from beyond the map pays for a ton and gets for it, as a share of the ordinary price. 0 is not traded.</summary>
    [Limits(0, 3)] public required double AbroadCosts { get; init; }
    [Limits(0, 3)] public required double AbroadPays { get; init; }
}

public sealed record TradeTuning
{
    [Limits(1, 3)] public required double BoatPremium { get; init; }
    [Limits(1, 3)] public required double StormPrice { get; init; }
    [Limits(1, 3)] public required double RaidPrice { get; init; }
    [Limits(1, 3)] public required double WarPrice { get; init; }

    /// <summary>Price = ordinary price × (usual store ÷ present store) to this power, kept between the limits.</summary>
    [Limits(0.05, 2)] public required double Steepness { get; init; }
    [Limits(0.05, 1)] public required double Lowest { get; init; }
    [Limits(1, 20)] public required double Highest { get; init; }

    /// <summary>What a merchant pays you, as a share of the price you would pay.</summary>
    [Limits(0.3, 1)] public required double Pays { get; init; }

    /// <summary>Days for a merchant's purse, or a tavern full of men, to come most of the way back.</summary>
    [Limits(1, 3650)] public required double PurseDays { get; init; }
    [Limits(1, 3650)] public required double MenDays { get; init; }

    /// <summary>Days a visit to a port takes.</summary>
    [Limits(0, 60)] public required double VisitDays { get; init; }
}

public sealed record TrafficTuning
{
    /// <summary>How many merchants and warships of each nation sail these waters, and how many pirates.</summary>
    public required Dictionary<Nation, int> Merchants { get; init; }
    public required Dictionary<Nation, int> Warships { get; init; }

    /// <summary>What kinds of ship each nation uses for trade, for war and for piracy, and how common each is beside the others.</summary>
    public required Dictionary<Trade, Dictionary<Nation, Dictionary<string, double>>> Fleets { get; init; }

    /// <summary>Kinds of ship that carry this many times the usual money.</summary>
    public required Dictionary<string, double> Treasure { get; init; }

    /// <summary>A merchant's owners pay for only this share of the men a fighting ship would carry.</summary>
    [Limits(0.1, 1)] public required double MerchantCrew { get; init; }

    /// <summary>A ship is steered properly within the first distance of the player, and goes back to being a mark on the chart beyond the second.</summary>
    [Limits(200, 5000)] public required double Near { get; init; }
    [Limits(200, 5000)] public required double Far { get; init; }

    /// <summary>Most days in port between voyages, and most days away for a ship that leaves the map. Neither is less than a third.</summary>
    [Limits(1, 365)] public required double Layover { get; init; }
    [Limits(1, 365)] public required double Abroad { get; init; }

    /// <summary>Most days before a lost ship is replaced. Never less than a third.</summary>
    [Limits(1, 1000)] public required double ReplaceDays { get; init; }

    /// <summary>Enemies this close may meet, with this chance each day.</summary>
    [Limits(10, 2000)] public required double MeetRange { get; init; }
    [Limits(0, 1)] public required double MeetChance { get; init; }

    /// <summary>Share of the usual store that merchants never buy, so a town isn't stripped bare.</summary>
    [Limits(0, 1)] public required double Reserve { get; init; }
}

public sealed record CrewTuning
{
    /// <summary>Each man expects this many pesos times months at sea to this power.</summary>
    [Limits(0.1, 100)] public required double Expects { get; init; }
    [Limits(0.5, 3)] public required double Rising { get; init; }

    /// <summary>Morale of a crew that has exactly what it expects, and the most that gold can add or take away.</summary>
    [Limits(0, 100)] public required double Content { get; init; }
    [Limits(0, 100)] public required double GoldSwing { get; init; }

    /// <summary>Days for morale to come most of the way to where it is heading.</summary>
    [Limits(1, 365)] public required double SettleDays { get; init; }

    /// <summary>Men who eat a ton of provisions in a month.</summary>
    [Limits(1, 500)] public required double MenPerTon { get; init; }

    /// <summary>Morale lost for each hungry day, up to the limit, and the share of the crew that dies each day after a month of it.</summary>
    [Limits(0, 20)] public required double Hunger { get; init; }
    [Limits(0, 100)] public required double MostHunger { get; init; }
    [Limits(0, 1)] public required double StarveShare { get; init; }

    /// <summary>Morale a rich prize gives and heavy losses take, both fading over the days given.</summary>
    [Limits(0, 50)] public required double Victory { get; init; }
    [Limits(0, 50)] public required double MostVictory { get; init; }
    [Limits(0, 300)] public required double LostCrew { get; init; }
    [Limits(0, 100)] public required double MostLoss { get; init; }
    [Limits(1, 1000)] public required double FadeDays { get; init; }

    /// <summary>Pesos a man for a night ashore at your cost.</summary>
    [Limits(0, 100)] public required double DrinksPerMan { get; init; }

    /// <summary>Below these, men desert in port and the crew rises against you.</summary>
    [Limits(0, 100)] public required double DesertBelow { get; init; }
    [Limits(0, 100)] public required double MutinyBelow { get; init; }

    /// <summary>The captain's share of the plunder, the days it takes to divide it, and the shares of the crew that stay.</summary>
    [Limits(0, 1)] public required double CaptainShare { get; init; }
    [Limits(0, 365)] public required double DivideDays { get; init; }
    [Limits(0, 1)] public required double FewestStay { get; init; }
    [Limits(0, 1)] public required double MostStay { get; init; }
}

public sealed record StandingTuning
{
    /// <summary>At or below this a nation's ports are shut to you and its warships hunt you.</summary>
    [Limits(-100, 0)] public required double Hostile { get; init; }
    [Limits(0, 100)] public required double Attack { get; init; }
    [Limits(0, 100)] public required double Capture { get; init; }
    [Limits(0, 100)] public required double Sink { get; init; }

    /// <summary>Share of what you lose with a nation that its enemies think better of you.</summary>
    [Limits(0, 2)] public required double EnemyThanks { get; init; }

    /// <summary>The same for how much worse its allies think of you, and how many times over a friend feels a betrayal.</summary>
    [Limits(0, 2)] public required double AlliesMind { get; init; }
    [Limits(1, 5)] public required double Betrayal { get; init; }

    /// <summary>Points a month that old quarrels fade.</summary>
    [Limits(0, 20)] public required double FadePerMonth { get; init; }

    /// <summary>Pesos for each point bought back with a fine, and where it leaves you.</summary>
    [Limits(1, 1000)] public required double FinePerPoint { get; init; }
    [Limits(-100, 100)] public required double AfterFine { get; init; }

    /// <summary>What the go-between in a pirate haven charges on top.</summary>
    [Limits(1, 5)] public required double GoBetween { get; init; }
}

public sealed record YardTuning
{
    /// <summary>Cost of a whole new hull and new sails, as a share of the ship's price, and of one gun.</summary>
    [Limits(0, 2)] public required double Hull { get; init; }
    [Limits(0, 2)] public required double Sails { get; init; }
    [Limits(0, 1000)] public required double Gun { get; init; }

    /// <summary>Days to make good a ship that is all but gone.</summary>
    [Limits(0, 200)] public required double Days { get; init; }

    /// <summary>What a prize fetches, as a share of her price.</summary>
    [Limits(0, 1)] public required double Pays { get; init; }
}

public sealed record LossTuning
{
    [Limits(0, 100000)] public required double Ransom { get; init; }
    [Limits(0, 1)] public required double RansomShare { get; init; }
    [Limits(1, 365)] public required double RansomDays { get; init; }
    [Limits(1, 365)] public required double TryDays { get; init; }
    [Limits(1, 365)] public required double MostDays { get; init; }
    [Limits(0, 1)] public required double EscapeChance { get; init; }

    /// <summary>Men who join you when you start again.</summary>
    [Limits(1, 500)] public required int Crew { get; init; }
}

public sealed record StoreData
{
    /// <summary>Tons usually in store, and tons made and used each day.</summary>
    [Limits(1, 10000)] public required double Usual { get; init; }
    [Limits(0, 100)] public required double Makes { get; init; }
    [Limits(0, 100)] public required double Uses { get; init; }
}

public sealed record TownData
{
    public required Nation Nation { get; init; }
    [Limits(1, 1000000)] public required int Population { get; init; }

    /// <summary>Takes in anyone, whoever is hunting them.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Independent => Nation is Nation.Kalinago or Nation.Miskitu;
    public required bool Haven { get; init; }
    public bool Mission { get; init; }

    /// <summary>One line on what sort of place it is.</summary>
    public required string Story { get; init; }
    [Limits(0, 100000)] public required double Purse { get; init; }

    /// <summary>Men in the tavern looking for a ship.</summary>
    [Limits(0, 1000)] public required double Men { get; init; }

    /// <summary>What repairs cost here against the ordinary. 0 is no shipwright.</summary>
    [Limits(0, 5)] public required double Yard { get; init; }
    public required string Governor { get; init; }
    public required string Office { get; init; }
    public required string Tavern { get; init; }
    public required Dictionary<Good, StoreData> Stores { get; init; }
}

/// <summary>Everything a career needs from the data files.</summary>
public sealed class CareerRules(CareerData data, Tuning tuning, WeatherTuning weather, IReadOnlyDictionary<string, ShipClass> ships,
    IReadOnlyDictionary<string, Temperament> temperaments, BoardingTuning boarding, Chart chart)
{
    public CareerData Data { get; } = Checked(data, ships);
    private static CareerData Checked(CareerData data, IReadOnlyDictionary<string, ShipClass> ships)
    {
        data.Officers.Validate(data.Towns);
        data.Fittings.Validate(data.Towns);
        data.Rivals.Validate(data.Towns, ships);
        data.ValidateSubscribers();
        data.ValidatePartnerProfiles();
        FugitiveCase.Validate(data);
        foreach (var (trade, fleets) in data.Traffic.Fleets)
            foreach (var nation in fleets.Keys)
                if (!data.ShipNames.TryGetValue(nation, out var pools) || !pools.TryGetValue(trade, out var names) || names.Length == 0)
                    throw new DataFileException("career.json", "shipNames", $"needs names for {nation}'s {trade} ships");
        var allNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in data.ShipNames.Values.SelectMany(pools => pools.Values).SelectMany(names => names))
            if (string.IsNullOrWhiteSpace(name) || !allNames.Add(name.Trim()))
                throw new DataFileException("career.json", "shipNames", "each name must be nonempty and appear in only one pool");
        return data;
    }
    public WeatherTuning Weather { get; } = weather;
    public IReadOnlyDictionary<string, ShipClass> Ships { get; } = ships;
    public IReadOnlyDictionary<string, Temperament> Temperaments { get; } = temperaments;
    public BoardingTuning Boarding { get; } = boarding;
    public Chart Chart { get; } = chart;
    public SeaData Sea { get; } = SeaData.Of(chart);
    public Tuning Tuning { get; } = tuning with
    {
        Engagement = tuning.Engagement with { CommitRange = data.Meeting.CommitRange, EscapeRange = data.Meeting.EscapeRange, EscapeSeconds = data.Meeting.EscapeSeconds },
    };
}
