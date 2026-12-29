namespace OnTheAccount.Sim;

public enum Behaviour
{
    /// <summary>Sails its route and runs from anyone who attacks it.</summary>
    Trader,

    /// <summary>Sails its route until the player comes near, then gives chase.</summary>
    Raider,

    /// <summary>Keeps station astern of the player and stays out of fights.</summary>
    Follower,

    /// <summary>Waits at a station for one particular ship that isn't the player's, and takes her.</summary>
    Lurker,
}

/// <summary>Steers a ship the player doesn't control, using the same helm and sails.</summary>
public sealed partial class Captain(Ship ship, Behaviour behaviour, params Vec2[] route)
{
    private double closest = double.MaxValue;
    private double sinceGained;
    private double sulking;
    private double untilSteered, steering, avoiding, alongside;

    public Ship Ship { get; } = ship;
    public Behaviour Behaviour { get; internal set; } = behaviour;
    public IReadOnlyList<Vec2> Route => route;

    /// <summary>Index of the route point being sailed to.</summary>
    public int Leg { get; private set; }

    /// <summary>Route points reached so far.</summary>
    public int Arrivals { get; private set; }

    /// <summary>On the real map, the harbour or passage she is bound for. She sails there once.</summary>
    public string Bound { get; set; } = "";

    /// <summary>True when she has reached the place she was bound for.</summary>
    public bool Finished { get; private set; }

    public bool Chasing { get; private set; }

    /// <summary>Who it fights when that isn't the player.</summary>
    public Ship? Foe { get; internal set; }

    /// <summary>The ship a lurker is after, once she is in reach.</summary>
    public Ship? Quarry { get; internal set; }

    /// <summary>The ship it has been alongside for this long, if there is one.</summary>
    internal Ship? Caught(double seconds) => alongside >= seconds ? Quarry : null;

    /// <summary>A harbour that would take it in.</summary>
    public Vec2? Refuge { get; internal set; }

    /// <summary>Where a follower tries to be.</summary>
    public Vec2 Station { get; internal set; }

    /// <summary>Sails with the player by agreement, so there is no need to slow down for her.</summary>
    public bool InCompany { get; internal set; }

    /// <summary>Protected for the rest of a voyage after surrendering a passenger.</summary>
    internal bool SafeConduct { get; set; }

    /// <summary>True while it keeps clear of a fight nearby.</summary>
    public bool KeepingClear => avoiding > 0;

    /// <summary>How this captain fights. Without one it only ever chases or runs.</summary>
    public Temperament? Temperament { get; init; }

    /// <summary>Key of the temperament in the data.</summary>
    public string Temper { get; init; } = "";
    public Goal Goal { get; private set; }

