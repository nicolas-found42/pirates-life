using OnTheAccount.Sim;
using OnTheAccount.Tests;

namespace CareerCompliance;

internal static partial class Probe
{
    private static IEnumerable<Observation> Promotion()
    {
        const Nation crown = Nation.England;
        var c = Start(home: true);
        var ranks = new List<string>();
        var thresholds = new List<double>();
        var grants = new List<int>();
        while (c.NextRank(crown) is { } next)
        {
            c.State.Standing[crown] = next.Standing;
            var acreage = c.With(crown).LandAcres;
            Done(c.AcceptHonour());
            ranks.Add(c.RankOf(crown)!.Title);
            thresholds.Add(next.Standing);
            grants.Add(c.With(crown).LandAcres - acreage);
        }
        yield return new("PLT-001.career.crown-titles",
            new[] { "Commission", "Captain", "Major", "Colonel", "Admiral", "Baron", "Count", "Marquis", "Duke" }, ranks,
            "Every rank is acquired through one real governor action on a fixture advanced to each threshold. Comparison is the original title ladder recorded in PLT-001.",
            new[] { "Privateer", "Captain", "Commodore", "Knight", "Vice-Admiral", "Lieutenant-Governor" });
        yield return new("PLT-001.career.promotion-thresholds", null, thresholds,
            "The live next-rank thresholds exposed to the player while acquiring the six titles at the governor.",
            new[] { 10, 25, 40, 55, 75, 90 });
        yield return new("PLT-003.career.same-audience", null,
            c.PromotionCeremonies.Count() == 6 && c.State.InPort == "barbados" && c.Day == 0,
            "All six ranks accepted without a departure or a time jump, with six distinct recorded promotion ceremonies.", true);
        yield return new("PLT-008.career.fixed-land", null, grants,
            "Actual land added at each first acceptance in the fixed ladder, measured before and after the public promotion action.",
            new[] { 0, 50, 100, 150, 250, 500 });

        c.With(crown).Rank = 1;
        c = Reopen(c);
        var landBefore = c.With(crown).LandAcres;
        var historyBefore = c.PromotionCeremonies.Count();
        Done(c.AcceptHonour());
        yield return new("PLT-008.career.reappointments-no-double-credit", null,
            new[] { c.With(crown).Rank, c.With(crown).LandAcres - landBefore, c.PromotionCeremonies.Count() - historyBefore },
            "A seeded demotion from the previously earned sixth rank is saved and opened before claiming Captain again. No new grant or ceremony is added.",
            new[] { 2, 0, 0 });

        c = Start(home: true);
        c.State.Standing[crown] = 9;
        c.State.Ports["barbados"].Heat = 150;
        var blocked = c.AcceptHonour().Done;
        c.State.Standing[crown] = 10;
        yield return new("PLT-002.career.national-threshold", null, new[] { blocked, c.AcceptHonour().Done },
            "A captain already in port with identical local heat tries commissioning one point short and exactly at the national threshold.", new[] { false, true });

        c = Start();
        var harbour = "barbados";
        c.State.Standing[crown] = -39;
        var open = c.PortAllowsEntry(harbour);
        var before = c.Bounty(crown);
        c.State.Standing[crown] = -40;
        var closed = c.PortAllowsEntry(harbour);
        var bounty = c.Bounty(crown);
        yield return new("PLT-019.career.hostility-boundary", null, new[] { open, closed },
            "Matched approaches with no local heat and otherwise unchanged captain, at −39 and −40 crown standing.", new[] { true, false });
        yield return new("PLT-020.career.bounty-boundary", null, new[] { before, bounty },
            "Captain status bounty quotation at the two sides of the national hostility threshold, at −39 and −40.",
            new[] { 0, 2400 });
        c.Company.Fortune = 10_000;
        var purse = c.Purse;
        var fine = c.Fine(crown);
        Done(c.PayFine(crown));
        var settled = c.State.Standing[crown];
        c.State.Standing[crown] = -40;
        var second = c.Fine(crown);
        yield return new("PLT-022.career.haven-fine", null,
            c.Purse == purse - fine && settled == -15 && second > fine,
            "A haven payment for a quarrel with England debits the actual purse, restores standing and makes the matched repeat quote more expensive.", true);

        c = Start();
        c.State.Standing[crown] = -60;
        c.State.Renown.Word = 34;
        var lowWord = c.AcceptPardon(crown).Done;
        c.State.Renown.Word = 35;
        Done(c.AcceptPardon(crown));
        yield return new("PLT-023.career.haven-pardon", null,
            new object[] { lowWord, c.State.Standing[crown], c.HasPardon(crown), c.With(crown).PardonUntil - c.Day,
                c.With(crown).NextPardon - c.Day },
            "A hostile crown at war refuses at 34 Word and accepts at 35. Read the resulting standing, restraint term and repeat-offer deadline.",
            new object[] { false, -5, true, 365, 1460 });

        c = Start();
        var firstOrders = new DateOnly(1697, 9, 20);
        var beforeOrders = firstOrders.AddDays(-1).DayNumber - c.Date.DayNumber;
        c.World.Skip(beforeOrders);
        c.State.Calendar = (long)c.Day;
        c.State.Moved = c.Day;
        c.Company.Chest = 1000;
        Done(c.Divide());
        var dispatches = c.Log.Count(line => line.Kind == LogKind.Nation
            && line.Text.Contains("were drawn up in Europe", StringComparison.Ordinal));
        yield return new("CAR-043.career.refit-processes-crown-calendar", null,
            new[] { c.State.History, dispatches },
            "A real division begins the day before three dated orders. The refit advances the world, records those orders and emits three separate event lines.",
            new[] { 3, 3 });

        c = Start();
        c.With(Nation.England).Rank = 5;
        c.With(Nation.Spain).Rank = 5;
        c.State.Standing[Nation.England] = 80;
        c.State.Standing[Nation.Spain] = 90;
        c.Proclaim(new Decree(Nation.England, Nation.Spain, War: true));
        var deadline = c.State.Divided?.Until ?? throw new InvalidOperationException("No divided loyalty prompt.");
        c.Pass(deadline - c.Day - 1);
        c = Reopen(c);
        c.Pass(2);
        yield return new("PLT-007.career.divided-loyalty-deadline", null,
            new object[] { deadline, c.With(Nation.England).Rank, c.With(Nation.Spain).Rank, c.State.Divided is null },
            "Two staged Vice-Admiralties and a real war proclamation start a loyalty decision. A save one day before the deadline is reopened and allowed to expire.",
            new object[] { 182, 3, 5, true });
    }

