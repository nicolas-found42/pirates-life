namespace OnTheAccount.Sim;

public enum Draught { Shallow, Medium, Deep }

public enum Sail { Full, Reduced }

/// <summary>One kind of ship. Loaded from game/data/ships.json. Speeds are at battle pace.</summary>
public sealed record ShipClass
{
    /// <summary>
    /// Angles off the wind that <see cref="WindCurve"/> describes. 0 is straight into it, 90 is across it and
    /// 180 is straight before it. They sit half a point off the compass because they do in 2004.
    /// </summary>
    public static readonly double[] CurveAngles = [11.25, 33.75, 56.25, 78.75, 101.25, 123.75, 146.25, 168.75, 191.25];

    public required string Name { get; init; }

    /// <summary>Her name in the middle of a sentence: "sloop of war", but "East Indiaman".</summary>
    public string Called => Name.Skip(1).Any(char.IsUpper) ? Name : Name.ToLowerInvariant();

    /// <summary>Best speed in an ordinary breeze, in metres per second.</summary>
    [Limits(1, 60)] public required double Speed { get; init; }

    /// <summary>Degrees per second at best speed under full sail. Turning takes speed off, so no ship keeps this up.</summary>
    [Limits(1, 120)] public required double Turning { get; init; }

    /// <summary>Multiplies turning under reduced sail, as long as she has sails left. The lost speed takes most of it back.</summary>
    [Limits(1, 3)] public required double ReducedTurning { get; init; }

    /// <summary>Seconds to gain or lose most of a change in speed.</summary>
    [Limits(0.5, 60)] public required double SpeedSeconds { get; init; }

    /// <summary>Seconds for the ship to answer the helm.</summary>
    [Limits(0.1, 20)] public required double HelmSeconds { get; init; }

    /// <summary>Share of best speed at each of <see cref="CurveAngles"/>. Below 0 the wind drives her back.</summary>
    [Limits(-1, 1)] public required double[] WindCurve { get; init; }

    /// <summary>How much a stronger or weaker wind changes her speed. At 1 twice the wind is twice the speed.</summary>
    [Limits(0, 1)] public required double WindResponse { get; init; }

    public required Draught Draught { get; init; }
    [Limits(5, 100)] public required double Length { get; init; }

    /// <summary>Hits to the hull that sink her, on average.</summary>
    [Limits(1, 500)] public required double Hull { get; init; }

    /// <summary>Hits to the sails, when fully set, that leave her dismasted, on average.</summary>
    [Limits(1, 500)] public required double Rigging { get; init; }

    /// <summary>Guns on both sides together.</summary>
    [Limits(0, 100)] public required int Guns { get; init; }
    [Limits(1, 500)] public required int Crew { get; init; }

    /// <summary>Men needed to sail her. It also measures how much work her sails are.</summary>
    [Limits(1, 200)] public required int MinCrew { get; init; }

    /// <summary>Tons of cargo she carries, and what a sound one costs in pesos.</summary>
    [Limits(1, 1000)] public required double Hold { get; init; }
    [Limits(1, 100000)] public required double Price { get; init; }

    /// <summary>Share of best speed when sailing this many degrees off the wind.</summary>
    public double WindShare(double offWind)
    {
        var place = Math.Clamp((offWind - CurveAngles[0]) / 22.5, 0, CurveAngles.Length - 1.001);
        var (from, to) = (WindCurve[(int)place], WindCurve[(int)place + 1]);
        var t = place - (int)place;

        // Between sailing and stalling there is an edge, not a slope.
        return from < 0 != to < 0 ? t < 0.5 ? from : to : from + (to - from) * t;
    }
}

public sealed record SailingTuning
{
    /// <summary>Travel moves ships this many times faster than battle pace.</summary>
    [Limits(1, 20)] public required double TravelSpeed { get; init; }

    /// <summary>Travel makes ships turn and gather speed this many times faster than battle pace.</summary>
    [Limits(1, 20)] public required double TravelAgility { get; init; }

    [Limits(0.1, 1)] public required double ReducedSailSpeed { get; init; }

    /// <summary>
    /// Work in setting all sail again, and in reducing it. Seconds are this times <see cref="ShipClass.MinCrew"/>
    /// shared among the men aboard. Nobody loads guns meanwhile.
    /// </summary>
    [Limits(0, 100)] public required double SetSailWork { get; init; }
    [Limits(0, 100)] public required double ReduceSailWork { get; init; }

