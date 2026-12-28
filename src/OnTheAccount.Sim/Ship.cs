namespace OnTheAccount.Sim;

public enum Draught { Shallow, Medium, Deep }

public enum Sail { Full, Reduced }

/// <summary>One kind of ship. Loaded from game/data/ships.json. Speeds are at battle pace.</summary>
public sealed record ShipClass
{
    /// <summary>Angles off the wind that <see cref="WindCurve"/> describes. 0 is straight into it.</summary>
    public static readonly double[] CurveAngles = [0, 30, 45, 60, 90, 120, 150, 180];

    public required string Name { get; init; }

    /// <summary>Best speed in an ordinary breeze, in metres per second.</summary>
    [Limits(1, 30)] public required double Speed { get; init; }

    /// <summary>Degrees per second at good speed under full sail.</summary>
    [Limits(1, 90)] public required double Turning { get; init; }

    /// <summary>Seconds to gain or lose most of a change in speed.</summary>
    [Limits(0.5, 60)] public required double SpeedSeconds { get; init; }

    /// <summary>Seconds for the ship to answer the helm.</summary>
    [Limits(0.1, 20)] public required double HelmSeconds { get; init; }

    /// <summary>Share of best speed at each of <see cref="CurveAngles"/>.</summary>
    [Limits(0, 1)] public required double[] WindCurve { get; init; }

    public required Draught Draught { get; init; }
    [Limits(5, 100)] public required double Length { get; init; }

    /// <summary>Damage the hull takes before the ship sinks.</summary>
    [Limits(10, 5000)] public required double Hull { get; init; }

    /// <summary>Damage the sails and rigging take before nothing is left.</summary>
    [Limits(10, 5000)] public required double Rigging { get; init; }

    /// <summary>Guns on both sides together.</summary>
    [Limits(0, 100)] public required int Guns { get; init; }
    [Limits(1, 500)] public required int Crew { get; init; }

    /// <summary>Share of best speed when sailing this many degrees off the wind.</summary>
    public double WindShare(double offWind)
    {
        for (var i = 1; i < CurveAngles.Length; i++)
        {
            if (offWind > CurveAngles[i]) continue;
            var t = (offWind - CurveAngles[i - 1]) / (CurveAngles[i] - CurveAngles[i - 1]);
            return WindCurve[i - 1] + (WindCurve[i] - WindCurve[i - 1]) * t;
        }

        return WindCurve[^1];
    }
}

public sealed record SailingTuning
{
    /// <summary>Travel moves ships this many times faster than battle pace.</summary>
    [Limits(1, 20)] public required double TravelSpeed { get; init; }

    /// <summary>Travel makes ships turn and gather speed this many times faster than battle pace.</summary>
    [Limits(1, 20)] public required double TravelAgility { get; init; }

    [Limits(0.1, 1)] public required double ReducedSailSpeed { get; init; }
    [Limits(1, 3)] public required double ReducedSailTurning { get; init; }

    /// <summary>Share of turning left when stopped, so a ship can always turn out of trouble.</summary>
    [Limits(0.05, 1)] public required double TurningWhenStopped { get; init; }

    /// <summary>Metres per second a ship slides downwind when it has no way on.</summary>
    [Limits(0, 5)] public required double Drift { get; init; }

    /// <summary>Share of speed a ship of this draught keeps in shallow water.</summary>
    [Limits(0.1, 1)] public required double MediumInShoals { get; init; }
    [Limits(0.1, 1)] public required double DeepInShoals { get; init; }
}

public sealed partial class Ship(int id, ShipClass shipClass, Vec2 position, double heading)
{
    public int Id { get; } = id;
    public ShipClass Class { get; } = shipClass;
    public Vec2 Position { get; private set; } = position;

    /// <summary>Degrees clockwise from north.</summary>
    public double Heading { get; private set; } = Angles.Wrap360(heading);

    /// <summary>Metres per second at battle pace. Travel multiplies the distance covered, not this.</summary>
    public double Speed { get; private set; }

    /// <summary>Degrees per second, positive to starboard.</summary>
    public double TurnSpeed { get; private set; }

    /// <summary>-1 is hard to port, 1 is hard to starboard.</summary>
    public double Helm { get; internal set; }
    public Sail Sail { get; internal set; } = Sail.Full;

    public bool InShoals { get; private set; }

    /// <summary>True while the bow is too close to the wind for the sails to fill.</summary>
    public bool InIrons { get; private set; }

    internal void Move(SailingTuning tuning, GunneryTuning gunnery, SeaData sea, double windFrom, double windStrength, double speedScale, double agility, double seconds)
    {
        if (Fate == Fate.Sunk)
        {
            Speed = TurnSpeed = 0;
            return;
        }

        var quick = seconds * agility;
        var handling = Handling(gunnery);
        var offWind = Angles.Between(Heading, windFrom);
        var share = Class.WindShare(offWind);
        InIrons = share < 0.05;

        var target = Fate == Fate.Struck ? 0 : Class.Speed * share * windStrength * handling;
        var turning = Class.Turning * (0.4 + 0.6 * handling) * (tuning.TurningWhenStopped + (1 - tuning.TurningWhenStopped) * Math.Min(1, Speed / (Class.Speed * 0.5)));
        if (Sail == Sail.Reduced)
        {
            target *= tuning.ReducedSailSpeed;
            turning *= tuning.ReducedSailTurning;
        }

        if (InShoals)
            target *= Class.Draught switch
            {
                Draught.Deep => tuning.DeepInShoals,
                Draught.Medium => tuning.MediumInShoals,
                _ => 1,
            };

        Speed += (target - Speed) * (1 - Math.Exp(-quick * 2 / Class.SpeedSeconds));
        TurnSpeed += (Helm * turning - TurnSpeed) * (1 - Math.Exp(-quick * 2 / Class.HelmSeconds));
        Heading = Angles.Wrap360(Heading + TurnSpeed * quick);

        var drift = tuning.Drift * windStrength * (1 - Math.Min(1, Speed / (Class.Speed * 0.3)));
        Position += Vec2.FromBearing(Heading, Speed * speedScale * seconds)
            + Vec2.FromBearing(windFrom + 180, drift * speedScale * seconds);
        StayAfloat(sea);
    }

    /// <summary>Slides along the shore instead of crossing it, and turns back at the edge of the sea.</summary>
    private void StayAfloat(SeaData sea)
    {
        InShoals = false;
        foreach (var island in sea.Islands)
        {
            var margin = Class.Length * 0.5;
            var distance = island.DistanceFromShore(Position);
            if (distance < island.Shoal) InShoals = true;
            if (distance >= margin) continue;

            var centre = new Vec2(island.X, island.Z);
            var bearing = (Position - centre).Bearing;
            Position = centre + Vec2.FromBearing(bearing, island.ShoreAt(bearing) + margin);
            Speed = Math.Min(Speed, Class.Speed * 0.25);
        }

        if (Position.Length > sea.Radius) Position *= sea.Radius / Position.Length;
    }
}