    /// <returns>True when this captain wants to start an engagement with the player.</returns>
    internal bool Decide(World world, double seconds)
    {
        var player = world.Ships[0];
        var toPlayer = player.Position - Ship.Position;
        var opponent = world.Engagement?.Opponents.Contains(Ship) == true;
        var ally = !opponent && world.Engagement?.Allies.Contains(Ship) == true && Foe is { Fate: Fate.Afloat };
        sulking = Math.Max(0, sulking - seconds);
        avoiding = Math.Max(0, avoiding - seconds);
        if (Ship.Fate != Fate.Afloat) return false;
        if (world.Engagement?.Allies.Contains(Ship) == true && Fleet is { } orders)
        {
            FollowFleetOrder(world, orders, seconds);
            return false;
        }
        if ((opponent || ally) && Temperament is { } temperament)
        {
            Fight(world, ally ? Foe! : ThreatToCaptain(world, player), temperament, seconds);
            return false;
        }

        if (Behaviour == Behaviour.Follower)
        {
            var astern = Station - Ship.Position;
            Steer(world, astern.Bearing, seconds, astern.Length);
            Ship.Sail = astern.Length < 40 ? Sail.Reduced : Sail.Full;
            return false;
        }

        if (Behaviour == Behaviour.Lurker && !opponent)
        {
            var chase = Quarry is { Fate: Fate.Afloat };
            var gap = (chase ? Quarry!.Position + Vec2.FromBearing(Quarry.Heading, Quarry.Speed * Math.Min(6, (Quarry.Position - Ship.Position).Length / 25)) : Station) - Ship.Position;
            Steer(world, gap.Bearing, seconds, gap.Length);
            Ship.Sail = gap.Length < 40 ? Sail.Reduced : Sail.Full;
            alongside = chase && (Quarry!.Position - Ship.Position).Length < 55 ? alongside + seconds : Math.Max(0, alongside - seconds * 0.5);
            return false;
        }

        if (avoiding > 0)
        {
            Ship.Sail = Sail.Full;
            Steer(world, toPlayer.Bearing + 180, seconds);
            return false;
        }

        if (Behaviour == Behaviour.Raider && sulking <= 0 && toPlayer.Length < world.Tuning.Engagement.CommitRange * 1.8 * world.Clearness)
        {
            if (!Chasing) (Chasing, closest, sinceGained) = (true, toPlayer.Length, 0);
            sinceGained += seconds;
            if (toPlayer.Length < closest - 5) (closest, sinceGained) = (toPlayer.Length, 0);

            // Close enough to be a threat, so it is holding its own rather than falling behind.
            if (toPlayer.Length < 120) sinceGained = 0;
            if (sinceGained <= world.Tuning.Engagement.PatienceSeconds)
            {
                // Aim ahead of the target, and ease alongside instead of ramming.
                var lead = player.Position + Vec2.FromBearing(player.Heading, player.Speed * Math.Min(8, toPlayer.Length / 20));
                Steer(world, toPlayer.Length < 70 ? player.Heading : (lead - Ship.Position).Bearing, seconds);
                Ship.Sail = toPlayer.Length < 110 ? Sail.Reduced : Sail.Full;
                return !opponent && toPlayer.Length < world.Tuning.Engagement.CommitRange * world.Clearness;
            }

            sulking = 40;
        }

        if (Chasing) (Chasing, closest, sinceGained) = (false, double.MaxValue, 0);

        // Less sail in a storm, and in narrow waters, where she needs to turn in less room.
        Ship.Sail = world.Weather?.HarmAt(Ship.Position) > 0.2 || world.Sea.Chart?.FromShoal(Ship.Position) < Ship.Class.Length ? Sail.Reduced : Sail.Full;
        if (opponent || sulking > 20)
        {
            Steer(world, toPlayer.Bearing + 180, seconds);
            return false;
        }

        if (Bound != "" && world.Sea.Chart is { } chart)
        {
            if ((chart.Places[Bound] - Ship.Position).Length < 50) Finished = true;
            untilSteered -= seconds;
            sinceGained += seconds;
            if (untilSteered <= 0)
            {
                var left = chart.StillToSail(Bound, Ship.Position);
                if (left < closest - 15) (closest, sinceGained) = (left, 0);

                // Beating up a narrow channel means standing in closer than she would like.
                var nerve = Math.Clamp((sinceGained - 10) / 15, 0, 0.7);
                (steering, untilSteered) = (Seamanship.Pilot(world, chart, Ship, Bound, nerve), 0.15);
            }

            Ship.Helm = Finished ? 0 : Math.Clamp(Angles.Wrap180(steering - Ship.Heading) / 20, -1, 1);
            return false;
        }

        if (route.Length == 0)
        {
            Ship.Helm = 0;
            return false;
        }

        if ((route[Leg] - Ship.Position).Length < 120)
        {
            Leg = (Leg + 1) % route.Length;
            Arrivals++;
        }

        Steer(world, (route[Leg] - Ship.Position).Bearing, seconds, (route[Leg] - Ship.Position).Length);
        return false;
    }

    // A prize appreciably closer than the flagship can draw the enemy's fire.
    private Ship ThreatToCaptain(World world, Ship flagship)
    {
        if (world.Engagement is not { } fight || fight.Allies.Count == 0) return flagship;
        var best = flagship;
        var reach = (flagship.Position - Ship.Position).Length * 0.8;
        foreach (var ally in fight.Allies)
        {
            if (ally.Fate != Fate.Afloat || !world.Captains.Any(c => c.Ship == ally && c.Fleet is not null)) continue;
            var distance = (ally.Position - Ship.Position).Length;
            if (distance >= reach) continue;
            (best, reach) = (ally, distance);
        }
        return best;
    }

