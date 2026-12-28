namespace OnTheAccount.Sim;

/// <summary>Numbers shared by the whole game. Loaded from game/data/tuning.json.</summary>
public sealed record Tuning
{
    public required ClockTuning Clock { get; init; }
    public required WindTuning Wind { get; init; }
    public required SailingTuning Sailing { get; init; }
    public required EngagementTuning Engagement { get; init; }
    public required GunneryTuning Gunnery { get; init; }
}

public sealed record ClockTuning
{
    [Limits(0.1, 60)] public required double TravelSecondsPerDay { get; init; }
    [Limits(1, 3600)] public required double EngagementSecondsPerDay { get; init; }
}
