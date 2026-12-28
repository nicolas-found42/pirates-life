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

    [Theory, MemberData(nameof(AllShips))]
    public void No_ship_does_more_than_creep_into_the_wind(string ship)
    {
        foreach (var heading in (double[])[0, 10, 20, 340, 350])
            Assert.InRange(SettledSpeed(ship, heading) / GameData.Ships[ship].Speed, 0, 0.22);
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
    public void Each_ship_has_its_own_best_wind()
    {
        double Best(string ship) => Enumerable.Range(0, 37).Select(i => i * 5.0).MaxBy(a => SettledSpeed(ship, a));

        Assert.InRange(Best("sloop"), 105, 125);
        Assert.InRange(Best("brigantine"), 125, 145);
        Assert.InRange(Best("merchantman"), 150, 170);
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
            Assert.True(times[i] > times[i - 1] * 1.3, seen);
        }
    }

    [Fact]
    public void Reduced_sail_helps_big_ships_turn_and_hardly_helps_a_sloop()
    {
        static double TurnsFaster(string ship)
        {
            static double Rate(string ship, Sail sail)
            {
                var world = Launch(ship, 120);
                world.Step(new Command.SetSail(0, sail));
                Run(world, 30);
                world.Step(new Command.SetHelm(0, 1));
                Run(world, 3);
                return world.Ships[0].TurnSpeed;
            }

            return Rate(ship, Sail.Reduced) / Rate(ship, Sail.Full);
        }

        Assert.InRange(TurnsFaster("sloop"), 0.95, 1.15);
        Assert.InRange(TurnsFaster("brigantine"), 1.25, 1.6);
        Assert.InRange(TurnsFaster("merchantman"), 1.25, 1.6);
        Assert.True(TurningRadius("merchantman", Sail.Reduced) < TurningRadius("merchantman", Sail.Full) * 0.6);
    }

    [Fact]
    public void A_sloop_creeps_upwind_where_a_merchantman_stops()
    {
        Assert.True(SettledSpeed("sloop", 25) > 1.5);
        Assert.True(SettledSpeed("merchantman", 25) < 0.3);
    }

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
