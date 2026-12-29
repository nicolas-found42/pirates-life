namespace OnTheAccount.Sim;

/// <summary>Whether something you asked for was done, and what to tell you.</summary>
public readonly record struct Reply(bool Done, string Text)
{
    public static Reply Yes(string text) => new(true, text);
    public static Reply No(string text) => new(false, text);
}

/// <summary>
/// One captain's career: the sea nearby, every other ship, the towns, your crew and your name with each nation.
/// The nearby sea runs in ticks. Everything else follows the same calendar, however fast or slowly it passes.
/// </summary>
public sealed partial class Career
{
    private readonly SimRandom luck;
    // Simultaneous arrivals draw gold and layover from the same random stream. Ship IDs
    // survive a save, but the order ships first came into sight and dictionary slots do not.
    private readonly SortedDictionary<int, Vessel> near = [];

    public Career(CareerRules rules, ulong seed, bool singleSave = false, string? captain = null)
    {
        Rules = rules;
        World = new World(rules.Tuning, rules.Sea, seed, rules.Weather, rules.Data.Start.Year);
        luck = new SimRandom(seed * 6364136223846793005 + 11);
        var start = rules.Data.Start;
        State = new CareerState
        {
            Captain = captain ?? start.Captain, Flagship = start.ShipName, SingleSave = singleSave, Luck = 0, NextVessel = 1, Calendar = 0, Moved = 0,
            Company = new Company
            {
                Chest = 0, Fortune = start.Fortune, Morale = 72, Began = 0, Shares = start.Crew, Pride = 0, Grief = 0, Hungry = 0, Repute = 1, Told = Mood.Content,
                Cargo = Goods.ToDictionary(g => g, _ => 0.0),
            },
            Standing = new() { [Nation.England] = 0, [Nation.France] = 0, [Nation.Spain] = 0, [Nation.Netherlands] = 0 },
            Ports = rules.Data.Towns.ToDictionary(t => t.Key, t => Found(t.Value)),
            Vessels = [], Prizes = [], Replacements = [], Wrecks = [], Log = [], Wake = [], Peace = start.Grace, GrappleRest = 0, UntilLooked = 0,
            Deeds = new Deeds { Prizes = 0, Sunk = 0, Losses = 0, Voyages = 0, Plunder = 0 },
        };
        Company.Cargo[Good.Provisions] = start.Provisions;
        var harbour = rules.Chart.Map.Harbours[start.Port];
        var ship = World.AddShip(rules.Ships[start.Ship], harbour.Anchorage(), harbour.Seaward, start.Ship);
        ship.Fit(crew: start.Crew);
        FillTheSea();
        SetSpirits();
        State.InPort = start.Port;
        CallOnContacts(start.Port);
        Note(LogKind.Port, $"{start.Year}. You have the {start.ShipName}, {start.Crew} men and {start.Fortune:0} pesos.");
    }

    public CareerRules Rules { get; }
    public World World { get; }
    public CareerState State { get; }
    public Company Company => State.Company;
    public Ship Player => World.Player;
    public ShipClass Flagship => Rules.Ships[Player.Kind];
    public double Day => World.Day;
    public DateOnly Date => new DateOnly(Rules.Data.Start.Year, 3, 1).AddDays((int)Day);
    public IReadOnlyList<LogLine> Log => State.Log;

    public static Good[] Goods { get; } = Enum.GetValues<Good>();

    /// <summary>A scene that has to be settled before anything else happens. The sea waits for it.</summary>
    public IScene? Scene { get; private set; }

    /// <summary>A captured ship, waiting for you to say what happens to her.</summary>
    public Spoils? Spoils { get; private set; }

    /// <summary>What the latest defeat cost, for the display to show once.</summary>
    public LossReport? Loss { get; private set; }

    /// <summary>True while the ships are moving.</summary>
    public bool AtSea => State.InPort is null && Scene is null && Spoils is null;

    /// <summary>Saving is allowed except in the middle of a fight or a scene.</summary>
    public bool CanSave => Scene is null && Spoils is null && World.Engagement is null;

