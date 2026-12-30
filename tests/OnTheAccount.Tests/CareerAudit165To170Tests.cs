using System.Text.Json.Nodes;
using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

/// <summary>
/// Comprehensive regression and audit verification for Career issues #165–#170 (all 30 criteria + negative controls).
/// </summary>
public sealed class CareerAudit165To170Tests
{
    private static Career New(
        Specialty specialty = Specialty.Gunnery,
        Difficulty difficulty = Difficulty.AbleSeaman,
        Nation nation = Nation.France,
        Gender gender = Gender.Woman,
        int portrait = 1,
        bool homePort = false,
        int startYear = 1690,
        ulong seed = 7,
        string? captain = null) =>
        new(GameData.Rules, seed, captain: captain,
            profile: new CaptainProfile(gender, portrait, nation, specialty),
            difficulty: difficulty, homePort: homePort, startYear: startYear);

    private static Career Reopen(Career career) =>
        Career.Load(career.Rules, career.Save(), "Audit reload");

    private static void StageDate(Career career, DateOnly date)
    {
        var day = date.DayNumber - Career.OpeningDate(career.StartYear).DayNumber;
        career.World.Skip(day - career.Day);
        career.State.Calendar = (long)career.Day;
        career.State.Moved = career.Day;
    }

    private static Ship StageEnemy(Career career, Nation nation = Nation.Spain, Trade trade = Trade.Warship)
    {
        var enemy = career.State.Vessels.First(v => v.Nation == nation && v.Trade == trade);
        var at = new Vec2(300, -300);
        career.Player.MoveTo(at, 90, 5);
        enemy.Lying = false;
        enemy.To = "santiago";
        enemy.Position = at + new Vec2(80, 0);
        enemy.Way = career.Rules.Chart.RouteFrom(enemy.Position, enemy.To);
        enemy.Along = 0;
        career.State.UntilLooked = 0;
        career.Step();
        return career.World.Find(enemy.Ship) ?? throw new InvalidOperationException("Staged enemy did not appear.");
    }

    private static void StageAccountPage(Career career, Subscriber id, SubscriberVerdict verdict)
    {
        var hunt = career.State.Account.Hunts[id];
        hunt.Witness = true;
        hunt.Attempts = 1;
        hunt.Repetitions = 1;
        hunt.LastMove = FaceOffApproach.Bargain;
        hunt.Verdict = verdict;
    }

    // -------------------------------------------------------------------------
    // Issue #165: Captain specialties (CAR-007 .. CAR-012)
    // -------------------------------------------------------------------------

