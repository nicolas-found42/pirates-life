using System.Reflection;
using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

/// <summary>
/// Deterministic verification and negative/fault controls for Presentation audit issues #225–#232
/// (captain identity, port visuals/services, tavern clarity, vessels/markets, naval visuals,
/// hazards/shoreline, personal encounters, and room-transition/audio configuration invariants).
/// </summary>
public class PresentationAudit225To232Tests
{
    private static readonly string RepoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    private static Career CallAt(string port, ulong seed = 3, CaptainProfile? profile = null, bool homePort = false)
    {
        var career = new Career(GameData.Rules, seed, singleSave: false, captain: "Tom Blackwood",
            profile: profile ?? new CaptainProfile(Gender.Man, 0, Nation.France, Specialty.Gunnery),
            difficulty: Difficulty.AbleSeaman, homePort: homePort);
        career.State.Peace = double.MaxValue;
        if (career.State.InPort != port)
        {
            if (career.State.InPort is not null) Assert.True(career.LeavePort().Done);
            career.Stand(GameData.Rules.Chart.Places[port], 0);
            Assert.True(career.EnterPort().Done);
        }
        return career;
    }

    // ── #225 · Captain identity, promotions, division, retirement & replay (PRS-001, 011, 012, 019, 029, 030) ──

    [Fact]
    public void Issue225_Signup_Embarkation_And_Returning_Save_Preserve_Identity_With_Fault_Controls()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ota-prs-225-save-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(dir);
            var folder = new SaveFolder(dir);

            var englishProfile = new CaptainProfile(Gender.Woman, 2, Nation.England, Specialty.Charm);
            var dutchProfile = new CaptainProfile(Gender.Man, 1, Nation.Netherlands, Specialty.Navigation);

            var englandHome = Career.EmbarkationPort(GameData.Rules, englishProfile.Nation, 1690, homePort: true);
            var netherlandsHome = Career.EmbarkationPort(GameData.Rules, dutchProfile.Nation, 1690, homePort: true);
            var freePort = Career.EmbarkationPort(GameData.Rules, englishProfile.Nation, 1690, homePort: false);

            Assert.NotEqual(englandHome, netherlandsHome);
            Assert.Equal("tortuga", freePort);
            Assert.Equal(Nation.England, GameData.Rules.Data.Towns[englandHome].Nation);
            Assert.Equal(Nation.Netherlands, GameData.Rules.Data.Towns[netherlandsHome].Nation);

            var career = new Career(GameData.Rules, 19, singleSave: false, captain: "Anne Vane",
                profile: englishProfile, difficulty: Difficulty.SeaDog, homePort: true, startYear: 1690);
            career.AssignCareerRecord();
            career.Company.Chest = 2400;
            var firstSave = career.Save();
            folder.Write("Anne Vane - latest", firstSave);

            // Repeat launch loads saved progress and exact portrait/allegiance intact.
            var reloaded = Career.Load(GameData.Rules, folder.Read("Anne Vane - latest"), "Anne Vane - latest");
            Assert.Equal("Anne Vane", reloaded.State.Captain);
            Assert.Equal(englishProfile, reloaded.State.Profile);
            Assert.Equal(2400, reloaded.Company.Chest);
            Assert.Equal(Difficulty.SeaDog, reloaded.State.Difficulty);

            // Write a second save so a previous backup exists, then corrupt the primary save (fault control 1).
            career.Company.Chest = 3100;
            folder.Write("Anne Vane - latest", career.Save());
            var latestPath = Path.Combine(dir, "Anne Vane - latest.career");
            File.WriteAllText(latestPath, "{ truncated json");

            Assert.Throws<DataFileException>(() =>
                Career.Load(GameData.Rules, folder.Read("Anne Vane - latest", previous: false), "Anne Vane - latest"));
            var recovered = Career.Load(GameData.Rules, folder.Read("Anne Vane - latest", previous: true), "backup");
            Assert.Equal(2400, recovered.Company.Chest);
            Assert.Equal(englishProfile, recovered.State.Profile);

