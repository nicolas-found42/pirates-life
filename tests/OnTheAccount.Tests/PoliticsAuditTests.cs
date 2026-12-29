using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class PoliticsAuditTests
{
    [Fact]
    public void A_fifty_standing_audience_can_resume_between_steps_and_names_only_lawful_targets()
    {
        var career = NationTests.Start();
        const Nation patron = Nation.England;
        var threshold = career.Rules.Data.Service.Ranks[0].Standing;
        career.State.Standing[patron] = threshold - 1;
        Assert.Null(career.GovernorRecommendation(patron));
        Assert.True(NationTests.Call(career, "antigua").Done);
        Assert.False(career.AcceptHonour().Done);
        career.State.Standing[patron] = 50;
        Assert.True(career.AcceptHonour().Done);
        var target = Assert.IsType<string>(career.CommissionTarget(patron));
        Assert.True(career.ThoughtAtWar(patron, career.RulerOf(target)));
        Assert.True(career.Lawful(career.RulerOf(target)));
        var continued = Career.Load(career.Rules, career.Save(), "Before second award");
        var returning = Career.Load(career.Rules, career.Save(), "A later audience");
        Assert.True(NationTests.Call(returning, "montserrat").Done);
        foreach (var next in new[] { continued, returning })
        {
            Assert.True(next.AcceptHonour().Done);
            Assert.Equal(new int?[] { 1, 2 }, next.PromotionCeremonies.Select(ceremony => ceremony.Rank));
            Assert.Equal(Career.LandGrantForRank(2), next.With(patron).LandAcres);
        }
        foreach (var crown in Career.Crowns.Where(crown => crown != patron))
            career.Proclaim(new Decree(patron, crown, War: false));
        Assert.Null(career.CommissionTarget(patron));
    }

    [Fact]
    public void A_saved_loyalty_deadline_reduces_the_cooler_crown_exactly_once()
    {
        var career = NationTests.Start();
        career.With(Nation.England).Rank = career.With(Nation.Spain).Rank = 5;
        career.State.Standing[Nation.England] = 80;
        career.State.Standing[Nation.Spain] = 90;
        career.Proclaim(new Decree(Nation.England, Nation.Spain, War: true));
        var divided = Assert.IsType<Divided>(career.State.Divided);
        career.Pass(divided.Until - career.Day - 1);
        career = Career.Load(career.Rules, career.Save(), "Day before a decision");
        Assert.Contains("England", career.LoyaltyReport(divided));
        Assert.Contains("Spain", career.LoyaltyReport(divided));
        career.Pass(1);
        Assert.Null(career.State.Divided);
        Assert.Equal(3, career.With(Nation.England).Rank);
        Assert.Equal(5, career.With(Nation.Spain).Rank);
        career = Career.Load(career.Rules, career.Save(), "After the missed decision");
        career.Pass(2);
        Assert.Single(career.Log, entry => entry.Text.Contains("You never chose between them"));
    }

    [Fact]
    public void Rank_privileges_price_labour_cannon_fittings_and_credit_independently()
    {
        double[] labour = new double[7];
        double[] spread = new double[7];
        int[] recruits = new int[7];
        for (var rank = 0; rank <= 6; rank++)
        {
            var career = NationTests.Start();
            Assert.True(NationTests.Call(career, "portRoyal").Done);
            career.With(Nation.England).Rank = rank;
            career.State.Standing[Nation.England] = 80;
            career.Company.Fortune = 10000;
            var port = career.State.Ports["portRoyal"];
            var fitting = career.FittingOffers.First();
            var baseline = NationTests.Start();
            Assert.True(NationTests.Call(baseline, "portRoyal").Done);
            Assert.Equal(Math.Ceiling(baseline.FittingCost(fitting) * new[] { 1, 1, 1, 1, .75, .5, 0 }[rank]), career.FittingCost(fitting));
            if (rank == 6)
            {
                var unavailable = Enum.GetValues<Fitting>().Except(career.FittingOffers).First();
                Assert.Equal(0, career.FittingCost(unavailable));
                Assert.Contains("doesn't offer", career.CannotFit(unavailable));
            }
            career.Player.Fit(hull: .5, sails: .6, guns: career.Flagship.Guns - 2);
            var yard = career.QuoteYardWork();
            labour[rank] = yard.Labour;
            Assert.True(yard.Days > 0);
            Assert.Equal(2, yard.Guns);
            Assert.True(yard.GunPrice > 0);
            Assert.Equal(yard.Labour + 2 * yard.GunPrice, yard.Total);

            port.Men = 40;
            recruits[rank] = career.Willing;
            port.Men = 0;
            Assert.Equal(0, career.Willing);
            career.Company.Cargo[Good.Sugar] = 20;
            var market = career.Ask(Good.Sugar);
            spread[rank] = market.Buy - market.Sell;
            port.Purse = 10000;
            var firstTwo = career.QuoteCargo(Good.Sugar, 2, buying: false);
            port.Purse = firstTwo.Pesos + .005;
            var sale = career.QuoteCargo(Good.Sugar, 20, buying: false);
            Assert.Equal(2, sale.Tons);
            Assert.True(career.Sell(Good.Sugar, 20).Done);
            Assert.Equal(18, career.Company.Cargo[Good.Sugar]);
        }
        Assert.True(recruits[2] > recruits[1]);
        Assert.True(labour[3] < labour[2]);
        Assert.Equal(0, labour[5]);
        Assert.True(spread[4] < spread[3]);
    }

    [Fact]
    public void Heat_closes_an_audience_without_changing_rank_eligibility()
    {
        var career = NationTests.Start();
        career.State.Standing[Nation.England] = 72;
        career.State.Ports["antigua"].Heat = 250;
        Assert.NotEqual("antigua", career.GovernorRecommendation(Nation.England));
        Assert.Contains("shut", career.HarbourTerms("antigua"));
        Assert.Null(career.WhyNoHonour(Nation.England));
        Assert.True(NationTests.Call(career, career.GovernorRecommendation(Nation.England)!).Done);
        Assert.True(career.AcceptHonour().Done);
        Assert.True(career.AcceptHonour().Done);
        var acres = career.With(Nation.England).LandAcres;
        Assert.Equal(Career.LandGrantForRank(2), acres);
        career.With(Nation.England).Rank = 1;
        var reloaded = Career.Load(career.Rules, career.Save(), "Before reappointment");
        var ceremonies = reloaded.PromotionCeremonies.Count();
        Assert.True(reloaded.AcceptHonour().Done);
        Assert.Equal(ceremonies, reloaded.PromotionCeremonies.Count());
        Assert.Equal(acres, reloaded.With(Nation.England).LandAcres);
        Assert.Equal(2, reloaded.With(Nation.England).Rank);
    }

    [Fact]
    public void Commission_fee_depends_on_other_titles_across_difficulties()
    {
        foreach (var difficulty in Enum.GetValues<Difficulty>())
        {
            var career = new Career(GameData.Rules, 7, difficulty: difficulty);
            var peers = Career.Crowns.Where(crown => crown != Nation.England).ToArray();
            for (var n = 0; n <= peers.Length; n++)
            {
                career.State.Standing[Nation.England] = -1;
                Assert.NotNull(career.WhyNoHonour(Nation.England));
                var fee = career.LetterPrice(Nation.England);
                Assert.Equal(new double[] { 0, 250, 500, 1000 }[n], fee);
                career.State.Standing[Nation.England] = 40;
                Assert.Equal(fee, career.LetterPrice(Nation.England));
                if (n < peers.Length) career.With(peers[n]).Rank = 1;
            }
        }
    }

    [Fact]
    public void Temporary_terms_have_an_expiry_and_uninvolved_ports_hear_later()
    {
        var career = NationTests.Start();
        Assert.True(NationTests.Call(career, "havana").Done);
        var pact = career.PactOf(Nation.England, Nation.France)!;
        var expires = career.Day + 90;
        career.Proclaim(new Decree(Nation.England, Nation.France, false, 90));
        Assert.False(pact.War);
        Assert.True(pact.Heard);
        Assert.Null(pact.HeardUntil);
        Assert.True(NationTests.Call(career, "antigua").Done);
        Assert.False(pact.Heard);
        Assert.Equal(expires, pact.HeardUntil);
        Assert.Contains("local arrangement", career.RecentCrownNews(pact));
        career = Career.Load(career.Rules, career.Save(), "Truce news");
        career.Pass(91);
        pact = career.PactOf(Nation.England, Nation.France)!;
        Assert.True(pact.Heard);
        Assert.Null(pact.HeardUntil);
    }

    [Fact]
    public void Nine_named_slots_distinguish_waiting_and_closed_outcomes()
    {
        var career = NationTests.Start();
        var waiting = career.NineRivalsProgress().Single(slot => slot.Id == "roberts");
        Assert.StartsWith("Expected from", waiting.StatusText);
        Assert.True(waiting.StillReachable);
        career.Pass(365 * 8);
        var rival = Assert.Single(career.State.Rivals, r => r.Id == "kidd");
        career.EndRival(rival, RivalStatus.Retired);
        var closed = career.NineRivalsProgress().Single(slot => slot.Id == rival.Id);
        Assert.False(closed.StillReachable);
        Assert.False(closed.Defeated);
        Assert.Equal("Retired", closed.StatusText);
        Assert.StartsWith("No settlement credit", career.RivalCredit(rival));
    }

    [Fact]
    public void A_rival_due_this_year_needs_an_existing_berth_and_logs_sign_on_when_it_opens()
    {
        const string id = "kidd";
        var full = NationTests.Start();
        var profile = full.Rules.Data.Rivals.Cast[id];
        var arrives = new DateOnly(full.RivalArrivalYear(profile), 1, 1);
        foreach (var (key, older) in full.Rules.Data.Rivals.Cast)
            if (key != id && older.History && full.RivalArrivalYear(older) <= arrives.Year && full.State.Rivals.All(rival => rival.Id != key))
                full.State.Rivals.Add(new Rival { Id = key, Home = older.Home, Status = RivalStatus.Retired });
        full.World.Skip(arrives.DayNumber - full.Date.DayNumber - 1);
        full.State.Calendar = (long)full.Day;
        full.State.Moved = full.Day;
        var hull = full.State.Vessels.First(vessel => vessel.Trade == Trade.Pirate);
        var other = Career.Load(full.Rules, full.Save(), "Same date and an open berth");
        GameData.RemoveTraffic(full, vessel => vessel.Trade == Trade.Pirate);
        var ready = other.State.Vessels.Single(vessel => vessel.Id == hull.Id);
        GameData.RemoveTraffic(other, vessel => vessel.Trade == Trade.Pirate && vessel.Id != ready.Id);
        if (other.RivalOf(ready) is { } previous)
            other.EndRival(previous, RivalStatus.Retired);
        other.State.Missions.RemoveAll(offer => offer.Vessel == ready.Id);
        ready.From = ready.To = profile.Home;
        ready.Position = other.Rules.Chart.Aim(profile.Home);
        ready.Lying = true;
        ready.Prey = null;
        ready.SailsOn = other.Day + 50;
        Assert.StartsWith("Expected from", full.NineRivalsProgress().Single(slot => slot.Id == id).StatusText);
        full.Pass(1);
        Assert.Equal(arrives, full.Date);
        Assert.StartsWith("Due to arrive", full.NineRivalsProgress().Single(slot => slot.Id == id).StatusText);
        other.Pass(1);
        Assert.Equal(arrives, other.Date);
        Assert.True(other.State.Rivals.Any(rival => rival.Id == id),
            $"Expected Kidd at the open berth, which was taken by {other.RivalOf(ready)?.Id ?? "nobody"}. Lying {ready.Lying}, live hull {ready.Ship}.");
        var arrived = other.State.Rivals.Single(rival => rival.Id == id);
        Assert.Equal(ready.Id, other.RivalShip(arrived)?.Id);
        Assert.StartsWith("Active", other.NineRivalsProgress().Single(slot => slot.Id == id).StatusText);
    }

    [Theory, InlineData(RivalStatus.Captured, "Captured by another captain"),
        InlineData(RivalStatus.Lost, "Lost at sea"), InlineData(RivalStatus.Retired, "Retired")]
    public void Outside_rival_outcomes_close_an_unsettled_slot_without_awarding_credit(RivalStatus status, string label)
    {
        var career = NationTests.Start();
        for (var days = 0; days < 365 * 8 && career.State.Rivals.All(rival => rival.Id != "kidd"); days += 7)
            career.Pass(7);
        var rival = Assert.Single(career.State.Rivals, rival => rival.Id == "kidd");
        Assert.Equal(RivalStatus.Active, rival.Status);
        var before = career.NineRivalsProgress().Count(slot => slot.StillReachable || slot.Defeated);
        career.EndRival(rival, status);
        var slot = career.NineRivalsProgress().Single(slot => slot.Id == rival.Id);
        Assert.Equal(label, slot.StatusText);
        Assert.False(slot.StillReachable);
        Assert.False(slot.EarnedFameCredit);
        Assert.Equal(before - 1, career.NineRivalsProgress().Count(row => row.StillReachable || row.Defeated));
    }

    [Fact]
    public void Hunter_choice_uses_the_fresh_sighting_not_the_complaining_port()
    {
        const Nation crown = Nation.Spain;
        foreach (var port in new[] { "havana", "santiago" })
        {
            var career = NationTests.Start();
            var ready = career.State.Vessels.Where(vessel => vessel.Nation == crown && vessel.Trade == Trade.Warship).Take(2).ToArray();
            Assert.Equal(2, ready.Length);
            var other = port == "havana" ? "santiago" : "havana";
            var sighting = career.Rules.Chart.Places[port];
            for (var i = 0; i < ready.Length; i++)
            {
                var vessel = ready[i];
                vessel.From = vessel.To = i == 0 ? port : other;
                vessel.Position = career.Rules.Chart.Places[vessel.From];
                vessel.Lying = true;
                vessel.SailsOn = career.Day + 45;
                vessel.Guns = 18;
                vessel.Crew = 60;
            }
            GameData.RemoveTraffic(career, vessel => !ready.Contains(vessel));
            career.State.Standing[crown] = -45;
            career.State.Peace = 0;
            career.With(crown).Seen = new Sighting(sighting, career.Day - 120);
            Assert.Contains("within 120 days", career.HunterReport(crown));
            career.Pass(1);
            Assert.DoesNotContain(career.State.Vessels, vessel => vessel.Hunting);

            career.With(crown).Seen = new Sighting(sighting, career.Day);
            var available = career.Save();
            var unavailable = Career.Load(career.Rules, available, "No ship");
            GameData.RemoveTraffic(unavailable, _ => true);
            Assert.Contains("No idle warship", unavailable.HunterReport(crown));
            unavailable.Pass(1);
            Assert.DoesNotContain(unavailable.State.Vessels, vessel => vessel.Hunting);

            Assert.Contains("idle warship", career.HunterReport(crown));
            career.Pass(1);
            var hunter = Assert.Single(career.State.Vessels, vessel => vessel.Hunting);
            Assert.Equal(ready[0].Id, hunter.Id);
            Assert.Equal(port, hunter.From);
        }
    }

    [Fact]
    public void Political_cooling_through_a_division_matches_the_same_elapsed_time()
    {
        const Nation crown = Nation.Spain;
        var career = NationTests.Start();
        career.State.Standing[crown] = -65;
        career.State.Ports["santiago"].Heat = 180;
        career.Company.Chest = 1000;
        var normal = Career.Load(career.Rules, career.Save(), "Same time at sea");
        Assert.True(normal.LeavePort().Done);
        var before = career.Day;
        Assert.True(career.Divide().Done);
        normal.Pass(career.Day - before);
        Assert.Equal(normal.State.Standing[crown], career.State.Standing[crown], 8);
        Assert.Equal(normal.State.Ports["santiago"].Heat, career.State.Ports["santiago"].Heat, 8);
        Assert.NotNull(career.Refusal("santiago"));
    }

    [Theory, InlineData(true, true, false), InlineData(false, true, false), InlineData(true, false, false),
        InlineData(true, true, true)]
    public void The_same_raid_changes_national_standing_and_only_nearby_heat(bool near, bool licensed, bool pardon)
    {
        const Nation victim = Nation.France;
        const Nation patron = Nation.England;
        const string port = "petitGoave";
        var career = NationTests.Start();
        var goods = career.Rules.Data.Standing;
        var hunters = career.Rules.Data.Hunters;
        var vessel = career.State.Vessels.First(ship => ship.Nation == victim && ship.Trade == Trade.Merchant);
        career.With(patron).Rank = licensed ? 1 : 0;
        career.State.Standing[patron] = 80;
        career.State.Standing[victim] = 0;
        if (pardon) career.With(victim).PardonUntil = career.Day + 90;
        career.LeavePort();
        var at = near ? career.Rules.Chart.Map.Harbours[port].Anchorage() : new Vec2(-900, 0);
        TrafficTests.Lay(career, vessel, at, new Vec2(120, 0), port);
        var prey = career.World.Find(vessel.Ship)!;
        for (var tick = 0; tick < 1200 && career.World.Engagement is null; tick++)
        {
            career.Player.MoveTo(at, 90, 5);
            prey.MoveTo(at + new Vec2(120, 0), 90, 5);
            career.Step(new Command.CutClock(true), new Command.Engage(prey.Id, false));
        }
        Assert.NotNull(career.World.Engagement);
        var penalty = pardon ? career.Rules.Data.Amends.Broken : 0;
        Assert.Equal(-(goods.Attack + penalty), career.State.Standing[victim], 8);
        Assert.Equal(0, career.State.Ports[port].Heat);
        var beneficiary = career.State.Standing[patron] - 80;
        Assert.True(beneficiary > 0 && beneficiary < goods.Attack * (licensed ? career.Rules.Data.Service.LawfulThanks : goods.EnemyThanks));
        Assert.Equal(0, career.With(victim).PardonUntil);

        career.Take(prey);
        Assert.NotNull(career.Spoils);
        Assert.Equal(-(goods.Attack + goods.Capture + penalty), career.State.Standing[victim], 8);
        Assert.Equal(near ? hunters.Heat : 0, career.State.Ports[port].Heat, 8);
        Assert.Contains(career.Log, line => near ? line.Text.Contains("heard about your attack off its coast")
            : line.Text.Contains("No nearby port added local heat"));

        Assert.True(career.DecidePrize(PrizeFate.Sink).Done);
        Assert.Equal(-(goods.Attack + goods.Capture + penalty), career.State.Standing[victim], 8);
        Assert.Equal(near ? hunters.Heat : 0, career.State.Ports[port].Heat, 8);
    }

    [Theory, InlineData(true), InlineData(false)]
    public void An_opponent_sunk_before_capture_uses_the_sinking_penalty(bool near)
    {
        const Nation victim = Nation.France;
        const string port = "petitGoave";
        var career = NationTests.Start();
        var vessel = career.State.Vessels.First(ship => ship.Nation == victim && ship.Trade == Trade.Merchant);
        career.LeavePort();
        var at = near ? career.Rules.Chart.Map.Harbours[port].Anchorage() : new Vec2(-900, 0);
        TrafficTests.Lay(career, vessel, at, new Vec2(120, 0), port);
        var prey = career.World.Find(vessel.Ship)!;
        for (var tick = 0; tick < 1200 && career.World.Engagement is null; tick++)
        {
            career.Player.MoveTo(at, 90, 5);
            prey.MoveTo(at + new Vec2(120, 0), 90, 5);
            career.Step(new Command.CutClock(true), new Command.Engage(prey.Id, false));
        }
        Assert.NotNull(career.World.Engagement);
        prey.Fit(hull: 0);
        career.Step();
        var penalties = career.Rules.Data.Standing;
        Assert.Equal(-(penalties.Attack + penalties.Sink), career.State.Standing[victim], 8);
        Assert.Equal(near ? career.Rules.Data.Hunters.Heat : 0, career.State.Ports[port].Heat, 8);
    }

    [Fact]
    public void Rival_reports_keep_home_sighting_course_and_banked_gold_separate()
    {
        var career = NationTests.Start(1);
        var home = career.State.InPort!;
        var rival = career.State.Rivals.First(rival => rival.Home == home && career.RivalShip(rival) is not null);
        var ship = career.RivalShip(rival)!;
        var bank = rival.Fortune;
        ship.Gold = 429;
        var first = career.AskAboutRival(rival, RivalClueSource.Tavern);
        Assert.True(first.Done);
        Assert.Contains("450 pesos aboard", first.Text);
        var old = career.RivalIntel(rival)!;

        career.Pass(1);
        ship.To = "nassau";
        ship.Lying = false;
        ship.Position = career.Rules.Chart.Places[home] + new Vec2(150, 0);
        ship.Gold = 79;
        rival.Fortune = bank + 350;
        var second = career.AskAboutRival(rival, RivalClueSource.Tavern);
        Assert.True(second.Done);
        Assert.Contains("100 pesos aboard, excluding shore wealth", second.Text);
        Assert.Contains("Nassau", second.Text);
        Assert.True(career.RivalIntel(rival)!.Day > old.Day);
        Assert.NotEqual(old.At, career.RivalIntel(rival)!.At);
        Assert.Equal(home, rival.Home);
        Assert.Equal("nassau", career.RivalReportedDestination(rival));
    }

    [Theory, InlineData("rackham", "Sloop"), InlineData("brasiliano", "Brig"), InlineData("teach", "Large Frigate")]
    public void A_named_flagships_prize_uses_aboard_gold_instead_of_shore_wealth(string id, string shipClass)
    {
        var plain = WinAgainst(id, 250);
        var wealthy = WinAgainst(id, 10250);
        Assert.Equal(shipClass, plain.Class, StringComparer.OrdinalIgnoreCase);
        Assert.Equal(plain, wealthy);
        Assert.Equal(420, plain.Prize);
        Assert.True(plain.Crew > 0);
        Assert.True(plain.Guns > 0);

        static (string Class, double Crew, int Guns, double Prize) WinAgainst(string id, int bank)
        {
            for (ulong seed = 1; seed <= 24; seed++)
            {
                var career = NationTests.Start(seed);
                var profile = career.Rules.Data.Rivals.Cast[id];
                var vessel = career.State.Vessels.First(vessel => vessel.Trade == Trade.Pirate);
                career.State.Rivals.RemoveAll(rival => rival.Vessel == vessel.Id);
                vessel.Kind = profile.Kind;
                vessel.Name = profile.Ship;
                var design = career.Rules.Ships[profile.Kind];
                (vessel.Guns, vessel.Crew, vessel.Gold) = (design.Guns, design.Crew, 420);
                var rival = new Rival { Id = id, Home = profile.Home, Vessel = vessel.Id, Fortune = bank };
                career.State.Rivals.Add(rival);
                career.LeavePort();
                TrafficTests.Lay(career, vessel, new Vec2(-900, 0), new Vec2(120, 0), "tortuga");
                var ship = career.World.Find(vessel.Ship)!;
                career.Take(ship);
                var faceOff = Assert.IsType<FaceOff>(career.Scene);
                while (faceOff.Won < 2 && faceOff.Lost < 2)
                    career.Choose((faceOff.Won + faceOff.Lost) % 2 == 0 ? "bargain" : "bluff");
                if (faceOff.Won < 2) continue;
                career.Choose("capture");
                var spoils = Assert.IsType<Spoils>(career.Spoils);
                Assert.True(spoils.RivalPrize);
                return (career.RivalFlagshipClass(rival), ship.Crew, ship.Guns, spoils.Gold);
            }
            throw new InvalidOperationException($"No capture of {id} in the matched fixture.");
        }
    }

    [Fact]
    public void First_rival_settlement_survives_ending_the_alliance()
    {
        var career = NationTests.Start();
        // Enter the alliance before simulated battles can remove the rival.
        const string id = "kidd";
        for (var days = 0; days < 365 * 8 && career.State.Rivals.All(r => r.Id != id); days += 7)
            career.Pass(7);
        var rival = Assert.Single(career.State.Rivals, r => r.Id == id);
        Assert.Equal(RivalStatus.Active, rival.Status);
        rival.Encounters.Allied = true;
        career.Pass(1);
        Assert.Contains("Allied", career.RivalCredit(rival));
        career.EndRival(rival, RivalStatus.Retired);
        career = Career.Load(career.Rules, career.Save(), "After ally retires");
        var retired = Assert.Single(career.State.Rivals, r => r.Id == id);
        Assert.Contains("Allied", career.RivalCredit(retired));
        Assert.Contains("Allied", career.NineRivalsProgress().Single(slot => slot.Id == id).StatusText);
        Assert.True(career.NineRivalsProgress().Single(slot => slot.Id == id).EarnedFameCredit);
    }

    [Fact]
    public void Banking_already_counted_wealth_keeps_score_and_recruitment_stable()
    {
        var career = NationTests.Start();
        Assert.True(NationTests.Call(career, "antigua").Done);
        career.Company.Chest += 500;
        var before = career.TopTenPirates().Single(row => row.IsPlayer);
        var recruits = career.Willing;
        career.Company.Chest -= 500;
        career.Company.Fortune += 500;
        var after = career.TopTenPirates().Single(row => row.IsPlayer);
        Assert.Equal(before.Gold, after.Gold);
        Assert.Equal(before.Notoriety, after.Notoriety);
        Assert.Equal(before.CareerPlunder, after.CareerPlunder);
        Assert.Equal(recruits, career.Willing);
        career.Company.Fortune += 500000;
        Assert.Equal(1, career.PlayerPirateRank);
        Assert.Equal(recruits, career.Willing);
    }

    [Fact]
    public void Rival_capture_and_raid_change_separate_ledger_columns_and_survive_retirement()
    {
        var career = NationTests.Start(1);
        var rival = career.State.Rivals.First();
        var hull = career.RivalShip(rival)!;
        var prey = career.State.Vessels.First(vessel => vessel.Trade == Trade.Merchant && vessel.Nation == Nation.Spain);
        GameData.RemoveTraffic(career, vessel => vessel != hull && vessel != prey);
        const string town = "baracoa";
        var at = new Vec2(-900, 0);
        hull.Prey = prey.Id;
        rival.ReviewOn = career.Day + 60;
        foreach (var vessel in new[] { hull, prey })
        {
            vessel.Lying = false;
            vessel.To = town;
            vessel.Position = at;
            vessel.Way = career.Rules.Chart.RouteFrom(at, town);
            vessel.Along = 0;
        }
        for (var day = 0; day < 20 && rival.Prizes == 0; day++)
        {
            hull.Position = prey.Position = at;
            hull.Along = prey.Along = 0;
            career.Pass(1);
        }
        Assert.Equal(1, rival.Prizes);
        Assert.Equal(0, rival.CitiesSacked);
        Assert.Contains(career.State.RivalChronicle, entry => entry.Text.Contains($"took the {prey.Name}"));
        var market = career.State.Ports[town];
        market.Garrison = market.Fort = 0;
        hull.Dispatch = new Dispatch(town, Consignment.PirateRaid, null);
        hull.Along = 100000;
        career.Pass(.2);
        Assert.Equal(1, rival.CitiesSacked);
        Assert.Contains(career.State.RivalChronicle, entry => entry.Text.Contains("sacked Baracoa"));
        var before = career.TopTenPirates().Single(entry => entry.RivalId == rival.Id);
        Assert.Equal((1, 1), (before.Prizes, before.CitiesSacked));
        career.EndRival(rival, RivalStatus.Retired);
        var retired = Career.Load(career.Rules, career.Save(), "After the rival's last voyage");
        var record = retired.State.Rivals.Single(entry => entry.Id == rival.Id);
        Assert.Equal((1, 1, RivalStatus.Retired), (record.Prizes, record.CitiesSacked, record.Status));
    }

    [Fact]
    public void Tied_scores_sort_by_fortune_then_name_without_rewriting_rival_relationships()
    {
        var career = NationTests.Start(1);
        var current = career.State.Rivals.First(rival => career.RivalShip(rival) is { Lying: true });
        var here = current.Home;
        Assert.True(NationTests.Call(career, here).Done);
        var hulls = career.State.Vessels.Where(vessel => vessel.Trade == Trade.Pirate && vessel.Id != current.Vessel).Take(2).ToArray();
        foreach (var hull in hulls) hull.Gold = 0;
        var zed = new Rival { Id = "tie-zed", Alias = "Zed", ProfileKey = "de-graaf", Home = here, Vessel = hulls[0].Id, Fortune = 1000 };
        var anne = new Rival { Id = "tie-anne", Alias = "Anne", ProfileKey = "de-graaf", Home = here, Vessel = hulls[1].Id, Fortune = 1000 };
        career.State.Rivals.Clear();
        career.State.Rivals.AddRange([current, zed, anne]);
        var tied = career.TopTenPirates().Where(entry => entry.RivalId is "tie-zed" or "tie-anne").ToArray();
        Assert.Equal(tied[0].Notoriety, tied[1].Notoriety);
        Assert.Equal(new[] { "Anne", "Zed" }, tied.Select(row => row.Name));
        anne.Prizes++;
        anne.Fortune -= 2160;
        zed.Fortune += 2000;
        anne.Fortune += 2000;
        tied = career.TopTenPirates().Where(entry => entry.RivalId is "tie-zed" or "tie-anne").ToArray();
        Assert.Equal(tied[0].Notoriety, tied[1].Notoriety);
        Assert.Equal(new[] { "Zed", "Anne" }, tied.Select(row => row.Name));

        current.ToPlayer.Respect = 59;
        current.ToPlayer.Grudge = 8;
        var rank = career.PlayerPirateRank;
        var relationship = (current.ToPlayer.Respect, current.ToPlayer.Grudge, current.Encounters.Allied, current.Encounters.Betrayed);
        var choices = career.RivalChoices(current).ToArray();
        career.Company.Fortune += 1000000;
        Assert.True(career.PlayerPirateRank < rank);
        Assert.Equal((current.ToPlayer.Respect, current.ToPlayer.Grudge, current.Encounters.Allied, current.Encounters.Betrayed), relationship);
        Assert.Equal(choices, career.RivalChoices(current));
    }
}
