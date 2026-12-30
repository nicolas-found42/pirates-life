using OnTheAccount.Sim;
using OnTheAccount.Tests;

namespace CareerCompliance;

internal static partial class Probe
{
    private static IEnumerable<Observation> WorldEvents() =>
        WorldBeginnings().Concat(CrownVoyages()).Concat(CivicVoyages()).Concat(RaidingVoyages())
            .Concat(EscortOrders()).Concat(RivalIntelligence());

    private static IEnumerable<Observation> WorldBeginnings()
    {
        var eras = new[] { 1600, 1620, 1640, 1660, 1680 };
        var careers = eras.Select(year => Start(year: year, seed: 8)).ToArray();
        yield return new("WLD-002.career.markets-by-era", null, careers.Select(c => c.ActivePorts.Count()).ToArray(),
            "Count accessible markets on each initialized world before departure from Tortuga.",
            new[] { 37, 41, 48, 52, 51 });
        yield return new("WLD-041.career.havana-opening-population", null,
            careers.Select(c => c.State.Ports["havana"].Population).ToArray(),
            "Read live Havana population across five seed-8 historical openings.",
            new[] { 7345, 8475, 9605, 10735, 11300 });
        yield return new("WLD-042.career.havana-opening-economy-and-defense", null,
            careers.Select(c => new[] { c.State.Ports["havana"].Wealth, c.State.Ports["havana"].Garrison }).ToArray(),
            "Match the initial Havana wealth and garrison in the five seed-8 era fixtures.",
            new[] { new[] { 4290, 222 }, new[] { 4950, 231 }, new[] { 5610, 240 }, new[] { 6270, 249 }, new[] { 6600, 253 } });
        var world = Reopen(careers[2]);
        var other = Start(year: 1640, seed: 9);
        yield return new("WLD-015.career.communities-reload", null,
            new object[] { world.Settlements.Select(s => s.Mark).Distinct().Count(),
                world.Settlements.Count(s => s.Kind == SettlementKind.European),
                world.Settlements.Count(s => s.Kind == SettlementKind.Mission),
                world.Settlements.Count(s => s.Kind == SettlementKind.Village),
                world.Settlements.Count(s => s.Kind == SettlementKind.Haven),
                world.Settlements.Select(s => s.Mark).SequenceEqual(careers[2].Settlements.Select(s => s.Mark)),
                world.Settlements.Select(s => s.Mark).SequenceEqual(other.Settlements.Select(s => s.Mark)) },
            "Survey the dated 1640 world for unique occupied sites, counts by kind and identical selected marks after save and reopen, then compare a different seed.",
            new object[] { 34, 16, 6, 6, 6, true, false });
        yield return new("WLD-047.career.first-community-manifests", null,
            new[] { SettlementKind.Haven, SettlementKind.Village, SettlementKind.Mission, SettlementKind.European }
                .Select(kind => world.Settlements.First(s => s.Kind == kind))
                .Select(s => new[] { s.Purse, s.Recruits, s.Provisions, s.StapleStock }).ToArray(),
            "Opening purse, recruits, provisions and staple stock at a generated settlement of each of the four kinds.",
            new[] { new[] { 420, 10, 10, 12 }, new[] { 220, 0, 10, 12 }, new[] { 240, 0, 14, 12 }, new[] { 320, 6, 10, 12 } });
    }

