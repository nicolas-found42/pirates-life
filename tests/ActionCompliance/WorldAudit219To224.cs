using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

internal static partial class Program
{
    private static void WorldAudit219To224()
    {
        ChartEventKnowledgeProbes();
        CivicAndAbbotGuardrailProbes();
        DeliveryAndSeedlingGuardrailProbes();
        ConvoyOutboundAndQuakeRecoveryProbes();
    }

    private static void ChartEventKnowledgeProbes()
    {
        // WLD-075: unobserved live port conditions must never leak onto the chart.
        var c = WorldCareer();
        var unknown = c.ActivePorts.First(p => c.Knows(p) is null);
        var uPort = c.State.Ports[unknown];
        c.TriggerMalariaOutbreak(unknown);
        uPort.StormUntil = c.Day + 30;
        uPort.TreatyUntil = c.Day + 45;
        uPort.Tidings = "Unobserved earthquake";
        uPort.TidingsUntil = c.Day + 60;
        WorldMeasure(75, "chart.unknown-port-hides-live-conditions",
            c.Knows(unknown) is null && c.ChartEventFor(unknown) is null,
            true, "Set live malaria, storm, treaty and tidings on a port without a report; chart event lookup must remain null.");

        // WLD-075: known ports distinguish ongoing conditions from completed dated incidents, survive reload, and retain dated snapshots past 90 days.
        c = WorldCareer();
        c.State.Vessels.Clear();
        c.State.Replacements.Clear();
        var ongoingPort = c.State.Ports["baracoa"];
        c.TriggerMalariaOutbreak("baracoa");
        ongoingPort.StormUntil = c.Day + 30;
        ongoingPort.Tidings = "";
        ongoingPort.TidingsUntil = 0;
        Enter(c, "baracoa");

        var incidentPort = c.State.Ports["santiago"];
        incidentPort.MalariaUntil = 0;
        incidentPort.StormUntil = 0;
        incidentPort.TreatyUntil = 0;
        incidentPort.Tidings = "Relief flour landed";
        incidentPort.TidingsUntil = c.Day + 60;
        Enter(c, "santiago");
        var ongoing = c.ChartEventFor("baracoa");
        var incident = c.ChartEventFor("santiago");
        Require(c.LeavePort());
        var reloaded = Career.Load(c.Rules, c.Save(), "wld-075-chart-events");
        var rOngoing = reloaded.ChartEventFor("baracoa");
        var rIncident = reloaded.ChartEventFor("santiago");
        reloaded.Pass(91);
        var staleOngoing = reloaded.ChartEventFor("baracoa");
        var staleIncident = reloaded.ChartEventFor("santiago");

        WorldMeasure(75, "chart.distinguishes-ongoing-condition-from-dated-incident",
            ongoing is { Kind: PortChartEventKind.OngoingCondition, Malaria: true, Storm: true, Treaty: false, HasDatedIncident: false, Incident: null, Stale: false, Live: false } &&
            incident is { Kind: PortChartEventKind.DatedIncident, Malaria: false, Storm: false, Treaty: false, HasDatedIncident: true, Incident: "Relief flour landed", Stale: false, Live: true } &&
            rOngoing == ongoing &&
            rIncident is { Kind: PortChartEventKind.DatedIncident, Incident: "Relief flour landed", Stale: false, Live: false } &&
            staleOngoing is { Kind: PortChartEventKind.OngoingCondition, Malaria: true, Storm: true, Stale: true, Live: false } &&
            staleIncident is { Kind: PortChartEventKind.DatedIncident, Incident: "Relief flour landed", Stale: true, Live: false },
            true, "Visit one port with ongoing malaria/storm and another with only completed tidings; verify kind separation, save/reload fidelity, and dated 90-day staleness.");

        // WLD-075: after 60-day tidings expiry on revisit, the completed incident clears while an active ongoing condition remains.
        c = WorldCareer();
        c.State.Vessels.Clear();
        c.State.Replacements.Clear();
        var port = c.State.Ports["baracoa"];
        port.TreatyUntil = c.Day + 120;
        port.Tidings = "Medicine arrived";
        port.TidingsUntil = c.Day + 60;
        Enter(c, "baracoa");
        var beforeExpiry = c.ChartEventFor("baracoa");
        Require(c.LeavePort());
        c.Pass(61);
        Enter(c, "baracoa");
        var afterExpiry = c.ChartEventFor("baracoa");
        WorldMeasure(75, "chart.revisit-clears-expired-incident-keeps-ongoing-condition",
            beforeExpiry is { Kind: PortChartEventKind.OngoingCondition, Treaty: true, HasDatedIncident: true, Incident: "Medicine arrived" } &&
            afterExpiry is { Kind: PortChartEventKind.OngoingCondition, Treaty: true, HasDatedIncident: false, Incident: null },
            true, "Revisit a port with both a 120-day treaty and 60-day tidings after 61 days; expired tidings clear while ongoing treaty remains.");
    }

