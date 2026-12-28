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
    public void One_crew_serves_both_sides_and_loads_gun_by_gun()
    {
        var world = Face(100);
        var me = world.Ships[0];
        world.Step(new Command.Fire());
        Assert.Equal(me.Class.Guns / 2, me.Tally.Balls);
        Assert.True(me.Loaded < 1, "firing one side should empty both");

        // Partway through, only what is loaded goes, and only from one side.
        Wait(world, Guns.SecondsPerGun * me.Guns / 2);
        Assert.InRange(me.Loaded, me.Guns * 0.4, me.Guns * 0.6);
        var before = me.Tally.Balls;
        world.Step(new Command.Fire());
        Assert.InRange(me.Tally.Balls - before, me.Guns / 4 - 1, me.Guns / 4 + 1);

        Wait(world, Guns.SecondsPerGun * me.Guns + 0.1);
        Assert.True(me.Ready);
    }

    [Fact]
    public void Changing_shot_takes_no_time()
    {
        var world = Face(70);
        var me = world.Ships[0];
        world.Step(new Command.LoadShot(0, Shot.Grape), new Command.Fire());
        Assert.Equal(me.Class.Guns / 2, me.Tally.Fired[Shot.Grape]);
    }

    [Fact]
    public void Nobody_loads_while_the_sails_are_being_worked()
    {
        var world = Face(100);
        var me = world.Ships[0];
        world.Step(new Command.Fire(), new Command.SetSail(0, Sail.Reduced));
        Wait(world, GameData.Tuning.Sailing.SailChangeSeconds - 0.2);
        Assert.True(me.ChangingSail);
        Assert.Equal(0, me.Loaded);
        Wait(world, 1);
        Assert.True(me.Loaded > 0);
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
    public void Chain_carries_half_as_far_as_round_and_grape_a_quarter()
    {
        double Reach(Shot shot) => Guns.Shots[shot].Range;
        Assert.Equal(Reach(Shot.Round) / 2, Reach(Shot.Chain));
        Assert.Equal(Reach(Shot.Round) / 4, Reach(Shot.Grape));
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

    [Theory]
    [InlineData(Shot.Round), InlineData(Shot.Chain), InlineData(Shot.Grape)]
    public void Each_shot_hurts_what_it_is_for(Shot shot)
    {
        double hull = 0, sails = 0, crew = 0;
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var world = Face(70, seed: seed);
            world.Step(new Command.PrepareGuns(0, shot), new Command.Fire());
            Wait(world, 2);
            var her = world.Ships[1];
            (hull, sails, crew) = (hull + 1 - her.Hull, sails + 1 - her.Sails, crew + 1 - her.CrewShare);
        }

        var most = Math.Max(hull, Math.Max(sails, crew));
        Assert.True(most > 0);
        Assert.Equal(most, shot switch { Shot.Round => hull, Shot.Chain => sails, _ => crew });
    }

    /// <summary>Average hull damage for each ball that hits.</summary>
    private static double PerHit(double apart, double herHeading)
    {
        double hull = 0, hits = 0;
        for (ulong seed = 1; seed <= 60; seed++)
        {
            var world = Face(apart, herHeading, seed);
            world.Step(new Command.Fire());
            Wait(world, 2.5);
            hull += world.Ships[0].Tally.Hull;
            hits += world.Ships[0].Tally.Hits;
        }

        return hull / hits;
    }

    [Fact]
    public void Raking_shots_do_more()
    {
        var beam = PerHit(50, 0);
        // Heading 90 shows us her stern and 270 her bow.
        Assert.InRange(PerHit(50, 90) / beam, Guns.RakeBonus * 0.8, Guns.RakeBonus * 1.25);
        Assert.InRange(PerHit(50, 270) / beam, Guns.RakeBonus * 0.8, Guns.RakeBonus * 1.25);
    }

    [Fact]
    public void Reduced_sail_takes_less_sail_damage()
    {
        double Lost(Sail sail)
        {
            double lost = 0;
            for (ulong seed = 1; seed <= 20; seed++)
            {
                var world = Face(70, seed: seed);
                world.Step(new Command.SetSail(1, sail));
                Wait(world, 5);
                world.Step(new Command.PrepareGuns(0, Shot.Chain), new Command.Fire());
                Wait(world, 2);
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