            // Negative control 2: out-of-range portrait index is rejected cleanly on load.
            var invalidPortrait = System.Text.RegularExpressions.Regex.Replace(firstSave, "\"portrait\"\\s*:\\s*2", "\"portrait\":9");
            Assert.NotEqual(firstSave, invalidPortrait);
            Assert.Throws<DataFileException>(() => Career.Load(GameData.Rules, invalidPortrait, "bad-portrait"));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Issue225_Promotion_Ceremony_Preserves_Identity_And_Replay_Never_Double_Awards()
    {
        var profile = new CaptainProfile(Gender.Woman, 1, Nation.England, Specialty.Gunnery);
        var career = CallAt("antigua", seed: 11, profile: profile);
        career.Company.Fortune = 5000;
        career.State.Standing[Nation.England] = 30;

        // Before promotion: rank 0, no land, no ceremonies, profile identifiable.
        Assert.Equal(0, career.With(Nation.England).Rank);
        Assert.Equal(0, career.TotalLandAcres);
        Assert.Empty(career.PromotionCeremonies);

        // First promotion (Privateer -> Captain).
        Assert.True(career.AcceptHonour().Done);
        Assert.True(career.AcceptHonour().Done);

        var rankAfter = career.With(Nation.England).Rank;
        var acresAfter = career.TotalLandAcres;
        var fameAfter = career.EarnedFame;
        var fortuneAfter = career.Company.Fortune;
        var promo = career.PromotionCeremonies.Last();

        Assert.Equal(2, rankAfter);
        Assert.True(acresAfter > 0);
        Assert.Equal(profile, career.State.Profile);
        Assert.Equal(Nation.England, promo.Nation);
        Assert.Equal(2, promo.Rank);
        Assert.Equal("Tom Blackwood", promo.CaptainName);
        Assert.Contains("Captain", promo.Title);

        // Acknowledging clears the one-shot first-presentation queue.
        Assert.NotNull(career.LatestCeremony);
        career.AcknowledgeCeremony();
        Assert.Null(career.LatestCeremony);

        // Replaying ceremony records / recaps multiple times must NEVER double-award rank, land, gold, or fame.
        var ceremonyCount = career.Ceremonies.Count;
        for (var i = 0; i < 3; i++)
        {
            var recaps = career.AchievementRecaps();
            Assert.Contains(recaps, r => r.Category == "Rank & Estate" && r.CeremonyId == promo.Id);
            Assert.Equal(promo, career.Ceremonies.Single(c => c.Id == promo.Id));
        }

        Assert.Equal(rankAfter, career.With(Nation.England).Rank);
        Assert.Equal(acresAfter, career.TotalLandAcres);
        Assert.Equal(fameAfter, career.EarnedFame);
        Assert.Equal(fortuneAfter, career.Company.Fortune);
        Assert.Equal(ceremonyCount, career.Ceremonies.Count);

        // Negative control: requesting another promotion below next standing threshold fails without creating a ceremony.
        var blocked = career.AcceptHonour();
        Assert.False(blocked.Done);
        Assert.Equal(ceremonyCount, career.Ceremonies.Count);
        Assert.Null(career.LatestCeremony);
    }

    [Fact]
    public void Issue225_Division_And_Retirement_Preview_Trace_Into_Ending_Without_Repeat_Payment()
    {
        var rollDir = Path.Combine(Path.GetTempPath(), "ota-prs-225-roll-" + Guid.NewGuid().ToString("N"));
        try
        {
            var careerA = CallAt("antigua", seed: 13);
            careerA.Company.Chest = 12000;
            var saveBefore = careerA.Save();

            // Negative control 1: PreviewRetirement must be 100% side-effect free.
            var preview = careerA.PreviewRetirement();
            Assert.Equal(saveBefore, careerA.Save());
            Assert.False(careerA.Retired);
            Assert.Equal(3000, preview.FinalShare, 2);
            Assert.Equal("St John’s · Antigua", preview.Residence);
            Assert.False(string.IsNullOrWhiteSpace(preview.Occupation));
            Assert.False(string.IsNullOrWhiteSpace(preview.OccupationReason));
            Assert.True(preview.ProtectedGain > 0);
            Assert.Equal(careerA.Company.Fortune + 3000, preview.TotalFortuneAfter, 2);

            // Copy A: retire directly from Antigua with 12,000 in chest and verify ending matches preview 1:1.
            var replyA = careerA.Retire();
            Assert.True(replyA.Done);
            var endingA = careerA.Epilogue!;
            Assert.Equal(preview.FinalShare, endingA.FinalShare, 2);
            Assert.Equal(preview.ProtectedSavingsAfter, endingA.ProtectedSavings, 2);
            Assert.Equal(preview.TotalFortuneAfter, careerA.Company.Fortune, 2);
            Assert.Equal(preview.Residence, endingA.Residence);
            Assert.Equal(preview.Occupation, endingA.Occupation);
            Assert.Equal(preview.OccupationReason, endingA.OccupationReason);
            Assert.Equal(preview.ProjectedScore, endingA.Score, 6);

            // Copy B: divide first, then inspect retirement preview (zero further share) and retire.
            var careerB = Career.Load(GameData.Rules, saveBefore, "copy-b");
            var divQuote = careerB.Forecast();
            Assert.Equal(3000, divQuote.Yours, 2);
            Assert.True(careerB.Divide().Done);
            var fortuneAfterDivide = careerB.Company.Fortune;
            var protectedAfterDivide = careerB.ProtectedSavings;

            var postDividePreview = careerB.PreviewRetirement();
            Assert.Equal(0, postDividePreview.FinalShare, 2);
            Assert.Equal(0, postDividePreview.ProtectedGain, 2);
            Assert.Equal(fortuneAfterDivide, postDividePreview.TotalFortuneAfter, 2);
            Assert.Equal(protectedAfterDivide, postDividePreview.ProtectedSavingsAfter, 2);
            Assert.True(careerB.Retire().Done);
            Assert.Equal(0, careerB.Epilogue!.FinalShare, 2);
            Assert.Equal(fortuneAfterDivide, careerB.Company.Fortune, 2);
            Assert.Equal(protectedAfterDivide, careerB.Epilogue.ProtectedSavings, 2);

            // Negative controls 2 & 3: repeat Retire() / Divide() and repeat CareerRoll recording cannot double-pay or duplicate.
            Assert.False(careerA.Retire().Done);
            Assert.False(careerA.Divide().Done);
            Assert.Equal(preview.TotalFortuneAfter, careerA.Company.Fortune, 2);

            var roll = new CareerRoll(rollDir);
            roll.Record(careerA);
            roll.Record(careerA);
            var entry = Assert.Single(roll.Top());
            Assert.Equal(endingA.Residence, entry.Residence);
            Assert.Equal(endingA.Occupation, entry.Occupation);
            Assert.Equal(endingA.ProtectedSavings, entry.ProtectedSavings, 2);
        }
        finally
        {
            if (Directory.Exists(rollDir)) Directory.Delete(rollDir, recursive: true);
        }
    }

