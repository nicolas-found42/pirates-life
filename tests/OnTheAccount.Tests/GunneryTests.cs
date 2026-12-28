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
    public void Each_side_reloads_on_its_own_and_only_the_facing_side_fires()
    {
        var world = Face(100);
        var me = world.Ships[0];
        world.Step(new Command.Fire());
        Assert.True(me.Battery(Side.Starboard).Load < 0.1);
        Assert.True(me.Battery(Side.Port).Ready);
        Assert.Equal(me.Class.Guns / 2, me.Tally.Balls);

        // Nothing loaded faces her now, so a second order does nothing.
        world.Step(new Command.Fire());
        Assert.Equal(1, me.Tally.Broadsides);
        Wait(world, Guns.Shots[Shot.Round].ReloadSeconds + 0.1);
        Assert.True(me.Battery(Side.Starboard).Ready);
    }

    [Fact]
    public void Changing_shot_waits_for_the_next_load()
    {
        var world = Face(100);
        var me = world.Ships[0];
        world.Step(new Command.LoadShot(0, Shot.Chain));
        Assert.Equal(Shot.Round, me.Battery(Side.Starboard).Loaded);
        world.Step(new Command.Fire());
        Assert.Equal(me.Class.Guns / 2, me.Tally.Fired[Shot.Round]);
        Wait(world, 10);
        Assert.Equal(Shot.Chain, me.Battery(Side.Starboard).Loaded);
        Assert.Equal(Shot.Round, me.Battery(Side.Port).Loaded);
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
    public void Close_and_raking_shots_do_more()
    {
        var beamFar = PerHit(250, 0);
        var beamClose = PerHit(50, 0);
        Assert.True(beamClose > beamFar * 1.5, $"close {beamClose}, far {beamFar}");
        // Heading 90 shows us her stern and 270 her bow.
        Assert.True(PerHit(50, 90) > beamClose * 1.5);
        Assert.True(PerHit(50, 270) > beamClose * 1.5);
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
