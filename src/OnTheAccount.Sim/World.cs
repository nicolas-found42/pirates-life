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

    /// <summary>The player starts an engagement with a ship in reach, by chasing it or by firing.</summary>
    public sealed record Engage(int Target, bool WithGunfire) : Command;

    /// <summary>Changes the shot in use, at once.</summary>
    public sealed record LoadShot(int Ship, Shot Shot) : Command;

    /// <summary>Loads every gun at once. Used to set up a fight.</summary>
    public sealed record PrepareGuns(int Ship, Shot Shot) : Command;

    /// <summary>The player fires every loaded gun on the side that faces the nearest opponent.</summary>
    public sealed record Fire : Command;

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
public sealed class World(Tuning tuning, SeaData sea, ulong seed)
{
    public const int TicksPerSecond = 60;
    public const double TickSeconds = 1.0 / TicksPerSecond;

    private readonly SimRandom random = new(seed);
    private readonly List<Ship> ships = [];
    private readonly List<Captain> captains = [];
    private readonly List<WorldEvent> events = [];
    private readonly Gunnery gunnery = new();
    private double pace;
    private double rest;
    private bool cut;

    public Tuning Tuning { get; private set; } = tuning;
    public SeaData Sea { get; } = sea;
    public long Tick { get; private set; }

    /// <summary>Calendar days since the career began.</summary>
    public double Day { get; private set; }

    /// <summary>The speed the clock is at or easing towards.</summary>
    public ClockSpeed Clock { get; private set; } = ClockSpeed.Travel;

    /// <summary>0 at travel pace and 1 at battle pace. In between while the clock eases.</summary>
    public double BattlePace => pace * pace * (3 - 2 * pace);

    public Wind Wind { get; } = new(tuning.Wind);
    public Engagement? Engagement { get; private set; }

    /// <summary>The player's ship is the first.</summary>
    public IReadOnlyList<Ship> Ships => ships;
    public IReadOnlyList<Captain> Captains => captains;

    /// <summary>Shots in the air.</summary>
    public IReadOnlyList<Ball> Balls => gunnery.Balls;

    /// <summary>What happened during the latest tick.</summary>
    public IReadOnlyList<WorldEvent> Events => events;

    /// <summary>How many times faster than battle pace ships cover ground right now.</summary>
    public double SpeedScale => Tuning.Sailing.TravelSpeed + (1 - Tuning.Sailing.TravelSpeed) * BattlePace;

    public Ship AddShip(ShipClass shipClass, Vec2 position, double heading)
    {
        var ship = new Ship(ships.Count, shipClass, position, heading);
        ships.Add(ship);
        return ship;
    }

    public Captain AddCaptain(Ship ship, Behaviour behaviour, params Vec2[] route) => AddCaptain(ship, behaviour, null, route);

    public Captain AddCaptain(Ship ship, Behaviour behaviour, Temperament? temperament, params Vec2[] route)
    {
        var special = temperament?.SpecialShot ?? 0;
        var captain = new Captain(ship, behaviour, route) { Temperament = temperament, HasChain = random.Chance(special), HasGrape = random.Chance(special) };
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
        Day += TickSeconds / (Tuning.Clock.TravelSecondsPerDay
            * Math.Pow(Tuning.Clock.EngagementSecondsPerDay / Tuning.Clock.TravelSecondsPerDay, BattlePace));

        rest = Math.Max(0, rest - TickSeconds);
        foreach (var captain in captains)
            if (captain.Decide(this, TickSeconds)) Engage(captain.Ship, captain.Ship, withGunfire: false);

        var agility = Tuning.Sailing.TravelAgility + (1 - Tuning.Sailing.TravelAgility) * BattlePace;
        Wind.Step(Tuning.Wind, random, ships.Count > 0 ? ships[0].Position : default, SpeedScale, TickSeconds);
        foreach (var ship in ships)
            ship.Move(Tuning.Sailing, Tuning.Gunnery, Sea, Wind.From, Wind.StrengthAt(ship.Position, Tuning.Wind), SpeedScale, agility, TickSeconds);
        if (BattlePace > 0.5) Battle();

        if (Engagement is null || !Engagement.Step(ships[0], Tuning.Engagement, TickSeconds)) return;
        events.Add(new WorldEvent.EngagementEnded(Engagement));
        Engagement = null;
        Clock = ClockSpeed.Travel;
        rest = Tuning.Engagement.RestSeconds;
    }