    private static IEnumerable<Observation> PoliticalScenarios() =>
        CrownService().Concat(StandingAtSea()).Concat(HunterDispatch()).Concat(RivalPolitics())
            .Concat(Ensigns()).Concat(ContractPolitics()).Concat(PoliticsAudit());

    private static IEnumerable<Observation> CrownService()
    {
        var fees = new List<double>();
        foreach (var difficulty in Enum.GetValues<Difficulty>())
        {
            var c = Start(difficulty: difficulty, home: true);
            c.Company.Fortune = 4000;
            c.State.Standing[Nation.England] = 10;
            var peers = Career.Crowns.Where(crown => crown != Nation.England).ToArray();
            for (var count = 0; count <= peers.Length; count++)
            {
                var attempt = Reopen(c);
                var before = attempt.Purse;
                Done(attempt.AcceptHonour());
                fees.Add(before - attempt.Purse);
                if (count < peers.Length) c.With(peers[count]).Rank = 1;
            }
        }
        yield return new("PLT-004.career.letter-fees-with-other-commissions", null, fees,
            "Actual commission purchases from the same English governor with 10 standing, at each difficulty and with 0–3 other commissions.",
            Enumerable.Range(0, 4).SelectMany(_ => new[] { 0, 250, 500, 1000 }).ToArray());
        var profile = Start(home: true);
        profile.State.Standing[Nation.England] = -1;
        yield return new("PLT-004.career.negative-standing-refuses-letter", null, profile.AcceptHonour().Done,
            "Attempt to buy a new commission from inside the English town with abundant cash but −1 standing.", false);

        var captain = Start(home: true);
        captain.State.Standing[Nation.England] = 10;
        var noRank = captain.CommissionTarget(Nation.England);
        Done(captain.AcceptHonour());
        var hullsBefore = captain.State.Vessels.Select(v => v.Id).ToArray();
        var enemy = captain.CommissionTarget(Nation.England) ?? throw new InvalidOperationException("No first-commission target.");
        var lawful = captain.Lawful(captain.RulerOf(enemy));
        var smallest = captain.ActivePorts.Where(p => captain.RulerOf(p) == Nation.France && !captain.Rules.Data.Towns[p].Haven)
            .MinBy(p => captain.Rules.Chart.StillToSail(p, captain.Player.Position));
        var noCreatedHull = hullsBefore.SequenceEqual(captain.State.Vessels.Select(v => v.Id));
        Done(captain.Hoist(new Ensign(Colours.Red)));
        yield return new("PLT-005.career.commission-target-gates", null,
            new[] { noRank is null, lawful, enemy == smallest, captain.CommissionTarget(Nation.England) is null },
            "Ask the actual governor target selector before and after accepting an English commission, compare eligible route lengths, then ask with an outlaw flag.",
            new[] { true, true, true, true });
        yield return new("PLT-050.career.briefing-does-not-create-prize", null, noCreatedHull,
            "Resolve the real commission target selection after the purchase and compare the actual living vessels before and after requesting the briefing.", true);

        var ranks = new[] { 0, 2, 3, 4, 5, 6 };
        var recruits = new List<int>();
        var labour = new List<double>();
        var fittings = new List<double>();
        var spread = new List<double>();
        var gunsStillPaid = new List<bool>();
        foreach (var rank in ranks)
        {
            var c = Offshore();
            Call(c, "portRoyal");
            c.With(Nation.England).Rank = rank;
            c.State.Standing[Nation.England] = 80;
            var port = c.State.Ports["portRoyal"];
            port.Men = 40;
            recruits.Add(c.Willing);
            c.Player.Fit(hull: .5, sails: .6, guns: c.Flagship.Guns - 2);
            var repairs = c.QuoteYardWork();
            labour.Add(repairs.Labour);
            gunsStillPaid.Add(repairs.GunPrice > 0 && repairs.Guns == 2 && repairs.Days > 0);
            fittings.Add(c.FittingCost(c.FittingOffers.First()));
            var prices = c.Ask(Good.Sugar);
            spread.Add(prices.Buy - prices.Sell);
        }
        yield return new("PLT-009.career.rank-and-recruiting", null,
            new[] { recruits[1] > recruits[0], recruits[2] == recruits[1], recruits[3] > recruits[2],
                recruits[4] > recruits[3], recruits[5] > recruits[4] },
            "Actual recruit quotes across ranks at Port Royal, with same standing, fixed local manpower and matched company state.",
            new[] { true, true, true, true, true });
        yield return new("PLT-010.career.rank-labor-versus-cannon", null,
            new[] { labour[2] < labour[1], labour[3] < labour[2], labour[4] == 0, labour[5] == 0, gunsStillPaid.All(x => x) },
            "Matched damage and two missing mounted guns. Crown rank changes live yard labour quotes while each quote still requires time and funds for the guns.",
            new[] { true, true, true, true, true });
        yield return new("PLT-011.career.rank-fitting-quotes", null, fittings.Select(cost => Math.Round(cost / fittings[0], 2)).ToArray(),
            "Get a real quote for the same available fitting in one yard across six unchanged captain fixtures.",
            new[] { 1, 1, 1, .75, .5, 0 });
        yield return new("PLT-012.career.rank-merchant-spread", null,
            new[] { spread[3] < spread[2], spread[4] == spread[3], spread[5] < spread[4] },
            "For matched Port Royal markets, compare real initial sugar bid and ask at Commodore, Knight, Vice-Admiral and Lieutenant-Governor.",
            new[] { true, true, true });

        captain = Start(home: true);
        captain.State.Standing[Nation.England] = 24;
        Done(captain.AcceptHonour());
        var message = captain.WhyNoHonour(Nation.England) ?? "";
        yield return new("PLT-049.career.next-rank-standing-report", null,
            message.Contains("Captain at 25", StringComparison.Ordinal) && message.Contains("stand at 24", StringComparison.Ordinal),
            "After a real commission, inspect the blocked governor promotion description at 24 English standing.", true);
    }