    /// <summary>The traffic ship behind a ship on the nearby sea. Null for the player and prizes.</summary>
    public Vessel? VesselOf(Ship ship) => near.GetValueOrDefault(ship.Id);
    public Prize? PrizeOf(Ship ship) => State.Prizes.Find(p => p.Ship == ship.Id);

    public string NameOf(Ship ship) => ship == Player ? State.Flagship : VesselOf(ship)?.Name ?? PrizeOf(ship)?.Name ?? ship.Class.Name;

    public void AcknowledgeLoss() => Loss = null;

    public void Step(params ReadOnlySpan<Command> commands)
    {
        if (!AtSea) return;
        World.Step(commands);
        if (World.Clock == ClockSpeed.Paused) return;
        FollowUp();
        KeepCalendar();
        if (AtSea) LookAround();
        FollowFlagship();
    }

    // The calendar

    /// <summary>Lives through the days that have passed since last time, one at a time.</summary>
    private void KeepCalendar()
    {
        if (Day - State.Moved >= 0.1)
        {
            SailTraffic(Day - State.Moved);
            State.Moved = Day;
        }

        while (State.Calendar < (long)Day)
        {
            State.Calendar++;
            LiveOneDay();
        }
    }

    private void LiveOneDay()
    {
        TendTowns();
        TendTraffic();
        TendCrew();
        foreach (var nation in State.Standing.Keys.ToArray())
        {
            var fade = Rules.Data.Standing.FadePerMonth / 30;
            var now = State.Standing[nation];
            State.Standing[nation] = Math.Abs(now) <= fade ? 0 : now - Math.Sign(now) * fade;
            if (now <= Rules.Data.Standing.Hostile && State.Standing[nation] > Rules.Data.Standing.Hostile)
                Note(LogKind.Nation, $"{Of(nation)}: no longer hunting you. Time has cooled the quarrel.", $"{State.Standing[nation]:0} of 100");
        }
    }

    /// <summary>Lets days go by ashore, with the rest of the world carrying on.</summary>
    internal void Pass(double days)
    {
        for (var left = days; left > 1e-9; left -= 0.5)
        {
            World.Skip(Math.Min(0.5, left));
            KeepCalendar();
        }
    }

    // Telling the player

    private void Note(LogKind kind, string text, string? change = null)
    {
        State.Log.Add(new LogLine(Day, kind, text, change));
        if (State.Log.Count > 400) State.Log.RemoveRange(0, 100);
    }

    public static string Of(Nation nation) => nation switch { Nation.Pirates => "Pirates", _ => nation.ToString() };
    public static string Adjective(Nation nation) => nation switch { Nation.England => "English", Nation.France => "French", Nation.Spain => "Spanish", Nation.Netherlands => "Dutch", Nation.Pirates => "Pirate", _ => Of(nation) };

    /// <summary>"an English sloop"</summary>
    public string Sort(Vessel vessel) =>
        $"{(vessel.Nation == Nation.England ? "an" : "a")} {(vessel.Nation == Nation.Pirates ? "pirate" : Adjective(vessel.Nation))} {Rules.Ships[vessel.Kind].Called}";

    /// <summary>The nearest port, for saying where something happened.</summary>
    public string Nearest(Vec2 at) => PlaceName(NearestHarbour(at));

    private string NearestHarbour(Vec2 at) => Rules.Chart.Map.Harbours.MinBy(h => (h.Value.Anchorage() - at).Length).Key;

    public string PlaceName(string key) => Rules.Chart.Map.Harbours.TryGetValue(key, out var harbour) ? harbour.Name :
        Rules.Chart.Marks.TryGetValue(key, out var mark) ? mark.Name : Rules.Chart.Map.Passages[key].Name;

    // The ships nearby

