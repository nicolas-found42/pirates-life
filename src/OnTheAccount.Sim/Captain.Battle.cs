namespace OnTheAccount.Sim;

public sealed partial class Captain
{
    /// <summary>Seconds before a captain can change its mind again, so it commits to what it chose.</summary>
    private const double Resolve = 3;

    /// <summary>
    /// The 2004 game's table. Rows are her sails and then her crew, columns are her guns, and each goes from
    /// worse than yours to even to better.
    /// </summary>
    private static readonly Goal[] Plans =
    [
        // Her sails are worse, so she can't run.
        Goal.Surrender, Goal.Outgun, Goal.Outgun,
        Goal.Board, Goal.Outgun, Goal.Outgun,
        Goal.Board, Goal.Outgun, Goal.Outgun,

        // Even.
        Goal.Flee, Goal.Outgun, Goal.Outgun,
        Goal.Board, Goal.Outgun, Goal.Outgun,
        Goal.Board, Goal.Board, Goal.Outgun,

        // Better.
        Goal.Flee, Goal.Outgun, Goal.Outgun,
        Goal.Board, Goal.Board, Goal.Outgun,
        Goal.Board, Goal.Board, Goal.Board,
    ];

    private double sinceDecided = Resolve, untilThought, wantedHeading;

    /// <summary>What a captain of this temper would do against that ship.</summary>
    public static Goal Weigh(Ship ship, Ship enemy, Temperament temperament)
    {
        static int Compare(double hers, double yours, double worse) => hers < yours * worse ? 0 : yours < hers * worse ? 2 : 1;
        // It takes two men to fight a gun.
        static double Usable(Ship s) => Math.Min(s.Guns, Math.Floor(s.Crew / 2));

        if (ship.Dismasted) return Goal.Surrender;
        var sails = Compare(ship.Sails, enemy.Sails, temperament.WorseSails);
        var crew = Compare(ship.Crew * ship.Morale, enemy.Crew * enemy.Morale, temperament.WorseCrew);
        var guns = Compare(Usable(ship), Usable(enemy), temperament.WorseGuns);

        var plan = Plans[(sails * 3 + crew) * 3 + guns];
        return plan == Goal.Outgun && ship.Guns == 0 ? Goal.Flee : plan;
    }

    private void Fight(World world, Ship enemy, Temperament temperament, double seconds)
    {
        var tuning = world.Tuning.Gunnery;
        var range = (enemy.Position - Ship.Position).Length;
        sinceDecided += seconds;
        if (sinceDecided >= Resolve || Ship.Dismasted) Choose(world, Weigh(Ship, enemy, temperament));

        // Running is over once she has been caught, if nobody is still shooting.
        if (Goal == Goal.Surrender || Goal == Goal.Flee && range < world.Tuning.Engagement.TakeRange && world.Balls.Count == 0)
        {
            Choose(world, Goal.Surrender);
            world.Strike(Ship);
            return;
        }

        // Slow them from the middle distance, thin the crew from close by, and use round shot from far off.
        double Reach(Shot shot) => tuning.Shots[shot].Range * 0.92;
        Ship.Shot = enemy.Sails > 0.35 && range < Reach(Shot.Chain) && range > Reach(Shot.Grape) ? Shot.Chain
            : range < Reach(Shot.Grape) && enemy.Crew > enemy.Class.MinCrew ? Shot.Grape
            : Shot.Round;

        // Think a few times a second. It is enough to fight well and leaves room to be outmanoeuvred.
        untilThought -= seconds;
        if (untilThought <= 0)
        {
            untilThought = 0.3;
            var meet = enemy.Position + Vec2.FromBearing(enemy.Heading, enemy.Speed * Math.Min(8, range / Ship.Class.Speed));
            wantedHeading = Goal switch
            {
                Goal.Flee => Seamanship.BestHeading(world, Ship, (Ship.Position - enemy.Position).Bearing, 0.9),
                Goal.Board => Seamanship.BestHeading(world, Ship, (meet - Ship.Position).Bearing),
                // Work into position while loading, then swing round to fire.
                _ when Ship.Ready && Seamanship.WellPlaced(Ship, enemy) && range < Math.Min(temperament.FightRange * 1.4, Reach(Ship.Shot)) => Seamanship.LineUp(world, Ship, enemy),
                _ => Seamanship.FightHeading(world, Ship, enemy, temperament.FightRange, temperament.Guile),
            };
        }

        Ship.Helm = Math.Clamp(Angles.Wrap180(wantedHeading - Ship.Heading) / 20, -1, 1);

        // Nobody loads while the sails are being worked, so don't keep changing them.
        if (Goal != Goal.Outgun || range > temperament.FightRange * 1.9) Ship.Sail = Sail.Full;
        else if (range < temperament.FightRange * 1.2 && Ship.Class.ReducedTurning > 1.2) Ship.Sail = Sail.Reduced;

        // Unlike you, they always wait for every gun.
        if (Ship.Ready && range < Math.Min(temperament.HoldFireBeyond, Reach(Ship.Shot)) && world.Bears(Ship, enemy)) world.Fire(Ship, enemy);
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
    /// <summary>The nearer heading that points a side straight at where the target will be.</summary>
    public static double LineUp(World world, Ship ship, Ship target)
    {
        var bearing = (Gunnery.Lead(ship.Position, target, 0, world.Tuning.Gunnery.Shots[ship.Shot].Speed) - ship.Position).Bearing;
        return Angles.Between(bearing - 90, ship.Heading) < Angles.Between(bearing + 90, ship.Heading) ? bearing - 90 : bearing + 90;
    }

    /// <summary>False when turning to fire would only let a running target draw ahead.</summary>
    public static bool WellPlaced(Ship ship, Ship target) =>
        Angles.Between((ship.Position - target.Position).Bearing, target.Heading) <= 140 || target.Speed <= ship.Speed * 0.6;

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
            var meet = target.Position + Vec2.FromBearing(target.Heading, target.Speed * Math.Min(10, distance / ship.Class.Speed));
            return BestHeading(world, ship, (meet - ship.Position).Bearing);
        }

        // A stern chase brings no guns to bear, so draw level with a ship that is running before turning to fire.
        var astern = Angles.Wrap180((ship.Position - target.Position).Bearing - target.Heading);
        if (Math.Abs(astern) > 125 && target.Speed > ship.Speed * 0.6)
        {
            var abeam = target.Position + Vec2.FromBearing(target.Heading + (astern < 0 ? -90 : 90), range * 0.6) + Vec2.FromBearing(target.Heading, target.Speed * 4);
            return BestHeading(world, ship, (abeam - ship.Position).Bearing);
        }

        const double ahead = 3;
        var arc = world.Tuning.Gunnery.AimHelp;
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

            // Closing matters most from far away, and lining up loaded guns matters most up close.
            var bearing = 1 - Math.Max(0, Math.Abs(Math.Abs(off) - 90) - arc * 0.4) / 90;
            var score = bearing * near * (0.5 + 0.5 * ship.Loaded / Math.Max(1, ship.Guns)) * 1.8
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
