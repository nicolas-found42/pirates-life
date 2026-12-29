using System.Text.Json.Nodes;
using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class WorldAuditTests
{
    [Theory]
    [InlineData(1600, 37)]
    [InlineData(1620, 41)]
    [InlineData(1640, 48)]
    [InlineData(1660, 52)]
    [InlineData(1680, 51)]
    [InlineData(1690, 53)]
    public void Historical_starts_have_working_crown_harbours_and_routes(int year, int count)
    {
        foreach (var nation in new[] { Nation.England, Nation.Netherlands, Nation.France, Nation.Spain })
        {
            var c = new Career(GameData.Rules, 24, profile: CaptainProfile.Original with { Nation = nation },
                homePort: true, startYear: year);
            Assert.Equal(Career.OpeningDate(year), c.ReportDay(c.Log.First().Day));
            Assert.Equal(count, c.ActivePorts.Count());
            Assert.NotNull(c.State.InPort);
            Assert.True(c.IsActivePort(c.State.InPort!));
            Assert.Equal(nation, c.RulerOf(c.State.InPort!));
            Assert.All(c.State.Vessels, ship =>
            {
                Assert.True(c.IsActivePort(ship.From) || c.Rules.Chart.Map.Passages.ContainsKey(ship.From));
                Assert.True(c.IsActivePort(ship.To) || c.Rules.Chart.Map.Passages.ContainsKey(ship.To));
            });
            Assert.All(c.RivalCaches, cache => Assert.All(cache.Sources, source => Assert.True(c.IsActivePort(source))));
        }
    }

    [Fact]
    public void Legacy_career_in_a_later_harbour_keeps_its_state_and_berth()
    {
        var c = new Career(GameData.Rules, 7);
        Assert.True(NationTests.Call(c, "eustatius").Done);
        var json = JsonNode.Parse(c.Save())!;
        var state = json["career"]!.AsObject();
        state["startYear"] = 1600;
        state.Remove("historicalHarbours");

        var loaded = Career.Load(GameData.Rules, json.ToJsonString(), "old era voyage");
        Assert.Equal("eustatius", loaded.State.InPort);
        Assert.True(loaded.IsActivePort("eustatius"));
        Assert.Equal(c.Company.Cargo[Good.Provisions], loaded.Company.Cargo[Good.Provisions]);
        Assert.True(loaded.LeavePort().Done);
        Assert.Equal("eustatius", loaded.Offing);
    }

    [Theory]
    [InlineData(ClockSpeed.Engagement)]
    [InlineData(ClockSpeed.Travel)]
    public void Sailing_calendar_crosses_leap_day_and_march_at_either_clock_rate(ClockSpeed speed)
    {
        var c = new Career(GameData.Rules, 7, startYear: 1640);
        Assert.True(c.LeavePort().Done);
        c.State.Peace = double.MaxValue;
        Cross(new DateOnly(1644, 2, 29));
        Cross(new DateOnly(1644, 3, 1));
        var spring = c.World.Weather!.NightShare;
        Cross(new DateOnly(1644, 6, 21));
        Assert.True(c.World.Weather!.NightShare < spring);

        void Cross(DateOnly expected)
        {
            var boundary = expected.DayNumber - Career.OpeningDate(1640).DayNumber;
            c.World.Skip(boundary - c.Day - .000001);
            c.State.Calendar = (long)c.Day;
            c.State.Moved = c.Day;
            Assert.Equal(expected.AddDays(-1), c.Date);
            c.Step(new Command.SetClock(speed));
            Assert.Equal(expected, c.Date);
            Assert.Equal(expected, c.World.CalendarDate);
            Assert.Equal(boundary, c.State.Calendar);
            var loaded = Career.Load(GameData.Rules, c.Save(), $"Calendar {expected}");
            Assert.Equal(c.Date, loaded.Date);
            Assert.Equal(c.World.Weather!.NightShare, loaded.World.Weather!.NightShare);
        }
    }

    [Theory]
    [InlineData("bonaire", "curacao")]
    [InlineData("bahama", "eleuthera")]
    [InlineData("martin", "eustatius")]
    public void Practical_approach_reaches_the_named_berth_for_shallow_and_deep_hulls(string from, string to)
    {
        var chart = GameData.Chart;
        var c = new Career(GameData.Rules, 3);
        Assert.True(c.LeavePort().Done);
        var route = chart.Route(from, to);
        Assert.Equal(chart.Aim(to), route[^1]);
        Assert.Contains("exit", c.PortApproach(to));
        Assert.All(route, point => Assert.Equal(point, chart.Inside(point)));

        foreach (var hull in new[] { "war_canoe", "treasure_galleon" })
        {
            var start = route[^1];
            var length = 120.0;
            for (var i = route.Count - 2; i >= 0 && length > 0; i--)
            {
                var segment = route[i] - start;
                var move = Math.Min(length, segment.Length);
                if (move == 0) continue;
                start += segment * (move / segment.Length);
                length -= move;
            }
            if ((start - route[^1]).Length < 90)
                start = route[^1] + Vec2.FromBearing(chart.Map.Harbours[to].Seaward, 120);
            var heading = (route[^1] - start).Bearing;
            var ship = c.World.AddShip(c.Rules.Ships[hull], start, heading, hull);
            c.World.TakeCommand(ship, keepOld: false);
            ship.Fit(sails: .76, crew: ship.Class.Crew);
            var pilot = new PassagePilot(to);
            for (var tick = 0; tick < 15_000 && !pilot.Arrived(c.World); tick++)
            {
                var (helm, _) = pilot.Orders(c.World);
                c.World.Step(helm, new Command.SetSail(ship.Id, Sail.Reduced),
                    new Command.HoldWind(Angles.Wrap360(ship.Heading + 150), 1));
                Assert.False(ship.Ashore, $"{hull} grounded heading into {to} at {ship.Position}.");
                Assert.True(c.Offing is null || c.Offing == to, $"Opened {c.Offing} while approaching {to}.");
            }
            Assert.True(pilot.Arrived(c.World), $"{hull} did not reach {to}. Final position {ship.Position}");
            Assert.Equal(to, c.Offing);
            Assert.Equal(Sail.Reduced, ship.Sail);
            Assert.True((ship.Position - start).Length > 20);
            Assert.Equal(1, ship.Hull, 5);
            Assert.True(chart.FromShore(ship.Position) > ship.Class.Length / 2);
        }
    }

    [Theory]
    [InlineData("granada")]
    [InlineData("panama")]
    [InlineData("principe")]
    public void Inland_track_spends_time_each_way_and_returns_to_the_coastal_berth(string port)
    {
        var c = new Career(GameData.Rules, 9);
        var walk = c.InlandJourneyDays(port);
        Assert.True(walk > 0);
        var before = c.Day;
        Assert.True(NationTests.Call(c, port).Done);
        Assert.Equal(c.Rules.Data.Trade.VisitDays + walk, c.Day - before, 4);
        var arrived = c.Day;
        Assert.True(c.LeavePort().Done);
        Assert.Equal(walk, c.Day - arrived, 4);
        Assert.Equal(c.Rules.Chart.Aim(port), c.Player.Position);
    }

    [Fact]
    public void Captivity_near_panama_restores_the_coastal_anchorage_and_a_sailable_exit()
    {
        var c = NationTests.Start();
        Assert.True(c.LeavePort().Done);
        var chart = c.Rules.Chart;
        var at = chart.Aim("panama");
        var captor = c.State.Vessels.First(v => v.Nation == Nation.Spain);
        TrafficTests.Lay(c, captor, at, new Vec2(80, 0));
        c.Defeated(c.World.Find(captor.Ship), sunk: false);
        Assert.NotNull(c.Scene);
        c.Choose("wait");
        Assert.Equal("panama", c.State.InPort);
        Assert.Equal(at, c.Player.Position);
        Assert.True(c.LeavePort().Done);
        Assert.Equal("panama", c.Offing);
        Assert.All(chart.Route("panama", "cartagena"), point => Assert.Equal(point, chart.Inside(point)));
    }

    [Fact]
    public void Cancelled_inland_approach_leaves_time_and_berth_unchanged()
    {
        var c = NationTests.Start();
        Assert.True(c.LeavePort().Done);
        c.Stand(c.Rules.Chart.Aim("granada"), 0);
        var (day, position, flagship) = (c.Day, c.Player.Position, c.Player.Id);
        Assert.Equal("granada", c.Offing);
        Assert.Contains("exit", c.PortApproach(c.Offing!));
        Assert.Null(c.State.InPort);
        Assert.Equal((day, position, flagship), (c.Day, c.Player.Position, c.Player.Id));
    }

    [Fact]
    public void Seeded_sites_are_unique_reachable_and_persist_with_trade_and_chart_state()
    {
        Career Start(ulong seed) => new(GameData.Rules, seed, startYear: 1640);
        var first = Start(8);
        var again = Start(8);
        var other = Start(9);
        Assert.Equal(first.Settlements.Select(s => s.Mark), again.Settlements.Select(s => s.Mark));
        Assert.NotEqual(first.Settlements.Select(s => s.Mark), other.Settlements.Select(s => s.Mark));
        Assert.Equal(34, other.Settlements.Select(s => s.Mark).Distinct().Count());
        Assert.All(other.Settlements, s => Assert.True(other.Rules.Chart.FromShoal(other.Rules.Chart.Aim(s.Mark)) > 40));
        var saved = other.Save();
        Assert.Equal(saved, Career.Load(GameData.Rules, saved, "world survey").Save());
    }

    [Fact]
    public void Dated_route_samples_compare_busy_and_isolated_water_across_seeds()
    {
        foreach (var seed in new ulong[] { 8, 9, 10 })
        {
            var c = new Career(GameData.Rules, seed, startYear: 1640);
            Assert.True(c.LeavePort().Done);
            var busy = c.Rules.Chart.Aim("havana");
            var outer = c.Rules.Chart.Aim("yucatan");
            c.Pass(25);
            var moving = c.State.Vessels.Where(v => !v.Lying).ToArray();
            var coast = moving.Where(v => (v.Position - busy).Length < 1800).ToArray();
            var far = moving.Where(v => (v.Position - outer).Length < 1800).ToArray();
            var seen = (coast.Length == 0 ? moving : coast).First();
            var oldManifest = seen.Cargo.ToArray();
            var oldDestination = seen.To;
            c.State.Peace = double.MaxValue;
            LookAt(seen.Position);
            var close = Assert.Single(c.World.Ships, s => c.VesselOf(s) == seen);
            close.Fit(.83, .74);
            var distant = new[] { "yucatan", "atlantic" }.Select(c.Rules.Chart.Aim)
                .MaxBy(at => (at - seen.Position).Length);
            var landing = c.Settlements.First(s => c.Rules.Chart.FromShoal(c.Rules.Chart.Aim(s.Mark)) > 50);
            c.Stand(c.Rules.Chart.Aim(landing.Mark), 0);
            Assert.True(c.VisitSettlement(landing).Done);
            Assert.True(landing.Discovered);
            Assert.True(c.LeaveSettlement().Done);
            LookAt(distant);
            Assert.Equal(-1, seen.Ship);
            var copy = Career.Load(GameData.Rules, c.Save(), "after crossing encounter boundary");
            Assert.True(copy.ActiveSettlement(landing.Mark)!.Discovered);
            Assert.Equal(c.Rules.Chart.Aim(landing.Mark), copy.Rules.Chart.Aim(landing.Mark));
            var savedShip = Assert.Single(copy.State.Vessels, v => v.Id == seen.Id);
            Assert.Equal(seen.Name, savedShip.Name);
            Assert.Equal(seen.Position, savedShip.Position);
            Assert.Equal(oldManifest, savedShip.Cargo.ToArray());
            Assert.Equal(.83, savedShip.Hull, 6);
            Assert.Equal(.74, savedShip.Sails, 6);
            LookAt(seen.Position);
            var found = Assert.Single(c.World.Ships, s => c.VesselOf(s) == seen);
            Assert.Equal(.83, found.Hull, 6);
            Assert.Equal(.74, found.Sails, 6);
            Assert.Equal(oldManifest, seen.Cargo.ToArray());
            Assert.Equal(oldDestination, seen.To);
            Console.WriteLine($"Seed {seed}, {c.Date:d MMM yyyy}: Havana {coast.Length} ships, western passage {far.Length}, " +
                $"Havana merchant/warship/pirate {Mix(coast)}, outer {Mix(far)}. " +
                $"Pairs within 250 m: Havana {ClosePairs(coast)}, outer {ClosePairs(far)}.");

            void LookAt(Vec2 at)
            {
                c.Stand(at, 0);
                c.State.UntilLooked = 0;
                c.Step();
            }
        }

        static string Mix(Vessel[] ships) => string.Join("/", Enum.GetValues<Trade>().Select(k => ships.Count(s => s.Trade == k)));

        static int ClosePairs(Vessel[] ships)
        {
            var count = 0;
            for (var i = 0; i < ships.Length; i++)
                for (var j = i + 1; j < ships.Length; j++)
                    if ((ships[i].Position - ships[j].Position).Length < 250) count++;
            return count;
        }
    }

    [Fact]
    public void Minor_haven_repairs_and_trades_mounted_guns_without_spending_cargo_munitions()
    {
        var c = new Career(GameData.Rules, 7);
        Assert.True(c.LeavePort().Done);
        var haven = c.Settlements.First(s => s.Kind == SettlementKind.Haven);
        c.Stand(c.Rules.Chart.Aim(haven.Mark), 0);
        Assert.True(c.VisitSettlement(haven).Done);
        c.Company.Chest = 1500;
        c.Player.Fit(.8, .8, guns: c.Flagship.Guns - 1);
        var rounds = c.Company.Cargo[Good.Munitions];
        var stock = c.MinorCannonStock(haven);
        Assert.True(c.TradeSettlementCannon(haven, buy: true).Done);
        Assert.Equal(c.Flagship.Guns, c.Player.Guns);
        Assert.Equal(rounds, c.Company.Cargo[Good.Munitions]);
        Assert.Equal(stock - 1, c.MinorCannonStock(haven));
        Assert.False(c.TradeSettlementCannon(haven, buy: true).Done);
        Assert.Equal(stock - 1, c.MinorCannonStock(haven));
        var before = c.Day;
        Assert.True(c.RepairAtSettlement(haven).Done);
        Assert.True(c.Day > before);
        Assert.Equal(1, c.Player.Hull);
        Assert.Equal(1, c.Player.Sails);
    }

    [Theory]
    [InlineData(SettlementKind.European)]
    [InlineData(SettlementKind.Haven)]
    public void Settlement_tavern_consumes_its_offer_and_expires_departed_captain_intelligence(SettlementKind kind)
    {
        var c = NationTests.Start();
        Assert.True(c.LeavePort().Done);
        var settlement = c.Settlements.First(s => s.Kind == kind);
        c.Stand(c.Rules.Chart.Aim(settlement.Mark), 0);
        Assert.True(c.VisitSettlement(settlement).Done);
        settlement.Recruits = 2;
        c.Company.Chest = 8000;
        var offered = c.GearOffers().First();
        Assert.True(c.BuyGear(offered).Done);
        Assert.True(c.RecruitAtSettlement(1).Done);
        Assert.False(c.BuyGear(offered).Done);
        if (kind == SettlementKind.Haven)
        {
            var rival = c.State.Rivals.First(r => c.RivalShip(r) is not null);
            var hull = c.RivalShip(rival)!;
            hull.Lying = true;
            hull.MinorHavenCall = settlement.Mark;
            hull.Position = c.Rules.Chart.Aim(settlement.Mark);
            hull.SailsOn = c.Day + 1;
            Assert.Contains(rival, c.SettlementRivals(settlement));
            Assert.True(c.HearSettlementRival(settlement, rival).Done);
            c.Pass(2);
            Assert.DoesNotContain(rival, c.SettlementRivals(settlement));
            Assert.False(c.HearSettlementRival(settlement, rival).Done);
        }
        else Assert.Empty(c.SettlementRivals(settlement));

        Assert.True(c.LeaveSettlement().Done);
        var loaded = Career.Load(GameData.Rules, c.Save(), "tavern offer consumed");
        var saved = loaded.ActiveSettlement(settlement.Mark)!;
        loaded.Stand(loaded.Rules.Chart.Aim(saved.Mark), 0);
        Assert.True(loaded.VisitSettlement(saved).Done);
        Assert.DoesNotContain(offered, loaded.GearOffers());
        Assert.Empty(loaded.SettlementRivals(saved));
    }

    [Theory]
    [InlineData(SettlementKind.European, true)]
    [InlineData(SettlementKind.Haven, true)]
    [InlineData(SettlementKind.Mission, false)]
    [InlineData(SettlementKind.Village, false)]
    public void Settlement_trade_stock_and_repairs_match_the_community_and_exact_quote(SettlementKind kind, bool yard)
    {
        var c = NationTests.Start();
        Assert.True(c.LeavePort().Done);
        var s = c.Settlements.First(s => s.Kind == kind);
        s.Prosperity = SettlementProsperity.Modest;
        c.Stand(c.Rules.Chart.Aim(s.Mark), 0);
        Assert.True(c.VisitSettlement(s).Done);
        c.Company.Chest = 8000;
        c.Player.Fit(.74, .68, guns: c.Flagship.Guns - 1);
        var (cost, days, blocked) = c.SettlementRepairQuote(s);
        var purse = c.Purse;
        var day = c.Day;
        var goods = c.SettlementGoods(s).ToArray();
        Assert.Contains(Good.Provisions, goods);
        Assert.Contains(s.Staple, goods);
        Assert.All(goods, good => Assert.True(c.MinorGoodsStock(s, good) > 0));
        if (yard)
        {
            Assert.Null(blocked);
            Assert.True(c.RepairAtSettlement(s).Done);
            Assert.Equal(purse - cost, c.Purse);
            Assert.Equal(day + days, c.Day, 6);
            Assert.Equal(1, c.Player.Hull);
            Assert.Equal(1, c.Player.Sails);
            if (kind == SettlementKind.European) Assert.NotNull(c.SettlementHammocksQuote(s).Blocked);
        }
        else
        {
            Assert.NotNull(blocked);
            Assert.False(c.RepairAtSettlement(s).Done);
            Assert.False(c.TradeSettlementCannon(s, buy: true).Done);
            Assert.Equal((purse, day, .74, .68), (c.Purse, c.Day, c.Player.Hull, c.Player.Sails));
            Assert.All(goods, good => Assert.True(c.MinorGoodsStock(s, good) > 0));
        }
    }

    [Fact]
    public void Minor_yard_preserves_hull_purse_and_stock_when_a_service_is_refused()
    {
        var c = new Career(GameData.Rules, 7);
        Assert.True(c.LeavePort().Done);
        var haven = c.Settlements.First(s => s.Kind == SettlementKind.Haven);
        c.Stand(c.Rules.Chart.Aim(haven.Mark), 0);
        Assert.True(c.VisitSettlement(haven).Done);
        c.Company.Fortune = 2000;
        var quote = c.SettlementHammocksQuote(haven);
        var stock = haven.StapleStock;
        Assert.Null(quote.Blocked);
        Assert.True(c.FitAtSettlementYard(haven).Done);
        Assert.Contains(Fitting.Hammocks, c.State.Fittings);
        Assert.Equal(2000 - quote.Cost, c.Company.Fortune);
        Assert.Equal(stock - 2, haven.StapleStock);
        Assert.False(c.FitAtSettlementYard(haven).Done);
        Assert.Equal(2000 - quote.Cost, c.Company.Fortune);
        Assert.Equal(stock - 2, haven.StapleStock);
    }

    [Fact]
    public void Refused_reinforcement_has_no_fee_and_the_delivered_hull_takes_up_its_post()
    {
        var c = new Career(GameData.Rules, 7);
        Assert.True(c.LeavePort().Done);
        var village = c.Settlements.First(s => s.Kind == SettlementKind.European);
        var town = c.ActivePorts.First(p => c.RulerOf(p) == village.Nation);
        c.State.Ports[town].Garrison = 20;
        c.Stand(c.Rules.Chart.Aim(village.Mark), 0);
        Assert.True(c.VisitSettlement(village).Done);
        c.Company.Chest = 0;
        c.Company.Fortune = 10;
        var ships = c.State.Vessels.Count;
        Assert.False(c.DispatchReinforcement(village, town).Done);
        Assert.Equal(10, c.Purse);
        Assert.Equal(ships, c.State.Vessels.Count);
        c.Company.Chest = 1000;
        Assert.True(c.DispatchReinforcement(village, town).Done);
        var vessel = Assert.Single(c.State.Vessels, v => v.Dispatch?.Purpose == Consignment.Reinforcement);
        Assert.Equal(Trade.Warship, vessel.Trade);
        Assert.Equal(town, vessel.To);
        Assert.True(c.LeaveSettlement().Done);
        Assert.True(vessel.Lying);
        Assert.True(vessel.SailsOn >= c.Day + c.PassageDays(vessel.From) - 1);
        var copy = Career.Load(GameData.Rules, c.Save(), "reinforcement waiting");
        var reserved = Assert.Single(copy.State.Vessels, v => v.Id == vessel.Id);
        Assert.Equal(vessel.SailsOn, reserved.SailsOn);
        copy.Pass(reserved.SailsOn - copy.Day + .4);
        var replacementCount = copy.State.Vessels.Count + copy.State.Replacements.Count;
        copy.Lose(reserved, byPlayer: true);
        Assert.Equal(replacementCount, copy.State.Vessels.Count + copy.State.Replacements.Count);
        Assert.Contains(copy.State.Ports[town].Expected, arrival => arrival.LostKind == Consignment.Reinforcement);
        c.Pass(vessel.SailsOn - c.Day + .4);
        Assert.False(vessel.Lying);
        vessel.Along = 10_000_000;
        c.Pass(.3);
        Assert.Equal(town, vessel.PatrolHarbour);
        Assert.True(c.State.Ports[town].Garrison > 20);
    }

    [Fact]
    public void Village_sortie_starts_at_its_own_landing_and_preserves_the_order_on_reload()
    {
        var c = new Career(GameData.Rules, 7);
        Assert.True(c.LeavePort().Done);
        var village = c.Settlements.First(s => s.Kind == SettlementKind.Village);
        c.Stand(c.Rules.Chart.Aim(village.Mark), 0);
        Assert.True(c.VisitSettlement(village).Done);
        var target = c.HavenRaidTargets(c.Rules.Chart.Aim(village.Mark)).First();
        Assert.True(c.CommissionVillageRaid(village, target).Done);
        var vessel = c.State.Vessels.Single(v => v.Dispatch?.Purpose == Consignment.VillageRaid);
        Assert.Equal(c.Rules.Chart.Aim(village.Mark), vessel.Position);
        Assert.True(c.LeaveSettlement().Done);
        var loaded = Career.Load(GameData.Rules, c.Save(), "village sortie");
        var launched = loaded.State.Vessels.Single(v => v.Id == vessel.Id);
        Assert.Equal(target, launched.To);
        Assert.Equal(village.Mark, launched.Dispatch!.SourceMark);
    }

    [Fact]
    public void Aged_convoy_leads_explain_when_and_where_to_seek_a_new_sighting()
    {
        var c = new Career(GameData.Rules, 7);
        Assert.Contains("April", c.SilverSeasonReport());
        var lead = new SilverConvoyLead("havana", "florida", c.Date, 3, "Your lookout");
        Assert.True(c.SilverLeadStale(lead));
        Assert.True(c.LeavePort().Done);
        c.Pass(36);
        Assert.Contains("assembl", c.SilverSeasonReport(), StringComparison.OrdinalIgnoreCase);
    }
}
