using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

internal static partial class Program
{
    private static void WorldAudit213To218()
    {
        SupervisedHelmAndNavigation();
        TrafficTreasureAndSmugglers();
        PortStatusAndChartIntelligence();
        BartenderRegionalAdvice();
    }

    private static void SupervisedHelmAndNavigation()
    {
        // WLD-013: Supervised helm pace drops from 5x to 1x at <38m shoals, <170m destination, <280m eligible traffic, and stops on storm/action.
        var c = WorldCareer(8, 1660);
        Require(c.LeavePort());
        var chart = c.Rules.Chart;
        var pilot = new PassagePilot("havana");
        var clearSea = new Vec2(300, 2260);
        c.Stand(clearSea, 0);
        foreach (var existing in c.World.Captains.ToArray()) c.World.Remove(existing.Ship);
        var clearPace = pilot.Pace(c.World);

        Vec2 shoalIn = default, shoalOut = default;
        foreach (var bank in chart.Map.Banks)
        {
            for (var deg = 0; deg < 360; deg += 15)
            {
                var pIn = new Vec2(bank.X, bank.Z) + Vec2.FromBearing(deg, bank.Radius + 18);
                var pOut = new Vec2(bank.X, bank.Z) + Vec2.FromBearing(deg, bank.Radius + 60);
                if (chart.FromShoal(pIn) is > 5 and < 36 && chart.FromShoal(pOut) >= 42 &&
                    (pIn - chart.Aim("havana")).Length > 200 && (pOut - chart.Aim("havana")).Length > 200)
                {
                    (shoalIn, shoalOut) = (pIn, pOut);
                    break;
                }
            }
            if (shoalIn != default) break;
        }
        c.Stand(shoalIn, 0);
        var paceShoalIn = pilot.Pace(c.World);
        c.Stand(shoalOut, 0);
        var paceShoalOut = pilot.Pace(c.World);

        var havana = chart.Aim("havana");
        var seaward = chart.Map.Harbours["havana"].Seaward;
        c.Stand(havana + Vec2.FromBearing(seaward, 140), seaward + 180);
        var paceDestIn = pilot.Pace(c.World);
        c.Stand(havana + Vec2.FromBearing(seaward, 220), seaward + 180);
        var paceDestOut = pilot.Pace(c.World);

        c.Stand(clearSea, 0);
        var other = c.World.AddShip(c.Rules.Ships["sloop"], clearSea + new Vec2(200, 0), 0, "sloop");
        var captain = c.World.AddCaptain(other, Behaviour.Trader, c.Rules.Temperaments.Values.First());
        var paceTrafficIn = pilot.Pace(c.World);
        captain.Behaviour = Behaviour.Follower;
        var paceFollower = pilot.Pace(c.World);
        captain.Behaviour = Behaviour.Trader;
        other.MoveTo(clearSea + new Vec2(320, 0), 0, 0);
        var paceTrafficOut = pilot.Pace(c.World);

        c.Step(new Command.Brew(clearSea + new Vec2(50, 0), 250, 5000));
        var stormStop = pilot.Stop(c.World);
        c.Step(new Command.SetClock(ClockSpeed.Engagement));
        var actionStop = pilot.Stop(c.World);
        WorldMeasure(13, "pilot.pace-thresholds-and-stops",
            new object[] { clearPace, paceShoalIn, paceShoalOut, paceDestIn, paceDestOut, paceTrafficIn, paceFollower, paceTrafficOut, stormStop ?? "", actionStop ?? "" },
            new object[] { 5, 1, 5, 1, 5, 1, 5, 5, "Storm ahead", "Action stations" },
            "Measure PassagePilot pace across clear water, 38 m shoal, 170 m destination, 280 m traffic/follower controls, storm and engagement stops.");

        // WLD-079: Named waterway labels sit in navigable open water gaps, distinct from the 4 passages and 6 waypoints.
        var passages = chart.Map.Passages.Keys.ToHashSet();
        var waypoints = chart.Map.Waypoints.Keys.ToHashSet();
        var mona = chart.Waterways.Single(w => w.Key == "mona_passage").Position;
        var windward = chart.Waterways.Single(w => w.Key == "windward_passage").Position;
        WorldMeasure(79, "atlas.named-waterways-distinct-from-passages-and-waypoints",
            chart.Waterways.Count == 11 &&
            chart.Waterways.All(w => !passages.Contains(w.Key) && !waypoints.Contains(w.Key) && !chart.Places.ContainsKey(w.Key) &&
                chart.FromShore(w.Position) > 0 && chart.StillToSail("havana", w.Position) < 1e6) &&
            mona.X > chart.Map.Harbours["santoDomingo"].Town().X && mona.X < chart.Map.Harbours["sanJuan"].Town().X &&
            windward.X > chart.Map.Harbours["baracoa"].Town().X && windward.X < chart.Map.Harbours["portDePaix"].Town().X,
            true,
            "Verify all 11 named Caribbean waterways occupy navigable sea gaps (including Mona and Windward Passages) without colliding with passages or waypoints.");

        // WLD-081: Sailing against the map boundary clamps inside, reports edge reason + inward bearing, and clears once turning inward.
        var edge = new Career(GameData.Rules, 8, difficulty: Difficulty.Landsman, startYear: 1660);
        edge.State.Peace = double.MaxValue;
        Require(edge.LeavePort());
        var north = edge.Rules.Chart.Map.North;
        edge.Stand(new Vec2(-1220, north + 2), 0);
        for (var i = 0; i < 6; i++) edge.Step(new Command.HoldWind(180, 1.0));
        var hitEdge = edge.Player.AtChartEdge;
        var clamped = Math.Abs(edge.Player.Position.Z - north) < 1e-4;
        var warning = edge.ChartEdgeWarning();
        edge.Stand(new Vec2(-1220, north + 300), 180);
        edge.Step(new Command.HoldWind(0, 1.0));
        var cleared = !edge.Player.AtChartEdge && edge.ChartEdgeWarning() is null;
        WorldMeasure(81, "edge.boundary-clamp-warning-and-inward-turn",
            hitEdge && clamped && warning is not null && warning.Contains("south", StringComparison.OrdinalIgnoreCase) && cleared,
            true,
            "Sail into the northern map boundary, inspect AtChartEdge and inward guidance, then turn southward onto charted water.");

        // WLD-082: Easiest-difficulty open-water return courses versus active-course, coastal, and higher-difficulty controls.
        var openWater = new Vec2(300, 2260);
        edge.Stand(openWater, 0);
        var guides = edge.OpenWaterReturnCourses(5);
        var prompt = edge.LandsmanOpenWaterPrompt(null);
        var withCourse = edge.LandsmanOpenWaterPrompt("havana");
        var able = WorldCareer(8, 1660);
        Require(able.LeavePort());
        able.Stand(openWater, 0);
        var ablePrompt = able.LandsmanOpenWaterPrompt(null);
        WorldMeasure(82, "offshore.landsman-open-water-return-courses",
            edge.IsFarAtSea && guides.Count == 5 && prompt is not null && prompt.Harbour == guides[0].Harbour &&
            guides.All(g => g.PassageDays > 0 && g.DistanceMetres > 0) && withCourse is null && ablePrompt is null,
            true,
            "Compare Landsman open-water return courses against an already-plotted course and an Able Seaman control in the same open sea.");
    }