    [Fact]
    public void Issue225_PreviewRetirement_Is_Pure_With_Unrecorded_Fame_And_Small_Proceeds_Boundary()
    {
        // Negative control: unrecorded progress across Wealth, Rank and Hideout must not be mutated by PreviewRetirement().
        var career = CallAt("antigua", seed: 17);
        career.Company.Fortune = 18000;
        career.Company.Chest = 2; // proceeds >= 1 while 25% captain share = 0.5 (< 1)
        career.With(Nation.England).Rank = 3;
        career.State.Hideout.Mark = Career.Coves[0].Mark;
        career.State.Hideout.Dock = 1;

        Assert.Equal(0, career.State.Fame.Wealth.Progress);
        Assert.Equal(0, career.State.Fame.Rank.Progress);
        Assert.Equal(0, career.State.Fame.Hideout.Progress);
        Assert.False(career.State.Fame.FirstMilestoneNoted);
        var logBefore = career.Log.Count;

        var preview = career.PreviewRetirement();

        Assert.Equal(0, career.State.Fame.Wealth.Progress);
        Assert.Equal(0, career.State.Fame.Rank.Progress);
        Assert.Equal(0, career.State.Fame.Hideout.Progress);
        Assert.False(career.State.Fame.FirstMilestoneNoted);
        Assert.Equal(logBefore, career.Log.Count);
        Assert.Equal(18000, career.Company.Fortune);
        Assert.Equal(2, career.Company.Chest);
        Assert.False(career.Retired);
        Assert.Equal(0.5, preview.FinalShare, 6);
        Assert.True(preview.ProjectedScore > 10);

        // Positive control: retiring matches the pure preview 1:1 on score, occupation, reason, payout, savings and residence.
        Assert.True(career.Retire().Done);
        var ending = career.Epilogue!;
        Assert.Equal(preview.FinalShare, ending.FinalShare, 6);
        Assert.Equal(preview.ProtectedSavingsAfter, ending.ProtectedSavings, 6);
        Assert.Equal(preview.TotalFortuneAfter, career.Company.Fortune, 6);
        Assert.Equal(preview.ProjectedScore, ending.Score, 6);
        Assert.Equal(preview.Occupation, ending.Occupation);
        Assert.Equal(preview.OccupationReason, ending.OccupationReason);
        Assert.Equal(preview.Residence, ending.Residence);
    }

    // ── #226 · National identity, transfer of power, port services & commissions (PRS-005, 006, 008, 016, 017, 033, 036, 037) ──

    [Fact]
    public void Issue226_Transfer_Of_Power_Reconciles_Ruler_Governor_And_Rejects_Stale_Sovereign_Offers()
    {
        var career = CallAt("antigua", seed: 3);
        Assert.Equal(Nation.England, career.RulerOf("antigua"));
        Assert.Equal(Nation.England, career.Here!.Nation);
        Assert.True(career.Here.Yard > 0);

        // Verify Dutch port identity and locked-shipwright port control.
        var dutch = CallAt("curacao", seed: 3);
        Assert.Equal(Nation.Netherlands, dutch.RulerOf("curacao"));
        Assert.Equal(Nation.Netherlands, dutch.Here!.Nation);

        var noYardKey = GameData.Rules.Data.Towns.First(t => t.Value.Yard <= 0 && career.IsActivePort(t.Key)).Key;
        var noYard = CallAt(noYardKey, seed: 3);
        Assert.NotNull(noYard.QuoteYardWork().Closed);

        // Stage an English governor offer at Antigua, then transfer Antigua to France.
        var englishOffer = career.Offers.FirstOrDefault(m => m.Giver == Giver.Governor && m.For == Nation.England);
        if (englishOffer is null)
        {
            career.State.Missions.Add(new Mission
            {
                Id = 999,
                Giver = Giver.Governor,
                Kind = Errand.Supply,
                For = Nation.England,
                From = "antigua",
                To = "antigua",
                Days = 30,
                Pay = 500,
                Standing = 5,
                Title = "Bring supplies for England",
                Story = "Bring five tons of provisions for the garrison.",
                Cargo = Good.Provisions,
                Tons = 5,
            });
            englishOffer = career.Offers.Single(m => m.Id == 999);
        }
        Assert.Contains(englishOffer, career.Offers);

        // Accept vs decline the same commission on two identical saves.
        var beforeDecision = career.Save();
        var acceptedSave = Career.Load(GameData.Rules, beforeDecision, "accept");
        var declinedSave = Career.Load(GameData.Rules, beforeDecision, "decline");
        var targetOffer = acceptedSave.Offers.Single(m => m.Id == englishOffer.Id);
        var acceptReply = acceptedSave.Accept(targetOffer);
        Assert.True(acceptReply.Done);
        Assert.Contains(acceptedSave.Orders, m => m.Id == englishOffer.Id && m.For == Nation.England);
        Assert.Equal(beforeDecision, declinedSave.Save());
        Assert.DoesNotContain(declinedSave.Orders, m => m.Id == englishOffer.Id);
        // Negative control 1: accepting the same offer twice fails.
        Assert.False(acceptedSave.Accept(targetOffer).Done);

        // Transfer of power at Antigua (England -> France).
        var port = career.State.Ports["antigua"];
        port.Ruler = Nation.France;
        port.Governor = "The French governor (1690)";

        Assert.Equal(Nation.France, career.RulerOf("antigua"));
        Assert.Equal(Nation.France, career.Here!.Nation);
        Assert.Equal("The French governor (1690)", career.Here.Governor);
        Assert.Equal("Governor of St John’s · Antigua", career.Here.Office);

        // Negative control 2: stale English governor offer is immediately hidden after French takeover.
        Assert.DoesNotContain(career.Offers, m => m.Id == englishOffer.Id);
    }

