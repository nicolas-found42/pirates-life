namespace OnTheAccount.Sim;

public enum ClockSpeed { Travel, Engagement, Paused }

/// <summary>Something the player asked for. The world applies commands at the start of a tick.</summary>
public abstract record Command
{
    public sealed record SetClock(ClockSpeed Speed) : Command;
    public sealed record SetHelm(int Ship, double Helm) : Command;
    public sealed record SetSail(int Ship, Sail Sail) : Command;

    /// <summary>Fixes the wind by hand. Used by prototypes and tests.</summary>
    public sealed record HoldWind(double From, double Strength) : Command;
    public sealed record ReleaseWind : Command;

    /// <summary>Puts a storm somewhere at once, or sets the time of day. For trying things out.</summary>
    public sealed record Brew(Vec2 At, double Radius, double Seconds, bool Fair = false) : Command;
    public sealed record SetHour(double Hour) : Command;

    /// <summary>The player starts an engagement with a ship in reach, by chasing it or by firing.</summary>
    public sealed record Engage(int Target, bool WithGunfire) : Command;

    /// <summary>Changes the shot in use, at once.</summary>
    public sealed record LoadShot(int Ship, Shot Shot) : Command;

    /// <summary>Loads every gun at once. Used to set up a fight.</summary>
    public sealed record PrepareGuns(int Ship, Shot Shot) : Command;

    /// <summary>The player fires every loaded gun on the side that faces the nearest opponent.</summary>
    public sealed record Fire(int? Target = null) : Command;

    /// <summary>Jump between travel and battle pace instead of easing, for a view that fades between them.</summary>
    public sealed record CutClock(bool Cut) : Command;

    /// <summary>Replaces the tuning while the world runs. Used by prototypes.</summary>
    public sealed record SetTuning(Tuning Tuning) : Command;

    /// <summary>Replaces the numbers of one ship while it sails, except the men and guns it began with. Used by prototypes.</summary>
    public sealed record Refit(int Ship, ShipClass Class) : Command;
}

/// <summary>
/// The game's rules. It advances in fixed ticks, takes commands in and exposes state. The same seed,
/// tuning and commands always give the same result.
/// </summary>
public sealed class World(Tuning tuning, SeaData sea, ulong seed, WeatherTuning? weather = null, int? startYear = null)
{
    public const int TicksPerSecond = 60;
    public const double TickSeconds = 1.0 / TicksPerSecond;

    /// <summary>Sight never falls below this share of the ordinary, or fights at night would end at arm's length.</summary>
    private const double LeastClearness = 0.35;

    private SimRandom random = new(seed);
    private int nextId;
    private readonly List<Ship> ships = [];
    private readonly List<Captain> captains = [];
    private readonly List<WorldEvent> events = [];
    private readonly Gunnery gunnery = new();
    private double pace;
    private double rest;
    private bool cut;
    private (int ElapsedDays, DateOnly Date, double TradeShift, bool HurricaneSeason)? weatherDate;

    /// <summary>The displayed career date used by weather and scheduled voyages.</summary>
    internal DateOnly? CalendarDate => startYear is int year ? Career.OpeningDate(year).AddDays((int)Day) : null;

    public Tuning Tuning { get; private set; } = tuning;
    internal double EnemyAccuracy { get; set; } = 1;
    internal double StormEdgeAllowance { get; set; }
    internal double EnemyReloading { get; set; } = 1;
    public SeaData Sea { get; } = sea;
    public long Tick { get; private set; }

    /// <summary>Calendar days since the career began.</summary>
    public double Day { get; private set; }
    internal double DayLimit { get; init; } = double.PositiveInfinity;

    /// <summary>The speed the clock is at or easing towards.</summary>
    public ClockSpeed Clock { get; private set; } = ClockSpeed.Travel;

    /// <summary>0 at travel pace and 1 at battle pace. In between while the clock eases.</summary>
    public double BattlePace => pace * pace * (3 - 2 * pace);

