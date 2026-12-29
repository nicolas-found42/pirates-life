namespace OnTheAccount.Sim;

/// <summary>Something the courts of Europe settle on a given day. Word of it still has to cross the sea.</summary>
public sealed record CrownAct
{
    public required DateOnly Date { get; init; }

    /// <summary>The nation whose ship brings the news, and the one it concerns.</summary>
    public required Nation By { get; init; }
    public required Nation With { get; init; }

    /// <summary>A declaration of war when true, and a peace when false.</summary>
    public required bool War { get; init; }
}

public sealed record DiplomacyTuning
{
    public required CrownAct[] History { get; init; }

    /// <summary>Chance each month that governors at war agree a local truce, or that governors at peace fall out.</summary>
    [Limits(0, 1)] public required double TruceChance { get; init; }
    [Limits(0, 1)] public required double ReprisalChance { get; init; }

    /// <summary>Days such an arrangement lasts before Europe's word counts again.</summary>
    [Limits(30, 3650)] public required double LeastDays { get; init; }
    [Limits(30, 3650)] public required double MostDays { get; init; }

    /// <summary>Days before a crown writes again when its courier is lost, and how many couriers it sends in all.</summary>
    [Limits(1, 1000)] public required double RetryDays { get; init; }
    [Limits(1, 20)] public required int Couriers { get; init; }

    /// <summary>Days before everybody in every port knows about a war or a peace.</summary>
    [Limits(0, 1000)] public required double NewsDays { get; init; }
}

/// <summary>One step in a nation's service.</summary>
public sealed record RankData
{
    public required string Title { get; init; }

    /// <summary>What it opens in that nation's ports, in a few words.</summary>
    public required string Benefit { get; init; }
    [Limits(1, 100)] public required double Standing { get; init; }

    /// <summary>Multiplies the men who will sign on, and what repairs cost.</summary>
    [Limits(1, 5)] public required double Recruits { get; init; }
    [Limits(0, 1)] public required double Repairs { get; init; }

    /// <summary>Share of the merchant's margin that is waived.</summary>
    [Limits(0, 0.6)] public required double Trade { get; init; }

    /// <summary>Shipping letters shown to you as if you had called this many times more.</summary>
    [Limits(0, 6)] public required int Letters { get; init; }

    /// <summary>Multiplies what missions pay.</summary>
    [Limits(1, 5)] public required double Pay { get; init; }
}

public sealed record ServiceTuning
{
    public required RankData[] Ranks { get; init; }

    /// <summary>Pesos for a letter of marque, by how many other crowns you already serve.</summary>
    [Limits(0, 100000)] public required double[] Letter { get; init; }

    /// <summary>From this rank with one nation, its enemies will give you no more than the second.</summary>
    [Limits(1, 10)] public required int Exclusive { get; init; }
    [Limits(1, 10)] public required int Capped { get; init; }

    /// <summary>Days to choose when two nations that both hold you that high go to war.</summary>
    [Limits(1, 3650)] public required double ChooseDays { get; init; }

    /// <summary>Goodwill never fades below this share of what your rank asked for.</summary>
    [Limits(0, 1)] public required double Kept { get; init; }

    /// <summary>Standing at which a commission is taken back.</summary>
    [Limits(-100, 0)] public required double Revoked { get; init; }

    /// <summary>What a commission's own nation gives you of what its enemy takes away, and what it takes for an attack on a friend.</summary>
    [Limits(0, 3)] public required double LawfulThanks { get; init; }
    [Limits(0, 3)] public required double Breach { get; init; }

    /// <summary>Share of the harm done under a commission that is forgiven when peace is made.</summary>
    [Limits(0, 1)] public required double Forgiven { get; init; }

    /// <summary>How long a warship sails with you, and how long before you may ask again.</summary>
    [Limits(1, 365)] public required double SupportDays { get; init; }
    [Limits(1, 3650)] public required double SupportRest { get; init; }

    /// <summary>Days between the governors you may name.</summary>
    [Limits(1, 3650)] public required double NameDays { get; init; }
}

public sealed record HunterTuning
{
    /// <summary>Heat a capture leaves in the nearest port of her nation, and the share of it that fades in a month.</summary>
    [Limits(0, 1000)] public required double Heat { get; init; }
    [Limits(0, 1)] public required double Cooling { get; init; }

    /// <summary>How far from a port news of an attack still counts against you there.</summary>
    [Limits(0, 20000)] public required double Concern { get; init; }

    /// <summary>Heat at which one port shuts its gates, even while the rest of the nation will have you.</summary>
    [Limits(1, 10000)] public required double Shut { get; init; }

    /// <summary>Hunters out at once for one nation, and against you in all.</summary>
    [Limits(0, 20)] public required int Most { get; init; }
    [Limits(0, 20)] public required int MostInAll { get; init; }

    /// <summary>Another hunter for each of this many points below hostile.</summary>
    [Limits(1, 100)] public required double PointsEach { get; init; }

    /// <summary>Days between one hunter sailing and the next.</summary>
    [Limits(1, 1000)] public required double EveryDays { get; init; }

    /// <summary>Days after which a sighting of you is worth nothing.</summary>
    [Limits(1, 1000)] public required double SightingDays { get; init; }

    /// <summary>The price on your head for each point below nothing.</summary>
    [Limits(0, 1000)] public required double Bounty { get; init; }
}

public sealed record AmendsTuning
{
    /// <summary>The fine for a point rises by its ordinary price again for each of this many points below nothing, and by this share for every fine before.</summary>
    [Limits(1, 1000)] public required double SteepAfter { get; init; }
    [Limits(0, 5)] public required double FineAgain { get; init; }

    /// <summary>What an envoy costs, and the points he wins if his ship gets there.</summary>
    [Limits(0, 100000)] public required double Envoy { get; init; }
    [Limits(0, 100)] public required double EnvoyWins { get; init; }

    /// <summary>Where a pardon leaves you, how long you promise to leave them alone, and how long before they would offer another.</summary>
    [Limits(-100, 100)] public required double AfterPardon { get; init; }
    [Limits(1, 3650)] public required double PardonDays { get; init; }
    [Limits(1, 10000)] public required double PardonAgain { get; init; }

    /// <summary>Your word has to be at least this good for anyone to believe your promise.</summary>
    [Limits(0, 100)] public required double PardonWord { get; init; }

    /// <summary>Points lost for breaking the promise.</summary>
    [Limits(0, 100)] public required double Broken { get; init; }
}
