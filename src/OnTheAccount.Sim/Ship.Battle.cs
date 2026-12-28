namespace OnTheAccount.Sim;

public enum Fate { Afloat, Struck, Sunk }

/// <summary>The guns on one side of a ship.</summary>
public sealed class Battery
{
    internal Battery(int guns) => (Guns, FullGuns) = (guns, guns);

    /// <summary>Guns still working.</summary>
    public int Guns { get; internal set; }
    public int FullGuns { get; }

    /// <summary>What is in the guns, or going into them.</summary>
    public Shot Loaded { get; private set; }

    /// <summary>0 is just fired and 1 is ready.</summary>
    public double Load { get; private set; } = 1;
    public bool Ready => Load >= 1;

    internal void Empty(Shot next) => (Load, Loaded) = (0, next);

    /// <summary>Changing shot while loading is free. A side that is ready must be fired first.</summary>
    internal void Reload(Shot next, GunneryTuning tuning, double hands, double seconds)
    {
        if (Ready) return;
        Loaded = next;
        Load = Math.Min(1, Load + seconds * hands / tuning.Shots[next].ReloadSeconds);
    }

    internal void Prepare(Shot shot) => (Load, Loaded) = (1, shot);
}

/// <summary>The fighting side of a ship: its condition, its guns and what damage does to it.</summary>
public sealed partial class Ship
{
    private readonly Battery[] batteries = [new(shipClass.Guns / 2), new(shipClass.Guns / 2)];

    /// <summary>1 is sound and 0 is sinking.</summary>
    public double Hull { get; private set; } = 1;

    /// <summary>Share of the sails and rigging left.</summary>
    public double Sails { get; private set; } = 1;
    public double Crew { get; private set; } = shipClass.Crew;
    public double CrewShare => Crew / Class.Crew;
    public Fate Fate { get; internal set; }

    /// <summary>Multiplies aiming errors. 1 is a practised crew.</summary>
    public double Unsteadiness { get; internal set; } = 1;

    /// <summary>What goes into the guns at the next reload.</summary>
    public Shot NextShot { get; internal set; }
    public Tally Tally { get; } = new();

    public Battery Battery(Side side) => batteries[(int)side];
    public int Guns => batteries[0].Guns + batteries[1].Guns;

    /// <summary>Share of full reloading speed, given the men left to serve the guns.</summary>
    public double Hands(GunneryTuning tuning) =>
        Math.Clamp(Crew / (Class.Guns * tuning.MenPerGun), tuning.SlowestReload, 1);

    /// <summary>Rough fighting power, for a captain weighing up the odds.</summary>
    public double Strength(GunneryTuning tuning) => Guns * Hands(tuning) * Class.Hull * Hull * (0.5 + 0.5 * Sails);

    /// <summary>True when a point is within the hull, seen from above.</summary>
    public bool Covers(Vec2 point)
    {
        var off = point - Position;
        var (forward, right) = (Vec2.FromBearing(Heading), Vec2.FromBearing(Heading + 90));
        return Math.Abs(off.X * forward.X + off.Z * forward.Z) <= Class.Length * 0.5
            && Math.Abs(off.X * right.X + off.Z * right.Z) <= Class.Length * 0.15;
    }

    internal void Reload(GunneryTuning tuning, double seconds)
    {
        if (Fate != Fate.Afloat) return;
        foreach (var battery in batteries) battery.Reload(NextShot, tuning, Hands(tuning), seconds);
        if (Sails < tuning.RepairSailsTo) Sails += tuning.RepairSailsPerSecond * Hands(tuning) * seconds;
    }

    /// <summary>Starts a ship already moving, as it would be when first seen.</summary>
    internal void UnderWay(double windFrom, double windStrength) =>
        Speed = Class.Speed * Class.WindShare(Angles.Between(Heading, windFrom)) * windStrength;

    internal void Prepare(Shot shot)
    {
        NextShot = shot;
        foreach (var battery in batteries) battery.Prepare(shot);
    }