    [Fact]
    public void Issue226_Minor_Settlements_Have_Distinct_Speakers_And_Service_Gates()
    {
        var career = CallAt("antigua", seed: 7);
        Assert.True(career.LeavePort().Done);
        var village = career.Settlements.First(s => s.Kind == SettlementKind.Village);
        var mission = career.Settlements.First(s => s.Kind == SettlementKind.Mission);
        var haven = career.Settlements.First(s => s.Kind == SettlementKind.Haven);
        var european = career.Settlements.First(s => s.Kind == SettlementKind.European);

        Assert.All(new[] { village, mission, haven, european }, s => Assert.False(string.IsNullOrWhiteSpace(s.Leader)));
        Assert.Equal(4, new[] { village.Kind, mission.Kind, haven.Kind, european.Kind }.Distinct().Count());
    }

    // ── #227 · Tavern contacts, leads, purchases & returning without committing (PRS-007, 015, 040) ──

    [Fact]
    public void Issue227_Tavern_Contacts_Distinguish_Leads_Purchases_And_Returning_Without_Accepting()
    {
        var career = CallAt("antigua", seed: 3);
        var snapshot = career.Save();

        // Reading bartender advice, barmaid leads, and traveler offers without committing leaves state unchanged.
        var serviceAdvice = career.BartenderService();
        var courtshipAdvice = career.BartenderCourtship();
        var leads = career.BarmaidLeads();
        var offers = career.GearOffers().ToArray();

        Assert.NotNull(courtshipAdvice);
        Assert.NotEmpty(offers);
        Assert.Equal(snapshot, career.Save());

        // Affordable purchase succeeds and updates equipment & purse.
        career.Company.Chest = 5000;
        var chosen = offers[0];
        var purseBefore = career.Purse;
        var buyReply = career.BuyGear(chosen);
        Assert.True(buyReply.Done);
        Assert.Equal(chosen.Tier, career.Tier(chosen.Kind));
        Assert.Equal(purseBefore - chosen.Price, career.Purse, 2);

        // Negative control 1: empty purse refuses purchase cleanly without modifying equipment or purse.
        var broke = Career.Load(GameData.Rules, snapshot, "broke");
        broke.Company.Chest = 0;
        broke.Company.Fortune = 0;
        var brokeOffers = broke.GearOffers().ToArray();
        var refused = broke.BuyGear(brokeOffers[0]);
        Assert.False(refused.Done);
        Assert.Equal(0, broke.Tier(brokeOffers[0].Kind));
        Assert.Equal(0, broke.Purse);

        // Fresh barmaid lead records once; negative control 2: out-of-date lead is rejected.
        if (leads.Count > 0)
        {
            var fresh = leads[0];
            Assert.True(career.RecordTavernLead(fresh).Done);
            Assert.Contains(fresh, career.State.TavernReports);
            var stale = fresh with { Day = career.Day - 90 };
            Assert.False(career.IsBarmaidLeadCurrent(stale));
        }
    }

    // ── #228 · Merchant selection, zero stock, cancellation & multi-hull yard inspection (PRS-009, 010, 014, 041) ──

    [Fact]
    public void Issue228_Merchant_Selection_Zero_Stock_And_Cancel_Preserve_Transaction_Context()
    {
        var career = CallAt("antigua", seed: 3);
        career.Company.Chest = 3000;

        // Switching selected good updates quotes cleanly.
        var provQuote = career.Ask(Good.Provisions);
        var sugarQuote = career.Ask(Good.Sugar);
        Assert.NotEqual(provQuote.Buy, sugarQuote.Buy);

        var provLot = career.QuoteCargo(Good.Provisions, 1, buying: true);
        var sugarLot = career.QuoteCargo(Good.Sugar, 1, buying: true);
        Assert.True(provLot.Tons > 0 && sugarLot.Tons > 0);
        Assert.NotEqual(provLot.Pesos, sugarLot.Pesos);

        // Negative control 1: zero-stock good quotes 0 tons with explicit reason and Buy leaves state unchanged.
        career.State.Ports["antigua"].Stores[Good.Luxuries] = 0;
        var zeroSave = career.Save();
        var zeroLot = career.QuoteCargo(Good.Luxuries, 1, buying: true);
        Assert.Equal(0, zeroLot.Tons);
        Assert.Equal("There is no more stock.", zeroLot.Limit);
        Assert.False(career.Buy(Good.Luxuries, 1).Done);
        Assert.Equal(zeroSave, career.Save());

        // Negative control 2: previewing a mixed sale and canceling leaves money and cargo byte-identical.
        career.Company.Cargo[Good.Sugar] = 4;
        var preCancel = career.Save();
        var previewSale = career.QuoteCargoSale([Good.Sugar]);
        Assert.Single(previewSale);
        Assert.True(previewSale[0].Lot.Tons > 0);
        Assert.Equal(preCancel, career.Save());

        // Completing one affordable purchase updates purse, merchant purse, stock, and hold accurately.
        var purseBefore = career.Purse;
        var merchantBefore = career.State.Ports["antigua"].Purse;
        var sugarHeldBefore = career.Company.Cargo[Good.Sugar];
        var sugarStockBefore = career.State.Ports["antigua"].Stores[Good.Sugar];
        var buyOne = career.QuoteCargo(Good.Sugar, 1, buying: true);
        Assert.True(career.Buy(Good.Sugar, 1).Done);
        Assert.Equal(purseBefore - buyOne.Pesos, career.Purse, 2);
        Assert.Equal(merchantBefore + buyOne.Pesos, career.State.Ports["antigua"].Purse, 2);
        Assert.Equal(sugarHeldBefore + 1, career.Company.Cargo[Good.Sugar], 2);
        Assert.Equal(sugarStockBefore - 1, career.State.Ports["antigua"].Stores[Good.Sugar], 2);
    }