    public Wind Wind { get; } = new(tuning.Wind);
    /// <summary>Storms and the time of day. Null where there is only fair weather and daylight.</summary>
    public Weather? Weather { get; } = weather is null ? null : new Weather(weather, seed);
    public Engagement? Engagement { get; private set; }

    /// <summary>The player's ship is the first.</summary>
    public IReadOnlyList<Ship> Ships => ships;
    public Ship Player => ships[0];

    /// <summary>Share of ordinary sight the player has, in the dark or in a storm.</summary>
    public double Clearness => Weather is null || ships.Count == 0 ? 1 : Math.Max(LeastClearness, Weather.Clearness(Player.Position));

    /// <summary>How fast the sea moves on: 1 when travelling and less in a battle.</summary>
    public double Flow => SpeedScale / Tuning.Sailing.TravelSpeed;

    /// <summary>The wind at a point, with gusts and storms.</summary>
    public double WindAt(Vec2 at) => Wind.StrengthAt(at, Tuning.Wind) * (Weather?.WindAt(at) ?? 1);
    public IReadOnlyList<Captain> Captains => captains;

    /// <summary>Shots in the air.</summary>
    public IReadOnlyList<Ball> Balls => gunnery.Balls;

    /// <summary>What happened during the latest tick.</summary>
    public IReadOnlyList<WorldEvent> Events => events;

    /// <summary>How many times faster than battle pace ships cover ground right now.</summary>
    public double SpeedScale => Tuning.Sailing.TravelSpeed + (1 - Tuning.Sailing.TravelSpeed) * BattlePace;

    public Ship AddShip(ShipClass shipClass, Vec2 position, double heading, string kind = "") =>
        AddShip(shipClass, position, heading, kind, null);

    internal Ship AddShip(ShipClass shipClass, Vec2 position, double heading, BatteryPlan battery) =>
        AddShip(shipClass, position, heading, "", battery);

    private Ship AddShip(ShipClass shipClass, Vec2 position, double heading, string kind, BatteryPlan? battery)
    {
        var ship = new Ship(nextId++, shipClass, position, heading) { Kind = kind, Battery = battery };
        ships.Add(ship);
        return ship;
    }

    public bool Firing(Ship ship) => gunnery.IsFiring(ship);

    public Ship? Find(int id)
    {
        foreach (var ship in ships)
            if (ship.Id == id) return ship;
        return null;
    }

    internal void Remove(Ship ship)
    {
        ships.Remove(ship);
        captains.RemoveAll(c => c.Ship == ship);
        foreach (var captain in captains.Where(c => c.Quarry == ship)) captain.Quarry = null;
        Engagement?.Leave(ship);
    }

    /// <summary>The player takes command of another ship. She leaves the captain she had.</summary>
    internal void TakeCommand(Ship ship, bool keepOld)
    {
        var old = ships[0];
        ships.Remove(ship);
        captains.RemoveAll(c => c.Ship == ship);
        ships[0] = ship;
        ship.Helm = 0;
        if (keepOld) ships.Add(old);
    }

    public Captain AddCaptain(Ship ship, Behaviour behaviour, params Vec2[] route) => AddCaptain(ship, behaviour, null, route);

    public Captain AddCaptain(Ship ship, Behaviour behaviour, Temperament? temperament, params Vec2[] route) => AddCaptain(ship, behaviour, temperament, "", route);

    /// <param name="temper">Key of the temperament in the data, for saving.</param>
    public Captain AddCaptain(Ship ship, Behaviour behaviour, Temperament? temperament, string temper, Vec2[] route)
    {
        var special = temperament?.SpecialShot ?? 0;
        var captain = new Captain(ship, behaviour, route) { Temperament = temperament, Temper = temper, HasChain = random.Chance(special), HasGrape = random.Chance(special) };
        if (temperament is not null) (ship.Morale, ship.AimedShare) = (temperament.Morale, temperament.AimedShare);
        captains.Add(captain);
        return captain;
    }