    /// <summary>Lets a quarry escape and keeps away from the flagship for a while.</summary>
    internal void BreakChase()
    {
        alongside = 0;
        Quarry = null;
        Avoid(12);
    }

    /// <summary>Keeps clear of the player for a while, because of a fight.</summary>
    internal void Avoid(double seconds) => avoiding = Math.Max(avoiding, seconds);

    /// <summary>Goes back to its own business after a fight, and doesn't start another at once.</summary>
    internal void StandDown()
    {
        if (Chasing || Goal != default || Foe is not null) sulking = 40;
        (Chasing, Foe, Goal, sinceDecided, avoiding, closest, sinceGained) = (false, null, default, Resolve, 0, double.MaxValue, 0);
        (Menace, Yields, atBay) = (1, 1, false);
        SetFleet(null);
        DelayWithdrawal(0);
    }

    private void Steer(World world, double wanted, double seconds, double reach = double.MaxValue)
    {
        // On the real map there is a coast to check, so think several times a second instead of every tick.
        untilSteered -= seconds;
        if (world.Sea.Chart is null || untilSteered <= 0) (steering, untilSteered) = (Seamanship.BestHeading(world, Ship, wanted, reach: reach), 0.15);
        Ship.Helm = Math.Clamp(Angles.Wrap180(steering - Ship.Heading) / 20, -1, 1);
    }

    internal CaptainState Save() => new()
    {
        Ship = Ship.Id, Behaviour = Behaviour, Temper = Temper, Bound = Bound, Route = route, Leg = Leg, Arrivals = Arrivals, Finished = Finished, Chasing = Chasing, Refuge = Refuge,
        Station = Station, HasChain = HasChain, HasGrape = HasGrape, Closest = closest, SinceGained = sinceGained, Sulking = sulking, UntilSteered = untilSteered,
        Steering = steering, Avoiding = avoiding, SinceDecided = sinceDecided, UntilThought = untilThought, WantedHeading = wantedHeading, WantedShot = wantedShot, Alongside = alongside, Quarry = Quarry?.Id, Menace = Menace, Yields = Yields,
    };

    internal static Captain Restore(CaptainState s, Ship ship, IReadOnlyDictionary<string, Temperament> temperaments) => new(ship, s.Behaviour, s.Route)
    {
        Temperament = temperaments.GetValueOrDefault(s.Temper), Temper = s.Temper, Bound = s.Bound, Leg = s.Leg, Arrivals = s.Arrivals, Finished = s.Finished, Chasing = s.Chasing,
        Refuge = s.Refuge, Station = s.Station, HasChain = s.HasChain, HasGrape = s.HasGrape, closest = s.Closest, sinceGained = s.SinceGained, sulking = s.Sulking,
        untilSteered = s.UntilSteered, steering = s.Steering, avoiding = s.Avoiding, sinceDecided = s.SinceDecided, untilThought = s.UntilThought,
        wantedHeading = s.WantedHeading, wantedShot = s.WantedShot, alongside = s.Alongside, Menace = s.Menace, Yields = s.Yields,
    };
}

/// <summary>Everything about a captain that has to survive saving.</summary>
public sealed record CaptainState
{
    public required int Ship { get; init; }
    public required Behaviour Behaviour { get; init; }
    public required string Temper { get; init; }
    public required string Bound { get; init; }
    public required Vec2[] Route { get; init; }
    public required int Leg { get; init; }
    public required int Arrivals { get; init; }
    public required bool Finished { get; init; }
    public required bool Chasing { get; init; }
    public Vec2? Refuge { get; init; }
    public double Menace { get; init; } = 1;
    public double Yields { get; init; } = 1;
    public required Vec2 Station { get; init; }
    public required bool HasChain { get; init; }
    public required bool HasGrape { get; init; }
    public required double Closest { get; init; }
    public required double SinceGained { get; init; }
    public required double Sulking { get; init; }
    public required double UntilSteered { get; init; }
    public required double Steering { get; init; }
    public required double Avoiding { get; init; }
    public required double SinceDecided { get; init; }
    public required double UntilThought { get; init; }
    public required double WantedHeading { get; init; }
    public required Shot WantedShot { get; init; }
    public double Alongside { get; init; }
    public int? Quarry { get; init; }
}