    /// <summary>A ship answers the helm as if she moved this many metres per second faster, so she can turn from rest.</summary>
    [Limits(0, 20)] public required double Steerage { get; init; }

    /// <summary>Turning this many degrees per second would cost a ship all her speed, and half of it costs half.</summary>
    [Limits(5, 1000)] public required double TurnThatStops { get; init; }

    /// <summary>Degrees per second a ship being driven back falls away from the wind.</summary>
    [Limits(0, 90)] public required double FallOff { get; init; }

    /// <summary>How many times faster she turns with the helm over while the sails can't fill, to get her out of it.</summary>
    [Limits(1, 10)] public required double TurningInIrons { get; init; }

    /// <summary>Share of speed a ship of this draught keeps in shallow water.</summary>
    [Limits(0.1, 1)] public required double MediumInShoals { get; init; }
    [Limits(0.1, 1)] public required double DeepInShoals { get; init; }

    /// <summary>Share of her hull a deep ship tears out each second she drives across shallows at full speed.</summary>
    [Limits(0, 1)] public required double DeepShoalHarm { get; init; }
}

/// <summary>Modifiers derived from a ship's fittings and the officers serving aboard her.</summary>
internal readonly record struct ShipEffects(double Sailing, double SailWork, double HullGuard,
    double Reloading, double Powder, double CasualtyShare, int Berths, double Aiming = 1,
    double Turning = 1, double Range = 1, bool ChainShot = true, bool GrapeShot = true)
{
    public static ShipEffects Ordinary { get; } = new(1, 1, 1, 1, 1, 1, 0);
}

public sealed partial class Ship(int id, ShipClass shipClass, Vec2 position, double heading)
{
    /// <summary>The wind drives a ship back this many times faster when nobody is steering.</summary>
    private const double DrivenBackUnsteered = 3;

    private ShipClass? easedClass;
    private double easedSeconds, speedEase, helmEase;

    public int Id { get; } = id;

    /// <summary>Key of her class in the data.</summary>
    public string Kind { get; init; } = "";
    public ShipClass Class { get; internal set; } = shipClass;
    public Vec2 Position { get; private set; } = position;
    internal ShipEffects Effects { get; set; } = ShipEffects.Ordinary;

    /// <summary>Degrees clockwise from north.</summary>
    public double Heading { get; private set; } = Angles.Wrap360(heading);

    /// <summary>Metres per second at battle pace. Travel multiplies the distance covered, not this. Below 0 the wind is driving her back.</summary>
    public double Speed { get; private set; }

    /// <summary>Degrees per second, positive to starboard.</summary>
    public double TurnSpeed { get; private set; }

    /// <summary>-1 is hard to port, 1 is hard to starboard.</summary>
    public double Helm { get; internal set; }

    /// <summary>The sail that was ordered. <see cref="SailSet"/> follows it.</summary>
    public Sail Sail { get; internal set; } = Sail.Full;

    /// <summary>1 is all sail set and 0 is reduced sail. In between, the crew is aloft and not at the guns.</summary>
    public double SailSet { get; private set; } = 1;
    public bool ChangingSail => SailSet != (Sail == Sail.Full ? 1 : 0);

    public bool InShoals { get; private set; }

    /// <summary>True while the shore is holding her.</summary>
    public bool Ashore { get; private set; }

    /// <summary>True while the ship is pressed against the edge of the chart.</summary>
    public bool AtChartEdge { get; private set; }

    /// <summary>True while the bow is too close to the wind for the sails to fill.</summary>
    public bool InIrons { get; private set; }

    internal readonly record struct RockImpact(LandmarkData Landmark, double HullLost);