    private static void CivicAndAbbotGuardrailProbes()
    {
        // WLD-022: civic escort offers surface four distinct destination crowns when all four are peaceful, non-hostile, and idle ships exist.
        var c = WorldCareer();
        foreach (var pact in c.State.Pacts) { pact.Crown = false; pact.Local = null; }
        foreach (var nation in new[] { Nation.Spain, Nation.England, Nation.France, Nation.Netherlands })
            c.State.Standing[nation] = 0;
        foreach (var p in c.State.Ports.Values) p.Heat = 0;
        c.State.Missions.Clear();
        var mayor = c.Settlements.First(s => s.Kind == SettlementKind.European);
        foreach (var ship in c.State.Vessels.Where(v => v.Nation == mayor.Nation))
        {
            ship.Lying = true;
            ship.Dispatch = null;
            ship.SailsOn = double.MaxValue;
        }
        VisitMinor(c, mayor);
        var offers = c.CivicEscortOffers(mayor);
        WorldMeasure(22, "civic.four-distinct-crowns-when-eligible",
            offers.Count == 4 && offers.Select(o => c.RulerOf(o.ToPort)).Distinct().Count() == 4,
            true, "Visit a European settlement when all four crowns are at peace, non-hostile, and idle patron vessels are available.");

        // WLD-061: Abbot's one-day local letter clears only the nearest crown harbour's heat and never cools/reopens distant shut ports.
        c = WorldCareer();
        c.Company.Chest = 2000;
        var mission = c.Settlements.First(s => s.Kind == SettlementKind.Mission);
        var near = c.NearestCrownHarbourTo(mission.Mark, Nation.Spain);
        var distant = c.ActivePorts.First(p => c.RulerOf(p) == Nation.Spain && p != near);
        VisitMinor(c, mission);
        c.State.Standing[Nation.Spain] = -25;
        c.State.Ports[near].Heat = 40;
        c.State.Ports[distant].Heat = 180;
        Require(c.AbbotIntercede(Nation.Spain));
        WorldMeasure(61, "abbot.local-letter-preserves-distant-heat",
            c.State.Standing[Nation.Spain] > -10 && c.State.Ports[near].Heat == 0 && c.State.Ports[distant].Heat > 120,
            true, "Send a one-day local abbot intercession letter with a distant Spanish harbour shut at heat 180; distant port stays shut rather than dropping to 60.");
    }

    private static void DeliveryAndSeedlingGuardrailProbes()
    {
        // WLD-054: troop transport arrival never reduces a garrison already above base purse/8.
        var c = WorldCareer();
        var port = c.State.Ports[Target];
        port.Garrison = 200;
        port.DefenceLoss = .30;
        PrepareArrival(c, Consignment.Soldiers);
        c.Pass(.5);
        WorldMeasure(54, "traffic.troop-arrival-preserves-overcap-garrison",
            port.Garrison == 200 && port.DefenceLoss < .25,
            true, "Resolve a troop transport at Baracoa (base purse/8 = 112) when garrison already stands at 200.");

        // WLD-091: overdue medicine loss never inflates a small port's population above its pre-loss value.
        c = WorldCareer();
        c.TriggerMalariaOutbreak(Target);
        port = c.State.Ports[Target];
        port.Population = 80;
        port.Expected.Add(new Overdue(c.Day + 1, "Late Boat", "vital medicines", [], LostKind: Consignment.Medicine));
        c.Pass(2);
        WorldMeasure(91, "town.overdue-medicine-does-not-inflate-small-port",
            port.Population <= 80,
            true, "Resolve an overdue medicine loss at a port with population 80 (below the 100 floor).");

        // WLD-060: seedling dispatch enforces home-crown, < 1.8 cap, and one active shipment at a time.
        c = WorldCareer();
        c.Company.Chest = 1000;
        var mayor = c.Settlements.First(s => s.Kind == SettlementKind.European && c.ActivePorts.Count(p => c.RulerOf(p) == s.Nation) >= 3);
        var homes = c.ActivePorts.Where(p => c.RulerOf(p) == mayor.Nation).ToArray();
        var foreign = c.ActivePorts.First(p => c.RulerOf(p) != mayor.Nation);
        c.State.Ports[homes[0]].SugarBonus = 1.85;
        c.State.Ports[homes[1]].SugarBonus = 0.2;
        c.State.Ports[homes[2]].SugarBonus = 0.5;
        VisitMinor(c, mayor);
        var rejectsForeign = c.CannotDispatchSeedlings(mayor, foreign) is not null;
        var rejectsCapped = c.CannotDispatchSeedlings(mayor, homes[0]) is not null;
        var acceptsClean = c.CannotDispatchSeedlings(mayor, homes[2]) is null && c.DispatchSeedlings(mayor, homes[2]).Done;
        var rejectsDuplicate = c.CannotDispatchSeedlings(mayor, homes[1]) is not null && !c.DispatchSeedlings(mayor, homes[1]).Done;
        WorldMeasure(60, "seedling.rejects-capped-foreign-and-duplicate-dispatch",
            rejectsForeign && rejectsCapped && acceptsClean && rejectsDuplicate,
            true, "Test seedling dispatch guardrails for foreign crown, >= 1.8 sugar bonus, and a second simultaneous seedling voyage.");
    }

