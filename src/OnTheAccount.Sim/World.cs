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

    public Tuning Tuning { get; } = tuning;
    public SeaData Sea { get; } = sea;
    public long Tick { get; private set; }

    /// <summary>Calendar days since the career began.</summary>
    public double Day { get; private set; }

    public ClockSpeed Clock { get; private set; } = ClockSpeed.Travel;
    public Wind Wind { get; } = new(tuning.Wind);

    /// <summary>The player's ship is the first.</summary>
    public IReadOnlyList<Ship> Ships => ships;

    public Ship AddShip(ShipClass shipClass, Vec2 position, double heading)
    {
        var ship = new Ship(ships.Count, shipClass, position, heading);
        ships.Add(ship);
        return ship;
    }

    public void Step(params ReadOnlySpan<Command> commands)
    {
        foreach (var command in commands) Apply(command);

        Tick++;
        if (Clock == ClockSpeed.Paused) return;

        var travelling = Clock == ClockSpeed.Travel;
        Day += TickSeconds / (travelling ? Tuning.Clock.TravelSecondsPerDay : Tuning.Clock.EngagementSecondsPerDay);

        var speedScale = travelling ? Tuning.Sailing.TravelSpeed : 1;
        var agility = travelling ? Tuning.Sailing.TravelAgility : 1;
        Wind.Step(Tuning.Wind, random, ships.Count > 0 ? ships[0].Position : default, speedScale, TickSeconds);
        foreach (var ship in ships)
            ship.Move(Tuning.Sailing, Sea, Wind.From, Wind.StrengthAt(ship.Position, Tuning.Wind), speedScale, agility, TickSeconds);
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
        }
    }
}