public static partial class Seamanship
{
    /// <summary>
    /// The heading that makes the most ground towards a bearing, given the wind and any land ahead.
    /// Upwind this gives long zigzags, because staying on the present side is slightly preferred.
    /// </summary>
    /// <param name="haste">0 counts only ground made towards the bearing. Higher values also like plain speed, for getting away.</param>
    /// <param name="reach">Metres to the place she is bound for. What lies beyond it doesn't matter.</param>
    public static double BestHeading(World world, Ship ship, double wanted, double haste = 0, double reach = double.MaxValue)
    {
        var best = ship.Heading;
        var bestScore = double.MinValue;
        var chart = world.Sea.Chart;
        for (var heading = 0; heading < 360; heading += chart is null ? 5 : 8)
        {
            var share = ship.Class.WindShare(Angles.Between(heading, world.Wind.From));
            var score = share * (Math.Cos(Angles.Between(heading, wanted) * Math.PI / 180) + haste) / (1 + haste)
                - Angles.Between(heading, ship.Heading) / 180 * 0.22
                - (chart is null ? LandAhead(world.Sea, ship, heading) : CoastAhead(world, chart, ship, heading, reach));
            if (score > bestScore) (best, bestScore) = (heading, score);
        }

        return best;
    }

    /// <summary>
    /// The heading that takes her soonest towards a place on the real map. It counts the distance left by water after a
    /// short run on each heading, so land and wind are weighed together.
    /// </summary>
    /// <param name="nerve">Share of her fear of the coast she puts aside.</param>
    public static double Pilot(World world, Chart chart, Ship ship, string bound, double nerve = 0)
    {
        // A ship that stalls even at the second wind sample needs enough speed to complete a tack.
        // The simpler fixed-distance arc below would have her reverse the helm halfway through it.
        if (ship.Class.WindShare(ShipClass.CurveAngles[1]) < 0) return Beat(world, chart, ship, bound, nerve);

        var (best, bestScore) = (ship.Heading, double.MinValue);
        var here = chart.StillToSail(bound, ship.Position);
        var reach = (chart.Aim(bound) - ship.Position).Length;
        var run = Math.Clamp(reach, 30, 140);
        for (var heading = 0; heading < 360; heading += 6)
        {
            var danger = CoastAhead(world, chart, ship, heading, reach, run, out var there);
            var gained = Math.Max(-1.5, (here - chart.StillToSail(bound, there)) / run);
            var share = ship.Class.WindShare(Angles.Between(heading, world.Wind.From));
            var score = (gained > 0 ? share * gained : gained * 0.3) - (share <= 0 ? 0.5 : 0) - Angles.Between(heading, ship.Heading) / 180 * 0.2 - danger * (1 - nerve);
            if (score > bestScore) (best, bestScore) = (heading, score);
        }

        return best;
    }

