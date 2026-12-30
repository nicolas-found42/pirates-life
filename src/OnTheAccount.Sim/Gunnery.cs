namespace OnTheAccount.Sim;

public enum Shot { Round, Chain, Grape }

public enum Side { Port, Starboard }

/// <summary>One kind of shot. Each ball that hits harms one thing at most, and the last five numbers are the relative chances of which.</summary>
public sealed record ShotData
{
    /// <summary>Metres a ball carries.</summary>
    [Limits(20, 1000)] public required double Range { get; init; }

    /// <summary>Metres per second.</summary>
    [Limits(10, 1000)] public required double Speed { get; init; }
    [Limits(0, 100)] public required double Nothing { get; init; }
    [Limits(0, 100)] public required double Hull { get; init; }
    [Limits(0, 100)] public required double Sails { get; init; }
    [Limits(0, 100)] public required double Guns { get; init; }
    [Limits(0, 100)] public required double Crew { get; init; }
}

public sealed record GunneryTuning
{
    public required Dictionary<Shot, ShotData> Shots { get; init; }

    /// <summary>Seconds to load every gun with enough men. More guns need more men, not more time.</summary>
    [Limits(0.5, 60)] public required double SecondsToLoad { get; init; }

    /// <summary>Men needed for each gun to load at full speed.</summary>
    [Limits(0.5, 20)] public required double MenPerGun { get; init; }

    /// <summary>
    /// The crew points a gun straight at where the target will be, as long as that is within this many degrees
    /// of straight out from the side. Otherwise it fires straight out. The rest of the aiming is done with the helm.
    /// </summary>
    [Limits(0, 80)] public required double AimHelp { get; init; }

    /// <summary>Largest error of an aimed ball, in degrees.</summary>
    [Limits(0, 30)] public required double Spread { get; init; }

    /// <summary>
    /// Largest error of a ball that was not aimed, in degrees, for the poorest crew. Morale divides it, and a
    /// broken hull makes it worse.
    /// </summary>
    [Limits(0, 90)] public required double UnaimedSpread { get; init; }

    /// <summary>Guns can't be pointed at anything closer than this. The balls pass over.</summary>
    [Limits(0, 200)] public required double LeastRange { get; init; }

    /// <summary>Largest error in how long a ball stays up, in seconds.</summary>
    [Limits(0, 5)] public required double FlightError { get; init; }

    /// <summary>A ball can only hit in its last seconds, as it comes down, and the lower it is the likelier.</summary>
    [Limits(0, 10)] public required double ComingDown { get; init; }

    /// <summary>Chance that an enemy ball does anything when it reaches the player. The rest are spent. 1 is even.</summary>
    [Limits(0, 1)] public required double EnemyLuck { get; init; }

    /// <summary>A ball that finds the crew kills one man, and at most this many more plus a share of those aboard.</summary>
    [Limits(0, 50)] public required double MenPerHit { get; init; }
    [Limits(0, 1)] public required double CrewPerHit { get; init; }

    /// <summary>Full close-range bonus inside the first distance, falling to none at the second. 1 is no bonus.</summary>
    [Limits(0, 500)] public required double CloseRange { get; init; }
    [Limits(1, 1000)] public required double OrdinaryRange { get; init; }
    [Limits(1, 5)] public required double CloseBonus { get; init; }

    /// <summary>A ball that arrives within this many degrees of the keel line rakes the ship.</summary>
    [Limits(1, 80)] public required double RakeAngle { get; init; }
    [Limits(1, 5)] public required double RakeBonus { get; init; }

    /// <summary>Share of speed gone when every sail is, and just before the hull is.</summary>
    [Limits(0, 1)] public required double SpeedLostWithSails { get; init; }
    [Limits(0, 1)] public required double SpeedLostWithHull { get; init; }

    /// <summary>Share of sail damage taken under reduced sail.</summary>
    [Limits(0.1, 1)] public required double ReducedSailDamage { get; init; }

    /// <summary>
    /// A crew outnumbered more than this many times, counting men by their morale, may give up as soon as the
    /// ships touch. At twice this it does half the time.
    /// </summary>
    [Limits(1, 50)] public required double YieldWhenOutnumbered { get; init; }
}

/// <summary>One shot in the air.</summary>
public sealed class Ball(Ship by, Ship at, Shot shot, Vec2 from, Vec2 velocity, double carries)
{
    public Ship By { get; } = by;
    internal double Powder { get; } = by.Effects.Powder;
    internal double AccuracyAgainstFlagship { get; init; } = 1;

