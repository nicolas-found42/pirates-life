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
    private readonly List<Vessel> nearbySnapshot = [];

    private bool trackingFame;

    public Career(CareerRules rules, ulong seed, bool singleSave = false, string? captain = null,
        CaptainProfile? profile = null, Difficulty difficulty = Difficulty.AbleSeaman, bool homePort = false, int? startYear = null)
    {
        if (!ValidCaptain(profile ?? CaptainProfile.Original, difficulty)) throw new ArgumentException("Invalid captain or difficulty.");
        var start = rules.Data.Start;
        var era = EraFor(startYear ?? start.Year);
        var kit = StartingKitFor(rules, profile?.Nation ?? Nation.France, era.Year, difficulty,
            customSetup: profile is not null || startYear is not null);
        Rules = rules;
        World = new World(rules.Tuning, rules.Sea, seed, rules.Weather, era.Year) { DayLimit = LastInstant(era.Year) };
        luck = new SimRandom(seed * 6364136223846793005 + 11);
        State = new CareerState
        {
            Profile = profile ?? CaptainProfile.Original, Difficulty = difficulty,
            StartYear = era.Year, StartingFortune = kit.Fortune, HistoricalHarbours = era.Year != start.Year,
            Captain = captain ?? start.Captain, Flagship = start.ShipName, SingleSave = singleSave, Luck = 0, NextVessel = 1, Calendar = 0, Moved = 0,
            Company = new Company
            {
                Chest = 0, Fortune = kit.Fortune, ProtectedSavings = 0, Morale = 72, Began = 0, Shares = kit.Crew, Pride = 0, Grief = 0, Hungry = 0, Repute = 1, Told = Mood.Content,
                Cargo = Goods.ToDictionary(g => g, _ => 0.0),
            },
            Standing = new() { [Nation.England] = 0, [Nation.France] = 0, [Nation.Spain] = 0, [Nation.Netherlands] = 0 },
            Ports = rules.Data.Towns.ToDictionary(t => t.Key, t => Found(t.Value)),
            Vessels = [], Prizes = [], Replacements = [], Wrecks = [], Log = [], Wake = [], Peace = start.Grace, GrappleRest = 0, UntilLooked = 0,
            Deeds = new Deeds { Prizes = 0, Sunk = 0, Losses = 0, Voyages = 0, Plunder = 0 },
        };
        ApplyHistoricalEra(era);
        if (profile is not null) State.Standing[profile.Nation] = EmbarkationStanding;
        DrawUpPacts();
        Company.Cargo[Good.Provisions] = kit.Provisions;
        var departure = EmbarkationPort(rules, State.Profile.Nation, era.Year, homePort && profile is not null);
        var harbour = rules.Chart.Map.Harbours[departure];
        var ship = World.AddShip(rules.Ships[kit.Ship], harbour.Anchorage(), harbour.Seaward, kit.Ship);
        ship.Fit(crew: kit.Crew, guns: kit.Guns);
        FillTheSea();
        StartRivals(seed);
        DrawTreasures(seed, departure);
        DrawRivalCaches(departure);
        DrawSettlements(seed);
        DrawLostCities(seed);
        SetSpirits();
        State.InPort = departure;
        ApplyCaptainEffects();
        State.TavernRecognizedPirateRank = PlayerPirateRank;
        OfficersInPort(departure);
        CallOnContacts(departure);
        FindWork(departure);
        State.Luck = luck.State;
        State.RouteSeed = luck.State;
        trackingFame = true;
        if (profile is not null) Note(LogKind.Port, $"Your name still carries some weight in {The(profile.Nation)}.", "standing +5");
        Note(LogKind.Port, $"{era.Year} ({era.Name}). You have the {start.ShipName}, {kit.Crew} men, {kit.Guns} guns and {kit.Fortune:0} pesos.");
    }

    public CareerRules Rules { get; }
    public World World { get; }
    public CareerState State { get; }
    public Company Company => State.Company;
    public Ship Player => World.Player;
    public ShipClass Flagship => Rules.Ships[Player.Kind];
    public double Day => World.Day;
    public DateOnly Date => World.CalendarDate ?? ReportDay(Day);
    public const int MaxRetainedLogEntries = 400;
    public const int LogTrimBatch = 100;
    public const int LogPageSize = 80;

    public IReadOnlyList<LogLine> Log => State.Log;

    public int LogPageCount(int pageSize = LogPageSize)
    {
        var size = Math.Max(1, pageSize);
        return Math.Max(1, (State.Log.Count + size - 1) / size);
    }

    public IReadOnlyList<LogLine> LogPage(int pageIndex, int pageSize = LogPageSize)
    {
        var size = Math.Max(1, pageSize);
        var clamped = Math.Clamp(pageIndex, 0, LogPageCount(size) - 1);
        return State.Log.AsEnumerable().Reverse().Skip(clamped * size).Take(size).ToArray();
    }

    public static Good[] Goods { get; } = Enum.GetValues<Good>();

    /// <summary>A scene that has to be settled before anything else happens. The sea waits for it.</summary>
    public IScene? Scene { get; private set; }

    /// <summary>A captured ship, waiting for you to say what happens to her.</summary>
    public Spoils? Spoils { get; private set; }

    /// <summary>What the latest defeat cost, for the display to show once.</summary>
    public LossReport? Loss { get; private set; }

    /// <summary>True while the ships are moving.</summary>
    public bool AtSea => !Retired && State.InPort is null && Scene is null && Spoils is null && !UnderCover && !VisitingHideout && VisitingSettlement is null;

    /// <summary>Saving is allowed except in the middle of a fight or a scene.</summary>
    public bool CanSave => Scene is null && Spoils is null && World.Engagement is null && Bombarding is null && struck.Count == 0 && rescues.Count == 0 && !UnderCover;

    /// <summary>The traffic ship behind a ship on the nearby sea. Null for the player and prizes.</summary>
    public Vessel? VesselOf(Ship ship) => near.GetValueOrDefault(ship.Id);
    public Prize? PrizeOf(Ship ship)
    {
        foreach (var prize in State.Prizes)
            if (prize.Ship == ship.Id) return prize;
        return null;
    }

    private Captain? FindCaptain(int shipId)
    {
        var captains = World.Captains;
        for (var i = 0; i < captains.Count; i++)
            if (captains[i].Ship.Id == shipId) return captains[i];
        return null;
    }

    public string NameOf(Ship ship) => ship == Player ? State.Flagship : VesselOf(ship)?.Name ?? PrizeOf(ship)?.Name ?? AwayPrize(ship)?.Name ?? ship.Class.Name;

    public void AcknowledgeLoss() => Loss = null;

    public void Step(params ReadOnlySpan<Command> commands)
    {
        if (FinishIfDue() || !AtSea) return;
        EquipFleet();
        World.StormEdgeAllowance = 0.05 * Tier(Gear.Barometer);
        var fight = World.Engagement;
        World.Step(commands);
        if (World.Clock == ClockSpeed.Paused) return;
        if (fight is { Flotsam.Count: > 0 }) Recover(fight);
        FollowUp();
        KeepCalendar();
        if (FinishIfDue()) return;
        if (AtSea) LookAround();
        if (AtSea) Hail();
        if (AtSea) FollowFlagship();
    }

    // The calendar

    /// <summary>Lives through the days that have passed since last time, one at a time.</summary>
    private void KeepCalendar()
    {
        if (Day - State.Moved >= 0.1)
        {
            SailTraffic(Day - State.Moved);
            SailCruises(Day - State.Moved);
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
        TendHistory();
        TendSubscriberShips();
        TendFugitives();
        TendRaids();
        TendTowns();
        TendAutonomousWorld();
        TendAdventure();
        KeepCompany();
        TendTraffic();
        TendRivals();
        TendCrew();
        FadeStanding();
        FadeRenown();
        TendDiplomacy();
        TendLoyalties();
        TendHunters();
        TendMissions();
        OfficersDay();
        TendFlagship();
        RecordFame();
    }

    /// <summary>Lets days go by ashore, with the rest of the world carrying on.</summary>
    internal void Pass(double days)
    {
        for (var left = days; left > 1e-9 && !Retired && Day < World.DayLimit; left -= 0.5)
        {
            World.Skip(Math.Min(World.DayLimit - Day, Math.Min(0.5, left)));
            KeepCalendar();
        }
    }

    // Telling the player

    private void Note(LogKind kind, string text, string? change = null)
    {
        State.Log.Add(new LogLine(Day, kind, text, change));
        if (State.Log.Count > MaxRetainedLogEntries) State.Log.RemoveRange(0, LogTrimBatch);
        if (trackingFame) RecordFame();
    }

    public static string Of(Nation nation) => nation switch { Nation.Pirates => "Pirates", _ => nation.ToString() };

    /// <summary>The same in the middle of a sentence.</summary>
    public static string The(Nation nation) => nation is Nation.Netherlands or Nation.Pirates or Nation.Kalinago or Nation.Miskitu ? $"the {(nation == Nation.Pirates ? "pirates" : Of(nation))}" : Of(nation);
    public static string Adjective(Nation nation) => nation switch { Nation.England => "English", Nation.France => "French", Nation.Spain => "Spanish", Nation.Netherlands => "Dutch", Nation.Pirates => "Pirate", _ => Of(nation) };

    /// <summary>"an English sloop"</summary>
    public string Sort(Vessel vessel) =>
        $"{(vessel.Nation == Nation.England ? "an" : "a")} {(vessel.Nation == Nation.Pirates ? "pirate" : Adjective(vessel.Nation))} {Rules.Ships[vessel.Kind].Called}";

    /// <summary>The nearest port, for saying where something happened.</summary>
    public string Nearest(Vec2 at) => PlaceName(NearestHarbour(at));

    private string NearestHarbour(Vec2 at) => Rules.Chart.Map.Harbours.Where(h => IsActivePort(h.Key)).MinBy(h => (h.Value.Anchorage() - at).Length).Key;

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
        // A sail seen only through an upgraded spyglass still needs a ship on the nearby sea.
        var extraLookout = Tier(Gear.Spyglass) > 0 ? Math.Max(0, Sight * 1.1 - traffic.Near) : 0;
        var nearDistance = traffic.Near + extraLookout;
        var farDistance = traffic.Far + extraLookout;
        KeepCompany();
        PickUpCastaways();
        foreach (var vessel in State.Vessels)
        {
            if (vessel.Ship < 0 && !vessel.Lying && !ConvoyWaitingToDepart(vessel) && (vessel.Position - Player.Position).Length < nearDistance) Appear(vessel);
        }

        // Arrivals and captures can remove ships from near during this pass.
        nearbySnapshot.AddRange(near.Values);
        foreach (var vessel in nearbySnapshot)
        {
            // One of the others may have taken her a moment ago.
            if (World.Find(vessel.Ship) is not { } ship) continue;
            MoveVessel(vessel, ship.Position);
            ConvoyWitnessed(vessel);
            RivalWitnessed(vessel);
            LookTwice(vessel, ship, 0.25);
            if (World.Engagement is { } fight && (fight.Opponents.Contains(ship) || fight.Allies.Contains(ship))) continue;
            var captain = FindCaptain(ship.Id) ?? throw new InvalidOperationException("A traffic ship has no captain.");
            Impress(captain);
            captain.InCompany = vessel.Id == State.Consort?.Vessel || Concerning(vessel) is { Kind: Errand.Escort };
            if (vessel.Id == State.Consort?.Vessel) captain.Behaviour = Behaviour.Follower;
            else if (captain.Caught(Work.TakeSeconds) is { } caught && VesselOf(caught) is { } victim)
            {
                if (RouteGuarded(victim, vessel) || IsMendozaShip(victim) || IsMendozaShip(vessel))
                {
                    captain.BreakChase();
                    captain.Behaviour = Behaviour.Trader;
                    continue;
                }
                World.Remove(caught);
                Taken(vessel, victim);
            }
            else if (captain.Finished && !Blockaded(vessel.To)) Arrive(vessel);
            else if ((ship.Position - Player.Position).Length > farDistance) Vanish(vessel);
            else if (vessel.Prey is not null && !Hunts(vessel, ship)) LieInWait(vessel, ship, captain);
            else captain.Behaviour = Hunts(vessel, ship) ? Behaviour.Raider : Behaviour.Trader;

            if (vessel.Trade == Trade.Merchant && captain.Behaviour == Behaviour.Trader && Afraid(vessel) && (ship.Position - Player.Position).Length < Repute.WaryRange * World.Clearness) captain.Avoid(2);
        }
        nearbySnapshot.Clear();

        for (var i = 0; i < State.Wrecks.Count;)
        {
            var wreck = State.Wrecks[i];
            if (World.Tick - wreck.Tick > 14 * World.TicksPerSecond)
            {
                if (World.Find(wreck.Ship) is { } sunk) World.Remove(sunk);
                State.Wrecks.RemoveAt(i);
            }
            else i++;
        }

        CheckCruises();
        if (World.Engagement is { } battle)
        {
            JoinFleet(battle);
            TakeSides(battle);
        }
    }

    /// <summary>True when she would come after you now: pirates who like the odds, and warships of nations that want you.</summary>
    private bool Hunts(Vessel vessel, Ship ship)
    {
        if (Day < State.Peace || ship.Fate != Fate.Afloat) return false;
        if (vessel.Trade == Trade.Merchant || vessel.Id == State.Consort?.Vessel || ReturningCharter(vessel) || vessel.Dispatch?.Purpose == Consignment.VillageRaid) return false;
        if (vessel.Trade == Trade.Warship)
        {
            var enemy = IsAccountHunter(vessel) || Outlawed || State.Flag.Kind == Colours.Nation && AtWar(State.Flag.Nation, vessel.Nation) ||
                !Fooled(vessel) && (Hostile(vessel.Nation) || vessel.Hunting);
            if (!enemy) return false;
        }

        if (vessel.Trade == Trade.Pirate && (RivalOf(vessel) is { } rival
                ? !RivalWantsPlayer(rival) : Outlawed || vessel.Id % 2 == 0)) return false;
        return Captain.Weigh(ship, Player, Rules.Temperaments[vessel.Temper], vessel.Hunting || IsAccountHunter(vessel) ? 1 : Dread) is Goal.Outgun or Goal.Board;
    }

    /// <summary>Waits off the port for one particular ship, and goes for her when she comes.</summary>
    private void LieInWait(Vessel vessel, Ship ship, Captain captain)
    {
        captain.Quarry = State.Vessels.Find(v => v.Id == vessel.Prey) is { Ship: >= 0 } prey && World.Find(prey.Ship) is { Fate: Fate.Afloat } hull
            && (hull.Position - ship.Position).Length < Work.Pounce * World.Clearness ? hull : null;
        var waiting = captain.Quarry is null && (ship.Position - Rules.Chart.Places[vessel.To]).Length < Work.Lurk;
        if (waiting && captain.Behaviour != Behaviour.Lurker) captain.Station = ship.Position;
        captain.Behaviour = captain.Quarry is not null || waiting ? Behaviour.Lurker : Behaviour.Trader;
    }

    private void Appear(Vessel vessel)
    {
        var bearing = vessel.Way.Length > 1 ? Heading(vessel) : 0;
        var kind = Rules.Ships[vessel.Kind];
        var ship = World.AddShip(kind, vessel.Position, bearing, vessel.Kind);
        ship.Fit(vessel.Hull, vessel.Sails, vessel.Crew, vessel.Guns);
        ship.UnderWay(kind.Speed * Math.Max(0.2, kind.WindShare(Angles.Between(bearing, World.Wind.From))) * 0.8);
        var captain = World.AddCaptain(ship, Behaviour.Trader, Rules.Temperaments[vessel.Temper], vessel.Temper, []);
        captain.Bound = VoyageEnd(vessel);
        captain.SafeConduct = ReturningCharter(vessel);
        captain.Refuge = RefugeFor(vessel);
        vessel.Ship = ship.Id;
        near[ship.Id] = vessel;
        Impress(captain);
    }

    /// <summary>Copies what has happened to her back to the chart.</summary>
    private void Vanish(Vessel vessel)
    {
        var ship = World.Find(vessel.Ship)!;
        (vessel.Position, vessel.Hull, vessel.Sails, vessel.Crew, vessel.Guns) = (ship.Position, ship.Hull, ship.Sails, ship.Crew, ship.Guns);
        World.Remove(ship);
        near.Remove(ship.Id);
        vessel.Ship = -1;
        vessel.Doubt = 0;
        vessel.Way = Rules.Chart.RouteFrom(vessel.Position, VoyageEnd(vessel));
        vessel.Along = 0;
    }

    /// <summary>Takes every other ship off the water, before a stay ashore.</summary>
    private void ClearTheSea()
    {
        World.EndEngagement();
        ClearBattery();
        CountTheDead();
        StowCruises();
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
        prize.Crew = ship.Crew;
        World.Remove(ship);
        prize.Ship = -1;
    }

    /// <summary>Prizes sail in your wake, one behind another.</summary>
    private void FollowFlagship()
    {
        if (State.Wake.Count == 0 && State.Prizes.Count > 0) FormLine();
        if (State.Wake.Count == 0 || (State.Wake[^1] - Player.Position).Length > 15) State.Wake.Add(Player.Position);
        if (State.Wake.Count > 60) State.Wake.RemoveAt(0);
        for (var i = 0; i < State.Prizes.Count; i++)
        {
            var prize = State.Prizes[i];
            var station = State.Wake[Math.Max(0, State.Wake.Count - 1 - 4 * (i + 1))];
            if (prize.Ship < 0)
            {
                var ship = World.AddShip(Rules.Ships[prize.Kind], station, Player.Heading, prize.Kind);
                ship.Fit(prize.Hull, prize.Sails, PrizeCrew(prize), prize.Guns);
                World.AddCaptain(ship, Behaviour.Follower);
                EquipPrize(prize, ship);
                prize.Ship = ship.Id;
            }

            var follower = World.Find(prize.Ship)!;
            FollowOrders(prize, follower, station);
        }

        if (ConsortShip is { Ship: >= 0 } consort && FindCaptain(consort.Ship) is { } captain)
        {
            captain.Station = State.Wake[Math.Max(0, State.Wake.Count - 1 - 4 * (State.Prizes.Count + 1))];
            var lag = (captain.Station - captain.Ship.Position).Length - 120;
            if (lag > 0 && World.Engagement is null) captain.Ship.Tow(captain.Station, lag * World.TickSeconds * World.Flow);
        }
    }

    // At anchor there is no wake to follow. Lay one out astern, turning round the headland
    // when necessary, so that a whole fleet needn't launch on the flagship's deck.
    private void FormLine()
    {
        var wake = State.Wake;
        var bearing = Player.Heading + 180;
        wake.Add(Player.Position);
        for (var i = 0; i < State.Prizes.Count; i++)
        {
            var from = wake[^1];
            var next = Rules.Chart.Clear(from + Vec2.FromBearing(bearing, 60));
            for (var turn = 0; turn < 12; turn++)
            {
                var angle = bearing + (turn % 2 == 0 ? -1 : 1) * ((turn + 1) / 2) * 30;
                var at = from + Vec2.FromBearing(angle, 60);
                if (Rules.Chart.Outside(at) || !Rules.Chart.Open(from, at) || wake.Any(point => (point - at).Length < 45)) continue;
                next = at;
                bearing = angle;
                break;
            }
            for (var step = 1; step <= 4; step++) wake.Add(from + (next - from) * (step / 4.0));
        }
        wake.Reverse();
    }

    /// <summary>Puts the flagship somewhere at sea. For rehearsals, not for play.</summary>
    public void Stand(Vec2 at, double heading)
    {
        LeavePort();
        Player.MoveTo(Rules.Chart.Clear(at), heading, Flagship.Speed * 0.6);
    }

    /// <summary>Uses up one roll of the dice. For trying the same moment again with other luck.</summary>
    internal void Roll() => luck.NextDouble();

    /// <summary>Brings ships from all over the map together around the flagship, to see how the game copes.</summary>
    public void Muster(int ships, double within = 260)
    {
        State.Peace = double.MaxValue;
        foreach (var vessel in State.Vessels.Where(v => v.Ship < 0).Take(ships - World.Ships.Count).ToArray())
        {
            var at = Player.Position + Vec2.FromBearing(luck.Range(0, 360), luck.Range(within * 0.27, within));
            vessel.Lying = false;
            vessel.Position = Rules.Chart.Clear(at);
            vessel.Way = Rules.Chart.RouteFrom(vessel.Position, VoyageEnd(vessel));
            vessel.Along = 0;
            Appear(vessel);
        }
    }

    // Saving

    public static readonly int SaveVersion = 8;

    public string Save()
    {
        if (!CanSave) throw new InvalidOperationException("A career can't be saved in a fight or a scene.");
        FinishIfDue();
        RecordFame();
        State.Luck = luck.State;
        return DataFile.Write(new SaveFile { Version = SaveVersion, Career = State, World = World.Save() });
    }

    private Career(CareerRules rules, SaveFile file)
    {
        Rules = rules;
        State = file.Career;
        LoadedWithEnding = Retired;
        if (State.Equipment is null || State.Equipment.Any(e => !Enum.IsDefined(e.Key) || e.Value is < 1 or > 2))
            throw new InvalidDataException("The captain’s equipment is invalid.");
        if (!ValidCaptain(State.Profile, State.Difficulty)) throw new InvalidDataException("The captain or difficulty is invalid.");
        if (State.StartYear != 0 && FindEra(State.StartYear) is null)
            throw new InvalidDataException("The career’s starting era is unsupported.");
        luck = new SimRandom(State.Luck);
        if (State.RouteSeed == 0) State.RouteSeed = State.Luck;
        World = new World(rules.Tuning, rules.Sea, 0, rules.Weather, StartYear) { DayLimit = LastInstant(StartYear) };
        World.Restore(file.World, rules.Ships, rules.Temperaments);
        // JSON can be intact while a referenced port, cargo entry or ship is missing.
        // Check links before a damaged career can reach the display or replace an autosave.
        if (World.Ships.Count == 0 || World.Ships.Select(s => s.Id).Distinct().Count() != World.Ships.Count ||
            World.Ships.Any(s => s.Id >= file.World.NextId || !Enum.IsDefined(s.Shot)) ||
            World.Captains.Any(c => c.Bound != "" && !rules.Chart.Places.ContainsKey(c.Bound) && !rules.Chart.Marks.ContainsKey(c.Bound)))
            throw new InvalidDataException("The ship list is incomplete.");
        if (!double.IsFinite(Day) || Day < 0 || Day > DateOnly.MaxValue.DayNumber - OpeningDate(StartYear).DayNumber ||
            State.Calendar != (long)Day || State.InPort is { } port && !rules.Data.Towns.ContainsKey(port))
            throw new InvalidDataException("The date or port is invalid.");
        // Before version 3 the wars never changed.
        CatchUpWithHistory();
        if (file.Version == 1) ExpandChart();
        if (!rules.Data.Towns.Keys.ToHashSet().SetEquals(State.Ports.Keys) ||
            State.Ports.Values.Any(p => p.Population < 1 || p.Governor.Length == 0 || Goods.Any(g => !p.Stores.ContainsKey(g))) ||
            Goods.Any(g => !Company.Cargo.ContainsKey(g)) ||
            !State.Standing.Keys.ToHashSet().SetEquals([Nation.England, Nation.France, Nation.Spain, Nation.Netherlands]))
            throw new InvalidDataException("Port, cargo or nation records are missing.");

        ValidateConquests();
        if (State.Ports.Values.Any(p => p.Inspection < 0 || p.Fort is < 0 or > 100 || p.Garrison < 0 || p.Wealth < 0 ||
                p.Expected.Any(l => l.Day < 0 || !Enum.IsDefined(l.Defence) || l.Recipient is { } n && !Enum.IsDefined(n) || l.Goods.Any(g => !Enum.IsDefined(g))) ||
                p.RaidUntil.Keys.Any(g => !Enum.IsDefined(g))))
            throw new InvalidDataException("A harbour has invalid records.");

        if (State.Pacts.Count != 6 || State.Pacts.Any(p => !IsCrown(p.A) || !IsCrown(p.B) || p.A == p.B) || State.Pacts.Select(p => (Math.Min((int)p.A, (int)p.B), Math.Max((int)p.A, (int)p.B))).Distinct().Count() != 6 ||
            !State.Service.Keys.ToHashSet().SetEquals(Crowns) || State.Service.Values.Any(s => s.Rank < 0 || s.Rank > rules.Data.Service.Ranks.Length ||
                s.PendingNotes.Any(n => !double.IsFinite(n.Day) || n.Day < 0 || n.Day > Day || string.IsNullOrWhiteSpace(n.Action) || !double.IsFinite(n.Delta))) ||
            State.History < 0 || State.History > rules.Data.Diplomacy.History.Length ||
            State.Decrees.Select(d => d.Decree).Concat(State.Vessels.Select(v => v.Dispatch?.Decree).OfType<Decree>()).Concat(State.Missions.Select(m => m.Decree).OfType<Decree>()).Any(d => !IsCrown(d.By) || !IsCrown(d.With) || d.By == d.With) ||
            State.Divided is { } split && (!IsCrown(split.A) || !IsCrown(split.B)) ||
            !(State.Renown.Fear is >= 0 and <= 100) || !(State.Renown.Word is >= 0 and <= 100) || !Enum.IsDefined(State.Flag.Kind) || State.Flag.Kind == Colours.Nation && !IsCrown(State.Flag.Nation))
            throw new InvalidDataException("The records of wars, ranks or your name are incomplete.");
        if (State.Missions.Any(m => !IsPort(m.From) || !rules.Chart.Places.ContainsKey(m.To) && !rules.Chart.Marks.ContainsKey(m.To) || !Enum.IsDefined(m.Kind) || !Enum.IsDefined(m.State) || !Enum.IsDefined(m.For) ||
                m.Guarded < 0 || m.Guarded > m.Sailed ||
                m.Id >= State.NextMission || m.Kind is Errand.Supply or Errand.Freight && m.Cargo is null || m.Kind is Errand.Hunt or Errand.Intercept or Errand.Rescue && m.Spot is null || m.Kind == Errand.Blockade && !(m.Against is { } a && IsCrown(a))))
            throw new InvalidDataException("A mission has lost its port, ship or cargo.");
        if (State.Castaways.Any(c => !rules.Chart.Marks.ContainsKey(c.Place))) throw new InvalidDataException("Castaways are nowhere on the chart.");

        bool Valid(Report r) => IsPort(r.Origin) && r.Day >= 0 && r.Day <= Day && Goods.All(r.Prices.ContainsKey);
        foreach (var book in State.Ports.Values.Select(p => p.Post).Append(State.Notebook))
            if (book.Any(pair => pair.Key != pair.Value.Origin || !Valid(pair.Value)))
                throw new InvalidDataException("A letter is missing its origin, date or prices.");

        bool Exists(int id, string kind) => rules.Ships.ContainsKey(kind) &&
            (id == -1 || World.Captains.Any(c => c.Ship.Id == id && c.Ship.Kind == kind));
        foreach (var vessel in State.Vessels)
        {
            if (vessel.Dispatch is { } mail && (!IsPort(mail.Destination) || !Enum.IsDefined(mail.Purpose) ||
                    mail.Payroll < 0 || !double.IsFinite(mail.Payroll) || mail.Recipient is { } recipient && !Enum.IsDefined(recipient) ||
                    mail.Letter is { } letter && !Valid(letter)) ||
                vessel.MinorHavenCall is { } haven && ActiveSettlement(haven)?.Kind != SettlementKind.Haven ||
                !double.IsFinite(vessel.MinorHavenAfter) || vessel.MinorHavenAfter < 0 ||
                vessel.PatrolHarbour is { } patrol && !IsPort(patrol) ||
                !double.IsFinite(vessel.PatrolUntil) || vessel.PatrolUntil < 0 ||
                vessel.SailedOn is { } sailed && (!double.IsFinite(sailed) || sailed < 0 || sailed > Day) ||
                !Exists(vessel.Ship, vessel.Kind) || !rules.Temperaments.ContainsKey(vessel.Temper) ||
                !rules.Chart.Places.ContainsKey(vessel.To) || !rules.Chart.Places.ContainsKey(vessel.From) ||
                !vessel.Lying && vessel.Way.Length == 0)
                throw new InvalidDataException("A ship has no valid captain or route.");
            if (vessel.Ship >= 0) near.Add(vessel.Ship, vessel);
        }
        if (State.Prizes.Any(p => !Exists(p.Ship, p.Kind))) throw new InvalidDataException("A prize is missing.");
        if (file.Version < 5) UpgradeRivals();
        ValidateRivals();
        ValidateRivalEncounters();
        foreach (var captain in World.Captains)
            if (VesselOf(captain.Ship) is { } vessel)
            {
                captain.RefusesQuarter = RivalNeverStrikes(vessel);
                captain.SafeConduct = ReturningCharter(vessel);
            }
        ValidateOfficers();
        ValidateTavernRecords();
        ValidateCannonStock();
        ValidateCruises();
        ValidateFittings();
        ValidateFleetOrders();
        ValidateCommands();
        ValidatePartners();
        ValidateFugitives();
        ValidateSubscriberShips();
        ValidateAccount();
        if (file.Version < 7 && State.Treasures.Count == 0) DrawTreasures(State.Luck);
        ValidateTreasures();
        UpgradeRivalCaches();
        ValidateRivalCaches();
        ValidateHideout();
        ValidateRaids();
        ValidateSettlements();
        ValidateAutonomousWorld();
        UpgradeAdventure();
        ValidateAdventure();
        ValidateHistorical();
        if (file.Version < 8)
        {
            UpgradeHistory();
            UpgradeLegacy();
        }
        UpgradeSilverConvoy();
        if (!ValidHistory() || !ValidSilverConvoy() || !ValidLegacy()) throw new InvalidDataException("The chronicle or captain’s record is invalid.");
        if (EarnedFame > 0 && !State.Fame.FirstMilestoneNoted) State.Fame.FirstMilestoneNoted = true;
        ApplyCaptainEffects();
        trackingFame = true;
        FinishIfDue();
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
