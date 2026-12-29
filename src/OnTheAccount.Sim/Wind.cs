namespace OnTheAccount.Sim;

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

    [Limits(0, 16)] public required int Gusts { get; init; }
    [Limits(10, 2000)] public required double GustRadius { get; init; }

    /// <summary>Extra wind at the centre of a gust, as a share of the ordinary wind.</summary>
    [Limits(0, 2)] public required double GustBoost { get; init; }
}

/// <summary>A patch of stronger wind that crosses the water with the breeze.</summary>
public sealed class Gust
{
    public Vec2 Position { get; internal set; }
    public double Radius { get; internal set; }
}

/// <summary>Wind that drifts between random targets around its usual direction, with moving gusts.</summary>
public sealed class Wind
{
    private const double GustArea = 1400;

    private readonly Gust[] gusts;
    private double targetFrom;
    private double targetStrength;
    private double untilShift;

    public Wind(WindTuning tuning)
    {
        From = targetFrom = tuning.UsualFrom;
        Strength = targetStrength = (tuning.MinStrength + tuning.MaxStrength) / 2;
        gusts = [.. Enumerable.Range(0, tuning.Gusts).Select(_ => new Gust())];
    }

    /// <summary>Direction the wind blows from, in degrees clockwise from north.</summary>
    public double From { get; private set; }

    /// <summary>1 is an ordinary sailing breeze.</summary>
    public double Strength { get; private set; }

    /// <summary>True when someone has fixed the wind by hand.</summary>
    public bool Held { get; private set; }

    public IReadOnlyList<Gust> Gusts => gusts;

    public double StrengthAt(Vec2 point, WindTuning tuning)
    {
        var boost = 0.0;
        foreach (var gust in gusts)
            if (gust.Radius > 0)
                boost = Math.Max(boost, 1 - (point - gust.Position).Length / gust.Radius);
        return Strength * (1 + tuning.GustBoost * Math.Min(1, Math.Max(0, boost) * 2));
    }

    internal void Hold(double from, double strength)
    {
        Held = true;
        From = targetFrom = Angles.Wrap360(from);
        Strength = targetStrength = Math.Clamp(strength, 0, 3);
    }

    internal void Release() => Held = false;

    internal WindState Save() => new(From, Strength, targetFrom, targetStrength, untilShift, Held, [.. gusts.Select(g => new GustState(g.Position, g.Radius))]);

    internal void Restore(WindState state)
    {
        (From, Strength, targetFrom, targetStrength, untilShift, Held) = (state.From, state.Strength, state.TargetFrom, state.TargetStrength, state.UntilShift, state.Held);
        for (var i = 0; i < Math.Min(gusts.Length, state.Gusts.Length); i++) (gusts[i].Position, gusts[i].Radius) = (state.Gusts[i].Position, state.Gusts[i].Radius);
    }

    /// <param name="around">Gusts are kept near this point, so there is always something to ride.</param>
    internal void Step(WindTuning tuning, SimRandom random, Vec2 around, double speedScale, double seconds, double shift = 0, double north = 0)
    {
        if (!Held)
        {
            untilShift -= seconds;
            if (untilShift <= 0)
            {
                untilShift = tuning.ShiftSeconds * random.Range(0.75, 1.5);
                targetFrom = tuning.UsualFrom + random.Range(-tuning.Wander, tuning.Wander);
                targetStrength = random.Range(tuning.MinStrength, tuning.MaxStrength);
            }

            var ease = 1 - Math.Exp(-seconds * (2 + north * 12) / tuning.ShiftSeconds);
            var trades = targetFrom + shift;
            var towards = trades + Angles.Wrap180(-trades) * north;
            From = Angles.Wrap360(From + Angles.Wrap180(towards - From) * ease);
            Strength += (targetStrength + north * 0.45 - Strength) * ease;
        }

        var travel = Vec2.FromBearing(From + 180, 5 * Strength * speedScale * seconds);
        foreach (var gust in gusts)
        {
            gust.Position += travel;
            if (gust.Radius > 0 && (gust.Position - around).Length < GustArea) continue;

            // First placement is anywhere nearby. Later ones arrive from upwind.
            var bearing = gust.Radius == 0 ? random.Range(0, 360) : From + random.Range(-70, 70);
            var distance = gust.Radius == 0 ? random.Range(200, GustArea) : GustArea * 0.95;
            gust.Position = around + Vec2.FromBearing(bearing, distance);
            gust.Radius = tuning.GustRadius * random.Range(0.7, 1.3);
        }
    }
}

public sealed record GustState(Vec2 Position, double Radius);
public sealed record WindState(double From, double Strength, double TargetFrom, double TargetStrength, double UntilShift, bool Held, GustState[] Gusts);
