namespace OnTheAccount.Sim;

/// <summary>Historical era definition affecting opening year, wars/alliances, town sovereignty, and colony scale (START-01).</summary>
public sealed record HistoricalEra(
    int Year,
    string Name,
    string Summary,
    Nation[][]? Wars,
    (string Port, Nation Ruler)[] SovereignOverrides,
    double PortScale);

/// <summary>Opening ship, crew, cannon, purse, and provisions determined by nationality, era, and difficulty (START-02).</summary>
public sealed record StartingKit(string Ship, int Crew, int Guns, double Fortune, double Provisions);

public sealed partial class Career
{
    public const int LandGrantUnit = 50;
    public const double PesosPerAcre = 20.0;
    public const double ProtectedSavingsShare = 0.75;
    public const double ProtectedSavingsReserve = 400.0;
    public const double LandsmanGoldBonus = 500.0;

    public static readonly HistoricalEra[] HistoricalEras =
    [
        new(1600, "The Silver Empire", "Spain rules the Main while English and Dutch privateers probe the frontier.",
            [[Nation.England, Nation.Spain], [Nation.Netherlands, Nation.Spain]],
            [("portRoyal", Nation.Spain), ("nassau", Nation.Spain), ("curacao", Nation.Spain), ("petitGoave", Nation.Spain), ("cap", Nation.Spain)],
            0.65),
        new(1620, "The Merchant Rush", "Dutch and French raiders contest Spanish trade while young colonies take root.",
            [[Nation.Netherlands, Nation.Spain], [Nation.France, Nation.Spain]],
            [("portRoyal", Nation.Spain), ("nassau", Nation.Spain), ("curacao", Nation.Spain), ("cap", Nation.Spain)],
            0.75),
        new(1640, "The War for Profit", "Curaçao flies Dutch colours as France and the Netherlands press Spain at sea.",
            [[Nation.France, Nation.Spain], [Nation.Netherlands, Nation.Spain]],
            [("portRoyal", Nation.Spain), ("petitGoave", Nation.Spain)],
            0.85),
        new(1660, "The Buccaneer Heroes", "Port Royal is English and buccaneers raid the Main in the golden age of Morgan.",
            [[Nation.England, Nation.Spain], [Nation.France, Nation.Spain], [Nation.England, Nation.Netherlands]],
            [],
            0.95),
        new(1680, "Pirates’ Sunset", "European crowns tighten naval patrols as France challenges Spain and the Netherlands.",
            [[Nation.France, Nation.Spain], [Nation.France, Nation.Netherlands]],
            [],
            1.0),
        new(1690, "On the Account", "The Nine Years’ War sets England, Spain, and the Netherlands against France.",
            null,
            [],
            1.0),
    ];

    public int StartYear => State.StartYear > 0 ? State.StartYear : Rules.Data.Start.Year;
    public double StartingFortune => State.StartingFortune > 0 ? State.StartingFortune : Rules.Data.Start.Fortune;
    public int RivalArrivalYear(RivalProfile profile) => StartYear + Math.Max(0, profile.Year - Rules.Data.Start.Year);

    public double ProtectedSavings => Company.ProtectedSavings;
    public double SpendableFortune => Math.Max(0, Company.Fortune - Company.ProtectedSavings);

    /// <summary>Portion of a division share locked into unspendable savings while preserving a modest operating stake (END-02).</summary>
    public double ProtectedDivisionGain(double captainShare) =>
        Math.Min(Math.Floor(captainShare * ProtectedSavingsShare), Math.Max(0, SpendableFortune + captainShare - ProtectedSavingsReserve));

    public int TotalLandAcres => State.Service.Values.Sum(s => s.LandAcres);
    public double LandEstateValue => TotalLandAcres * PesosPerAcre;

    public static HistoricalEra? FindEra(int year) =>
        HistoricalEras.FirstOrDefault(e => e.Year == year);

    public static HistoricalEra EraFor(int year) =>
        FindEra(year) ?? throw new ArgumentException($"Unsupported starting era: {year}.");