    private static void TrafficTreasureAndSmugglers()
    {
        // WLD-049: Wealthy routes outside silver convoy season autonomously launch independent treasure ships; poor-wealth control launches none.
        var rich = WorldCareer(8, 1660);
        Require(rich.LeavePort());
        JumpTo(rich, new DateOnly(1660, 7, 1));
        rich.Pass(45);
        var treasure = rich.State.Vessels.FirstOrDefault(v => v.Dispatch?.Purpose == Consignment.Treasure && rich.State.SilverConvoy?.Includes(v.Id) != true);

        var poor = WorldCareer(8, 1660);
        Require(poor.LeavePort());
        JumpTo(poor, new DateOnly(1660, 7, 1));
        foreach (var p in poor.State.Ports.Values) { p.Wealth = 1200; p.Purse = 1200; }
        foreach (var v in poor.State.Vessels) if (v.Dispatch?.Purpose == Consignment.Treasure) v.Dispatch = null;
        poor.Pass(45);
        var poorCount = poor.State.Vessels.Count(v => v.Dispatch?.Purpose == Consignment.Treasure);

        WorldMeasure(49, "traffic.independent-treasure-ship-wealth-gate",
            rich.State.SilverConvoy is null && treasure is not null && rich.Purpose(treasure) == "treasure ship" &&
            treasure.Dispatch!.Payroll >= 1200 && treasure.Gold >= treasure.Dispatch.Payroll && poorCount == 0,
            true,
            "Trace autonomous July merchant launches (outside convoy season) on rich ports versus a depressed-wealth control.");

        // WLD-051: Active war autonomously launches blockade-running smugglers with distinct sighting label; universal peace launches none; boat smuggling preserved.
        var war = WorldCareer(8, 1660);
        Require(war.LeavePort());
        Vessel? runner = null;
        for (var d = 0; d < 45 && runner is null; d++)
        {
            war.Pass(1);
            runner = war.State.Vessels.FirstOrDefault(v => v.Dispatch?.Purpose == Consignment.Smuggler && !v.Lying);
        }
        var ordinary = war.State.Vessels.First(v => v.Trade == Trade.Merchant && v.Dispatch is null or { Purpose: Consignment.None });
        var peace = WorldCareer(8, 1660);
        Require(peace.LeavePort());
        foreach (var pact in peace.State.Pacts) { pact.Crown = false; pact.Local = false; pact.Until = 0; }
        foreach (var v in peace.State.Vessels) if (v.Dispatch?.Purpose == Consignment.Smuggler) v.Dispatch = null;
        var peaceSmugglers = 0;
        for (var d = 0; d < 45; d++)
        {
            peace.Pass(1);
            peaceSmugglers += peace.State.Vessels.Count(v => v.Dispatch?.Purpose == Consignment.Smuggler);
        }
        var smuggleBoat = WorldCareer(8, 1660);
        Require(smuggleBoat.LeavePort());
        smuggleBoat.State.Standing[Nation.Spain] = -100;
        smuggleBoat.Stand(smuggleBoat.Rules.Chart.Aim("havana"), 0);
        smuggleBoat.Company.Cargo[Good.Luxuries] = 5;
        var boatOffer = smuggleBoat.Boatload(Good.Luxuries, 2);

        WorldMeasure(51, "traffic.wartime-smuggler-role-and-peace-control",
            runner is not null && war.Purpose(runner) == "smuggler" && war.Purpose(ordinary) == "merchant" &&
            war.AtWar(runner.Nation, war.RulerOf(runner.To)) && peaceSmugglers == 0 && boatOffer is { Pesos: > 0 },
            true,
            "Trace autonomous wartime smuggler launches versus a universal-peace control and confirm player boat smuggling remains intact.");
    }

