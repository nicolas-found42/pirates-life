using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class NavigationParityTests
{
    [Fact]
    public void Compass_wrap_preserves_rounding_at_revolution_boundaries()
    {
        foreach (double centre in new[] { -720.0, -360, -180, -0.0, 0.0, 22.5, 180, 360, 540, 720, 1440 })
        foreach (var degrees in new[] { Math.BitDecrement(centre), centre, Math.BitIncrement(centre) })
        {
            var expected = (degrees % 360 + 360) % 360;
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected), BitConverter.DoubleToInt64Bits(Angles.Wrap360(degrees)));
        }
    }

    [Fact]
    public void Rescue_distances_match_the_navigation_grid_across_concurrent_port_calls()
    {
        var chart = GameData.Chart;
        var marks = chart.Marks.Keys.Take(3).ToArray();
        var ports = chart.Map.Harbours.Keys.ToArray();
        var expected = marks.ToDictionary(mark => mark,
            mark => ports.ToDictionary(port => port, port => chart.StillToSail(mark, chart.Places[port])));
        Parallel.For(0, 12, i =>
        {
            var mark = marks[i % marks.Length];
            foreach (var port in ports)
                Assert.Equal(expected[mark][port], chart.StillFromPort(port, mark));
        });
    }

    [Fact]
    public void Piloting_matches_individual_turns_at_the_coast_in_open_water_and_at_the_chart_edge()
    {
        var career = NationTests.Start();
        var world = career.World;
        var chart = career.Rules.Chart;
        var kind = career.Player.Class;
        Assert.True(kind.WindShare(ShipClass.CurveAngles[1]) >= 0);
        var coast = chart.Places["tortuga"];
        var edge = new Vec2(chart.Map.West + 4, chart.Map.South - 20);
        var openWater = new Vec2(1200, 3000);
        Assert.True(chart.FromShoal(openWater) > 320);
        foreach (var draught in new[] { Draught.Shallow, Draught.Deep })
        {
            var ship = world.AddShip(kind with { Draught = draught }, coast, 0);
            foreach (var at in new[] { coast, coast + new Vec2(16.5, 12.25), edge, openWater })
            foreach (var heading in new[] { 0.0, 179.99999999999997, 359.25 })
            foreach (var speed in new[] { 0.0, 27.25 })
            {
                ship.MoveTo(at, heading, speed);
                foreach (var destination in new[] { "tortuga", "portRoyal" })
                {
                    var aim = chart.Aim(destination);
                    var reach = (aim - at).Length;
                    var wanted = (aim - at).Bearing;
                    var run = Math.Clamp(reach, 30, 140);
                    var left = chart.StillToSail(destination, at);
                    var expectedPilot = Enumerable.Range(0, 60).Select(i => i * 6).MaxBy(course =>
                    {
                        var (there, danger) = TraceTurn(world, chart, ship, course, reach, run);
                        var gain = Math.Max(-1.5, (left - chart.StillToSail(destination, there)) / run);
                        var share = kind.WindShare(Angles.Between(course, world.Wind.From));
                        return (gain > 0 ? share * gain : gain * 0.3) - (share <= 0 ? 0.5 : 0)
                            - Angles.Between(course, ship.Heading) / 180 * 0.2 - danger;
                    });
                    Assert.Equal((double)expectedPilot, Seamanship.Pilot(world, chart, ship, destination));

                    var expectedHeading = Enumerable.Range(0, 45).Select(i => i * 8).MaxBy(course =>
                        kind.WindShare(Angles.Between(course, world.Wind.From)) * Math.Cos(Angles.Between(course, wanted) * Math.PI / 180)
                        - Angles.Between(course, ship.Heading) / 180 * 0.22 - TraceTurn(world, chart, ship, course, reach, 0).Danger);
                    Assert.Equal((double)expectedHeading, Seamanship.BestHeading(world, ship, wanted, reach: reach));
                }
            }
        }
    }

    private static (Vec2 There, double Danger) TraceTurn(World world, Chart chart, Ship ship, double course, double reach, double run)
    {
        const double step = 20, look = 220;
        var travelAgility = world.Tuning.Sailing.TravelAgility;
        var agility = travelAgility + (1 - travelAgility) * world.BattlePace;
        var bend = step * ship.Class.Turning * 0.5 * agility / (Math.Max(4, ship.Speed) * world.SpeedScale);
        var (at, way, left, danger) = (ship.Position, ship.Heading, Angles.Wrap180(course - ship.Heading), 0.0);
        var there = at;
        for (var ahead = step; ahead <= look && ahead <= Math.Max(run, reach + 10); ahead += step)
        {
            var turn = Math.Clamp(left, -bend, bend);
            left -= turn;
            way += turn;
            at += Vec2.FromBearing(way, step);
            if (ahead <= run) there = at;
            if (ahead > reach + 10) continue;
            var unsafeWater = ship.Class.Draught == Draught.Shallow
                ? chart.FromShore(at) < ship.Class.Length * 0.5 + 9 : chart.FromShoal(at) < 12;
            if (chart.Outside(at) || unsafeWater) danger += 1.1 * (1 - ahead / (look + step));
        }
        return (there, danger);
    }
}