    private static IEnumerable<Observation> CrownVoyages()
    {
        const Nation england = Nation.England;
        const Nation spain = Nation.Spain;
        var c = Offshore();
        var allied = c.ReportedRelations(england).Allies.Contains(spain);
        c.Proclaim(new Decree(england, spain, War: true, Local: 200));
        var real = c.AtWar(england, spain);
        var heardAtSea = c.ThoughtAtWar(england, spain);
        Call(c, "curacao");
        var heardInNeutralPort = c.ThoughtAtWar(england, spain);
        Call(c, "santiago");
        var reportedByCrown = c.ReportedRelations(england).Foes.Contains(spain);
        var reportedAlly = c.ReportedRelations(england).Allies.Contains(spain);
        c.Pass(203);
        yield return new("PLT-061.career.delayed-crown-news", null,
            new[] { allied, real, heardAtSea, heardInNeutralPort, reportedByCrown, reportedAlly },
            "An English–Spanish local war is staged through Proclaim. Real relations move immediately, while neutral Curaçao stays uninformed and Santiago updates the audience's enemies and allies.",
            new[] { true, true, false, false, true, false });
        yield return new("PLT-015.career.local-war-expiry", null,
            c.AtWar(england, spain), "Advance an actual local war by 203 days past its 200-day term and inspect strategic relations.", false);

        c = Offshore();
        Call(c, "portRoyal");
        c.With(england).Rank = 5;
        c.State.Standing[england] = 90;
        Done(c.CallSupport());
        var secondCall = c.CallSupport().Done;
        var consort = c.ConsortShip ?? throw new InvalidOperationException("No assigned navy ship after the support call.");
        var actualWarship = consort is { Trade: Trade.Warship, Nation: Nation.England };
        c = Reopen(c);
        var sameConsort = c.ConsortShip?.Id == consort.Id;
        c.Pass(62);
        yield return new("PLT-013.career.support-warship", null,
            new[] { actualWarship, secondCall, sameConsort, c.ConsortShip is null },
            "The Vice-Admiral calls an existing English warship, is refused a repeat call, reopens with the same consort, then loses her at the end of the term.",
            new[] { true, false, true, true });

        c = Offshore();
        c.Company.Fortune = 5000;
        c.State.Standing[spain] = -60;
        Call(c, "portRoyal");
        for (var day = 0; day < 90 && c.NoEnvoy(spain) is not null; day++) c.Pass(1);
        Done(c.SendEnvoy(spain));
        var required = RequireDispatch(c, Consignment.Envoy);
        AwaitDeparture(c, required);
        var lost = Reopen(c);
        var lostShip = lost.State.Vessels.Single(v => v.Id == required.Id);
        lost.Lose(lostShip);
        var beforeArrival = c.State.Standing[spain];
        var beforeLoss = lost.State.Standing[spain];
        Arrive(c, required);
        yield return new("PLT-022.career.envoy-arrival-versus-loss", null,
            new object[] { Math.Round(c.State.Standing[spain] - beforeArrival, 1),
                c.With(spain).Envoy, Math.Round(lost.State.Standing[spain] - beforeLoss, 1) },
            "Pay for the named envoy, branch through a save and compare actual delivery with destruction of the same scheduled hull.",
            new object[] { 22, false, 0 });
    }

    private static IEnumerable<Observation> CivicVoyages()
    {
        var c = Offshore();
        c.Company.Chest = 1000;
        var origin = Visit(c, SettlementKind.European);
        var target = c.SeedlingTargets(origin).First();
        var purse = c.Purse;
        var oldStanding = c.State.Standing[origin.Nation];
        Done(c.DispatchSeedlings(origin, target));
        var dispatch = RequireDispatch(c, Consignment.Seedlings);
        var reserved = dispatch.Lying && dispatch.SailsOn > c.Day;
        yield return new("WLD-060.career.seedling-launch", null,
            new object[] { purse - c.Purse, Math.Round(c.State.Standing[origin.Nation] - oldStanding, 1),
                c.Purpose(dispatch) },
            "Use the mayor's seedling offer at a European settlement. Check actual spend, immediate standing and purpose attached to the named vessel.",
            new object[] { 80, 3, "sugar seedlings" });
        yield return new("WLD-030.career.charter-reserves-real-hull", null,
            reserved && c.IsActivePort(dispatch.From),
            "A seedling charter is on a specific vessel still lying at an active major berth before its scheduled departure.",
            true);
        Done(c.LeaveSettlement());
        AwaitDeparture(c, dispatch);
        var lost = Reopen(c);
        lost.Lose(lost.State.Vessels.Single(v => v.Id == dispatch.Id), byPlayer: true);
        var port = c.State.Ports[target];
        var crop = port.SugarBonus;
        Arrive(c, dispatch);
        yield return new("WLD-024.career.seedling-delivery-versus-loss", null,
            new object[] { Math.Round(port.SugarBonus - crop, 2),
                lost.State.Ports[target].SugarBonus == crop,
                lost.State.Ports[target].Expected.Any(item => item.LostKind == Consignment.Seedlings) },
            "A matching charter resolves by offscreen delivery versus loss after reopening. Compare the crop modifier and the actual overdue queue.",
            new object[] { .45, true, true });

        c = Offshore();
        c.Company.Chest = 1000;
        var healer = Visit(c, SettlementKind.Village);
        var sick = c.NearestCrownHarbourTo(healer.Mark, Nation.Spain);
        c.TriggerMalariaOutbreak(sick);
        var outbreak = c.MalariaPorts.Contains(sick);
        purse = c.Purse;
        Done(c.DispatchMedicine(sick));
        var medicine = RequireDispatch(c, Consignment.Medicine);
        Done(c.LeaveSettlement());
        AwaitDeparture(c, medicine);
        lost = Reopen(c);
        lost.TriggerMalariaOutbreak(sick);
        lost.Lose(lost.State.Vessels.Single(v => v.Id == medicine.Id), byPlayer: true);
        var overdue = lost.State.Ports[sick].Expected.Single(item => item.LostKind == Consignment.Medicine);
        lost.Pass(overdue.Day - lost.Day + 1.1);
        Arrive(c, medicine);
        yield return new("WLD-021.career.medicine-delivery-versus-loss", null,
            new object[] { outbreak, purse - c.Purse, c.MalariaPorts.Contains(sick),
                lost.State.Ports[sick].Tidings.Contains("malaria", StringComparison.OrdinalIgnoreCase) },
            "Launch paid relief during a seeded outbreak. Offscreen delivery cures the illness, while interception consumes the same dispatch and eventually publishes loss news.",
            new object[] { true, 120, false, true });

        c = Offshore();
        c.Company.Chest = 1000;
        var abbot = Visit(c, SettlementKind.Mission);
        var nearest = c.NearestCrownHarbourTo(abbot.Mark, Nation.Spain);
        c.State.Ports[nearest].Heat = 25;
        c.State.Standing[Nation.Spain] = -85;
        purse = c.Purse;
        Done(c.DispatchAmnestyPriest(Nation.Spain));
        var priest = RequireDispatch(c, Consignment.Amnesty);
        var hostileBefore = c.Hostile(Nation.Spain);
        Done(c.LeaveSettlement());
        AwaitDeparture(c, priest);
        lost = Reopen(c);
        lost.Lose(lost.State.Vessels.Single(v => v.Id == priest.Id), byPlayer: true);
        Arrive(c, priest);
        yield return new("WLD-025.career.priest-delivery-versus-loss", null,
            new object[] { purse - c.Purse, hostileBefore, c.Hostile(Nation.Spain), lost.Hostile(Nation.Spain),
                c.State.Ports[nearest].Heat },
            "The abbot dispatch leaves hostility in force on departure. Branch delivery and loss through the same vessel and inspect actual standing and heat.",
            new object[] { 220, true, false, true, 0 });
    }