    private static IEnumerable<Observation> StandingAtSea()
    {
        var events = new double[2][];
        for (var index = 0; index < events.Length; index++)
        {
            var c = Offshore();
            var at = index == 0 ? c.Rules.Chart.Aim("petitGoave") : new Vec2(-900, 0);
            var victim = c.State.Vessels.First(v => v is { Nation: Nation.France, Trade: Trade.Merchant });
            var ship = PlacePoliticalVessel(c, victim, at, "petitGoave");
            c.State.Standing[Nation.France] = 0;
            c.With(Nation.England).Rank = 1;
            c.State.Standing[Nation.England] = 80;
            for (var tick = 0; tick < 1200 && c.World.Engagement is null; tick++)
            {
                c.Player.MoveTo(at, 90, 5);
                ship.MoveTo(at + new Vec2(120, 0), 90, 5);
                c.Step(new Command.CutClock(true), new Command.Engage(ship.Id, false));
            }
            if (c.World.Engagement is null) throw new InvalidOperationException("Staged French prize did not engage.");
            var attack = c.State.Standing[Nation.France];
            var thanks = c.State.Standing[Nation.England];
            c.Take(ship);
            if (c.Spoils is null) throw new InvalidOperationException("The staged French prize was not taken.");
            var capture = c.State.Standing[Nation.France];
            var heat = c.State.Ports["petitGoave"].Heat;
            Done(c.DecidePrize(PrizeFate.Sink));
            events[index] = [attack, capture, heat, c.State.Standing[Nation.France], Math.Round(thanks, 3)];
        }
        yield return new("PLT-016.career.coastal-versus-distant-prize", null, events.Select(row => row[..4]).ToArray(),
            "Engage and capture the same French vessel near Petit-Goâve and on open water. Measure national penalties and the port incident before and after disposing of the captured hull.",
            new[] { new[] { -5, -11, 45, -11 }, new[] { -5, -11, 0, -11 } });
        yield return new("PLT-017.career.lawful-thanks-above-neutral", null, events.Select(row => row[4]).ToArray(),
            "With an English commission and 80 standing, measure the lawful 0.55 thanks for attacking France after the diminishing return within positive standing.",
            new[] { 81.283, 81.283 });

        var refit = Start();
        refit.State.Standing[Nation.Spain] = -65;
        refit.State.Ports["santiago"].Heat = 180;
        refit.Company.Chest = 1000;
        var ordinary = Reopen(refit);
        Done(ordinary.LeavePort());
        Done(refit.Divide());
        ordinary.Pass(refit.Day - ordinary.Day);
        yield return new("PLT-018.career.no-refit-amnesty", null,
            new object[] { Math.Round(refit.State.Standing[Nation.Spain], 2),
                Math.Round(refit.State.Standing[Nation.Spain] - ordinary.State.Standing[Nation.Spain], 8),
                Math.Round(refit.State.Ports["santiago"].Heat - ordinary.State.Ports["santiago"].Heat, 8),
                refit.PortAllowsEntry("santiago") },
            "Compare actual division to equal calendar passage at sea from the same −65 standing, 180 heat state. The season cools both cases identically and the hostile harbor stays closed.",
            new object[] { -62.2, 0, 0, false });
    }