    /// <summary>Takes a hit.</summary>
    /// <returns>True when it raked the ship from end to end.</returns>
    internal bool Take(Ball ball, GunneryTuning tuning, SimRandom random)
    {
        var data = tuning.Shots[ball.Shot];
        var came = Angles.Between(ball.Velocity.Bearing, Heading);
        var raking = Math.Min(came, 180 - came) <= tuning.RakeAngle;
        var near = 1 - Math.Clamp((ball.Flown - tuning.CloseRange) / (tuning.OrdinaryRange - tuning.CloseRange), 0, 1);
        var tired = Math.Clamp((ball.Flown - tuning.OrdinaryRange) / Math.Max(1, ball.Carries - tuning.OrdinaryRange), 0, 1);
        var force = (1 - (1 - tuning.SpentForce) * tired) * (1 + (tuning.CloseBonus - 1) * near) * (raking ? tuning.RakeBonus : 1) * random.Range(0.8, 1.2);

        var tally = ball.By.Tally;
        tally.Hits++;
        if (raking) tally.RakingHits++;
        if (near > 0.5) tally.CloseHits++;
        if (Fate != Fate.Afloat) return raking;

        var hull = Math.Min(Hull, data.Hull * force / Class.Hull);
        // The more is already gone, the less there is to hit.
        var sails = Math.Min(Sails, data.Sails * force * (0.1 + 0.9 * Sails) * (Sail == Sail.Reduced ? tuning.ReducedSailDamage : 1) / Class.Rigging);
        var crew = Math.Min(Crew, data.Crew * force);
        Hull -= hull;
        Sails -= sails;
        Crew -= crew;

        tally.Hull += hull;
        tally.Sails += sails;
        tally.Crew += crew;
        if (raking) (tally.HullByRaking, tally.CrewByRaking) = (tally.HullByRaking + hull, tally.CrewByRaking + crew);

        var side = Battery(Angles.Wrap180(ball.Velocity.Bearing + 180 - Heading) < 0 ? Side.Port : Side.Starboard);
        if (side.Guns > 0 && random.Chance(data.GunChance * force))
        {
            side.Guns--;
            tally.Guns++;
        }

        return raking;
    }

    /// <summary>Share of ordinary speed and turning left after damage.</summary>
    private double Handling(GunneryTuning tuning) =>
        (tuning.SpeedWithoutSails + (1 - tuning.SpeedWithoutSails) * Sails)
        * (Hull >= tuning.FloodingBelow ? 1 : 0.5 + 0.5 * Hull / tuning.FloodingBelow);

    private void Glance(Vec2 towards, double along, double seconds)
    {
        var side = Angles.Wrap180(towards.Bearing - Heading) < 0 ? 1 : -1;
        Heading = Angles.Wrap360(Heading + side * Math.Max(0, along) * 60 * seconds);
    }

    /// <summary>Slides two ships apart when their hulls touch, and takes the way off both.</summary>
    internal static void Fend(Ship a, Ship b, double seconds)
    {
        if ((a.Position - b.Position).Length > (a.Class.Length + b.Class.Length) / 2) return;
        foreach (var i in (ReadOnlySpan<double>)[-0.33, 0, 0.33])
            foreach (var j in (ReadOnlySpan<double>)[-0.33, 0, 0.33])
            {
                var apart = a.Position + Vec2.FromBearing(a.Heading, i * a.Class.Length) - b.Position - Vec2.FromBearing(b.Heading, j * b.Class.Length);
                if (apart.Length >= (a.Class.Length + b.Class.Length) * 0.16) continue;
                var push = Vec2.FromBearing(apart.Bearing, 9 * seconds);
                a.Position += push;
                b.Position -= push;
                var slow = Math.Exp(-seconds * 0.5);
                (a.Speed, b.Speed) = (a.Speed * slow, b.Speed * slow);

                // A bow that touches is pushed aside, so ships slide along each other instead of sticking.
                a.Glance(apart * -1, i, seconds);
                b.Glance(apart, j, seconds);
                return;
            }
    }
}
