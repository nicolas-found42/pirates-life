using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

internal static partial class Program
{
    private static void DispatchAndSettlementServices()
    {
        CivicServices();
        MinorServices();
        RegionalCargo();
        ScheduledVoyages();
        EnvironmentalRoutes();
    }

    private static (Career Career, Settlement Site, CivicEscortOffer Offer) CivicOffer(Consignment kind)
    {
        foreach (var days in new[] { 0, 30 })
        {
            var c = WorldCareer();
            c.Pass(days);
            var site = c.Settlements.First(s => s.Kind == SettlementKind.European);
            VisitMinor(c, site);
            if (c.CivicEscortOffers(site).FirstOrDefault(o => o.Kind == kind) is { } offer)
                return (c, site, offer);
        }
        throw new InvalidOperationException($"The independent 30-day tests did not offer {kind} at the mayor.");
    }

    private static void CivicServices()
    {
        var (c, site, settlers) = CivicOffer(Consignment.Settlers);
        var offered = c.CivicEscortOffers(site);
        WorldMeasure(22, "civic.settler-offers-avoid-hostile-or-warring-rulers",
            offered.Count is >= 1 and <= 4 && offered.All(o => o.Pay == 320 &&
            !c.Hostile(c.RulerOf(o.ToPort)) && !c.AtWar(o.Nation, c.RulerOf(o.ToPort))), true,
            "Visit a real European settlement during its settler phase. The UI fetch limit and PC geographic radius are outside this probe.");
        var clockBefore = site.CivicEscortUntil;
        var cabinet = c.CivicEscortOffers(site).ToArray();
        Require(c.AcceptCivicEscort(site, settlers.ToPort));
        WorldMeasure(96, "civic.inspect-is-free-and-acceptance-starts-45-day-cooldown",
            clockBefore == 0 && cabinet.Length == offered.Count && site.CivicEscortUntil == c.Day + 45 &&
            c.CivicEscortOffers(site).Count == 0, true, "Read repeated offers and take a named civic voyage at the same settlement.");

        (c, site, var governor) = CivicOffer(Consignment.Governor);
        WorldMeasure(59, "civic.governor-offer-launches-named-escort",
            governor.Pay == 420 && c.AcceptCivicEscort(site, governor.ToPort).Done &&
            c.State.Vessels.Any(v => v.Id == governor.Vessel && v.Dispatch is { Purpose: Consignment.Governor } &&
                v.Dispatch.Destination == governor.ToPort && v.Dispatch.GovernorNominee == governor.Nominee),
            true, "Accept the mayor's named governor offer during the other rotation phase.");
        Require(c.LeaveSettlement());
        var carrier = c.State.Vessels.Single(v => v.Id == governor.Vessel);
        var destination = c.State.Ports[governor.ToPort];
        var sitting = destination.Governor;
        if (carrier.Lying) c.Pass(carrier.SailsOn - c.Day + .4);
        c.Lose(carrier, byPlayer: true);
        var expected = destination.Expected.Single(e => e.LostKind == Consignment.Governor);
        WorldMeasure(23, "civic.lost-nominee-is-reported-after-voyage-deadline",
            destination.Governor == sitting && expected.Day > c.Day, true,
            "Intercept the accepted governor escort and inspect the incumbent and scheduled loss notice.");

        c = WorldCareer();
        c.Company.Chest = 2000;
        var mission = c.Settlements.First(s => s.Kind == SettlementKind.Mission);
        var near = c.NearestCrownHarbourTo(mission.Mark, Nation.Spain);
        VisitMinor(c, mission);
        c.State.Standing[Nation.Spain] = -20;
        c.State.Ports[near].Heat = 10;
        var cash = c.Purse;
        var earlier = c.Day;
        Require(c.AbbotIntercede(Nation.Spain));
        WorldMeasure(61, "abbot.local-letter-cost-time-and-effect", cash - c.Purse == 180 && c.Day - earlier == 1 &&
            c.State.Standing[Nation.Spain] == 0 && c.State.Ports[near].Heat == 0 && mission.IntercededUntil - earlier == 90 &&
            !c.State.Vessels.Any(v => v.Dispatch?.Purpose == Consignment.Amnesty),
            true, "Use the abbot's immediate intercession disposition with negative standing, no relic and no separate priest voyage.");

        c = WorldCareer();
        var village = c.Settlements.First(s => s.Kind == SettlementKind.European);
        var home = c.ActivePorts.First(port => c.RulerOf(port) == village.Nation);
        c.State.Ports[home].Garrison = 20;
        c.Company.Chest = 1000;
        VisitMinor(c, village);
        cash = c.Purse;
        Require(c.DispatchReinforcement(village, home));
        var reinforcement = c.State.Vessels.Single(v => v.Dispatch?.Purpose == Consignment.Reinforcement);
        var fee = cash - c.Purse;
        Require(c.LeaveSettlement());
        ArriveDispatch(c, reinforcement);
        WorldMeasure(39, "civic.reinforcement-pays-and-patrols-on-arrival", fee == 180 &&
            reinforcement.PatrolHarbour == home && Math.Abs(reinforcement.PatrolUntil - c.Day - 180) < .5 &&
            c.State.Ports[home].Garrison >= 30, true, "Pay for the coastal mayor's warship at a weak friendly port; resolve actual patrol arrival.");
    }

