using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

internal static partial class Program
{
    private const string WorldSource = "Real On The Account career and atlas APIs with fixed seeds; PC reference limited to the independent 86862d1 WLD finding cited by this ID.";

    private static void WorldMeasure(int id, string key, object actual, object design, string detail, object? expected = null, double tolerance = 0) =>
        Results.Add(new($"WLD-{id:000}.world.{key}", expected, actual, $"{WorldSource} {detail}", design, tolerance, false));

    private static Career WorldCareer(ulong seed = 7, int year = 1690)
    {
        var career = new Career(GameData.Rules, seed, startYear: year);
        career.State.Peace = double.MaxValue;
        return career;
    }

    private static void JumpTo(Career career, DateOnly date)
    {
        var boundary = date.DayNumber - Career.OpeningDate(career.StartYear).DayNumber;
        career.World.Skip(boundary - career.Day);
        career.State.Calendar = boundary;
        career.State.Moved = boundary;
    }

    private static void Geography()
    {
        CoastalRoutes();
        Convoys();
        RegionalOrders();
        HistoricalEvents();
        LivingTrade();
        PortPressure();
        DispatchAndSettlementServices();
        WorldAudit213To218();
    }

    private static void CoastalRoutes()
    {
        var c = WorldCareer(9);
        var chart = c.Rules.Chart;
        var routes = new[] { ("bonaire", "curacao"), ("bahama", "eleuthera"), ("martin", "eustatius") };
        AtHarbour(c, Target);
        var landing = GateWalk(c);
        WorldMeasure(4, "atlas.coast-and-sea-signed-distances",
            chart.FromShore(landing.Beach) < 0 && chart.FromShore(landing.Ship) > 0,
            true, "Signed distances at a valid Baracoa beach and its coastal berth; no grid resolution or PC water-level claim.");
        WorldMeasure(5, "atlas.routes-reach-named-water-berths", routes.All(pair =>
        {
            var route = chart.Route(pair.Item1, pair.Item2);
            return route.Count > 1 && route[^1] == chart.Aim(pair.Item2) &&
                route.All(point => chart.Inside(point) == point) && chart.FromShore(route[^1]) > 0;
        }), true, "Compute three real sailing routes around distinct coastal obstacles.");

        foreach (var port in new[] { "granada", "panama", "principe" })
        {
            AtHarbour(c, port);
            var walked = c.InlandJourneyDays(port);
            var start = c.Day;
            Require(c.EnterPort());
            var arrived = c.Day;
            WorldMeasure(6, $"inland.{port}-pays-each-way", walked > 0 &&
                Math.Abs(arrived - start - walked - c.Rules.Data.Trade.VisitDays) < 1e-4 &&
                c.LeavePort().Done && Math.Abs(c.Day - arrived - walked) < 1e-4 && c.Player.Position == chart.Aim(port),
                true, "Uses the real peaceful inland introduction and return to the designated coastal berth.");

            Enter(c, port);
            c.Company.Chest = 10000;
            c.Player.Fit(.8, .9);
            var quote = c.QuoteYardWork();
            WorldMeasure(8, $"inland.{port}-can-repair-at-coastal-berth", quote.Closed is null && c.RepairVessel(null, true).Done && c.Player.Hull > .8,
                true, "Actual repair at the inland market's designated coastal berth.", false);
        }
        var first = WorldCareer(8, 1640);
        var other = WorldCareer(9, 1640);
        WorldMeasure(9, "atlas.fixed-marks-varying-site-occupation",
            first.Rules.Chart.Marks.SequenceEqual(other.Rules.Chart.Marks) &&
            !first.Settlements.Select(s => s.Mark).SequenceEqual(other.Settlements.Select(s => s.Mark)),
            true, "Matched real career starts with two seeds; compares realized settlement sites and their shared landmark coordinates.");
        const string gulf = "yucatan";
        var gulfRoute = chart.Route("havana", gulf);
        WorldMeasure(37, "atlas.gulf-exit-is-routable", gulfRoute.Count > 1 && gulfRoute[^1] == chart.Aim(gulf), true,
            "Compute a playable Havana-to-Gulf passage; the compared PC town records have no Gulf exit.", false);
        var calendar = WorldCareer(7, 1640);
        WorldMeasure(38, "calendar.opening-month", calendar.Date.Month, 3, "Create a 1640 campaign and inspect its actual starting date.", 1);
        JumpTo(calendar, new DateOnly(1644, 2, 28));
        calendar.Pass(1);
        var leap = calendar.Date == new DateOnly(1644, 2, 29);
        calendar.Pass(1);
        WorldMeasure(38, "calendar.leap-day-and-march", leap && calendar.Date == new DateOnly(1644, 3, 1), true,
            "Advance real career time from 28 February in an elapsed leap year.");
        var keys = new[] { "keys", "montserrat", "tortuga", "bahama", "martin" };
        var flags = WorldCareer(8, 1680);
        WorldMeasure(40, "atlas.shared-port-opening-flags", keys.Select(k => flags.RulerOf(k).ToString()).ToArray(),
            new[] { "Pirates", "England", "Pirates", "Pirates", "France" },
            "1680 opening flags for Florida Keys, Montserrat, Tortuga, Grand Bahama and St. Martin; PC uses the scenario table, which disagrees with its manual for Montserrat.",
            new[] { "France", "France", "France", "England", "Netherlands" });
        WorldMeasure(107, "calendar.sixth-start-is-playable", c.StartYear == 1690 && c.ActivePorts.Any() && c.Player.Fate == Fate.Afloat, true,
            "Uses the 1690 opening career rather than reading the edition menu.", false);
    }

