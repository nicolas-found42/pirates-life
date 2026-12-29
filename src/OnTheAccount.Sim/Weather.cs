namespace OnTheAccount.Sim;

/// <summary>Storms, day and night. Loaded from game/data/weather.json.</summary>
public sealed record WeatherTuning
{
    /// <summary>
    /// Seconds for the light to go round once. Days on the calendar pass far too quickly to show, so the light keeps
    /// its own time, the same in travel and in battle.
    /// </summary>
    [Limits(20, 3600)] public required double LightSeconds { get; init; }

    /// <summary>Share of that time that is dark, and the share that dusk and dawn each take.</summary>
    [Limits(0, 0.9)] public required double NightShare { get; init; }
    [Limits(0.01, 0.2)] public required double DuskShare { get; init; }

    /// <summary>How far away a ship can be seen on a clear day, and the share of that at night and in a storm.</summary>
    [Limits(100, 5000)] public required double Sight { get; init; }
    [Limits(0.1, 1)] public required double NightSight { get; init; }
    [Limits(0.1, 1)] public required double StormSight { get; init; }

    /// <summary>Most seconds of clear weather between storms, and most seconds a storm lasts. Neither is ever less than half.</summary>
    [Limits(1, 3600)] public required double ClearSeconds { get; init; }
    [Limits(10, 3600)] public required double StormSeconds { get; init; }
    [Limits(50, 2000)] public required double StormRadius { get; init; }

    /// <summary>Metres per second at battle pace. A storm travels with the wind.</summary>
    [Limits(0, 60)] public required double StormSpeed { get; init; }

    /// <summary>Share of its radius where a storm starts to do harm. Outside that there is only more wind.</summary>
    [Limits(0.1, 1)] public required double StormCore { get; init; }

    /// <summary>Multiplies the wind at the edge and in the middle.</summary>
    [Limits(1, 4)] public required double EdgeWind { get; init; }
    [Limits(1, 4)] public required double CoreWind { get; init; }

    /// <summary>Share of the sails and hull lost each second in the middle, at travel pace under full sail.</summary>
    [Limits(0, 1)] public required double SailsPerSecond { get; init; }
    [Limits(0, 1)] public required double HullPerSecond { get; init; }

    /// <summary>Fair squalls move with the wind and strengthen it without rain or damage.</summary>
    [Limits(10, 3600)] public double FairClearSeconds { get; init; } = 85;
    [Limits(10, 3600)] public double FairSeconds { get; init; } = 75;
    [Limits(50, 2000)] public double FairRadius { get; init; } = 240;
    [Limits(1, 4)] public double FairWind { get; init; } = 1.32;

    /// <summary>Share of that harm taken under reduced sail.</summary>
    [Limits(0, 1)] public required double ReducedSailHarm { get; init; }
}

/// <summary>A cloud bank crossing the sea.</summary>
public sealed class Storm
{
    public Vec2 Position { get; internal set; }
    public double Radius { get; internal set; }
    public double Age { get; internal set; }
    public double Left { get; internal set; }

    /// <summary>1 at its height. It gathers and blows itself out over several seconds.</summary>
    public double Power => Math.Clamp(Math.Min(Age, Left) / 10, 0, 1);

    /// <summary>0 at the edge and beyond, 1 in the middle.</summary>
    public double DepthAt(Vec2 at) => Math.Clamp(1 - (at - Position).Length / Radius, 0, 1);
}

/// <summary>Storms that can be seen coming, and light that comes and goes.</summary>
public sealed class Weather
{
    internal Weather(WeatherTuning tuning, ulong seed = 0)
    {
        Tuning = tuning;
        NightShare = tuning.NightShare;
        untilStorm = tuning.ClearSeconds;
        untilFair = tuning.FairClearSeconds;
        fairRandom = new SimRandom(seed ^ 0xc666d6c4f0beb7d3UL);
    }

    private double untilStorm, untilFair;
    private SimRandom fairRandom;

    // A short sea day makes night tactics accessible at both sailing paces.
    // Its daylight share follows the season of the displayed career date.
    internal double NightShare { get; private set; }

    internal void SetCalendar(DateOnly date)
    {
        var summer = date.DayNumber - new DateOnly(date.Year, 6, 21).DayNumber;
        NightShare = Math.Clamp(Tuning.NightShare - .04 * Math.Cos(summer * (Math.Tau / 365.2425)), .1, .8);
    }

    public WeatherTuning Tuning { get; }
    public Storm? Storm { get; private set; }
    public Storm? FairSquall { get; private set; }

    /// <summary>Time of day from 0 to 1, starting at sunrise.</summary>
    public double Hour { get; private set; } = 0.08;

    /// <summary>0 in daylight and 1 at night.</summary>
    public double Darkness
    {
        get
        {
            var night = 1 - NightShare;
            var deep = Math.Min((Hour - night) / Tuning.DuskShare, (1 - Hour) / Tuning.DuskShare);
            var t = Math.Clamp(deep, 0, 1);
            return t * t * (3 - 2 * t);
        }
    }

    /// <summary>How rough the storm is at a point, from 0 where there is none to 1 in its middle.</summary>
    public double Fury(Vec2 at) => Storm is null ? 0 : Math.Clamp(Storm.DepthAt(at) / (1 - Tuning.StormCore + 0.15), 0, 1) * Storm.Power;