    private static IEnumerable<Observation> RaidingVoyages()
    {
        var c = Offshore();
        c.Company.Chest = 5000;
        var haven = Visit(c, SettlementKind.Haven);
        var target = c.HavenRaidTargets(c.Rules.Chart.Aim(haven.Mark)).First();
        var port = c.State.Ports[target];
        port.Garrison = 30;
        port.Fort = 10;
        c.State.Renown.Fear = 0;
        var price = c.HavenRaidCost(target);
        var purse = c.Purse;
        Done(c.CommissionHavenRaid(target));
        var raider = RequireDispatch(c, Consignment.PirateRaid);
        yield return new("WLD-063.career.haven-raid-fee-and-lock", null,
            new object[] { price, purse - c.Purse, c.CommissionHavenRaid(target).Done },
            "Haven commission against a 30-man garrison with no fear discount spends the quoted amount and blocks a second order.",
            new object[] { 420, 420, false });
        Done(c.LeaveSettlement());
        AwaitDeparture(c, raider);
        var repelled = Reopen(c);
        var stopped = Reopen(c);
        var guarded = repelled.State.Ports[target];
        guarded.Garrison = 5000;
        guarded.Fort = 100;
        var guardedRaider = repelled.State.Vessels.Single(v => v.Id == raider.Id);
        Arrive(repelled, guardedRaider);
        var stoppedShip = stopped.State.Vessels.Single(v => v.Id == raider.Id);
        stopped.Lose(stoppedShip, byPlayer: true);
        var delayed = stopped.State.Ports[target].Expected.Single(item => item.LostKind == Consignment.PirateRaid);
        stopped.Pass(delayed.Day - stopped.Day + 1.1);
        var before = port.Garrison;
        var fortune = port.Wealth;
        Arrive(c, raider);
        yield return new("WLD-027.career.raid-arrival-and-repulse", null,
            new object[] { before - port.Garrison, port.Wealth < fortune, guarded.Garrison,
                guarded.Tidings.Contains("repelled", StringComparison.OrdinalIgnoreCase) },
            "Branch one commissioned route between its weak target and reinforced defenses, then trigger the actual world arrival for both branches.",
            new object[] { 18, true, 5000, true });
        yield return new("WLD-093.career.intercepted-raid-warning", null,
            stopped.State.Ports[target].Tidings.Contains("intercepted", StringComparison.OrdinalIgnoreCase),
            "The third version of the same raid is intercepted before landfall. The actual overdue timer publishes its own town news.", true);

        c = Offshore();
        target = c.ActivePorts.First(key => c.RulerOf(key) == Nation.Spain && c.CanChangeRuler(key));
        port = c.State.Ports[target];
        port.Garrison = 12;
        port.Fort = 4;
        var invader = c.LaunchAutonomousInvasion(Nation.France, target)
            ?? throw new InvalidOperationException("Could not stage a real invasion vessel.");
        Arrive(c, invader);
        var reopened = Reopen(c);
        yield return new("WLD-028.career.invasion-delivery", null,
            new object[] { reopened.RulerOf(target).ToString(), reopened.State.Ports[target].Tidings.Contains("invasion", StringComparison.OrdinalIgnoreCase),
                reopened.Knows(target) is null },
            "Stage a wartime invasion at a weak Spanish port with 12 soldiers and 4 fort points. Remote delivery changes the ruler without a fabricated visit, and survives reload.",
            new object[] { "France", true, true });

        c = Offshore();
        var village = c.Settlements.First(s => s.Kind == SettlementKind.Village);
        var colonists = c.LaunchColonialExpedition(Nation.Spain, village)
            ?? throw new InvalidOperationException("Could not stage colonial sailing.");
        Arrive(c, colonists);
        var result = Reopen(c).ActiveSettlement(village.Mark)
            ?? throw new InvalidOperationException("The settlement did not survive the colonial arrival.");
        yield return new("WLD-029.career.village-conversion", null,
            new object[] { result.Kind.ToString(), result.Nation.ToString(), result.Prosperity.ToString(), result.Purse, result.Recruits },
            "A staged colonial expedition resolves through the world arrival path. Save and reload the new settlement and verify the new civic state.",
            new object[] { "European", "Spain", "Poor", 220, 4 });
    }


