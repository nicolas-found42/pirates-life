namespace OnTheAccount.Sim;

public enum Shot { Round, Chain, Grape }

public enum Side { Port, Starboard }

/// <summary>One kind of shot. Each ball that hits harms one thing, and the first four numbers are the relative chances of which.</summary>
public sealed record ShotData
{
    /// <summary>Metres a ball carries.</summary>
    [Limits(20, 1000)] public required double Range { get; init; }
    [Limits(0, 100)] public required double Hull { get; init; }
    [Limits(0, 100)] public required double Sails { get; init; }
    [Limits(0, 100)] public required double Guns { get; init; }
    [Limits(0, 100)] public required double Crew { get; init; }

    /// <summary>Men lost to a ball that hits the crew.</summary>
    [Limits(1, 20)] public required double MenPerHit { get; init; }
}

public sealed record GunneryTuning
{
    public required Dictionary<Shot, ShotData> Shots { get; init; }

    /// <summary>Seconds to load one gun with enough men. They are loaded one after another.</summary>
    [Limits(0.05, 5)] public required double SecondsPerGun { get; init; }

    /// <summary>Men needed for each gun, on top of those sailing the ship, to load at full speed.</summary>
    [Limits(0.5, 20)] public required double MenPerGun { get; init; }

    /// <summary>Slowest loading gets, as a share of full speed, with hardly anyone left.</summary>
    [Limits(0.05, 1)] public required double SlowestReload { get; init; }

    /// <summary>Metres per second.</summary>
    [Limits(50, 1000)] public required double BallSpeed { get; init; }

    /// <summary>
    /// Guns fire straight out from the side. The crew swings them this many degrees at most towards where
    /// the target will be. The rest of the aiming is done with the helm.
    /// </summary>
    [Limits(0, 80)] public required double AimHelp { get; init; }

    /// <summary>Usual error in degrees when the ship holds steady.</summary>
    [Limits(0, 30)] public required double Spread { get; init; }

    /// <summary>Extra error for each degree per second the firing ship is turning.</summary>
    [Limits(0, 2)] public required double SpreadWhenTurning { get; init; }

    /// <summary>Full close-range bonus inside the first distance, falling to none at the second. 1 is no bonus.</summary>
    [Limits(0, 500)] public required double CloseRange { get; init; }
    [Limits(1, 1000)] public required double OrdinaryRange { get; init; }
    [Limits(1, 5)] public required double CloseBonus { get; init; }

    /// <summary>A ball that arrives within this many degrees of the keel line rakes the ship.</summary>
    [Limits(1, 80)] public required double RakeAngle { get; init; }
    [Limits(1, 5)] public required double RakeBonus { get; init; }

    /// <summary>Below this share of hull a ship starts to slow. 0 means damage never slows her until she sinks.</summary>
    [Limits(0, 1)] public required double FloodingBelow { get; init; }

    /// <summary>Share of speed a ship keeps with every sail shot away, so nobody is ever stuck for good.</summary>
    [Limits(0, 1)] public required double JuryRig { get; init; }

    /// <summary>Share of sail damage taken under reduced sail.</summary>
    [Limits(0.1, 1)] public required double ReducedSailDamage { get; init; }

    /// <summary>A crew outnumbered this many times gives up as soon as the ships touch.</summary>
    [Limits(1, 50)] public required double YieldWhenOutnumbered { get; init; }
}

/// <summary>One shot in the air.</summary>
public sealed class Ball(Ship by, Ship at, Shot shot, Vec2 from, Vec2 velocity, double carries)
{
    public Ship By { get; } = by;

    /// <summary>The ship it was aimed at. It hits whatever is in the way.</summary>
    public Ship At { get; } = at;
    public Shot Shot { get; } = shot;
    public Vec2 Velocity { get; } = velocity;
    public Vec2 Position { get; private set; } = from;
    public double Flown { get; private set; }

    /// <summary>Metres it flies before dropping into the sea.</summary>
    public double Carries { get; } = carries;

    internal void Fly(double seconds)
    {
        Position += Velocity * seconds;
        Flown += Velocity.Length * seconds;
    }
}

/// <summary>What a ship's guns achieved in a fight, for explaining how it went.</summary>
public sealed class Tally
{
    public int Broadsides { get; internal set; }
    public Dictionary<Shot, int> Fired { get; } = Enum.GetValues<Shot>().ToDictionary(s => s, _ => 0);
    public int Hits { get; internal set; }
    public int RakingHits { get; internal set; }
    public int CloseHits { get; internal set; }