    private static (Career Career, Vessel[] Fleet, Dictionary<int, double> Before) AssembleFleet(int year, string[] ports)
    {
        var c = WorldCareer();
        var spanish = c.State.Vessels.Where(v => v.Nation == Nation.Spain).ToArray();
        var fleet = spanish.Where(v => v.Trade == Trade.Merchant).Take(ports.Length - 1)
            .Append(spanish.First(v => v.Trade == Trade.Warship)).ToArray();
        foreach (var ship in spanish) ship.SailsOn = double.MaxValue;
        for (var i = 0; i < fleet.Length; i++)
        {
            var ship = fleet[i];
            ship.Lying = true;
            ship.From = ports[i];
            ship.To = ports[i];
            ship.SailsOn = 0;
            ship.Position = c.Rules.Chart.Places[ports[i]];
            ship.Way = [];
            c.State.Missions.RemoveAll(m => m.Vessel == ship.Id);
        }

        JumpTo(c, new DateOnly(year, 3, 31));
        var gold = fleet.ToDictionary(v => v.Id, v => v.Gold);
        c.Pass(1);
        return (c, fleet, gold);
    }

    private static void Convoys()
    {
        var (c, fleet, before) = AssembleFleet(1692, ["cumana", "cartagena", "veracruz", "santiago"]);
        var convoy = c.State.SilverConvoy ?? throw new InvalidOperationException("April fleet fixture did not assemble.");
        WorldMeasure(31, "convoy.mainland-route-finishes-at-havana", convoy.Stops.Count >= 3 && convoy.Stops[^1] == "havana" &&
            convoy.Stops.All(port => c.RulerOf(port) == Nation.Spain), true, "Run the annual fleet assembler with ships at four Spanish ports.");
        WorldMeasure(32, "convoy.april-assembly-and-escort", c.Date.Month == 4 && convoy.Transports.Count == 3 && convoy.Escort is not null &&
            convoy.StaggerDays.Values.Distinct().Count() == 4, true, "April 1692, ready merchant ships and warship; the PC fixed-season comparison is separate.");
        WorldMeasure(32, "convoy.ordinary-formation-month", c.Date.Month, 4, "Observed assembly date for the controlled normal fleet window.", 2);
        WorldMeasure(33, "convoy.merchants-load-at-assembly", fleet.Where(v => convoy.Transports.Contains(v.Id)).All(v => v.Gold - before[v.Id] == 6000),
            true, "Compare actual merchant vaults before and after the April assembly.");
        var near = AssembleFleet(1691, ["santiago", "santiago", "santiago"]).Career;
        Enter(near, "puertoEspana");
        var far = near.AskAboutSilverConvoy().Done;
        Enter(near, "santiago");
        var withoutNews = Career.Load(near.Rules, near.Save(), "Santiago without shipping news");
        var dates = near.State.SilverConvoy!.DepartAt.ToArray();
        var offered = near.AskAboutSilverConvoy().Done;
        var lead = near.SilverConvoyLead;
        WorldMeasure(34, "convoy.local-lead-with-witness-and-ship-count", !far && offered && lead is { Ships: 3, To: "havana" } &&
            !string.IsNullOrWhiteSpace(lead.Source), true, "Ask far from and close to the same gathering convoy.");
        WorldMeasure(48, "convoy.reading-lead-delays-departure", !dates.SequenceEqual(near.State.SilverConvoy.DepartAt), false,
            "Compare scheduled departures immediately before and after asking for a verified lead. The PC delay applies to a qualifying dock timer.", true);
        CheckSilverReport(withoutNews, near);

        var (wrecked, transports, _) = AssembleFleet(1715, ["havana", "havana", "havana"]);
        JumpTo(wrecked, new DateOnly(1715, 7, 23));
        wrecked.Pass(1);
        var one = transports.First(v => v.Trade == Trade.Merchant);
        wrecked.Lose(one);
        JumpTo(wrecked, new DateOnly(1715, 7, 30));
        wrecked.Pass(1);
        var wreck = wrecked.State.FleetWreck ?? throw new InvalidOperationException("The 1715 convoy did not become a wreck.");
        var opening = wrecked.TreasureValue(wreck);
        wrecked.Pass(30);
        var aged = wrecked.TreasureValue(wreck);
        JumpTo(wrecked, new DateOnly(1716, 7, 26));
        WorldMeasure(70, "convoy.wreck-silver-from-surviving-transports", new[] { opening, aged, wrecked.TreasureValue(wreck) },
            new[] { 6000, 5500, 0 }, "Trigger the historical wreck after one transport is lost, then check monthly salvage decay and final expiry.");
    }

