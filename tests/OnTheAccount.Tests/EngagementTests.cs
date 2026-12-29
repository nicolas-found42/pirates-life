using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class EngagementTests
{
    private static readonly SeaData Narrows = GameData.Seas["narrows"];

    private static World Meet(double apart, bool cut, SeaData? sea = null)
    {
        var world = new World(GameData.Tuning, sea ?? GameData.EmptySea, seed: 3);
        world.AddShip(GameData.Ships["sloop"], default, 0);
        world.AddShip(GameData.Ships["merchantman"], new Vec2(apart, 0), 0);
        world.AddCaptain(world.Ships[1], Behaviour.Trader, new Vec2(apart, -3000));
        world.Step(new Command.CutClock(cut));
        for (var i = 0; i < 120; i++) world.Step();
        return world;
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Nothing_jumps_when_the_pace_changes(bool cut)
    {
        var world = Meet(200, cut);
        var top = world.Ships.Max(s => s.Class.Speed) * 1.8 * GameData.Tuning.Sailing.TravelSpeed * World.TickSeconds;
        var day = world.Day;
        for (var i = 0; i < 60 * 60; i++)
        {
            var before = world.Ships.Select(s => (s.Position, s.Heading)).ToArray();
            // Start, break off and start again while watching every tick.
            if (i == 60) world.Step(new Command.Engage(1, WithGunfire: true));
            else if (i == 1200) world.Step(new Command.SetClock(ClockSpeed.Travel));
            else world.Step();

            for (var s = 0; s < 2; s++)
            {
                Assert.True((world.Ships[s].Position - before[s].Position).Length <= top, $"ship {s} jumped at tick {i}");
                Assert.True(Angles.Between(world.Ships[s].Heading, before[s].Heading) < 2, $"ship {s} spun at tick {i}");
            }

            Assert.True(world.Day > day, "the calendar must always move forwards");
            day = world.Day;
        }
    }

    [Fact]
    public void Pace_eases_over_the_set_time_or_cuts_at_once()
    {
        var easing = Meet(200, cut: false);
        easing.Step(new Command.Engage(1, false));
        for (var i = 0; i < 28; i++) easing.Step();
        Assert.InRange(easing.BattlePace, 0.3, 0.7);
        for (var i = 0; i < 35; i++) easing.Step();
        Assert.Equal(1, easing.BattlePace);

        var cutting = Meet(200, cut: true);
        cutting.Step(new Command.Engage(1, false));
        Assert.Equal(1, cutting.BattlePace);
    }

    [Fact]
    public void Either_side_can_start_and_reach_matters()
    {
        var far = Meet(700, cut: false);
        far.Step(new Command.Engage(1, false));
        Assert.Null(far.Engagement);

        var world = new World(GameData.Tuning, GameData.EmptySea, seed: 3);
        world.AddShip(GameData.Ships["merchantman"], default, 0);
        world.AddShip(GameData.Ships["brigantine"], new Vec2(600, 300), 0);
        world.AddCaptain(world.Ships[1], Behaviour.Raider);
        for (var i = 0; i < 60 * 60 && world.Engagement is null; i++) world.Step();
        Assert.Same(world.Ships[1], world.Engagement?.StartedBy);
    }

    [Fact]
    public void Ends_only_after_staying_apart_and_can_start_again()
    {
        // Short distances keep the test quick. The rule is the same.
        var tuning = GameData.Tuning with { Engagement = GameData.Tuning.Engagement with { EscapeRange = 400, EscapeSeconds = 5, RestSeconds = 1 } };
        var world = new World(tuning, GameData.EmptySea, seed: 3);
        world.AddShip(GameData.Ships["sloop"], default, 170);
        world.AddShip(GameData.Ships["merchantman"], new Vec2(0, -300), 0);
        world.AddCaptain(world.Ships[1], Behaviour.Trader);

        for (var round = 0; round < 5; round++)
        {
            // Close in at travel pace, then turn away and leave.
            for (var i = 0; i < 60 * 120 && world.Engagement is null; i++)
            {
                var target = world.Ships[1].Position - world.Ships[0].Position;
                world.Step(new Command.SetHelm(0, Angles.Wrap180(Seamanship.BestHeading(world, world.Ships[0], target.Bearing) - world.Ships[0].Heading) / 12),
                    new Command.Engage(1, false));
            }

            Assert.NotNull(world.Engagement);
            var apart = 0;
            for (var i = 0; i < 60 * 180 && world.Engagement is not null; i++)
            {
                var away = world.Ships[0].Position - world.Ships[1].Position;
                var escape = world.Engagement.EscapeDistance(tuning.Engagement, world.Clearness);
                apart = away.Length > escape ? apart + 1 : 0;
                world.Step(new Command.SetHelm(0, Angles.Wrap180(Seamanship.BestHeading(world, world.Ships[0], away.Bearing) - world.Ships[0].Heading) / 12));
            }

            Assert.Null(world.Engagement);
            Assert.InRange(apart, 5 * 60 - 3, 5 * 60 + 3);
        }
    }

    [Fact]
    public void No_escape_delay_still_needs_distance()
    {
        var world = Meet(200, cut: true);
        var tuning = GameData.Tuning;
        world.Step(new Command.SetTuning(tuning with { Engagement = tuning.Engagement with { EscapeSeconds = 0 } }), new Command.Engage(1, false));
        for (var i = 0; i < 60; i++) world.Step();
        Assert.NotNull(world.Engagement);
    }

    [Fact]
    public void A_bystander_keeps_to_its_route_through_a_battle()
    {
        var world = Meet(200, cut: false, Narrows);
        var bystander = world.AddShip(GameData.Ships["sloop"], new Vec2(-300, 300), 0);
        var captain = world.AddCaptain(bystander, Behaviour.Trader, new Vec2(200, -300), new Vec2(-300, 400));
        world.Step(new Command.Engage(1, false));
        for (var i = 0; i < 60 * 240; i++)
        {
            world.Step();
            foreach (var island in Narrows.Islands)
                Assert.True(island.DistanceFromShore(bystander.Position) > 0, "ran aground");
        }

        Assert.True(captain.Arrivals >= 1);
        Assert.DoesNotContain(bystander, world.Engagement?.Opponents ?? []);
    }
}