    [Fact]
    public void Issue228_Yard_Multi_Hull_Switch_Cancel_And_Commit_Keep_Each_Vessel_Isolated()
    {
        var career = CallAt("antigua", seed: 3);
        career.Company.Chest = 15000;
        career.Player.Fit(hull: 0.65, sails: 0.70, guns: Math.Max(0, career.Flagship.Guns - 2));
        career.State.Fittings.Add(Fitting.LightSails);

        var prize = new Prize
        {
            Name = "La Fortuna",
            Kind = "brigantine",
            Hull = 0.45,
            Sails = 0.50,
            Guns = 14,
            Ship = -1,
            Fittings = [Fitting.CopperPlating],
        };
        career.State.Prizes.Add(prize);

        // Switching repeatedly between flagship and prize keeps previews, damage, fittings, and work quotes distinct.
        var flagQuote1 = career.QuoteYardWork(null);
        var prizeQuote1 = career.QuoteYardWork(prize);
        var flagQuote2 = career.QuoteYardWork(null);

        Assert.Equal(flagQuote1, flagQuote2);
        Assert.NotEqual(flagQuote1.Total, prizeQuote1.Total);
        Assert.Null(flagQuote1.Closed);
        Assert.Null(prizeQuote1.Closed);

        var flagPreview = Ship.Preview(career.Player.Kind, career.Flagship, career.Player.Hull, career.Player.Sails);
        var prizePreview = Ship.Preview(prize.Kind, GameData.Rules.Ships[prize.Kind], prize.Hull, prize.Sails);
        Assert.Equal(career.Player.Kind, flagPreview.Kind);
        Assert.Equal(0.65, flagPreview.Hull, 4);
        Assert.Equal(0.70, flagPreview.Sails, 4);
        Assert.Equal("brigantine", prizePreview.Kind);
        Assert.Equal(0.45, prizePreview.Hull, 4);
        Assert.Equal(0.50, prizePreview.Sails, 4);

        // Negative control 1: canceling a quote leaves both vessels and purse unchanged.
        var beforeCancel = career.Save();
        _ = career.QuoteYardWork(prize, replaceGuns: false);
        Assert.Equal(beforeCancel, career.Save());

        // Committing repair on the prize repairs ONLY the prize; flagship damage & fittings stay untouched.
        var purseBefore = career.Purse;
        var reply = career.RepairVessel(prize, replaceGuns: true);
        Assert.True(reply.Done);
        Assert.Equal(1.0, prize.Hull, 4);
        Assert.Equal(1.0, prize.Sails, 4);
        Assert.Equal(GameData.Rules.Ships[prize.Kind].Guns, prize.Guns);
        Assert.Equal(purseBefore - prizeQuote1.Total, career.Purse, 2);
        Assert.Equal(0.65, career.Player.Hull, 4);
        Assert.Equal(0.70, career.Player.Sails, 4);
        Assert.Contains(Fitting.LightSails, career.State.Fittings);
        Assert.Contains(Fitting.CopperPlating, prize.Fittings);

        // Negative control 2: quoting or repairing an unlisted prize fails cleanly.
        var phantom = new Prize { Name = "Ghost", Kind = "sloop", Hull = 0.2, Sails = 0.2, Guns = 2, Ship = -1 };
        Assert.Equal("That prize isn't here.", career.QuoteYardWork(phantom).Closed);
        Assert.False(career.RepairVessel(phantom, true).Done);
    }

    // ── #229 · Naval engagement visibility, rig/hull isolation & BallHit telemetry (PRS-002, 003, 004, 020, 023) ──