    private static void CheckSilverReport(Career withoutNews, Career informed)
    {
        // Compare two saves from the same visit, then advance both fleets by one day.
        var withNews = Career.Load(informed.Rules, informed.Save(), "Santiago with shipping news");
        var lead = withNews.SilverConvoyLead;
        var convoy = withNews.State.SilverConvoy!;
        var ships = withNews.State.Vessels.Where(v => convoy.Includes(v.Id)).ToArray();
        WorldMeasure(50, "convoy.dated-sea-report", withoutNews.SilverConvoyLead is null &&
            lead is { From: "santiago", To: "havana", Ships: 3, Changed: false } &&
            lead == informed.SilverConvoyLead && lead.Observed == withoutNews.Date &&
            lead.Source == $"Shipping news at {withNews.PlaceName("santiago")}" &&
            ships.Length == lead.Ships && ships.Any(v => v.Name == lead.Vessel && v.Position == lead.SeenAt) &&
            withNews.Log.Skip(withoutNews.Log.Count).Count(line => line.Kind == LogKind.Sea &&
                line.Text.Contains(lead.Source) && line.Text.Contains(withNews.PlaceName(lead.To))) == 1,
            true, "Reload a Santiago visit with and without asking. The dated journal lead must identify a ship in the assembled convoy. No PC train trigger is assumed.");

        withoutNews.Pass(1);
        withNews.Pass(1);
        var control = withoutNews.State.SilverConvoy!;
        WorldMeasure(50, "convoy.report-follows-existing-ships", lead is not null &&
            withNews.SilverConvoyLead == lead && convoy.Leg == SilverConvoyLeg.Coasting &&
            ships.All(v => !v.Lying && v.To == lead.To && control.Includes(v.Id) &&
                withoutNews.State.Vessels.Any(other => other.Id == v.Id && other.To == v.To && other.Position == v.Position)),
            true, "The named convoy sails for the reported port on both branches. Asking must not change its course or movement.");
    }

    private static void ArriveDispatch(Career c, Vessel ship)
    {
        if (ship.Lying) c.Pass(ship.SailsOn - c.Day + .4);
        if (ship.Lying || ship.Way.Length == 0) throw new InvalidOperationException("World dispatch has not begun its voyage.");
        var length = Enumerable.Range(1, ship.Way.Length - 1).Sum(i => (ship.Way[i] - ship.Way[i - 1]).Length);
        ship.Along = length + 100;
        ship.SailsOn = c.Day - 1;
        c.Pass(.2);
    }

