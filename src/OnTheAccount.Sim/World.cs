namespace OnTheAccount.Sim;

public enum ClockSpeed { Travel, Engagement, Paused }

/// <summary>Something the player asked for. The world applies commands at the start of a tick.</summary>
public abstract record Command
{
    public sealed record SetClock(ClockSpeed Speed) : Command;
}

/// <summary>
/// The game's rules. It advances in fixed ticks, takes commands in and exposes state. The same seed,
/// tuning and commands always give the same result.
/// </summary>
public sealed class World(Tuning tuning, ulong seed)
{
    public const int TicksPerSecond = 60;
    public const double TickSeconds = 1.0 / TicksPerSecond;

    private readonly SimRandom random = new(seed);

    public long Tick { get; private set; }

    /// <summary>Calendar days since the career began.</summary>
    public double Day { get; private set; }

    public ClockSpeed Clock { get; private set; } = ClockSpeed.Travel;
    public Wind Wind { get; } = new(tuning.Wind);

    public void Step(params ReadOnlySpan<Command> commands)
    {
        foreach (var command in commands)
            if (command is Command.SetClock set) Clock = set.Speed;

        Tick++;
        if (Clock == ClockSpeed.Paused) return;

        Day += TickSeconds / (Clock == ClockSpeed.Travel
            ? tuning.Clock.TravelSecondsPerDay
            : tuning.Clock.EngagementSecondsPerDay);
        Wind.Step(random, TickSeconds);
    }
}