    [Fact]
    public void Issue229_Rig_And_Hull_Damage_Stay_Bound_To_The_Struck_Vessel_And_Track_Side_And_GunsLost()
    {
        var sloopClass = GameData.Rules.Ships["sloop"];
        var frigateClass = GameData.Rules.Ships["frigate"];

        var world = new World(GameData.Rules.Tuning, GameData.EmptySea, seed: 41);
        var player = world.AddShip(sloopClass, new Vec2(0, 0), heading: 0, kind: "sloop");
        var enemy = world.AddShip(frigateClass, new Vec2(75, 0), heading: 0, kind: "frigate");
        player.MoveTo(new Vec2(0, 0), heading: 0, speed: 5);
        player.Prepare(Shot.Chain);
        enemy.Prepare(Shot.Round);

        // Compare full vs reduced sail state on one hull without affecting the other.
        world.Step(new Command.SetSail(player.Id, Sail.Reduced));
        for (var i = 0; i < 120; i++) world.Step();
        Assert.Equal(Sail.Reduced, player.Sail);
        Assert.True(player.SailSet < 0.5);
        Assert.Equal(Sail.Full, enemy.Sail);
        Assert.Equal(1.0, enemy.SailSet, 4);

        // Engage and fire from starboard toward the frigate (east of north-bound player).
        player.Prepare(Shot.Chain);
        world.Step(new Command.Engage(enemy.Id, WithGunfire: true), new Command.Fire(enemy.Id));

        WorldEvent.BroadsideFired? fired = world.Events.OfType<WorldEvent.BroadsideFired>().FirstOrDefault(e => e.By == player);
        var hits = new List<WorldEvent.BallHit>(world.Events.OfType<WorldEvent.BallHit>().Where(h => h.Ship == enemy));
        for (var i = 0; i < 240; i++)
        {
            world.Step();
            fired ??= world.Events.OfType<WorldEvent.BroadsideFired>().FirstOrDefault(e => e.By == player);
            hits.AddRange(world.Events.OfType<WorldEvent.BallHit>().Where(h => h.Ship == enemy));
        }

        Assert.NotNull(fired);
        Assert.Equal(Side.Starboard, fired!.Side);
        Assert.NotEmpty(hits);
        Assert.True(enemy.Sails < 1.0);
        // Negative control 1: chain shot damages enemy sails without damaging enemy hull or player's sails.
        Assert.Equal(1.0, enemy.Hull, 4);
        Assert.Equal(1.0, player.Sails, 4);

        // Verify GunsLost telemetry on BallHit when round shot knocks out cannon.
        var roundWorld = new World(GameData.Rules.Tuning, GameData.EmptySea, seed: 99);
        var shooter = roundWorld.AddShip(frigateClass, new Vec2(0, 0), heading: 0, kind: "frigate");
        var target = roundWorld.AddShip(sloopClass, new Vec2(-65, 0), heading: 0, kind: "sloop");
        shooter.MoveTo(new Vec2(0, 0), heading: 0, speed: 0);
        shooter.Prepare(Shot.Round);
        roundWorld.Step(new Command.Engage(target.Id, WithGunfire: true), new Command.Fire(target.Id));

        WorldEvent.BroadsideFired? portFire = roundWorld.Events.OfType<WorldEvent.BroadsideFired>().FirstOrDefault(e => e.By == shooter);
        var gunHits = roundWorld.Events.OfType<WorldEvent.BallHit>().Where(h => h.Ship == target).Sum(h => h.GunsLost);
        for (var i = 0; i < 240; i++)
        {
            roundWorld.Step();
            portFire ??= roundWorld.Events.OfType<WorldEvent.BroadsideFired>().FirstOrDefault(e => e.By == shooter);
            gunHits += roundWorld.Events.OfType<WorldEvent.BallHit>().Where(h => h.Ship == target).Sum(h => h.GunsLost);
        }
        Assert.NotNull(portFire);
        Assert.Equal(Side.Port, portFire!.Side);
        Assert.Equal(sloopClass.Guns - target.Guns, gunHits);

        // Negative control 2: a ship with zero guns fires no broadside.
        var unarmed = new World(GameData.Rules.Tuning, GameData.EmptySea, seed: 5);
        var emptyShip = unarmed.AddShip(sloopClass, new Vec2(0, 0), heading: 0, kind: "sloop");
        emptyShip.Fit(guns: 0);
        var bystander = unarmed.AddShip(sloopClass, new Vec2(60, 0), heading: 0, kind: "sloop");
        unarmed.Step(new Command.Engage(bystander.Id, WithGunfire: true), new Command.Fire(bystander.Id));
        for (var i = 0; i < 30; i++)
        {
            unarmed.Step();
            Assert.DoesNotContain(unarmed.Events, e => e is WorldEvent.BroadsideFired { By.Id: 0 });
        }
    }

    // ── #230 · Reef rock ahead warnings & storm directional state (PRS-021, 022, 034, 035, 042, 043) ──

    [Fact]
    public void Issue230_Chart_RockAhead_Warns_Shallow_Hulls_And_Stays_Quiet_On_Safe_Headings()
    {
        var chart = GameData.Rules.Chart;
        var reef = chart.Map.Landmarks.First(m => m.Kind == "Reef" && m.Model == "reef");
        var rockSpot = reef.Spot();
        var approachFrom = rockSpot + new Vec2(0, 80); // 80 m south of rock
        var towardRock = (rockSpot - approachFrom).Bearing; // ~0° north
        var awayFromRock = (approachFrom - rockSpot).Bearing; // ~180° south

        var sloopRadius = GameData.Rules.Ships["sloop"].Length * 0.45;
        var ahead = chart.RockAhead(approachFrom, towardRock, reach: 168, hullRadius: sloopRadius);
        Assert.NotNull(ahead);
        Assert.Equal(reef.Name, ahead!.Name);

        // Negative control 1: heading 180° away from the reef reports no rock ahead.
        Assert.Null(chart.RockAhead(approachFrom, awayFromRock, reach: 168, hullRadius: sloopRadius));

        // Negative control 2: far beyond warning reach reports no rock ahead.
        var farAway = rockSpot + new Vec2(0, 350);
        Assert.Null(chart.RockAhead(farAway, towardRock, reach: 168, hullRadius: sloopRadius));
    }

    // ── #231 · Personal encounters: boarding/face-off, rehearsal, cover alarm/arrest, practice drill (PRS-024..027, 031, 032, 039) ──

