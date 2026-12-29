using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class VoyageEquipmentTests(ITestOutputHelper report)
{
    private static readonly Vec2 OpenWater = new(4300, 1230);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Helm_approach_finds_the_first_sail_at_each_lookout_tier(bool storm)
    {
        var gaps = new double[3];
        for (var tier = 0; tier < gaps.Length; tier++)
        {
            var career = Depart(tier, Gear.Spyglass);
            var target = career.State.Vessels.First(vessel => vessel is { Trade: Trade.Merchant, Nation: Nation.Spain });
            GameData.RemoveTraffic(career, vessel => vessel != target);
            // Keep the same incoming merchant on the same heading in all six runs.
            target.Lying = false;
            target.Position = OpenWater + new Vec2(storm ? 940 : 1450, 0);
            target.Way = [target.Position, OpenWater];
            target.Along = 0;
            target.To = "tortuga";
            career.Player.MoveTo(OpenWater, 90, 15);
            career.Step(new Command.SetHour(.3), new Command.HoldWind(270, 1));
            if (storm)
                career.Step(new Command.Brew(OpenWater + new Vec2(250, 0), 1700, 80));
            var initial = career.Player.Position;
            double lastHidden = 0;
            for (var tick = 0; tick < 45 * World.TicksPerSecond; tick++)
            {
                var ship = target.Ship >= 0 ? career.World.Find(target.Ship) : null;
                if (ship is not null && career.VisibleToLookout(ship))
                {
                    gaps[tier] = (ship.Position - career.Player.Position).Length;
                    Assert.InRange(career.Sight - gaps[tier], 0, 25);
                    Assert.True(lastHidden > gaps[tier]);
                    Assert.True((career.Player.Position - initial).Length > 20);
                    report.WriteLine($"Storm {storm}, spyglass {tier}: first visible at {gaps[tier]:F2} m after {tick * World.TickSeconds:F2} s");
                    break;
                }
                lastHidden = ((ship?.Position ?? target.Position) - career.Player.Position).Length;
                career.Step();
            }

            Assert.True(gaps[tier] > 0, $"The merchant never appeared at tier {tier} in storm={storm}.");
            var clear = career.LookoutRange;
            if (!storm) continue;
            Assert.True(gaps[tier] < clear - 100);
            var weather = career.World.Weather!;
            var current = weather.Save();
            weather.Restore(current with { Storm = current.Storm! with { Left = .2 } });
            for (var tick = 0; tick < World.TicksPerSecond; tick++) career.Step();
            Assert.Null(weather.Storm);
            Assert.Equal(clear, career.Sight, 6);
            Assert.True(career.VisibleToLookout(career.World.Find(target.Ship)!));
        }

        Assert.True(gaps[0] < gaps[1] && gaps[1] < gaps[2]);
    }

    [Theory]
    [InlineData(Sail.Full)]
    [InlineData(Sail.Reduced)]
    public void A_matched_storm_pass_spares_the_two_edges_in_tiers_but_hurts_the_core(Sail sail)
    {
        var edge = GameData.Rules.Weather.StormCore;
        var outer = Enumerable.Range(0, 3).Select(tier => Pass(tier, edge - .03)).ToArray();
        var inner = Enumerable.Range(0, 3).Select(tier => Pass(tier, edge - .08)).ToArray();
        var core = Enumerable.Range(0, 3).Select(tier => Pass(tier, 0)).ToArray();

        Assert.True(outer[0].Hull > 0 && outer[0].Rig > 0);
        Assert.Equal((0d, 0d), (outer[1].Hull, outer[1].Rig));
        Assert.Equal((0d, 0d), (outer[2].Hull, outer[2].Rig));
        Assert.True(inner[0].Hull > inner[1].Hull && inner[1].Hull > 0);
        Assert.True(inner[0].Rig > inner[1].Rig && inner[1].Rig > 0);
        Assert.Equal((0d, 0d), (inner[2].Hull, inner[2].Rig));
        Assert.All(core, loss =>
        {
            Assert.True(loss.Hull > inner[0].Hull);
            Assert.True(loss.Rig > inner[0].Rig);
        });

        foreach (var passes in new[] { outer, inner, core })
            Assert.All(passes, pass => Assert.Equal(passes[0].EntrySpeed, pass.EntrySpeed, 8));

        (double Hull, double Rig, double EntrySpeed) Pass(int tier, double fraction)
        {
            var career = Depart(tier, Gear.Barometer);
            GameData.RemoveTraffic(career, _ => true);
            var player = career.Player;
            career.Step(new Command.SetHour(.3), new Command.HoldWind(270, 0), new Command.SetSail(player.Id, sail));
            for (var i = 0; i < 180; i++) career.Step();
            const double radius = 600;
            const double speed = 12;
            player.MoveTo(OpenWater, 90, speed);
            var helm = new Command.HoldWind(270, 0.65);
            var cloud = new Command.Brew(OpenWater + new Vec2(0, fraction * radius), radius, 60);
            var initialHull = player.Hull;
            var initialRig = player.Sails;
            career.Step(helm, cloud);
            var entrySpeed = player.Speed;
            var entrySail = player.SailSet;
            for (var i = 1; i < 2 * World.TicksPerSecond; i++) career.Step();
            Assert.False(player.Ashore);
            Assert.Equal(sail == Sail.Full ? 1 : 0, entrySail, 4);
            Assert.InRange(entrySpeed, speed - .5, speed + .5);
            Assert.True((player.Position - OpenWater).Length > 20);
            var hull = initialHull - player.Hull;
            var rig = initialRig - player.Sails;
            report.WriteLine($"{sail}, depth radius {fraction:F2}, barometer {tier}: entry {entrySpeed:F3} m/s, hull damage {hull:F5}, sail damage {rig:F5}");
            return (hull, rig, entrySpeed);
        }
    }

    [Fact]
    public void Nearby_and_visited_settlements_still_chart_without_rutters()
    {
        var career = Depart(0, Gear.Rutter);
        var port = career.Settlements.First(site => site.Kind == SettlementKind.Mission
            && (career.Rules.Chart.Marks[site.Mark].Spot() - career.Player.Position).Length > career.Sight
            && (career.Rules.Chart.Aim(site.Mark) - career.Player.Position).Length > career.Sight);
        career.State.Equipment[Gear.Rutter] = 2;
        Assert.True(career.HasSettlementOnChart(port));
        Assert.False(port.Discovered);
        career.State.Equipment.Remove(Gear.Rutter);
        Assert.False(career.HasSettlementOnChart(port));
        career.Player.MoveTo(career.Rules.Chart.Aim(port.Mark), 0, 0);
        Assert.True(career.HasSettlementOnChart(port));
        Assert.False(port.Discovered);
        Assert.True(career.VisitSettlement(port).Done);
        Assert.True(port.Discovered);
        Assert.True(career.LeaveSettlement().Done);
        career.Player.MoveTo(OpenWater, 0, 0);
        Assert.True(career.HasSettlementOnChart(port));
    }

    private static Career Depart(int tier, Gear gear)
    {
        var career = NationTests.Start();
        if (tier > 0) career.State.Equipment[gear] = tier;
        Assert.True(career.LeavePort().Done);
        career.Player.MoveTo(OpenWater, 90, 0);
        return career;
    }
}
