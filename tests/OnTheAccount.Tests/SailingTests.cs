using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class SailingTests
{
    private const double NorthWind = 0;

    public static TheoryData<string> AllShips => [.. GameData.Ships.Keys];

    private static World Launch(string ship, double heading, SeaData? sea = null, Vec2 at = default)
    {
        // Gusts are random, so leave them out of measurements.
        var tuning = GameData.Tuning with { Wind = GameData.Tuning.Wind with { Gusts = 0 } };
        var world = new World(tuning, sea ?? GameData.EmptySea, seed: 1);
        world.AddShip(GameData.Ships[ship], at, heading);
        world.Step(new Command.SetClock(ClockSpeed.Engagement), new Command.HoldWind(NorthWind, 1));
        return world;
    }

    private static void Run(World world, double seconds)
    {
        for (var i = 0; i < seconds * World.TicksPerSecond; i++) world.Step();
    }

    private static double SettledSpeed(string ship, double heading)
    {
        var world = Launch(ship, heading);
        Run(world, 60);
        return world.Ships[0].Speed;
    }

    private static double TurningRadius(string ship, Sail sail)
    {
        var world = Launch(ship, 90);
        world.Step(new Command.SetSail(0, sail));
        Run(world, 40);
        world.Step(new Command.SetHelm(0, 1));
        double west = double.MaxValue, east = double.MinValue, turned = 0;

        // One full circle. A ship goes faster on one side of it than the other, so more would drift.
        for (var i = 0; turned < 360 && i < 200 * World.TicksPerSecond; i++)
        {
            world.Step();
            turned += world.Ships[0].TurnSpeed * World.TickSeconds;
            west = Math.Min(west, world.Ships[0].Position.X);
            east = Math.Max(east, world.Ships[0].Position.X);
        }

        return (east - west) / 2;
    }

    /// <summary>
    /// The 2004 game's own table, in the knots it shows for an undamaged ship under full sail in the usual wind.
    /// One of its knots is 1.613 m/s here, and a set of full sails is worth 1.5 × 1.25 of the figure in the table.
    /// </summary>
    [Theory]
    [InlineData("sloop", 33.75, 3), InlineData("sloop", 56.25, 4), InlineData("sloop", 78.75, 6), InlineData("sloop", 112.5, 7), InlineData("sloop", 168.75, 5)]
    [InlineData("brigantine", 33.75, 2), InlineData("brigantine", 56.25, 4), InlineData("brigantine", 78.75, 5), InlineData("brigantine", 101.25, 6), InlineData("brigantine", 180, 6)]
    [InlineData("merchantman", 33.75, 2), InlineData("merchantman", 56.25, 3), InlineData("merchantman", 101.25, 5), InlineData("merchantman", 123.75, 6), InlineData("merchantman", 180, 6)]
    public void Ships_make_the_speeds_they_make_in_2004(string ship, double offWind, double knots) =>
        Assert.InRange(SettledSpeed(ship, offWind) / (knots * 1.5 * 1.25 * 1.613), 0.99, 1.01);

    [Theory]
    [InlineData("war_canoe", 101.25, 56.25, .625)]
    [InlineData("trade_galleon", 146.25, 78.75, .5)]
    [InlineData("war_galleon", 123.75, 78.75, .667)]
    public void Published_hull_curves_match_sailing_in_the_ordinary_breeze(string kind, double best, double heading, double share)
    {
        var rules = GameData.Rules;
        var ship = rules.Ships[kind];
        var article = Assert.IsType<EncyclopediaArticle>(EncyclopediaBook.Build(rules).Find($"ship:{kind}"));
        Assert.Contains(article.Paragraphs, line => line.Contains($"{best:0.##}°"));
        Assert.Equal(share, ship.WindShare(heading), 6);
        Assert.InRange(SettledSpeed(kind, best), ship.Speed * .99, ship.Speed * 1.01);
        Assert.InRange(SettledSpeed(kind, heading), ship.Speed * share * .99, ship.Speed * share * 1.01);
    }

    [Theory, MemberData(nameof(AllShips))]
    public void A_ship_pointed_at_the_wind_is_driven_back_until_her_head_falls_off(string ship)
    {
        var world = Launch(ship, 5);
        Run(world, 1);
        if (GameData.Ships[ship].WindCurve[0] > 0)
        {
            Assert.True(world.Ships[0].Speed > 0, "pinnaces have oars and go straight at it");
            return;
        }

        Assert.True(world.Ships[0].Speed < 0 && world.Ships[0].InIrons);
        Assert.True(world.Ships[0].Position.Z > 0, "she should drift downwind");
        Run(world, 30);
        Assert.False(world.Ships[0].InIrons);
        Assert.InRange(world.Ships[0].Heading, 22, 90);
    }

    [Theory, MemberData(nameof(AllShips))]
    public void Nothing_moves_in_a_calm(string ship)
    {
        var world = Launch(ship, 0);
        world.Step(new Command.HoldWind(NorthWind, 0));
        Run(world, 30);
        Assert.InRange(world.Ships[0].Position.Length, 0, 1);
    }

    [Theory, MemberData(nameof(AllShips))]
    public void Any_ship_can_turn_out_of_any_heading(string ship)
    {
        for (var heading = 0; heading < 360; heading += 15)
        {
            var world = Launch(ship, heading);
            // Steer for the nearer side, square to the wind.
            for (var i = 0; i < 40 * World.TicksPerSecond; i++)
            {
                var now = world.Ships[0].Heading;
                var goal = now < 180 ? 90 : 270;
                world.Step(new Command.SetHelm(0, Angles.Wrap180(goal - now) / 10));
            }

            Assert.True(world.Ships[0].Speed > world.Ships[0].Class.Speed * 0.4, $"stuck from heading {heading}");
        }
    }

    [Theory, MemberData(nameof(AllShips))]
    public void Any_ship_can_work_its_way_upwind(string ship)
    {
        var world = Launch(ship, 60);
        for (var i = 0; i < 300 * World.TicksPerSecond; i++)
        {
            var goal = i / (60 * World.TicksPerSecond) % 2 == 0 ? 60 : 300;
            world.Step(new Command.SetHelm(0, Angles.Wrap180(goal - world.Ships[0].Heading) / 10));
        }

        Assert.True(world.Ships[0].Position.Z < -100, $"only reached {world.Ships[0].Position}");
    }

    [Fact]
    public void A_merchantman_outruns_a_sloop_only_straight_downwind()
    {
        Assert.True(SettledSpeed("sloop", 110) > SettledSpeed("merchantman", 110) * 1.25);
        Assert.True(SettledSpeed("sloop", 168.75) < SettledSpeed("merchantman", 168.75) * 0.9);
    }

    [Fact]
    public void Smaller_ships_turn_tighter_and_sooner()
    {
        static double SecondsToReverse(string ship)
        {
            var world = Launch(ship, 90);
            Run(world, 40);
            var ticks = 0;
            for (; Angles.Between(world.Ships[0].Heading, 270) > 5; ticks++) world.Step(new Command.SetHelm(0, 1));
            return ticks * World.TickSeconds;
        }

        string[] order = ["sloop", "brigantine", "merchantman"];
        var radii = order.Select(s => TurningRadius(s, Sail.Full)).ToArray();
        var times = order.Select(SecondsToReverse).ToArray();
        var seen = $"radii {string.Join(" ", radii.Select(r => $"{r:0}"))}, seconds {string.Join(" ", times.Select(t => $"{t:0.0}"))}";

        for (var i = 1; i < order.Length; i++)
        {
            Assert.True(radii[i] > radii[i - 1] * 1.05, seen);
            Assert.True(times[i] > times[i - 1] * 1.1, seen);
        }
    }

    /// <summary>What 2004's own formulas settle at on a ship's best heading, in degrees a second.</summary>
    [Theory]
    [InlineData("sloop", 25.4, 27.7), InlineData("brigantine", 21.9, 24.2), InlineData("merchantman", 14.8, 16.4)]
    public void Ships_turn_as_fast_as_in_2004(string ship, double full, double reduced)
    {
        double Steady(Sail sail)
        {
            // The same wind on every heading, so the turn can settle.
            var steady = GameData.Ships[ship] with { WindCurve = [.. ShipClass.CurveAngles.Select(_ => 1.0)] };
            var world = new World(GameData.Tuning with { Wind = GameData.Tuning.Wind with { Gusts = 0 } }, GameData.EmptySea, 1);
            world.AddShip(steady, default, 90);
            world.Step(new Command.SetClock(ClockSpeed.Engagement), new Command.HoldWind(NorthWind, 1), new Command.SetSail(0, sail), new Command.SetHelm(0, 1));
            Run(world, 60);
            return world.Ships[0].TurnSpeed;
        }

        Assert.InRange(Steady(Sail.Full), full - 0.3, full + 0.3);
        Assert.InRange(Steady(Sail.Reduced), reduced - 0.3, reduced + 0.3);
    }

    [Theory, MemberData(nameof(AllShips))]
    public void Reduced_sail_turns_in_much_less_room(string ship) =>
        Assert.InRange(TurningRadius(ship, Sail.Reduced) / TurningRadius(ship, Sail.Full), 0.45, 0.8);

    [Theory, MemberData(nameof(AllShips))]
    public void Running_ashore_never_traps_a_ship(string ship)
    {
        var sea = new SeaData
        {
            Radius = 5000,
            Islands = [new() { Name = "Test", X = 0, Z = 300, Radius = 150, Roughness = 0.4, Height = 10, Shoal = 60 }],
        };
        var world = Launch(ship, 180, sea);
        Run(world, 60); // straight downwind onto the beach
        Assert.True(sea.Islands[0].DistanceFromShore(world.Ships[0].Position) > 0);

        for (var i = 0; i < 90 * World.TicksPerSecond; i++)
            world.Step(new Command.SetHelm(0, Angles.Wrap180(70 - world.Ships[0].Heading) / 10));
        Assert.True(sea.Islands[0].DistanceFromShore(world.Ships[0].Position) > 60, "still aground");
    }
}