    private static IEnumerable<Observation> HunterDispatch()
    {
        var c = Start();
        var reserve = c.State.Vessels.Where(v => v is { Nation: Nation.Spain, Trade: Trade.Warship }).Take(2).ToArray();
        GameData.RemoveTraffic(c, v => !reserve.Contains(v));
        var chart = c.Rules.Chart;
        for (var index = 0; index < reserve.Length; index++)
        {
            var vessel = reserve[index];
            vessel.From = vessel.To = index == 0 ? "havana" : "santiago";
            vessel.Position = chart.Places[vessel.From];
            vessel.Lying = true;
            vessel.SailsOn = c.Day + 45;
            vessel.Guns = 18;
            vessel.Crew = 60;
        }
        c.State.Standing[Nation.Spain] = -45;
        c.State.Peace = 0;
        var service = c.With(Nation.Spain);
        service.Seen = new Sighting(chart.Places["havana"], c.Day - 120);
        c.Pass(1);
        var stale = c.State.Vessels.Any(ship => ship.Hunting);
        service.Seen = new Sighting(chart.Places["havana"], c.Day);
        var none = Reopen(c);
        GameData.RemoveTraffic(none, _ => true);
        none.Pass(1);
        c.Pass(1);
        var hunter = c.State.Vessels.Single(v => v.Hunting);
        yield return new("PLT-021.career.fresh-sighting-real-hunter", null,
            new object[] { stale, none.State.Vessels.Any(v => v.Hunting), hunter.Id == reserve[0].Id, hunter.From,
                service.HunterAfter - c.Day },
            "Two real Spanish hulls reserve Havana and Santiago. Compare a stale sighting, a fresh sighting without a hull and a fresh sighting with the closer existing hull.",
            new object[] { false, false, true, "havana", 45 });
    }