    private static IEnumerable<Observation> EscortOrders()
    {
        var (c, order) = FindDiplomaticContract();
        var terms = order.Decree!;
        var skipped = Reopen(c);
        var intercepted = Reopen(c);
        Done(skipped.LeavePort());
        var noDispatch = skipped.State.Vessels.All(v => v.Dispatch?.Decree != terms);
        var commissioned = new[] { c, intercepted }.Select(attempt =>
        {
            var offer = attempt.Offers.Single(m => m.Id == order.Id);
            Done(attempt.Accept(offer));
            var reserved = attempt.ShipOf(offer) ?? throw new InvalidOperationException("No reserved envoy.");
            var unladen = reserved.Dispatch is null;
            Done(attempt.LeavePort());
            var cargo = reserved.Dispatch?.Decree == terms && reserved.To == offer.To
                && reserved.Name == offer.Ship;
            return (Ship: reserved, Unladen: unladen, Cargo: cargo);
        }).ToArray();
        yield return new("PLT-024.career.accepted-diplomatic-cargo", null,
            new[] { noDispatch, commissioned.All(run => run.Unladen), commissioned.All(run => run.Cargo) },
            "A sourced governor escort is left unaccepted in one branch, then accepted but kept in port before departure in the other branches. Only the latter departures carry the actual terms.",
            new[] { true, true, true });
        var before = c.AtWar(terms.By, terms.With);
        intercepted.Lose(commissioned[1].Ship);
        Arrive(c, commissioned[0].Ship);
        yield return new("WLD-068.career.diplomatic-terms-arrival-versus-interception", null,
            new[] { before != terms.War, c.AtWar(terms.By, terms.With) == terms.War,
                intercepted.AtWar(terms.By, terms.With) == before,
                intercepted.State.Missions.Single(m => m.Id == order.Id).State == Progress.Failed },
            "Matching accepted escorts branch to remote delivery and actual vessel loss. Only delivery proclaims terms, and loss resolves the escort as failed. This checks a player-accepted escort and leaves autonomous replacement timing separate.",
            new[] { true, true, true, true });
    }

    private static (Career Career, Mission Contract) FindDiplomaticContract()
    {
        for (ulong seed = 1; seed < 9; seed++)
        {
            var c = new Career(GameData.Rules, seed);
            c.State.Peace = double.MaxValue;
            foreach (var port in c.ActivePorts.ToArray())
            {
                var ruler = c.RulerOf(port);
                foreach (var crown in Career.Crowns)
                {
                    c.With(crown).Rank = crown == ruler ? 2 : 0;
                    c.State.Standing[crown] = crown == ruler ? 30 : 0;
                }

                if (c.State.InPort is not null) Done(c.LeavePort());
                c.Stand(c.Rules.Chart.Aim(port), 0);
                if (!c.EnterPort().Done) continue;
                if (c.Offers.FirstOrDefault(m => m.Kind == Errand.Escort && m.Decree is not null
                    && c.CannotTake(m) is null) is { } offer)
                    return (c, offer);
            }
        }
        throw new InvalidOperationException("No diplomatic escort found in eight opening seeds.");
    }

