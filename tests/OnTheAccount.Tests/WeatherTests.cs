using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class WeatherTests
{
    private static World Launch(string ship = "sloop", ulong seed = 3)
    {
        var world = new World(GameData.Tuning with { Wind = GameData.Tuning.Wind with { Gusts = 0 } }, GameData.EmptySea, seed, GameData.Weather);
        world.AddShip(GameData.Ships[ship], default, 0, ship);
        world.Step(new Command.HoldWind(90, 1));
        return world;
    }

    private static void Run(World world, double seconds, params Command[] each)
    {
        for (var i = 0; i < seconds * World.TicksPerSecond; i++) world.Step(each);
    }

    [Fact]
    public void Storms_gather_out_of_reach_and_can_be_seen_coming()
    {
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var world = Launch(seed: seed);
            while (world.Weather!.Storm is null) world.Step();
            var storm = world.Weather.Storm;
            var gap = (storm.Position - world.Player.Position).Length - storm.Radius;
            Assert.True(gap > GameData.Weather.Sight * 0.3, $"a storm gathered only {gap:0} m away");
        }
    }

    [Fact]
    public void A_storm_bearing_down_on_you_can_be_avoided()
    {
        double Harm(bool turns)
        {
            var world = Launch();
            world.Weather!.Brew(new Vec2(900, 0), GameData.Weather.StormRadius, 200);
            for (var i = 0; i < 80 * World.TicksPerSecond; i++)
            {
                // Heading straight for it, or turning across its path as soon as it is seen.
                var toStorm = world.Weather.Storm is { } storm ? (storm.Position - world.Player.Position).Bearing : 90;
                world.Step(new Command.SetHelm(0, Angles.Wrap180((turns ? 190 : Seamanship.BestHeading(world, world.Player, toStorm)) - world.Player.Heading) / 20));
            }

            return 1 - world.Player.Sails;
        }

        Assert.Equal(0, Harm(turns: true), 6);
        Assert.True(Harm(turns: false) > 0.1);
    }

    [Theory, InlineData("sloop"), InlineData("brigantine"), InlineData("merchantman")]
    public void Reduced_sail_is_the_better_choice_in_a_storm(string ship)
    {
        (double Sails, double Hull, double Metres) Ride(Sail sail)
        {
            var world = Launch(ship);
            world.Step(new Command.SetSail(0, sail), new Command.SetHelm(0, 0));
            world.Weather!.Brew(new Vec2(0, -200), 900, 300);
            var start = world.Player.Position;
            Run(world, 25);
            var state = (world.Player.Sails, world.Player.Hull);
            Run(world, 25);
            return (state.Sails, state.Hull, (world.Player.Position - start).Length);
        }

        var (full, reduced) = (Ride(Sail.Full), Ride(Sail.Reduced));
        Assert.True(reduced.Sails > full.Sails + 0.3 && reduced.Hull > full.Hull + 0.05, $"{full} against {reduced}");
        // And she gives up less than a tenth of the distance for it.
        Assert.True(reduced.Metres > full.Metres * 0.9, $"{full} against {reduced}");
    }

    [Fact]
    public void A_storm_blows_hardest_inside_and_only_helps_at_its_edge()
    {
        var world = Launch();
        world.Weather!.Brew(new Vec2(0, 0), 400, 300);
        var edge = new Vec2(330, 0);
        Assert.Equal(0, world.Weather.HarmAt(edge));
        Assert.True(world.Weather.WindAt(edge) > 1.3);
        Assert.True(world.Weather.HarmAt(default) > 0.9);
        Assert.Equal(1, world.Weather.WindAt(new Vec2(500, 0)));
    }

    [Fact]
    public void The_calendar_never_drifts_between_clock_speeds()
    {
        // Twenty minutes of travelling, fighting and pausing at random against sums done by hand.
        var world = new World(GameData.Tuning, GameData.EmptySea, 9, GameData.Weather);
        world.AddShip(GameData.Ships["sloop"], default, 90);
        world.Step(new Command.CutClock(true));
        var (random, travel, battle, clock) = (new SimRandom(4), 1L, 0L, ClockSpeed.Travel);
        for (var turn = 0; turn < 400; turn++)
        {
            clock = (ClockSpeed)(int)random.Range(0, 3);
            world.Step(new Command.SetClock(clock));
            var ticks = (int)random.Range(1, 360);
            for (var i = 1; i < ticks; i++) world.Step();
            if (clock == ClockSpeed.Travel) travel += ticks;
            if (clock == ClockSpeed.Engagement) battle += ticks;
        }

        var expected = travel * World.TickSeconds / GameData.Tuning.Clock.TravelSecondsPerDay + battle * World.TickSeconds / GameData.Tuning.Clock.EngagementSecondsPerDay;
        Assert.Equal(expected, world.Day, 6);
    }

    [Fact]
    public void Everything_that_follows_the_calendar_keeps_up_with_it()
    {
        // The rest of the world lives whole days, however the clock was running while they passed.
        var career = new Career(GameData.Rules, 21);
        career.State.Peace = double.MaxValue;
        career.LeavePort();
        var random = new SimRandom(8);
        for (var turn = 0; turn < 300 && career.AtSea; turn++)
        {
            var clock = (ClockSpeed)(int)random.Range(0, 3);
            for (var i = 0; i < 200 && career.AtSea; i++) career.Step(new Command.SetClock(clock));
            Assert.Equal((long)career.Day, career.State.Calendar);
            Assert.InRange(career.Day - career.State.Moved, 0, 0.11);
        }

        Assert.True(career.Day > 30);
    }

    [Fact]
    public void Night_comes_and_goes_and_shortens_sight()
    {
        var world = Launch();
        var (dark, light) = (0, 0);
        var least = 1.0;
        for (var i = 0; i < GameData.Weather.LightSeconds * World.TicksPerSecond; i++)
        {
            world.Step();
            if (world.Weather!.Darkness > 0.95) dark++;
            if (world.Weather.Darkness < 0.05) light++;
            if (world.Weather.Storm is null) least = Math.Min(least, world.Clearness);
        }

        var ticks = GameData.Weather.LightSeconds * World.TicksPerSecond;
        Assert.InRange(dark / ticks, GameData.Weather.NightShare - 0.17, GameData.Weather.NightShare);
        Assert.InRange(light / ticks, 0.55, 0.7);
        Assert.InRange(least, GameData.Weather.NightSight, GameData.Weather.NightSight + 0.02);
    }
}