    /// <summary>Puts ships that have come near onto the water, and takes away those left behind.</summary>
    private void LookAround()
    {
        State.UntilLooked -= World.TickSeconds;
        if (State.UntilLooked > 0) return;
        State.UntilLooked = 0.25;
        var traffic = Rules.Data.Traffic;
        foreach (var vessel in State.Vessels)
        {
            var gap = (vessel.Position - Player.Position).Length;
            if (vessel.Ship < 0 && !vessel.Lying && gap < traffic.Near) Appear(vessel);
        }

        foreach (var vessel in near.Values.ToArray())
        {
            var ship = World.Find(vessel.Ship)!;
            vessel.Position = ship.Position;
            if (World.Engagement is { } fight && (fight.Opponents.Contains(ship) || fight.Allies.Contains(ship))) continue;
            var captain = World.Captains.First(c => c.Ship == ship);
            if (captain.Finished) Arrive(vessel);
            else if ((ship.Position - Player.Position).Length > traffic.Far) Vanish(vessel);
            else captain.Behaviour = Hunts(vessel, ship) ? Behaviour.Raider : Behaviour.Trader;
        }

        foreach (var wreck in State.Wrecks.Where(w => World.Tick - w.Tick > 14 * World.TicksPerSecond).ToArray())
        {
            if (World.Find(wreck.Ship) is { } sunk) World.Remove(sunk);
            State.Wrecks.Remove(wreck);
        }

        if (World.Engagement is { } battle) TakeSides(battle);
    }

    /// <summary>True when she would come after you now: pirates who like the odds, and warships of nations that want you.</summary>
    private bool Hunts(Vessel vessel, Ship ship)
    {
        if (Day < State.Peace || ship.Fate != Fate.Afloat) return false;
        if (vessel.Trade == Trade.Merchant) return false;
        if (vessel.Trade == Trade.Warship && State.Standing[vessel.Nation] > Rules.Data.Standing.Hostile) return false;
        // Every other pirate would rather look for a merchant.
        if (vessel.Trade == Trade.Pirate && vessel.Id % 2 == 0) return false;
        return Captain.Weigh(ship, Player, Rules.Temperaments[vessel.Temper]) is Goal.Outgun or Goal.Board;
    }

    private void Appear(Vessel vessel)
    {
        var chart = Rules.Chart;
        var bearing = vessel.Way.Length > 1 ? Heading(vessel) : 0;
        var kind = Rules.Ships[vessel.Kind];
        var ship = World.AddShip(kind, vessel.Position, bearing, vessel.Kind);
        ship.Fit(vessel.Hull, vessel.Sails, vessel.Crew, vessel.Guns);
        ship.UnderWay(kind.Speed * Math.Max(0.2, kind.WindShare(Angles.Between(bearing, World.Wind.From))) * 0.8);
        var captain = World.AddCaptain(ship, Behaviour.Trader, Rules.Temperaments[vessel.Temper], vessel.Temper, []);
        captain.Bound = vessel.To;
        captain.Refuge = chart.Map.Harbours.Where(h => Rules.Data.Towns[h.Key] is var town && (town.Nation == vessel.Nation || town.Haven && vessel.Nation == Nation.Pirates))
            .Select(h => (Vec2?)h.Value.Anchorage()).MinBy(h => (h!.Value - vessel.Position).Length);
        vessel.Ship = ship.Id;
        near[ship.Id] = vessel;
    }

    /// <summary>Copies what has happened to her back to the chart.</summary>
    private void Vanish(Vessel vessel)
    {
        var ship = World.Find(vessel.Ship)!;
        (vessel.Position, vessel.Hull, vessel.Sails, vessel.Crew, vessel.Guns) = (ship.Position, ship.Hull, ship.Sails, ship.Crew, ship.Guns);
        World.Remove(ship);
        near.Remove(ship.Id);
        vessel.Ship = -1;
        vessel.Way = Rules.Chart.RouteFrom(vessel.Position, vessel.To);
        vessel.Along = 0;
    }