    /// <summary>Damage done to others. Hull and sails are shares of the target's own total.</summary>
    public double Hull { get; internal set; }
    public double HullByRaking { get; internal set; }
    public double Sails { get; internal set; }
    public double Crew { get; internal set; }
    public double CrewByRaking { get; internal set; }
    public int Guns { get; internal set; }

    public int Balls => Fired.Values.Sum();
    public double Accuracy => Balls == 0 ? 0 : (double)Hits / Balls;
}

internal sealed class Gunnery
{
    private readonly List<Ball> balls = [];

    public IReadOnlyList<Ball> Balls => balls;

    /// <summary>The side of a ship that faces another.</summary>
    public static Side Facing(Ship by, Ship at) => Angles.Wrap180((at.Position - by.Position).Bearing - by.Heading) < 0 ? Side.Port : Side.Starboard;

    private static double Beam(Ship by, Side side) => by.Heading + (side == Side.Port ? -90 : 90);

    /// <summary>Where a point on the target will be when a ball gets there, if she holds her course.</summary>
    public static Vec2 Lead(Vec2 from, Ship at, double along, GunneryTuning tuning)
    {
        var part = at.Position + Vec2.FromBearing(at.Heading, along * at.Class.Length);
        var aim = part;
        for (var i = 0; i < 2; i++) aim = part + Vec2.FromBearing(at.Heading, at.Speed * (aim - from).Length / tuning.BallSpeed);
        return aim;
    }

    /// <summary>True when a broadside fired now would go towards some part of the target.</summary>
    public static bool Bears(Ship by, Ship at, GunneryTuning tuning)
    {
        var beam = Beam(by, Facing(by, at));
        foreach (var along in (ReadOnlySpan<double>)[0, -0.4, 0.4])
            if (Angles.Between((Lead(by.Position, at, along, tuning) - by.Position).Bearing, beam) <= tuning.AimHelp + 1) return true;
        return false;
    }

    /// <summary>Fires whatever is loaded out of the side that faces the target, lined up or not.</summary>
    /// <returns>False when nothing is loaded.</returns>
    public bool Fire(Ship by, Ship at, GunneryTuning tuning, SimRandom random, List<WorldEvent> events)
    {
        if (by.Fate != Fate.Afloat || at.Fate == Fate.Sunk || by.Broadside == 0) return false;
        var side = Facing(by, at);
        var beam = Beam(by, side);
        var data = tuning.Shots[by.Shot];
        var spread = (tuning.Spread + tuning.SpreadWhenTurning * Math.Abs(by.TurnSpeed)) * by.Unsteadiness;
        var balls = by.Broadside;
        for (var gun = 0; gun < balls; gun++)
        {
            var from = by.Position + Vec2.FromBearing(by.Heading, ((gun + 0.5) / balls - 0.5) * by.Class.Length * 0.6);
            var swing = Math.Clamp(Angles.Wrap180((Lead(from, at, 0, tuning) - from).Bearing - beam), -tuning.AimHelp, tuning.AimHelp);
            // Two rolls added together make small errors more common than large ones.
            var error = (random.Range(-1, 1) + random.Range(-1, 1)) * spread * 1.2;
            this.balls.Add(new Ball(by, at, by.Shot, from, Vec2.FromBearing(beam + swing + error, tuning.BallSpeed * random.Range(0.94, 1.06)), data.Range * random.Range(0.95, 1.05)));
        }

        by.Tally.Broadsides++;
        by.Tally.Fired[by.Shot] += balls;
        by.Emptied();
        events.Add(new WorldEvent.BroadsideFired(by, side, by.Shot));
        return true;
    }

    public void Step(IReadOnlyList<Ship> ships, GunneryTuning tuning, SimRandom random, List<WorldEvent> events, double seconds)
    {
        for (var i = balls.Count - 1; i >= 0; i--)
        {
            var ball = balls[i];
            ball.Fly(seconds);
            var struck = ships.FirstOrDefault(s => s != ball.By && s.Fate != Fate.Sunk && s.Covers(ball.Position));
            if (struck is null && ball.Flown < ball.Carries) continue;

            balls.RemoveAt(i);
            if (struck is null) events.Add(new WorldEvent.BallSplashed(ball));
            else events.Add(new WorldEvent.BallHit(ball, struck, struck.Take(ball, tuning, random)));
        }
    }
}
