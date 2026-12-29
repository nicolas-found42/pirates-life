using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class GunneryTests
{
    private static readonly GunneryTuning Guns = GameData.Tuning.Gunnery;

    /// <summary>A sloop and a merchantman to the east of it, in battle and unable to sail away.</summary>
    private static World Face(double apart, double herHeading = 0, ulong seed = 1)
    {
        var world = new World(GameData.Tuning, GameData.EmptySea, seed);
        world.AddShip(GameData.Ships["sloop"], default, 0);
        world.AddShip(GameData.Ships["merchantman"], new Vec2(apart, 0), herHeading);
        world.Step(new Command.HoldWind(0, 0), new Command.CutClock(true), new Command.Engage(1, WithGunfire: false));
        return world;
    }

    private static void Wait(World world, double seconds)
    {
        for (var i = 0; i < seconds * World.TicksPerSecond; i++) world.Step();
    }

    [Fact]
    public void One_crew_serves_both_sides_and_the_last_guns_load_fastest()
    {
        var world = Face(100);
        var me = world.Ships[0];
        world.Step(new Command.Fire());
        Assert.Equal(1, me.Tally.Balls);
        Assert.True(world.Firing(me));
        Assert.InRange(me.Loaded, 0, 0.01);
        var sinceOpening = World.TickSeconds;
        for (var tick = 0; tick < World.TicksPerSecond && world.Firing(me); tick++)
        {
            world.Step();
            sinceOpening += World.TickSeconds;
        }
        Assert.Equal(me.Class.Guns / 2, me.Tally.Balls);
        Assert.False(world.Firing(me));

        // Reloading began at the opening cannon. At three quarters, 9/16 of the guns are ready.
        var full = Guns.SecondsToLoad / me.Hands(Guns);
        Assert.Equal(me.Guns * Math.Pow(sinceOpening / full, 2), me.Loaded, 10);
        Wait(world, full * 0.75 - sinceOpening);
        Assert.InRange(me.Loaded, me.Guns * 0.54, me.Guns * 0.58);
        var before = me.Tally.Balls;
        world.Step(new Command.Fire());
        for (var tick = 0; tick < World.TicksPerSecond && me.Tally.Balls < before + 3; tick++) world.Step();
        Assert.Equal(3, me.Tally.Balls - before);

        Wait(world, full - 0.1);
        Assert.False(me.Ready);
        Wait(world, 0.2);
        Assert.True(me.Ready);
    }

    /// <summary>A sloop of 2004 loads 12 guns in 192 ticks of 31 ms.</summary>
    [Theory, InlineData("sloop", 5.95), InlineData("brigantine", 6.05), InlineData("merchantman", 6.01)]
    public void A_full_crew_loads_as_fast_as_in_2004(string ship, double seconds)
    {
        var world = new World(GameData.Tuning, GameData.EmptySea, 1);
        var me = world.AddShip(GameData.Ships[ship], default, 0);
        Assert.Equal(seconds, Guns.SecondsToLoad / me.Hands(Guns), 1);
    }

    [Fact]
    public void Changing_shot_takes_no_time()
    {
        var world = Face(70);
        var me = world.Ships[0];
        world.Step(new Command.LoadShot(0, Shot.Grape), new Command.Fire());
        Assert.Equal(1, me.Tally.Fired[Shot.Grape]);
        Wait(world, 0.5);
        Assert.Equal(me.Class.Guns / 2, me.Tally.Fired[Shot.Grape]);
    }

    [Fact]
    public void A_broadside_rolls_along_its_original_side_with_the_opening_shot_type()
    {
        var world = Face(120);
        var me = world.Player;
        var her = world.Ships[1];
        world.Step(new Command.Fire());
        var opening = Assert.Single(world.Events.OfType<WorldEvent.CannonDischarged>());
        Assert.Equal(Side.Starboard, opening.Side);
        var discharges = new List<(long Tick, WorldEvent.CannonDischarged Gun)> { (world.Tick, opening) };

        // The target crosses to port. The next shot selection is chain, but these guns are already loaded.
        me.MoveTo(new Vec2(0, 30), 0, 0);
        her.MoveTo(new Vec2(-120, 30), 0, 0);
        for (var tick = 0; tick < World.TicksPerSecond; tick++)
        {
            world.Step(new Command.LoadShot(0, Shot.Chain), new Command.Fire());
            discharges.AddRange(world.Events.OfType<WorldEvent.CannonDischarged>().Select(gun => (world.Tick, gun)));
        }

        Assert.Equal(me.Class.Guns / 2, discharges.Count);
        Assert.Equal(discharges.Count, discharges.Select(gun => gun.Tick).Distinct().Count());
        Assert.All(discharges.Skip(1), gun =>
        {
            Assert.Equal(Side.Starboard, gun.Gun.Side);
            Assert.Equal(Shot.Round, gun.Gun.Shot);
            Assert.InRange(gun.Gun.Position.Z, 20, 45);
        });
        Assert.All(world.Balls, ball => Assert.True(ball.Velocity.X > 0));
        Assert.Equal(1, me.Tally.Broadsides);
        Assert.Equal(discharges.Count, me.Tally.Fired[Shot.Round]);
        Assert.Equal(0, me.Tally.Fired[Shot.Chain]);
        Assert.Equal(Shot.Chain, me.Shot);
    }

    [Theory]
    [InlineData("struck")]
    [InlineData("guns")]
    [InlineData("removed")]
    [InlineData("engagement")]
    public void Cancelling_a_broadside_does_not_count_or_fire_the_remaining_guns(string outcome)
    {
        var world = Face(120);
        var me = world.Player;
        var her = world.Ships[1];
        world.Step(new Command.Fire());
        Assert.Equal(1, me.Tally.Balls);
        switch (outcome)
        {
            case "struck": me.Fate = Fate.Struck; break;
            case "guns": me.Fit(guns: 2); break;
            case "removed": world.Remove(her); break;
            case "engagement": world.EndEngagement(); break;
        }

        Wait(world, 1);
        Assert.Equal(1, me.Tally.Balls);
        Assert.Equal(1, me.Tally.Broadsides);
    }

    [Fact]
    public void Nobody_loads_while_the_sails_are_being_worked()
    {
        var world = Face(100);
        var me = world.Ships[0];
        world.Step(new Command.Fire(), new Command.SetSail(0, Sail.Reduced));
        Wait(world, GameData.Tuning.Sailing.ReduceSailWork * me.Class.MinCrew / (me.Crew + 1) - 0.1);
        Assert.True(me.ChangingSail);
        Assert.Equal(0, me.Loaded);
        Wait(world, 2);
        Assert.True(me.Loaded > 0);
    }

    [Fact]
    public void A_gun_can_train_on_the_stern_when_the_centre_is_beyond_traverse()
    {
        var world = Face(100);
        var me = world.Player;
        var her = world.Ships[1];
        her.MoveTo(new Vec2(100, -25), 0, 0);
        var steadyGuns = Guns with { Spread = 0, UnaimedSpread = 0 };
        world.Step(new Command.SetTuning(GameData.Tuning with { Gunnery = steadyGuns }));

        Assert.True(world.Bears(me, her));
        Assert.True(world.Fire(me, her));
        var first = Assert.Single(world.Balls);
        Assert.True(Angles.Between((her.Position - first.Position).Bearing, 90) > steadyGuns.AimHelp);
        var stern = Gunnery.Lead(first.Position, her, -0.4, steadyGuns.Shots[Shot.Round].Speed);
        Assert.Equal((stern - first.Position).Bearing, first.Velocity.Bearing, 6);
        Assert.InRange(Angles.Between(first.Velocity.Bearing, 90), 1, steadyGuns.AimHelp);
    }

    [Fact]
    public void Guns_fire_straight_out_even_when_she_is_not_there()
    {
        // She is dead ahead, so a broadside goes nowhere near her.
        var world = new World(GameData.Tuning, GameData.EmptySea, 1);
        world.AddShip(GameData.Ships["sloop"], default, 0);
        world.AddShip(GameData.Ships["merchantman"], new Vec2(0, -100), 0);
        world.Step(new Command.HoldWind(0, 0), new Command.CutClock(true), new Command.Engage(1, false));
        Assert.False(world.Bears(world.Ships[0], world.Ships[1]));
        world.Step(new Command.Fire());
        Wait(world, 4);
        Assert.Equal((6, 0), (world.Ships[0].Tally.Balls, world.Ships[0].Tally.Hits));
    }

    [Fact]
    public void Chain_carries_half_as_far_as_round_and_grape_a_third()
    {
        double Reach(Shot shot) => Guns.Shots[shot].Range;
        Assert.Equal(Reach(Shot.Round) / 2, Reach(Shot.Chain));
        Assert.Equal(Reach(Shot.Round) / 3, Reach(Shot.Grape));
    }

    [Fact]
    public void Each_ball_harms_one_thing()
    {
        var world = Face(60);
        var her = world.Ships[1];
        var (hull, sails, guns, crew) = (her.Hull, her.Sails, her.Guns, her.Crew);
        for (var i = 0; i < 60 * 30 && her.Fate == Fate.Afloat; i++)
        {
            world.Step(new Command.Fire());
            var hits = world.Events.Count(e => e is WorldEvent.BallHit);
            var harmed = new[] { her.Hull < hull, her.Sails < sails, her.Guns < guns, her.Crew < crew }.Count(h => h);
            Assert.True(harmed <= hits, $"{harmed} things harmed by {hits} balls");
            (hull, sails, guns, crew) = (her.Hull, her.Sails, her.Guns, her.Crew);
        }

        Assert.True(world.Ships[0].Tally.Hits > 10);
    }

    /// <summary>In 2004 each hit rolls one of five results, and these are how many of the five go to each.</summary>
    [Theory]
    [InlineData(Shot.Round, 1, 1, 2, 1), InlineData(Shot.Chain, 0, 3, 0, 1), InlineData(Shot.Grape, 0, 1, 0, 3)]
    public void Hits_harm_things_as_often_as_in_2004(Shot shot, int hull, int sails, int guns, int crew)
    {
        var hits = 0;
        var harmed = new int[4];
        for (ulong seed = 1; seed <= 400; seed++)
        {
            var world = Face(70, seed: seed);
            var her = world.Ships[1];
            world.Step(new Command.PrepareGuns(0, shot), new Command.Fire());
            for (var i = 0; i < 60 * 3; i++)
            {
                var was = (her.Hull, her.Sails, her.Guns, her.Crew);
                world.Step();
                var now = world.Events.Count(e => e is WorldEvent.BallHit);
                if (now != 1) continue; // two at once can't be told apart
                hits++;
                if (her.Hull < was.Hull) harmed[0]++;
                if (her.Sails < was.Sails) harmed[1]++;
                if (her.Guns < was.Guns) harmed[2]++;
                if (her.Crew < was.Crew) harmed[3]++;
            }
        }

        Assert.True(hits > 700, $"only {hits} hits");
        int[] expected = [hull, sails, guns, crew];
        for (var i = 0; i < 4; i++) Assert.InRange(harmed[i] / (double)hits, expected[i] / 5.0 - 0.06, expected[i] / 5.0 + 0.06);
    }

    /// <summary>As in 2004, a ball that reaches you and has no luck is spent. It must not try again on the next tick.</summary>
    [Fact]
    public void Her_luck_counts_once_for_each_ball_that_reaches_you()
    {
        static double Accuracy(double luck)
        {
            double hits = 0, balls = 0;
            for (ulong seed = 1; seed <= 150; seed++)
            {
                var world = Face(70, seed: seed);
                world.AddCaptain(world.Ships[1], Behaviour.Trader, GameData.Temperaments["hunter"]);
                world.Step(new Command.SetTuning(GameData.Tuning with { Gunnery = Guns with { EnemyLuck = luck } }));
                Wait(world, 15);
                (hits, balls) = (hits + world.Ships[1].Tally.Hits, balls + world.Ships[1].Tally.Balls);
            }

            Assert.True(balls > 1000, $"only {balls} balls");
            return hits / balls;
        }

        Assert.InRange(Accuracy(0.375) / Accuracy(1), 0.32, 0.43);
    }

    [Fact]
    public void Raking_and_close_range_do_more_only_when_the_dials_say_so()
    {
        static double PerHit(double herHeading, double apart, GunneryTuning guns)
        {
            double hull = 0, hits = 0;
            for (ulong seed = 1; seed <= 250; seed++)
            {
                var world = Face(apart, herHeading, seed);
                world.Step(new Command.SetTuning(GameData.Tuning with { Gunnery = guns }), new Command.Fire());
                Wait(world, 3);
                hull += world.Ships[0].Tally.Hull;
                hits += world.Ships[0].Tally.Hits;
            }

            return hull / hits;
        }

        var hullOnly = Guns with { Shots = new(Guns.Shots) { [Shot.Round] = Guns.Shots[Shot.Round] with { Sails = 0, Guns = 0, Crew = 0 } } };
        var plain = PerHit(0, 50, hullOnly);
        Assert.InRange(PerHit(90, 50, hullOnly) / plain, 0.9, 1.1);
        Assert.InRange(PerHit(90, 50, hullOnly with { RakeBonus = 2 }) / plain, 1.8, 2.2);
        Assert.InRange(PerHit(0, 50, hullOnly with { CloseBonus = 2 }) / plain, 1.8, 2.2);
    }

    [Fact]
    public void Hits_to_sink_and_dismast_mean_what_they_say()
    {
        foreach (var shipClass in GameData.Ships.Values)
        {
            var guns = Guns with { Shots = new(Guns.Shots) { [Shot.Round] = Guns.Shots[Shot.Round] with { Sails = 0, Guns = 0, Crew = 0 } } };
            double hull = 0, hits = 0;
            for (ulong seed = 1; seed <= 300; seed++)
            {
                var world = new World(GameData.Tuning with { Gunnery = guns }, GameData.EmptySea, seed);
                world.AddShip(GameData.Ships["sloop"], default, 0);
                world.AddShip(shipClass, new Vec2(70, 0), 0);
                world.Step(new Command.HoldWind(0, 0), new Command.CutClock(true), new Command.Engage(1, false));
                world.Step(new Command.Fire());

                // Only the first hits count, because nobody can lose more hull than she has left.
                for (var i = 0; i < 60 * 3 && world.Ships[0].Tally.Hits == 0; i++) world.Step();
                (hull, hits) = (hull + world.Ships[0].Tally.Hull, hits + world.Ships[0].Tally.Hits);
            }

            Assert.InRange(hull / hits * shipClass.Hull, 0.9, 1.1);
        }
    }

    [Fact]
    public void Reduced_sail_takes_less_sail_damage()
    {
        double Lost(Sail sail)
        {
            double lost = 0;
            for (ulong seed = 1; seed <= 100; seed++)
            {
                var world = Face(70, seed: seed);
                world.Step(new Command.SetSail(1, sail));
                Wait(world, 5);
                world.Step(new Command.PrepareGuns(0, Shot.Chain), new Command.Fire());
                Wait(world, 3);
                lost += 1 - world.Ships[1].Sails;
            }

            return lost;
        }

        Assert.InRange(Lost(Sail.Reduced) / Lost(Sail.Full), 0.35, 0.65);
    }

    [Fact]
    public void A_dismasted_ship_strikes_and_must_then_be_collected()
    {
        var world = new World(Duel.ForBattle(GameData.Tuning), GameData.EmptySea, 1);
        world.AddShip(GameData.Ships["sloop"], default, 0);
        var her = world.AddShip(GameData.Ships["merchantman"], new Vec2(100, 0), 0);
        world.Step(new Command.HoldWind(0, 0), new Command.CutClock(true), new Command.Engage(1, false), new Command.LoadShot(0, Shot.Chain));
        for (var i = 0; i < 60 * 200 && !her.Dismasted; i++) world.Step(new Command.Fire());
        Assert.True(her.Dismasted);

        world.AddCaptain(her, Behaviour.Trader, GameData.Temperaments["hunter"]);
        Wait(world, 2);
        Assert.Equal(Fate.Struck, her.Fate);
        Assert.NotNull(world.Engagement); // too far away to be taken yet

        world.Step(new Command.HoldWind(270, 1));
        for (var i = 0; i < 60 * 60 && world.Engagement is not null; i++)
            world.Step(new Command.SetHelm(0, Angles.Wrap180((her.Position - world.Ships[0].Position).Bearing - world.Ships[0].Heading) / 12));
        Assert.Null(world.Engagement);
        Assert.InRange((her.Position - world.Ships[0].Position).Length, 0, GameData.Tuning.Engagement.TakeRange);
    }

    /// <summary>Fires one kind of shot at her for a while in a calm, then measures how fast she sails.</summary>
    private static (double Speed, Ship Her) SailAfter(Shot shot, double seconds)
    {
        var world = Face(70);
        world.Step(new Command.PrepareGuns(0, shot));
        for (var i = 0; i < seconds * World.TicksPerSecond; i++) world.Step(new Command.Fire());
        world.Step(new Command.HoldWind(270, 1));
        Wait(world, 15);
        return (world.Ships[1].Speed, world.Ships[1]);
    }

    [Fact]
    public void Damage_slows_a_ship_and_its_guns()
    {
        var (sound, fresh) = SailAfter(Shot.Chain, 0);
        var (slowed, _) = SailAfter(Shot.Chain, 40);
        Assert.True(slowed < sound * 0.85, $"{slowed} against {sound}");

        var (_, thinned) = SailAfter(Shot.Grape, 40);
        Assert.True(thinned.Hands(Guns) < fresh.Hands(Guns) * 0.9);
    }

    [Fact]
    public void A_broken_hull_sinks_and_ends_the_fight()
    {
        var world = Face(60);
        var her = world.Ships[1];
        for (var i = 0; i < 60 * 300 && world.Engagement is not null; i++) world.Step(new Command.Fire());
        Assert.Equal(Fate.Sunk, her.Fate);
        Assert.Null(world.Engagement);
    }

    [Theory, InlineData(0), InlineData(30), InlineData(-30), InlineData(90)]
    public void Ships_that_touch_do_not_lock_together(double herHeading)
    {
        var world = new World(GameData.Tuning, GameData.EmptySea, 1);
        world.AddShip(GameData.Ships["sloop"], default, 0);
        var her = world.AddShip(GameData.Ships["merchantman"], new Vec2(12, 5), herHeading);
        world.AddCaptain(her, Behaviour.Trader, GameData.Temperaments["proud"]);
        world.Step(new Command.HoldWind(200, 1), new Command.CutClock(true), new Command.Engage(1, false));
        var stuck = 0;
        for (var i = 0; i < 60 * 40; i++)
        {
            world.Step();
            if ((world.Ships[0].Position - her.Position).Length < 25) stuck++;
        }

        // She starts from a standstill and turns slowly, while the sloop keeps driving into her.
        Assert.True(stuck < 60 * 20, $"held together for {stuck / 60} s");
        Assert.True(her.Tally.Broadsides > 0, "she never fired");
    }

    [Fact]
    public void Ships_do_not_pass_through_each_other()
    {
        var world = new World(GameData.Tuning, GameData.EmptySea, 1);
        world.AddShip(GameData.Ships["sloop"], default, 90);
        world.AddShip(GameData.Ships["merchantman"], new Vec2(120, 0), 270);
        world.Step(new Command.HoldWind(0, 1), new Command.CutClock(true), new Command.Engage(1, false));
        for (var i = 0; i < 60 * 40; i++)
        {
            world.Step();
            Assert.True((world.Ships[0].Position - world.Ships[1].Position).Length > 5, $"overlapping at tick {i}");
        }
    }
}