    /// <summary>Takes every other ship off the water, before a stay ashore.</summary>
    private void ClearTheSea()
    {
        World.EndEngagement();
        CountTheDead(begins: false);
        foreach (var vessel in near.Values.ToArray()) Vanish(vessel);
        foreach (var prize in State.Prizes) Stow(prize);
        foreach (var wreck in State.Wrecks)
            if (World.Find(wreck.Ship) is { } sunk) World.Remove(sunk);
        State.Wrecks.Clear();
        State.Wake.Clear();
    }

    private void Stow(Prize prize)
    {
        if (prize.Ship < 0 || World.Find(prize.Ship) is not { } ship) return;
        (prize.Hull, prize.Sails, prize.Guns) = (ship.Hull, ship.Sails, ship.Guns);
        World.Remove(ship);
        prize.Ship = -1;
    }

    /// <summary>Prizes sail in your wake, one behind another.</summary>
    private void FollowFlagship()
    {
        if (State.Wake.Count == 0 || (State.Wake[^1] - Player.Position).Length > 15) State.Wake.Add(Player.Position);
        if (State.Wake.Count > 60) State.Wake.RemoveAt(0);
        for (var i = 0; i < State.Prizes.Count; i++)
        {
            var prize = State.Prizes[i];
            var station = State.Wake[Math.Max(0, State.Wake.Count - 1 - 4 * (i + 1))];
            if (prize.Ship < 0)
            {
                var ship = World.AddShip(Rules.Ships[prize.Kind], station, Player.Heading, prize.Kind);
                ship.Fit(prize.Hull, prize.Sails, Rules.Ships[prize.Kind].MinCrew, prize.Guns);
                World.AddCaptain(ship, Behaviour.Follower);
                prize.Ship = ship.Id;
            }

            var follower = World.Find(prize.Ship)!;
            if (follower.Fate == Fate.Sunk)
            {
                Note(LogKind.Battle, $"The {prize.Name} has gone down with {Rules.Ships[prize.Kind].MinCrew} of your men.");
                Mourn(Rules.Ships[prize.Kind].MinCrew);
                State.Wrecks.Add(new Wreck(prize.Ship, World.Tick));
                State.Prizes.RemoveAt(i--);
                TrimCargo();
                continue;
            }

            World.Captains.First(c => c.Ship == follower).Station = station;

            // She keeps out of a fight, and a slow prize gets a tow so she is never lost behind a headland.
            var lag = (station - follower.Position).Length - (World.Engagement is null ? 70 : 350);
            if (lag > 0) follower.Tow(station, lag * World.TickSeconds * World.Flow);
        }
    }

    /// <summary>Puts the flagship somewhere at sea. For rehearsals, not for play.</summary>
    public void Stand(Vec2 at, double heading)
    {
        LeavePort();
        Player.MoveTo(Rules.Chart.Clear(at), heading, Flagship.Speed * 0.6);
    }

    /// <summary>Brings ships from all over the map together around the flagship, to see how the game copes.</summary>
    public void Muster(int ships, double within = 260)
    {
        State.Peace = double.MaxValue;
        foreach (var vessel in State.Vessels.Where(v => v.Ship < 0).Take(ships - World.Ships.Count).ToArray())
        {
            var at = Player.Position + Vec2.FromBearing(luck.Range(0, 360), luck.Range(within * 0.27, within));
            vessel.Lying = false;
            vessel.Position = Rules.Chart.Clear(at);
            vessel.Way = Rules.Chart.RouteFrom(vessel.Position, vessel.To);
            vessel.Along = 0;
            Appear(vessel);
        }
    }

    // Saving

    public static readonly int SaveVersion = 2;

    public string Save()
    {
        if (!CanSave) throw new InvalidOperationException("A career can't be saved in a fight or a scene.");
        State.Luck = luck.State;
        return DataFile.Write(new SaveFile { Version = SaveVersion, Career = State, World = World.Save() });
    }