    private static void PortStatusAndChartIntelligence()
    {
        var c = WorldCareer(8, 1660);
        const string portKey = "havana";
        var story = c.Town(portKey).Story;
        var p = c.State.Ports[portKey];
        p.Wealth = 900; p.Population = 800; p.Garrison = 40;
        var lean = c.AssessPort(portKey);
        p.Wealth = 6500; p.Population = 12000; p.Garrison = 260;
        var rich = c.AssessPort(portKey);
        c.TriggerMalariaOutbreak(portKey);
        var sick = c.AssessPort(portKey);

        WorldMeasure(45, "port.arrival-wealth-bands-and-local-story",
            lean.WealthBand == 0 && rich.WealthBand == 4 && lean.ArrivalNote != rich.ArrivalNote && c.Town(portKey).Story == story,
            true,
            "Compare lean and flourishing wealth bands for Havana while verifying its authored local story remains intact.");

        WorldMeasure(46, "port.dynamic-settlement-and-inhabitant-classes",
            new[] { lean.SettlementClass, rich.SettlementClass, lean.Inhabitants, rich.Inhabitants, sick.Inhabitants },
            new[] { "Small settlement", "Grand citadel", "Struggling", "Affluent", "Hard-pressed" },
            "Verify dynamic settlement and inhabitant classification across lean, flourishing and malaria states.");

        // WLD-072, WLD-073, WLD-076: Graded chart indicators, 1600/1620 non-zero wealth rings, and layer visibility.
        var early1600 = WorldCareer(8, 1600);
        var early1620 = WorldCareer(8, 1620);
        var rings1600 = early1600.ActivePorts.Count(k => ChartSymbols.WealthTier(early1600.State.Ports[k].Wealth) >= 2);
        var rings1620 = early1620.ActivePorts.Count(k => ChartSymbols.WealthTier(early1620.State.Ports[k].Wealth) >= 2);
        var filters = new ChartFilterState { Wealth = false };
        WorldMeasure(72, "chart.graded-wealth-tiers-and-early-eras",
            ChartSymbols.WealthTier(1499) == 0 && ChartSymbols.WealthTier(1500) == 1 &&
            ChartSymbols.WealthTier(4999) == 2 && ChartSymbols.WealthTier(5000) == 3 &&
            rings1600 > 0 && rings1620 > 0 && !filters.ShowsVessel(isMilitary: false) && filters.ShowsVessel(isMilitary: true),
            true,
            "Check graded wealth thresholds at 4,999 vs 5,000, non-zero 1600/1620 rings, and non-military vessel filtering.");

        var militaryOff = new ChartFilterState { Soldiers = false };
        WorldMeasure(73, "chart.graded-garrison-tiers-and-layer-visibility",
            new object[] { ChartSymbols.GarrisonTier(99), ChartSymbols.GarrisonTier(120), ChartSymbols.GarrisonTier(150), ChartSymbols.GarrisonTier(250), militaryOff.ShowsVessel(true), militaryOff.ShowsVessel(false) },
            new object[] { 0, 1, 2, 3, false, true },
            "Check graded garrison tiers at 99, 120, 150 and 250 soldiers alongside Soldiers-layer traffic visibility.");

        var meanPop = early1620.ActiveMeanPopulation;
        WorldMeasure(76, "chart.population-dot-tiers-scale-with-regional-mean",
            ChartSymbols.PopulationTier(early1620.State.Ports["havana"].Population, meanPop) >
            ChartSymbols.PopulationTier(early1620.State.Ports["eleuthera"].Population, meanPop) &&
            ChartSymbols.PopulationTier(early1620.State.Ports["havana"].Population, meanPop) is >= 2 and <= 4,
            true,
            "Verify known-port population dot tier scales relative to active regional mean population.");

        // WLD-077: Unknown vs known chart port detail panel, including a yardless harbour.
        var intel = WorldCareer(8, 1660);
        Require(intel.LeavePort());
        intel.State.Notebook.Clear();
        var unknown = intel.ChartPortDetail("havana");
        var yardless = intel.ChartPortDetail(intel.ActivePorts.First(k => intel.Town(k).Yard <= 0));
        Enter(intel, "havana");
        Require(intel.LeavePort());
        var known = intel.ChartPortDetail("havana");
        WorldMeasure(77, "chart.detail-panel-knowledge-levels-and-yardless-port",
            unknown.Report is null && unknown.Assessment is null && unknown.HasYard &&
            !yardless.HasYard && yardless.YardSummary == "No shipyard" &&
            known.Report is not null && known.Assessment is not null &&
            known.Report.Garrison == intel.State.Ports["havana"].Garrison &&
            known.Report.Prices.Count == Career.Goods.Length && known.YardSummary.Contains("rating", StringComparison.Ordinal),
            true,
            "Compare ChartPortDetail for an unknown port, a yardless harbour, and the same port after obtaining a dated report.");

        // WLD-074 & WLD-078: Romance progress stages, kidnapping route gate, and three-state rival chart pins + expiry.
        var stageCareer = WorldCareer(8, 1690);
        var p1 = stageCareer.Rules.Data.Partners[0];
        var p2 = stageCareer.Rules.Data.Partners[1];
        stageCareer.State.Partners.Add(new Partner { Id = p1.Id, Relationship = Relationship.Acquaintance });
        stageCareer.State.Partners.Add(new Partner { Id = p2.Id, Relationship = Relationship.Courtship, Memory = p2.Preference, Favour = true, Gift = true });
        var captor = stageCareer.State.Vessels.First();
        captor.Lying = false;
        captor.From = "santiago";
        captor.To = "havana";
        captor.Way = stageCareer.Rules.Chart.Route("santiago", "havana").ToArray();
        stageCareer.State.Kidnapping = new KidnappingCase
        {
            PartnerId = p2.Id, CaptorName = Career.MendozaName, VesselId = captor.Id, VesselName = captor.Name,
            FromPort = "santiago", ToPort = "havana", StartedDay = stageCareer.Day, LeadGiven = false,
        };
        var routeBeforeLead = stageCareer.ActivePursuitTracks().Any(t => t.Vessel.Id == captor.Id);
        stageCareer.State.Kidnapping.LeadGiven = true;
        var routeAfterLead = stageCareer.ActivePursuitTracks().Any(t => t.Vessel.Id == captor.Id);
        WorldMeasure(74, "chart.partner-stages-and-kidnapping-route",
            new object[] {
                ChartSymbols.PartnerStage(stageCareer.PartnerStatus(p1)),
                ChartSymbols.PartnerStage(stageCareer.PartnerStatus(p2)),
                ChartSymbols.PartnerStage(Relationship.Married),
                ChartSymbols.PartnerStage(Relationship.Estranged),
                routeBeforeLead, routeAfterLead
            },
            new object[] { 1, 3, 4, 0, false, true },
            "Compare chart romance stages across Acquaintance, Courtship, Married and Estranged alongside the LeadGiven kidnapping route gate.");

        var rival = stageCareer.State.Rivals.First(r => stageCareer.RivalShip(r) is not null);
        var rShip = stageCareer.RivalShip(rival)!;
        rival.Encounters.Intel = new RivalIntel(rShip.Position, stageCareer.Day, "Rumour", null, "", RivalStatus.Active, HasSighting: false);
        var stateHome = stageCareer.RivalChartPins().Single(pin => pin.Captain == rival).State;
        rival.Encounters.Intel = new RivalIntel(rShip.Position, stageCareer.Day, "Tavern", null, "", RivalStatus.Active, HasSighting: true);
        var stateSeen = stageCareer.RivalChartPins().Single(pin => pin.Captain == rival).State;
        rival.Encounters.Intel = new RivalIntel(rShip.Position, stageCareer.Day, "Tavern", null, "", RivalStatus.Active, ReportedDestination: "havana", HasSighting: true);
        var stateTravel = stageCareer.RivalChartPins().Single(pin => pin.Captain == rival).State;
        stageCareer.World.Skip(95);
        stageCareer.State.Calendar = (long)stageCareer.Day;
        stageCareer.State.Moved = stageCareer.Day;
        var expired = stageCareer.RivalChartPins().Single(pin => pin.Captain == rival);
        WorldMeasure(78, "chart.rival-three-states-and-sighting-expiry",
            new object[] { stateHome.ToString(), stateSeen.ToString(), stateTravel.ToString(), expired.State.ToString(), expired.SightingExpired },
            new object[] { "HomeOnly", "LastSeen", "Travelling", "HomeOnly", true },
            "Verify HomeOnly, LastSeen and Travelling rival chart pin states and HomeOnly fallback after 90-day sighting expiry.");
    }