    public void Step(params ReadOnlySpan<Command> commands)
    {
        events.Clear();
        foreach (var command in commands) Apply(command);

        Tick++;
        if (Clock == ClockSpeed.Paused) return;

        var towards = Clock == ClockSpeed.Engagement ? 1 : -1;
        var ease = cut || Tuning.Engagement.EaseSeconds <= 0 ? 1 : TickSeconds / Tuning.Engagement.EaseSeconds;
        pace = Math.Clamp(pace + towards * ease, 0, 1);

        // Blend the length of a day by ratio, because the two paces are so far apart.
        Day = Math.Min(DayLimit, Day + TickSeconds / (Tuning.Clock.TravelSecondsPerDay
            * Math.Pow(Tuning.Clock.EngagementSecondsPerDay / Tuning.Clock.TravelSecondsPerDay, BattlePace)));

        rest = Math.Max(0, rest - TickSeconds);
        AdvanceWeather(TickSeconds);
        foreach (var captain in captains)
            if (captain.Decide(this, TickSeconds)) Engage(captain.Ship, captain.Ship, withGunfire: false);

        var battlePace = BattlePace;
        var agility = Tuning.Sailing.TravelAgility + (1 - Tuning.Sailing.TravelAgility) * battlePace;
        var speedScale = SpeedScale;
        var flow = speedScale / Tuning.Sailing.TravelSpeed;
        foreach (var ship in ships)
        {
            if (ship.IsBattery) continue;
            var rock = ship.Move(Tuning.Sailing, Tuning.Gunnery, Sea, Wind.From, WindAt(ship.Position), speedScale, agility, TickSeconds,
                startYear.HasValue && Sea.Chart is { } chart ? Passage.Current(chart, ship.Position) : default);
            if (rock is { HullLost: >= .005 } hit) events.Add(new WorldEvent.RockStruck(ship, hit.Landmark, hit.HullLost));
            if (Weather is null) continue;
            var allowance = ship == Player ? StormEdgeAllowance : 0;
            var harm = Weather.HarmAt(ship.Position, allowance);
            if (harm <= 0) continue;
            harm *= (Weather.Tuning.ReducedSailHarm + (1 - Weather.Tuning.ReducedSailHarm) * ship.SailSet) * flow * TickSeconds;
            ship.Batter(Weather.Tuning.SailsPerSecond * harm, Weather.Tuning.HullPerSecond * harm);
        }

        if (battlePace > 0.5) Battle();

        if (Engagement is null) return;
        Engagement.Observe(events, Wind.From, TickSeconds);
        if (Engagement.Step(Player, Tuning.Engagement, Clearness, TickSeconds)) EndEngagement();
    }

    internal void EndEngagement()
    {
        if (Engagement is null) return;
        events.Add(new WorldEvent.EngagementEnded(Engagement));
        foreach (var captain in captains) captain.StandDown();
        Engagement = null;
        gunnery.Clear();
        Clock = ClockSpeed.Travel;
        rest = Tuning.Engagement.RestSeconds;
    }

    /// <summary>Another ship joins the fight, on either side.</summary>
    internal void Join(Captain captain, Ship against)
    {
        if (Engagement is null || captain.Ship == Player) return;
        if (against == Player) Engagement.Join(captain.Ship);
        else if (!Engagement.Help(captain.Ship)) return;
        captain.Foe = against == Player ? null : against;
        events.Add(new WorldEvent.JoinedFight(captain.Ship, against == Player));
    }

    /// <summary>A running ship comes under the guns of a friendly fort, and is out of the fight.</summary>
    internal void Shelter(Ship ship, Vec2 anchorage)
    {
        Engagement?.Leave(ship);
        events.Add(new WorldEvent.ReachedShelter(ship, anchorage));
    }

    internal bool CanStartBatteryEngagement => Engagement is null && rest <= 0 && Player.Fate == Fate.Afloat;