    internal RockImpact? Move(SailingTuning tuning, GunneryTuning gunnery, SeaData sea, double windFrom, double windStrength, double speedScale, double agility, double seconds, Vec2 current = default)
    {
        if (Fate == Fate.Sunk)
        {
            Speed = TurnSpeed = 0;
            return null;
        }

        var quick = seconds * agility;
        WorkSails(tuning, quick);
        var offWind = Angles.Between(Heading, windFrom);
        var share = Class.WindShare(offWind);
        InIrons = share <= 0;

        if (share > 0) share *= Math.Max(0, 1 + (windStrength - 1) * Class.WindResponse) * Drive(gunnery) * Effects.Sailing;
        else if (Helm == 0) share *= DrivenBackUnsteered;

        // 2004 has no wind lighter than a third of the ordinary, so below that let it die away to a calm.
        share *= (1 - Math.Abs(TurnSpeed) / tuning.TurnThatStops) * Math.Min(1, windStrength * 3);

        var reduced = 1 - SailSet;
        var target = Fate == Fate.Struck ? 0 : Class.Speed * share * (1 + (tuning.ReducedSailSpeed - 1) * reduced);
        var turning = Speed < 0
            ? tuning.FallOff * (Angles.Wrap180(Heading - windFrom) < 0 ? -1 : 1)
            : Helm * Class.Turning * Effects.Turning * (Speed + tuning.Steerage) / (Class.Speed + tuning.Steerage)
                * (1 + (Class.ReducedTurning - 1) * reduced * Sails);

        if (InShoals)
            target *= Class.Draught switch
            {
                Draught.Deep => tuning.DeepInShoals,
                Draught.Medium => tuning.MediumInShoals,
                _ => 1,
            };

        if (!ReferenceEquals(easedClass, Class) || easedSeconds != quick)
        {
            easedClass = Class;
            easedSeconds = quick;
            speedEase = 1 - Math.Exp(-quick * 2 / Class.SpeedSeconds);
            helmEase = 1 - Math.Exp(-quick * 2 / Class.HelmSeconds);
        }
        Speed += (target - Speed) * speedEase;
        TurnSpeed += (turning - TurnSpeed) * helmEase;
        Heading = Angles.Wrap360(Heading + TurnSpeed * quick * (InIrons && Helm != 0 ? tuning.TurningInIrons : 1));
        var from = Position;
        Position += current * (speedScale * seconds);
        Position += Vec2.FromBearing(Speed < 0 ? windFrom + 180 : Heading, Math.Abs(Speed) * speedScale * seconds);
        RockImpact? struck = null;
        if (sea.Chart?.StrikeRock(from, Position, Class.Length * 0.5) is { } contact)
        {
            Position = contact.Position;
            var impact = Math.Min(contact.InwardMetres / (speedScale * seconds * Class.Speed), 1);
            var hull = Hull;
            Batter(0, .14 * impact * impact);
            Speed = 0;
            if (Hull < hull) struck = new RockImpact(contact.Landmark, hull - Hull);
        }
        StayAfloat(sea);
        if (InShoals && Class.Draught == Draught.Deep) Batter(0, tuning.DeepShoalHarm * Math.Abs(Speed) / Class.Speed * quick);
        return struck;
    }

    /// <summary>Damage from the sea instead of an enemy. It can cripple a ship but never sink her.</summary>
    internal void Batter(double sails, double hull)
    {
        if (Fate == Fate.Sunk) return;
        Sails = Math.Max(Math.Min(Sails, 0.12), Sails - sails);
        Hull = Math.Max(Math.Min(Hull, 0.12), Hull - hull / Effects.HullGuard);
    }

    /// <summary>Pulls a ship towards a point, for a prize that follows and must not be left behind.</summary>
    internal void Tow(Vec2 towards, double metres)
    {
        var gap = towards - Position;
        if (gap.Length > 1) Position += gap * Math.Min(1, metres / gap.Length);
    }

    internal void MoveTo(Vec2 position, double heading, double speed) => (Position, Heading, Speed, TurnSpeed) = (position, Angles.Wrap360(heading), speed, 0);

    private void WorkSails(SailingTuning tuning, double seconds)
    {
        var goal = Sail == Sail.Full ? 1.0 : 0;
        var work = (goal > SailSet ? tuning.SetSailWork : tuning.ReduceSailWork) * Class.MinCrew;
        var step = work <= 0 ? 1 : seconds * (FightingCrew + 1) / work * Effects.SailWork;
        SailSet = goal > SailSet ? Math.Min(goal, SailSet + step) : Math.Max(goal, SailSet - step);
    }

    /// <summary>Slides along the shore instead of crossing it, and turns back at the edge of the sea.</summary>
    private void StayAfloat(SeaData sea)
    {
        InShoals = Ashore = AtChartEdge = false;
        if (sea.Chart is { } chart)
        {
            InShoals = chart.FromShoal(Position) < 0;
            var room = Class.Length * 0.5;
            var shore = chart.FromShore(Position);
            if (shore < room)
            {
                Ashore = true;
                Position += chart.Seaward(Position) * (room - shore);
                Speed = Math.Min(Speed, Class.Speed * 0.25);
            }

            if (chart.Outside(Position))
            {
                AtChartEdge = true;
                Position = chart.Inside(Position);
            }
            return;
        }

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
