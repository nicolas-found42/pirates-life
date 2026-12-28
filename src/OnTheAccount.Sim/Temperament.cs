namespace OnTheAccount.Sim;

public enum Goal { Outgun, Board, Flee, Surrender }

/// <summary>
/// How a captain fights. Loaded from game/data/temperaments.json. Everyone follows the same plan: with more
/// guns stand off, with more men try to board, when outmatched run, and when there is no hope strike.
/// Temperament sets where one turns into the next.
/// </summary>
public sealed record Temperament
{
    public required string Name { get; init; }

    /// <summary>
    /// Runs when its share of the two ships' strength falls below the first number, and turns to fight
    /// again above the second. An even match is 0.5.
    /// </summary>
    [Limits(0, 1)] public required double FleeBelow { get; init; }
    [Limits(0, 1)] public required double FightAbove { get; init; }

    /// <summary>Strikes its colours below this share of strength, once it is also too slow to get away.</summary>
    [Limits(0, 1)] public required double StrikeBelow { get; init; }

    /// <summary>Boards when it has this many times your men and no more guns than you.</summary>
    [Limits(0.5, 20)] public required double BoardAbove { get; init; }

    /// <summary>Distance it likes to fight at, and the longest range it fires at.</summary>
    [Limits(20, 500)] public required double FightRange { get; init; }
    [Limits(20, 500)] public required double HoldFireBeyond { get; init; }

    /// <summary>How much it works to stay out of your guns while bringing its own to bear.</summary>
    [Limits(0, 3)] public required double Guile { get; init; }

    /// <summary>Turns at bay after being held this close for this long while running.</summary>
    [Limits(0, 500)] public required double CorneredRange { get; init; }
    [Limits(0, 120)] public required double CorneredSeconds { get; init; }

    /// <summary>How wild this crew's aim is. 1 is a practised crew.</summary>
    [Limits(0.2, 5)] public required double Unsteadiness { get; init; }
}
