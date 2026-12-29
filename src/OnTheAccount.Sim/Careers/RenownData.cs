namespace OnTheAccount.Sim;

/// <summary>What people say about you, apart from what any nation thinks. Both run from 0 to 100.</summary>
public sealed class Renown
{
    /// <summary>How dangerous they think you are.</summary>
    public double Fear { get; set; } = 20;

    /// <summary>Whether you keep your promises.</summary>
    public double Word { get; set; } = 50;
}

public enum Colours { Own, Nation, Black, Red }

/// <summary>What flies at your masthead.</summary>
/// <param name="Nation">Whose colours they are, when they are a nation's.</param>
public sealed record Ensign(Colours Kind, Nation Nation = Nation.Pirates);

public sealed record RenownTuning
{
    /// <summary>Points of fear and word that fade each month, towards where everyone starts.</summary>
    [Limits(0, 20)] public required double FearFades { get; init; }
    [Limits(0, 20)] public required double WordMends { get; init; }

    /// <summary>Fear for taking a ship, for sinking one, as much again for a warship, and for killing people who gave up.</summary>
    [Limits(0, 100)] public required double Taken { get; init; }
    [Limits(0, 100)] public required double Sunk { get; init; }
    [Limits(0, 100)] public required double NoQuarter { get; init; }

    /// <summary>Word lost for it, for breaking terms, for firing under false colours and for being seen through.</summary>
    [Limits(0, 100)] public required double Butchery { get; init; }
    [Limits(0, 100)] public required double TermsBroken { get; init; }
    [Limits(0, 100)] public required double FalseFire { get; init; }
    [Limits(0, 100)] public required double Unmasked { get; init; }

    /// <summary>Standing lost with the nation whose flag you fired under, and with whoever saw through you.</summary>
    [Limits(0, 100)] public required double FlagAbused { get; init; }
    [Limits(0, 100)] public required double Caught { get; init; }

    /// <summary>Word won by keeping terms, by letting people go, and by keeping or breaking promises.</summary>
    [Limits(0, 100)] public required double TermsKept { get; init; }
    [Limits(0, 100)] public required double Spared { get; init; }
    [Limits(0, 100)] public required double MissionKept { get; init; }
    [Limits(0, 100)] public required double MissionBroken { get; init; }
    [Limits(0, 100)] public required double PardonBroken { get; init; }

    /// <summary>How strong you seem with no fear at all, and how much more with all there is.</summary>
    [Limits(0.1, 3)] public required double LeastDread { get; init; }
    [Limits(0, 5)] public required double Dread { get; init; }

    /// <summary>How each flag works on a crew that thinks about giving up.</summary>
    public required Dictionary<Colours, FlagTuning> Flags { get; init; }

    /// <summary>The red flag only frightens crews you outmatch this many times. Others fight with this much more heart.</summary>
    [Limits(1, 20)] public required double RedNeeds { get; init; }
    [Limits(1, 3)] public required double Desperate { get; init; }

    /// <summary>Metres at which a ship can be called on to strike, in clear weather.</summary>
    [Limits(20, 1000)] public required double HailRange { get; init; }

    /// <summary>Metres at which merchants steer clear of somebody they are afraid of.</summary>
    [Limits(0, 2000)] public required double WaryRange { get; init; }

    /// <summary>Fear at which a merchant knows your ship by sight.</summary>
    [Limits(0, 101)] public required double KnownAt { get; init; }

    /// <summary>False colours: suspicion each second close by, how far off it starts, and what makes it grow faster.</summary>
    [Limits(0, 1)] public required double Suspicion { get; init; }
    [Limits(60, 3000)] public required double SuspicionRange { get; init; }
    [Limits(1, 10)] public required double WarshipEyes { get; init; }
    [Limits(1, 10)] public required double BowsOn { get; init; }

    /// <summary>Chance that a surprise is spoilt when nobody has seen through you yet.</summary>
    [Limits(0, 1)] public required double LastLook { get; init; }
}

public sealed record FlagTuning
{
    /// <summary>Multiplies how strong you seem.</summary>
    [Limits(0.1, 5)] public required double Menace { get; init; }

    /// <summary>Share who would strike when hailed: this much, and this much more with a perfect word.</summary>
    [Limits(0, 1)] public required double Hail { get; init; }
    [Limits(0, 1)] public required double HailWord { get; init; }

    /// <summary>The same once she is caught and can't get away.</summary>
    [Limits(0, 1)] public required double Caught { get; init; }
    [Limits(0, 1)] public required double CaughtWord { get; init; }
}