    private static Ship PlacePoliticalVessel(Career c, Vessel vessel, Vec2 at, string destination)
    {
        var near = at + new Vec2(120, 0);
        c.Player.MoveTo(at, 90, 5);
        if (c.World.Find(vessel.Ship) is { } live) live.MoveTo(near, 90, 5);
        else
        {
            vessel.Lying = false;
            vessel.To = destination;
            vessel.Position = near;
            vessel.Way = c.Rules.Chart.RouteFrom(near, vessel.To);
            vessel.Along = 0;
        }
        c.State.UntilLooked = 0;
        c.Step();
        return c.World.Find(vessel.Ship) ?? throw new InvalidOperationException("The staged political vessel did not appear.");
    }

    private static IEnumerable<Observation> RivalPolitics()
    {
        var c = new Career(GameData.Rules, 1);
        c.State.Peace = double.MaxValue;
        var rival = c.State.Rivals.First(r => c.RivalShip(r) is { Lying: true } v && v.From == c.State.InPort);
        var vessel = c.RivalShip(rival)!;
        var initial = c.TopTenPirates();
        var classicIds = c.NineRivalsProgress().Select(s => s.Id).ToHashSet();
        yield return new("PLT-034.career.active-nonclassic-table-slot", false,
            initial.Any(row => row.RivalId is { } id && !classicIds.Contains(id)),
            "Read the live opening Top Ten and exact-nine list. The PC table admits only the classic named records. This design can give an active nonclassic captain a slot.",
            true);
        var first = c.RivalIntel(rival);
        Done(c.AskAboutRival(rival, RivalClueSource.Tavern));
        var beforeSources = c.RivalIntel(rival)!.Temperament is not null;
        Done(c.AskAboutRival(rival, RivalClueSource.Contacts));
        var afterSources = c.RivalIntel(rival)!.Temperament is not null;
        var purse = c.Purse;
        Done(c.ChooseRival(rival, "befriend"));
        var cost = purse - c.Purse;
        Done(c.ChooseRival(rival, "recruit"));
        var consort = c.ConsortShip?.Id == vessel.Id;
        var word = c.State.Renown.Word;
        Done(c.ChooseRival(rival, "betray"));
        yield return new("PLT-041.career.witnesses-and-alliance", null,
            new object[] { first is null, beforeSources, afterSources, cost,
                consort, c.ConsortShip is null, rival.Encounters.Betrayed, c.State.Renown.Word < word },
            "Gather tavern and contacts testimony then pay for a real truce, bring the actual ship into company and betray it.",
            new object[] { true, false, true, 180, true, true, true, true });

        c = new Career(GameData.Rules, 1);
        c.State.Peace = double.MaxValue;
        Call(c, "antigua");
        c.Company.Chest = 500;
        var oldRank = c.PlayerPirateRank;
        var oldRecruits = c.Willing;
        var before = c.TopTenPirates().Single(row => row.IsPlayer);
        c.Company.Chest -= 500;
        c.Company.Fortune += 500;
        var banked = c.TopTenPirates().Single(row => row.IsPlayer);
        c.State.Deeds.Prizes += 1;
        var captured = c.TopTenPirates().Single(row => row.IsPlayer);
        c.Company.Fortune += 500_000;
        yield return new("PLT-033.career.notoriety-cash-and-deeds", null,
            new[] { banked.Gold - before.Gold, banked.Notoriety - before.Notoriety,
                captured.Notoriety - banked.Notoriety, captured.Gold - banked.Gold },
            "Stage a 500-peso ledger transfer from undivided cash to banked, then hold cash fixed while adding one registered prize and read the live table.",
            new[] { 0, 0, 18, 0 });
        yield return new("PLT-042.career.rank-does-not-affect-recruiting", null,
            new[] { oldRank > c.PlayerPirateRank, c.PlayerPirateRank == 1, c.Willing == oldRecruits },
            "At the same port, raise table rank to first through an independent fortune gain and check that the live recruiting quote stays fixed.",
            new[] { true, true, true });

        const string target = "kidd";
        c = new Career(GameData.Rules, 7);
        c.State.Peace = double.MaxValue;
        for (var days = 0; days < 365 * 8 && c.State.Rivals.All(r => r.Id != target); days += 7) c.Pass(7);
        var active = c.State.Rivals.Single(r => r.Id == target);
        var activeVessel = c.RivalShip(active) ?? throw new InvalidOperationException("Kidd did not sail.");
        var currentHull = c.RivalFlagshipClass(active);
        var beforeLoss = c.NineRivalsProgress().Single(s => s.Id == target);
        c.Lose(activeVessel);
        c = Reopen(c);
        var afterLoss = c.NineRivalsProgress().Single(s => s.Id == target);
        yield return new("PLT-043.career.kidd-live-hull", "Brig of War", currentHull,
            "The initialized fixture advances normally until Kidd takes command of a real ship, then reads his live flagship class. Comparison is the PC Top Ten initial hull.",
            "Frigate");
        yield return new("PLT-032.career.outside-loss-does-not-award-credit", null,
            new[] { beforeLoss.StillReachable, afterLoss.StillReachable, afterLoss.Defeated, afterLoss.EarnedFameCredit,
                afterLoss.StatusText == "Lost at sea" },
            "Lose Kidd's world ship without player capture, reload and read the status from the actual exact-nine tracker.",
            new[] { true, false, false, false, true });
    }