    /// <summary>The ship it was aimed at. It hits whatever is in the way.</summary>
    public Ship At { get; } = at;
    public Shot Shot { get; } = shot;
    public Vec2 Velocity { get; } = velocity;
    public Vec2 Position { get; private set; } = from;
    public double Flown { get; private set; }

    /// <summary>Metres it flies before dropping into the sea.</summary>
    public double Carries { get; } = carries;

    /// <summary>Seconds until it drops into the sea.</summary>
    public double Left => (Carries - Flown) / Velocity.Length;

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
    private sealed class Broadside(Ship by, Ship at, Side side, Shot shot, int guns, double accuracy)
    {
        public readonly Ship By = by;
        public readonly Ship At = at;
        public readonly Side Side = side;
        public readonly Shot Shot = shot;
        public readonly int Guns = guns;
        public readonly double Accuracy = accuracy;
        public int Fired;
        public double UntilNext = CannonInterval;
    }

    private const double CannonInterval = 2 * World.TickSeconds;
    private readonly List<Ball> balls = [];
    private readonly List<Broadside> broadsides = [];

    public IReadOnlyList<Ball> Balls => balls;

    public bool IsFiring(Ship ship)
    {
        foreach (var broadside in broadsides)
            if (broadside.By == ship) return true;
        return false;
    }

    public void Clear()
    {
        balls.Clear();
        broadsides.Clear();
    }

    /// <summary>The side of a ship that faces another.</summary>
    public static Side Facing(Ship by, Ship at) => Angles.Wrap180((at.Position - by.Position).Bearing - by.Heading) < 0 ? Side.Port : Side.Starboard;

    private static double Beam(Ship by, Side side) => by.Heading + (side == Side.Port ? -90 : 90);

    /// <summary>Where a point on the target will be when a ball gets there, if she holds her course.</summary>
    public static Vec2 Lead(Vec2 from, Ship at, double along, double ballSpeed)
    {
        var part = at.Position + Vec2.FromBearing(at.Heading, along * at.Class.Length);
        var aim = part;
        for (var i = 0; i < 4; i++) aim = part + Vec2.FromBearing(at.Heading, at.Speed * (aim - from).Length / ballSpeed);
        return aim;
    }

    /// <summary>True when a broadside fired now would go towards some part of the target.</summary>
    public static bool Bears(Ship by, Ship at, GunneryTuning tuning)
    {
        if (by.Battery is { } site) return site.Covers(at.Position);
        var beam = Beam(by, Facing(by, at));
        foreach (var along in (ReadOnlySpan<double>)[0, -0.4, 0.4])
            if (Angles.Between((Lead(by.Position, at, along, tuning.Shots[by.Shot].Speed) - by.Position).Bearing, beam) <= tuning.AimHelp * by.Effects.Aiming + 1) return true;
        return false;
    }

    /// <summary>Starts firing the loaded guns on one side. The rest follow the opening cannon.</summary>
    public bool Fire(Ship by, Ship at, GunneryTuning tuning, SimRandom random, List<WorldEvent> events, double accuracyAgainstFlagship = 1)
    {
        if (by.Fate != Fate.Afloat || at.Fate == Fate.Sunk || by.Broadside == 0 || IsFiring(by)) return false;
        if (by.Battery is { } fort && !fort.Covers(at.Position)) return false;
        var side = by.IsBattery ? Side.Port : Facing(by, at);
        var broadside = new Broadside(by, at, side, by.Shot, by.Broadside, accuracyAgainstFlagship);
        by.Tally.Broadsides++;
        by.Emptied();
        events.Add(new WorldEvent.BroadsideFired(by, side, broadside.Shot));
        Discharge(broadside, tuning, random, events);
        if (broadside.Fired < broadside.Guns) broadsides.Add(broadside);
        return true;
    }