    private static void MinorServices()
    {
        var c = WorldCareer();
        c.Company.Chest = 1000;
        var sites = c.Settlements.Where(s => s.Kind is SettlementKind.Mission or SettlementKind.Village).DistinctBy(s => s.Kind).ToArray();
        foreach (var site in sites)
        {
            VisitMinor(c, site);
            c.State.Wound = 15;
            c.Company.Morale = 98;
            Require(c.TendAtSettlement());
            WorldMeasure(99, $"care.{site.Kind.ToString().ToLowerInvariant()}-wounds-and-morale",
                c.State.Wound == 7 && c.Company.Morale == 100 && !c.TendAtSettlement().Done, true,
                "Use a real healer with a 15-day wound and high morale; retry on the same day.");

            var cash = c.Purse;
            var pieces = c.LostCities.Sum(city => city.Pieces.Count);
            Require(c.AskSettlementForLostCity(site));
            WorldMeasure(100, $"ruins.{site.Kind.ToString().ToLowerInvariant()}-gift-buys-piece",
                cash - c.Purse == 150 && c.LostCities.Sum(city => city.Pieces.Count) == pieces + 1, true,
                "Obtain a real lost-city fragment from a settlement leader without their preferred item.");
            Require(c.LeaveSettlement());
        }

        RunMayorOrder(delivery: false);
        RunMayorOrder(delivery: true);

        c = WorldCareer();
        c.Company.Chest = 1000;
        var chief = c.Settlements.First(s => s.Kind == SettlementKind.Village);
        VisitMinor(c, chief);
        var cities = c.HavenRaidTargets(c.Rules.Chart.Aim(chief.Mark)).ToArray();
        var town = c.State.Ports[cities[0]];
        town.Garrison = 40;
        town.Fort = 4;
        var cashBefore = c.Purse;
        var day = c.Day;
        Require(c.CommissionVillageRaid(chief, cities[0]));
        var canoe = c.State.Vessels.Single(v => v.Dispatch?.Purpose == Consignment.VillageRaid);
        WorldMeasure(62, "chief.commission-charge-destination-and-cooldown", cities.Length is >= 1 and <= 4 &&
            cashBefore - c.Purse == 160 && chief.RaidCooldownUntil == day + 60 && canoe.To == cities[0] &&
            !c.CommissionVillageRaid(chief, cities[0]).Done, true, "Pay a village chief and inspect the real dispatched flotilla and immediate rejection of a duplicate.");
        Require(c.LeaveSettlement());
        var stronger = Career.Load(c.Rules, c.Save(), "Overmatched canoe");
        stronger.State.Ports[cities[0]].Garrison = 5000;
        stronger.State.Ports[cities[0]].Fort = 100;
        var other = stronger.State.Vessels.Single(v => v.Id == canoe.Id);
        ArriveDispatch(stronger, other);
        ArriveDispatch(c, canoe);
        WorldMeasure(20, "chief.canoes-damage-weak-town-but-not-a-strong-one",
            town.Garrison == 28 && town.Fort == 1 &&
            stronger.State.Ports[cities[0]].Garrison == 5000 && stronger.State.Ports[cities[0]].Fort == 100,
            true, "Compare arrivals of the same canoe order on cloned campaigns with weak and strong defenders.");

        c = WorldCareer();
        var donor = c.Settlements.First(s => s.Kind == SettlementKind.Mission && s.HasHolyRelic);
        var receiver = c.HolyRelicDestinations(donor).First();
        VisitMinor(c, donor);
        Require(c.DispatchHolyRelic(donor, receiver));
        var relic = c.State.Vessels.Single(v => v.Dispatch?.Purpose == Consignment.Relic);
        Require(c.LeaveSettlement());
        if (relic.Lying) c.Pass(relic.SailsOn - c.Day + .4);
        var lost = Career.Load(c.Rules, c.Save(), "Relic intercepted");
        lost.Lose(lost.State.Vessels.Single(v => v.Id == relic.Id), byPlayer: true);
        ArriveDispatch(c, relic);
        WorldMeasure(26, "relic.delivery-transfers-custody-loss-does-not",
            !donor.HasHolyRelic && !donor.RelicInTransit && receiver.HasHolyRelic &&
            !lost.ActiveSettlement(donor.Mark)!.HasHolyRelic && !lost.ActiveSettlement(receiver.Mark)!.HasHolyRelic,
            true, "Compare the actual mission-to-mission blessing delivery and intercepted voyage. PC flags alone do not establish physical custody.");
    }

