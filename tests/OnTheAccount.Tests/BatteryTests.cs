using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class BatteryTests(ITestOutputHelper output)
{
    private const string Harbour = "portRoyal";

    [Fact]
    public void Every_crown_harbour_has_a_dry_battery_with_a_defended_approach_and_a_blind_flank()
    {
        var career = NationTests.Start();
        var chart = career.Rules.Chart;
        var ports = career.Rules.Data.Towns.Where(t => Career.Crowns.Contains(t.Value.Nation) && !t.Value.Haven).ToArray();
        Assert.True(ports.Length > 40);
        foreach (var (key, _) in ports)
        {
            var fort = career.BatteryAt(key);
            var anchor = chart.Places[key];
            Assert.True(chart.FromShore(fort.Position) < -8, $"{key} battery must stand on land.");
            Assert.True(fort.Covers(anchor) && fort.HasLine(chart, anchor), $"{key} battery must cover the anchorage.");
            var flank = Flank(career, fort);
            Assert.True(flank is not null, $"{key} should have an open firing position outside the arc.");
            output.WriteLine($"{key}: battery at {fort.Position.X:0},{fort.Position.Z:0}, anchorage {(anchor - fort.Position).Length:0} m, flank {(flank!.Value - fort.Position).Length:0} m.");
        }
    }

    [Fact]
    public void A_battery_fires_down_its_approach_and_cannot_follow_a_ship_into_its_blind_flank()
    {
        var career = AtHarbour();
        career.Player.MoveTo(career.Rules.Chart.Places[Harbour], 0, 0);
        Assert.True(career.BeginAssault(Harbour).Done);
        var battery = Assert.IsType<Ship>(career.BatteryShip);
        Assert.True(battery.IsBattery);
        var initial = battery.Position;
        Assert.False(career.CanSave);
        career.Step(new Command.CutClock(true), new Command.HoldWind(0, 0));
        Assert.Contains(career.World.Events, e => e is WorldEvent.BroadsideFired { By: var by, Shot: Shot.Round } && by == battery);
        Assert.Equal(1, battery.Tally.Broadsides);

        var blind = Flank(career, battery.Battery!)!.Value;
        for (var tick = 0; tick < 14 * World.TicksPerSecond; tick++)
        {
            career.Player.MoveTo(blind, 0, 0);
            career.Step();
        }

        Assert.Equal(initial, battery.Position);
        Assert.Equal(1, battery.Tally.Broadsides);
        Assert.True(battery.Ready);
        Assert.Equal(Harbour, career.Bombarding);
        Assert.Equal(0, career.State.Deeds.Sunk);
        Assert.Null(career.Spoils);
    }

    [Fact]
    public void Shore_between_a_ship_and_the_battery_blocks_a_shot_inside_the_firing_arc()
    {
        var career = AtHarbour();
        var chart = career.Rules.Chart;
        string? screenedPort = null;
        Vec2 screened = default;
        foreach (var (key, town) in career.Rules.Data.Towns)
        {
            if (town.Haven || !Career.Crowns.Contains(town.Nation)) continue;
            var site = career.BatteryAt(key);
            for (var bearing = -50; bearing <= 50 && screenedPort is null; bearing += 5)
                for (var distance = 100; distance <= 230 && screenedPort is null; distance += 10)
                {
                    var at = site.Position + Vec2.FromBearing(site.Heading + bearing, distance);
                    if (chart.FromShore(at) < 25 || chart.FromShoal(at) < 10 || site.HasLine(chart, at)) continue;
                    Assert.True(site.Covers(at));
                    screenedPort = key;
                    screened = at;
                }

            if (screenedPort is not null) break;
        }

        Assert.NotNull(screenedPort);
        career.Player.MoveTo(screened, 0, 0);
        Assert.True(career.BeginAssault(screenedPort).Done);
        var fort = career.BatteryShip!;
        var heading = (fort.Position - screened).Bearing + 90;
        career.Player.MoveTo(screened, heading, 0);
        Assert.False(career.World.Bears(fort, career.Player));
        Assert.False(career.World.Bears(career.Player, fort));
        career.Step(new Command.CutClock(true), new Command.Fire(fort.Id), new Command.HoldWind(0, 0));
        Assert.DoesNotContain(career.World.Events, e => e is WorldEvent.BroadsideFired);
        output.WriteLine($"{screenedPort}: shore blocks both directions within the nominal firing arc.");
    }

    [Fact]
    public void Round_shot_silences_the_works_and_withdrawal_preserves_partial_damage()
    {
        var career = AtHarbour();
        var port = career.State.Ports[Harbour];
        var garrison = port.Garrison;
        var original = port.Fort;
        var site = career.BatteryAt(Harbour);
        var at = Flank(career, site)!.Value;
        var heading = (site.Position - at).Bearing + 90;
        career.Player.MoveTo(at, heading, 0);
        Assert.True(career.BeginAssault(Harbour).Done);
        var battery = career.BatteryShip!;

        var originalGuns = battery.Guns;
        // A solid hit with grape on the stone wall doesn't damage the emplacement.
        var directHit = new Ball(career.Player, battery, Shot.Grape, at, Vec2.FromBearing(heading - 90, 50), 180);
        battery.Take(directHit, career.World.Tuning.Gunnery, career.World.Random);
        Assert.Equal(1, battery.Hull);

        // Guns fire via the player command. The sailing fixture maintains the blind flank and heading.
        career.Step(new Command.CutClock(true), new Command.HoldWind(0, 0));
        for (var volley = 0; volley < 8 && battery.Guns == originalGuns; volley++)
            Volley(career, battery, at, heading);
        var partial = port.Fort;
        Assert.InRange(partial, 1, original - 1);
        var survivingGuns = battery.Guns;
        Assert.InRange(survivingGuns, 1, originalGuns - 1);
        output.WriteLine($"First attack leaves the works at {partial}/{original} with {survivingGuns / 2}/{originalGuns / 2} guns.");

        // Retire beyond the normal disengagement range. Nothing may reset the town's condition.
        var distance = career.World.Tuning.Engagement.EscapeRange + 170;
        var retreat = career.Rules.Chart.Clear(site.Position + Vec2.FromBearing(site.Heading, distance));
        for (var tick = 0; tick < 15 * World.TicksPerSecond && career.Bombarding is not null; tick++)
        {
            career.Player.MoveTo(retreat, site.Heading, 0);
            career.Step();
        }
        Assert.Null(career.Bombarding);
        Assert.DoesNotContain(battery, career.World.Ships);
        Assert.Equal(partial, port.Fort);
        Assert.True(career.CanSave);
        var save = career.Save();
        career = Career.Load(career.Rules, save, "Battery partly silenced");
        port = career.State.Ports[Harbour];
        Assert.Equal(partial, port.Fort);

        career.Player.MoveTo(at, heading, 0);
        for (var tick = 0; tick < 8 * World.TicksPerSecond; tick++) career.Step();
        career.Player.MoveTo(at, heading, 0);
        Assert.True(career.BeginAssault(Harbour).Done);
        battery = career.BatteryShip!;
        Assert.Equal(survivingGuns, battery.Guns);
        for (var volley = 0; volley < 40 && career.Bombarding is not null; volley++)
            Volley(career, battery, at, heading);
        Assert.Null(career.Bombarding);
        Assert.Equal(0, port.Fort);
        Assert.Equal(garrison, port.Garrison);
        Assert.DoesNotContain(battery, career.World.Ships);
        Assert.DoesNotContain(career.State.Wrecks, w => w.Ship == battery.Id);
        Assert.Equal(0, career.State.Deeds.Sunk);
        Assert.Null(career.Spoils);
        Assert.Null(career.Scene);
        career.Player.MoveTo(career.Rules.Chart.Places[Harbour], 0, 0);
        Assert.True(career.BeginAssault(Harbour).Done);
        Assert.NotNull(career.Scene);
    }

    [Fact]
    public void A_fleet_can_fire_on_batteries_but_cannot_board_them()
    {
        var career = AtHarbour();
        var officer = new Officer
        {
            Id = "test-skipper", Name = "Test Skipper", Job = Job.MasterGunner, Temperament = Disposition.Steady, Skill = 2,
        };
        var prize = new Prize
        {
            Name = "Beacon", Kind = "sloop", Hull = 1, Sails = 1, Guns = 12, Crew = 38, Ship = -1, Captain = officer.Id,
        };
        career.State.Officers.Add(officer);
        career.State.Prizes.Add(prize);
        career.Step();
        var site = career.BatteryAt(Harbour);
        var at = Flank(career, site)!.Value;
        var heading = (site.Position - at).Bearing + 90;
        var ship = career.World.Find(prize.Ship)!;
        career.Player.MoveTo(at + Vec2.FromBearing(heading, 45), heading, 0);
        ship.MoveTo(at, heading, 0);
        Assert.True(career.BeginAssault(Harbour).Done);

        var enemy = career.BatteryShip!;
        Assert.Contains(ship, career.World.Engagement!.Allies);
        Assert.Contains("no deck", career.OrderPrize(prize, FleetOrder.Board, enemy).Text);
        Assert.True(career.OrderPrize(prize, FleetOrder.Attack, enemy).Done);
        career.Step(new Command.CutClock(true), new Command.HoldWind(0, 0));
        Assert.Contains(career.World.Events, e => e is WorldEvent.BroadsideFired { By: var by, Shot: Shot.Round } && by == ship);
    }

    private static Career AtHarbour()
    {
        var career = NationTests.Start(3);
        GameData.RemoveTraffic(career, _ => true);
        career.LeavePort();
        career.Player.MoveTo(career.Rules.Chart.Places[Harbour], 0, 0);
        return career;
    }

    private static Vec2? Flank(Career career, BatteryPlan fort)
    {
        var chart = career.Rules.Chart;
        foreach (var radius in new[] { 70, 90, 110, 130, 150, 170, 190, 210 })
            foreach (var angle in new[] { -110, -90, -70, 70, 90, 110 })
            {
                var at = fort.Position + Vec2.FromBearing(fort.Heading + angle, radius);
                if (!fort.Covers(at) && chart.FromShore(at) >= 25 && chart.FromShoal(at) >= 10 && fort.HasLine(chart, at)) return at;
            }
        return null;
    }

    private static void Volley(Career career, Ship battery, Vec2 at, double heading)
    {
        career.Player.MoveTo(at, heading, 0);
        career.Player.Prepare(Shot.Round);
        career.Step(new Command.Fire(battery.Id));
        for (var tick = 0; tick < 5 * World.TicksPerSecond && career.Bombarding is not null; tick++)
        {
            career.Player.MoveTo(at, heading, 0);
            career.Step();
        }
    }
}