    [Fact]
    public void Issue165_1_Cunning_improves_bluff_odds_by_10_points_below_cap_plus_clues_cover_and_false_colours()
    {
        // Bluff odds +10 percentage points below cap in matched face-offs
        var baseSituation = new FaceOffSituation("Ambrose Pellow", FaceOffTemperament.Cautious, Known: true, Advantage: 0, Subscriber: true);
        var plainFace = new FaceOff(baseSituation with { BluffBonus = 0 }, 7);
        var cunningFace = new FaceOff(baseSituation with { BluffBonus = .10 }, 7);
        var plainBluff = plainFace.Now!.Choices.Single(c => c.Key == "bluff");
        var cunningBluff = cunningFace.Now!.Choices.Single(c => c.Key == "bluff");
        Assert.Equal(plainBluff.Chance!.Value + .10, cunningBluff.Chance!.Value, 6);
        Assert.Contains("Cunning +10%", cunningBluff.Workings);
        Assert.DoesNotContain("Cunning", plainBluff.Workings);

        // Negative control: above cap, bluff chance clamps at 0.95 and Strike/Bargain are unchanged by Cunning
        var capped = new FaceOff(new FaceOffSituation("Proud Rival", FaceOffTemperament.Proud, Known: true, Advantage: .19, BluffBonus: .10, DifficultyPressure: -.10), 7);
        Assert.Equal(.95, capped.Now!.Choices.Single(c => c.Key == "bluff").Chance!.Value, 6);
        Assert.Equal(
            plainFace.Now!.Choices.Single(c => c.Key == "strike").Chance,
            cunningFace.Now!.Choices.Single(c => c.Key == "strike").Chance);

        // Expedition clues name the landmark with Cunning, omit it without Cunning
        var cunning = New(Specialty.Cunning);
        var plain = New(Specialty.None);
        var shoreHuntCunning = cunning.State.Treasures.First(h => !h.AtSea);
        var shoreHuntPlain = plain.State.Treasures.First(h => !h.AtSea);
        Assert.Contains("You recognise the", cunning.ExpeditionClue(shoreHuntCunning));
        Assert.DoesNotContain("You recognise the", plain.ExpeditionClue(shoreHuntPlain));

        // Cover exposure is 8 percentage points lower with Cunning; false-colours suspicion grows slower (x0.75)
        foreach (var c in new[] { cunning, plain })
        {
            Assert.True(c.LeavePort().Done);
            c.State.Standing[Nation.England] = -60;
            var barbados = c.Rules.Chart.Map.Harbours["barbados"];
            c.Stand(barbados.Anchorage(), barbados.Seaward);
        }
        var cunningPlan = cunning.PlanCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None)!;
        var plainPlan = plain.PlanCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None)!;
        Assert.Equal(.08, plainPlan.Exposure - cunningPlan.Exposure, 6);

        // False-colours inspection suspicion
        var cunningSea = New(Specialty.Cunning);
        var plainSea = New(Specialty.None);
        foreach (var c in new[] { cunningSea, plainSea })
        {
            Assert.True(c.LeavePort().Done);
            Assert.True(c.Hoist(new Ensign(Colours.Nation, Nation.Spain)).Done);
            var target = StageEnemy(c, Nation.Spain, Trade.Merchant);
            c.VesselOf(target)!.Doubt = 0;
            c.Step();
            for (var i = 0; i < 60; i++) c.Step();
        }
        var cunningDoubt = cunningSea.State.Vessels.First(v => v.Ship >= 0 && v.Doubt > 0).Doubt;
        var plainDoubt = plainSea.State.Vessels.First(v => v.Ship >= 0 && v.Doubt > 0).Doubt;
        Assert.True(cunningDoubt < plainDoubt, $"Expected Cunning doubt ({cunningDoubt}) < plain ({plainDoubt})");
    }

    [Fact]
    public void Issue165_2_Navigation_enables_fine_route_survey_before_navigator_and_1_12_factor_stacks_with_navigator()
    {
        var nav = New(Specialty.Navigation);
        var plain = New(Specialty.None);

        // Finer route survey before recruiting a Navigator; negative control without Navigation
        Assert.True(nav.HasFineRouteSurvey);
        Assert.False(plain.HasFineRouteSurvey);
        Assert.Equal(1.12, nav.FlagshipModifiers.Sailing / plain.FlagshipModifiers.Sailing, 6);
        Assert.True(nav.Plot("barbados").Days < plain.Plot("barbados").Days);

        // Uncapped sailing speed in live World.Step uses the 1.12 factor
        foreach (var c in new[] { nav, plain })
        {
            Assert.True(c.LeavePort().Done);
            c.Player.MoveTo(new Vec2(0, 0), 270, 0);
            c.World.Wind.Hold(90, 1.0);
            for (var i = 0; i < 120; i++) c.Step();
        }
        Assert.Equal(1.12, nav.Player.Speed / plain.Player.Speed, 2);

        // Stacking with an appointed Navigator
        var beforeNavOfficer = nav.SailingFactor;
        OfficerTests.Hire(nav, Job.Navigator);
        OfficerTests.Hire(plain, Job.Navigator);
        Assert.True(plain.HasFineRouteSurvey);
        Assert.True(nav.SailingFactor > beforeNavOfficer);
        Assert.Equal(1.12, nav.SailingFactor / plain.SailingFactor, 6);
    }

    [Fact]
    public void Issue165_3_Gunnery_applies_1_20_aim_and_1_18_reload_in_matched_gunnery_actions()
    {
        var gunnery = New(Specialty.Gunnery);
        var control = New(Specialty.None);
        Assert.Equal(1.20, gunnery.FlagshipModifiers.Aiming / control.FlagshipModifiers.Aiming, 6);
        Assert.Equal(1.18, gunnery.FlagshipModifiers.Reloading / control.FlagshipModifiers.Reloading, 6);

        // Actual aim arc widens and actual reload progress advances 1.18x faster in matched battle state
        Assert.True(gunnery.Player.AimArc(gunnery.Rules.Tuning.Gunnery) > control.Player.AimArc(control.Rules.Tuning.Gunnery));
        foreach (var c in new[] { gunnery, control })
        {
            Assert.True(c.LeavePort().Done);
            c.Player.Emptied();
            Assert.Equal(0, c.Player.Loaded);
        }
        var dt = World.TickSeconds;
        for (var i = 0; i < 60; i++)
        {
            gunnery.Player.Reload(gunnery.Rules.Tuning.Gunnery, dt);
            control.Player.Reload(control.Rules.Tuning.Gunnery, dt);
        }
        // Ship.Loaded = Guns * loading^2 (last guns load fastest), so linear reload progress ratio = sqrt(Loaded ratio) = 1.18
        Assert.Equal(1.18, Math.Sqrt(gunnery.Player.Loaded / control.Player.Loaded), 4);

        // Negative control: same fittings keep exact 1.20/1.18 ratio between Gunnery and non-Gunnery
        gunnery.State.Fittings.Add(Fitting.BronzeCannon);
        control.State.Fittings.Add(Fitting.BronzeCannon);
        gunnery.Step();
        control.Step();
        Assert.Equal(1.20, gunnery.FlagshipModifiers.Aiming / control.FlagshipModifiers.Aiming, 6);
        Assert.Equal(1.18, gunnery.FlagshipModifiers.Reloading / control.FlagshipModifiers.Reloading, 6);
    }

    [Fact]
    public void Issue165_4_Medicine_recovery_singular_plural_wording_casualties_age_cap_portrait_deadline_and_wound_epilogue()
    {
        // Regression for #165.4 baseline bug: singular "1 day" vs plural "N days" across Captain's record & Ship's papers
        var med = New(Specialty.Medicine, portrait: 2);
        var ctrl = New(Specialty.Gunnery, portrait: 2);
        StageDate(med, new DateOnly(1690, 12, 31));
        StageDate(ctrl, new DateOnly(1691, 1, 1));
        med.State.Wound = 1.0; // Ceil(1 / 1.33) = 1
        ctrl.State.Wound = 1.0; // Ceil(1 / 1.00) = 1
        Assert.Equal(1, med.WoundDays);
        Assert.Equal(1, ctrl.WoundDays);
        Assert.Contains("About 1 day to recover", med.WoundStatusText);
        Assert.DoesNotContain("1 days", med.WoundStatusText);
        Assert.Contains("1 more day to recover", med.PapersWoundText);
        Assert.DoesNotContain("1 more days", med.PapersWoundText);
        Assert.Contains("About 1 day to recover", ctrl.WoundStatusText);
        Assert.DoesNotContain("1 days", ctrl.WoundStatusText);

        // Negative control: 2+ days uses plural "days" and 0 days uses Fit for duty
        ctrl.State.Wound = 2.0;
        Assert.Equal(2, ctrl.WoundDays);
        Assert.Contains("About 2 days to recover", ctrl.WoundStatusText);
        Assert.Contains("2 more days to recover", ctrl.PapersWoundText);
        ctrl.State.Wound = 0;
        Assert.Equal("Fit for duty · You can lead boardings in person.", ctrl.WoundStatusText);
        Assert.Equal("", ctrl.PapersWoundText);

        // Exact 45-point injury care table (control vs Medicine across no care, Surgeon, tier 1, tier 2 medicine)
        (int Control, int Medicine)[] expectedDays = [(45, 34), (30, 23), (24, 19), (20, 16)];
        for (var stage = 0; stage < expectedDays.Length; stage++)
        {
            var a = New(Specialty.None);
            var b = New(Specialty.Medicine);
            foreach (var c in new[] { a, b })
            {
                if (stage >= 1) OfficerTests.Hire(c, Job.Surgeon);
                if (stage == 2) c.State.Equipment[Gear.Medicine] = 1;
                if (stage == 3) c.State.Equipment[Gear.Medicine] = 2;
                c.State.Wound = 45;
            }
            Assert.Equal(expectedDays[stage], (a.WoundDays, b.WoundDays));
        }

        // Boarding casualty reduction with Medicine (with and without Surgeon)
        var boardCtrl = New(Specialty.None);
        var boardMed = New(Specialty.Medicine);
        boardCtrl.Player.Fit(crew: 50);
        boardMed.Player.Fit(crew: 50);
        boardCtrl.BoardingLosses(12, "in test boarding");
        boardMed.BoardingLosses(12, "in test boarding");
        Assert.True(boardMed.Player.Crew > boardCtrl.Player.Crew);

        // Age 20 -> 21 at year boundary, capped at 52, unchanged portrait, shared career deadline across all specialties
        Assert.Equal(20, med.Age);
        med.Pass(1);
        Assert.Equal(new DateOnly(1691, 1, 1), med.Date);
        Assert.Equal(21, med.Age);
        Assert.Equal(2, med.State.Profile.Portrait);
        foreach (var spec in Enum.GetValues<Specialty>())
        {
            var cap = New(spec);
            Assert.Equal(med.World.DayLimit, cap.World.DayLimit);
            Assert.Equal(new DateOnly(1722, 12, 31), Career.LastDayFor(cap.StartYear));
        }

        // Unresolved wound vs healed wound in retirement epilogue + 52 age cap
        var woundedRetire = New(Specialty.Medicine, portrait: 2);
        StageDate(woundedRetire, new DateOnly(1722, 12, 31));
        Assert.Equal(52, woundedRetire.Age);
        woundedRetire.State.Wound = 10;
        woundedRetire.Company.Chest = 1000;
        Assert.True(woundedRetire.Retire().Done);
        Assert.Contains(woundedRetire.Epilogue!.Lines, l => l.Contains("still recovering"));
        Assert.Equal(2, Reopen(woundedRetire).State.Profile.Portrait);

        // Negative control: healed wound does NOT report unresolved recovery in epilogue
        var healedRetire = New(Specialty.Medicine, portrait: 2);
        healedRetire.State.Wound = 0;
        healedRetire.Company.Chest = 1000;
        Assert.True(healedRetire.Retire().Done);
        Assert.DoesNotContain(healedRetire.Epilogue!.Lines, l => l.Contains("still recovering"));
    }

    [Fact]
    public void Issue165_5_Charm_reconciles_76_vs_95_gift_quote_plus_1_20_recruiting_buy_margin_and_strained_trade()
    {
        var charm = New(Specialty.Charm, nation: Nation.France, seed: 7);
        var gunnery = New(Specialty.Gunnery, nation: Nation.France, seed: 7);
        var vale = GameData.Rules.Data.Partners.Single(p => p.Id == "vale");

        // Recruitment 1.20x factor
        Assert.Equal(1.20, charm.RecruitingAppeal / gunnery.RecruitingAppeal, 6);
        Assert.True(charm.Willing > gunnery.Willing);

        // Improved buying margin on goods
        Assert.True(charm.BuyPrice("tortuga", Good.Sugar) < gunnery.BuyPrice("tortuga", Good.Sugar));

        // Regression for #165.5 baseline bug: Mara Vale Confidant helper text agrees with 76-peso Charm button & debit
        foreach (var c in new[] { charm, gunnery })
        {
            Assert.True(c.ChoosePartner(vale, "meet").Done);
            Assert.True(c.ChoosePartner(vale, "private").Done);
        }
        Assert.Equal(76, charm.PartnerGiftCost(vale));
        Assert.Equal("A useful gift · Brass dividers (76 pesos) · Charm discount", charm.PartnerGiftHint(vale));
        Assert.DoesNotContain("95", charm.PartnerGiftHint(vale));
        Assert.Contains("76 pesos", charm.PartnerChoices(vale).Single(a => a.Key == "gift").Text);

        // Negative control: Gunnery preserves 95 pesos across helper, button, and debit
        Assert.Equal(95, gunnery.PartnerGiftCost(vale));
        Assert.Equal("A useful gift · Brass dividers (95 pesos)", gunnery.PartnerGiftHint(vale));
        Assert.Contains("95 pesos", gunnery.PartnerChoices(vale).Single(a => a.Key == "gift").Text);

        // Purchase debits exact amount, offer disappears, gift persists across reload (750 -> 674 vs 655)
        var charmBefore = charm.Purse;
        var gunBefore = gunnery.Purse;
        Assert.True(charm.ChoosePartner(vale, "gift").Done);
        Assert.True(gunnery.ChoosePartner(vale, "gift").Done);
        var charmLoaded = Reopen(charm);
        var gunLoaded = Reopen(gunnery);
        Assert.Equal(charmBefore - 76, charmLoaded.Purse, 6);
        Assert.Equal(gunBefore - 95, gunLoaded.Purse, 6);
        Assert.DoesNotContain(charmLoaded.PartnerChoices(vale), a => a.Key == "gift");
        Assert.DoesNotContain(gunLoaded.PartnerChoices(vale), a => a.Key == "gift");
        Assert.True(charmLoaded.PartnerRecord(vale)!.Gift);
        Assert.True(gunLoaded.PartnerRecord(vale)!.Gift);

        // Eligible trade permitted under strained standing (-20, heat < 15), blocked for Gunnery & blocked for Charm at -25 / heat 15
        Assert.True(NationTests.Call(charm, "portRoyal").Done);
        Assert.True(NationTests.Call(gunnery, "portRoyal").Done);
        charm.State.Standing[Nation.England] = -20;
        gunnery.State.Standing[Nation.England] = -20;
        Assert.Null(charm.MerchantRefusal("portRoyal"));
        Assert.Contains("charm", charm.MerchantTerms("portRoyal"), StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(gunnery.MerchantRefusal("portRoyal"));
        Assert.True(charm.Buy(Good.Provisions, 1).Done);
        Assert.False(gunnery.Buy(Good.Provisions, 1).Done);

        // Negative control: Charm is still blocked when standing hits -25 or heat hits 15
        charm.State.Standing[Nation.England] = -25;
        Assert.NotNull(charm.MerchantRefusal("portRoyal"));
        charm.State.Standing[Nation.England] = -20;
        charm.State.Ports["portRoyal"].Heat = 15;
        Assert.NotNull(charm.MerchantRefusal("portRoyal"));
    }

    // -------------------------------------------------------------------------
    // Issue #166: Payout, refit, and final settlement (CAR-013..020, CAR-043..044)
    // -------------------------------------------------------------------------

    [Fact]
    public void Issue166_1_Division_and_voluntary_retirement_eligibility_across_port_settlement_haven_and_hideout()
    {
        // First voyage empty chest communicates both eligibility blocks
        var port = New();
        Assert.Contains("less than one peso", port.CannotDivide(port.Forecast()));
        Assert.Contains("first voyage", port.CannotRetire());

        // One-peso chest opens division in port
        port.Company.Chest = 1;
        Assert.Null(port.CannotDivide(port.Forecast()));

        // Completed voyage permits voluntary retirement with an empty chest
        Assert.True(port.Divide().Done);
        Assert.Equal(0, port.Company.Chest);
        Assert.NotNull(port.CannotDivide(port.Forecast()));
        Assert.Null(port.CannotRetire());

        // Minor European settlement, minor haven, and hideout all accept 1 peso; Mission/Village do not
        foreach (var kind in new[] { SettlementKind.European, SettlementKind.Haven })
        {
            var c = New();
            Assert.True(c.LeavePort().Done);
            var site = c.Settlements.First(s => s.Kind == kind);
            c.Player.MoveTo(c.Rules.Chart.Aim(site.Mark), 0, 0);
            Assert.True(c.VisitSettlement(site).Done);
            Assert.NotNull(c.CannotDivide(c.Forecast()));
            c.Company.Chest = 1;
            Assert.Null(c.CannotDivide(c.Forecast()));
            Assert.True(c.Divide().Done);
            Assert.Equal(0, c.Company.Chest);
            Assert.Null(c.CannotRetire());
        }

        // Hideout accepts 1 peso for division AND empty-chest retirement after completed voyage
        var coveCareer = New();
        coveCareer.Company.Fortune = 50_000;
        Assert.True(coveCareer.LeavePort().Done);
        var cove = Career.Coves[0];
        coveCareer.Player.MoveTo(coveCareer.Rules.Chart.Aim(cove.Mark), 0, 0);
        Assert.True(coveCareer.FoundHideout(cove).Done);
        Assert.NotNull(coveCareer.CannotDivide(coveCareer.Forecast()));
        Assert.NotNull(coveCareer.CannotRetire());
        coveCareer.Company.Chest = 1;
        Assert.Null(coveCareer.CannotDivide(coveCareer.Forecast()));
        Assert.True(coveCareer.Divide().Done);
        Assert.Equal(0, coveCareer.Company.Chest);
        Assert.NotNull(coveCareer.CannotDivide(coveCareer.Forecast()));
        Assert.Null(coveCareer.CannotRetire());
        Assert.True(coveCareer.Retire().Done);

        // Negative control: Mission cannot open division even with gold
        var missionCareer = New();
        missionCareer.Company.Chest = 500;
        Assert.True(missionCareer.LeavePort().Done);
        var mission = missionCareer.Settlements.First(s => s.Kind == SettlementKind.Mission);
        missionCareer.Player.MoveTo(missionCareer.Rules.Chart.Aim(mission.Mark), 0, 0);
        Assert.True(missionCareer.VisitSettlement(mission).Done);
        Assert.NotNull(missionCareer.CannotDivide(missionCareer.Forecast()));
    }

    [Fact]
    public void Issue166_2_Twelve_thousand_cash_chest_pays_3000_at_all_presets_and_reconciles_75_percent_lock_and_400_reserve()
    {
        foreach (var preset in Enum.GetValues<Difficulty>())
        {
            var c = New(difficulty: preset);
            c.Company.Fortune = 750;
            c.Company.Chest = 12_000;
            var forecast = c.Forecast();
            Assert.Equal(3_000, forecast.Yours, 6);
            Assert.Equal(2_250, c.ProtectedDivisionGain(forecast.Yours), 6); // default 75%
            var explanation = c.ProtectedDivisionExplanation(forecast.Yours);
            Assert.Contains("75%", explanation);
            Assert.Contains("2,250", explanation);
            Assert.Contains("3,750", explanation);
            Assert.True(c.Divide().Done);
            Assert.Equal(3_750, c.Company.Fortune, 6);
            Assert.Equal(2_250, c.ProtectedSavings, 6);
            Assert.Equal(1_500, c.SpendableFortune, 6);
        }

        // Reduced lock to retain up to 400 spendable pesos
        var tight = New();
        tight.Company.Fortune = 150;
        tight.Company.Chest = 1_200; // cut = 300; default 75% = 225; reduced to 50 so 150+250 = 400 spendable
        Assert.Equal(50, tight.ProtectedDivisionGain(300));
        var reducedText = tight.ProtectedDivisionExplanation(300);
        Assert.Contains("reduced to 50", reducedText);
        Assert.Contains("400 spendable", reducedText);
        Assert.True(tight.Divide().Done);
        Assert.Equal((50.0, 400.0, 450.0), (tight.ProtectedSavings, tight.SpendableFortune, tight.Company.Fortune));

        // Negative control: when spendable + cut <= 400, 0 locks
        var broke = New();
        broke.Company.Fortune = 100;
        broke.Company.Chest = 800; // cut = 200; total = 300 <= 400
        Assert.Equal(0, broke.ProtectedDivisionGain(200));
        Assert.True(broke.Divide().Done);
        Assert.Equal((0.0, 300.0), (broke.ProtectedSavings, broke.SpendableFortune));
    }

    [Fact]
    public void Issue166_3_Preview_and_settled_division_agree_on_prizes_cargo_60_percent_and_peak_80_shares()
    {
        var c = New();
        OfficerTests.Hire(c, Job.Quartermaster);
        OfficerTests.Hire(c, Job.Boatswain);
        var skipper = c.State.Officers.Single(o => o.Job == Job.Boatswain);
        var qm = c.State.Officers.Single(o => o.Job == Job.Quartermaster);
        c.Company.Chest = 12_000;
        c.State.Hideout.Mark = Career.Coves[0].Mark;
        c.State.Hideout.Storehouse = 2;
        c.State.Hideout.Gold = 500;
        c.State.Hideout.Dock = 2;
        c.State.Hideout.Berths.Add(new Prize { Name = "Berthed Hull", Kind = "sloop", Hull = 1, Sails = 1, Guns = 8, Ship = -1, Crew = 0 });
        c.State.Prizes.Add(new Prize { Name = "Unsold Sloop", Kind = "sloop", Hull = .8, Sails = .8, Guns = 8, Ship = -1 });
        c.State.Prizes.Add(new Prize { Name = "Escort Brig", Kind = "brigantine", Hull = .9, Sails = .9, Guns = 12, Ship = -1, Captain = skipper.Id, Crew = 20 });
        c.Company.Cargo[Good.Provisions] = 2;
        c.Company.Cargo[Good.Sugar] = 10;
        c.Player.Fit(crew: 40);
        c.Company.Shares = 80; // Fell from 80 peak shares to 40 aboard

        var uncommandedValue = c.Fetches(c.State.Prizes[0]);
        var sugarLiquidation = Math.Round(10 * GameData.Rules.Data.Goods[Good.Sugar].Price * .60);
        var gross = uncommandedValue + sugarLiquidation;
        var expectedQmBonus = Math.Round(gross * (.04 + .02 * qm.Skill));
        var forecast = c.Forecast();
        var assets = c.DivisionAssets();

        Assert.Equal(gross + expectedQmBonus, forecast.Extra, 6);
        Assert.Equal(forecast.Extra, assets.Sum(a => a.Proceeds), 6);
        Assert.Contains(assets, a => a is { Name: "Unsold Sloop", Disposition: "sold" } && a.Proceeds == uncommandedValue);
        Assert.Contains(assets, a => a is { Name: "Escort Brig", Disposition: "retained with her captain", Proceeds: 0 });
        Assert.Contains(assets, a => a is { Name: "Berthed Hull", Disposition: "retained at the hideout", Proceeds: 0 });
        Assert.Contains(assets, a => a.Name.Contains("provisions") && a.Disposition == "retained aboard" && a.Proceeds == 0);
        Assert.Equal((12_500 + forecast.Extra) * .75 / 80, forecast.Each, 6);

        // Negative control: same company at 40 peak shares would pay double per share
        var fortyShare = Reopen(c);
        fortyShare.Company.Shares = 40;
        Assert.Equal(forecast.Each * 2, fortyShare.Forecast().Each, 6);

        Assert.True(c.Divide().Done);
        Assert.Single(c.State.Prizes);
        Assert.Equal("Escort Brig", c.State.Prizes[0].Name);
        Assert.Single(c.State.Hideout.Berths);
        Assert.Equal(0, c.Company.Cargo[Good.Sugar]);
        Assert.True(c.Company.Cargo[Good.Provisions] >= 3);
        Assert.Equal(0, c.State.Hideout.Gold);
    }

    [Fact]
    public void Issue166_4_Refit_advances_120_days_restores_flagship_and_matches_normal_passage_on_scheduled_transitions()
    {
        // Ordinary continuation checks
        var refit = New();
        refit.Company.Fortune = 800;
        refit.Company.Chest = 4_000;
        refit.State.Hideout.Gold = 250;
        refit.Company.Cargo[Good.Provisions] = 1;
        refit.Player.Fit(hull: .45, sails: .55);
        var beforeDate = refit.Date;
        Assert.True(refit.Divide().Done);
        Assert.Equal(beforeDate.AddDays(120), refit.Date);
        Assert.Equal(1.0, refit.Player.Hull, 6);
        Assert.Equal(1.0, refit.Player.Sails, 6);
        Assert.True(refit.Company.Cargo[Good.Provisions] >= 3);
        Assert.Equal(0, refit.Company.Chest);
        Assert.Equal(0, refit.State.Hideout.Gold);
        Assert.True(refit.SpendableFortune >= 800);

        // Scheduled world transition comparison: Port Royal earthquake (1692-06-07) during refit vs normal Pass(120)
        var viaRefit = New(seed: 11);
        var viaPass = New(seed: 11);
        var preQuake = new DateOnly(1692, 5, 1);
        StageDate(viaRefit, preQuake);
        StageDate(viaPass, preQuake);
        viaRefit.Company.Chest = 2_000;
        Assert.True(viaRefit.Divide().Done);
        viaPass.Pass(120);
        Assert.Equal(viaPass.Date, viaRefit.Date);
        Assert.NotNull(viaRefit.State.EarthquakeWreck);
        Assert.NotNull(viaPass.State.EarthquakeWreck);
        Assert.Equal(viaPass.State.History, viaRefit.State.History);

        // Negative control: refit ending before 1692-06-07 does NOT trigger the earthquake early
        var early = New(seed: 11);
        StageDate(early, new DateOnly(1691, 12, 1));
        early.Company.Chest = 2_000;
        Assert.True(early.Divide().Done);
        Assert.Null(early.State.EarthquakeWreck);
    }

    [Fact]
    public void Issue166_5_Difficulty_suggestions_at_exact_1_5x_and_0_6x_and_free_record_choice()
    {
        var c = New(difficulty: Difficulty.AbleSeaman);
        var sample = c.Forecast() with { Chest = 10_000, Expected = 50 };

        // Exact 1.5x -> step up; just below -> null; exact 0.6x -> null; below 0.6x -> step down
        Assert.Equal(Difficulty.SeaDog, c.SuggestedDifficulty(sample with { Each = 75 }));
        Assert.Null(c.SuggestedDifficulty(sample with { Each = 74.99 }));
        Assert.Null(c.SuggestedDifficulty(sample with { Each = 30 }));
        Assert.Equal(Difficulty.Landsman, c.SuggestedDifficulty(sample with { Each = 29.99 }));

        // Endpoint clamping at Landsman and Terror
        Assert.True(c.ChangeDifficulty(Difficulty.Landsman).Done);
        Assert.Null(c.SuggestedDifficulty(sample with { Each = 10 }));
        Assert.Equal(Difficulty.AbleSeaman, c.SuggestedDifficulty(sample with { Each = 75 }));

        Assert.True(c.ChangeDifficulty(Difficulty.Terror).Done);
        Assert.Null(c.SuggestedDifficulty(sample with { Each = 75 }));
        Assert.Equal(Difficulty.SeaDog, c.SuggestedDifficulty(sample with { Each = 29.99 }));
        Assert.Equal(Difficulty.Terror, Reopen(c).State.Difficulty);

        // Negative control: cannot change difficulty during an active encounter
        Assert.True(c.LeavePort().Done);
        var foe = StageEnemy(c);
        c.Step(new Command.Engage(foe.Id, WithGunfire: false));
        Assert.False(c.CanSave);
        Assert.False(c.ChangeDifficulty(Difficulty.Landsman).Done);
        Assert.Equal(Difficulty.Terror, c.State.Difficulty);
    }

    [Fact]
    public void Issue166_6_Deadline_seals_after_scene_caps_refit_applies_location_rule_once_and_communicates_rule()
    {
        // Pre-expiry location rule text communicates ashore vs at-sea liquidation
        var c = New();
        Assert.Contains("ashore", c.DeadlineSettlementRule, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("at sea", c.DeadlineSettlementRule, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("unsold", c.DeadlineSettlementRule, StringComparison.OrdinalIgnoreCase);

        // Refit crossing deadline caps date at 31 Dec 1722 and applies cut exactly once
        var refitCross = New();
        StageDate(refitCross, new DateOnly(1722, 11, 1));
        Assert.True(refitCross.RefitReachesDeadline);
        Assert.Equal(new DateOnly(1722, 12, 31), refitCross.NextVoyageDate);
        refitCross.Company.Chest = 8_000;
        var fortuneBefore = refitCross.Company.Fortune;
        Assert.True(refitCross.Divide().Done);
        Assert.True(refitCross.Retired);
        Assert.Equal(new DateOnly(1722, 12, 31), refitCross.Date);
        Assert.Equal(fortuneBefore + 2_000, refitCross.Company.Fortune, 6);
        Assert.Equal(1, refitCross.State.Deeds.Voyages);

        // Matched ashore vs at-sea auto-expiry comparison
        var ashore = New();
        ashore.Company.Chest = 12_000;
        ashore.Company.Cargo[Good.Sugar] = 10;
        ashore.State.Prizes.Add(new Prize { Name = "Late Sloop", Kind = "sloop", Hull = .8, Sails = .8, Guns = 8, Ship = -1 });
        var afloat = Reopen(ashore);
        Assert.True(afloat.LeavePort().Done);
        var ashoreBefore = ashore.Company.Fortune;
        var afloatBefore = afloat.Company.Fortune;
        foreach (var end in new[] { ashore, afloat })
        {
            end.World.Skip(end.World.DayLimit - end.Day);
            end.State.Calendar = (long)end.Day;
            end.State.Moved = end.Day;
            Assert.True(end.FinishIfDue());
        }
        Assert.True(ashore.Company.Fortune - ashoreBefore > afloat.Company.Fortune - afloatBefore);
        Assert.Equal(3_000, afloat.Company.Fortune - afloatBefore, 6);
        Assert.Equal(0, ashore.Company.Cargo[Good.Sugar]);
        Assert.Equal(10, afloat.Company.Cargo[Good.Sugar]);
        Assert.Empty(ashore.State.Prizes);
        Assert.Single(afloat.State.Prizes);

        // Negative control: calling FinishIfDue again never pays a second cut
        var sealedFortune = ashore.Company.Fortune;
        Assert.True(ashore.FinishIfDue());
        Assert.Equal(sealedFortune, ashore.Company.Fortune, 6);
        Assert.Equal(1, ashore.State.Deeds.Voyages);
    }

    // -------------------------------------------------------------------------
    // Issue #167: Fame ledger & first fame milestone (CAR-022..026, CAR-045)
    // -------------------------------------------------------------------------

    [Fact]
    public void Issue167_1_Seven_sources_100_base_pool_multipliers_and_peak_retention_after_losses()
    {
        var c = New(difficulty: Difficulty.Landsman);
        Assert.Equal(7, c.Fame.Count);
        Assert.Equal(100, c.Fame.Sum(l => l.Weight));

        // Earn peak on Landsman (x0.75), switch to Terror (x1.5), earn second peak
        c.Company.Fortune += 3_000; // 2 base -> 1.5 earned
        Assert.Equal(1.5, c.Fame.Single(l => l.Source == "Wealth").Earned, 6);
        Assert.True(c.ChangeDifficulty(Difficulty.Terror).Done);
        Assert.Equal(1.5, c.Fame.Single(l => l.Source == "Wealth").Earned, 6);
        c.Company.Fortune += 3_000; // +2 base -> +3.0 earned = 4.5 total
        Assert.Equal(4.5, c.Fame.Single(l => l.Source == "Wealth").Earned, 6);

        // Negative control: losing fortune, rank, and betraying partner and returning to peak leaves earned total intact
        c.With(Nation.England).Rank = 2; // 5 base * 1.5 = 7.5
        Assert.Equal(7.5, c.Fame.Single(l => l.Source == "Rank").Earned, 6);
        var vale = GameData.Rules.Data.Partners.Single(p => p.Id == "vale");
        c.State.Partners.Add(new Partner { Id = vale.Id, Relationship = Relationship.Confidant });
        var bondEarned = c.Fame.Single(l => l.Source == "Relationships and officers").Earned;
        Assert.True(bondEarned > 0);

        c.Company.Fortune = c.StartingFortune;
        c.With(Nation.England).Rank = 0;
        c.State.Partners[0].Betrayed = true;
        c.State.Partners[0].Relationship = Relationship.Estranged;
        c.Company.Fortune = c.StartingFortune + 6_000;
        c.With(Nation.England).Rank = 2;
        Assert.Equal(4.5, c.Fame.Single(l => l.Source == "Wealth").Earned, 6);
        Assert.Equal(7.5, c.Fame.Single(l => l.Source == "Rank").Earned, 6);
        Assert.Equal(bondEarned, c.Fame.Single(l => l.Source == "Relationships and officers").Earned, 6);
    }

    [Fact]
    public void Issue167_2_Wealth_progress_and_second_crown_equal_rank_adds_land_to_wealth_not_rank()
    {
        var c = New(nation: Nation.England, homePort: true);
        Assert.Equal(0, c.Fame.Single(l => l.Source == "Wealth").Earned, 6);

        c.State.Standing[Nation.England] = 25;
        Assert.True(c.AcceptHonour().Done);
        Assert.True(c.AcceptHonour().Done); // Captain: rank 2, 50 acres = 1,000 pesos wealth progress
        var wealthAfterFirst = c.Fame.Single(l => l.Source == "Wealth").Earned;
        var rankAfterFirst = c.Fame.Single(l => l.Source == "Rank").Earned;
        Assert.Equal(5.0, rankAfterFirst, 6);
        Assert.Equal(1_000.0 / 30_000 * 20, wealthAfterFirst, 6);

        // Second crown of equal rank (Spain Captain): Rank fame stays 5.0 while +50 acres feeds Wealth (minus 250-peso second letter fee)
        Assert.True(NationTests.Call(c, "havana").Done);
        c.State.Standing[Nation.Spain] = 25;
        var letterFee = c.LetterPrice(Nation.Spain);
        Assert.True(c.AcceptHonour().Done);
        Assert.True(c.AcceptHonour().Done);
        Assert.Equal(rankAfterFirst, c.Fame.Single(l => l.Source == "Rank").Earned, 6);
        Assert.Equal(100, c.TotalLandAcres);
        Assert.Equal((2_000.0 - letterFee) / 30_000 * 20, c.Fame.Single(l => l.Source == "Wealth").Earned, 6);
        c.Company.Fortune += letterFee; // Restore starting cash so 100 acres alone = 2,000 pesos progress
        Assert.Equal(2_000.0 / 30_000 * 20, c.Fame.Single(l => l.Source == "Wealth").Earned, 6);

        // Wealth explanation clearly reports combined progress and 20 pesos/acre
        var explain = c.ExplainFame()[0];
        Assert.Contains("2,000 of 30,000", explain.Current);
        Assert.Contains("20 pesos per acre", explain.Current);

        // Negative control: combined cash + land beyond 30,000 caps Wealth at 20 base points
        c.Company.Fortune = c.StartingFortune + 50_000;
        Assert.Equal(20.0, c.Fame.Single(l => l.Source == "Wealth").Earned, 6);
    }

    [Fact]
    public void Issue167_3_Distinct_rivals_cap_at_five_and_lost_city_adds_two_finds_distinguished_from_regular_cache()
    {
        var c = New();
        var historical = c.Rules.Data.Rivals.Cast.Where(kv => kv.Value.History).Take(6).ToArray();
        var first = c.State.Rivals.FirstOrDefault(r => r.Id == historical[0].Key)
            ?? new Rival { Id = historical[0].Key, Home = historical[0].Value.Home };
        if (!c.State.Rivals.Contains(first)) c.State.Rivals.Add(first);

        // Qualifying deal credits rival once; second outcome (alliance) on same rival leaves distinct count unchanged
        first.Encounters.Dealt = true;
        Assert.Equal(3.0, c.Fame.Single(l => l.Source == "Rivals").Earned, 6);
        first.Encounters.Allied = true;
        Assert.Single(c.State.Fame.SettledCaptains);
        Assert.Equal(3.0, c.Fame.Single(l => l.Source == "Rivals").Earned, 6);

        // Five distinct rivals fill the 15-point base source; 6th stays capped
        for (var i = 1; i < historical.Length; i++)
        {
            var r = c.State.Rivals.FirstOrDefault(x => x.Id == historical[i].Key)
                ?? new Rival { Id = historical[i].Key, Home = historical[i].Value.Home };
            if (!c.State.Rivals.Contains(r)) c.State.Rivals.Add(r);
            r.Encounters.Allied = true;
            _ = c.Fame;
        }
        Assert.Equal(15.0, c.Fame.Single(l => l.Source == "Rivals").Earned, 6);

        // Treasure vs Lost City: regular cache = 1 find, Lost City = 2 finds, distinguishable in ExplainFame
        var tc = New();
        tc.State.RivalCaches[0].Hunt.Solved = true;
        var afterCache = tc.Fame.Single(l => l.Source == "Treasure and legends").Earned;
        tc.State.LostCities[0].Discovered = true;
        var afterCity = tc.Fame.Single(l => l.Source == "Treasure and legends").Earned;
        Assert.Equal(afterCache * 3, afterCity, 6); // 1 + 2 = 3 finds
        var treasureBreakdown = tc.ExplainFame().Single(e => e.Line.Source == "Treasure and legends");
        Assert.Contains("1 rival caches", treasureBreakdown.Current);
        Assert.Contains("1 Lost Cities", treasureBreakdown.Current);

        // Negative control: shared treasure source caps at 10 base points
        foreach (var h in tc.State.Treasures) h.Solved = true;
        foreach (var city in tc.State.LostCities) city.Discovered = true;
        Assert.Equal(10.0, tc.Fame.Single(l => l.Source == "Treasure and legends").Earned, 6);
    }

    [Fact]
    public void Issue167_4_Isolated_story_companions_officer_quests_and_hideout_advance_only_their_own_source()
    {
        // Story page + verdict
        var story = New();
        Assert.True(story.OpenAccount().Done);
        StageAccountPage(story, Subscriber.Insurer, SubscriberVerdict.Expose);
        Assert.True(story.Fame.Single(l => l.Source == "Main story").Earned > 0);
        Assert.Equal(0, story.Fame.Single(l => l.Source == "Hideout").Earned);
        foreach (var id in Enum.GetValues<Subscriber>()) StageAccountPage(story, id, SubscriberVerdict.Expose);
        story.State.Account.Identified = true;
        Assert.True(story.SettleAccount(AccountEnding.Pardon).Done);
        Assert.Equal(20.0, story.Fame.Single(l => l.Source == "Main story").Earned, 6);

        // Relationships & up to 3 officer quests (negative control: 4th quest does not exceed 5 base, betrayed = 0)
        var comp = New();
        var vale = GameData.Rules.Data.Partners.Single(p => p.Id == "vale");
        comp.State.Partners.Add(new Partner { Id = vale.Id, Relationship = Relationship.Married, Betrayed = true });
        Assert.Equal(0, comp.Fame.Single(l => l.Source == "Relationships and officers").Earned, 6);
        comp.State.Partners[0].Betrayed = false;
        Assert.Equal(5.0, comp.Fame.Single(l => l.Source == "Relationships and officers").Earned, 6);
        for (var i = 0; i < 4; i++)
            comp.State.Officers.Add(new Officer { Id = $"o{i}", Name = $"Officer {i}", Job = (Job)i, Temperament = default, Quest = OfficerQuest.Fulfilled });
        Assert.Equal(10.0, comp.Fame.Single(l => l.Source == "Relationships and officers").Earned, 6);

        // Hideout founding + building upgrade advances only Hideout source
        var hideout = New();
        hideout.Company.Fortune = 50_000;
        Assert.True(hideout.LeavePort().Done);
        var cove = Career.Coves[0];
        hideout.Player.MoveTo(hideout.Rules.Chart.Aim(cove.Mark), 0, 0);
        Assert.True(hideout.FoundHideout(cove).Done);
        var founded = hideout.Fame.Single(l => l.Source == "Hideout").Earned;
        Assert.Equal(10.0 / 16.0, founded, 6);
        Assert.True(hideout.UpgradeHideout(HideoutBuilding.Dock).Done);
        Assert.Equal(20.0 / 16.0, hideout.Fame.Single(l => l.Source == "Hideout").Earned, 6);
        Assert.Equal(0, hideout.Fame.Single(l => l.Source == "Main story").Earned);
    }

    [Fact]
    public void Issue167_5_First_fame_milestone_triggers_once_on_landsman_and_higher_presets_persists_and_never_replays()
    {
        // Landsman first positive gain (fractional +0.75) survives save/reload while unconsumed, then triggers once and never replays
        var landsman = New(difficulty: Difficulty.Landsman);
        Assert.False(landsman.State.Fame.FirstMilestoneNoted);
        Assert.Null(landsman.PendingFameMilestone);
        landsman.Company.Fortune += 1_500; // +1 base * 0.75 = +0.75
        _ = landsman.Fame;
        Assert.NotNull(landsman.PendingFameMilestone);

        // Save/reload before presentation (e.g. port autosave while sheets are open) preserves the pending notice
        var unseenReloaded = Reopen(landsman);
        Assert.True(unseenReloaded.State.Fame.FirstMilestoneNoted);
        Assert.NotNull(unseenReloaded.PendingFameMilestone);
        var first = unseenReloaded.ConsumeFameMilestone();
        Assert.NotNull(first);
        Assert.Equal("Wealth", first!.Source);
        Assert.Equal(0.75, first.Gained, 6);
        Assert.Contains("Captain’s record", first.Message);
        Assert.Contains("Landsman", first.Message);
        Assert.Equal(1, unseenReloaded.Log.Count(l => l.Text.StartsWith("First fame earned:")));

        // Once consumed and saved, reload clears the notice and never replays on later gains
        var reloaded = Reopen(unseenReloaded);
        Assert.True(reloaded.State.Fame.FirstMilestoneNoted);
        Assert.Null(reloaded.PendingFameMilestone);
        reloaded.Company.Fortune += 1_500; // crosses integer boundary 0 -> 1
        _ = reloaded.Fame;
        Assert.Null(reloaded.ConsumeFameMilestone());
        Assert.Equal(1, (int)reloaded.EarnedFame);
        Assert.Equal(1, reloaded.Log.Count(l => l.Text.StartsWith("First fame earned:")));

        // Higher preset (Sea Dog) also preserves unconsumed promotion notice across reload, then advances integer fame silently
        var seaDog = New(difficulty: Difficulty.SeaDog, nation: Nation.England, homePort: true);
        seaDog.State.Standing[Nation.England] = 10;
        Assert.True(seaDog.AcceptHonour().Done);
        var seaDogReloaded = Reopen(seaDog);
        var seaDogFirst = seaDogReloaded.ConsumeFameMilestone();
        Assert.NotNull(seaDogFirst);
        Assert.Equal("Rank", seaDogFirst!.Source);
        Assert.Contains("Sea Dog", seaDogFirst.Message);
        Assert.Contains("Captain’s record", seaDogFirst.Message);
        seaDogReloaded.State.Standing[Nation.England] = 25;
        Assert.True(seaDogReloaded.AcceptHonour().Done);
        Assert.Null(seaDogReloaded.ConsumeFameMilestone());
        Assert.True((int)seaDogReloaded.EarnedFame > (int)seaDogFirst.Total);
        Assert.Equal(1, seaDogReloaded.Log.Count(l => l.Text.StartsWith("First fame earned:")));

        // Negative controls: tampered saves claiming FirstMilestoneNoted=true with 0 fame or PendingMilestone without FirstMilestoneNoted are rejected
        var bad = New();
        var node = JsonNode.Parse(bad.Save())!.AsObject();
        node["career"]!["fame"]!["firstMilestoneNoted"] = true;
        Assert.Throws<DataFileException>(() => Career.Load(bad.Rules, node.ToJsonString(), "Invalid milestone flag"));

        var badPending = JsonNode.Parse(seaDog.Save())!.AsObject();
        badPending["career"]!["fame"]!["firstMilestoneNoted"] = false;
        Assert.Throws<DataFileException>(() => Career.Load(seaDog.Rules, badPending.ToJsonString(), "Pending milestone without flag"));
    }

    // -------------------------------------------------------------------------
    // Issue #168: Retirement epilogue (CAR-027..029, CAR-041..042, CAR-046..047)
    // -------------------------------------------------------------------------

    [Fact]
    public void Issue168_1_Occupations_for_ferry_hand_equal_fame_sources_wealth_70_investor_and_blackmail_broker()
    {
        // < 10 fame -> Ferry hand
        var ferry = New(portrait: 2);
        ferry.Company.Chest = 1_000;
        Assert.True(ferry.Retire().Done);
        Assert.Equal("Ferry hand", ferry.Epilogue!.Occupation);
        Assert.Equal(2, Reopen(ferry).State.Profile.Portrait);

        // Wealth-led < 70 -> Quayside merchant; Wealth-led >= 70 -> Shipping investor
        var merchant = New(difficulty: Difficulty.Terror);
        merchant.Company.Fortune = merchant.StartingFortune + 30_000; // 30 wealth fame
        merchant.With(Nation.England).Rank = 6; // 22.5 rank fame
        merchant.State.Hideout.Mark = Career.Coves[0].Mark;
        (merchant.State.Hideout.Dock, merchant.State.Hideout.Storehouse, merchant.State.Hideout.Tavern, merchant.State.Hideout.Lookout, merchant.State.Hideout.Battery) = (3, 3, 3, 3, 3); // 15 hideout -> total 67.5 (< 70)
        merchant.Company.Chest = 1_000;
        Assert.True(merchant.Retire().Done);
        Assert.True(merchant.Epilogue!.Score < 70);
        Assert.Equal("Quayside merchant", merchant.Epilogue.Occupation);

        var investor = New(difficulty: Difficulty.Terror);
        investor.Company.Fortune = investor.StartingFortune + 30_000; // 30 wealth fame
        investor.With(Nation.England).Rank = 6; // 22.5 rank
        investor.State.Hideout.Mark = Career.Coves[0].Mark;
        (investor.State.Hideout.Dock, investor.State.Hideout.Storehouse, investor.State.Hideout.Tavern, investor.State.Hideout.Lookout, investor.State.Hideout.Battery) = (3, 3, 3, 3, 3); // 15 hideout
        var vale = GameData.Rules.Data.Partners.Single(p => p.Id == "vale");
        investor.State.Partners.Add(new Partner { Id = vale.Id, Relationship = Relationship.Married }); // +7.5 -> total 75 (>= 70)
        investor.Company.Chest = 1_000;
        Assert.True(investor.Retire().Done);
        Assert.True(investor.Epilogue!.Score >= 70);
        Assert.Equal("Shipping investor", investor.Epilogue.Occupation);

        // Story-led with Blackmail -> Broker; Story-led with Pardon -> Seamen's advocate
        var broker = New();
        Assert.True(broker.OpenAccount().Done);
        foreach (var id in Enum.GetValues<Subscriber>()) StageAccountPage(broker, id, SubscriberVerdict.Blackmail);
        broker.State.Account.Identified = true;
        Assert.True(broker.SettleAccount(AccountEnding.Blackmail).Done);
        broker.Company.Chest = 1_000;
        Assert.True(broker.Retire().Done);
        Assert.Equal("Broker", broker.Epilogue!.Occupation);

        var advocate = New();
        Assert.True(advocate.OpenAccount().Done);
        foreach (var id in Enum.GetValues<Subscriber>()) StageAccountPage(advocate, id, SubscriberVerdict.Expose);
        advocate.State.Account.Identified = true;
        Assert.True(advocate.SettleAccount(AccountEnding.Pardon).Done);
        advocate.Company.Chest = 1_000;
        Assert.True(advocate.Retire().Done);
        Assert.Equal("Seamen’s advocate", advocate.Epilogue!.Occupation);

        // Equal total fame (15) with different strongest source -> different occupations (Harbour commissioner vs Convoy pilot)
        var byRank = New();
        byRank.With(Nation.England).Rank = 6; // 15 fame
        byRank.Company.Chest = 1;
        Assert.True(byRank.Retire().Done);
        var byRivals = New();
        foreach (var kv in byRivals.Rules.Data.Rivals.Cast.Where(kv => kv.Value.History).Take(5))
            byRivals.State.Fame.SettledCaptains.Add(kv.Key); // 15 fame
        byRivals.Company.Chest = 1;
        Assert.True(byRivals.Retire().Done);
        Assert.Equal(Math.Round(byRank.Epilogue!.Score, 1), Math.Round(byRivals.Epilogue!.Score, 1));
        Assert.Equal("Harbour commissioner", byRank.Epilogue.Occupation);
        Assert.Equal("Convoy pilot", byRivals.Epilogue.Occupation);
    }

    [Fact]
    public void Issue168_2_Residence_across_port_settlement_hideout_and_sea_plus_companion_priority_and_fallback()
    {
        // Minor settlement residence + spouse + up to 2 eligible officers (3rd eligible excluded)
        var minor = New();
        minor.Company.Fortune = 10_000;
        var vale = GameData.Rules.Data.Partners.Single(p => p.Id == "vale");
        minor.State.Partners.Add(new Partner { Id = vale.Id, Relationship = Relationship.Married, Helped = true });
        minor.State.MarriedOnce = vale.Id;
        for (var i = 0; i < 3; i++)
            minor.State.Officers.Add(new Officer { Id = $"off{i}", Name = $"Officer {i}", Job = (Job)i, Temperament = default, Loyalty = 80 - i * 5 });
        Assert.True(minor.LeavePort().Done);
        var site = minor.Settlements.First(s => s.Kind == SettlementKind.European);
        minor.Player.MoveTo(minor.Rules.Chart.Aim(site.Mark), 0, 0);
        Assert.True(minor.VisitSettlement(site).Done);
        minor.Company.Chest = 1_000;
        Assert.True(minor.Retire().Done);
        Assert.Equal(site.Name, minor.Epilogue!.Residence);
        Assert.Equal(3, minor.Epilogue.Companions!.Length); // spouse + max 2 officers
        Assert.Contains(minor.Epilogue.Companions, text => text.Contains("Mara Vale (spouse)"));

        // Negative control: disloyal officers (<50, unfulfilled quest) and betrayed partner fall back to veteran shipmates
        var lonely = New();
        lonely.State.Partners.Add(new Partner { Id = vale.Id, Relationship = Relationship.Estranged, Betrayed = true });
        lonely.State.Officers.Add(new Officer { Id = "low", Name = "Sulky Mate", Job = Job.Cook, Temperament = default, Loyalty = 30 });
        lonely.Company.Chest = 1_000;
        Assert.True(lonely.Retire().Done);
        Assert.Equal("Tortuga", lonely.Epilogue!.Residence);
        Assert.Equal($"veteran shipmates of the {lonely.State.Flagship}", Assert.Single(lonely.Epilogue.Companions!));

        // At-sea expiry uses nearest named place
        var atSea = New();
        Assert.True(atSea.LeavePort().Done);
        var nearest = atSea.Nearest(atSea.Player.Position);
        atSea.World.Skip(atSea.World.DayLimit);
        Assert.True(atSea.FinishIfDue());
        Assert.Equal(nearest, atSea.Epilogue!.Residence);
    }

    [Fact]
    public void Issue168_3_Dated_retirement_recaps_for_rivals_recoveries_promotions_and_weddings_with_ceremony_links()
    {
        var c = New(nation: Nation.England, homePort: true);
        c.Company.Fortune = 20_000;
        c.State.Standing[Nation.England] = 25;
        Assert.True(c.AcceptHonour().Done);
        Assert.True(c.AcceptHonour().Done);
        var promoDate = c.Date;

        // Rival victory milestone (dated)
        var rival = c.State.Rivals.First(r => c.Profile(r).History);
        rival.Encounters.Dealt = true;
        _ = c.Fame;
        var rivalDate = c.Date;

        // Treasure recovery (dated via SolvedDay, text-only with CeremonyId == null)
        c.Pass(5);
        var hunt = c.State.Treasures.First(t => !t.AtSea);
        Assert.True(c.MatchTreasure(hunt, hunt.Mark).Done);
        Assert.True(c.LeavePort().Done);
        c.Stand(c.Rules.Chart.Aim(hunt.Mark), 0);
        for (var i = 0; i < 9 && !hunt.Solved; i++)
            Assert.True(c.FollowExpedition(hunt, c.ExpeditionRoutes(hunt).First(r => !r.Searched).Index).Done);
        Assert.True(hunt.Solved);
        var recoveryDate = c.Date;

        // Wedding ceremony (dated + CeremonyId)
        var vale = GameData.Rules.Data.Partners.Single(p => p.Id == "vale");
        Assert.True(NationTests.Call(c, vale.Port).Done);
        c.Pass(12);
        c.State.Partners.Add(new Partner
        {
            Id = vale.Id, Relationship = Relationship.Courtship, Memory = vale.Preference,
            Favour = true, Gift = true, LetterPort = vale.Correspondent, LetterDue = c.Day - 10,
            LetterRead = true, CrisisStarts = c.Day - 2, Helped = true,
        });
        Assert.True(c.ChoosePartner(vale, "marry").Done);
        var weddingDate = c.Date;

        c.Company.Chest = 1_000;
        Assert.True(c.Retire().Done);
        var reloaded = Reopen(c);
        var recaps = reloaded.AchievementRecaps();

        var promo = recaps.Single(r => r.Category == "Rank & Estate");
        var rivalRecap = recaps.Single(r => r.Category == "Rivals");
        var recoveryRecap = recaps.Single(r => r.Category == "Treasures");
        var weddingRecap = recaps.Single(r => r.Category == "Romance" && r.Title.StartsWith("Married"));

        Assert.Equal(promoDate, promo.Date);
        Assert.NotNull(promo.CeremonyId);
        Assert.Equal(rivalDate, rivalRecap.Date);
        Assert.Null(rivalRecap.CeremonyId);
        Assert.Equal(recoveryDate, recoveryRecap.Date);
        Assert.Null(recoveryRecap.CeremonyId);
        Assert.Equal(weddingDate, weddingRecap.Date);
        Assert.NotNull(weddingRecap.CeremonyId);
        Assert.Contains(reloaded.Ceremonies, x => x.Id == weddingRecap.CeremonyId && x.Kind == CeremonyKind.Wedding);

        // Negative control: invalid SolvedDay > current Day is rejected on load
        var tampered = JsonNode.Parse(reloaded.Save())!.AsObject();
        tampered["career"]!["treasures"]![hunt.Id]!.AsObject()["solvedDay"] = reloaded.Day + 500;
        Assert.Throws<DataFileException>(() => Career.Load(reloaded.Rules, tampered.ToJsonString(), "Future recovery date"));
    }

    [Fact]
    public void Issue168_4_Equal_fame_and_occupation_pairs_distinguish_savings_crown_titles_and_rival_histories()
    {
        // Pair 1: Equal total fame (Wealth capped at 20), equal occupation (Quayside merchant), equal acreage (0), varying protected savings
        Career MakeSavingsCase(double protectedSavings)
        {
            var cap = New();
            cap.Company.Fortune = cap.StartingFortune + 40_000;
            cap.Company.ProtectedSavings = protectedSavings;
            cap.Company.Chest = 1;
            Assert.True(cap.Retire().Done);
            return cap;
        }
        var lowSavings = MakeSavingsCase(1_500);
        var midSavings = MakeSavingsCase(6_500);
        var highSavings = MakeSavingsCase(12_000);
        Assert.Equal(lowSavings.Epilogue!.Score, highSavings.Epilogue!.Score, 6);
        Assert.Equal(lowSavings.Epilogue.Occupation, highSavings.Epilogue.Occupation);
        Assert.Contains(lowSavings.Epilogue.Lines, l => l.Contains("modest lodgings"));
        Assert.Contains(midSavings.Epilogue!.Lines, l => l.Contains("comfortable house"));
        Assert.Contains(highSavings.Epilogue.Lines, l => l.Contains("grand household"));

        // Pair 2: Varying strongest crown title (Captain vs Knight vs Lieutenant-Governor) produces distinct influence text
        Career MakeRankCase(int rank)
        {
            var cap = New();
            cap.Company.Fortune = cap.StartingFortune + 30_000; // Wealth leads (20) so occupation is identical
            cap.With(Nation.England).Rank = rank;
            cap.Company.Chest = 1;
            Assert.True(cap.Retire().Done);
            return cap;
        }
        var junior = MakeRankCase(2);
        var senior = MakeRankCase(4);
        var top = MakeRankCase(6);
        Assert.Contains(junior.Epilogue!.Lines, l => l.Contains("Captain") && l.Contains("Officers along the quay"));
        Assert.Contains(senior.Epilogue!.Lines, l => l.Contains("Knight") && l.Contains("sought your counsel"));
        Assert.Contains(top.Epilogue!.Lines, l => l.Contains("Lieutenant-Governor") && l.Contains("governor’s council"));

        // Pair 3: Varying rival histories (1 dealt vs 3 dealt vs 5 dealt) produce distinct prose
        Career MakeRivalCase(int count, bool killed)
        {
            var cap = New();
            cap.Company.Fortune = cap.StartingFortune + 30_000;
            var historical = cap.Rules.Data.Rivals.Cast.Where(kv => kv.Value.History).Take(count).ToArray();
            foreach (var (id, prof) in historical)
            {
                var r = cap.State.Rivals.FirstOrDefault(x => x.Id == id);
                if (r is null) cap.State.Rivals.Add(r = new Rival { Id = id, Home = prof.Home });
                if (killed) r.Encounters.Killed = true; else r.Encounters.Dealt = true;
            }
            cap.Company.Chest = 1;
            Assert.True(cap.Retire().Done);
            return cap;
        }
        var oneDealt = MakeRivalCase(1, killed: false);
        var threeDealt = MakeRivalCase(3, killed: false);
        var fiveKilled = MakeRivalCase(5, killed: true);
        Assert.Contains(oneDealt.Epilogue!.Lines, l => l.Contains("remembered") && l.Contains("terms"));
        Assert.DoesNotContain(oneDealt.Epilogue.Lines, l => l.Contains("3 famous rivals"));
        Assert.Contains(threeDealt.Epilogue!.Lines, l => l.Contains("3 famous rivals"));
        Assert.Contains(fiveKilled.Epilogue!.Lines, l => l.Contains("defeated") && l.Contains("at the rail"));
        Assert.Contains(fiveKilled.Epilogue.Lines, l => l.Contains("5 famous captains"));
    }

    [Fact]
    public void Issue168_5_Good_Intent_missing_page_count_finished_verdict_witness_outcomes_and_assets()
    {
        // Unfinished with 4 missing pages vs 1 missing page vs 5/5 with no verdict
        var onePage = New();
        Assert.True(onePage.OpenAccount().Done);
        StageAccountPage(onePage, Subscriber.Insurer, SubscriberVerdict.Expose);
        onePage.Company.Chest = 1_000;
        Assert.True(onePage.Retire().Done);
        Assert.Contains(onePage.Epilogue!.Lines, l => l.Contains("1 of its 5 pages") && l.Contains("4 pages still missing"));

        var fourPages = New();
        Assert.True(fourPages.OpenAccount().Done);
        foreach (var id in new[] { Subscriber.Insurer, Subscriber.Silver, Subscriber.Paymaster, Subscriber.Banker })
            StageAccountPage(fourPages, id, SubscriberVerdict.Expose);
        fourPages.Company.Chest = 1_000;
        Assert.True(fourPages.Retire().Done);
        Assert.Contains(fourPages.Epilogue!.Lines, l => l.Contains("4 of its 5 pages") && l.Contains("1 page still missing"));

        // Finished with verdict + both witnesses + rescued partner + treasure + lost city
        var finished = New();
        Assert.True(finished.OpenAccount().Done);
        foreach (var id in Enum.GetValues<Subscriber>()) StageAccountPage(finished, id, SubscriberVerdict.Expose);
        finished.State.Account.Identified = true;
        finished.State.Account.Hunts[Subscriber.Insurer].WitnessSafeguarded = true;
        finished.State.Account.Hunts[Subscriber.Banker].WitnessSafeguarded = true;
        Assert.True(finished.SettleAccount(AccountEnding.Pardon).Done);
        finished.State.RescuedPartners.Add("vale");
        finished.State.Treasures[0].Solved = true;
        finished.State.LostCities[0].Discovered = true;
        finished.Company.Chest = 1_000;
        Assert.True(finished.Retire().Done);
        Assert.Contains(finished.Epilogue!.Lines, l => l.Contains(finished.AccountEpilogue));
        Assert.Contains(finished.Epilogue.Lines, l => l.Contains("Mara Bell"));
        Assert.Contains(finished.Epilogue.Lines, l => l.Contains("counting-house lookout"));
        Assert.Contains(finished.Epilogue.Lines, l => l.Contains("Mara Vale"));
        Assert.Contains(finished.Epilogue.Lines, l => l.Contains("legendary lost city"));
        Assert.Contains(finished.Epilogue.Lines, l => l.Contains("recovered 1 find"));
    }

    // -------------------------------------------------------------------------
    // Issue #169: Retirement roll comparison & archival (CAR-030..031)
    // -------------------------------------------------------------------------

    [Fact]
    public void Issue169_1_2_3_Roll_canonical_sources_difficulty_status_top_twelve_ties_dedup_and_save_deletion()
    {
        var dir = Directory.CreateTempSubdirectory("ota-roll-169-");
        var savesDir = Directory.CreateTempSubdirectory("ota-saves-169-");
        try
        {
            var roll = new CareerRoll(dir.FullName);
            var saves = new SaveFolder(savesDir.FullName);

            // Two equal-total careers (20 fame) with distinct distributions (Wealth vs Story), one legacy (null difficulty)
            var wealth = New(captain: "Captain Alpha");
            wealth.AssignCareerRecord();
            wealth.Company.Fortune = wealth.StartingFortune + 30_000;
            wealth.Company.Chest = 1;
            Assert.True(wealth.Retire().Done);
            roll.Record(wealth);

            var story = New(captain: "Captain Beta");
            story.AssignCareerRecord();
            Assert.True(story.OpenAccount().Done);
            foreach (var id in Enum.GetValues<Subscriber>()) StageAccountPage(story, id, SubscriberVerdict.Expose);
            story.State.Account.Identified = true;
            Assert.True(story.SettleAccount(AccountEnding.Pardon).Done);
            story.Company.Fortune = story.StartingFortune;
            story.Company.Chest = 1;
            Assert.True(story.Retire().Done);

            // Write legacy entry with null FinalDifficulty and shuffled Fame array to verify canonical normalization
            var legacy = new CareerRollEntry(
                story.State.Captain, story.Epilogue!.Title, story.Epilogue.Occupation,
                story.Epilogue.Date, story.Epilogue.Age, story.Epilogue.Score,
                story.State.Deeds.Voyages, story.Company.Fortune, story.State.Profile,
                story.Fame.Reverse().ToArray())
            {
                FinalDifficulty = null,
                Achievements = story.AchievementRecaps().ToArray(),
            };
            File.WriteAllText(Path.Combine(dir.FullName, "legacy-beta.retired"), DataFile.Write(legacy));

            var topTwo = roll.Top();
            var normA = CareerRoll.NormalizedFame(topTwo.Single(e => e.Captain == "Captain Alpha"));
            var normB = CareerRoll.NormalizedFame(topTwo.Single(e => e.Captain == "Captain Beta"));
            Assert.Equal(CareerRoll.CanonicalSources.Select(s => s.Source), normA.Select(l => l.Source));
            Assert.Equal(normA.Select(l => l.Source), normB.Select(l => l.Source));
            Assert.Equal(20, normA[0].Earned, 6); // Wealth
            Assert.Equal(0, normA[1].Earned, 6);  // Main story
            Assert.True(normB[0].Earned < 0.01);
            Assert.Equal(20, normB[1].Earned, 6);

            Assert.Equal("Able Seaman", CareerRoll.DifficultyLabel(topTwo.Single(e => e.Captain == "Captain Alpha").FinalDifficulty));
            Assert.Equal("Unrecorded in this entry", CareerRoll.DifficultyLabel(topTwo.Single(e => e.Captain == "Captain Beta").FinalDifficulty));
            Assert.Equal("Unrecorded in this entry", CareerRoll.DifficultyLabel((Difficulty)99));

            // 13 distinct careers total (add 11 more tied at 0.5 fame) -> top 12 stable on restart; reload dedups; delete save keeps roll
            for (var i = 11; i >= 1; i--)
            {
                var extra = New(captain: $"Tied Captain {i:D2}");
                extra.AssignCareerRecord();
                extra.Company.Chest = 3_000;
                Assert.True(extra.Retire().Done);
                roll.Record(extra);
                if (i == 1)
                {
                    saves.Write("Tied01", extra.Save());
                    roll.Record(Career.Load(extra.Rules, saves.Read("Tied01"), "Reloaded"));
                    saves.Delete("Tied01");
                }
            }

            var restartedRoll = new CareerRoll(dir.FullName).Top();
            Assert.Equal(12, restartedRoll.Count);
            Assert.Equal(1, restartedRoll.Count(e => e.Captain == "Tied Captain 01"));
            Assert.DoesNotContain(restartedRoll, e => e.Captain == "Tied Captain 11"); // 13th cut off
            Assert.Equal(restartedRoll.Select(e => e.Captain), new CareerRoll(dir.FullName).Top().Select(e => e.Captain));
        }
        finally
        {
            dir.Delete(recursive: true);
            savesDir.Delete(recursive: true);
        }
    }

    // -------------------------------------------------------------------------
    // Issue #170: Defeat, captivity, marooning, recovery, gear loss (CAR-033..040)
    // -------------------------------------------------------------------------

    [Fact]
    public void Issue170_1_Defeat_with_two_prizes_switches_to_larger_capacity_hull_with_40_hands_half_chest_and_gear()
    {
        var c = New(difficulty: Difficulty.Terror);
        Assert.True(c.LeavePort().Done);
        c.Player.Fit(crew: 100);
        c.Company.Chest = 2_000;
        c.State.Equipment[Gear.Lockpicks] = 2;
        c.State.Equipment[Gear.Spyglass] = 2;
        c.State.Fittings.Add(Fitting.ChainShot);
        c.State.Prizes.Add(new Prize { Name = "Small Sloop", Kind = "sloop", Hull = .9, Sails = .9, Guns = 8, Ship = -1 });
        c.State.Prizes.Add(new Prize { Name = "Roomy Brig", Kind = "brigantine", Hull = .9, Sails = .9, Guns = 12, Ship = -1 });

        var captor = StageEnemy(c, Nation.Spain, Trade.Warship);
        c.Defeated(captor, sunk: false);

        Assert.True(c.AtSea);
        Assert.Null(c.Scene);
        Assert.Equal("Roomy Brig", c.State.Flagship);
        Assert.Equal("brigantine", c.Player.Kind);
        Assert.Equal(1_000, c.Company.Chest, 6);
        Assert.Equal(c.Rules.Ships["brigantine"].MinCrew + 40, c.Player.Crew, 6);
        // Portable gear preserved even on Terror
        Assert.Equal(2, c.Tier(Gear.Lockpicks));
        Assert.Equal(2, c.Tier(Gear.Spyglass));
        Assert.Contains(c.Loss!.Lost, l => l.Contains("Chain shot"));
        Assert.Contains("1000 pesos", c.Loss.Next);
    }

    [Fact]
    public void Issue170_2_Sea_ransom_500_at_1000_spendable_60_days_blocked_by_299_spendable_or_red_colors()
    {
        Career DefeatCrown(double fortune, double protectedSavings, bool redFlag = false)
        {
            var c = New(difficulty: Difficulty.Landsman);
            Assert.True(c.LeavePort().Done);
            c.Company.Fortune = fortune;
            c.Company.ProtectedSavings = protectedSavings;
            c.State.Standing[Nation.Spain] = -60;
            if (redFlag) Assert.True(c.Hoist(new Ensign(Colours.Red)).Done);
            c.Defeated(StageEnemy(c), sunk: false);
            return c;
        }

        // 1,000 spendable, ordinary colors -> 500 quote, 60 days
        var ok = DefeatCrown(1_000, 0);
        var ransom = ok.Scene!.Now!.Choices.Single(ch => ch.Key == "ransom");
        Assert.Equal("Pay 500 pesos", ransom.Label);
        Assert.Null(ransom.Closed);
        var beforeDay = ok.Day;
        ok.Choose("ransom");
        Assert.Equal(500, ok.Company.Fortune, 6);
        Assert.Equal(60, ok.Loss!.Days);
        Assert.Equal(60, Math.Round(ok.Day - beforeDay));

        // Negative control 1: 299 spendable with 5,000 protected savings -> unaffordable with distinct reason
        var poor = DefeatCrown(5_299, 5_000);
        var poorChoice = poor.Scene!.Now!.Choices.Single(ch => ch.Key == "ransom");
        Assert.NotNull(poorChoice.Closed);
        Assert.Contains("299", poorChoice.Closed);
        Assert.Contains("protected savings", poorChoice.Closed);

        // Negative control 2: red flag with 1,000 spendable -> blocked with distinct reason
        var red = DefeatCrown(1_000, 0, redFlag: true);
        var redChoice = red.Scene!.Now!.Choices.Single(ch => ch.Key == "ransom");
        Assert.NotNull(redChoice.Closed);
        Assert.Contains("red flag", redChoice.Closed);
    }

    [Fact]
    public void Issue170_3_Prison_choices_wait_240_tool_tiers_loyal_officer_and_failed_retry_updates()
    {
        for (var tier = 0; tier <= 2; tier++)
        {
            var c = New(difficulty: Difficulty.AbleSeaman);
            if (tier > 0) c.State.Equipment[Gear.Lockpicks] = tier;
            Assert.True(c.LeavePort().Done);
            c.Defeated(StageEnemy(c), sunk: false);
            var wait = c.Scene!.Now!.Choices.Single(ch => ch.Key == "wait");
            var esc = c.Scene.Now.Choices.Single(ch => ch.Key == "escape");
            Assert.Contains("240 days", wait.Detail);
            Assert.StartsWith($"{60 - 12 * tier} days", esc.Detail);
            Assert.Equal(.40 + tier * .13, esc.Chance!.Value, 6);
        }

        // Loyal officer reduces wait by 1/3 (240 -> 160) while noting nominal 240
        var helped = New(difficulty: Difficulty.Landsman);
        helped.Company.Fortune = 5_000;
        OfficerTests.Hire(helped, Job.Cook);
        helped.State.Officers[0].Loyalty = 85;
        Assert.True(helped.LeavePort().Done);
        helped.Defeated(StageEnemy(helped), sunk: false);
        var helpedWait = helped.Scene!.Now!.Choices.Single(ch => ch.Key == "wait");
        Assert.Contains("160 days", helpedWait.Detail);
        Assert.Contains("240 nominal", helpedWait.Detail);

        // Forced failed escape updates pending date, wounds captain, and raises next chance by +25 pp
        Career? failed = null;
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var attempt = New(difficulty: Difficulty.Landsman, seed: seed);
            Assert.True(attempt.LeavePort().Done);
            attempt.Defeated(StageEnemy(attempt), sunk: false);
            attempt.Choose("escape");
            if (attempt.Scene is not null) { failed = attempt; break; }
        }
        Assert.NotNull(failed);
        var expectedDate = failed!.ReportDay(failed.Day + 60);
        Assert.Contains("60 days have passed", failed.Scene!.Now!.Story);
        Assert.Contains($"{expectedDate:d MMMM yyyy}", failed.Scene.Now.Story);
        Assert.True(failed.WoundDays > 0);
        Assert.Equal(.75, failed.Scene.Now.Choices.Single(ch => ch.Key == "escape").Chance!.Value, 6);
    }

    [Fact]
    public void Issue170_4_Marooning_wait_240_boat_120_and_repeat_signaling_tiers()
    {
        string[] labels = ["Keep a fire burning", "Flash your signal mirror", "Raise your signal flare"];
        for (var tier = 0; tier <= 2; tier++)
        {
            var c = New(difficulty: Difficulty.Landsman);
            if (tier > 0) c.State.Equipment[Gear.Signal] = tier;
            Assert.True(c.LeavePort().Done);
            c.Defeated(StageEnemy(c, Nation.Pirates, Trade.Pirate), sunk: false);
            Assert.Equal("Marooned", c.Scene!.Title);
            Assert.Contains("240 days", c.Scene.Now!.Choices.Single(ch => ch.Key == "wait").Detail);
            Assert.Contains("120 days", c.Scene.Now.Choices.Single(ch => ch.Key == "boat").Detail);
            var sig = c.Scene.Now.Choices.Single(ch => ch.Key == "fire");
            Assert.Equal(labels[tier], sig.Label);
            Assert.StartsWith($"{60 - 12 * tier} days", sig.Detail);
            Assert.Equal(.50 + tier * .13, sig.Chance!.Value, 6);
        }

        // Forced failed signal updates pending date and chance without wounding captain
        Career? failedSig = null;
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var c = New(difficulty: Difficulty.Landsman, seed: seed);
            Assert.True(c.LeavePort().Done);
            c.Defeated(StageEnemy(c), sunk: true);
            c.Choose("fire");
            if (c.Scene is not null) { failedSig = c; break; }
        }
        Assert.NotNull(failedSig);
        Assert.Equal(0, failedSig!.WoundDays);
        Assert.Contains($"{failedSig.ReportDay(failedSig.Day + 60):d MMMM yyyy}", failedSig.Scene!.Now!.Story);
        Assert.Equal(.75, failedSig.Scene.Now.Choices.Single(ch => ch.Key == "fire").Chance!.Value, 6);
        failedSig.Choose("boat");
        Assert.Equal(180, failedSig.Loss!.Days);
        Assert.Contains("30 hands", failedSig.Loss.Next);
    }

    [Fact]
    public void Issue170_5_No_prize_release_nearest_open_town_30_hands_manifest_stash_and_loyal_tender()
    {
        var c = New(difficulty: Difficulty.Landsman);
        c.Company.Fortune = 5_000;
        OfficerTests.Hire(c, Job.Carpenter);
        c.State.Officers[0].Loyalty = 85;
        c.State.Fittings.Add(Fitting.ChainShot);
        c.State.Fittings.Add(Fitting.CopperPlating);
        Assert.True(c.LeavePort().Done);
        c.Company.Chest = 2_000;
        c.Company.Cargo[Good.Luxuries] = 10;
        c.State.Standing[Nation.Spain] = -60;
        c.Defeated(StageEnemy(c), sunk: false);
        c.Choose("wait");

        Assert.NotNull(c.State.InPort);
        Assert.Null(c.Refusal(c.State.InPort!));
        Assert.Equal("sloop", c.Player.Kind);
        Assert.Equal(30, c.Player.Crew);
        Assert.Equal(10, c.Company.Cargo[Good.Provisions]);
        Assert.Contains("30 hands", c.Loss!.Next);
        Assert.Contains("10 t of provisions", c.Loss.Next);
        Assert.True(c.HasCrewStashHere);

        Assert.True(c.RecoverCrewStash().Done);
        Assert.True(c.Company.Chest > 0);
        Assert.Contains(Fitting.ChainShot, c.State.Fittings);
        Assert.Contains(Fitting.CopperPlating, c.State.Fittings);
        Assert.True(c.Company.Cargo[Good.Luxuries] > 0);
        Assert.Single(c.State.Prizes); // Loyal officer tender
        Assert.False(c.HasCrewStashHere);
        Assert.False(c.RecoverCrewStash().Done); // Cannot claim twice
    }

    [Fact]
    public void Issue170_6_Deterministic_gear_loss_rates_and_papers_match_loss_report_fittings_cargo_and_officers()
    {
        // Exact per-item probabilities: 0/5/10/15% division and 0/10/20/30% defeat
        double[] expectedDiv = [0, .05, .10, .15];
        double[] expectedDef = [0, .10, .20, .30];
        foreach (var preset in Enum.GetValues<Difficulty>())
        {
            var c = New(difficulty: preset);
            Assert.Equal(expectedDiv[(int)preset], c.GearLossChance(divided: true), 6);
            Assert.Equal(expectedDef[(int)preset], c.GearLossChance(divided: false), 6);
        }

        // Landsman loses 0 items; Terror loses at least one item across full kit, and Loss report reconciles with papers
        var landsman = New(difficulty: Difficulty.Landsman);
        foreach (var g in Enum.GetValues<Gear>()) landsman.State.Equipment[g] = 2;
        landsman.Company.Chest = 2_000;
        Assert.True(landsman.Divide().Done);
        Assert.Equal(Enum.GetValues<Gear>().Length, landsman.State.Equipment.Count);

        var terror = New(difficulty: Difficulty.Terror, seed: 7);
        terror.Company.Fortune = 5_000;
        OfficerTests.Hire(terror, Job.Surgeon);
        var surgeon = terror.State.Officers[0];
        foreach (var g in Enum.GetValues<Gear>()) terror.State.Equipment[g] = 2;
        terror.State.Fittings.Add(Fitting.BronzeCannon);
        Assert.True(terror.LeavePort().Done);
        terror.Company.Cargo[Good.Sugar] = 8;
        terror.Defeated(StageEnemy(terror), sunk: false);
        terror.Choose("wait");

        Assert.True(terror.State.Equipment.Count < Enum.GetValues<Gear>().Length);
        Assert.Empty(terror.State.Fittings);
        Assert.Equal(0, terror.Company.Cargo[Good.Sugar]);
        Assert.Contains(terror.State.Officers, o => o.Id == surgeon.Id);
        Assert.Contains(terror.Loss!.Lost, l => l.Contains("Bronze cannon"));
        Assert.Contains(terror.Loss.Lost, l => l.Contains("tons of cargo"));
        Assert.Contains(surgeon.Name, terror.Loss.Next);
        foreach (var kept in terror.State.Equipment)
            Assert.Contains(Career.GearName(kept.Key, kept.Value), terror.Loss.Next);
    }
}
