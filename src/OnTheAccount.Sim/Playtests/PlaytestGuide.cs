namespace OnTheAccount.Sim;

/// <summary>What a playtest covers: the prototypes in order, and what to ask about each.</summary>
public sealed record PlaytestGuide
{
    public required PlaytestPart[] Parts { get; init; }
}

public sealed record PlaytestPart
{
    public required string Key { get; init; }
    public required string Title { get; init; }
    public required string Question { get; init; }

    /// <summary>How much play is enough, in words.</summary>
    public required string Goal { get; init; }

    public required string[] Tries { get; init; }
    public required PlaytestGoal[] Goals { get; init; }
    public required PlaytestAsk[] Asks { get; init; }
}

/// <summary>Something to do a number of times, or for a number of minutes, before answering.</summary>
public sealed record PlaytestGoal
{
    public required string Key { get; init; }
    public required string Label { get; init; }

    [Limits(1, 100)] public required double Target { get; init; }

    public required string Unit { get; init; }
}

public sealed record PlaytestAsk
{
    public required string Key { get; init; }
    public required string Ask { get; init; }
    public required string[] Options { get; init; }
}