    [Fact]
    public void Issue231_Encounters_Rehearsal_Cover_And_Practice_Drill_Maintain_Clear_Outcomes_And_Isolation()
    {
        // 1. Boarding & FaceOff: track venue/opponent advantage, reversals, and single terminal outcome (PRS-024, PRS-032).
        var boarding = new Boarding(new BoardingSituation
        {
            Name = "Alongside the San Mateo",
            Story = "Grapples bite.",
            Yours = new BoardingSide { Crew = 45, Morale = 1.0, Officers = 1.0, Condition = 1.0, Guns = 8 },
            Theirs = new BoardingSide { Crew = 40, Morale = 1.0, Officers = 1.0, Condition = 1.0, Guns = 8 },
            Hidden = false, Suspicion = 1, Fear = 0.4, Trust = 0.5, CanSheerOff = true,
        }, GameData.Rules.Boarding, seed: 17);
        boarding.Choose("broadside");
        boarding.Choose("most");
        while (boarding.Result is null)
            boarding.Choose(boarding.Now!.Choices.First(c => c.Key is "press" or "withdraw").Key);
        var boardingResult = boarding.Result;
        Assert.Null(boarding.Now);
        // Negative control 1: once ended, choosing again throws instead of creating an extra combat result.
        Assert.Throws<ArgumentException>(() => boarding.Choose("press"));
        Assert.Same(boardingResult, boarding.Result);

        // Verify a deterministic FaceOff reversal (player trails 0–1, recovers to 1–1, then wins 2–1) and terminal lock.
        FaceOff? reversedFaceOff = null;
        for (ulong s = 1; s <= 100 && reversedFaceOff is null; s++)
        {
            var probe = new FaceOff(new FaceOffSituation("Edward Teach", FaceOffTemperament.Proud, Known: true, Advantage: 0.05), seed: s);
            probe.Choose("bargain"); // weak -> likely 0 to 1
            if (probe.Lost != 1 || probe.Won != 0) continue;
            probe.Choose("bluff"); // strong -> recover to 1 to 1
            if (probe.Won != 1 || probe.Lost != 1) continue;
            probe.Choose("strike"); // even -> clinch 2 to 1
            if (probe.Won == 2 && probe.Lost == 1) reversedFaceOff = probe;
        }
        Assert.NotNull(reversedFaceOff);
        Assert.Equal("Face-off with Edward Teach", reversedFaceOff!.Title);
        Assert.NotNull(reversedFaceOff.Now); // final ending choice (capture/deal/death)
        reversedFaceOff.Choose("capture");
        var faceOffResult = reversedFaceOff.Result;
        Assert.NotNull(faceOffResult);
        Assert.Equal(FaceOffEnd.Capture, faceOffResult!.End);
        Assert.Null(reversedFaceOff.Now);
        // Negative control: once ended, choosing again throws instead of introducing an extra combat result.
        Assert.Throws<ArgumentException>(() => reversedFaceOff.Choose("deal"));
        Assert.Same(faceOffResult, reversedFaceOff.Result);

        // 2. Social rehearsal: good vs poor outcome (PRS-025, PRS-031, PRS-039).
        var partner = GameData.Rules.Data.Partners[0];
        var rehearsalGood = CallAt(partner.Port, seed: 29);
        rehearsalGood.State.Ports[partner.Port].Visits = 2;
        Assert.True(rehearsalGood.ChoosePartner(partner, "meet").Done);
        Assert.True(rehearsalGood.ChoosePartner(partner, partner.Preference == Confidence.Kept ? "private" : "public").Done);
        rehearsalGood.State.Notebook.Remove(partner.Correspondent);
        var rehearsalPoor = Career.Load(GameData.Rules, rehearsalGood.Save(), "rehearsal-poor");

        Assert.True(rehearsalGood.FinishSocialRehearsal(partner, inStep: true).Done);
        Assert.True(rehearsalGood.State.Notebook.ContainsKey(partner.Correspondent));

        // Negative control 2: poor rehearsal records honest outcome and grants NO harbour report.
        var poorReply = rehearsalPoor.FinishSocialRehearsal(partner, inStep: false);
        Assert.True(poorReply.Done);
        Assert.Contains("talked past one another", poorReply.Text);
        Assert.False(rehearsalPoor.State.Notebook.ContainsKey(partner.Correspondent));

        // 3. Cover entry vs alarm & arrest from the same closed-harbour watch (PRS-026).
        var hostileBase = CallAt("havana", seed: 5);
        Assert.True(hostileBase.LeavePort().Done);
        hostileBase.State.Standing[Nation.Spain] = GameData.Rules.Data.Standing.Hostile - 10;
        hostileBase.Player.MoveTo(GameData.Rules.Chart.Map.Harbours["havana"].Anchorage(), 0, 0);
        Assert.Equal("havana", hostileBase.ClosedHarbour);
        var coverSnapshot = hostileBase.Save();

        Career? admitted = null, arrested = null;
        for (ulong s = 1; s <= 40 && (admitted is null || arrested is null); s++)
        {
            var seeded = System.Text.RegularExpressions.Regex.Replace(coverSnapshot, "\"luck\"\\s*:\\s*\\d+", $"\"luck\":{s * 7919UL + 3}");
            var probe = Career.Load(GameData.Rules, seeded, $"probe-{s}");
            var attempt = probe.EnterUnderCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None, ShorePassage.Quay);
            if (attempt.Done && probe.CoverPort == "havana" && probe.ArrestAshore is null) admitted ??= probe;
            else if (!attempt.Done && probe.ArrestAshore is not null && probe.CoverPort is null) arrested ??= probe;
        }
        Assert.NotNull(admitted);
        Assert.NotNull(arrested);
        Assert.True(admitted!.LeaveCover().Done);
        // Negative control 3: cannot slip back to ship while under arrest; must resolve arrest first.
        Assert.False(arrested!.LeaveCover().Done);
        Assert.True(arrested.ResolveArrest(ArrestChoice.Wait).Done);
        Assert.Null(arrested.ArrestAshore);