    // Broad square rigs lose way in a tack. Estimate the next few seconds of the
    // turn, including the time the bow will spend across the wind.
    private static double Beat(World world, Chart chart, Ship ship, string bound, double nerve)
    {
        var tuning = world.Tuning.Sailing;
        var agility = tuning.TravelAgility + (1 - tuning.TravelAgility) * world.BattlePace;
        var scale = world.SpeedScale;
        var wind = world.Wind.From;
        var type = ship.Class;
        var shallow = type.Draught == Draught.Shallow;
        var reduced = 1 - ship.SailSet;
        var drive = type.Speed * (1 + (tuning.ReducedSailSpeed - 1) * reduced);
        var turn = type.Turning * (1 + (type.ReducedTurning - 1) * reduced * ship.Sails) / (type.Speed + tuning.Steerage);
        var best = ship.Heading;
        var bestScore = double.MinValue;
        // Five seconds at a steady wind and sail setting. Sample the same motion as Ship.Move
        // more coarsely, without changing the ship or advancing the world's clock.
        const double step = 0.25;
        const int steps = 20;
        var quick = step * agility;
        var answer = 1 - Math.Exp(-quick * 2 / type.HelmSeconds);
        var gather = 1 - Math.Exp(-quick * 2 / type.SpeedSeconds);
        var to = chart.Aim(bound);
        for (var offset = -180; offset < 180; offset += 12)
        {
            // When a long tack has stalled, bear away and gather way before trying again.
            if (Math.Abs(offset) < 48 + (ship.Speed < drive * .42 ? nerve * 24 : 0)) continue;
            var aim = Angles.Wrap360(wind + offset);
            var at = ship.Position;
            var way = ship.Heading;
            var speed = ship.Speed;
            var rate = ship.TurnSpeed;
            var danger = 0.0;
            for (var i = 0; i < steps; i++)
            {
                var helm = Math.Clamp(Angles.Wrap180(aim - way) / 20, -1, 1);
                var share = type.WindShare(Angles.Between(way, wind));
                var rateWanted = speed < 0 ? tuning.FallOff * (Angles.Wrap180(way - wind) < 0 ? -1 : 1)
                    : helm * turn * (speed + tuning.Steerage);
                speed += (drive * share * (1 - Math.Abs(rate) / tuning.TurnThatStops) - speed) * gather;
                rate += (rateWanted - rate) * answer;
                way = Angles.Wrap360(way + rate * quick * (share <= 0 ? tuning.TurningInIrons : 1));
                at += Vec2.FromBearing(speed < 0 ? wind + 180 : way, Math.Abs(speed) * scale * step);
                var clear = shallow ? chart.FromShore(at) - type.Length * 0.5 : chart.FromShoal(at);
                if (chart.Outside(at) || clear < 8) danger += (steps - i) * 5;
                if ((at - to).Length < 48) break;
            }

            // Prefer a long tack with speed in hand to a series of small, costly reversals.
            var left = chart.StillToSail(bound, at);
            var score = ((at - to).Length < 48 ? 1000 : -left) - danger - Angles.Between(ship.Heading, aim) * 0.12
                - Angles.Between(way, aim) * 0.08 + speed * 1.5;
            if (score > bestScore) (best, bestScore) = (aim, score);
        }

        return best;
    }

    /// <summary>
    /// How bad it would be to turn to a heading, because of what lies along the curve she would sail. Big ships need
    /// room to turn, so looking along a straight line would find the coast too late.
    /// </summary>
    internal static double CoastAhead(World world, Chart chart, Ship ship, double heading, double reach = double.MaxValue) =>
        CoastAhead(world, chart, ship, heading, reach, 0, out _);

    /// <param name="there">Where she would be after sailing the length of the run.</param>
    private static double CoastAhead(World world, Chart chart, Ship ship, double heading, double reach, double run, out Vec2 there)
    {
        const double step = 20, look = 220;

        // Shallow ships only mind the shore. The rest keep out of the shallows as well.
        var shallow = ship.Class.Draught == Draught.Shallow;
        var agility = world.Tuning.Sailing.TravelAgility + (1 - world.Tuning.Sailing.TravelAgility) * world.BattlePace;
        var speed = Math.Max(4, ship.Speed);
        var bend = step * ship.Class.Turning * 0.5 * agility / (speed * world.SpeedScale); // degrees she can turn in one step
        var (at, way, left, danger) = (ship.Position, ship.Heading, Angles.Wrap180(heading - ship.Heading), 0.0);
        there = at;
        for (var ahead = step; ahead <= look && ahead <= Math.Max(run, reach + 10); ahead += step)
        {
            var turn = Math.Clamp(left, -bend, bend);
            left -= turn;
            way += turn;
            at += Vec2.FromBearing(way, step);
            if (ahead <= run) there = at;
            if (ahead > reach + 10) continue;
            if (chart.Outside(at) || (shallow ? chart.FromShore(at) < ship.Class.Length * 0.5 + 9 : chart.FromShoal(at) < 12)) danger += 1.1 * (1 - ahead / (look + step));
        }

        return danger;
    }

    internal static double LandAhead(SeaData sea, Ship ship, double heading)
    {
        var clear = ship.Class.Length + (ship.Class.Draught == Draught.Shallow ? 25 : 60);
        foreach (var ahead in (ReadOnlySpan<double>)[80, 180, 320])
        {
            var point = ship.Position + Vec2.FromBearing(heading, ahead);
            foreach (var island in sea.Islands)
                if (island.DistanceFromShore(point) < clear) return 3 - ahead / 200;
        }

        return 0;
    }
}
