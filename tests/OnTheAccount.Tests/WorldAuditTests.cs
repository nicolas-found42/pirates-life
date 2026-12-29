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
    [InlineData("bonaire", "curacao")]
    [InlineData("bahama", "eleuthera")]
    [InlineData("martin", "eustatius")]
    public void Practical_approach_reaches_the_named_berth_for_shallow_and_deep_hulls(string from, string to)
    {
        var chart = GameData.Chart;
        var c = new Career(GameData.Rules, 3);
        Assert.True(c.LeavePort().Done);
        var route = chart.Route(from, to);
        var berth = chart.Map.Harbours[to];
        Assert.Equal(chart.Aim(to), route[^1]);
        Assert.Contains("exit", c.PortApproach(to));
        Assert.True(chart.FromShore(berth.Anchorage()) > 0);

        foreach (var hull in new[] { "war_canoe", "treasure_galleon" })
        {
            var ship = c.World.AddShip(c.Rules.Ships[hull], berth.Anchorage(), berth.Seaward, hull);
            ship.Fit(sails: .6);
            c.Stand(route[^1], berth.Seaward);
            Assert.Equal(to, c.Offing);
            Assert.True(chart.FromShoal(ship.Position) > 0);
            Assert.NotEqual(to, from);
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
            LookAt(distant);
            Assert.Equal(-1, seen.Ship);
            LookAt(seen.Position);
            var found = Assert.Single(c.World.Ships, s => c.VesselOf(s) == seen);
            Assert.Equal(.83, found.Hull, 6);
            Assert.Equal(.74, found.Sails, 6);
            Assert.Equal(oldManifest, seen.Cargo.ToArray());
            Assert.Equal(oldDestination, seen.To);
            Console.WriteLine($"Seed {seed}, {c.Date:d MMM yyyy}: Havana {coast.Length} ships, western passage {far.Length}, " +
                $"Havana merchant/warship/pirate {Mix(coast)}, outer {Mix(far)}.");

            void LookAt(Vec2 at)
            {
                c.Stand(at, 0);
                c.State.UntilLooked = 0;
                c.Step();
            }
        }

        static string Mix(Vessel[] ships) => string.Join("/", Enum.GetValues<Trade>().Select(k => ships.Count(s => s.Trade == k)));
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