    private static void VisitMinor(Career c, Settlement site)
    {
        if (c.State.InPort is not null) Require(c.LeavePort());
        c.Player.MoveTo(c.Rules.Chart.Aim(site.Mark), 0, 0);
        Require(c.VisitSettlement(site));
    }

    private static void RegionalOrders()
    {
        var c = WorldCareer();
        c.Company.Chest = 3000;
        var haven = c.Settlements.First(s => s.Kind == SettlementKind.Haven);
        VisitMinor(c, haven);
        var target = c.HavenRaidTargets(c.Rules.Chart.Aim(haven.Mark)).First();
        var port = c.State.Ports[target];
        port.Garrison = 30;
        port.Fort = 10;
        var start = port.Wealth;
        Require(c.CommissionHavenRaid(target));
        var raid = c.State.Vessels.Single(v => v.Dispatch?.Purpose == Consignment.PirateRaid);
        Require(c.LeaveSettlement());
        ArriveDispatch(c, raid);
        WorldMeasure(67, "raid.commission-damages-crown-port-on-delivery", port.Wealth < start && port.Garrison < 30 && c.IsActivePort(target),
            true, "Real paid haven commission, accelerated only at the end of the voyage.");

        c = WorldCareer();
        Require(c.LeavePort());
        var captive = c.ActivePorts.First(k => c.RulerOf(k) == Nation.Spain && c.CanChangeRuler(k));
        var pledged = c.State.Ports[captive];
        pledged.Garrison = 12;
        pledged.Fort = 4;
        pledged.Heat = 11;
        pledged.Inspection = 4;
        var invader = c.LaunchAutonomousInvasion(Nation.France, captive) ?? throw new InvalidOperationException("Weak invasion target unavailable.");
        ArriveDispatch(c, invader);
        var restored = Career.Load(c.Rules, c.Save(), "World probe conquered port");
        WorldMeasure(66, "invasion.updates-ruler-and-clears-policy-state", c.RulerOf(captive) == Nation.France &&
            restored.RulerOf(captive) == Nation.France && pledged.Heat == 0 && pledged.Inspection == 0 && pledged.Leaning == Leaning.None,
            true, "Controlled autonomous invasion arrival, including save reload. The PC courtship gate is outside this fixture.");

        var original = WorldCareer();
        var kinds = new[] { SettlementKind.Haven, SettlementKind.Village, SettlementKind.Mission, SettlementKind.European };
        var sites = kinds.Select(kind => original.Settlements.First(s => s.Kind == kind)).ToArray();
        WorldMeasure(108, "minor-trade.opening-cash-and-provisions", sites.SelectMany(site => new[] { site.Purse, site.Provisions }).ToArray(),
            new double[] { 420, 10, 220, 10, 240, 14, 320, 10 }, "At initialized minor sites, before any trade or time has passed.");
        WorldMeasure(18, "minor-yard.available-by-settlement-kind", sites.Select(original.HasSettlementYard).ToArray(),
            new[] { true, false, false, true }, "Use the same settlement yard eligibility predicate as the career service.");
        var mission = sites[2];
        VisitMinor(original, mission);
        original.Company.Chest = 0;
        original.Company.Fortune = 0;
        original.Company.Cargo[Good.Provisions] = 0;
        var gift = original.BuyAtSettlement(Good.Provisions);
        original.Company.Cargo[Good.Provisions] = 0;
        WorldMeasure(109, "minor-trade.mission-charity-sets-cooldown", gift.Done && !original.BuyAtSettlement(Good.Provisions).Done &&
            Math.Abs(mission.CharityUntil - original.Day - 30) < 1e-8, true, "Ask at an actual mission with no supplies or money; repeat after resetting the hold fixture.");
    }