    private static void RunMayorOrder(bool delivery)
    {
        for (var month = 0; month < 3; month++)
        {
            var c = WorldCareer();
            c.Company.Chest = 1000;
            var site = c.Settlements.First(s => s.Kind == SettlementKind.European);
            c.Pass(month * 30);
            VisitMinor(c, site);
            if (site.Job is { } job && (job.Kind == SettlementJobKind.MayorDispatch) == delivery)
            {
                var before = c.Company.Chest;
                if (!delivery) c.Company.Cargo[job.Cargo!.Value] = job.Tons;
                Require(c.ActOnMayorJob());
                if (delivery)
                {
                    var pending = c.Company.Chest == before && job.Accepted && !job.Completed;
                    Require(c.LeaveSettlement());
                    Enter(c, job.TargetPort!);
                    WorldMeasure(98, "mayor.letter-pays-only-at-named-port", pending && job.Completed && c.Company.Chest - before == 220,
                        true, "Take the generated mayor job and bring it to its named harbour.");
                }
                else
                    WorldMeasure(97, "mayor.supply-job-debits-cargo-and-pays-once",
                        job.Completed && c.Company.Cargo[job.Cargo!.Value] == 0 && c.Company.Chest - before == job.Pay &&
                        !c.ActOnMayorJob().Done && job is { Tons: 6, Pay: 180 } or { Tons: 4, Pay: 340 },
                        true, "Deliver exactly the requested stores at the current settlement; repeat the same request.");
                return;
            }
        }
        throw new InvalidOperationException($"Mayor job rotation did not produce a delivery={delivery} fixture.");
    }