    /// <summary>Starting ship, crew, guns, and gold scaled by nationality, era, and lowest-difficulty bonus (START-02).</summary>
    public static StartingKit StartingKitFor(
        CareerRules rules, Nation nation, int startYear, Difficulty difficulty, bool customSetup = true)
    {
        var start = rules.Data.Start;
        var landsmanBonus = difficulty == Difficulty.Landsman ? LandsmanGoldBonus : 0;
        if (!customSetup && startYear == start.Year)
        {
            var defaultShip = rules.Ships[start.Ship];
            return new StartingKit(start.Ship, start.Crew, defaultShip.Guns, start.Fortune + landsmanBonus, start.Provisions);
        }

        var shipKey = (nation, startYear) switch
        {
            (Nation.England, 1660 or 1680) => "brigantine",
            (Nation.France, 1600 or 1620) => "pinnace",
            (Nation.Spain, 1600 or 1620) => "barque",
            (Nation.Spain, 1640 or 1660) => "brig",
            (Nation.Spain, 1680) => "sloop_of_war",
            (Nation.Netherlands, 1600 or 1620) => "coastal_barque",
            (Nation.Netherlands, 1640 or 1660) => "fluyt",
            _ => start.Ship,
        };
        if (!rules.Ships.ContainsKey(shipKey)) shipKey = start.Ship;
        var ship = rules.Ships[shipKey];

        var (nationCrew, nationGuns, nationGold) = nation switch
        {
            Nation.England => (2, 2, 100.0),
            Nation.France => (4, 0, 50.0),
            Nation.Spain => (0, 2, 200.0),
            Nation.Netherlands => (-2, 0, 300.0),
            _ => (0, 0, 0.0),
        };
        var (eraCrew, eraGuns, eraGold) = startYear switch
        {
            1600 => (-6, -2, -100.0),
            1620 => (-4, -2, 0.0),
            1640 => (-2, 0, 100.0),
            1660 => (4, 2, 200.0),
            1680 => (2, 0, 150.0),
            _ => (0, 0, 0.0),
        };

        var rawCrew = start.Crew + nationCrew + eraCrew;
        var crew = Math.Clamp(rawCrew, ship.MinCrew, ship.Crew);
        var rawGuns = Math.Clamp(ship.Guns + nationGuns + eraGuns - 2, 2, ship.Guns);
        var guns = Math.Max(2, (rawGuns / 2) * 2);
        var fortune = Math.Max(500.0, start.Fortune + nationGold + eraGold + landsmanBonus);
        return new StartingKit(shipKey, crew, guns, fortune, start.Provisions);
    }

    private void ApplyHistoricalEra(HistoricalEra era)
    {
        if (era.SovereignOverrides.Length == 0 && Math.Abs(era.PortScale - 1.0) < 1e-9) return;
        foreach (var (portKey, ruler) in era.SovereignOverrides)
        {
            if (!State.Ports.TryGetValue(portKey, out var port)) continue;
            var town = Rules.Data.Towns[portKey];
            if (town.Nation == ruler) continue;
            port.Ruler = ruler;
            port.Governor = $"Governor of {PlaceName(portKey)}";
        }
        if (Math.Abs(era.PortScale - 1.0) >= 1e-9)
        {
            foreach (var (portKey, port) in State.Ports)
            {
                var town = Rules.Data.Towns[portKey];
                if (town.Independent) continue;
                port.Population = Math.Max(300, (int)Math.Round(port.Population * era.PortScale));
                port.Wealth = Math.Max(400, Math.Round(port.Wealth * era.PortScale));
                port.Purse = Math.Min(port.Purse, port.Wealth);
                port.Fort = Math.Max(15, (int)Math.Round(port.Fort * (0.7 + 0.3 * era.PortScale)));
                port.Garrison = Math.Max(20, (int)Math.Round(port.Garrison * (0.65 + 0.35 * era.PortScale)));
            }
        }
    }

    /// <summary>Land grant awarded in units of 50 acres when reaching a new crown rank (CROWN-01).</summary>
    public static int LandGrantForRank(int rank) => rank switch
    {
        <= 1 => 0,
        2 => 50,
        3 => 100,
        4 => 150,
        5 => 250,
        _ => 500,
    };

    private int AwardRankLand(Service service)
    {
        if (service.Rank <= service.HighestRank) return 0;
        var granted = 0;
        for (var step = service.HighestRank + 1; step <= service.Rank; step++)
            granted += LandGrantForRank(step);
        service.HighestRank = service.Rank;
        service.LandAcres += granted;
        return granted;
    }

    private void ValidateHistorical()
    {
        if (State.StartYear != 0 && FindEra(State.StartYear) is null)
            throw new InvalidDataException("The career’s starting era is unsupported.");
        if (!double.IsFinite(State.StartingFortune) || State.StartingFortune < 0)
            throw new InvalidDataException("The career’s starting purse is invalid.");
        if (!double.IsFinite(Company.ProtectedSavings) || Company.ProtectedSavings < 0 ||
            Company.ProtectedSavings > Company.Fortune + 1e-6)
            throw new InvalidDataException("Protected retirement savings exceed personal fortune.");
        foreach (var service in State.Service.Values)
        {
            if (service.LandAcres < 0 || service.LandAcres % LandGrantUnit != 0 ||
                service.HighestRank < 0 || service.HighestRank > Rules.Data.Service.Ranks.Length)
                throw new InvalidDataException("A crown land grant record is invalid.");
        }
    }
}