    // Begun is handled synchronously by the career, which owns the political decision to start.
    internal Engagement StartBatteryEngagement(Ship fort)
    {
        if (!CanStartBatteryEngagement || !fort.IsBattery || !ships.Contains(fort))
            throw new InvalidOperationException("Cannot start the harbour battle.");
        Engagement = new Engagement(Player, withGunfire: true, random.State);
        Engagement.Join(fort);
        Clock = ClockSpeed.Engagement;
        return Engagement;
    }

    /// <summary>True when a broadside fired now would go towards the target.</summary>
    public bool Bears(Ship by, Ship at) => ClearOfLand(by, at) && Gunnery.Bears(by, at, Tuning.Gunnery);

    /// <summary>Returns the nearest intervening non-opponent afloat ship across the firing arc toward target, if any.</summary>
    public Ship? LineOfFireObstructedBy(Ship by, Ship target)
    {
        var toTarget = target.Position - by.Position;
        var targetRange = toTarget.Length;
        var shotRange = by.ShotRange(Tuning.Gunnery, by.Shot);
        if (targetRange < 1 || targetRange > shotRange) return null;
        var targetBearing = toTarget.Bearing;
        var aimCone = Math.Max(12, by.AimArc(Tuning.Gunnery));
        Ship? closest = null;
        var bestDistance = double.PositiveInfinity;
        for (var i = 0; i < ships.Count; i++)
        {
            var other = ships[i];
            if (other == by || other == target || other.IsBattery || other.Fate == Fate.Sunk) continue;
            if (Engagement?.Opponents.Contains(other) == true) continue;
            var gap = other.Position - by.Position;
            var distance = gap.Length;
            if (distance >= targetRange || distance > shotRange || distance >= bestDistance) continue;
            var halfWidth = Math.Atan2(other.Class.Length * 0.5, Math.Max(1, distance)) * 180 / Math.PI;
            var ally = Engagement?.Allies.Contains(other) == true;
            var cone = ally ? Math.Max(30, Math.Max(aimCone, halfWidth)) : Math.Max(aimCone, halfWidth);
            if (Angles.Between(gap.Bearing, targetBearing) <= cone)
                (closest, bestDistance) = (other, distance);
        }
        return closest;
    }

    private bool ClearOfLand(Ship by, Ship at) =>
        (by.Battery?.HasLine(Sea.Chart, at.Position) ?? true) && (at.Battery?.HasLine(Sea.Chart, by.Position) ?? true);

    internal SimRandom Random => random;

    internal bool Fire(Ship by, Ship at)
    {
        if (!ClearOfLand(by, at)) return false;
        // A round can hit either side. Its crew's accuracy stays with it after firing.
        var accuracy = EnemyAccuracy != 1 && Engagement is { } fight && fight.Opponents.Contains(by) ? EnemyAccuracy : 1;
        return gunnery.Fire(by, at, Tuning.Gunnery, random, events, accuracy);
    }

    internal void Report(WorldEvent happened) => events.Add(happened);

    private void Battle()
    {
        for (var i = 0; i < ships.Count; i++)
        {
            var first = ships[i];
            if (first.IsBattery || first.Fate == Fate.Sunk) continue;
            for (var j = i + 1; j < ships.Count; j++)
            {
                var second = ships[j];
                if (!second.IsBattery && second.Fate != Fate.Sunk && Ship.Fend(first, second, TickSeconds))
                    events.Add(new WorldEvent.ShipsTouched(first, second));
            }
        }

        foreach (var ship in ships)
        {
            var hostile = EnemyReloading != 1 && Engagement is { } fight && fight.Opponents.Contains(ship);
            ship.Reload(Tuning.Gunnery, hostile ? TickSeconds * EnemyReloading : TickSeconds);
        }
        FireBatteries();
        gunnery.Step(ships, Tuning.Gunnery, random, events, TickSeconds, Sea.Chart);
        foreach (var ship in ships)
        {
            if (ship.Fate == Fate.Sunk || ship.Hull > 1e-9) continue;
            ship.Fate = Fate.Sunk;
            // The last sinking can end the engagement before anyone reads the event.
            events.Add(new WorldEvent.ShipSunk(ship, Engagement?.Opponents.Contains(ship) == true));
        }
    }