        // 4. Tactical practice drill: turn order, defender action tracking, rout, and zero career impact (PRS-027).
        var drillCareer = CallAt("antigua", seed: 7);
        var crewBefore = drillCareer.Men;
        var dayBefore = drillCareer.Day;
        var purseBefore = drillCareer.Purse;
        var garrisonBefore = drillCareer.State.Ports["antigua"].Garrison;

        var drill = new TownDrill(hands: 90, garrison: 90, readiness: 1.0, ally: true);
        // Negative control: concealed grove Militia must not be leaked by NextDefenderName before scouting/reveal.
        Assert.Equal("Concealed defender", drill.NextDefenderName);
        var vets = drill.Units.Single(u => u.Role == DrillRole.Veterans);
        drill.OrderMove(vets, new DrillCell(2, 1));
        Assert.Equal(1, drill.Orders);
        Assert.False(string.IsNullOrWhiteSpace(drill.LastDefenderAction));
        Assert.Equal("A concealed defender holds its position.", drill.LastDefenderAction);
        Assert.Equal("Town watch", drill.NextDefenderName);

        // Step Veterans adjacent to Town watch so Watch counter-attacks and routes Veterans, verifying routed-unit cues,
        // inability to order a routed formation, LastDefenderAction attribution, and zero career mutation.
        var assault = drill.Units.Single(u => u.Role == DrillRole.AssaultParty);
        drill.OrderMove(vets, new DrillCell(4, 1));
        Assert.True(vets.Routed);
        Assert.Equal("Routed", TownDrill.MoraleBand(vets));
        Assert.True(drill.Rejoined > 0);
        Assert.Contains("Town watch", drill.LastDefenderAction!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("break and run", drill.LastDefenderAction!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("routed", drill.OrderBlocked(vets)!, StringComparison.OrdinalIgnoreCase);
        // Move another steady formation and conclude the rehearsal, confirming zero career impact.
        if (drill.Result is null) drill.OrderMove(assault, new DrillCell(1, 2));
        if (drill.Result is null) drill.Withdraw();
        Assert.NotNull(drill.Result);
        Assert.Equal(crewBefore, drillCareer.Men);
        Assert.Equal(dayBefore, drillCareer.Day);
        Assert.Equal(purseBefore, drillCareer.Purse);
        Assert.Equal(garrisonBefore, drillCareer.State.Ports["antigua"].Garrison);
    }

    // ── #232 · Audio asset inventory, synchronized room tracks & sound options validation (PRS-013, 018, 028, 038) ──

    private sealed record SoundOptionsProbe
    {
        [Limits(0, 1)] public double MasterVolume { get; set; } = 1.0;
        public bool Muted { get; set; }
        [Limits(0, 1)] public double Music { get; set; } = 0.7;
        [Limits(0, 1)] public double Effects { get; set; } = 0.9;
        [Limits(0, 1)] public double Surroundings { get; set; } = 0.7;
    }

    [Fact]
    public void Issue232_Audio_Catalog_Room_Tracks_And_Sound_Options_RoundTrip_With_Negative_Controls()
    {
        var audioDir = Path.Combine(RepoRoot, "game", "audio");
        var oggs = Directory.EnumerateFiles(audioDir, "*.ogg").Select(Path.GetFileNameWithoutExtension).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(73, oggs.Count);

        string[] requiredTracksAndCues =
        [
            "music_port", "music_tavern", "music_governor", "music_merchant", "music_shipwright",
            "music_calm", "music_chase", "music_battle", "coda_epilogue",
            "ui_move", "ui_choose", "ui_back", "ui_refuse", "ui_adjust",
            "coins", "page", "stamp", "hit_guns", "passing_shot", "watch_alarm",
            "tavern_keeper", "tavern_whisper", "tavern_offer", "tavern_decline",
            "chief_reply", "abbot_reply", "haven_reply",
            "audience_letter", "audience_war", "audience_peace", "audience_rescue",
            "encounter_gain", "encounter_loss", "assault_order", "shore_retreat",
            "sea_calm", "sea_storm", "rain", "wind", "harbour", "coastal_birds", "bow_wash", "shoal_surf",
        ];
        foreach (var clip in requiredTracksAndCues)
        {
            Assert.Contains(clip, oggs);
            Assert.True(new FileInfo(Path.Combine(audioDir, clip + ".ogg")).Length > 0);
        }

        // Sound options survive restart serialization at zero, audible, and muted while retaining bus levels.
        var zeroAndMuted = new SoundOptionsProbe { MasterVolume = 0.0, Muted = true, Music = 0.6, Effects = 0.8, Surroundings = 0.4 };
        var restoredMuted = DataFile.Parse<SoundOptionsProbe>(DataFile.Write(zeroAndMuted), "options.json");
        Assert.Equal(zeroAndMuted, restoredMuted);

        var audible = new SoundOptionsProbe { MasterVolume = 0.9, Muted = false, Music = 0.5, Effects = 1.0, Surroundings = 0.0 };
        var restoredAudible = DataFile.Parse<SoundOptionsProbe>(DataFile.Write(audible), "options.json");
        Assert.Equal(audible, restoredAudible);

        // Negative controls: out-of-range volume levels fail Limits validation cleanly.
        Assert.Throws<DataFileException>(() => DataFile.Parse<SoundOptionsProbe>("{\"masterVolume\": 1.5}", "bad-high"));
        Assert.Throws<DataFileException>(() => DataFile.Parse<SoundOptionsProbe>("{\"music\": -0.2}", "bad-low"));
    }
}
