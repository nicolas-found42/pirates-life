namespace OnTheAccount.Sim;

public enum Fate { Afloat, Struck, Sunk }

/// <summary>The fighting side of a ship: its condition, its guns and what damage does to it.</summary>
public sealed partial class Ship
{
    /// <summary>1 is sound and 0 is sinking.</summary>
    public double Hull { get; private set; } = 1;

    /// <summary>Share of the sails and rigging left.</summary>
    public double Sails { get; private set; } = 1;
    public double Crew { get; private set; } = shipClass.Crew;
    public double CrewShare => Crew / Class.Crew;
    public Fate Fate { get; internal set; }

    /// <summary>With her sails gone a ship can only creep.</summary>
    public bool Dismasted => Sails <= 0;

    /// <summary>Multiplies aiming errors. 1 is a practised crew.</summary>
    public double Unsteadiness { get; internal set; } = 1;

    /// <summary>Guns still working, on both sides together.</summary>
    public int Guns { get; private set; } = shipClass.Guns;

    /// <summary>
    /// Guns loaded so far. One crew serves both sides, so a broadside from either side empties them all,
    /// and half of what is loaded goes out of the side that fires.
    /// </summary>
    public double Loaded { get; private set; } = shipClass.Guns;
    public bool Ready => Guns > 0 && Loaded >= Guns;

    /// <summary>Balls that would fly if she fired now.</summary>
    public int Broadside => ((int)Loaded + 1) / 2;

    /// <summary>The shot in use. Changing it takes no time, even with the guns loaded.</summary>
    public Shot Shot { get; internal set; }
    public Tally Tally { get; } = new();

    /// <summary>Share of full loading speed, given the men left over from sailing her.</summary>
    public double Hands(GunneryTuning tuning) => Guns == 0 ? 1
        : Math.Clamp((Crew - Class.MinCrew) / (Guns * tuning.MenPerGun), tuning.SlowestReload, 1);

    /// <summary>Rough fighting power, for a captain weighing up the odds.</summary>
    public double Strength(GunneryTuning tuning) => (Guns * Hands(tuning) + Crew * 0.1) * Class.Hull * Hull * (0.4 + 0.6 * Sails);

    /// <summary>The speed she could make with a fair wind, in the state she is in.</summary>
    public double Pace(GunneryTuning tuning) => Class.Speed * Drive(tuning);

    /// <summary>True when a point is within the hull, seen from above.</summary>
    public bool Covers(Vec2 point)
    {
        var off = point - Position;
        var (forward, right) = (Vec2.FromBearing(Heading), Vec2.FromBearing(Heading + 90));
        return Math.Abs(off.X * forward.X + off.Z * forward.Z) <= Class.Length * 0.5
            && Math.Abs(off.X * right.X + off.Z * right.Z) <= Class.Length * 0.15;
    }

    /// <summary>Guns are loaded one after another.</summary>
    internal void Reload(GunneryTuning tuning, double seconds)
    {
        if (Fate == Fate.Afloat && !ChangingSail) Loaded = Math.Min(Guns, Loaded + seconds * Hands(tuning) / tuning.SecondsPerGun);
    }

    internal void Emptied() => Loaded = 0;

    /// <summary>Starts a ship already moving, as it would be when first seen.</summary>
    internal void UnderWay(double windFrom, double windStrength) =>
        Speed = Class.Speed * Class.WindShare(Angles.Between(Heading, windFrom)) * windStrength;

    internal void Prepare(Shot shot) => (Shot, Loaded) = (shot, Guns);

    /// <summary>Takes a hit. Each ball harms one thing: the hull, the sails, a gun or some of the crew.</summary>
    /// <returns>True when it raked the ship from end to end.</returns>
    internal bool Take(Ball ball, GunneryTuning tuning, SimRandom random)
    {
        var data = tuning.Shots[ball.Shot];
        var came = Angles.Between(ball.Velocity.Bearing, Heading);
        var raking = Math.Min(came, 180 - came) <= tuning.RakeAngle;
        var near = 1 - Math.Clamp((ball.Flown - tuning.CloseRange) / (tuning.OrdinaryRange - tuning.CloseRange), 0, 1);
        var force = (1 + (tuning.CloseBonus - 1) * near) * (raking ? tuning.RakeBonus : 1) * random.Range(0.8, 1.2);

        var tally = ball.By.Tally;
        tally.Hits++;
        if (raking) tally.RakingHits++;
        if (near > 0.5) tally.CloseHits++;
        if (Fate == Fate.Sunk) return raking;

        var roll = random.Range(0, data.Hull + data.Sails + data.Guns + data.Crew);
        if ((roll -= data.Sails) < 0)
        {
            var lost = Math.Min(Sails, force * (tuning.ReducedSailDamage + (1 - tuning.ReducedSailDamage) * SailSet) / Class.Rigging);
            Sails = Sails - lost < 1e-9 ? 0 : Sails - lost;
            tally.Sails += lost;
        }
        else if ((roll -= data.Crew) < 0)
        {
            // Somebody is always left to haul down the colours.
            var lost = Math.Min(Crew - 1, Math.Max(1, Math.Round(data.MenPerHit * force)));
            Crew -= lost;
            tally.Crew += lost;
            if (raking) tally.CrewByRaking += lost;
        }
        else if ((roll -= data.Guns) < 0 && Guns > 0)
        {
            Guns--;
            Loaded = Math.Min(Loaded, Guns);
            tally.Guns++;
        }
        else
        {
            var lost = Math.Min(Hull, force / Class.Hull);
            Hull -= lost;
            tally.Hull += lost;
            if (raking) tally.HullByRaking += lost;
        }

        return raking;
    }

    /// <summary>Share of ordinary speed left after damage and losses.</summary>
    private double Drive(GunneryTuning tuning) => Math.Max(Sails, tuning.JuryRig) * Math.Clamp(Crew / Class.MinCrew, 0.3, 1)
        * (Hull >= tuning.FloodingBelow ? 1 : 0.5 + 0.5 * Hull / tuning.FloodingBelow);

    private void Glance(Vec2 towards, double along, double seconds)
    {
        var side = Angles.Wrap180(towards.Bearing - Heading) < 0 ? 1 : -1;
        Heading = Angles.Wrap360(Heading + side * Math.Max(0, along) * 60 * seconds);
    }

    /// <summary>Slides two ships apart when their hulls touch, and takes the way off both.</summary>
    /// <returns>True when they touched.</returns>
    internal static bool Fend(Ship a, Ship b, double seconds)
    {
        if ((a.Position - b.Position).Length > (a.Class.Length + b.Class.Length) / 2) return false;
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
                return true;
            }

        return false;
    }
}