    private static IEnumerable<Observation> RivalIntelligence()
    {
        var c = new Career(GameData.Rules, 1);
        var home = c.State.InPort!;
        var rival = c.State.Rivals.First(r => r.Home == home && c.RivalShip(r) is not null);
        var ship = c.RivalShip(rival)!;
        var bank = rival.Fortune;
        yield return new("PLT-054.career.new-rival-hold", null,
            new[] { bank > 0, ship.Gold == 0 },
            "An active named rival at opening has a live vessel with its own hold and separate banked funds. Compare before any play or captures.",
            new[] { true, true });
        var slots = c.NineRivalsProgress();
        yield return new("PLT-031.career.staged-classic-rivals", null,
            new object[] { slots.Count, slots.Single(s => s.Id == "roberts").StatusText.Contains("1718", StringComparison.Ordinal),
                c.State.Rivals.Any(r => r.Id == "roberts" && c.RivalShip(r) is not null) },
            "At the 1690 opening, check the exact-nine progress list and the future Roberts entry alongside live vessels.",
            new object[] { 9, true, false });
        ship.Gold = 429;
        Done(c.AskAboutRival(rival, RivalClueSource.Tavern));
        var first = c.RivalIntel(rival)!;
        var firstGold = c.EstimateRivalGold(rival);
        c.Pass(1);
        ship.To = "nassau";
        ship.Lying = false;
        ship.Position = c.Rules.Chart.Clear(c.Rules.Chart.Places[home] + new Vec2(150, 0));
        ship.Way = c.Rules.Chart.RouteFrom(ship.Position, ship.To);
        ship.Along = 0;
        ship.Gold = 79;
        rival.Fortune = bank + 350;
        var second = c.AskAboutRival(rival, RivalClueSource.Tavern);
        Done(second);
        yield return new("PLT-039.career.rival-gold-tavern-estimate", new[] { 400, 0 },
            new[] { firstGold, c.EstimateRivalGold(rival) },
            "Ask for two rumor updates on the same live vessel containing 429 and then 79 pesos. The audited PC rounds down to a hundred, whereas the current tavern uses nearest 50.",
            new[] { 450, 100 });
        var reopened = Reopen(c);
        var sameRival = reopened.State.Rivals.Single(r => r.Id == rival.Id);
        var latest = reopened.RivalIntel(sameRival)!;
        yield return new("PLT-058.career.rival-sighting-and-home", null,
            new object[] { latest.Day > first.Day, latest.At != first.At, sameRival.Home, reopened.RivalReportedDestination(sameRival) ?? "absent" },
            "Follow a fresh dated tavern lead after the vessel changes course, then reopen the save and verify home, destination, witness time and sighting position remain distinct.",
            new object[] { true, true, home, "nassau" });
    }

    private static Career Offshore()
    {
        var c = new Career(GameData.Rules, 7);
        c.State.Peace = double.MaxValue;
        Done(c.LeavePort());
        return c;
    }

    private static void Call(Career c, string port)
    {
        if (c.State.InPort is not null) Done(c.LeavePort());
        c.Stand(c.Rules.Chart.Aim(port), 0);
        Done(c.EnterPort());
    }

    private static Settlement Visit(Career c, SettlementKind kind)
    {
        var site = c.Settlements.First(s => s.Kind == kind);
        c.Stand(c.Rules.Chart.Aim(site.Mark), 0);
        Done(c.VisitSettlement(site));
        return site;
    }

    private static Vessel RequireDispatch(Career career, Consignment purpose) =>
        career.State.Vessels.Single(v => v.Dispatch?.Purpose == purpose);

    private static void AwaitDeparture(Career c, Vessel ship)
    {
        if (ship.Lying) c.Pass(ship.SailsOn - c.Day + .4);
        if (ship.Lying) throw new InvalidOperationException($"The {ship.Name} did not depart.");
    }

    private static void Arrive(Career c, Vessel ship)
    {
        AwaitDeparture(c, ship);
        if (ship.Way.Length < 2) throw new InvalidOperationException($"The {ship.Name} did not have a route.");
        // A fixture positions the ship at the route endpoint. Production traffic processes all arrival effects.
        ship.SailsOn = c.Day - 1;
        ship.Along = ship.Way.Zip(ship.Way.Skip(1), (a, b) => (a - b).Length).Sum() + 100;
        c.Pass(.2);
    }
}
