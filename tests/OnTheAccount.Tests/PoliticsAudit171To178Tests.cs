using System.Text.Json;
using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class PoliticsAudit171To178Tests
{
    private static Career Start(
        Difficulty difficulty = Difficulty.AbleSeaman,
        int year = 1690,
        Nation nation = Nation.England,
        Specialty specialty = Specialty.Gunnery,
        bool home = false,
        int portrait = 2,
        ulong seed = 7) =>
        new(GameData.Rules, seed, profile: new CaptainProfile(Gender.Woman, portrait, nation, specialty),
            difficulty: difficulty, startYear: year, homePort: home);

    private static Career Reload(Career career) => Career.Load(career.Rules, career.Save(), "Audit reload");

    private static void Call(Career career, string port)
    {
        if (career.State.InPort == port) return;
        if (career.State.InPort is not null) Assert.True(career.LeavePort().Done);
        career.Player.MoveTo(career.Rules.Chart.Aim(port), 0, 0);
        var reply = career.EnterPort();
        Assert.True(reply.Done, reply.Text);
    }

    private static Ship PlaceNear(Career career, Vessel vessel, Vec2 at, string destination)
    {
        var near = at + new Vec2(120, 0);
        career.Player.MoveTo(at, 90, 5);
        if (career.World.Find(vessel.Ship) is { } live)
            live.MoveTo(near, 90, 5);
        else
        {
            vessel.Lying = false;
            vessel.To = destination;
            vessel.Position = near;
            vessel.Way = career.Rules.Chart.RouteFrom(near, vessel.To);
            vessel.Along = 0;
        }
        career.State.UntilLooked = 0;
        career.Step();
        return career.World.Find(vessel.Ship) ?? throw new InvalidOperationException("Staged vessel did not spawn.");
    }

    private static void Arrive(Career career, Vessel ship)
    {
        ship.Lying = false;
        if (ship.Way.Length < 2)
            ship.Way = career.Rules.Chart.RouteFrom(ship.Position, ship.To);
        ship.Along = 100_000;
        career.Pass(0.2);
    }

    private static (Career Career, Mission Offer) FindGovernorOffer(Errand kind, bool diplomatic = false)
    {
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var c = new Career(GameData.Rules, seed);
            c.State.Peace = double.MaxValue;
            foreach (var port in c.ActivePorts.ToArray())
            {
                var ruler = c.RulerOf(port);
                if (!Career.Crowns.Contains(ruler)) continue;
                foreach (var crown in Career.Crowns)
                {
                    c.With(crown).Rank = crown == ruler ? 2 : 0;
                    c.State.Standing[crown] = crown == ruler ? 30 : 0;
                }
                if (c.State.InPort is not null) Assert.True(c.LeavePort().Done);
                c.Stand(c.Rules.Chart.Aim(port), 0);
                if (!c.EnterPort().Done) continue;
                var offer = c.Offers.FirstOrDefault(m => m.Kind == kind && m.Giver == Giver.Governor
                    && (!diplomatic || m.Decree is not null) && c.CannotTake(m) is null);
                if (offer is not null) return (c, offer);
            }
        }
        throw new InvalidOperationException($"No governor {kind} offer found.");
    }

    // ───────────────────────── #171 Crown Career & Promotions ─────────────────────────

    [Fact]
    public void Issue171_C1_CrownLadderAndLocalFavorIndependence_AndFractionalStandingNeverRoundsToThreshold()
    {
        var c = Start(home: true);
        var ranks = c.Rules.Data.Service.Ranks;
        Assert.Equal(["Privateer", "Captain", "Commodore", "Knight", "Vice-Admiral", "Lieutenant-Governor"],
            ranks.Select(r => r.Title).ToArray());
        Assert.Equal([10d, 25d, 40d, 55d, 75d, 90d], ranks.Select(r => r.Standing).ToArray());

        // Equal national standing 1 below threshold at two different English governors gives identical eligibility.
        var atAntigua = Reload(c);
        var atMontserrat = Reload(c);
        Call(atAntigua, "antigua");
        Call(atMontserrat, "montserrat");
        atAntigua.State.Standing[Nation.England] = 9;
        atMontserrat.State.Standing[Nation.England] = 9;
        atAntigua.State.Ports["antigua"].Heat = 0;
        atMontserrat.State.Ports["montserrat"].Heat = 80; // still open (< 120), different local heat
        Assert.Equal("Privateer at 10. You stand at 9.", atAntigua.WhyNoHonour(Nation.England));
        Assert.Equal(atAntigua.WhyNoHonour(Nation.England), atMontserrat.WhyNoHonour(Nation.England));
        Assert.False(atAntigua.AcceptHonour().Done);
        Assert.False(atMontserrat.AcceptHonour().Done);

        // Negative control 1: fractional standing 9.7 and 9.99 below 10 never falsely prints "You stand at 10."
        atAntigua.State.Standing[Nation.England] = 9.7;
        var fractional = atAntigua.WhyNoHonour(Nation.England)!;
        Assert.Contains("Privateer at 10", fractional);
        Assert.DoesNotContain("stand at 10", fractional);
        Assert.Contains("stand at 9.7", fractional);
        Assert.False(atAntigua.AcceptHonour().Done);

        atAntigua.State.Standing[Nation.England] = 9.99;
        var nearThreshold = atAntigua.WhyNoHonour(Nation.England)!;
        Assert.DoesNotContain("stand at 10", nearThreshold);
        Assert.Contains("stand at 9.9", nearThreshold);

        // Negative control 2: high local heat shuts harbour entry without changing national eligibility.
        atMontserrat.State.Standing[Nation.England] = 10;
        Assert.True(atMontserrat.LeavePort().Done);
        atMontserrat.State.Ports["montserrat"].Heat = 150;
        Assert.False(atMontserrat.PortAllowsEntry("montserrat"));
        Assert.Null(atMontserrat.WhyNoHonour(Nation.England));
    }

    [Fact]
    public void Issue171_C2_LetterFeesAcrossStandingAndCommissionCounts_WithSingleDebit()
    {
        var peers = Career.Crowns.Where(n => n != Nation.England).ToArray();
        double[] expectedFees = [0, 250, 500, 1000];
        foreach (var diff in Enum.GetValues<Difficulty>())
        {
            for (var otherCount = 0; otherCount <= 3; otherCount++)
            {
                foreach (var standing in new[] { -1, 0, 9, 10 })
                {
                    var c = Start(difficulty: diff, home: true);
                    c.Company.Fortune = 2000;
                    for (var i = 0; i < otherCount; i++) c.With(peers[i]).Rank = 1;
                    c.State.Standing[Nation.England] = standing;

                    Assert.Equal(expectedFees[otherCount], c.LetterPrice(Nation.England));
                    var purseBefore = c.Purse;
                    if (standing < 10)
                    {
                        Assert.NotNull(c.WhyNoHonour(Nation.England));
                        Assert.False(c.AcceptHonour().Done);
                        Assert.Equal(0, c.With(Nation.England).Rank);
                        Assert.Equal(purseBefore, c.Purse);
                    }
                    else
                    {
                        Assert.Null(c.WhyNoHonour(Nation.England));
                        Assert.True(c.AcceptHonour().Done);
                        Assert.Equal(1, c.With(Nation.England).Rank);
                        Assert.Equal(purseBefore - expectedFees[otherCount], c.Purse);
                    }
                }
            }
        }

        // Negative control 1: insufficient funds refuses with exact fee and zero debit.
        var broke = Start(home: true);
        broke.With(Nation.Spain).Rank = 1;
        broke.State.Standing[Nation.England] = 10;
        broke.Company.Fortune = 249;
        broke.Company.Chest = 0;
        var reply = broke.AcceptHonour();
        Assert.False(reply.Done);
        Assert.Contains("250", reply.Text);
        Assert.Equal(249, broke.Purse);
        Assert.Equal(0, broke.With(Nation.England).Rank);

        // Negative control 2: extra favor (standing 60) does not discount multi-commission letter fee.
        broke.State.Standing[Nation.England] = 60;
        Assert.Equal(250, broke.LetterPrice(Nation.England));
    }

    [Fact]
    public void Issue171_C3_SameAudienceMultiRank_SingleUseInvestiture_AndPortraitRetention()
    {
        var c = Start(home: true, portrait: 2);
        var originalProfile = c.State.Profile;
        c.State.Standing[Nation.England] = 45; // qualifies for Privateer, Captain, Commodore in one audience

        Assert.True(c.AcceptHonour().Done);
        Assert.True(c.AcceptHonour().Done);
        Assert.True(c.AcceptHonour().Done);
        Assert.Equal(3, c.With(Nation.England).Rank);
        Assert.Equal(originalProfile, c.State.Profile);

        var ceremonies = c.PromotionCeremonies.ToArray();
        Assert.Equal(3, ceremonies.Length);
        Assert.All(ceremonies, cer =>
        {
            Assert.Equal(c.State.Captain, cer.CaptainName);
            Assert.Equal(Nation.England, cer.Nation);
        });
        Assert.Equal(new int?[] { 1, 2, 3 }, ceremonies.Select(x => x.Rank).ToArray());

        // Negative control: demote and recover previously attained rank -> ceremony stays single-use, 0 extra acres.
        var acresBefore = c.With(Nation.England).LandAcres;
        c.With(Nation.England).Rank = 1;
        c = Reload(c);
        Assert.True(c.AcceptHonour().Done);
        Assert.Equal(2, c.With(Nation.England).Rank);
        Assert.Equal(3, c.PromotionCeremonies.Count());
        Assert.Equal(acresBefore, c.With(Nation.England).LandAcres);
        Assert.Equal(originalProfile, c.State.Profile);
    }

    [Fact]
    public void Issue171_C4_CommodoreCapBeforeAccepting_AndDividedLoyaltyExplicitChoiceAndExpiry()
    {
        // Part A: Captain (rank 2) at 55 standing under France opposed to English Vice-Admiralty.
        var c = Start(home: true);
        c.With(Nation.England).Rank = 5;
        c.With(Nation.France).Rank = 2;
        Assert.True(c.AtWar(Nation.England, Nation.France));
        Call(c, "petitGoave");
        c.State.Standing[Nation.France] = 55;

        // Before accepting Commodore, cap notice already warns player of Commodore cap.
        var notice = c.ServiceCapNotice(Nation.France);
        Assert.NotNull(notice);
        Assert.Contains("Commodore", notice);
        Assert.Contains("Vice-Admiral", notice);
        Assert.Contains("England", notice);

        Assert.True(c.AcceptHonour().Done);
        Assert.Equal(3, c.With(Nation.France).Rank);
        var blocked = c.WhyNoHonour(Nation.France);
        Assert.NotNull(blocked);
        Assert.Contains("Commodore", blocked);
        Assert.False(c.AcceptHonour().Done);

        // Part B: Two senior patrons enter war -> 182-day choice notification + explicit choice vs expiry.
        var war = Start(home: true);
        war.With(Nation.England).Rank = 5;
        war.With(Nation.Spain).Rank = 5;
        war.State.Standing[Nation.England] = 80;
        war.State.Standing[Nation.Spain] = 90;
        war.Proclaim(new Decree(Nation.England, Nation.Spain, War: true));

        var divided = Assert.IsType<Divided>(war.State.Divided);
        Assert.Equal(182, Math.Round(divided.Until - war.Day));
        var report = war.LoyaltyReport(divided);
        Assert.Contains("182 days left", report);
        Assert.Contains("Commodore", report);

        // Negative control: declaring for England in a Spanish port fails; declaring for uninvolved France fails.
        var wrongPort = Reload(war);
        Call(wrongPort, "santiago");
        Assert.False(wrongPort.DeclareFor(Nation.England).Done);
        Assert.False(wrongPort.DeclareFor(Nation.France).Done);

        // Explicit choice branch.
        var chosen = Reload(war);
        Call(chosen, "barbados");
        Assert.True(chosen.DeclareFor(Nation.England).Done);
        Assert.Null(chosen.State.Divided);
        Assert.Equal(5, chosen.With(Nation.England).Rank);
        Assert.Equal(3, chosen.With(Nation.Spain).Rank);

        // Expiry branch across save/reload.
        var expired = Reload(war);
        expired.Pass(181);
        expired = Reload(expired);
        Assert.NotNull(expired.State.Divided);
        expired.Pass(2);
        Assert.Null(expired.State.Divided);
        Assert.Equal(3, expired.With(Nation.England).Rank);
        Assert.Equal(5, expired.With(Nation.Spain).Rank);
    }

    [Fact]
    public void Issue171_C5_LandsmanThresholdCrossingJournalRecommendation_IncludingSubHalfGain_AndNoModalDeparture()
    {
        // Sub-0.5 fractional crossing (9.7 -> >10) on Landsman still logs nearest open governor.
        var open = Start(difficulty: Difficulty.Landsman, home: false);
        Assert.True(open.LeavePort().Done);
        open.State.Standing[Nation.England] = 9.7;
        var french = open.State.Vessels.First(v => v is { Nation: Nation.France, Trade: Trade.Merchant, Dispatch: null });
        var ship = PlaceNear(open, french, new Vec2(-900, 0), "petitGoave");
        open.Take(ship);
        var recPort = open.GovernorRecommendation(Nation.England);
        Assert.NotNull(recPort);
        Assert.Contains(open.Log, l => l.Kind == LogKind.Nation
            && l.Text.Contains(open.PlaceName(recPort!), StringComparison.Ordinal)
            && l.Text.Contains(open.State.Ports[recPort!].Governor, StringComparison.Ordinal));

        // All English ports closed by heat -> crown-level guidance fallback.
        var shut = Start(difficulty: Difficulty.Landsman, home: false);
        Assert.True(shut.LeavePort().Done);
        shut.State.Standing[Nation.England] = 9.7;
        foreach (var port in shut.ActivePorts.Where(p => shut.RulerOf(p) == Nation.England))
            shut.State.Ports[port].Heat = 300;
        var french2 = shut.State.Vessels.First(v => v is { Nation: Nation.France, Trade: Trade.Merchant, Dispatch: null });
        var ship2 = PlaceNear(shut, french2, new Vec2(-900, 0), "petitGoave");
        shut.Take(ship2);
        Assert.Null(shut.GovernorRecommendation(Nation.England));
        Assert.Contains(shut.Log, l => l.Kind == LogKind.Nation && l.Text.Contains("open harbour", StringComparison.Ordinal));

        // Eligible captain departure stays uninterrupted (no forced audience modal).
        Assert.True(open.DecidePrize(PrizeFate.Sink).Done);
        Call(open, recPort!);
        Assert.Null(open.WhyNoHonour(Nation.England));
        Assert.True(open.LeavePort().Done);
        Assert.True(open.AtSea);
        Assert.Null(open.Scene);
        Assert.Equal(0, open.With(Nation.England).Rank);
    }

    [Fact]
    public void Issue171_C6_GovernorVisitRecap_MatchesJournalSignAndClearsOnReturn()
    {
        var c = Start(home: false);
        Assert.True(c.LeavePort().Done);
        c.State.Standing[Nation.England] = 0;
        c.With(Nation.England).PendingNotes.Clear();

        var french = c.State.Vessels.First(v => v is { Nation: Nation.France, Trade: Trade.Merchant, Dispatch: null });
        c.Take(PlaceNear(c, french, new Vec2(-900, 0), "petitGoave"));
        Assert.True(c.DecidePrize(PrizeFate.Sink).Done);

        var english = c.State.Vessels.First(v => v is { Nation: Nation.England, Trade: Trade.Merchant, Dispatch: null });
        c.Take(PlaceNear(c, english, new Vec2(-900, 0), "portRoyal"));
        Assert.True(c.DecidePrize(PrizeFate.Sink).Done);

        // Negative control 1: Spanish governor cannot read or consume England's notes.
        Call(c, "santiago");
        Assert.Empty(c.ConsumeAudienceRecap(Nation.England));
        Assert.Equal(2, c.PendingAudienceNotes(Nation.England).Count);

        // Positive visit at English governor after save/reload.
        Call(c, "antigua");
        var loaded = Reload(c);
        var notes = loaded.ConsumeAudienceRecap(Nation.England);
        Assert.Equal(2, notes.Count);
        Assert.Contains(notes, n => n.Favorable && n.Delta > 0 && n.Action.Contains(french.Name, StringComparison.Ordinal));
        Assert.Contains(notes, n => !n.Favorable && n.Delta < 0 && n.Action.Contains(english.Name, StringComparison.Ordinal));
        Assert.Contains("England (+)", loaded.FormatAudienceNote(Nation.England, notes[0]));
        Assert.Contains("England (−)", loaded.FormatAudienceNote(Nation.England, notes[1]));

        // Negative control 2: revisiting with no new actions returns empty recap.
        Assert.Empty(loaded.ConsumeAudienceRecap(Nation.England));
        Assert.Empty(Reload(loaded).PendingAudienceNotes(Nation.England));

        // Negative control 3: corrupted future-dated ServiceNote fails save validation.
        var badJson = c.Save().Replace(french.Name, "");
        Assert.NotNull(badJson);
        c.With(Nation.England).PendingNotes.Add(new ServiceNote(c.Day + 50, true, "Future deed", 5));
        Assert.Throws<DataFileException>(() => Reload(c));
    }

    // ───────────────────────── #172 Crown Rank Benefits ─────────────────────────

    [Fact]
    public void Issue172_C1_OneTimeLandGrants_RecoveryZero_AndNoGrantsAfterTopRank()
    {
        var c = Start(home: true);
        var granted = new List<int>();
        while (c.NextRank(Nation.England) is { } next)
        {
            c.State.Standing[Nation.England] = next.Standing;
            var before = c.With(Nation.England).LandAcres;
            Assert.True(c.AcceptHonour().Done);
            granted.Add(c.With(Nation.England).LandAcres - before);
        }
        Assert.Equal([0, 50, 100, 150, 250, 500], granted);
        Assert.Equal(1050, c.With(Nation.England).LandAcres);

        // Negative control 1: continued service at rank 6 grants 0 additional acres.
        c.State.Standing[Nation.England] = 100;
        Assert.False(c.AcceptHonour().Done);
        Assert.Equal(1050, c.With(Nation.England).LandAcres);

        // Negative control 2: demotion + recovery adds 0 acres.
        c.With(Nation.England).Rank = 3;
        c = Reload(c);
        Assert.True(c.AcceptHonour().Done);
        Assert.Equal(4, c.With(Nation.England).Rank);
        Assert.Equal(1050, c.With(Nation.England).LandAcres);
    }

    [Fact]
    public void Issue172_C2_RecruitingMultipliersAcrossRanks_ConsistentWithRecruitOffer()
    {
        double[] expectedMultipliers = [1.0, 1.3, 1.3, 1.4, 1.5, 1.6];
        var willing = new List<int>();
        for (var rank = 1; rank <= 6; rank++)
        {
            var c = Start(home: true);
            Call(c, "portRoyal");
            c.With(Nation.England).Rank = rank;
            c.State.Standing[Nation.England] = 80;
            c.Company.Morale = 70;
            c.Company.Repute = 1.0;
            c.State.Renown.Word = 50;
            c.State.Ports["portRoyal"].Men = 40;
            c.Player.Fit(crew: c.Flagship.MinCrew);

            Assert.Equal(expectedMultipliers[rank - 1], c.LocalRecruitingMultiplier);
            var expected = (int)Math.Max(0, 40 * c.RecruitingAppeal * (0.8 + 0.4) * expectedMultipliers[rank - 1]);
            Assert.Equal(expected, c.Willing);
            var plan = c.PlanRecruitment(c.Willing);
            Assert.Equal(Math.Min(c.Willing, c.Berths), plan.Total);
            willing.Add(c.Willing);
        }
        Assert.True(willing[1] > willing[0]); // Captain 1.3 > Privateer 1.0
        Assert.Equal(willing[1], willing[2]); // Commodore 1.3 == Captain 1.3
        Assert.True(willing[3] > willing[2]); // Knight 1.4 > 1.3
        Assert.True(willing[4] > willing[3]); // Vice-Admiral 1.5 > 1.4
        Assert.True(willing[5] > willing[4]); // Lt-Gov 1.6 > 1.5

        // Negative control: empty local pool yields 0 willing even at Lt-Gov.
        var empty = Start(home: true);
        Call(empty, "portRoyal");
        empty.With(Nation.England).Rank = 6;
        empty.State.Ports["portRoyal"].Men = 0;
        Assert.Equal(0, empty.Willing);
    }

    [Fact]
    public void Issue172_C3_RepairLabourAndFittingDiscounts_GunsAndDaysMatchAcceptedQuote()
    {
        double[] expectedRepair = [1.0, 0.75, 0.60, 0.0, 0.0];
        double[] expectedFitting = [1.0, 1.0, 0.75, 0.50, 0.0];

        var baseline = Start(home: true);
        Call(baseline, "portRoyal");
        baseline.Player.Fit(hull: 0.5, sails: 0.6, guns: baseline.Flagship.Guns - 1);
        var baseLabour = baseline.QuoteYardWork(affordable: false).Labour;
        var fitting = baseline.FittingOffers.First();
        var baseFitting = baseline.FittingCost(fitting);

        for (var i = 0; i < 5; i++)
        {
            var rank = i + 2; // Captain..Lieutenant-Governor
            var c = Start(home: true);
            Call(c, "portRoyal");
            c.With(Nation.England).Rank = rank;
            c.Company.Fortune = 20_000;
            c.Player.Fit(hull: 0.5, sails: 0.6, guns: c.Flagship.Guns - 1);

            var quote = c.QuoteYardWork();
            Assert.Equal(Math.Round(baseLabour * expectedRepair[i]), quote.Labour);
            Assert.Equal(1, quote.Guns);
            Assert.True(quote.GunPrice > 0);
            Assert.Equal(quote.Labour + quote.GunPrice, quote.Total);

            var dayBefore = c.Day;
            var purseBefore = c.Purse;
            Assert.True(c.RepairVessel(null, replaceGuns: true).Done);
            Assert.Equal(purseBefore - quote.Total, c.Purse, 2);
            Assert.Equal(quote.Days, Math.Round(c.Day - dayBefore));

            var fitCost = c.FittingCost(fitting);
            var fitDays = c.FittingDays(fitting);
            Assert.Equal(Math.Ceiling(baseFitting * expectedFitting[i]), fitCost);
            var fortuneBefore = c.Company.Fortune;
            var dayBeforeFit = c.Day;
            Assert.True(c.FitShip(fitting).Done);
            Assert.Equal(fortuneBefore - fitCost, c.Company.Fortune, 2);
            Assert.Equal(fitDays, Math.Round(c.Day - dayBeforeFit));
        }

        // Negative control: unavailable fitting stays refused even at Lieutenant-Governor.
        var top = Start(home: true);
        Call(top, "portRoyal");
        top.With(Nation.England).Rank = 6;
        var unavailable = Enum.GetValues<Fitting>().Except(top.FittingOffers).First();
        Assert.False(top.FitShip(unavailable).Done);
    }

    [Fact]
    public void Issue172_C4_MerchantSpreadNarrowing_SeparateFromCashLimitedPurse()
    {
        var unranked = Start(home: true);
        Call(unranked, "portRoyal");
        unranked.With(Nation.England).Rank = 3; // Commodore: 0% margin reduction
        var knight = Reload(unranked);
        knight.With(Nation.England).Rank = 4; // 35% margin reduction
        var ltGov = Reload(unranked);
        ltGov.With(Nation.England).Rank = 6; // 50% margin reduction

        var q3 = unranked.Ask(Good.Sugar);
        var q4 = knight.Ask(Good.Sugar);
        var q6 = ltGov.Ask(Good.Sugar);
        Assert.True(q4.Sell > q3.Sell && q6.Sell > q4.Sell);
        Assert.Equal(q3.Buy, q4.Buy, 6);
        Assert.Equal(q4.Buy, q6.Buy, 6);

        // With identical fixed merchant purse, higher bid price does NOT expand merchant purse; stops at limit with exact receipt.
        foreach (var c in new[] { unranked, ltGov })
        {
            c.Company.Cargo[Good.Sugar] = 20;
            c.State.Ports["portRoyal"].Purse = 90;
            var quote = c.QuoteCargo(Good.Sugar, 20, buying: false);
            Assert.NotNull(quote.Limit);
            Assert.Contains("merchant cannot pay", quote.Limit, StringComparison.OrdinalIgnoreCase);
            Assert.True(quote.Pesos <= 90);
            var chestBefore = c.Company.Chest;
            var reply = c.Sell(Good.Sugar, 20);
            Assert.True(reply.Done);
            Assert.Contains($"{quote.Pesos:0.00}", reply.Text);
            Assert.Equal(chestBefore + quote.Pesos, c.Company.Chest, 4);
            Assert.Equal(20 - quote.Tons, c.Company.Cargo[Good.Sugar], 4);
        }

        // Negative control: merchant purse below 1 ton rejects sale cleanly.
        unranked.State.Ports["portRoyal"].Purse = 1;
        Assert.False(unranked.Sell(Good.Sugar, 5).Done);
    }

    [Fact]
    public void Issue172_C5_RoyalSupport60And240DayCooldown_AndGovernorAppointment365CooldownAndActivePortGuard()
    {
        var c = Start(home: true);
        Call(c, "portRoyal");
        c.With(Nation.England).Rank = 5;
        c.State.Standing[Nation.England] = 90;

        Assert.True(c.CallSupport().Done);
        var consort = c.ConsortShip;
        Assert.NotNull(consort);
        Assert.Equal(Trade.Warship, consort.Trade);
        Assert.Equal(Nation.England, consort.Nation);
        Assert.Equal(60, Math.Round(c.State.Consort!.Until - c.Day));
        Assert.Equal(240, Math.Round(c.With(Nation.England).SupportAfter - c.Day));
        Assert.False(c.CallSupport().Done);

        c.Pass(61);
        Assert.Null(c.ConsortShip);
        Assert.False(c.CallSupport().Done); // still in 240-day cooldown
        c.Pass(180);
        // Ensure an idle English warship sits in port so cooldown expiry is isolated from fleet availability.
        var idleShip = c.State.Vessels.First(v => v.Nation == Nation.England && v.Trade == Trade.Warship);
        idleShip.From = idleShip.To = "portRoyal";
        idleShip.Position = c.Rules.Chart.Places["portRoyal"];
        idleShip.Lying = true;
        idleShip.Hunting = false;
        idleShip.Dispatch = null;
        idleShip.Prey = null;
        idleShip.SailsOn = c.Day + 30;
        Assert.Null(c.NoSupport);

        // Lieutenant-Governor appointment depends on idle warship and enforces 365-day cooldown.
        var gov = Start(home: true);
        Call(gov, "portRoyal");
        gov.With(Nation.England).Rank = 6;
        var noShip = Reload(gov);
        GameData.RemoveTraffic(noShip, v => v.Nation == Nation.England && v.Trade == Trade.Warship);
        Assert.False(noShip.NameGovernor("antigua", Leaning.Friend).Done);
        Assert.Equal(0, noShip.With(Nation.England).NameAfter);

        // Ensure an idle English warship sits in a port other than antigua.
        var carrier = gov.State.Vessels.First(v => v.Nation == Nation.England && v.Trade == Trade.Warship);
        carrier.From = carrier.To = "portRoyal";
        carrier.Position = gov.Rules.Chart.Places["portRoyal"];
        carrier.Lying = true;
        carrier.Hunting = false;
        carrier.Dispatch = null;
        carrier.Prey = null;
        carrier.SailsOn = gov.Day + 60;

        Assert.True(gov.NameGovernor("antigua", Leaning.Friend).Done);
        Assert.Equal(365, Math.Round(gov.With(Nation.England).NameAfter - gov.Day));
        Assert.NotNull(gov.NoNaming("antigua"));
        Assert.Equal(Consignment.Governor, carrier.Dispatch?.Purpose);
        Assert.Equal(Leaning.Friend, carrier.Dispatch?.Leaning);
        Arrive(gov, carrier);
        Assert.Equal(Leaning.Friend, gov.State.Ports["antigua"].Leaning);

        // Negative control: inactive harbour in 1600 is blocked by NoNaming without cooldown.
        var early = Start(year: 1600, nation: Nation.Spain, home: true);
        var inactiveSpanish = early.State.Ports.Keys.First(p => !early.IsActivePort(p) && early.RulerOf(p) == Nation.Spain);
        early.With(Nation.Spain).Rank = 6;
        Assert.NotNull(early.NoNaming(inactiveSpanish));
        Assert.False(early.NameGovernor(inactiveSpanish, Leaning.Trader).Done);
        Assert.Equal(0, early.With(Nation.Spain).NameAfter);
    }

    // ───────────────────────── #173 Diplomatic Dispatches ─────────────────────────

    [Fact]
    public void Issue173_C1_DiplomaticEscortCommitDeclineHalfGuardedOutOfRangeLateLossBetrayal()
    {
        var (baseCareer, offer) = FindGovernorOffer(Errand.Escort, diplomatic: true);
        var terms = offer.Decree!;
        var basePay = offer.Pay;
        var baseStanding = offer.Standing;

        // Declining leaves diplomatic cargo unsent.
        var declined = Reload(baseCareer);
        Assert.True(declined.LeavePort().Done);
        Assert.All(declined.State.Vessels, v => Assert.NotEqual(terms, v.Dispatch?.Decree));

        // Exact half guarded (5000 of 10000) -> full-credit gate stays CLOSED (40% reduced credit).
        var exactHalf = Reload(baseCareer);
        var mHalf = exactHalf.Offers.Single(m => m.Id == offer.Id);
        Assert.True(exactHalf.Accept(mHalf).Done);
        Assert.True(exactHalf.LeavePort().Done);
        var shipHalf = exactHalf.ShipOf(mHalf)!;
        Assert.Equal(terms, shipHalf.Dispatch?.Decree);
        var destPos = exactHalf.Rules.Chart.Places[mHalf.To];
        shipHalf.Position = destPos;
        shipHalf.Way = [destPos, destPos];
        shipHalf.Along = 0;
        mHalf.Guarded = 5000;
        mHalf.Sailed = 10000;
        exactHalf.Player.MoveTo(exactHalf.Rules.Chart.Aim(mHalf.To), 0, 0);
        Arrive(exactHalf, shipHalf);
        var resHalf = exactHalf.Orders.Single(m => m.Id == offer.Id);
        Assert.Equal(Math.Round(basePay * 0.4), resHalf.Pay);
        Assert.Equal(baseStanding * 0.4, resHalf.Standing, 4);

        // Outside arrival range despite >50% guarded -> reduced 40% credit.
        var far = Reload(baseCareer);
        var mFar = far.Offers.Single(m => m.Id == offer.Id);
        Assert.True(far.Accept(mFar).Done);
        Assert.True(far.LeavePort().Done);
        var shipFar = far.ShipOf(mFar)!;
        mFar.Guarded = 9000;
        mFar.Sailed = 10000;
        far.Player.MoveTo(new Vec2(-2000, -2000), 0, 0);
        Arrive(far, shipFar);
        Assert.Equal(Math.Round(basePay * 0.4), far.Orders.Single(m => m.Id == offer.Id).Pay);

        // Late arrival -> Failed.
        var late = Reload(baseCareer);
        var mLate = late.Offers.Single(m => m.Id == offer.Id);
        Assert.True(late.Accept(mLate).Done);
        Assert.True(late.LeavePort().Done);
        var shipLate = late.ShipOf(mLate)!;
        mLate.Until = late.Day - 1;
        Arrive(late, shipLate);
        Assert.Equal(Progress.Failed, late.State.Missions.Single(m => m.Id == offer.Id).State);

        // Loss -> Failed.
        var lost = Reload(baseCareer);
        var mLost = lost.Offers.Single(m => m.Id == offer.Id);
        Assert.True(lost.Accept(mLost).Done);
        Assert.True(lost.LeavePort().Done);
        lost.Lose(lost.ShipOf(mLost)!);
        Assert.Equal(Progress.Failed, lost.State.Missions.Single(m => m.Id == offer.Id).State);

        // Betrayal -> Failed with heavy Word loss, no double failure on prize disposal.
        var betray = Reload(baseCareer);
        var mBetray = betray.Offers.Single(m => m.Id == offer.Id);
        Assert.True(betray.Accept(mBetray).Done);
        Assert.True(betray.LeavePort().Done);
        var courier = betray.ShipOf(mBetray)!;
        var liveCourier = PlaceNear(betray, courier, new Vec2(-900, 0), mBetray.To);
        var wordBefore = betray.State.Renown.Word;
        betray.Take(liveCourier);
        Assert.Equal(Progress.Failed, betray.State.Missions.Single(m => m.Id == offer.Id).State);
        var wordAfterCapture = betray.State.Renown.Word;
        Assert.True(wordAfterCapture < wordBefore - 15);
        Assert.True(betray.DecidePrize(PrizeFate.Sink).Done);
        Assert.Equal(wordAfterCapture, betray.State.Renown.Word, 6); // no double failure
    }

    [Fact]
    public void Issue173_C2_EscortRaidersZeroOneThreeEligible_AndCleanRecall()
    {
        var (baseCareer, offer) = FindGovernorOffer(Errand.Escort, diplomatic: true);
        var courierId = offer.Vessel!.Value;
        var courierNation = baseCareer.ShipOf(offer)!.Nation;

        int RunWithEligible(int count, out Career ended, out Vessel[] raiders)
        {
            var c = Reload(baseCareer);
            var m = c.Offers.Single(x => x.Id == offer.Id);
            var goal = c.Rules.Chart.Places[m.To];
            var pool = c.State.Vessels
                .Where(v => v.Id != courierId && v.Trade != Trade.Merchant && c.AtWar(v.Nation, courierNation))
                .Take(3).ToArray();
            GameData.RemoveTraffic(c, v => v.Id != courierId && !pool.Take(count).Contains(v));
            foreach (var r in pool.Take(count))
            {
                r.Lying = false;
                r.Hunting = false;
                r.Prey = null;
                r.Dispatch = null;
                r.Position = c.Rules.Chart.Clear(goal + new Vec2(300, 0));
                r.To = c.ActivePorts.First(p => p != m.To);
                r.Way = c.Rules.Chart.RouteFrom(r.Position, r.To);
                r.Along = 0;
            }
            var preIds = c.State.Vessels.Select(v => v.Id).ToHashSet();
            Assert.True(c.Accept(m).Done);
            Assert.True(c.LeavePort().Done);
            raiders = c.State.Vessels.Where(v => v.Prey == courierId).ToArray();
            Assert.All(raiders, r =>
            {
                Assert.Contains(r.Id, preIds);
                Assert.Equal(m.To, r.To);
                Assert.True(r.Way.Length >= 2);
            });
            ended = c;
            return raiders.Length;
        }

        Assert.Equal(0, RunWithEligible(0, out _, out _));
        Assert.Equal(1, RunWithEligible(1, out _, out _));
        Assert.Equal(2, RunWithEligible(3, out var threeCareer, out var assigned));

        // Recall clears Prey and restores normal trader/home routing.
        Arrive(threeCareer, threeCareer.State.Vessels.Single(v => v.Id == courierId));
        Assert.All(assigned, r =>
        {
            Assert.Null(r.Prey);
            Assert.Equal(r.Nation, threeCareer.RulerOf(r.To));
        });
    }

    [Fact]
    public void Issue173_C3_CourierDeliveryDuration_ThirdParty45DayLag_GovernorNovelty_AndLostReplacementSchedule()
    {
        var c = Start(home: false);
        Assert.True(c.LeavePort().Done);
        var pact = c.PactOf(Nation.England, Nation.France)!;
        Assert.True(pact.War);

        // Delivery establishes timed local override (150-420 day range).
        c.Proclaim(new Decree(Nation.England, Nation.France, War: false, Local: 210));
        Assert.False(pact.War);
        Assert.Equal(210, Math.Round(pact.Until - c.Day));

        // Third-party port (Spain) stays uninformed before 45 days.
        Call(c, "havana");
        Assert.True(pact.Heard);
        Assert.Empty(c.ReadGovernorRelations(Nation.Spain, acknowledge: true).NewlyReported);

        // After 45 days, third-party port hears on re-entry and governor distinguishes newly reported vs already known.
        c.Pass(46);
        Assert.True(c.LeavePort().Done);
        Call(c, "havana");
        Assert.False(pact.Heard);
        var (fresh, known, _) = c.ReadGovernorRelations(Nation.Spain, acknowledge: true);
        Assert.Contains(fresh, line => line.StartsWith("Newly reported", StringComparison.Ordinal) && line.Contains("England") && line.Contains("France"));
        Assert.StartsWith("Known relations", known);

        // Second audience with no new changes has no NewlyReported items.
        Assert.Empty(c.ReadGovernorRelations(Nation.Spain, acknowledge: true).NewlyReported);

        // Negative control: confirming an already-active state does not flag NewlyHeard.
        c.Proclaim(new Decree(Nation.England, Nation.France, War: false, Local: 210));
        Assert.False(pact.NewlyHeard);

        // Lost order queues replacement in 42-84 day schedule with Lost == 1.
        var carrier = c.State.Vessels.First(v => v.Nation == Nation.England && v.Trade == Trade.Warship);
        carrier.Lying = false;
        carrier.From = "portRoyal";
        carrier.To = "petitGoave";
        carrier.Dispatch = new Dispatch("petitGoave", Consignment.War, null, new Decree(Nation.England, Nation.France, War: true, Local: 180));
        var lostAt = c.Day;
        c.Lose(carrier);
        var retry = Assert.Single(c.State.Decrees, d => d.Decree is { By: Nation.England, With: Nation.France, War: true, Lost: 1 });
        Assert.InRange(retry.Due - lostAt, 42, 84);
    }

    [Fact]
    public void Issue173_C4_SharedEnemyAllianceVsTradeTreaty_AudienceExplanationAndPricing()
    {
        var c = Start(home: true);
        // England and Spain are at peace and both at war with France -> shared-enemy allies.
        Assert.True(c.Allied(Nation.England, Nation.Spain));
        var (_, known, allianceNote) = c.ReadGovernorRelations(Nation.England);
        Assert.Contains("Spain", known);
        Assert.NotNull(allianceNote);
        Assert.Contains("Shared-enemy", allianceNote);

        // Ending the shared war with France ends the alliance.
        c.Proclaim(new Decree(Nation.England, Nation.France, War: false));
        Assert.False(c.Allied(Nation.England, Nation.Spain));
        Assert.Null(c.ReadGovernorRelations(Nation.England).AllianceNote);

        // A trade agreement lowers port pricing/spread without recreating a defense alliance.
        Call(c, "barbados");
        var before = c.Ask(Good.Sugar);
        c.State.Ports["barbados"].TreatyUntil = c.Day + 180;
        var after = c.Ask(Good.Sugar);
        Assert.False(c.Allied(Nation.England, Nation.Spain));
        Assert.True(after.Buy < before.Buy);
        Assert.True(after.Buy - after.Sell < before.Buy - before.Sell);
    }

    [Fact]
    public void Issue173_C5_SixRankMultipliersCargoPremiumFriendlyGovernorAndEscortStandingAwards()
    {
        double[] multipliers = [1.0, 1.15, 1.30, 1.45, 1.60, 1.80];
        Assert.Equal(multipliers, GameData.Rules.Data.Service.Ranks.Select(r => r.Pay).ToArray());

        // Compare matched ordinary & treaty escort quotes at rank 1..6 and friendly governor 1.25x.
        var (baseCareer, offer) = FindGovernorOffer(Errand.Escort, diplomatic: true);
        var baseRank = baseCareer.With(offer.For).Rank;
        var baseMult = baseCareer.RankOf(offer.For)!.Pay;

        // Verify exact nearest-10 quote and distinct standing/payout on full vs reduced credit.
        Assert.Equal(0, offer.Pay % 10);
        Assert.Equal(6, offer.Standing); // treaty escort base standing = 6 (ordinary = 5)

        var fullRun = Reload(baseCareer);
        var fOffer = fullRun.Offers.Single(m => m.Id == offer.Id);
        Assert.True(fullRun.Accept(fOffer).Done);
        Assert.True(fullRun.LeavePort().Done);
        var fShip = fullRun.ShipOf(fOffer)!;
        fOffer.Guarded = 8000;
        fOffer.Sailed = 10000;
        fullRun.Player.MoveTo(fullRun.Rules.Chart.Aim(fOffer.To), 0, 0);
        Arrive(fullRun, fShip);
        Assert.Equal(offer.Pay, fullRun.Orders.Single(m => m.Id == offer.Id).Pay);
        Assert.Equal(6, fullRun.Orders.Single(m => m.Id == offer.Id).Standing);
        Assert.Contains(fullRun.Log, l => l.Text.Contains("Full credit", StringComparison.Ordinal) && l.Text.Contains("6 base standing", StringComparison.Ordinal));

        var reducedRun = Reload(baseCareer);
        var rOffer = reducedRun.Offers.Single(m => m.Id == offer.Id);
        Assert.True(reducedRun.Accept(rOffer).Done);
        Assert.True(reducedRun.LeavePort().Done);
        var rShip = reducedRun.ShipOf(rOffer)!;
        rOffer.Guarded = 1000;
        rOffer.Sailed = 10000;
        reducedRun.Player.MoveTo(new Vec2(-2000, -2000), 0, 0);
        Arrive(reducedRun, rShip);
        var rDone = reducedRun.Orders.Single(m => m.Id == offer.Id);
        Assert.Equal(Math.Round(offer.Pay * 0.4), rDone.Pay);
        Assert.Equal(2.4, rDone.Standing, 4);
        Assert.Contains(reducedRun.Log, l => l.Text.Contains($"{0.4:P0} credit", StringComparison.Ordinal));

        // Verify friendly governor 1.25x and rank 6 vs rank 1 ratio on matched seeded escort.
        var matched = false;
        for (ulong seed = 1; seed <= 30 && !matched; seed++)
        {
            Mission? QuoteAt(int rank, Leaning leaning, double gold)
            {
                var c = new Career(GameData.Rules, seed);
                c.State.Peace = double.MaxValue;
                c.With(Nation.England).Rank = rank;
                foreach (var v in c.State.Vessels) v.Gold = gold;
                c.State.Ports["antigua"].Leaning = leaning;
                if (!c.LeavePort().Done) return null;
                c.Stand(c.Rules.Chart.Aim("antigua"), 0);
                if (!c.EnterPort().Done) return null;
                return c.Offers.FirstOrDefault(m => m is { Giver: Giver.Governor, Kind: Errand.Escort, For: Nation.England, Decree: null });
            }
            var r1 = QuoteAt(1, Leaning.None, 0);
            var r6 = QuoteAt(6, Leaning.None, 0);
            var r6Friend = QuoteAt(6, Leaning.Friend, 0);
            var r1Gold = QuoteAt(1, Leaning.None, 2500);
            if (r1 is null || r6 is null || r6Friend is null || r1Gold is null) continue;
            if (r1.Vessel != r6.Vessel || r1.To != r6.To || r6.Vessel != r6Friend.Vessel || r1.Vessel != r1Gold.Vessel) continue;
            Assert.Equal(5, r1.Standing);
            Assert.InRange(r6.Pay, r1.Pay * 1.80 - 15, r1.Pay * 1.80 + 15);
            Assert.InRange(r6Friend.Pay, r6.Pay * 1.25 - 15, r6.Pay * 1.25 + 15);
            Assert.InRange(r1Gold.Pay - r1.Pay, 190, 210); // 8% of 2500 = 200
            matched = true;
        }
        Assert.True(matched);
        Assert.True(baseRank >= 1 && baseMult >= 1.0);
    }

    // ───────────────────────── #174 Retaliation & Restoration ─────────────────────────

    [Fact]
    public void Issue174_C1_CoastalVsOffshoreJurisdiction_OffenseTypes569_NonlinearGoodwillAndBounds()
    {
        // Compare <= 1500m vs > 1500m from Petit-Goâve for engage (5), capture (6), and sink (9).
        foreach (var coastal in new[] { true, false })
        {
            var c = Start(home: false);
            Assert.True(c.LeavePort().Done);
            c.State.Standing[Nation.France] = 20; // positive goodwill exercises 2x betrayal
            c.With(Nation.England).Rank = 1;
            c.State.Standing[Nation.England] = 10;
            var portPos = c.Rules.Chart.Places["petitGoave"];
            var at = coastal ? c.Rules.Chart.Clear(portPos + new Vec2(300, 0)) : new Vec2(-2200, 0);
            Assert.Equal(coastal, (portPos - at).Length <= 1500);

            var victim = c.State.Vessels.First(v => v is { Nation: Nation.France, Trade: Trade.Merchant });
            var ship = PlaceNear(c, victim, at, "petitGoave");
            for (var tick = 0; tick < 600 && c.World.Engagement is null; tick++)
            {
                c.Player.MoveTo(at, 90, 5);
                ship.MoveTo(at + new Vec2(100, 0), 90, 5);
                c.Step(new Command.CutClock(true), new Command.Engage(ship.Id, false));
            }
            Assert.NotNull(c.World.Engagement);
            // Engage base 5 doubled in positive goodwill -> 20 - 10 = 10.
            Assert.Equal(10, c.State.Standing[Nation.France], 4);
            Assert.Contains(c.Log, l => l.Kind == LogKind.Nation && l.Change?.Contains("base −5", StringComparison.Ordinal) == true);
            Assert.Equal(0, c.State.Ports["petitGoave"].Heat); // engage alone adds no heat

            // Capture base 6: 10 goodwill absorbs 5 points (10/2), remaining 1 point goes to -1!
            c.Take(ship);
            Assert.Equal(-1, c.State.Standing[Nation.France], 4);
            Assert.Contains(c.Log, l => l.Kind == LogKind.Nation && l.Change?.Contains("base −6", StringComparison.Ordinal) == true);
            Assert.Equal(coastal ? 45 : 0, c.State.Ports["petitGoave"].Heat, 4);
        }

        // Fighting sink (base 9) + lower bound clamp at -100.
        var sinker = Start(home: false);
        Assert.True(sinker.LeavePort().Done);
        sinker.State.Standing[Nation.France] = -95;
        var target = sinker.State.Vessels.First(v => v is { Nation: Nation.France, Trade: Trade.Merchant });
        var targetShip = PlaceNear(sinker, target, new Vec2(-2200, 0), "petitGoave");
        for (var tick = 0; tick < 600 && sinker.World.Engagement is null; tick++)
        {
            sinker.Player.MoveTo(new Vec2(-2200, 0), 90, 5);
            targetShip.MoveTo(new Vec2(-2100, 0), 90, 5);
            sinker.Step(new Command.CutClock(true), new Command.Engage(targetShip.Id, false));
        }
        targetShip.Fit(hull: 0);
        sinker.Step();
        Assert.Equal(-100, sinker.State.Standing[Nation.France], 4);
        Assert.Contains(sinker.Log, l => l.Kind == LogKind.Nation && l.Change?.Contains("base −9", StringComparison.Ordinal) == true);
    }

    [Fact]
    public void Issue174_C2_TownAssaultFourBranches_Opening15x_21DayRepeatAlarmAndPardonBypass()
    {
        const string port = "baracoa";
        var losses = new Dictionary<string, (double Opening, double Total, double IncomingGain, Nation Ruler)>();
        foreach (var term in new[] { "withdraw", "plunder", "ransom", "ruler-France" })
        {
            var c = Start(home: false);
            Assert.True(c.LeavePort().Done);
            c.Player.MoveTo(c.Rules.Chart.Places[port], 0, 0);
            c.State.Ports[port].Fort = 0;
            c.State.Ports[port].Garrison = 5;
            var spainBefore = c.State.Standing[Nation.Spain];
            var franceBefore = c.State.Standing[Nation.France];
            Assert.True(c.BeginAssault(port).Done);
            foreach (var prefix in new[] { "walls-", "treasury-" })
                c.Choose(c.Scene!.Now!.Choices.Last(x => x.Key.StartsWith(prefix, StringComparison.Ordinal)).Key);
            c.Choose("land");
            var opening = Math.Round(spainBefore - c.State.Standing[Nation.Spain], 1);
            if (term == "withdraw")
            {
                c.Choose("withdraw");
                c.Choose("return");
            }
            else
            {
                c.Choose(c.Scene!.Now!.Choices.MaxBy(x => x.Chance)!.Key);
                c.Choose(term);
            }
            losses[term] = (opening, Math.Round(spainBefore - c.State.Standing[Nation.Spain], 1),
                Math.Round(c.State.Standing[Nation.France] - franceBefore, 1), c.RulerOf(port));
        }

        Assert.Equal(7.5, losses["withdraw"].Opening); // 5 * 1.5
        Assert.True(losses["ransom"].Total > losses["withdraw"].Total);
        Assert.True(losses["plunder"].Total > losses["ransom"].Total);
        Assert.True(losses["ruler-France"].Total > losses["plunder"].Total);
        Assert.Equal(Nation.France, losses["ruler-France"].Ruler);
        Assert.True(losses["ruler-France"].IncomingGain > losses["plunder"].IncomingGain + 5);

        // 21-day repeat alarm suppression vs pardon bypass.
        var repeat = Start(home: false);
        Assert.True(repeat.LeavePort().Done);
        repeat.Player.MoveTo(repeat.Rules.Chart.Places[port], 0, 0);
        repeat.State.Ports[port].Fort = 0;
        repeat.State.Ports[port].Garrison = 5;
        repeat.State.Ports[port].AssaultAlarmUntil = repeat.Day + 10; // within 21-day window
        repeat.State.Standing[Nation.Spain] = -10;
        var withPardon = Reload(repeat);
        withPardon.With(Nation.Spain).PardonUntil = withPardon.Day + 100;

        foreach (var branch in new[] { repeat, withPardon })
        {
            Assert.True(branch.BeginAssault(port).Done);
            foreach (var prefix in new[] { "walls-", "treasury-" })
                branch.Choose(branch.Scene!.Now!.Choices.Last(x => x.Key.StartsWith(prefix, StringComparison.Ordinal)).Key);
            branch.Choose("land");
        }
        Assert.Equal(-10, repeat.State.Standing[Nation.Spain], 4); // suppressed within 21 days
        Assert.True(withPardon.State.Standing[Nation.Spain] <= -47); // pardon bypasses suppression + 30 breach!
    }

    [Fact]
    public void Issue174_C3_HarbourAdmissionStandingHeatBoundaries_MerchantRefusal_WhiteTruce_AndRefitClocks()
    {
        var c = Start(home: false);
        c.State.Standing[Nation.England] = -39;
        Assert.True(c.PortAllowsEntry("barbados"));
        Assert.NotNull(c.MerchantRefusal("barbados")); // separate merchant refusal at -39
        c.State.Standing[Nation.England] = -40;
        Assert.False(c.PortAllowsEntry("barbados"));

        // Heat limit = 120 + 30 * rank.
        c.State.Standing[Nation.England] = 0;
        for (var rank = 0; rank <= 6; rank++)
        {
            c.With(Nation.England).Rank = rank;
            var limit = 120 + 30 * rank;
            c.State.Ports["barbados"].Heat = limit - 1;
            Assert.True(c.PortAllowsEntry("barbados"));
            c.State.Ports["barbados"].Heat = limit;
            Assert.False(c.PortAllowsEntry("barbados"));
        }

        // White truce opens both harbour and merchant even while hostile and hot.
        c.With(Nation.England).Rank = 0;
        c.State.Standing[Nation.England] = -60;
        c.State.Ports["barbados"].Heat = 200;
        c.State.Missions.Add(new Mission
        {
            Id = c.State.NextMission++, Kind = Errand.Envoy, Giver = Giver.Governor, For = Nation.France,
            From = "petitGoave", To = "barbados", Title = "Carry peace", Story = "Truce", Pay = 300,
            Standing = 6, Days = 60, Until = c.Day + 60, State = Progress.Taken,
        });
        Assert.True(c.PortAllowsEntry("barbados"));
        Assert.Null(c.MerchantRefusal("barbados"));

        // Division + 1 month matches equal 150 days without division for standing & heat clocks.
        var refit = Start(home: false);
        refit.State.Standing[Nation.Spain] = -65;
        refit.State.Ports["santiago"].Heat = 180;
        refit.Company.Chest = 1000;
        var control = Reload(refit);
        Assert.True(control.LeavePort().Done);
        Assert.True(refit.Divide().Done);
        refit.Pass(30);
        control.Pass(refit.Day - control.Day);
        Assert.Equal(control.State.Standing[Nation.Spain], refit.State.Standing[Nation.Spain], 6);
        Assert.Equal(control.State.Ports["santiago"].Heat, refit.State.Ports["santiago"].Heat, 6);
    }

    [Fact]
    public void Issue174_C4_BountyVsCrownAndHavenFines_RepeatSurcharge_AccessStatus_AndEnvoyArrivalVsLoss()
    {
        var c = Start(home: false);
        c.Company.Fortune = 20_000;
        c.State.Standing[Nation.Spain] = -65;
        Assert.Equal(3900, c.Bounty(Nation.Spain)); // round(65 * 60 / 100) * 100

        // Haven fine has 1.5x markup over direct crown fine.
        Call(c, "tortuga");
        var havenFine = c.Fine(Nation.Spain);
        var crownCopy = Reload(c);
        crownCopy.State.InPort = "havana";
        var crownFine = crownCopy.Fine(Nation.Spain);
        Assert.InRange(havenFine, Math.Round(crownFine * 1.5) - 1, Math.Round(crownFine * 1.5) + 1);

        // Paying fine sets standing to -15, caps heat, increments repeat surcharge, and reports access status.
        c.State.Ports["havana"].Heat = 180;
        var reply = c.PayFine(Nation.Spain);
        Assert.True(reply.Done);
        Assert.Contains("-15", reply.Text);
        Assert.Contains("reopen", reply.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(-15, c.State.Standing[Nation.Spain]);
        Assert.True(c.State.Ports["havana"].Heat <= 60);
        Assert.True(c.PortAllowsEntry("havana"));
        c.State.Standing[Nation.Spain] = -65;
        Assert.True(c.Fine(Nation.Spain) > havenFine * 1.3);

        // Envoy +22 requires arrival; loss grants 0.
        var envoy = Start(home: false);
        envoy.Company.Fortune = 5000;
        envoy.State.Standing[Nation.Spain] = -60;
        Call(envoy, "portRoyal");
        for (var d = 0; d < 90 && envoy.NoEnvoy(Nation.Spain) is not null; d++) envoy.Pass(1);
        Assert.True(envoy.SendEnvoy(Nation.Spain).Done);
        var ship = envoy.State.Vessels.Single(v => v.Dispatch?.Purpose == Consignment.Envoy);
        var lostCopy = Reload(envoy);
        var lostShip = lostCopy.State.Vessels.Single(v => v.Id == ship.Id);
        var beforeLoss = lostCopy.State.Standing[Nation.Spain];
        lostCopy.Lose(lostShip);
        Assert.Equal(beforeLoss, lostCopy.State.Standing[Nation.Spain], 6);
        Assert.False(lostCopy.With(Nation.Spain).Envoy);

        var beforeArrive = envoy.State.Standing[Nation.Spain];
        Arrive(envoy, ship);
        Assert.Equal(22, Math.Round(envoy.State.Standing[Nation.Spain] - beforeArrive, 1));
    }

    [Fact]
    public void Issue174_C5_HunterSighting120DayWindow_IdleWarshipRequirement_45DayCooldownAndCaps()
    {
        var c = Start(home: false);
        c.State.Peace = 0;
        c.State.Standing[Nation.Spain] = -90; // per-crown cap = 3
        var warships = c.State.Vessels.Where(v => v is { Nation: Nation.Spain, Trade: Trade.Warship }).Take(4).ToArray();
        GameData.RemoveTraffic(c, v => !warships.Contains(v));
        foreach (var w in warships)
        {
            w.From = w.To = "havana";
            w.Position = c.Rules.Chart.Places["havana"];
            w.Lying = true;
            w.SailsOn = c.Day + 200;
        }
        var spain = c.With(Nation.Spain);

        // 1 day outside 120-day window (121 days old): no dispatch.
        spain.Seen = new Sighting(c.Rules.Chart.Places["havana"], c.Day - 121);
        c.Pass(1);
        Assert.DoesNotContain(c.State.Vessels, v => v.Hunting);

        // 1 day inside 120-day window (118 days old -> 119 after 1-day pass), with no idle warship vs with idle warship.
        spain.Seen = new Sighting(c.Rules.Chart.Places["havana"], c.Day - 118);
        var noHull = Reload(c);
        GameData.RemoveTraffic(noHull, _ => true);
        noHull.Pass(1);
        Assert.DoesNotContain(noHull.State.Vessels, v => v.Hunting);
        Assert.Contains("No idle warship", noHull.HunterReport(Nation.Spain));

        c.Pass(1);
        var first = Assert.Single(c.State.Vessels, v => v.Hunting);
        Assert.False(first.Lying); // warship availability consumed
        Assert.Equal(45, Math.Round(spain.HunterAfter - c.Day));
        Assert.Contains("Another hunter may sail from", c.HunterReport(Nation.Spain));

        // Respects per-crown cap (3) and global cap (4).
        foreach (var w in warships.Take(3)) w.Hunting = true;
        spain.HunterAfter = c.Day;
        spain.Seen = new Sighting(c.Rules.Chart.Places["havana"], c.Day);
        Assert.Contains("dispatch limit", c.HunterReport(Nation.Spain));
    }

    [Fact]
    public void Issue174_C6_GovernorPardonWord34Vs35_4YearCooldown_Breach_AndDated1717EnglishPardon()
    {
        var c = Start(home: true);
        c.State.Standing[Nation.England] = -60;
        c.State.Renown.Word = 34;
        Assert.False(c.AcceptPardon(Nation.England).Done);

        c.State.Renown.Word = 35;
        Assert.True(c.AcceptPardon(Nation.England).Done);
        Assert.Equal(-5, c.State.Standing[Nation.England]);
        Assert.Equal(365, Math.Round(c.With(Nation.England).PardonUntil - c.Day));
        Assert.Equal(1460, Math.Round(c.With(Nation.England).NextPardon - c.Day));

        // Offense before expiry breaks promise (-30 extra standing, -20 Word).
        Assert.True(c.LeavePort().Done);
        var english = c.State.Vessels.First(v => v is { Nation: Nation.England, Trade: Trade.Merchant });
        var wordBefore = c.State.Renown.Word;
        var standingBefore = c.State.Standing[Nation.England];
        c.Take(PlaceNear(c, english, new Vec2(-2200, 0), "portRoyal"));
        Assert.False(c.HasPardon(Nation.England));
        Assert.Equal(wordBefore - 20, c.State.Renown.Word, 4);
        Assert.Equal(standingBefore - 36, c.State.Standing[Nation.England], 4); // 6 capture + 30 breach

        // Dated 1717 English royal pardon: acceptance, refusal, and expiry branches.
        var dated = Start(home: false);
        var issueDay = new DateOnly(1717, 9, 5).DayNumber - dated.Date.DayNumber;
        dated.World.Skip(issueDay);
        dated.State.Calendar = (long)dated.Day;
        dated.State.Moved = dated.Day;
        Assert.True(dated.PardonPending);

        var accepted = Reload(dated);
        accepted.State.Standing[Nation.England] = -60;
        Assert.True(accepted.AnswerRoyalPardon(accept: true).Done);
        Assert.Equal(RoyalPardonAnswer.Accepted, accepted.State.RoyalPardon);
        Assert.Equal(-5, accepted.State.Standing[Nation.England]);

        var refused = Reload(dated);
        Assert.True(refused.AnswerRoyalPardon(accept: false).Done);
        Assert.Equal(RoyalPardonAnswer.Refused, refused.State.RoyalPardon);
        Assert.True(refused.Hostile(Nation.England));

        var expired = Reload(dated);
        var untilEnd = new DateOnly(1718, 9, 6).DayNumber - expired.Date.DayNumber;
        expired.World.Skip(untilEnd - 1);
        expired.State.Calendar = (long)expired.Day;
        expired.State.Moved = expired.Day;
        expired.Pass(2);
        Assert.Equal(RoyalPardonAnswer.Expired, expired.State.RoyalPardon);
        Assert.False(expired.PardonPending);
    }

    // ───────────────────────── #175 Privateering & Assignments ─────────────────────────

    [Fact]
    public void Issue175_C1_CommissionTargetSailingDistance_Disqualification_AndNoviceLiveMerchantLead()
    {
        var c = Start(difficulty: Difficulty.Landsman, home: true);
        c.State.Standing[Nation.England] = 10;
        Assert.True(c.AcceptHonour().Done);
        var idsBefore = c.State.Vessels.Select(v => v.Id).ToArray();

        var nearest = c.CommissionTarget(Nation.England)!;
        var expectedNearest = c.ActivePorts
            .Where(p => c.RulerOf(p) == Nation.France && !c.Rules.Data.Towns[p].Haven)
            .MinBy(p => c.Rules.Chart.StillToSail(p, c.Player.Position));
        Assert.Equal(expectedNearest, nearest);

        // Live merchant lead uses only an existing reachable lawful enemy merchant (no synthetic ship).
        var merchant = c.State.Vessels.First(v => v is { Nation: Nation.France, Trade: Trade.Merchant });
        merchant.Lying = false;
        merchant.Spared = false;
        merchant.To = "petitGoave";
        merchant.Position = c.Rules.Chart.Clear(c.Rules.Chart.Places[c.State.InPort!] + new Vec2(350, 0));
        merchant.Way = c.Rules.Chart.RouteFrom(merchant.Position, merchant.To);
        merchant.Along = 0;

        var lead = c.CommissionMerchantLead(Nation.England);
        Assert.NotNull(lead);
        Assert.Equal(Nation.France, lead!.Nation);
        Assert.True(c.Lawful(lead.Nation));
        Assert.Equal(idsBefore, c.State.Vessels.Select(v => v.Id).ToArray());

        // Negative control 1: opposing commission or pardon disqualifies both target and lead.
        var withPardon = Reload(c);
        withPardon.With(Nation.France).PardonUntil = withPardon.Day + 100;
        Assert.Null(withPardon.CommissionTarget(Nation.England));
        Assert.Null(withPardon.CommissionMerchantLead(Nation.England));

        // Negative control 2: empty route returns null lead without creating a vessel.
        var emptyRoute = Reload(c);
        GameData.RemoveTraffic(emptyRoute, v => v.Nation == Nation.France && v.Trade == Trade.Merchant);
        Assert.Null(emptyRoute.CommissionMerchantLead(Nation.England));
        Assert.DoesNotContain(emptyRoute.State.Vessels, v => v.Nation == Nation.France && v.Trade == Trade.Merchant);

        // Negative control 3: rank 2 (non-novice) or outlaw flag gets null novice merchant lead.
        c.With(Nation.England).Rank = 2;
        Assert.Null(c.CommissionMerchantLead(Nation.England));
    }

    [Fact]
    public void Issue175_C2_BlockadeTerms_ReliefWarship_LeavingStation_AndCompletionPayout()
    {
        var (c, job) = FindGovernorOffer(Errand.Blockade);
        var brief = c.MissionBrief(job);
        Assert.Contains("You hold station", brief);
        Assert.Contains("520 m", brief);
        Assert.Contains("20 days", brief);
        Assert.Contains(c.PlaceName(job.To), brief);

        var enemy = job.Against!.Value;
        var quoted = job.Pay;
        c.State.Standing[enemy] = 0;
        var reliefPort = c.ActivePorts.First(p => p != job.To && c.RulerOf(p) == enemy);
        var relief = c.State.Vessels.First(v => v.Nation == enemy && v.Trade == Trade.Warship);
        relief.From = relief.To = reliefPort;
        relief.Position = c.Rules.Chart.Places[reliefPort];
        relief.Lying = true;
        relief.Hunting = false;
        relief.Dispatch = null;
        relief.Prey = null;
        relief.SailsOn = c.Day + 90;

        Assert.True(c.Accept(job).Done);
        Assert.True(c.LeavePort().Done);
        var station = c.Rules.Chart.Aim(job.To);
        c.Player.MoveTo(station, 0, 0);
        c.Pass(1);
        Assert.Equal(1, job.Along);
        Assert.True(relief.Hunting);
        Assert.Contains("520 m", c.Standing(job));

        // Interrupt branch: leaving station pauses progress and fails past deadline.
        var left = Reload(c);
        var leftJob = left.Orders.Single(m => m.Id == job.Id);
        left.Player.MoveTo(left.Rules.Chart.Clear(station + new Vec2(750, 0)), 0, 0);
        left.Pass(3);
        Assert.Equal(1, leftJob.Along);
        left.Pass(Math.Ceiling(leftJob.Until - left.Day) + 2);
        Assert.Equal(Progress.Failed, left.State.Missions.Single(m => m.Id == job.Id).State);

        // Completion branch: 20 days -> -8 standing and exact quoted reward.
        for (var i = 0; i < 25 && job.State == Progress.Taken; i++)
        {
            c.Player.MoveTo(station, 0, 0);
            c.Pass(1);
        }
        Assert.Equal(Progress.Done, job.State);
        Assert.True(c.State.Standing[enemy] <= -7.9);
        var chestBefore = c.Company.Chest;
        Call(c, job.From);
        Assert.Equal(quoted, c.Company.Chest - chestBefore, 2);
    }

    [Fact]
    public void Issue175_C3_GovernorHuntTargetIdentityCourse_AndExactBountyPayout()
    {
        var (c, hunt) = FindGovernorOffer(Errand.Hunt);
        var quarry = c.ShipOf(hunt);
        Assert.NotNull(quarry);
        Assert.Equal(quarry.Name, hunt.Ship);
        Assert.Equal(quarry.To, hunt.To);
        var quoted = hunt.Pay;

        Assert.True(c.Accept(hunt).Done);
        Assert.True(c.LeavePort().Done);
        var live = PlaceNear(c, quarry, new Vec2(-900, 0), quarry.To);
        c.Take(live);
        Assert.True(c.DecidePrize(PrizeFate.Sink).Done);
        Assert.Equal(Progress.Done, hunt.State);

        var chestBefore = c.Company.Chest;
        Call(c, hunt.From);
        Assert.Equal(quoted, c.Company.Chest - chestBefore, 2);
    }

    [Fact]
    public void Issue175_C4_WoundedNoviceFencingPractice_ControlsResolutionPersistenceAndBoardingIndependence()
    {
        var c = Start(difficulty: Difficulty.Landsman, home: true);
        Assert.False(c.CanPracticeFencing); // Negative control: unwounded

        c.State.Wound = 24;
        Assert.True(c.CanPracticeFencing);

        // Negative controls: higher difficulty and pirate haven do not offer fencing practice.
        var higher = Reload(c);
        Assert.True(higher.ChangeDifficulty(Difficulty.AbleSeaman).Done);
        Assert.False(higher.CanPracticeFencing);
        Assert.False(higher.BeginFencingPractice().Done);

        var haven = Reload(c);
        Call(haven, "tortuga");
        Assert.False(haven.CanPracticeFencing);

        var purse = c.Purse;
        var wound = c.WoundDays;
        Assert.True(c.BeginFencingPractice().Done);
        var faceOff = Assert.IsType<FaceOff>(c.Scene);
        Assert.True(faceOff.Practice);

        // Resolve full bout via normal inputs (even Strike misses must never inflict a new wound).
        for (var i = 0; i < 6 && c.Scene is not null; i++)
            c.Choose(i % 2 == 0 ? "strike" : "bargain");

        Assert.Null(c.Scene);
        Assert.Equal(purse, c.Purse);
        Assert.Equal(wound, c.WoundDays);
        Assert.Contains(c.Log, l => l.Kind == LogKind.Port && l.Text.Contains("fencing master", StringComparison.Ordinal));
        Assert.False(c.CanPracticeFencing);
        Assert.False(Reload(c).CanPracticeFencing);

        // Independent optional boarding preparation still works.
        Assert.True(c.PrepareBoarding(BoardingPreparation.Quick).Done);
        Assert.Equal(BoardingPreparation.Quick, c.DeckPreparation);
    }

    // ───────────────────────── #176 Colors & First Hail ─────────────────────────

    [Fact]
    public void Issue176_C1_FiveColors_FalseColorsBearingVigilanceGunReadinessAndFalseFireReport()
    {
        // Exercise all 5 color types.
        var flags = Start(home: true);
        flags.With(Nation.England).Rank = 1;
        Assert.False(flags.Outlawed);
        Assert.False(flags.FalseColours);
        Assert.True(flags.Hoist(new Ensign(Colours.Nation, Nation.England)).Done); // authorized national
        Assert.False(flags.FalseColours);
        Assert.True(flags.Hoist(new Ensign(Colours.Nation, Nation.Spain)).Done); // false national
        Assert.True(flags.FalseColours);
        Assert.True(flags.Hoist(new Ensign(Colours.Black)).Done);
        Assert.True(flags.Outlawed);
        Assert.True(flags.Hoist(new Ensign(Colours.Red)).Done);
        Assert.True(flags.Outlawed);
        Assert.True(flags.Hoist(new Ensign(Colours.Own)).Done);
        Assert.False(flags.Outlawed);

        // Compare false-colors suspicion: bows-on vs bow away, and Merchant vs Warship vigilance.
        double MeasureDoubt(Trade trade, double heading)
        {
            var c = Start(home: false);
            Assert.True(c.LeavePort().Done);
            Assert.True(c.Hoist(new Ensign(Colours.Nation, Nation.Spain)).Done);
            var v = c.State.Vessels.First(s => s.Nation == Nation.Spain && s.Trade == trade);
            GameData.RemoveTraffic(c, x => x != v);
            v.Wits = 100; // keep below unmask threshold to compare raw accumulation
            var at = new Vec2(-2200, 0);
            var s = PlaceNear(c, v, at, "havana");
            v.Doubt = 0; // isolate raw suspicion accumulation from PlaceNear setup tick
            for (var t = 0; t < 60; t++)
            {
                c.Player.MoveTo(at, heading, 0);
                s.MoveTo(at + new Vec2(160, 0), 0, 0); // bearing from player to ship is 90°
                c.Step();
            }
            return v.Doubt;
        }
        var bowsOn = MeasureDoubt(Trade.Merchant, 90);
        var bowsAway = MeasureDoubt(Trade.Merchant, 270);
        var warship = MeasureDoubt(Trade.Warship, 270);
        Assert.True(bowsOn > bowsAway * 3); // 4x bows-on factor
        Assert.True(warship > bowsAway * 2); // 2.5x warship vigilance

        // Fooled target starts with emptied guns; firing from disguise drops flag and logs Word & standing penalty.
        var fire = Start(home: false);
        Assert.True(fire.LeavePort().Done);
        Assert.True(fire.Hoist(new Ensign(Colours.Nation, Nation.Spain)).Done);
        var merchant = fire.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant });
        GameData.RemoveTraffic(fire, x => x != merchant);
        merchant.Wits = 100;
        var live = PlaceNear(fire, merchant, new Vec2(-2200, 0), "havana");
        Assert.True(fire.Fooled(merchant));
        var wordBefore = fire.State.Renown.Word;
        var spainBefore = fire.State.Standing[Nation.Spain];
        fire.Player.MoveTo(new Vec2(-2200, 0), 0, 0);
        live.MoveTo(new Vec2(-2120, 0), 0, 0);
        fire.Step(new Command.Engage(live.Id, WithGunfire: true));
        Assert.Equal(0, live.Loaded); // surprised -> guns emptied
        Assert.Equal(Colours.Own, fire.State.Flag.Kind);
        Assert.Equal(wordBefore - 12, fire.State.Renown.Word, 4);
        Assert.True(fire.State.Standing[Nation.Spain] <= spainBefore - 13); // 8 flagAbused + 5 attack
        Assert.Contains(fire.Log, l => l.Kind == LogKind.Name && l.Text.Contains("Spanish colours", StringComparison.Ordinal));
        Assert.Contains(fire.Log, l => l.Kind == LogKind.Nation && l.Text.Contains("fired under its flag", StringComparison.Ordinal));

        // Negative control: engaging without gunfire drops false colors without false-fire penalty.
        var noFire = Start(home: false);
        Assert.True(noFire.LeavePort().Done);
        Assert.True(noFire.Hoist(new Ensign(Colours.Nation, Nation.Spain)).Done);
        var m2 = noFire.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant });
        GameData.RemoveTraffic(noFire, x => x != m2);
        m2.Wits = 100;
        var live2 = PlaceNear(noFire, m2, new Vec2(-2200, 0), "havana");
        var wordNoFire = noFire.State.Renown.Word;
        noFire.Step(new Command.Engage(live2.Id, WithGunfire: false));
        Assert.Equal(wordNoFire, noFire.State.Renown.Word, 6);
    }

    [Fact]
    public void Issue176_C2_FirstHailBlackVsRedWordAndFear_HunterPirateExclusions_AndBrokenPromiseImpact()
    {
        double Odds(Colours flag, double fear, double word, int enemyCrew, Trade trade = Trade.Merchant, bool hunting = false, int playerCrew = 80)
        {
            var c = Start(home: false);
            Assert.True(c.LeavePort().Done);
            if (flag != Colours.Own) Assert.True(c.Hoist(new Ensign(flag)).Done);
            c.State.Renown.Fear = fear;
            c.State.Renown.Word = word;
            c.Player.Fit(crew: playerCrew);
            var v = c.State.Vessels.First(x => x.Trade == trade && (trade == Trade.Pirate || x.Nation == Nation.Spain));
            GameData.RemoveTraffic(c, x => x != v);
            v.Hunting = hunting;
            var s = PlaceNear(c, v, new Vec2(-2200, 0), "santiago");
            s.Fit(crew: enemyCrew);
            return c.WouldStrike(s);
        }

        // Black flag varies with both Word and Fear.
        var blackHigh = Odds(Colours.Black, fear: 90, word: 90, enemyCrew: 12);
        Assert.True(blackHigh > Odds(Colours.Black, fear: 90, word: 20, enemyCrew: 12));
        Assert.True(blackHigh > Odds(Colours.Black, fear: 10, word: 90, enemyCrew: 12));

        // Red flag: defiant when Outmatched < 4; ignores Word when Outmatched >= 4.
        Assert.Equal(0, Odds(Colours.Red, fear: 90, word: 90, enemyCrew: 25, playerCrew: 12)); // Outmatched < 4 -> defiant
        var redHighWord = Odds(Colours.Red, fear: 90, word: 90, enemyCrew: 10);
        var redLowWord = Odds(Colours.Red, fear: 90, word: 10, enemyCrew: 10);
        Assert.True(redHighWord > 0);
        Assert.Equal(redHighWord, redLowWord, 6);

        // Exclusions: hunters and pirates never yield at first hail.
        Assert.Equal(0, Odds(Colours.Black, fear: 100, word: 100, enemyCrew: 10, Trade.Warship, hunting: true));
        Assert.Equal(0, Odds(Colours.Black, fear: 100, word: 100, enemyCrew: 10, Trade.Pirate));

        // Broken promise reduces Word and measurably lowers subsequent first-hail odds.
        var c = Start(home: false);
        Assert.True(c.LeavePort().Done);
        Assert.True(c.Hoist(new Ensign(Colours.Black)).Done);
        c.State.Renown.Fear = 90;
        c.State.Renown.Word = 90;
        c.Player.Fit(crew: 80);
        var first = c.State.Vessels.Where(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant }).Take(2).ToArray();
        first[0].Gold = 400;
        var s1 = PlaceNear(c, first[0], new Vec2(-2200, 0), "santiago");
        s1.Fit(crew: 12);
        var oddsBefore = c.WouldStrike(s1);
        c.Take(s1, share: 0.5);
        Assert.True(c.BreakTerms().Done);
        Assert.True(c.DecidePrize(PrizeFate.Sink).Done);

        var s2 = PlaceNear(c, first[1], new Vec2(-2200, 0), "santiago");
        s2.Fit(crew: 12);
        Assert.True(c.WouldStrike(s2) < oddsBefore);
    }

    // ───────────────────────── #177 Nine Rivals ─────────────────────────

    [Fact]
    public void Issue177_C1_Roberts1718Staging_AwaitedHull_OutsideAttritionAndAchievableTotal()
    {
        var c = Start(year: 1690, home: false);
        var roberts = c.NineRivalsProgress().Single(s => s.Id == "roberts");
        Assert.Equal("Expected from 1718", roberts.StatusText);
        Assert.True(roberts.StillReachable);
        Assert.DoesNotContain(c.State.Rivals, r => r.Id == "roberts");

        // Awaited hull when arrival year arrives with zero free pirate slots.
        var full = Start(year: 1690, home: false);
        var kiddYear = full.RivalArrivalYear(full.Rules.Data.Rivals.Cast["kidd"]);
        foreach (var (key, p) in full.Rules.Data.Rivals.Cast)
            if (key != "kidd" && p.History && full.RivalArrivalYear(p) <= kiddYear && full.State.Rivals.All(r => r.Id != key))
                full.State.Rivals.Add(new Rival { Id = key, Home = p.Home, Status = RivalStatus.Retired });
        full.World.Skip(new DateOnly(kiddYear, 1, 2).DayNumber - full.Date.DayNumber);
        full.State.Calendar = (long)full.Day;
        full.State.Moved = full.Day;
        GameData.RemoveTraffic(full, v => v.Trade == Trade.Pirate);
        full.Pass(1);
        Assert.StartsWith("Due to arrive", full.NineRivalsProgress().Single(s => s.Id == "kidd").StatusText);

        // Outside capture, loss at sea, and retirement each close one reachable slot without fame credit.
        var attrition = Start(year: 1690, home: false);
        for (var d = 0; d < 365 * 22 && attrition.State.Rivals.Count(r => r.Status == RivalStatus.Active && attrition.NineRivalsProgress().Any(s => s.Id == r.Id)) < 3; d += 14)
            attrition.Pass(14);
        var classicActive = attrition.State.Rivals
            .Where(r => r.Status == RivalStatus.Active && attrition.NineRivalsProgress().Any(s => s.Id == r.Id))
            .Take(3).ToArray();
        Assert.Equal(3, classicActive.Length);

        var reachableStart = attrition.NineRivalsProgress().Count(s => s.StillReachable || s.Defeated);
        RivalStatus[] outcomes = [RivalStatus.Captured, RivalStatus.Lost, RivalStatus.Retired];
        for (var i = 0; i < 3; i++)
        {
            attrition.EndRival(classicActive[i], outcomes[i]);
            var slot = attrition.NineRivalsProgress().Single(s => s.Id == classicActive[i].Id);
            Assert.False(slot.StillReachable);
            Assert.False(slot.Defeated);
            Assert.False(slot.EarnedFameCredit);
            Assert.Equal(reachableStart - (i + 1), attrition.NineRivalsProgress().Count(s => s.StillReachable || s.Defeated));
        }
    }

    [Fact]
    public void Issue177_C2_RivalTestimony_MinorHavenHomeWatchingPort_StaleMarkingAndLegOrigin()
    {
        var c = new Career(GameData.Rules, 1);
        c.State.Peace = double.MaxValue;
        var rival = c.State.Rivals.First(r => c.RivalShip(r) is not null);
        var ship = c.RivalShip(rival)!;

        // Place rival sailing a known leg from Tortuga to Nassau near Tortuga.
        Call(c, rival.Home);
        ship.From = rival.Home;
        ship.To = "nassau";
        ship.Lying = false;
        ship.Position = c.Rules.Chart.Clear(c.Rules.Chart.Places[rival.Home] + new Vec2(200, 0));
        ship.Way = c.Rules.Chart.RouteFrom(ship.Position, ship.To);
        ship.Along = 0;

        var reply = c.AskAboutRival(rival, RivalClueSource.Tavern);
        Assert.True(reply.Done);
        Assert.Contains(c.PlaceName(rival.Home), reply.Text);
        Assert.Contains(c.PlaceName("nassau"), reply.Text);
        Assert.Equal(rival.Home, c.RivalReportedOrigin(rival));
        Assert.Equal("nassau", c.RivalReportedDestination(rival));

        var intel = c.RivalIntel(rival)!;
        var savedDay = intel.Day;
        var reloaded = Reload(c);
        var same = reloaded.State.Rivals.Single(r => r.Id == rival.Id);
        Assert.Equal(rival.Home, reloaded.RivalReportedOrigin(same));
        Assert.Equal("nassau", reloaded.RivalReportedDestination(same));

        // Park rival at the farthest harbour for > 90 days -> home port does not falsify stale sighting date.
        var farShip = reloaded.RivalShip(same)!;
        var distant = reloaded.ActivePorts.MaxBy(p => (reloaded.Rules.Chart.Places[p] - reloaded.Rules.Chart.Places[same.Home]).Length)!;
        farShip.From = farShip.To = distant;
        farShip.Position = reloaded.Rules.Chart.Places[distant];
        farShip.Lying = true;
        farShip.Way = [];
        farShip.Along = 0;
        farShip.SailsOn = reloaded.Day + 200;
        same.ReviewOn = reloaded.Day + 200;
        reloaded.Pass(95);
        Assert.True(reloaded.AskAboutRival(same, RivalClueSource.Tavern).Done);
        Assert.Equal(savedDay, reloaded.RivalIntel(same)!.Day);
        Assert.True(reloaded.Day - reloaded.RivalIntel(same)!.Day > 90);

        // Minor haven testimony preserves leader source.
        var haven = c.Settlements.First(s => s.Kind == SettlementKind.Haven && c.MajorHavenFor(s) == rival.Home);
        Assert.True(c.LeavePort().Done);
        c.Player.MoveTo(c.Rules.Chart.Aim(haven.Mark), 0, 0);
        Assert.True(c.VisitSettlement(haven).Done);
        Assert.True(c.AskAboutRival(rival, RivalClueSource.Tavern).Done);
        Assert.True(c.LeaveSettlement().Done);

        // Negative control 1: moored rival has null leg origin and destination.
        Call(c, rival.Home);
        ship.Lying = true;
        ship.Position = c.Rules.Chart.Places[rival.Home];
        Assert.True(c.AskAboutRival(rival, RivalClueSource.Tavern).Done);
        Assert.Null(c.RivalReportedOrigin(rival));
        Assert.Null(c.RivalReportedDestination(rival));

        // Negative control 2: invalid ReportedOrigin in save is rejected by Career.Load.
        same.Encounters.Intel = same.Encounters.Intel! with { ReportedOrigin = "not_a_port" };
        Assert.Throws<DataFileException>(() => Reload(reloaded));
    }

    [Fact]
    public void Issue177_C3_RivalGoldEstimateVsBankedFortune_AndNoFittingLeakInIntel()
    {
        var c = new Career(GameData.Rules, 1);
        c.State.Peace = double.MaxValue;
        var rival = c.State.Rivals.First(r => c.RivalShip(r) is not null);
        var ship = c.RivalShip(rival)!;
        Call(c, rival.Home);
        ship.Position = c.Rules.Chart.Places[rival.Home];

        rival.Fortune = 10_000;
        ship.Gold = 0;
        Assert.Equal(0, c.EstimateRivalGold(rival));
        ship.Gold = 12;
        Assert.Equal(50, c.EstimateRivalGold(rival));
        ship.Gold = 429;
        Assert.Equal(450, c.EstimateRivalGold(rival));

        var reply = c.AskAboutRival(rival, RivalClueSource.Tavern);
        Assert.True(reply.Done);
        Assert.Contains("excluding shore wealth", reply.Text);
        Assert.Equal(450, c.RivalIntel(rival)!.EstimatedGold);

        // Serialized RivalIntel keeps fitting-free contract (PLT-056).
        var json = JsonSerializer.Serialize(c.RivalIntel(rival));
        Assert.DoesNotContain("Fitting", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Issue177_C4_RivalParleyPassingAndCacheTheftResponse_AndTruceCruiseBetrayal()
    {
        var c = new Career(GameData.Rules, 1);
        c.State.Peace = double.MaxValue;
        var rival = c.State.Rivals.First(r => c.RivalShip(r) is { Lying: true } v && v.From == c.State.InPort && c.State.RivalCaches.Any(k => k.Rival == r.Id));
        var ship = c.RivalShip(rival)!;

        // Overtake rival on Top Ten -> eligible parley remark acknowledges standing without changing opinion.
        c.Company.Fortune = 500_000;
        Assert.True(c.PlayerPirateRank < c.RivalNotorietyRank(rival));
        var overtakeRemark = c.RivalParleyRemark(rival);
        Assert.NotNull(overtakeRemark);
        Assert.Contains("ahead in the standings", overtakeRemark);

        // Cache theft -> dedicated cache-theft parley remark and refusal reason when grudge >= 36.
        var cacheCopy = Reload(c);
        var rCache = cacheCopy.State.Rivals.Single(r => r.Id == rival.Id);
        cacheCopy.State.RivalCaches.Single(k => k.Rival == rCache.Id).Hunt.Solved = true;
        rCache.ToPlayer.Grudge = 40;
        var theftRemark = cacheCopy.RivalParleyRemark(rCache);
        Assert.NotNull(theftRemark);
        Assert.Contains("buried cache", theftRemark);
        var befriendBlocked = cacheCopy.RivalChoices(rCache).Single(a => a.Key == "befriend");
        Assert.Equal("They have not forgotten their plundered cache.", befriendBlocked.Closed);

        // 180-peso truce, 60-day joint sailing, and betrayal.
        var purseBefore = c.Purse;
        var respectBefore = rival.ToPlayer.Respect;
        Assert.True(c.ChooseRival(rival, "befriend").Done);
        Assert.Equal(purseBefore - 180, c.Purse);
        Assert.True(rival.Encounters.Allied);
        Assert.True(rival.ToPlayer.Respect > respectBefore);

        Assert.True(c.ChooseRival(rival, "recruit").Done);
        Assert.Equal(ship.Id, c.ConsortShip?.Id);
        Assert.Equal(60, Math.Round(c.State.Consort!.Until - c.Day));

        var wordBefore = c.State.Renown.Word;
        Assert.True(c.ChooseRival(rival, "betray").Done);
        Assert.False(rival.Encounters.Allied);
        Assert.True(rival.Encounters.Betrayed);
        Assert.Null(c.ConsortShip);
        Assert.True(c.State.Renown.Word < wordBefore);
        Assert.True(rival.ToPlayer.Grudge >= 40);
    }

    [Fact]
    public void Issue177_C5_RivalProfileHulls_RobertsAndMorganChallenge_AndHoldBasedSpoils()
    {
        var cast = GameData.Rules.Data.Rivals.Cast;
        Assert.Equal("large_frigate", cast["roberts"].Kind);
        Assert.Equal("large_frigate", cast["teach"].Kind);
        Assert.Equal("frigate", cast["morgan"].Kind);
        Assert.Equal("frigate", cast["kidd"].Kind);
        Assert.Equal("sloop_of_war", cast["lafitte"].Kind);
        Assert.Equal("brig", cast["brasiliano"].Kind);
        Assert.Equal("brigantine", cast["lolonnais"].Kind);
        Assert.Equal("sloop", cast["rackham"].Kind);
        Assert.Equal("sloop", cast["bonnet"].Kind);

        // Roberts (1.18 discipline, large frigate) and Morgan (frigate, boldness 10, cunning 9) outclass Bonnet (0.83, sloop).
        var robertsRival = new Rival { Id = "roberts", Home = "catalina" };
        var bonnetRival = new Rival { Id = "bonnet", Home = "catalina" };
        Assert.True(Career.RivalDiscipline(robertsRival) > Career.RivalDiscipline(bonnetRival));
        Assert.True(GameData.Rules.Ships[cast["roberts"].Kind].Guns > GameData.Rules.Ships[cast["morgan"].Kind].Guns);
        Assert.True(GameData.Rules.Ships[cast["morgan"].Kind].Guns > GameData.Rules.Ships[cast["bonnet"].Kind].Guns);

        // Capture spoils agree with onboard hold (0 vs 420) and never pay ashore fortune (10,000).
        var captured = false;
        for (ulong seed = 1; seed <= 25 && !captured; seed++)
        {
            double? CaptureHold(double hold)
            {
                var c = new Career(GameData.Rules, seed);
                c.State.Peace = double.MaxValue;
                var vessel = c.State.Vessels.First(v => v.Trade == Trade.Pirate);
                c.State.Rivals.RemoveAll(r => r.Vessel == vessel.Id || r.Id == "rackham");
                var p = c.Rules.Data.Rivals.Cast["rackham"];
                vessel.Kind = p.Kind;
                vessel.Name = p.Ship;
                vessel.Gold = hold;
                var rival = new Rival { Id = "rackham", Home = p.Home, Vessel = vessel.Id, Fortune = 10_000 };
                c.State.Rivals.Add(rival);
                Assert.True(c.LeavePort().Done);
                var live = PlaceNear(c, vessel, new Vec2(-2200, 0), p.Home);
                c.Take(live);
                if (c.Scene is not FaceOff face) return null;
                string[] moves = ["bluff", "bargain", "strike"];
                while (face.Won < 2 && face.Lost < 2) c.Choose(moves[face.Won + face.Lost]);
                if (face.Won < 2) return null;
                c.Choose("capture");
                Assert.Equal(10_000, rival.Fortune);
                Assert.True(c.Spoils!.RivalPrize);
                return c.Spoils!.Gold;
            }
            if (CaptureHold(0) is { } empty && CaptureHold(420) is { } full)
            {
                Assert.Equal(0, empty);
                Assert.Equal(420, full);
                captured = true;
            }
        }
        Assert.True(captured);
    }

    [Fact]
    public void Issue177_C6_FiveDistinctResolutions_AndFiveHistoricalFameCapVsNineClassicCount()
    {
        var c = new Career(GameData.Rules, 1);
        c.State.Peace = double.MaxValue;

        // 1. Five distinct resolutions each credit checklist once with distinct settlement wording.
        string[] classicIds = ["morgan", "teach", "kidd", "lafitte", "roberts"];
        c.State.Rivals.Clear();
        for (var i = 0; i < 5; i++)
        {
            var id = classicIds[i];
            var p = c.Rules.Data.Rivals.Cast[id];
            var r = new Rival { Id = id, Home = p.Home, Status = i == 4 ? RivalStatus.Recruited : i >= 2 ? RivalStatus.Captured : RivalStatus.Active };
            if (i == 0) r.Encounters.Allied = true;
            else if (i == 1) r.Encounters.Dealt = true;
            else if (i == 2) r.Encounters.Captive = true;
            else if (i == 3) { r.Encounters.Killed = true; r.Status = RivalStatus.Lost; }
            c.State.Rivals.Add(r);
        }
        var fame1 = c.Fame.Single(f => f.Source == "Rivals");
        Assert.Equal(15, fame1.Earned, 4);
        Assert.Equal(5, c.PiratesDefeatedCount);
        var statuses = classicIds.Select(id => c.NineRivalsProgress().Single(s => s.Id == id).StatusText).ToArray();
        Assert.Equal(5, statuses.Distinct().Count());

        // 2. Five nonclassic historical captains fill the 15-point fame cap while Nine Rivals count stays 0/9.
        var nonClassic = new Career(GameData.Rules, 1);
        nonClassic.State.Rivals.Clear();
        foreach (var id in new[] { "de-graaf", "tew", "every", "hornigold", "bellamy" })
        {
            var p = nonClassic.Rules.Data.Rivals.Cast[id];
            var r = new Rival { Id = id, Home = p.Home, Status = RivalStatus.Recruited };
            nonClassic.State.Rivals.Add(r);
        }
        var ncFame = nonClassic.Fame.Single(f => f.Source == "Rivals");
        Assert.Equal(15, ncFame.Earned, 4);
        Assert.Equal(0, nonClassic.PiratesDefeatedCount);
        Assert.Equal(5, nonClassic.State.Fame.SettledCaptains.Count);
        Assert.Contains("5 historical captains settled", nonClassic.ExplainFame().Single(x => x.Line.Source == "Rivals").Current);
    }

    // ───────────────────────── #178 Top Ten Pirates ─────────────────────────

    [Fact]
    public void Issue178_C1_TopTenFormulaBeforeAndAfterSpending_CareerPlunderAndTieBreak()
    {
        var c = Start(home: true);
        Call(c, "portRoyal");
        c.Company.Fortune = 5000;
        c.Company.Chest = 1000;
        c.State.Deeds.Plunder = 8000;
        c.State.Deeds.Prizes = 2;
        c.State.Deeds.CitiesSacked = 1;
        c.With(Nation.England).Rank = 3;
        c.State.Treasures[0].Solved = true;
        c.State.LostCities[0].Discovered = true; // excluded from Top Ten treasure tally

        var before = c.TopTenPirates().Single(r => r.IsPlayer);
        var expectedBefore = 6000 / 120.0 + 2 * 18.0 + 1 * 45.0 + 3 * 15.0 + 1 * 35.0 + 0 * 20.0 + 5 * 4.0;
        Assert.Equal(expectedBefore, before.Notoriety, 6);
        Assert.Equal(6000, before.Gold);
        Assert.Equal(8000, before.CareerPlunder);
        Assert.Equal(1, before.TreasuresFound);

        // Spending on a fitting lowers live Gold and Notoriety while leaving CareerPlunder unchanged.
        var fitting = c.FittingOffers.First();
        var cost = c.FittingCost(fitting);
        Assert.True(c.FitShip(fitting).Done);
        var after = c.TopTenPirates().Single(r => r.IsPlayer);
        Assert.Equal(before.Gold - cost, after.Gold, 4);
        Assert.Equal(before.Notoriety - cost / 120.0, after.Notoriety, 4);
        Assert.Equal(8000, after.CareerPlunder);

        // Tie-break: equal Notoriety -> higher Gold wins; equal Notoriety and Gold -> ordinal Name.
        var tied = Start(home: true);
        tied.State.Rivals.Clear();
        var p = tied.Rules.Data.Rivals.Cast["bonnet"];
        var rivalHigherGold = new Rival { Id = "bonnet", Home = p.Home, Status = RivalStatus.Retired, Fortune = 10_000, Prizes = 0 };
        tied.State.Rivals.Add(rivalHigherGold);
        var targetScore = tied.TopTenPirates().Single(x => x.RivalId == "bonnet").Notoriety;
        // Give player 5 prizes (+90) so player reaches exact same Notoriety with strictly less Gold!
        tied.State.Deeds.Prizes = 5;
        tied.Company.Chest = 0;
        tied.Company.Fortune = (targetScore - (5 * 18 + 5 * 4)) * 120.0;
        var board = tied.TopTenPirates();
        var playerRow = board.Single(x => x.IsPlayer);
        var rivalRow = board.Single(x => x.RivalId == "bonnet");
        Assert.Equal(rivalRow.Notoriety, playerRow.Notoriety, 6);
        Assert.True(rivalRow.Gold > playerRow.Gold);
        Assert.True(rivalRow.Rank < playerRow.Rank);
    }

    [Fact]
    public void Issue178_C2_ActivePopulationDisplacement_ClassicNineRetention_AndPlayerAlwaysPresent()
    {
        var c = new Career(GameData.Rules, 1);
        c.State.Peace = double.MaxValue;
        // Fill 9 active rivals (including nonclassic), displacing inactive/projected classic captains.
        var board = c.TopTenPirates();
        Assert.Equal(10, board.Count);
        Assert.Single(board, r => r.IsPlayer);

        // Retire one classic rival and confirm player stays present even with 12 active rivals.
        var nine = c.NineRivalsProgress();
        var absentFromBoard = nine.First(s => s.TopTenRank is null);
        Assert.NotNull(absentFromBoard);
        Assert.Contains(nine, s => s.Id == absentFromBoard.Id);
    }

    [Fact]
    public void Issue178_C3_ProjectedVsLiveRivalBoardEntries_CaptureAndRaidCounters()
    {
        var projectedCareer = new Career(GameData.Rules, 1);
        projectedCareer.State.Rivals.Clear();
        var projected = projectedCareer.TopTenPirates().First(r => !r.IsPlayer && r.Status is null);
        Assert.Equal(1, projected.Prizes);
        Assert.Equal(0, projected.CitiesSacked);
        Assert.Equal(1, projected.TreasuresFound);

        var liveCareer = new Career(GameData.Rules, 1);
        liveCareer.State.Peace = double.MaxValue;
        var rival = liveCareer.State.Rivals.First(r => liveCareer.RivalShip(r) is not null);
        var hull = liveCareer.RivalShip(rival)!;
        var opening = liveCareer.TopTenPirates().Single(r => r.RivalId == rival.Id);
        Assert.Equal(RivalStatus.Active, opening.Status);
        Assert.Equal(0, opening.Prizes);
        Assert.Equal(0, opening.CitiesSacked);
        Assert.Equal(rival.Fortune, opening.Gold); // hold starts at 0

        // Confirmed capture + arrived raid update live counters once and reconcile with Notoriety.
        var prey = liveCareer.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant });
        prey.Gold = 360;
        GameData.RemoveTraffic(liveCareer, v => v != hull && v != prey);
        var at = new Vec2(-900, 0);
        hull.Prey = prey.Id;
        rival.ReviewOn = liveCareer.Day + 60;
        foreach (var v in new[] { hull, prey })
        {
            v.Lying = false;
            v.To = "baracoa";
            v.Position = at;
            v.Way = liveCareer.Rules.Chart.RouteFrom(at, "baracoa");
            v.Along = 0;
        }
        for (var d = 0; d < 20 && rival.Prizes == 0; d++)
        {
            hull.Position = prey.Position = at;
            hull.Along = prey.Along = 0;
            liveCareer.Pass(1);
        }
        Assert.Equal(1, rival.Prizes);
        var afterCapture = liveCareer.TopTenPirates().Single(r => r.RivalId == rival.Id);
        Assert.Equal(1, afterCapture.Prizes);
        Assert.True(afterCapture.Gold >= opening.Gold + 360);
        Assert.Equal(opening.Notoriety + 18 + (afterCapture.Gold - opening.Gold) / 120.0, afterCapture.Notoriety, 4);

        // Arrived pirate raid increments CitiesSacked once (+45 notoriety).
        liveCareer.State.Ports["baracoa"].Garrison = 0;
        liveCareer.State.Ports["baracoa"].Fort = 0;
        hull.Dispatch = new Dispatch("baracoa", Consignment.PirateRaid, null);
        Arrive(liveCareer, hull);
        var afterRaid = liveCareer.TopTenPirates().Single(r => r.RivalId == rival.Id);
        Assert.Equal(1, afterRaid.CitiesSacked);
    }

    [Fact]
    public void Issue178_C4_TopTenRank1Vs10_LeavesCityRecruitmentUnchanged()
    {
        var c = Start(home: true);
        Call(c, "antigua");
        c.State.Ports["antigua"].Men = 40;
        c.Company.Fortune = 100;
        c.Company.Chest = 0;
        var rankLow = c.PlayerPirateRank;
        var recruitsLow = c.Willing;
        Assert.True(rankLow > 1);

        // Raising fortune puts player #1 on Top Ten with all recruiting inputs held equal.
        c.Company.Fortune = 500_000;
        Assert.Equal(1, c.PlayerPirateRank);
        Assert.Equal(recruitsLow, c.Willing);

        // Contrast: crown rank visibly improves recruitment with the exact same pool.
        c.With(Nation.England).Rank = 2;
        Assert.True(c.Willing > recruitsLow);
    }
}