    private void FireBatteries()
    {
        if (Engagement is not { } fight) return;
        foreach (var fort in fight.Opponents)
        {
            if (fort.Battery is not { } site || fort.Fate != Fate.Afloat || !fort.Ready) continue;
            var target = site.Covers(Player.Position) && ClearOfLand(fort, Player) ? Player : null;
            var reach = target is null ? double.MaxValue : (target.Position - site.Position).Length * 0.8;
            foreach (var ally in fight.Allies)
            {
                if (ally.Fate != Fate.Afloat || !site.Covers(ally.Position) || !ClearOfLand(fort, ally)) continue;
                var gap = (ally.Position - site.Position).Length;
                if (gap < reach) (target, reach) = (ally, gap);
            }
            if (target is not null) Fire(fort, target);
        }
    }

    internal void Strike(Ship ship)
    {
        if (ship.IsBattery || ship.Fate != Fate.Afloat) return;
        ship.Fate = Fate.Struck;
        ship.Helm = 0;
        events.Add(new WorldEvent.ShipStruck(ship));
    }

    /// <summary>The explicit target wins. With no target, prefer an active opponent inside the current firing solution.</summary>
    public Ship? FireTarget(int? target = null)
    {
        if (Engagement is not { } fight) return null;
        if (target is int id) return fight.Opponents.FirstOrDefault(ship => ship.Id == id && ship.Fate != Fate.Sunk);
        var reach = Player.ShotRange(Tuning.Gunnery, Player.Shot);
        Ship? nearest = null, bearing = null;
        var nearestDistance = double.PositiveInfinity;
        var bearingDistance = double.PositiveInfinity;
        for (var i = 0; i < fight.Opponents.Count; i++)
        {
            var ship = fight.Opponents[i];
            if (ship.Fate != Fate.Afloat) continue;
            var distance = (ship.Position - Player.Position).Length;
            if (distance < nearestDistance) (nearest, nearestDistance) = (ship, distance);
            if (distance < bearingDistance && distance <= reach && Bears(Player, ship))
                (bearing, bearingDistance) = (ship, distance);
        }
        return bearing ?? nearest;
    }

    private void Engage(Ship by, Ship opponent, bool withGunfire)
    {
        var reach = withGunfire ? by.OpeningRange(Tuning.Engagement) : Tuning.Engagement.CommitRange * Clearness;
        if ((opponent.Position - ships[0].Position).Length > reach || opponent == Player || opponent.IsBattery
            || captains.Any(c => c.Ship == opponent && (c.Behaviour == Behaviour.Follower || c.SafeConduct))
            || Engagement?.Allies.Contains(opponent) == true) return;
        if (Engagement is null)
        {
            if (rest > 0) return;
            Engagement = new Engagement(by, withGunfire, random.State);
            Clock = ClockSpeed.Engagement;
            events.Add(new WorldEvent.EngagementStarted(Engagement));
        }

        Engagement.Join(opponent);
        if (withGunfire) events.Add(new WorldEvent.ShotFired(by, by == opponent ? ships[0] : opponent));
    }

    internal WorldState Save() => new()
    {
        Tick = Tick, Day = Day, Clock = Clock, Pace = pace, Rest = rest, Cut = cut, Random = random.State, NextId = nextId, Wind = Wind.Save(), Weather = Weather?.Save(),
        Ships = [.. ships.Select(s => s.Save())], Captains = [.. captains.Select(c => c.Save())],
    };