    private static void ConvoyOutboundAndQuakeRecoveryProbes()
    {
        // WLD-033: outbound Havana -> Florida convoy transports load Havana export cargo alongside their 6,000-peso silver vault.
        var (c, _, before) = AssembleFleet(1692, ["cumana", "cartagena", "veracruz", "santiago"]);
        var convoy = c.State.SilverConvoy ?? throw new InvalidOperationException("April 1692 convoy did not assemble.");
        foreach (var id in convoy.Transports.Append(convoy.Escort!.Value))
        {
            var ship = c.State.Vessels.Single(v => v.Id == id);
            ship.From = ship.To = "havana";
            ship.Position = c.Rules.Chart.Places["havana"];
            ship.Lying = true;
            ship.Cargo.Clear();
            ship.Way = [];
        }
        convoy.Leg = SilverConvoyLeg.Coasting;
        convoy.StopIndex = convoy.Stops.Count - 1;
        c.Pass(1);
        var outboundShips = convoy.Transports.Select(id => c.State.Vessels.Single(v => v.Id == id)).ToArray();
        WorldMeasure(33, "convoy.outbound-carries-export-cargo-and-vault",
            convoy.Leg == SilverConvoyLeg.Outbound &&
            outboundShips.All(v => v.To == "florida" && Math.Abs(v.Gold - (before[v.Id] + 6000)) < 1e-6 && v.Laden > 0),
            true, "Launch the assembled 1692 silver convoy from Havana to Florida Channel and verify both silver vault and export cargo.");

        // WLD-113: Port Royal earthquake explains food disruption explicitly and recovers trade weight from 0.35 to 1.0 over 720 days.
        c = WorldCareer();
        JumpTo(c, new DateOnly(1692, 6, 6));
        var beforeWeight = c.PortTradeWeight("portRoyal");
        c.Pass(1);
        var why = c.Ask("portRoyal", Good.Provisions).Why;
        var quakeWeight = c.PortTradeWeight("portRoyal");
        JumpTo(c, new DateOnly(1693, 6, 2)); // 360 days after 7 June 1692
        var midWeight = c.PortTradeWeight("portRoyal");
        JumpTo(c, new DateOnly(1694, 5, 29)); // 721 days after 7 June 1692
        var recoveredWeight = c.PortTradeWeight("portRoyal");

        // The two disruptions can expire hours apart on the same calendar day.
        var fractional = WorldCareer();
        JumpTo(fractional, new DateOnly(1692, 6, 6));
        fractional.Pass(0.20);
        fractional.Pass(1);
        var quakeExpiry = fractional.Day + 90;
        JumpTo(fractional, new DateOnly(1692, 9, 5));
        fractional.Pass(0.05);
        var lastHours = fractional.Ask("portRoyal", Good.Provisions).Why;
        var raided = Career.Load(fractional.Rules, fractional.Save(), "Port Royal after plunder");
        raided.State.Ports["portRoyal"].RaidUntil[Good.Provisions] = quakeExpiry + 0.30;
        raided.Pass(0.25);
        var raidOnly = raided.Ask("portRoyal", Good.Provisions).Why;
        WorldMeasure(113, "quake.disruption-wording-and-trade-weight-recovery",
            Math.Abs(beforeWeight - 1.0) < 1e-6 &&
            why.Contains("Earthquake food disruption", StringComparison.Ordinal) &&
            !why.Contains("Raided shipping", StringComparison.Ordinal) &&
            why.Contains("Harbour rebuilding", StringComparison.Ordinal) &&
            lastHours.Contains("Earthquake food disruption", StringComparison.Ordinal) &&
            raidOnly.Contains("Raided shipping", StringComparison.Ordinal) &&
            !raidOnly.Contains("Earthquake food disruption", StringComparison.Ordinal) &&
            Math.Abs(quakeWeight - 0.35) < 1e-6 &&
            Math.Abs(midWeight - 0.675) < 1e-3 &&
            Math.Abs(recoveredWeight - 1.0) < 1e-6,
            true, "Advance across the 7 June 1692 Port Royal earthquake and sample Provisions Ask() wording plus trade weight at day 0 (0.35), day 360 (0.675), and day 721 (1.0).");
    }
}