    private static void RegionalCargo()
    {
        var c = WorldCareer();
        var port = c.State.Ports[Target];
        port.Wealth = 1000;
        var ship = PrepareArrival(c, Consignment.Supplies);
        ship.Cargo.Clear();
        ship.Cargo[Good.Provisions] = 6;
        c.Pass(.5);
        WorldMeasure(56, "traffic.grain-carrier-delivery-increases-wealth", port.Wealth - 1000, 6,
            "Resolve a real addressed six-ton relief carrier. The decompiled PC case has no independently established delivery effect.");

        c = WorldCareer();
        port = c.State.Ports[Target];
        c.TriggerMalariaOutbreak(Target);
        WorldMeasure(91, "town.malaria-starts-90-day-sickness", port.MalariaUntil - c.Day, 90,
            "Trigger the real outbreak handler before observing autonomous medicine logistics.");
        c.Pass(1);
        var medicine = c.State.Vessels.FirstOrDefault(v => v.Dispatch is { Purpose: Consignment.Medicine, Destination: Target })
            ?? throw new InvalidOperationException("No medicine voyage for the controlled Baracoa outbreak.");
        ArriveDispatch(c, medicine);
        WorldMeasure(91, "town.medicine-arrival-clears-outbreak-and-sets-news", !c.MalariaPorts.Contains(Target) &&
            port.MalariaUntil <= c.Day && port.TidingsUntil > c.Day, true, "Advance an automatically dispatched medicine voyage to its recipient.");
        var expires = port.TidingsUntil;
        Enter(c, Target);
        var fresh = c.Knows(Target)?.Event.Contains(medicine.Name, StringComparison.Ordinal) == true;
        JumpTo(c, c.Date.AddDays((int)Math.Ceiling(expires - c.Day) + 1));
        WorldMeasure(89, "news.medicine-delivery-report-expires", fresh && c.Knows(Target)?.Event.Length == 0,
            true, "Read current port knowledge before and after the dated medicine delivery news expires.");

        c = WorldCareer();
        port = c.State.Ports[Target];
        port.Population = 2000;
        port.Stores[Good.Provisions] = c.Rules.Data.Towns[Target].Stores[Good.Provisions].Usual;
        var basePopulation = c.Rules.Data.Towns[Target].Population;
        JumpTo(c, c.Date.AddDays(29));
        c.Pass(1);
        WorldMeasure(90, "town.monthly-population-adjustment-without-arrival", port.Population - 2000, (basePopulation - 2000) / 26,
            "Advance over a real month boundary with sufficient food, no illness and an initial town below its population baseline.");

        c = WorldCareer();
        foreach (var voyage in c.State.Vessels) voyage.Dispatch = null;
        var rumourVessel = c.State.Vessels.First();
        rumourVessel.Dispatch = new Dispatch(Target, Consignment.Soldiers, null);
        rumourVessel.From = "tortuga";
        rumourVessel.To = Target;
        rumourVessel.Position = c.Rules.Chart.Aim("tortuga");
        rumourVessel.Lying = false;
        rumourVessel.Spared = false;
        rumourVessel.Way = c.Rules.Chart.Route("tortuga", Target).ToArray();
        var known = c.State.Vessels.Select(v => v.Id).ToArray();
        var lead = c.BarmaidLeads().FirstOrDefault(r => r.Kind == BarmaidLeadKind.Transport);
        if (lead is null) throw new InvalidOperationException("No barmaid transport lead at the fixture port.");
        Require(c.RecordTavernLead(lead));
        WorldMeasure(69, "news.transport-lead-refers-to-existing-voyage", lead.VesselId == rumourVessel.Id &&
            c.CurrentTavernReports.Any(r => r.VesselId == rumourVessel.Id) && known.SequenceEqual(c.State.Vessels.Select(v => v.Id)),
            true, "Hear and record a nearby barmaid transport lead. The observed PC handler is a different path.");
    }