    private Career(CareerRules rules, SaveFile file)
    {
        Rules = rules;
        State = file.Career;
        luck = new SimRandom(State.Luck);
        World = new World(rules.Tuning, rules.Sea, 0, rules.Weather, rules.Data.Start.Year);
        World.Restore(file.World, rules.Ships, rules.Temperaments);
        // JSON can be intact while a referenced port, cargo entry or ship is missing.
        // Check links before a damaged career can reach the display or replace an autosave.
        if (World.Ships.Count == 0 || World.Ships.Select(s => s.Id).Distinct().Count() != World.Ships.Count ||
            World.Ships.Any(s => s.Id >= file.World.NextId || !Enum.IsDefined(s.Shot)) ||
            World.Captains.Any(c => c.Bound != "" && !rules.Chart.Places.ContainsKey(c.Bound)))
            throw new InvalidDataException("The ship list is incomplete.");
        if (!double.IsFinite(Day) || Day < 0 || Day > DateOnly.MaxValue.DayNumber - new DateOnly(rules.Data.Start.Year, 3, 1).DayNumber ||
            State.Calendar != (long)Day || State.InPort is { } port && !rules.Data.Towns.ContainsKey(port))
            throw new InvalidDataException("The date or port is invalid.");
        if (file.Version == 1) ExpandChart();
        if (!rules.Data.Towns.Keys.ToHashSet().SetEquals(State.Ports.Keys) ||
            State.Ports.Values.Any(p => p.Population < 1 || p.Governor.Length == 0 || Goods.Any(g => !p.Stores.ContainsKey(g))) ||
            Goods.Any(g => !Company.Cargo.ContainsKey(g)) ||
            !State.Standing.Keys.ToHashSet().SetEquals([Nation.England, Nation.France, Nation.Spain, Nation.Netherlands]))
            throw new InvalidDataException("Port, cargo or nation records are missing.");

        if (State.Ports.Values.Any(p => p.Inspection < 0 || p.Fort is < 0 or > 100 || p.Garrison < 0 || p.Wealth < 0 ||
                p.Expected.Any(l => l.Day < 0 || l.Goods.Any(g => !Enum.IsDefined(g))) ||
                p.RaidUntil.Keys.Any(g => !Enum.IsDefined(g))))
            throw new InvalidDataException("A harbour has invalid records.");

        bool Valid(Report r) => IsPort(r.Origin) && r.Day >= 0 && r.Day <= Day && Goods.All(r.Prices.ContainsKey);
        foreach (var book in State.Ports.Values.Select(p => p.Post).Append(State.Notebook))
            if (book.Any(pair => pair.Key != pair.Value.Origin || !Valid(pair.Value)))
                throw new InvalidDataException("A letter is missing its origin, date or prices.");

        bool Exists(int id, string kind) => rules.Ships.ContainsKey(kind) &&
            (id == -1 || World.Captains.Any(c => c.Ship.Id == id && c.Ship.Kind == kind));
        foreach (var vessel in State.Vessels)
        {
            if (vessel.Dispatch is { } mail && (!IsPort(mail.Destination) || !Enum.IsDefined(mail.Purpose) || mail.Letter is { } letter && !Valid(letter)) ||
                !Exists(vessel.Ship, vessel.Kind) || !rules.Temperaments.ContainsKey(vessel.Temper) ||
                !rules.Chart.Places.ContainsKey(vessel.To) || !rules.Chart.Places.ContainsKey(vessel.From) ||
                !vessel.Lying && vessel.Way.Length == 0)
                throw new InvalidDataException("A ship has no valid captain or route.");
            if (vessel.Ship >= 0) near.Add(vessel.Ship, vessel);
        }
        if (State.Prizes.Any(p => !Exists(p.Ship, p.Kind))) throw new InvalidDataException("A prize is missing.");
    }

    /// <exception cref="DataFileException">The save is damaged, or from a newer version of the game.</exception>
    public static Career Load(CareerRules rules, string json, string name)
    {
        var file = SaveFile.Read(json, name);
        try
        {
            return new Career(rules, file);
        }
        catch (Exception e) when (e is KeyNotFoundException or InvalidDataException or ArgumentException or NullReferenceException)
        {
            throw new DataFileException(name, "(whole file)", $"doesn't fit together. {e.Message}");
        }
    }
}
