namespace OnTheAccount.Sim;

/// <summary>Numbers shared by the whole game. Loaded from game/data/tuning.json.</summary>
public sealed record Tuning
{
    public required ClockTuning Clock { get; init; }
    public required WindTuning Wind { get; init; }
}

public sealed record ClockTuning
{
    [Limits(0.1, 60)] public required double TravelSecondsPerDay { get; init; }
    [Limits(1, 3600)] public required double EngagementSecondsPerDay { get; init; }
}

public sealed record WindTuning
{
    /// <summary>Direction the wind usually blows from, in degrees clockwise from north.</summary>
    [Limits(0, 360)] public required double UsualFrom { get; init; }

    /// <summary>How far the wind normally wanders either side of its usual direction, in degrees.</summary>
    [Limits(0, 180)] public required double Wander { get; init; }

    [Limits(0.1, 3)] public required double MinStrength { get; init; }
    [Limits(0.1, 3)] public required double MaxStrength { get; init; }

    /// <summary>Real seconds for the wind to drift most of the way to a new target.</summary>
    [Limits(1, 3600)] public required double ShiftSeconds { get; init; }
}
