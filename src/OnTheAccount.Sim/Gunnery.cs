namespace OnTheAccount.Sim;

public enum Shot { Round, Chain, Grape }

public enum Side { Port, Starboard }

/// <summary>What one ball of a kind of shot does when it hits.</summary>
public sealed record ShotData
{
    /// <summary>Metres a ball carries.</summary>
    [Limits(20, 1000)] public required double Range { get; init; }
    [Limits(1, 60)] public required double ReloadSeconds { get; init; }
    [Limits(0, 100)] public required double Hull { get; init; }
    [Limits(0, 100)] public required double Sails { get; init; }
    [Limits(0, 50)] public required double Crew { get; init; }

    /// <summary>Chance to knock out a gun on the side that was hit.</summary>
    [Limits(0, 1)] public required double GunChance { get; init; }
}

public sealed record GunneryTuning
{
    public required Dictionary<Shot, ShotData> Shots { get; init; }

    /// <summary>Metres per second.</summary>
    [Limits(50, 1000)] public required double BallSpeed { get; init; }

    /// <summary>Guns reach this many degrees either side of straight out from the hull.</summary>
    [Limits(5, 80)] public required double Arc { get; init; }

    /// <summary>Usual error in degrees when the ship holds steady.</summary>
    [Limits(0, 30)] public required double Spread { get; init; }

    /// <summary>Extra error for each degree per second the firing ship is turning.</summary>
    [Limits(0, 2)] public required double SpreadWhenTurning { get; init; }

    /// <summary>Full close-range bonus inside the first distance, falling to none at the second.</summary>
    [Limits(0, 500)] public required double CloseRange { get; init; }
    [Limits(1, 1000)] public required double OrdinaryRange { get; init; }
    [Limits(1, 5)] public required double CloseBonus { get; init; }

    /// <summary>Force left in a ball at the end of its range.</summary>
    [Limits(0.1, 1)] public required double SpentForce { get; init; }

    /// <summary>A ball that arrives within this many degrees of the keel line rakes the ship.</summary>
    [Limits(1, 80)] public required double RakeAngle { get; init; }
    [Limits(1, 5)] public required double RakeBonus { get; init; }

    /// <summary>Men needed for each gun to reload at full speed.</summary>
    [Limits(0.5, 20)] public required double MenPerGun { get; init; }

    /// <summary>Slowest reloading gets, as a share of full speed, with hardly anyone left.</summary>
    [Limits(0.05, 1)] public required double SlowestReload { get; init; }

    /// <summary>Speed and turning left with no sails.</summary>
    [Limits(0.05, 1)] public required double SpeedWithoutSails { get; init; }

    /// <summary>Below this share of hull a ship starts to slow.</summary>
    [Limits(0, 1)] public required double FloodingBelow { get; init; }

    /// <summary>Share of sail damage taken under reduced sail.</summary>
    [Limits(0.1, 1)] public required double ReducedSailDamage { get; init; }

    /// <summary>The crew patches torn sails back up to this share, and gains this much a second.</summary>
    [Limits(0, 1)] public required double RepairSailsTo { get; init; }
    [Limits(0, 1)] public required double RepairSailsPerSecond { get; init; }

    /// <summary>Any crew gives up once this share of it is left.</summary>
    [Limits(0, 1)] public required double CrewBreaks { get; init; }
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

    public static bool Bears(Ship by, Ship at, Side side, GunneryTuning tuning)
    {
        // Any part of her will do. Up close, her middle can be out of reach while her bow fills the gunports.
        foreach (var along in (ReadOnlySpan<double>)[0, -0.4, 0.4])
        {
            var part = at.Position + Vec2.FromBearing(at.Heading, along * at.Class.Length);
            var off = Angles.Wrap180((part - by.Position).Bearing - by.Heading);
            if (Math.Abs(off - (side == Side.Port ? -90 : 90)) <= tuning.Arc) return true;
        }

        return false;
    }

    /// <summary>Fires the loaded side that faces the target.</summary>
    /// <returns>False when nothing is loaded, or no gun points at the target.</returns>
    public bool Fire(Ship by, Ship at, GunneryTuning tuning, SimRandom random, List<WorldEvent> events)
    {
        if (by.Fate != Fate.Afloat || at.Fate != Fate.Afloat) return false;
        foreach (var side in (ReadOnlySpan<Side>)[Side.Port, Side.Starboard])
        {
            var battery = by.Battery(side);
            if (!battery.Ready || battery.Guns == 0 || !Bears(by, at, side, tuning)) continue;

            var shot = battery.Loaded;
            var data = tuning.Shots[shot];
            var spread = (tuning.Spread + tuning.SpreadWhenTurning * Math.Abs(by.TurnSpeed)) * by.Unsteadiness;
            for (var gun = 0; gun < battery.Guns; gun++)
            {
                var along = (gun + 0.5) / battery.Guns - 0.5;
                var from = by.Position + Vec2.FromBearing(by.Heading, along * by.Class.Length * 0.6);

                // Aim where the target will be, if it holds its course.
                var aim = at.Position;
                for (var i = 0; i < 2; i++)
                    aim = at.Position + Vec2.FromBearing(at.Heading, at.Speed * (aim - from).Length / tuning.BallSpeed);
                // Two rolls added together make small errors more common than large ones.
                var error = (random.Range(-1, 1) + random.Range(-1, 1)) * spread * 1.2;
                var pace = tuning.BallSpeed * random.Range(0.94, 1.06);
                balls.Add(new Ball(by, at, shot, from, Vec2.FromBearing((aim - from).Bearing + error, pace), data.Range * random.Range(0.95, 1.05)));
            }

            by.Tally.Broadsides++;
            by.Tally.Fired[shot] += battery.Guns;
            battery.Empty(by.NextShot);
            events.Add(new WorldEvent.BroadsideFired(by, side, shot));
            return true;
        }

        return false;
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