    private static void HistoricalEvents()
    {
        var c = WorldCareer();
        Enter(c, "portRoyal");
        JumpTo(c, new DateOnly(1692, 6, 6));
        var town = c.State.Ports["portRoyal"];
        var population = town.Population;
        var stores = town.Stores[Good.Provisions];
        c.Pass(1);
        WorldMeasure(35, "quake.port-royal-damage-and-wreck", town.Population < population / 2 && town.Stores[Good.Provisions] < stores * .2 &&
            c.State.EarthquakeWreck is not null, true, "Advance one calendar day through the dated earthquake, measuring people, stock and wreck creation. No equivalent PC scheduler was established.");
        WorldMeasure(113, "quake.port-royal-disruption-timers", new[] { town.StormUntil - c.Day, town.RaidUntil[Good.Provisions] - c.Day },
            new[] { 45.0, 90.0 }, "Observe the timers immediately after the quake; this does not measure long-term trade-weight recovery.");
        c.Company.Cargo[Good.Provisions] = 14;
        var cash = c.Purse;
        Require(c.BringEarthquakeRelief());
        WorldMeasure(112, "quake.relief-ten-tons-one-payment", c.Company.Cargo[Good.Provisions] == 4 && c.Purse - cash == 400 &&
            !c.BringEarthquakeRelief().Done, true, "Deliver provisions by the real Port Royal relief action and try a repeat.");
        var pardon = WorldCareer();
        JumpTo(pardon, new DateOnly(1718, 9, 5));
        var lastDay = pardon.PardonPending;
        pardon.Pass(1);
        WorldMeasure(71, "pardon.final-day-is-inclusive", lastDay && !pardon.PardonPending && !pardon.AnswerRoyalPardon(true).Done,
            true, "Exercise the last response day and following expiry; PC date evidence is unresolved.");
    }

