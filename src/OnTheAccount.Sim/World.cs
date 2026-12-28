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

    /// <summary>Jump between travel and battle pace instead of easing, for a view that fades between them.</summary>
    public sealed record CutClock(bool Cut) : Command;

    /// <summary>Replaces the tuning while the world runs. Used by prototypes.</summary>
    public sealed record SetTuning(Tuning Tuning) : Command;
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

    public Captain AddCaptain(Ship ship, Behaviour behaviour, params Vec2[] route)
    {
        var captain = new Captain(ship, behaviour, route);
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
            ship.Move(Tuning.Sailing, Sea, Wind.From, Wind.StrengthAt(ship.Position, Tuning.Wind), SpeedScale, agility, TickSeconds);

        if (Engagement is null || !Engagement.Step(ships[0], Tuning.Engagement, TickSeconds)) return;
        events.Add(new WorldEvent.EngagementEnded(Engagement));
        Engagement = null;
        Clock = ClockSpeed.Travel;
        rest = Tuning.Engagement.RestSeconds;
    }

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
            case Command.CutClock c: cut = c.Cut; break;
            case Command.SetTuning c: Tuning = c.Tuning; break;
        }
    }
}
