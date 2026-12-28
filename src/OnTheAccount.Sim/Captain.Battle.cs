namespace OnTheAccount.Sim;

public sealed partial class Captain
{
    /// <summary>Seconds before a captain can change its mind again, so it commits to what it chose.</summary>
    private const double Resolve = 6;

    private double sinceDecided = Resolve, held, untilThought, wantedHeading;

    private void Fight(World world, Ship enemy, Temperament temperament, double seconds)
    {
        var tuning = world.Tuning.Gunnery;
        var range = (enemy.Position - Ship.Position).Length;
        sinceDecided += seconds;
        held = range < temperament.CorneredRange ? held + seconds : 0;

        var mine = Ship.Strength(tuning);
        var odds = mine / Math.Max(1e-6, mine + enemy.Strength(tuning));
        var beaten = Ship.Hull <= temperament.StrikeAtHull || Ship.CrewShare <= temperament.StrikeAtCrew;
        if (beaten && odds < 0.5)
        {
            Choose(world, Goal.Surrender);
            world.Strike(Ship);
            return;
        }

        if (sinceDecided >= Resolve)
        {
            var cornered = held >= temperament.CorneredSeconds;
            if (Goal == Goal.Outgun && odds < temperament.FleeBelow && !cornered) Choose(world, Goal.Flee);
            else if (Goal == Goal.Flee && (odds > temperament.FightAbove || cornered)) Choose(world, Goal.Outgun);
        }

        Ship.NextShot = Goal == Goal.Flee && temperament.ChainWhenRunning ? Shot.Chain
            : range < temperament.GrapeWithin ? Shot.Grape
            : Shot.Round;

        // Think a few times a second. It is enough to fight well and leaves room to be outmanoeuvred.
        untilThought -= seconds;
        if (untilThought <= 0)
        {
            untilThought = 0.5;
            wantedHeading = Goal == Goal.Flee
                ? Seamanship.BestHeading(world, Ship, (Ship.Position - enemy.Position).Bearing, 0.9)
                : Seamanship.FightHeading(world, Ship, enemy, temperament.FightRange, temperament.Guile);
        }

        // Alongside, sheer off first. Ships that rub together can neither turn nor aim.
        if (range < (Ship.Class.Length + enemy.Class.Length) * 0.5)
        {
            var away = Angles.Wrap180((enemy.Position - Ship.Position).Bearing - Ship.Heading) < 0 ? 1 : -1;
            wantedHeading = Ship.Heading + away * 40;
        }

        Ship.Helm = Math.Clamp(Angles.Wrap180(wantedHeading - Ship.Heading) / 12, -1, 1);
        Ship.Sail = Goal == Goal.Outgun && range < temperament.FightRange * 1.3 ? Sail.Reduced : Sail.Full;

        foreach (var side in (ReadOnlySpan<Side>)[Side.Port, Side.Starboard])
        {
            var battery = Ship.Battery(side);
            var reach = Math.Min(temperament.HoldFireBeyond, tuning.Shots[battery.Loaded].Range * 0.92);
            if (battery.Ready && range < reach && world.Bears(Ship, enemy, side)) world.Fire(Ship, enemy);
        }
    }

    private void Choose(World world, Goal goal)
    {
        if (Goal == goal) return;
        (Goal, sinceDecided) = (goal, 0);
        world.Report(new WorldEvent.GoalChanged(this, goal));
    }
}

public static partial class Seamanship
{
    /// <summary>
    /// The heading that best brings a loaded side to bear at the wanted range.
    /// </summary>
    /// <param name="guile">How much to value sitting off the target's bow or stern, where its guns can't reach.</param>
    public static double FightHeading(World world, Ship ship, Ship target, double range, double guile)
    {
        // Until the guns can reach, just catch up by heading for where she will be.
        var distance = (target.Position - ship.Position).Length;
        if (distance > range * 1.4)
        {
            var meet = target.Position + Vec2.FromBearing(target.Heading, target.Speed * Math.Min(20, distance / ship.Class.Speed));
            return BestHeading(world, ship, (meet - ship.Position).Bearing);
        }

        const double ahead = 5;
        var arc = world.Tuning.Gunnery.Arc;
        var there = target.Position + Vec2.FromBearing(target.Heading, target.Speed * ahead);
        var (best, bestScore) = (ship.Heading, double.MinValue);
        for (var heading = 0; heading < 360; heading += 10)
        {
            var turn = Angles.Between(heading, ship.Heading);
            var share = ship.Class.WindShare(Angles.Between(heading, world.Wind.From));

            // Turning eats into the ground covered, so big turns are judged from nearer to here.
            var sailed = Math.Max(1, ahead - turn / ship.Class.Turning * 0.7);
            var here = ship.Position + Vec2.FromBearing(ship.Heading + Angles.Wrap180(heading - ship.Heading) * 0.7, ship.Class.Speed * share * sailed);
            var gap = there - here;
            var off = Angles.Wrap180(gap.Bearing - heading);
            var near = Math.Min(1, Math.Pow(range * 1.3 / Math.Max(1, gap.Length), 2));

            // Closing matters most from far away, and showing a loaded side matters most up close.
            var side = ship.Battery(off < 0 ? Side.Port : Side.Starboard);
            var bearing = 1 - Math.Max(0, Math.Abs(Math.Abs(off) - 90) - arc * 0.4) / 90;
            var score = bearing * near * (0.5 + 0.5 * side.Load) * (side.Guns > 0 ? 1.4 : 0.2)
                - Math.Abs(gap.Length - range) / 45
                + share * 0.6
                - turn / 180 * 0.5
                - LandAhead(world.Sea, ship, heading);

            // From the target's point of view: 0 is dead ahead or astern, and 90 is on its beam.
            var exposed = Angles.Between((here - there).Bearing, target.Heading);
            score += guile * Math.Min(1, 220 / Math.Max(1, gap.Length)) * Math.Abs(Math.Abs(exposed) - 90) / 90;
            if (score > bestScore) (best, bestScore) = (heading, score);
        }

        return best;
    }
}