    /// <summary>True when a broadside fired now would go towards the other ship.</summary>
    public bool Bears(Ship by, Ship at) => Gunnery.Bears(by, at, Tuning.Gunnery);

    internal SimRandom Random => random;

    internal bool Fire(Ship by, Ship at) => gunnery.Fire(by, at, Tuning.Gunnery, random, events);

    internal void Report(WorldEvent happened) => events.Add(happened);

    private void Battle()
    {
        for (var i = 0; i < ships.Count; i++)
            for (var j = i + 1; j < ships.Count; j++)
                if (ships[i].Fate != Fate.Sunk && ships[j].Fate != Fate.Sunk && Ship.Fend(ships[i], ships[j], TickSeconds))
                    events.Add(new WorldEvent.ShipsTouched(ships[i], ships[j]));

        foreach (var ship in ships) ship.Reload(Tuning.Gunnery, TickSeconds);
        gunnery.Step(ships, Tuning.Gunnery, random, events, TickSeconds);
        foreach (var ship in ships)
        {
            if (ship.Fate == Fate.Sunk || ship.Hull > 1e-9) continue;
            ship.Fate = Fate.Sunk;
            events.Add(new WorldEvent.ShipSunk(ship));
        }
    }

    internal void Strike(Ship ship)
    {
        if (ship.Fate != Fate.Afloat) return;
        ship.Fate = Fate.Struck;
        ship.Helm = 0;
        events.Add(new WorldEvent.ShipStruck(ship));
    }

    private Ship? NearestOpponent() => Engagement?.Opponents.Where(o => o.Fate != Fate.Sunk)
        .MinBy(o => (o.Position - ships[0].Position).Length);

    private void Engage(Ship by, Ship opponent, bool withGunfire)
    {
        var reach = withGunfire ? Tuning.Engagement.FireRange : Tuning.Engagement.CommitRange;
        if ((opponent.Position - ships[0].Position).Length > reach) return;
        if (Engagement is null)
        {
            if (rest > 0) return;
            Engagement = new Engagement(by, withGunfire);
            Clock = ClockSpeed.Engagement;
            events.Add(new WorldEvent.EngagementStarted(Engagement));
        }

        Engagement.Join(opponent);
        if (withGunfire) events.Add(new WorldEvent.ShotFired(by, by == opponent ? ships[0] : opponent));
    }

    private void Apply(Command command)
    {
        switch (command)
        {
            case Command.SetClock c: Clock = c.Speed; break;
            case Command.SetHelm c: ships[c.Ship].Helm = Math.Clamp(c.Helm, -1, 1); break;
            case Command.SetSail c: ships[c.Ship].Sail = c.Sail; break;
            case Command.HoldWind c: Wind.Hold(c.From, c.Strength); break;
            case Command.ReleaseWind: Wind.Release(); break;
            case Command.Engage c: Engage(ships[0], ships[c.Target], c.WithGunfire); break;
            case Command.LoadShot c: ships[c.Ship].Shot = c.Shot; break;
            case Command.PrepareGuns c: ships[c.Ship].Prepare(c.Shot); break;
            case Command.Fire: if (NearestOpponent() is { } target) Fire(ships[0], target); break;
            case Command.CutClock c: cut = c.Cut; break;
            case Command.SetTuning c: Tuning = c.Tuning; break;
            case Command.Refit c: ships[c.Ship].Class = c.Class with { Guns = ships[c.Ship].Class.Guns, Crew = ships[c.Ship].Class.Crew }; break;
        }
    }
}