    private void Discharge(Broadside broadside, GunneryTuning tuning, SimRandom random, List<WorldEvent> events)
    {
        var by = broadside.By;
        var at = broadside.At;
        var shot = broadside.Shot;
        var beam = Beam(by, broadside.Side);
        var data = tuning.Shots[shot];
        var range = by.ShotRange(tuning, shot);
        var station = ((broadside.Fired + 0.5) / broadside.Guns - 0.5) * by.Class.Length * 0.67;
        var from = by.Position + Vec2.FromBearing(by.Heading, station);
        var to = Lead(from, at, 0, data.Speed) - from;
        var traverse = tuning.AimHelp * by.Effects.Aiming;
        if (!by.IsBattery && Angles.Between(to.Bearing, beam) > traverse)
        {
            // A ship can bear on the bow or stern even when the centre is out of traverse.
            foreach (var along in (ReadOnlySpan<double>)[-0.4, 0.4])
            {
                var end = Lead(from, at, along, data.Speed) - from;
                if (Angles.Between(end.Bearing, beam) > traverse) continue;
                to = end;
                break;
            }
        }
        var aimed = by.IsBattery || Angles.Between(to.Bearing, beam) <= traverse && random.Range(0, 1) < by.AimedShare;
        var error = random.Range(-1, 1) * (aimed ? tuning.Spread : tuning.UnaimedSpread / (by.Morale * (0.5 + by.Hull))) / by.Effects.Aiming;
        var carries = Math.Clamp(to.Length, Math.Min(tuning.LeastRange, range), range) + random.Range(-1, 1) * tuning.FlightError * data.Speed;
        balls.Add(new Ball(by, at, shot, from, Vec2.FromBearing((aimed ? to.Bearing : beam) + error, data.Speed), carries)
        {
            AccuracyAgainstFlagship = broadside.Accuracy,
        });
        broadside.Fired++;
        by.Tally.Fired[shot]++;
        events.Add(new WorldEvent.CannonDischarged(by, broadside.Side, shot, from));
    }

    private void FireRemaining(IReadOnlyList<Ship> ships, GunneryTuning tuning, SimRandom random, List<WorldEvent> events, double seconds, Chart? chart)
    {
        for (var i = 0; i < broadsides.Count;)
        {
            var broadside = broadsides[i];
            // Losing the firing ship, the target, or the remaining guns ends the ripple.
            var by = broadside.By;
            var at = broadside.At;
            var available = Math.Min(broadside.Guns, by.Guns == 0 ? 0 : Math.Max(1, by.Guns / 2));
            if (broadside.Fired >= available || by.Fate != Fate.Afloat || by.Hull <= 1e-9 || at.Fate == Fate.Sunk
                || !ships.Contains(by) || !ships.Contains(at)
                || by.Battery is { } battery && (!battery.Covers(at.Position) || !battery.HasLine(chart, at.Position)))
            {
                broadsides.RemoveAt(i);
                continue;
            }

            broadside.UntilNext -= seconds;
            while (broadside.UntilNext <= 1e-9 && broadside.Fired < available)
            {
                Discharge(broadside, tuning, random, events);
                broadside.UntilNext += CannonInterval;
            }

            if (broadside.Fired >= available) broadsides.RemoveAt(i);
            else i++;
        }
    }

    public void Step(IReadOnlyList<Ship> ships, GunneryTuning tuning, SimRandom random, List<WorldEvent> events, double seconds, Chart? chart)
    {
        FireRemaining(ships, tuning, random, events, seconds, chart);
        for (var i = balls.Count - 1; i >= 0; i--)
        {
            var ball = balls[i];
            ball.Fly(seconds);
            if ((ball.By.Battery ?? ball.At.Battery) is { } fort && chart?.FromShore(ball.Position) < 0
                && (ball.Position - fort.Position).Length > BatteryPlan.WallDepth)
            {
                balls.RemoveAt(i);
                events.Add(new WorldEvent.BallSplashed(ball));
                continue;
            }
            Ship? struck = null;
            if (ball.Left <= tuning.ComingDown)
            {
                for (var j = 0; j < ships.Count; j++)
                {
                    var ship = ships[j];
                    if (ship == ball.By || ship.Fate == Fate.Sunk || (ship.IsBattery && ship != ball.At) || !ship.Covers(ball.Position)) continue;
                    struck = ship;
                    break;
                }
            }
            if (struck is not null)
            {
                if (random.Range(0, 1) >= 2 * seconds / Math.Max(1e-6, ball.Left)) struck = null;
                else if (struck == ships[0] && random.Range(0, 1) >= Math.Min(1, tuning.EnemyLuck * ball.AccuracyAgainstFlagship))
                {
                    // Luck is tried once. A ball that fails is spent, and doesn't get another go further on.
                    balls.RemoveAt(i);
                    events.Add(new WorldEvent.BallSplashed(ball));
                    continue;
                }
            }

            if (struck is null && ball.Flown < ball.Carries) continue;

            balls.RemoveAt(i);
            if (struck is null) events.Add(new WorldEvent.BallSplashed(ball));
            else
            {
                var before = struck.Crew;
                var hull = struck.Hull;
                var gunsBefore = struck.Guns;
                var raking = struck.Take(ball, tuning, random);
                events.Add(new WorldEvent.BallHit(ball, struck, raking, before - struck.Crew, hull - struck.Hull, gunsBefore - struck.Guns));
            }
        }
    }
}
