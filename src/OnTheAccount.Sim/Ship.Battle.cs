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
    private int Stations => Effects.Berths > 0 ? Effects.Berths : Class.Crew;
    public double FightingCrew => Math.Min(Crew, Stations);
    public double CrewShare => FightingCrew / Stations;

    public bool CanLoad(Shot shot) => shot switch
    {
        Shot.Round => true,
        Shot.Grape => Effects.GrapeShot,
        Shot.Chain => Effects.ChainShot,
        _ => false,
    };

    public double OpeningRange(EngagementTuning tuning) => tuning.FireRange * Effects.Range;

    public double AimArc(GunneryTuning tuning) => Math.Max(2, tuning.AimHelp * Effects.Aiming + tuning.Spread * 0.5 / Effects.Aiming);

    public double ShotRange(GunneryTuning tuning, Shot shot) => Battery?.Range ?? tuning.Shots[shot].Range * Effects.Range;

    public Fate Fate { get; internal set; }

    /// <summary>All her sails are gone, and most of her speed with them.</summary>
    public bool Dismasted => Sails <= 0;

    /// <summary>1 is a poor crew and 4 a good one. It steadies the guns and decides who gives up when boarded.</summary>
    public double Morale { get; internal set; } = 4;

    /// <summary>Share of balls that are aimed. The rest go straight out from the side, only roughly.</summary>
    public double AimedShare { get; internal set; } = 1;

    /// <summary>Guns still working, on both sides together.</summary>
    public int Guns { get; private set; } = shipClass.Guns;

    /// <summary>How far through loading she is, from 0 to 1.</summary>
    private double loading = 1;

    /// <summary>
    /// Guns loaded so far. The first come slowly and the last quickly. One crew serves both sides, so a
    /// broadside from either side empties them all, and half of what is loaded goes out of the side that fires.
    /// </summary>
    public double Loaded => Guns * loading * loading;
    public bool Ready => Guns > 0 && loading >= 1;

    /// <summary>Balls that would fly if she fired now.</summary>
    public int Broadside => Loaded < 1 ? 0 : Math.Max(1, (int)Loaded / 2);

    /// <summary>The shot in use. Changing it takes no time, even with the guns loaded.</summary>
    public Shot Shot { get; internal set; }
    public Tally Tally { get; } = new();

    /// <summary>Loading speed. 1 is men enough for every gun, give or take a couple, and fewer load more slowly.</summary>
    public double Hands(GunneryTuning tuning) => Guns == 0 ? 1 : (Math.Min(FightingCrew, Guns * tuning.MenPerGun) + 2) / (Guns * tuning.MenPerGun);

    /// <summary>Rough fighting power, for a captain weighing up the odds.</summary>
    public double Strength(GunneryTuning tuning) => (Guns * Hands(tuning) + FightingCrew * 0.1) * Class.Hull * Hull * Effects.HullGuard * (0.4 + 0.6 * Sails);

    /// <summary>The speed she could make with a fair wind, in the state she is in.</summary>
    public double Pace(GunneryTuning tuning) => Class.Speed * Drive(tuning) * Effects.Sailing;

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
        if (Fate == Fate.Afloat && !ChangingSail) loading = Math.Min(1, loading + seconds * Hands(tuning) / tuning.SecondsToLoad * Effects.Reloading);
    }

    internal void Emptied() => loading = 0;

    /// <summary>Starts a ship already moving, as it would be when first seen.</summary>
    internal void UnderWay(double speed) => Speed = speed;

    internal void Prepare(Shot shot) => (Shot, loading) = (shot, 1);

    /// <summary>Creates a standalone visual preview ship with the specified hull and sail condition.</summary>
    public static Ship Preview(string kind, ShipClass shipClass, double hull, double sails)
    {
        var ship = new Ship(0, shipClass, default, 0) { Kind = kind };
        ship.Fit(hull: Math.Clamp(hull, 0.01, 1.0), sails: Math.Clamp(sails, 0.0, 1.0));
        return ship;
    }

    /// <summary>Puts a ship in a given state: as she was found, after repairs, or with men and guns moved between ships.</summary>
    internal void Fit(double? hull = null, double? sails = null, double? crew = null, int? guns = null) =>
        (Hull, Sails, Crew, Guns) = (hull ?? Hull, sails ?? Sails, crew ?? Crew, guns ?? Guns);

    internal ShipState Save() => new()
    {
        Id = Id, Kind = Kind, Position = Position, Heading = Heading, Speed = Speed, TurnSpeed = TurnSpeed, Helm = Helm, Sail = Sail, SailSet = SailSet,
        InShoals = InShoals, Hull = Hull, Sails = Sails, Crew = Crew, Guns = Guns, Loading = loading, Shot = Shot, Morale = Morale, AimedShare = AimedShare, Fate = Fate,
    };

    internal static Ship Restore(ShipState s, ShipClass shipClass) => new(s.Id, shipClass, s.Position, s.Heading)
    {
        Kind = s.Kind, Speed = s.Speed, TurnSpeed = s.TurnSpeed, Helm = s.Helm, Sail = s.Sail, SailSet = s.SailSet, InShoals = s.InShoals, Hull = s.Hull, Sails = s.Sails,
        Crew = s.Crew, Guns = s.Guns, loading = s.Loading, Shot = s.Shot, Morale = s.Morale, AimedShare = s.AimedShare, Fate = s.Fate,
    };

    /// <summary>Takes a hit. Each ball harms one thing at most: the hull, the sails, a gun or some of the crew.</summary>
    /// <returns>True when it raked the ship from end to end.</returns>
    internal bool Take(Ball ball, GunneryTuning tuning, SimRandom random)
    {
        if (IsBattery) return HitBattery(ball, random);
        var data = tuning.Shots[ball.Shot];
        var came = Angles.Between(ball.Velocity.Bearing, Heading);
        var raking = Math.Min(came, 180 - came) <= tuning.RakeAngle;
        var near = 1 - Math.Clamp((ball.Flown - tuning.CloseRange) / (tuning.OrdinaryRange - tuning.CloseRange), 0, 1);
        var force = (1 + (tuning.CloseBonus - 1) * near) * (raking ? tuning.RakeBonus : 1);

        // Anything from a scratch to twice the usual.
        double Harm(double hits, double share) => force * (0.01 + random.Range(0, 1) * Math.Max(0, 2 / hits - 0.02) * share);

        var tally = ball.By.Tally;
        tally.Hits++;
        if (raking) tally.RakingHits++;
        if (near > 0.5) tally.CloseHits++;
        if (Fate == Fate.Sunk) return raking;

        var roll = random.Range(0, data.Nothing + data.Hull + data.Sails + data.Guns + data.Crew);
        if ((roll -= data.Nothing) < 0) return raking;
        if ((roll -= data.Sails) < 0)
        {
            var lost = Math.Min(Sails, Harm(Class.Rigging, tuning.ReducedSailDamage + (1 - tuning.ReducedSailDamage) * SailSet) * ball.Powder);
            Sails = Sails - lost < 1e-9 ? 0 : Sails - lost;
            tally.Sails += lost;
        }
        else if ((roll -= data.Crew) < 0)
        {
            // Somebody is always left to haul down the colours.
            var lost = Math.Min(Crew - 1, Math.Round(force * (1 + Math.Floor(random.Range(0, tuning.MenPerHit + FightingCrew * tuning.CrewPerHit)))));
            // A surgeon can save a fraction of the wounded without taking fractional sailors off the roll.
            if (lost > 0 && Effects.CasualtyShare < 1)
            {
                var treated = lost * (1 - Effects.CasualtyShare);
                var certain = Math.Floor(treated);
                lost -= certain + (random.Chance(treated - certain) ? 1 : 0);
            }
            Crew -= lost;
            tally.Crew += lost;
            if (raking) tally.CrewByRaking += lost;
        }
        else if ((roll -= data.Guns) < 0)
        {
            if (Guns == 0) return raking;
            Guns--;
            tally.Guns++;
        }
        else
        {
            var lost = Math.Min(Hull, Harm(Class.Hull, 1) * ball.Powder / Effects.HullGuard);
            Hull -= lost;
            tally.Hull += lost;
            if (raking) tally.HullByRaking += lost;
        }

        return raking;
    }

    /// <summary>Share of ordinary speed left after damage.</summary>
    private double Drive(GunneryTuning tuning) =>
        Math.Max(0, 1 - tuning.SpeedLostWithSails * (1 - Sails) - tuning.SpeedLostWithHull * (1 - Hull));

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

/// <summary>Everything about a ship that has to survive saving.</summary>
public sealed record ShipState
{
    public required int Id { get; init; }
    public required string Kind { get; init; }
    public required Vec2 Position { get; init; }
    public required double Heading { get; init; }
    public required double Speed { get; init; }
    public required double TurnSpeed { get; init; }
    public required double Helm { get; init; }
    public required Sail Sail { get; init; }
    public required double SailSet { get; init; }
    public required bool InShoals { get; init; }
    public required double Hull { get; init; }
    public required double Sails { get; init; }
    public required double Crew { get; init; }
    public required int Guns { get; init; }
    public required double Loading { get; init; }
    public required Shot Shot { get; init; }
    public required double Morale { get; init; }
    public required double AimedShare { get; init; }
    public required Fate Fate { get; init; }
}