    /// <summary>Puts a new world in the state another one was saved in. The same commands then give the same result.</summary>
    internal void Restore(WorldState state, IReadOnlyDictionary<string, ShipClass> classes, IReadOnlyDictionary<string, Temperament> temperaments)
    {
        (Tick, Day, Clock, pace, rest, cut, nextId) = (state.Tick, state.Day, state.Clock, state.Pace, state.Rest, state.Cut, state.NextId);
        random = new SimRandom(state.Random);
        Wind.Restore(state.Wind);
        if (state.Weather is { } saved) Weather?.Restore(saved);
        if (CalendarDate is { } date) Weather?.SetCalendar(date);
        ships.Clear();
        captains.Clear();
        ships.AddRange(state.Ships.Select(s => Ship.Restore(s, classes[s.Kind])));
        captains.AddRange(state.Captains.Select(c => Captain.Restore(c, Find(c.Ship) ?? throw new InvalidDataException($"captain without a ship: {c.Ship}"), temperaments)));
        foreach (var chase in state.Captains.Where(c => c.Quarry is not null)) captains.First(c => c.Ship.Id == chase.Ship).Quarry = Find(chase.Quarry!.Value);
    }

    /// <summary>Moves the calendar on while the ships wait, for a stay in port.</summary>
    internal void Skip(double days)
    {
        Day += days;
        if (startYear.HasValue) AdvanceWeather(days * Tuning.Clock.TravelSecondsPerDay);
    }

    private void AdvanceWeather(double seconds)
    {
        var centre = ships.Count > 0 ? ships[0].Position : default;
        var speedScale = SpeedScale;
        if ((weatherDate is null || weatherDate.Value.ElapsedDays != (int)Day) && CalendarDate is { } date)
        {
            Weather?.SetCalendar(date);
            weatherDate = ((int)Day, date, Passage.TradeShift(date), Passage.HurricaneSeason(date));
        }
        Weather?.Step(random, Wind, Sea, centre, speedScale, seconds, weatherDate?.HurricaneSeason ?? false);
        Wind.Step(Tuning.Wind, random, centre, speedScale, seconds, weatherDate?.TradeShift ?? 0,
            weatherDate is { } today ? Passage.Norther(today.Date, centre) : 0);
    }

    private void Apply(Command command)
    {
        switch (command)
        {
            case Command.SetClock c: Clock = c.Speed; break;
            case Command.SetHelm c: Find(c.Ship)!.Helm = Math.Clamp(c.Helm, -1, 1); break;
            case Command.SetSail c: Find(c.Ship)!.Sail = c.Sail; break;
            case Command.HoldWind c: Wind.Hold(c.From, c.Strength); break;
            case Command.ReleaseWind: Wind.Release(); break;
            case Command.Brew c: Weather?.Brew(c.At, c.Radius, c.Seconds, c.Fair); break;
            case Command.SetHour c: Weather?.SetHour(c.Hour); break;
            case Command.Engage c: if (Find(c.Target) is { } prey) Engage(ships[0], prey, c.WithGunfire); break;
            case Command.LoadShot c when Find(c.Ship) is { } loader && loader.CanLoad(c.Shot): loader.Shot = c.Shot; break;
            case Command.PrepareGuns c when Find(c.Ship) is { } gunner && gunner.CanLoad(c.Shot): gunner.Prepare(c.Shot); break;
            case Command.Fire c:
                var target = FireTarget(c.Target);
                if (target is not null) Fire(Player, target);
                break;
            case Command.CutClock c: cut = c.Cut; break;
            case Command.SetTuning c: Tuning = c.Tuning; break;
            case Command.Refit c: Find(c.Ship)!.Class = c.Class with { Guns = Find(c.Ship)!.Class.Guns, Crew = Find(c.Ship)!.Class.Crew }; break;
        }
    }
}

/// <summary>Everything about the nearby sea that has to survive saving. Nothing is saved in the middle of a fight.</summary>
public sealed record WorldState
{
    public required long Tick { get; init; }
    public required double Day { get; init; }
    public required ClockSpeed Clock { get; init; }
    public required double Pace { get; init; }
    public required double Rest { get; init; }
    public required bool Cut { get; init; }
    public required ulong Random { get; init; }
    public required int NextId { get; init; }
    public required WindState Wind { get; init; }
    public WeatherState? Weather { get; init; }
    public required ShipState[] Ships { get; init; }
    public required CaptainState[] Captains { get; init; }
}