    private static void ScheduledVoyages()
    {
        var seeded = WorldCareer();
        var missions = seeded.Settlements.Where(s => s.Kind == SettlementKind.Mission).ToArray();
        WorldMeasure(115, "relic.opening-missions-with-custody", new[] { missions.Length, missions.Count(s => s.HasHolyRelic) },
            new[] { 6, 2 }, "Sample realized initial settlement state before any dispatch.");

        var earlySeedlings = false;
        var sentRelic = false;
        var uncommissionedRaid = false;
        var official = new HashSet<Consignment>();
        for (ulong seed = 1; seed <= 32; seed++)
        {
            var c = WorldCareer(seed, 1660);
            Require(c.LeavePort());
            c.Pass(120);
            official.UnionWith(c.State.Vessels.Where(v => v.Trade == Trade.Warship && v.Dispatch is not null).Select(v => v.Dispatch!.Purpose));
            var orders = c.State.Vessels.Select(v => v.Dispatch?.Purpose).ToArray();
            uncommissionedRaid |= orders.Any(order => order is Consignment.VillageRaid or Consignment.PirateRaid);
            earlySeedlings |= orders.Contains(Consignment.Seedlings);
            if (sentRelic && official.Contains(Consignment.Governor) && official.Contains(Consignment.Soldiers) && official.Contains(Consignment.Settlers) && seed >= 8)
                break;

            JumpTo(c, Career.OpeningDate(c.StartYear).AddDays(239));
            c.Pass(1);
            sentRelic |= c.State.Vessels.Any(v => v.Dispatch?.Purpose == Consignment.Relic);
        }
        WorldMeasure(114, "calendar.no-autonomous-seedlings-at-day-120", earlySeedlings, false,
            "Observe initialized 1660 careers on day 120 without commissioning; measures an earlier ineligible stage, not the later launch rate.");
        WorldMeasure(115, "calendar.autonomous-relic-voyage-appears", sentRelic, true,
            "Multiple independent 1660 careers with donor and recipient missions cross the day-240 boundary without player commissioning.");

        var reinforced = WorldCareer();
        Require(reinforced.LeavePort());
        var target = reinforced.ActivePorts.First(port => reinforced.RulerOf(port) == Nation.Spain && reinforced.CanChangeRuler(port));
        var defence = reinforced.State.Ports[target];
        defence.Garrison = 12;
        defence.Fort = 4;
        var invader = reinforced.LaunchAutonomousInvasion(Nation.France, target)
            ?? throw new InvalidOperationException("The controlled invasion did not launch.");
        defence.Garrison = 5000;
        defence.Fort = 100;
        ArriveDispatch(reinforced, invader);
        WorldMeasure(65, "calendar.invasion-rechecks-a-reinforced-target", reinforced.RulerOf(target) == Nation.Spain, true,
            "Resolve a genuinely launched invasion against defenders reinforced before arrival. The scheduled launch rate is outside this fixture.");
        WorldMeasure(64, "calendar.idle-snapshots-do-not-contain-commissioned-raids", uncommissionedRaid, false,
            "Observe idle calendar advancement and samples with no player commissions. Short-lived orders between sample days are outside the check.");
        WorldMeasure(95, "traffic.idle-warship-assignments-span-civic-and-military-orders",
            official.Contains(Consignment.Governor) && official.Contains(Consignment.Soldiers) && official.Contains(Consignment.Settlers),
            true, "Observe actual dispatches on ordinary simulated warships in early 1660 careers, with no direct dispatch injection.");
    }

    private static void EnvironmentalRoutes()
    {
        var c = WorldCareer();
        Require(c.LeavePort());
        c.Stand(c.Rules.Chart.Aim("santiago"), 90);
        c.Step(new Command.HoldWind(90, 1));
        var favourable = c.PassageDays("havana");
        c.Step(new Command.HoldWind(270, .7));
        var contrary = c.PassageDays("havana");
        WorldMeasure(12, "pilot.eta-uses-changing-wind", favourable > 0 && contrary > favourable,
            true, "Compute real plotted passage estimates at Santiago with prevailing wind and a weaker headwind.");
        var old = c.Player.Position;
        var walk = GateWalk(AtTown());
        var ashore = AtTown();
        var path = GateWalk(ashore);
        var safe = Enumerable.Range(0, 8).Select(i => ashore.ShoreStep(path, i * 45)).First(p => ashore.CannotWalkAshore(path, p) is null);
        Require(ashore.WalkAshore(path, safe));
        WorldMeasure(80, "shore.walk-leaves-the-flagship-at-its-berth", ashore.Player.Position == path.Ship && path.Party != path.Beach &&
            walk.Ship == path.Ship && old != path.Ship, true, "Send and move a shore party while inspecting the actual flagship's unchanged position.");

        var storm = WorldCareer();
        Require(storm.LeavePort());
        var target = storm.State.Ports[Target];
        target.Fort = 12;
        var stock = target.Stores[Good.Provisions];
        storm.Step(new Command.Brew(storm.Rules.Chart.Aim(Target), 900, 10000));
        storm.Pass(1);
        WorldMeasure(110, "storm.distant-harbour-damage", target.Fort == 8 && target.Stores[Good.Provisions] < stock * .7 &&
            target.StormUntil > storm.Day && storm.Offing != Target,
            true, "Advance one day with an actual simulated storm centred on a different port.");
    }
}