    private static void LivingTrade()
    {
        var c = WorldCareer(11);
        var ship = c.State.Vessels.First();
        var origin = "santiago";
        var target = "tortuga";
        var letter = new Report(origin, ship.Name, 0, 4500, 50, 25, 5000, "Acting governor", "Food needed",
            Career.Goods.ToDictionary(good => good, _ => 44));
        var town = c.State.Ports[target];
        var population = town.Population;
        ship.Dispatch = new Dispatch(target, Consignment.Settlers, letter);
        ship.From = origin;
        ship.To = target;
        ship.Lying = false;
        ship.Way = [GameData.Chart.Places[target]];
        var unseen = ship.Ship < 0;
        c.Pass(.5);
        WorldMeasure(53, "traffic.unseen-vessel-still-delivers", unseen && town.Post.ContainsKey(origin), true,
            "Controlled addressed cargo voyage completes offscreen, preserving the delivered postal report.");
        WorldMeasure(57, "traffic.settler-delivery-population", town.Population - population, 110,
            "Successful addressed settler arrival with slack below the town population cap and less than one day elapsed.", 2000);
        Enter(c, target);
        var heard = c.Knows(origin) ?? throw new InvalidOperationException("Delivered dated price letter was unavailable in port.");
        c.State.Ports[origin].Stores[Good.Cocoa] = 0;
        c.Pass(91);
        WorldMeasure(36, "traffic.delivered-letter-keeps-price-and-ages", heard.Prices[Good.Cocoa] == 44 && c.Stale(heard),
            true, "Check frozen historical price and date aging after a real transport delivery.");

        var busy = WorldCareer(8, 1660);
        var site = busy.Rules.Chart.Aim("havana");
        var far = busy.Rules.Chart.Aim("yucatan");
        var counts = new List<(int Coast, int Gulf)>();
        for (var sample = 0; sample < 6; sample++)
        {
            busy.Pass(5);
            var moving = busy.State.Vessels.Where(v => !v.Lying).ToArray();
            counts.Add((moving.Count(v => (v.Position - site).Length < 1800), moving.Count(v => (v.Position - far).Length < 1800)));
        }
        WorldMeasure(52, "traffic.local-density-changes-over-time", counts.Distinct().Count() > 1 && counts.Any(sample => sample.Coast != sample.Gulf),
            true, "Six five-day snapshots in equal coastal and Gulf radii at seed 8; does not imply a fixed ordering or comparative PC ship count.");
    }
    private static void PortPressure()
    {
        var c = WorldCareer();
        var town = c.State.Ports[Target];
        var baseline = c.Rules.Data.Towns[Target];
        town.StormUntil = c.Day + 90;
        town.Leaning = Leaning.Trader;
        town.Wealth = 800;
        town.Stores[Good.Provisions] = baseline.Stores[Good.Provisions].Usual;
        c.Pass(1);
        WorldMeasure(43, "town.daily-wealth-converges-on-local-policy-target", town.Wealth,
            800 + (baseline.Purse * 1.3 - 800) / 200, "Advance one day with a trader governor, sufficient food and no storm.", tolerance: 1e-6);
        JumpTo(c, c.Date.AddDays((int)(29 - c.State.Calendar % 30)));
        town.Leaning = Leaning.Soldier;
        town.Garrison = 20;
        town.Fort = 10;
        town.Stores[Good.Provisions] = baseline.Stores[Good.Provisions].Usual;
        c.Pass(1);
        WorldMeasure(44, "town.soldier-policy-adds-eight-and-one-fort", new[] { town.Garrison, town.Fort }, new[] { 28, 11 },
            "Advance across an actual 30-day town-governor tick with sufficient food and capacity.");

        var start = WorldCareer();
        var port = start.State.Ports[Target];
        port.Garrison = 30;
        port.Fort = 10;
        port.DefenceLoss = .4;
        PrepareArrival(start, Consignment.Soldiers);
        start.Pass(.5);
        WorldMeasure(54, "traffic.troop-arrival-garrison-increase", port.Garrison - 30, 45,
            "Resolve a real offscreen addressed troop delivery at a town below its muster ceiling.", 200);
        WorldMeasure(54, "traffic.troop-arrival-fort-and-readiness", port.Fort == 14 && Math.Abs(port.DefenceLoss - .22) < 1e-8, true,
            "The same voyage delivers repairs and recovers readiness.");

        start = WorldCareer();
        port = start.State.Ports[Target];
        port.Purse = 300;
        port.DefenceLoss = .5;
        var pay = PrepareArrival(start, Consignment.Payroll, 500);
        pay.Gold = 250;
        start.Pass(.5);
        WorldMeasure(55, "traffic.half-payroll-delivers-only-remaining-gold", port.Purse - 300, 250,
            "Resolve a half-funded 500-peso payroll in the addressed recipient town.");
        WorldMeasure(55, "traffic.short-payroll-not-treated-as-full", port.DefenceLoss > .34 && port.Tidings.Contains("short of pay", StringComparison.Ordinal),
            true, "Measure both military readiness and its delivered shortage report.");

        start = WorldCareer();
        port = start.State.Ports[Target];
        port.Wealth = 1000;
        port.Heat = 8;
        PrepareArrival(start, Consignment.Governor);
        start.Pass(.5);
        WorldMeasure(58, "traffic.arriving-governor-installs-policy-and-wealth", port.Governor == "Compliance governor" &&
            port.Leaning == Leaning.Trader && port.Heat == 0 && port.Wealth == 1250,
            true, "An addressed nominee replaces the officeholder, changes policy and credits town wealth.");

        start = WorldCareer();
        port = start.State.Ports[Target];
        var governor = port.Governor;
        port.Expected.Add(new Overdue(start.Day + 1, "Compliance packet", "a new governor", [], LostKind: Consignment.Governor));
        start.Pass(2);
        WorldMeasure(92, "traffic.overdue-governor-keeps-officeholder", port.Governor == governor &&
            port.Expected.Count == 0 && port.Tidings.Contains("sitting officeholder", StringComparison.Ordinal),
            true, "Process the due date of a lost governor transport in real time; no assumption about PC unassigned entry frequency.");

        start = WorldCareer();
        port = start.State.Ports[Target];
        var sugarBefore = port.Stores[Good.Sugar];
        PrepareArrival(start, Consignment.Seedlings);
        start.Pass(.5);
        WorldMeasure(94, "traffic.delivered-seedlings-improve-sugar", Math.Abs(port.SugarBonus - .45) < 1e-8 &&
            port.Stores[Good.Sugar] == sugarBefore + 6, true, "An addressed seedling delivery increases production and adds six units of stock.");
    }

    private static Vessel PrepareArrival(Career c, Consignment kind, double payroll = 0)
    {
        var ship = c.State.Vessels.First();
        ship.Dispatch = new Dispatch(Target, kind, null, Leaning: kind == Consignment.Governor ? Leaning.Trader : Leaning.None,
            Recipient: Nation.Spain, Payroll: payroll, GovernorNominee: kind == Consignment.Governor ? "Compliance governor" : null);
        ship.From = "santiago";
        ship.To = Target;
        ship.Lying = false;
        ship.Way = [c.Rules.Chart.Places[Target]];
        return ship;
    }

}