    private static IEnumerable<Observation> Ensigns()
    {
        var c = Offshore();
        Done(c.Hoist(new Ensign(Colours.Nation, Nation.England)));
        var prey = c.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant });
        GameData.RemoveTraffic(c, vessel => vessel != prey);
        var ship = PlacePoliticalVessel(c, prey, new Vec2(-900, 0), "santiago");
        var fooled = c.Fooled(prey);
        var wordBefore = c.State.Renown.Word;
        prey.Wits = .3;
        for (var tick = 0; tick < 60 * World.TicksPerSecond && c.Fooled(prey); tick++)
        {
            ship.MoveTo(c.Player.Position + new Vec2(100, 0), 0, 0);
            c.Step();
        }
        yield return new("PLT-028.career.false-colors-discovered", null,
            new object[] { fooled, c.Fooled(prey), c.Suspicion(prey), c.State.Renown.Word < wordBefore },
            "Hoist an unauthorized friendly ensign before encounter. A Spanish merchant first accepts the privateer's colors and eventually recognizes them as false, with a real trust penalty.",
            new object[] { true, false, 1, true });

        var both = HailOdds(Colours.Black, 90, 90, 12);
        yield return new("PLT-029.career.first-hail-odds", null,
            new[] { both > .7, HailOdds(Colours.Black, 90, 10, 12) < both / 2,
                HailOdds(Colours.Black, 10, 90, 12) < both, HailOdds(Colours.Own, 90, 90, 12) < both,
                HailOdds(Colours.Black, 0, 50, 70) == 0 },
            "Compare live first-hail odds against the same merchant under different choices of flag, reputation and relative crew strength.",
            new[] { true, true, true, true, true });
    }

    private static double HailOdds(Colours flag, double fear, double word, int enemyCrew)
    {
        var c = Offshore();
        if (flag != Colours.Own) Done(c.Hoist(new Ensign(flag)));
        c.State.Renown.Fear = fear;
        c.State.Renown.Word = word;
        c.Player.Fit(crew: 75);
        var prey = c.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant });
        GameData.RemoveTraffic(c, vessel => vessel != prey);
        var ship = PlacePoliticalVessel(c, prey, new Vec2(-900, 0), "santiago");
        ship.Fit(crew: enemyCrew);
        return c.WouldStrike(ship);
    }

    private static IEnumerable<Observation> ContractPolitics()
    {
        var (c, order) = FindDiplomaticContract();
        var notGuarded = Reopen(c);
        var namedFleet = c.State.Vessels.Select(v => v.Id).ToHashSet();
        var standing = order.Standing;
        var basePay = order.Pay;
        Done(c.Accept(order));
        Done(c.LeavePort());
        var leadShip = c.ShipOf(order) ?? throw new InvalidOperationException("The accepted escort did not sail.");
        var raiders = c.State.Vessels.Where(v => v.Prey == leadShip.Id).ToArray();
        yield return new("PLT-026.career.escort-draws-existing-raiders", null,
            raiders.Length is >= 1 and <= 2 && raiders.All(v =>
                namedFleet.Contains(v.Id) && c.AtWar(v.Nation, leadShip.Nation) && v.To == order.To),
            "Inspect the actual attackers tasked to the named diplomatic escort immediately after its departure. Compare predeparture IDs and wartime alignment.",
            true);
        var second = notGuarded.Offers.Single(item => item.Id == order.Id);
        Done(notGuarded.Accept(second));
        Done(notGuarded.LeavePort());
        var unsupported = notGuarded.ShipOf(second) ?? throw new InvalidOperationException("No matching escort hull.");
        // Seed progress for the final approach. The world records the remaining sailing and evaluates both awards.
        order.Guarded = 10_000;
        order.Sailed = 12_000;
        second.Guarded = 0;
        second.Sailed = 12_000;
        var berth = c.Rules.Chart.Aim(order.To);
        c.Stand(berth, 0);
        notGuarded.Stand(notGuarded.Rules.Chart.Map.Passages.Keys.Select(notGuarded.Rules.Chart.Aim)
            .MaxBy(point => (point - berth).Length), 0);
        Arrive(c, leadShip);
        Arrive(notGuarded, unsupported);
        var full = c.Orders.Single(m => m.Id == order.Id);
        var reduced = notGuarded.Orders.Single(m => m.Id == order.Id);
        yield return new("PLT-025.career.escort-arrival-credit", null,
            new object[] { full.State.ToString(), full.Pay, reduced.State.ToString(), reduced.Pay,
                reduced.Standing, full.EscortOutcome?.Contains("Full credit", StringComparison.Ordinal) == true,
                reduced.EscortOutcome?.Contains($"{.4:P0} credit", StringComparison.Ordinal) == true },
            "Matched final approaches with logged escort progress, one captain accompanying and one away. The actual vessel arrival evaluates the two results and reports their credit.",
            new object[] { "Done", basePay, "Done", Math.Round(.40 * basePay), .40 * standing, true, true });
        yield return new("PLT-059.career.diplomatic-escort-standing", null, full.Standing,
            "Read the actual awarded base standing after bringing the named diplomatic courier into its destination with full credit.",
            6);

        var (blockade, job) = FindGovernorJob(Errand.Blockade);
        var enemy = job.Against ?? throw new InvalidOperationException("The blockade had no target crown.");
        blockade.State.Standing[enemy] = 0;
        Done(blockade.Accept(job));
        Done(blockade.LeavePort());
        var station = blockade.Rules.Chart.Aim(job.To);
        for (var tick = 0; tick < 30 * 150 && job.State == Progress.Taken; tick++)
        {
            if (tick % 30 == 0) blockade.Player.MoveTo(station, 0, 0);
            blockade.Step();
        }
        yield return new("PLT-052.career.blockade-holds-station", null,
            new object[] { job.State.ToString(), blockade.State.Standing[enemy] <= -7.9,
                blockade.State.Ports[job.To].Heat > 0 },
            "Accept a real governor blockade and hold station off the named target until the job resolves. Verify economic hostility and local heat after completion.",
            new object[] { "Done", true, true });

        var (hunt, contract) = FindGovernorJob(Errand.Hunt);
        var wanted = hunt.ShipOf(contract);
        yield return new("PLT-053.career.hunt-names-physical-target", null,
            new[] { wanted is not null && wanted.Name == contract.Ship,
                wanted is not null && hunt.AtWar(contract.For, wanted.Nation), contract.Pay > 350 },
            "From an actual governor board, inspect a live target's hull and nation and the offered hunt pay. Intended rescue or tavern warrants are excluded.",
            new[] { true, true, true });
    }

    private static (Career Career, Mission Mission) FindGovernorJob(Errand kind)
    {
        for (ulong seed = 1; seed < 9; seed++)
        {
            var c = new Career(GameData.Rules, seed);
            c.State.Peace = double.MaxValue;
            foreach (var port in c.ActivePorts.ToArray())
            {
                var nation = c.RulerOf(port);
                foreach (var crown in Career.Crowns)
                {
                    c.With(crown).Rank = crown == nation ? 2 : 0;
                    c.State.Standing[crown] = crown == nation ? 30 : 0;
                }
                if (c.State.InPort is not null) Done(c.LeavePort());
                c.Stand(c.Rules.Chart.Aim(port), 0);
                if (!c.EnterPort().Done) continue;
                if (c.Offers.FirstOrDefault(m => m.Kind == kind && m.Giver == Giver.Governor
                    && c.CannotTake(m) is null) is { } offer) return (c, offer);
            }
        }
        throw new InvalidOperationException($"No {kind} found in eight opening seeds.");
    }
}