    private static void BartenderRegionalAdvice()
    {
        // WLD-083: Regional demographic/raid advice in wealthy, underpopulated, and well-defended crown towns while keeping urgent needs first.
        var c = WorldCareer(8, 1660);
        var haven = c.Settlements.First(s => s.Kind == SettlementKind.Haven);
        var wealthyPort = c.HavenRaidTargets(c.Rules.Chart.Aim(haven.Mark)).First();
        var village = c.Settlements.First(s => s.Kind == SettlementKind.Village);
        var defendedPort = c.HavenRaidTargets(c.Rules.Chart.Aim(village.Mark)).First();

        Enter(c, wealthyPort);
        c.State.Ports[wealthyPort].Wealth = 6000;
        c.State.Missions.Clear();
        c.State.Standing[c.RulerOf(wealthyPort)] = 0;
        c.Player.Fit(1, 1, crew: c.CarryingCrewLimit(c.Player.Kind, c.State.Fittings), guns: c.Flagship.Guns);
        c.Company.Cargo[Good.Provisions] = 20;
        var wealthyTip = c.BartenderService();

        c.Player.Fit(hull: 0.7);
        var repairTip = c.BartenderService();
        c.Player.Fit(hull: 1.0);
        c.Company.Cargo[Good.Provisions] = 0.5;
        var lowFoodTip = c.BartenderService();
        c.Company.Cargo[Good.Provisions] = 20;

        c.State.Ports[wealthyPort].Wealth = 2000;
        c.State.Ports[wealthyPort].Population = 400;
        var settlerTip = c.BartenderRegionalOpportunity();

        Enter(c, defendedPort);
        c.State.Ports[defendedPort].Wealth = 2000;
        c.State.Ports[defendedPort].Population = 20000;
        c.State.Ports[defendedPort].Garrison = 180;
        var canoeTip = c.BartenderRegionalOpportunity();

        Enter(c, "tortuga");
        var havenTip = c.BartenderRegionalOpportunity();

        WorldMeasure(83, "bartender.regional-sponsor-advice-and-critical-priorities",
            wealthyTip is not null && wealthyTip.Text.Contains("raiders", StringComparison.OrdinalIgnoreCase) &&
            repairTip is not null && repairTip.Text.Contains("shipwright", StringComparison.OrdinalIgnoreCase) &&
            lowFoodTip is not null && lowFoodTip.Text.Contains("provisions", StringComparison.OrdinalIgnoreCase) &&
            settlerTip is not null && settlerTip.Text.Contains("settlers", StringComparison.OrdinalIgnoreCase) &&
            canoeTip is not null && canoeTip.Text.Contains("canoe", StringComparison.OrdinalIgnoreCase) &&
            havenTip is null,
            true,
            "Ask the bartender in wealthy, underpopulated and well-defended crown towns versus damaged-hull, low-food and pirate-haven controls.");
    }
}
