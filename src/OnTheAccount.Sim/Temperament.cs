namespace OnTheAccount.Sim;

public enum Goal { Outgun, Board, Flee, Surrender }

/// <summary>
/// How a captain fights. Loaded from game/data/temperaments.json. Everyone weighs up sails, men and guns in the
/// same way, set out in <see cref="Captain.Weigh"/>. Temperament sets how far behind counts as losing.
/// </summary>
public sealed record Temperament
{
    public required string Name { get; init; }

    /// <summary>
    /// Reckons a side is worse off below this share of what the other has. The same goes both ways, but it looks
    /// for its own weakness first, so above 1 it feels outmatched even in an even fight.
    /// </summary>
    [Limits(0.05, 3)] public required double WorseSails { get; init; }
    [Limits(0.05, 3)] public required double WorseCrew { get; init; }
    [Limits(0.05, 3)] public required double WorseGuns { get; init; }

    /// <summary>Distance it likes to fight at, and the longest range it fires at.</summary>
    [Limits(20, 500)] public required double FightRange { get; init; }
    [Limits(20, 500)] public required double HoldFireBeyond { get; init; }

    /// <summary>How much it works to stay out of your guns while bringing its own to bear.</summary>
    [Limits(0, 3)] public required double Guile { get; init; }

    /// <summary>See <see cref="Ship.Morale"/> and <see cref="Ship.AimedShare"/>.</summary>
    [Limits(0.5, 5)] public required double Morale { get; init; }
    [Limits(0, 1)] public required double AimedShare { get; init; }

    /// <summary>Chance that she carries chain, and the same again for grape. Everyone has round shot.</summary>
    [Limits(0, 1)] public required double SpecialShot { get; init; }

    /// <summary>Fewest men and guns aboard, as a share of what the ship can carry. The rest is chance.</summary>
    [Limits(0.1, 1)] public required double Manned { get; init; }

    /// <summary>The kinds of ship its captains are found in.</summary>
    public required Trade[] Trades { get; init; }
}