    /// <summary>Multiplies the ordinary wind.</summary>
    public double WindAt(Vec2 at)
    {
        var fairWind = FairSquall is { } fair
            ? 1 + (Tuning.FairWind - 1) * Math.Min(1, 2 * fair.DepthAt(at)) * fair.Power
            : 1;
        if (Storm is null) return fairWind;
        var depth = Storm.DepthAt(at);
        var rim = 1 - Tuning.StormCore;
        var gale = depth < rim * 0.4 ? 1 + (Tuning.EdgeWind - 1) * depth / (rim * 0.4)
            : depth < rim ? Tuning.EdgeWind
            : Tuning.EdgeWind + (Tuning.CoreWind - Tuning.EdgeWind) * Math.Min(1, (depth - rim) / 0.15);
        return Math.Max(fairWind, 1 + (gale - 1) * Storm.Power);
    }

    /// <summary>Share of full harm the storm does at a point. None at its edge.</summary>
    public double HarmAt(Vec2 at) => HarmAt(at, 0);

    internal double HarmAt(Vec2 at, double edgeAllowance)
    {
        if (Storm is null) return 0;
        var edge = 1 - Tuning.StormCore + edgeAllowance;
        return Math.Clamp((Storm.DepthAt(at) - edge) / (0.15 - edgeAllowance), 0, 1) * Storm.Power;
    }

    /// <summary>Share of ordinary sight left at a point.</summary>
    public double Clearness(Vec2 at) => (1 + (Tuning.NightSight - 1) * Darkness) * (1 + (Tuning.StormSight - 1) * Fury(at));

    internal void Step(SimRandom random, Wind wind, SeaData sea, Vec2 player, double speedScale, double seconds, bool hurricaneSeason = false)
    {
        Hour = (Hour + seconds / Tuning.LightSeconds) % 1;
        var drift = Storm is not null || FairSquall is not null
            ? Vec2.FromBearing(wind.From + 180, Tuning.StormSpeed * speedScale * seconds)
            : default;
        StepFairSquall(sea, player, wind.From, drift, seconds);
        if (Storm is { } storm)
        {
            MoveCloud(storm, drift, seconds);
            if (storm.Left > 0) return;
            Storm = null;
            untilStorm = Tuning.ClearSeconds * random.Range(0.5, 1);
            return;
        }

        untilStorm -= seconds * (hurricaneSeason ? 2.4 : 1);
        if (untilStorm > 0) return;

        // It gathers well away from the player, somewhere upwind, so it can be seen coming and avoided.
        var at = player + Vec2.FromBearing(wind.From + random.Range(-60, 60), Tuning.StormRadius + Tuning.Sight * random.Range(0.6, 1.1));
        Storm = new Storm { Position = sea.Chart?.Inside(at) ?? at, Radius = Tuning.StormRadius * random.Range(0.8, 1.2) * (hurricaneSeason ? 1.35 : 1), Left = Tuning.StormSeconds * random.Range(0.5, 1) };
    }

    private static void MoveCloud(Storm cloud, Vec2 drift, double seconds)
    {
        cloud.Age += seconds;
        cloud.Left -= seconds;
        cloud.Position += drift;
    }

    private void StepFairSquall(SeaData sea, Vec2 player, double windFrom, Vec2 drift, double seconds)
    {
        if (FairSquall is { } fair)
        {
            MoveCloud(fair, drift, seconds);
            if (fair.Left > 0) return;
            FairSquall = null;
            untilFair = Tuning.FairClearSeconds * fairRandom.Range(0.65, 1);
            return;
        }

        untilFair -= seconds;
        if (untilFair > 0) return;

        var radius = Tuning.FairRadius * fairRandom.Range(0.8, 1.2);
        var at = player + Vec2.FromBearing(windFrom + fairRandom.Range(-65, 65), radius + Tuning.Sight * 0.45);
        FairSquall = new Storm
        {
            Position = sea.Chart?.Inside(at) ?? at,
            Radius = radius,
            Left = Tuning.FairSeconds * fairRandom.Range(0.7, 1),
        };
    }

    /// <summary>Used by tests and rehearsal scenes.</summary>
    internal void Brew(Vec2 at, double radius, double seconds, bool fair = false)
    {
        var cloud = new Storm { Position = at, Radius = radius, Age = 10, Left = seconds };
        if (fair) FairSquall = cloud;
        else Storm = cloud;
    }

    internal void SetHour(double hour) => Hour = hour;

    private static StormState? Pack(Storm? cloud) => cloud is { } s ? new(s.Position, s.Radius, s.Age, s.Left) : null;
    private static Storm? Unpack(StormState? state) => state is { } s
        ? new Storm { Position = s.Position, Radius = s.Radius, Age = s.Age, Left = s.Left }
        : null;

    internal WeatherState Save() => new(Hour, untilStorm, Pack(Storm))
    {
        FairSquall = Pack(FairSquall),
        UntilFair = untilFair,
        FairRandom = fairRandom.State,
    };

    internal void Restore(WeatherState state)
    {
        (Hour, untilStorm) = (state.Hour, state.UntilStorm);
        Storm = Unpack(state.Storm);
        FairSquall = Unpack(state.FairSquall);
        untilFair = state.UntilFair ?? Tuning.FairClearSeconds;
        if (state.FairRandom is { } random) fairRandom = new SimRandom(random);
    }
}

public sealed record StormState(Vec2 Position, double Radius, double Age, double Left);
public sealed record WeatherState(double Hour, double UntilStorm, StormState? Storm)
{
    public StormState? FairSquall { get; init; }
    public double? UntilFair { get; init; }
    public ulong? FairRandom { get; init; }
}
