namespace OnTheAccount.Sim;

public enum Behaviour
{
    /// <summary>Sails its route and runs from anyone who attacks it.</summary>
    Trader,

    /// <summary>Sails its route until the player comes near, then gives chase.</summary>
    Raider,
}

/// <summary>Steers a ship the player doesn't control, using the same helm and sails.</summary>
public sealed partial class Captain(Ship ship, Behaviour behaviour, params Vec2[] route)
{
    private double closest = double.MaxValue;
    private double sinceGained;
    private double sulking;

    public Ship Ship { get; } = ship;
    public Behaviour Behaviour { get; } = behaviour;

    /// <summary>Index of the route point being sailed to.</summary>
    public int Leg { get; private set; }

    /// <summary>Route points reached so far.</summary>
    public int Arrivals { get; private set; }

    public bool Chasing { get; private set; }

    /// <summary>How this captain fights. Without one it only ever chases or runs.</summary>
    public Temperament? Temperament { get; init; }
    public Goal Goal { get; private set; }

    /// <returns>True when this captain wants to start an engagement with the player.</returns>
    internal bool Decide(World world, double seconds)
    {
        var player = world.Ships[0];
        var toPlayer = player.Position - Ship.Position;
        var opponent = world.Engagement?.Opponents.Contains(Ship) == true;
        sulking = Math.Max(0, sulking - seconds);
        if (Ship.Fate != Fate.Afloat) return false;
        if (opponent && Temperament is { } temperament)
        {
            Fight(world, player, temperament, seconds);
            return false;
        }

        if (Behaviour == Behaviour.Raider && sulking <= 0 && toPlayer.Length < world.Tuning.Engagement.CommitRange * 1.8)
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
                Steer(world, toPlayer.Length < 70 ? player.Heading : (lead - Ship.Position).Bearing);
                Ship.Sail = toPlayer.Length < 110 ? Sail.Reduced : Sail.Full;
                return !opponent && toPlayer.Length < world.Tuning.Engagement.CommitRange;
            }

            sulking = 40;
        }

        Chasing = false;
        Ship.Sail = Sail.Full;
        if (opponent || sulking > 20)
        {
            Steer(world, toPlayer.Bearing + 180);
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

        Steer(world, (route[Leg] - Ship.Position).Bearing);
        return false;
    }

    private void Steer(World world, double wanted) =>
        Ship.Helm = Math.Clamp(Angles.Wrap180(Seamanship.BestHeading(world, Ship, wanted) - Ship.Heading) / 20, -1, 1);
}

public static partial class Seamanship
{
    /// <summary>
    /// The heading that makes the most ground towards a bearing, given the wind and any land ahead.
    /// Upwind this gives long zigzags, because staying on the present side is slightly preferred.
    /// </summary>
    /// <param name="haste">0 counts only ground made towards the bearing. Higher values also like plain speed, for getting away.</param>
    public static double BestHeading(World world, Ship ship, double wanted, double haste = 0)
    {
        var best = ship.Heading;
        var bestScore = double.MinValue;
        for (var heading = 0; heading < 360; heading += 5)
        {
            var share = ship.Class.WindShare(Angles.Between(heading, world.Wind.From));
            var score = share * (Math.Cos(Angles.Between(heading, wanted) * Math.PI / 180) + haste) / (1 + haste)
                - Angles.Between(heading, ship.Heading) / 180 * 0.22
                - LandAhead(world.Sea, ship, heading);
            if (score > bestScore) (best, bestScore) = (heading, score);
        }

        return best;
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
