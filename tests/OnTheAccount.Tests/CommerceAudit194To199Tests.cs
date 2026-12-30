using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class CommerceAudit194To199Tests
{
    private static Career Start(ulong seed = 7, Difficulty difficulty = Difficulty.AbleSeaman, CaptainProfile? profile = null)
    {
        var career = new Career(GameData.Rules, seed, profile: profile, difficulty: difficulty);
        career.State.Peace = double.MaxValue;
        return career;
    }

    private static Reply Call(Career career, string port)
    {
        if (career.State.InPort == port) return Reply.Yes("Already in port.");
        if (!career.AtSea) Assert.True(career.LeavePort().Done);
        career.Player.MoveTo(GameData.Chart.Places[port], 0, 0);
        return career.EnterPort();
    }

    private static Career Reload(Career career) => Career.Load(career.Rules, career.Save(), "CommerceAudit194To199");

    private static Officer Hire(Career career, Job job, int skill = 1)
    {
        var (id, profile) = career.Rules.Data.Officers.Roster.First(kv => kv.Value.Job == job);
        var officer = new Officer { Id = id, Name = profile.Name, Job = job, Temperament = profile.Temperament, Skill = skill };
        career.State.Officers.Add(officer);
        career.Player.Fit();
        return officer;
    }

    private static Prize Attach(Career career, string name = "Dryad", string kind = "brigantine")
    {
        var type = career.Rules.Ships[kind];
        var prize = new Prize { Name = name, Kind = kind, Hull = 1, Sails = 1, Guns = type.Guns, Ship = -1, Crew = type.MinCrew };
        career.State.Prizes.Add(prize);
        return prize;
    }

    private static Settlement Visit(Career career, SettlementKind kind)
    {
        if (!career.AtSea) Assert.True(career.LeavePort().Done);
        var site = career.Settlements.First(s => s.Kind == kind);
        career.Stand(career.Rules.Chart.Aim(site.Mark), 0);
        Assert.True(career.VisitSettlement(site).Done);
        return site;
    }

    // -------------------------------------------------------------------------
    // Issue #194: Recruiting & roll call
    // -------------------------------------------------------------------------

    [Fact]
    public void Issue194_1_Recruiting_factors_age_invariance_and_single_hand_hiring()
    {
        var charmProfile = CaptainProfile.Original with { Specialty = Specialty.Charm };
        var career = Start(profile: charmProfile);
        Assert.True(Call(career, "portRoyal").Done);
        career.State.Ports["portRoyal"].Men = 30;
        career.State.Standing[Nation.England] = 30;
        career.State.Service[Nation.England].Rank = 2;

        var factors = career.RecruitingFactors();
        Assert.Contains(factors, f => f.Label == "Pay reputation");
        Assert.Contains(factors, f => f.Label == "Crew morale");
        Assert.Contains(factors, f => f.Label == "Charm specialty" && Math.Abs(f.Multiplier - 1.2) < 1e-9);
        Assert.Contains(factors, f => f.Label.Contains("standing", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(factors, f => f.Label.Contains("rank", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(factors, f => f.Label == "Word");

        // Career age +10 years does not depress willingness at matched inputs (COM-035).
        var willingYoung = career.Willing;
        career.World.Skip(3650);
        career.State.Calendar = (int)career.Day;
        career.State.Moved = career.Day;
        Assert.Equal(willingYoung, career.Willing);

        // Negative control 1: wealth, population and private fortune do not change turnout at fixed local pool (COM-034).
        career.State.Ports["portRoyal"].Population = 12000;
        career.State.Ports["portRoyal"].Wealth = 50;
        career.Company.Fortune = 25000;
        Assert.Equal(willingYoung, career.Willing);

        // Single willing hand with one open berth recruits cleanly.
        var single = Start();
        Assert.True(Call(single, "tortuga").Done);
        var port = single.State.Ports["tortuga"];
        port.Men = 1;
        while (single.Willing != 1 && port.Men < 20) port.Men += 0.2;
        Assert.Equal(1, single.Willing);
        single.Player.Fit(crew: single.BerthLimit - 1);
        var before = single.Player.Crew;
        var reply = single.Recruit(1);
        Assert.True(reply.Done);
        Assert.Equal("1 man signs on.", reply.Text);
        Assert.Equal(before + 1, single.Player.Crew);

        // Negative control 2: zero willing hands rejects recruiting even with open berths.
        port.Men = 0;
        Assert.Equal(0, single.Willing);
        Assert.False(single.Recruit(1).Done);

        // Negative control 3: zero berths (full deck + full hold) rejects recruiting even with willing hands.
        port.Men = 40;
        single.Player.Fit(crew: single.BerthLimit);
        single.Company.Cargo[Good.Provisions] = single.Hold;
        Assert.Equal(0, single.Berths);
        Assert.False(single.Recruit(1).Done);
    }

    [Fact]
    public void Issue194_2_Ten_hand_and_deck_intakes_with_full_hold_and_half_ton_reserves()
    {
        var tenCopy = Start();
        var fullDeckCopy = Start();
        foreach (var c in new[] { tenCopy, fullDeckCopy })
        {
            Assert.True(Call(c, "tortuga").Done);
            c.State.Ports["tortuga"].Men = 50;
            c.Player.Fit(crew: c.BerthLimit - 20);
        }

        var initialWilling = tenCopy.Willing;
        Assert.True(initialWilling > 20);

        Assert.True(tenCopy.Recruit(10).Done);
        Assert.True(fullDeckCopy.Recruit(20).Done);
        Assert.True(tenCopy.State.Ports["tortuga"].Men > fullDeckCopy.State.Ports["tortuga"].Men);
        Assert.True(tenCopy.Willing > fullDeckCopy.Willing && fullDeckCopy.Willing > 0);

        // Full hold still allows open deck berths while capping reserves at 0.
        var holdCase = Start();
        Assert.True(Call(holdCase, "tortuga").Done);
        holdCase.State.Ports["tortuga"].Men = 50;
        holdCase.Player.Fit(crew: holdCase.BerthLimit - 5);
        holdCase.Company.Cargo[Good.Provisions] = holdCase.Hold;
        var fullHoldQuote = holdCase.PlanRecruitment(int.MaxValue);
        Assert.Equal(5, fullHoldQuote.Deck);
        Assert.Equal(0, fullHoldQuote.Reserves);
        Assert.Equal(0, fullHoldQuote.ReserveTons);

        // Negative control 1: 0.49 t free cannot fit even one reserve (0.5 t required).
        holdCase.Company.Cargo[Good.Provisions] = holdCase.Hold - 0.49;
        Assert.Equal(0, holdCase.PlanRecruitment(int.MaxValue).Reserves);

        // Freeing 1.0 t allows exactly 2 reserves at 0.5 t each.
        holdCase.Company.Cargo[Good.Provisions] = holdCase.Hold - 1.0;
        var reserveQuote = holdCase.PlanRecruitment(int.MaxValue);
        Assert.Equal(5, reserveQuote.Deck);
        Assert.Equal(2, reserveQuote.Reserves);
        Assert.Equal(1.0, reserveQuote.ReserveTons, 6);
        Assert.Equal(0.0, reserveQuote.RoomAfter, 6);
        Assert.True(holdCase.Recruit(reserveQuote.Total).Done);
        Assert.Equal(2, holdCase.ReserveCrew);
        Assert.Equal(0, holdCase.Room, 6);

        // Negative control 2: reserves never exceed half the flagship's hold even when a prize adds hold room.
        var capped = Start();
        Assert.True(Call(capped, "tortuga").Done);
        Attach(capped, "Cargo Mule", "merchantman");
        capped.State.Ports["tortuga"].Men = 200;
        capped.Player.Fit(crew: capped.BerthLimit);
        capped.Company.Cargo[Good.Provisions] = 0;
        var maxReserves = (int)Math.Floor(capped.Flagship.Hold / (2 * Career.TonsPerReserve));
        Assert.Equal(maxReserves, capped.PlanRecruitment(int.MaxValue).Reserves);
    }

    [Fact]
    public void Issue194_3_Landsman_last_chance_recruit_cue_and_controls()
    {
        var landsman = Start(difficulty: Difficulty.Landsman);
        Assert.True(Call(landsman, "tortuga").Done);
        landsman.State.Ports["tortuga"].Men = 20;
        landsman.Player.Fit(crew: landsman.BerthLimit * 2 / 3 - 1);

        var willingBefore = landsman.Willing;
        var crewBefore = landsman.Player.Crew;
        Assert.True(willingBefore >= Career.RecruitReminderMinWilling);
        Assert.True(landsman.NeedsRecruitReminder);
        Assert.Contains(landsman.Here!.Tavern, landsman.RecruitDepartureReminder);
        Assert.Equal(willingBefore, landsman.Willing);
        Assert.Equal(crewBefore, landsman.Player.Crew);
        Assert.True(landsman.LeavePort().Done);
        Assert.Equal(crewBefore, landsman.Player.Crew);
        Assert.False(landsman.NeedsRecruitReminder);

        // Negative control 1: non-beginner difficulties do not trigger the cue.
        foreach (var preset in new[] { Difficulty.AbleSeaman, Difficulty.SeaDog, Difficulty.Terror })
        {
            var other = Start(difficulty: preset);
            Assert.True(Call(other, "tortuga").Done);
            other.State.Ports["tortuga"].Men = 20;
            other.Player.Fit(crew: other.BerthLimit * 2 / 3 - 1);
            Assert.False(other.NeedsRecruitReminder);
            Assert.Null(other.RecruitDepartureReminder);
        }

        // Negative control 2: flagship at or above two thirds of berth limit does not trigger the cue.
        var manned = Start(difficulty: Difficulty.Landsman);
        Assert.True(Call(manned, "tortuga").Done);
        manned.State.Ports["tortuga"].Men = 20;
        manned.Player.Fit(crew: (int)Math.Ceiling(manned.BerthLimit * 2.0 / 3.0));
        Assert.False(manned.NeedsRecruitReminder);

        // Negative control 3: fewer than 5 willing hands does not trigger the cue.
        var sparse = Start(difficulty: Difficulty.Landsman);
        Assert.True(Call(sparse, "tortuga").Done);
        sparse.Player.Fit(crew: sparse.BerthLimit * 2 / 3 - 1);
        while (sparse.Willing >= Career.RecruitReminderMinWilling)
            sparse.State.Ports["tortuga"].Men = Math.Max(0, sparse.State.Ports["tortuga"].Men - 1);
        Assert.True(sparse.Willing < Career.RecruitReminderMinWilling);
        Assert.False(sparse.NeedsRecruitReminder);
    }

    [Fact]
    public void Issue194_4_Arrival_roll_call_timing_morale_24_vs_25_minimum_and_single_resolution()
    {
        static Career PrepareAtMorale(double morale, double targetAnchor, string port)
        {
            var c = Start();
            Assert.True(c.LeavePort().Done);
            c.Player.Fit(crew: 30);
            c.Company.Morale = morale;
            c.Company.Grief = targetAnchor;
            c.Player.MoveTo(GameData.Chart.Places[port], 0, 0);
            return c;
        }

        var probeCareer = Start();
        var inlandPort = probeCareer.ActivePorts.First(p => probeCareer.InlandJourneyDays(p) > 0);
        var low = PrepareAtMorale(24, 35, inlandPort);
        var dayBefore = low.Day;
        Assert.True(low.EnterPort().Done);
        var expectedDays = low.Rules.Data.Trade.VisitDays + low.InlandJourneyDays(inlandPort);
        Assert.Equal(dayBefore + expectedDays, low.Day, 6);
        var rollCall = Assert.IsType<RollCallSummary>(low.ArrivalRollCall);
        Assert.Equal(expectedDays, rollCall.TotalDays, 6);
        Assert.True(rollCall.InlandDays > 0);
        Assert.True(rollCall.Deserted > 0);
        Assert.Equal(30 - rollCall.Deserted, low.Player.Crew);
        Assert.Equal((int)low.Player.Crew, rollCall.CrewAfter);
        Assert.True(low.Player.Crew >= low.Flagship.MinCrew);

        // Roster is updated before subsequent hiring, and save/reload preserves the roll call summary.
        var reloaded = Reload(low);
        Assert.Equal(rollCall, reloaded.ArrivalRollCall);
        reloaded.State.Ports[inlandPort].Men = 30;
        var crewBeforeHire = reloaded.Player.Crew;
        Assert.True(reloaded.Recruit(1).Done);
        Assert.Equal(crewBeforeHire + 1, reloaded.Player.Crew);

        // Negative control 1: morale 25 with non-falling target loses zero hands at arrival roll call.
        var steady = PrepareAtMorale(25, 0, inlandPort);
        Assert.True(steady.EnterPort().Done);
        Assert.Equal(30, steady.Player.Crew);
        Assert.Equal(0, steady.ArrivalRollCall!.Deserted);

        // Negative control 2: loss cannot drop below Flagship.MinCrew.
        var minimal = PrepareAtMorale(5, 40, "tortuga");
        minimal.Player.Fit(crew: minimal.Flagship.MinCrew);
        Assert.True(minimal.EnterPort().Done);
        Assert.Equal(minimal.Flagship.MinCrew, minimal.Player.Crew);
        Assert.Equal(0, minimal.ArrivalRollCall!.Deserted);

        // Negative control 3: a single visit cannot resolve roll call twice, and LeavePort does not desert.
        var crewAfterArrival = low.Player.Crew;
        Assert.False(low.EnterPort().Done);
        Assert.Equal(crewAfterArrival, low.Player.Crew);
        low.Company.Morale = 5;
        Assert.True(low.LeavePort().Done);
        Assert.Equal(crewAfterArrival, low.Player.Crew);
        Assert.Null(low.ArrivalRollCall);
    }

    // -------------------------------------------------------------------------
    // Issue #195: Provisions, morale & mutiny
    // -------------------------------------------------------------------------

    [Fact]
    public void Issue195_1_Morale_bands_gradual_change_and_trend_controls()
    {
        var c = Start();
        (double Morale, Mood Expected)[] bands =
        [
            (9.9, Mood.Mutinous), (10, Mood.Unhappy),
            (24.9, Mood.Unhappy), (25, Mood.Restless),
            (44.9, Mood.Restless), (45, Mood.Content),
            (74.9, Mood.Content), (75, Mood.Eager),
        ];
        foreach (var (morale, expected) in bands)
        {
            c.Company.Morale = morale;
            Assert.Equal(expected, c.Mood);
        }

        c.Company.Began = c.Day - 365;
        c.Company.Chest = 0;
        c.Company.Morale = 40;
        var targetBeforePlunder = c.MoraleTarget;
        c.Company.Chest = 15000;
        var targetAfterPlunder = c.MoraleTarget;
        Assert.True(targetAfterPlunder > targetBeforePlunder);
        Assert.Equal(1, c.MoraleTrend);
        c.Pass(1);
        Assert.True(c.Company.Morale > 40 && c.Company.Morale < targetAfterPlunder);

        // Negative control 1: within ±4 of target reports steady trend (0).
        c.Company.Morale = c.MoraleTarget - 3.9;
        Assert.Equal(0, c.MoraleTrend);
        c.Company.Morale = c.MoraleTarget + 3.9;
        Assert.Equal(0, c.MoraleTrend);

        // Negative control 2: recruiting more hands spreads shares thinner and can flip trend downward.
        c.Company.Began = c.Day - 900;
        c.Company.Chest = 4000;
        c.State.Ports[c.State.InPort!].Men = 100;
        var beforeRecruitTarget = c.MoraleTarget;
        Assert.True(c.Recruit(15).Done);
        Assert.True(c.MoraleTarget < beforeRecruitTarget);
    }

    [Fact]
    public void Issue195_1_Morale_formatting_preserves_band_boundaries_across_crew_and_hud()
    {
        var c = Start();
        c.Player.Fit(crew: 40);

        (double Morale, Mood Mood, string Figure, string ForbiddenThreshold)[] boundaryCases =
        [
            (9.9, Mood.Mutinous, "9.9", "(10"),
            (9.999, Mood.Mutinous, "<10", "(10"),
            (10.0, Mood.Unhappy, "10", "(9"),
            (24.5, Mood.Unhappy, "24.5", "(25"),
            (24.9, Mood.Unhappy, "24.9", "(25"),
            (24.99, Mood.Unhappy, "24.99", "(25"),
            (24.999, Mood.Unhappy, "<25", "(25"),
            (25.0, Mood.Restless, "25", "(24"),
            (44.9, Mood.Restless, "44.9", "(45"),
            (44.999, Mood.Restless, "<45", "(45"),
            (45.0, Mood.Content, "45", "(44"),
            (74.9, Mood.Content, "74.9", "(75"),
            (74.999, Mood.Content, "<75", "(75"),
            (75.0, Mood.Eager, "75", "(74"),
        ];

        foreach (var (morale, expectedMood, expectedFigure, forbiddenPrefix) in boundaryCases)
        {
            c.Company.Morale = morale;
            Assert.Equal(expectedMood, c.Mood);
            Assert.Equal(expectedFigure, c.FormatMorale(morale));

            var crewWithFigures = c.MoraleSummary(figures: true);
            var crewPlain = c.MoraleSummary(figures: false);
            var hudWithFigures = c.HudCrewSummary(figures: true);
            var hudPlain = c.HudCrewSummary(figures: false);

            Assert.StartsWith(expectedMood.ToString(), crewWithFigures);
            Assert.Contains($"({expectedFigure}, heading for ", crewWithFigures);
            Assert.DoesNotContain(forbiddenPrefix, crewWithFigures);
            Assert.StartsWith(expectedMood.ToString(), crewPlain);
            Assert.DoesNotContain("(", crewPlain);

            Assert.Contains(expectedMood.ToString().ToLowerInvariant(), hudWithFigures);
            Assert.Contains($"({expectedFigure} → ", hudWithFigures);
            Assert.DoesNotContain(forbiddenPrefix, hudWithFigures);
            Assert.Contains(expectedMood.ToString().ToLowerInvariant(), hudPlain);
            Assert.DoesNotContain("(", hudPlain);
        }

        // Negative / interior controls: non-boundary values keep clean integer formatting.
        Assert.Equal("0", c.FormatMorale(0));
        Assert.Equal("9", c.FormatMorale(9.4));
        Assert.Equal("24", c.FormatMorale(24.4));
        Assert.Equal("40", c.FormatMorale(40));
        Assert.Equal("55", c.FormatMorale(55));
        Assert.Equal("100", c.FormatMorale(100));

        // Drinks log also preserves boundary precision rather than rounding 24.9 up to 25.
        c.Company.Fortune = 500;
        c.Company.ProtectedSavings = 0;
        c.Company.Pride = 0;
        c.Company.Morale = 20.9;
        Assert.True(c.StandDrinks().Done);
        Assert.Equal("morale 24.9", c.Log[^1].Change);
    }

    [Fact]
    public void Issue195_2_Rations_cooper_no_spoilage_low_food_warning_and_one_month_reserve()
    {
        static double DrawOver30Days(int cooperSkill, double startingTons)
        {
            var c = Start();
            c.Player.Fit(crew: 40);
            if (cooperSkill > 0) Hire(c, Job.Cooper, cooperSkill);
            c.Company.Cargo[Good.Provisions] = startingTons;
            Assert.True(c.LeavePort().Done);
            c.Pass(30);
            return startingTons - c.Company.Cargo[Good.Provisions];
        }

        Assert.Equal(1.0 * 30 / 30.4, DrawOver30Days(0, 3), 6);
        Assert.Equal(1.0 * 30 / 30.4, DrawOver30Days(0, 30), 6);
        Assert.Equal(0.82 * 30 / 30.4, DrawOver30Days(3, 3), 6);
        Assert.Equal(0.82 * 30 / 30.4, DrawOver30Days(3, 30), 6);

        var warning = Start();
        warning.Player.Fit(crew: 40);
        warning.Company.Cargo[Good.Provisions] = 1.49;
        Assert.True(warning.LowFoodWarning);
        warning.Company.Cargo[Good.Provisions] = 1.5;
        Assert.False(warning.LowFoodWarning);

        Hire(warning, Job.Cooper, 3);
        Assert.Equal(0.82, warning.EatenAMonth, 6);
        warning.Company.Cargo[Good.Provisions] = 1.22;
        Assert.True(warning.LowFoodWarning);
        warning.Company.Cargo[Good.Provisions] = 1.23;
        Assert.False(warning.LowFoodWarning);

        // Surplus sale leaves exact one-month ration requirement.
        warning.State.Ports[warning.State.InPort!].Purse = 5000;
        warning.Company.Cargo[Good.Provisions] = 4.0;
        warning.Company.Cargo[Good.Sugar] = 3.0;
        Assert.True(warning.SellProvisionsSurplus().Done);
        Assert.Equal(0.82, warning.Company.Cargo[Good.Provisions], 6);

        // Negative control 1: at or below one-month reserve, surplus sale refuses and leaves chest/provisions intact.
        var chestBefore = warning.Company.Chest;
        var blocked = warning.SellProvisionsSurplus();
        Assert.False(blocked.Done);
        Assert.Equal(chestBefore, warning.Company.Chest);
        Assert.Equal(0.82, warning.Company.Cargo[Good.Provisions], 6);

        // Negative control 2: mixed cargo sale excludes provisions.
        var mixed = warning.QuoteCargoSale([Good.Provisions, Good.Sugar]);
        Assert.Single(mixed);
        Assert.Equal(Good.Sugar, mixed[0].Good);

        // Negative control 3: merchant refusal blocks surplus sale cleanly.
        var refused = Start();
        Assert.True(Call(refused, "antigua").Done);
        refused.State.Ports["antigua"].Heat = 15;
        refused.Company.Cargo[Good.Provisions] = 5;
        Assert.False(refused.SellProvisionsSurplus().Done);
        Assert.Equal(5, refused.Company.Cargo[Good.Provisions], 6);
    }

    [Fact]
    public void Issue195_2_Food_formatting_and_hud_low_food_alignment_across_cooper_boundaries()
    {
        var c = Start();
        c.Player.Fit(crew: 40);

        // No cooper (1.0 t/month): immediately below, at, and above 1.5 months.
        c.Company.Cargo[Good.Provisions] = 1.49;
        Assert.Contains("40 men draw 1 ton a month", c.ProvisionsSummary());
        Assert.True(c.LowFoodWarning);
        Assert.Equal("1.49", c.FoodMonthsText);
        Assert.Equal("45", c.FoodDaysText);
        Assert.Contains("1.49 months (low — below 1.5 months)", c.ProvisionsSummary());
        Assert.DoesNotContain("1.5 months (low", c.ProvisionsSummary());
        Assert.Equal("There is food for only 45 days (below 1.5 months).", c.PortLowFoodWarning);
        Assert.Equal("Food for 1.49 months  ·  low!", c.HudFoodSummary());

        c.Company.Cargo[Good.Provisions] = 1.499;
        Assert.True(c.LowFoodWarning);
        Assert.Equal("<1.5", c.FoodMonthsText);
        Assert.Equal("45", c.FoodDaysText);
        Assert.Contains("<1.5 months (low — below 1.5 months)", c.ProvisionsSummary());
        Assert.Equal("There is food for only 45 days (below 1.5 months).", c.PortLowFoodWarning);
        Assert.Equal("Food for <1.5 months  ·  low!", c.HudFoodSummary());

        c.Company.Cargo[Good.Provisions] = 1.5;
        Assert.False(c.LowFoodWarning);
        Assert.Equal("1.5", c.FoodMonthsText);
        Assert.Null(c.PortLowFoodWarning);
        Assert.Contains("1.5 months.", c.ProvisionsSummary());
        Assert.DoesNotContain("low", c.ProvisionsSummary(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Food for 1.5 months", c.HudFoodSummary());

        // Skill-3 cooper (0.82 t/month): 1.23 t sits on exact 1.5 months despite binary floating-point 1.4999999999999998.
        Hire(c, Job.Cooper, 3);
        c.Company.Cargo[Good.Provisions] = 1.22;
        Assert.Contains("40 men draw 0.82 tons a month", c.ProvisionsSummary());
        Assert.True(c.LowFoodWarning);
        Assert.Equal("1.49", c.FoodMonthsText);
        Assert.Equal("45", c.FoodDaysText);
        Assert.Contains("1.49 months (low — below 1.5 months)", c.ProvisionsSummary());
        Assert.Equal("Food for 1.49 months  ·  low!", c.HudFoodSummary());

        c.Company.Cargo[Good.Provisions] = 1.229;
        Assert.True(c.LowFoodWarning);
        Assert.Equal("<1.5", c.FoodMonthsText);
        Assert.Equal("45", c.FoodDaysText);
        Assert.Equal("Food for <1.5 months  ·  low!", c.HudFoodSummary());

        c.Company.Cargo[Good.Provisions] = 1.23;
        Assert.True(c.MonthsOfFood < Career.LowFoodMonths); // IEEE-754 double: 1.23 / (1 - 3 * 0.06) == 1.4999999999999998
        Assert.False(c.LowFoodWarning);
        Assert.Equal("1.5", c.FoodMonthsText);
        Assert.Null(c.PortLowFoodWarning);
        Assert.DoesNotContain("low", c.ProvisionsSummary(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Food for 1.5 months", c.HudFoodSummary());

        // Negative / edge controls: exact 1-month cooper reserve (0.82 t), zero stock, and sub-day stock.
        c.Company.Cargo[Good.Provisions] = 0.82;
        Assert.True(c.LowFoodWarning);
        Assert.False(c.FoodUnderOneMonth);
        Assert.Equal("1", c.FoodMonthsText);
        Assert.Equal("Food for 1 month  ·  low!", c.HudFoodSummary());

        c.Company.Cargo[Good.Provisions] = 0;
        Assert.True(c.LowFoodWarning);
        Assert.True(c.FoodUnderOneMonth);
        Assert.Equal("0", c.FoodMonthsText);
        Assert.Equal("0", c.FoodDaysText);
        Assert.Equal("Food for 0 days  ·  low!", c.HudFoodSummary());

        c.Company.Cargo[Good.Provisions] = 0.01;
        Assert.True(c.FoodUnderOneMonth);
        Assert.Equal("<1", c.FoodDaysText);
        Assert.Equal("Food for <1 days  ·  low!", c.HudFoodSummary());
    }

    [Fact]
    public void Issue195_3_Starvation_onset_minimum_crew_protection_and_hunger_recovery()
    {
        var starving = Start();
        var fed = Start();
        foreach (var c in new[] { starving, fed })
        {
            c.Player.Fit(crew: 40);
            c.Company.Morale = 95;
            c.Company.Chest = 50000;
            Assert.True(c.LeavePort().Done);
        }

        starving.Company.Cargo[Good.Provisions] = 0;
        fed.Company.Cargo[Good.Provisions] = 20;
        starving.Pass(30);
        fed.Pass(30);
        Assert.Equal(40, fed.Player.Crew);
        Assert.Equal(40, starving.Player.Crew);
        Assert.Equal(30, starving.Company.Hungry);
        Assert.Contains("30 hungry days", starving.HungerStatus);

        starving.Pass(1);
        Assert.Equal(39, starving.Player.Crew);
        Assert.Equal(31, starving.Company.Hungry);
        Assert.Contains("Starvation", starving.HungerStatus);

        // A fed day at sea reduces hunger by 1 and stops fresh deaths.
        starving.Company.Cargo[Good.Provisions] = 5;
        starving.Pass(1);
        Assert.Equal(30, starving.Company.Hungry);
        Assert.Equal(39, starving.Player.Crew);

        // A day ashore reduces hunger by 3 per day and stops deaths.
        Assert.True(Call(starving, "tortuga").Done);
        var hungerAtAnchor = starving.Company.Hungry;
        starving.Pass(1);
        Assert.Equal(Math.Max(0, hungerAtAnchor - 3), starving.Company.Hungry);
        Assert.Equal(39, starving.Player.Crew);

        // Negative control 1: minimum crew is never breached even after 40 unfed days.
        var floorCrew = Start();
        floorCrew.Player.Fit(crew: floorCrew.Flagship.MinCrew);
        floorCrew.Company.Morale = 95;
        floorCrew.Company.Chest = 50000;
        Assert.True(floorCrew.LeavePort().Done);
        floorCrew.Company.Cargo[Good.Provisions] = 0;
        floorCrew.Pass(40);
        Assert.Equal(floorCrew.Flagship.MinCrew, floorCrew.Player.Crew);
    }

    [Fact]
    public void Issue195_4_Round_of_drinks_cost_effects_and_pride_cap_controls()
    {
        var c = Start();
        c.Player.Fit(crew: 40);
        c.Company.Fortune = 500;
        c.Company.ProtectedSavings = 0;
        c.Company.Morale = 40;
        c.Company.Pride = 0;

        Assert.Equal(160, c.DrinksCost);
        Assert.Null(c.CannotStandDrinks);
        Assert.True(c.StandDrinks().Done);
        Assert.Equal(340, c.Company.Fortune);
        Assert.Equal(44, c.Company.Morale);
        Assert.Equal(5, c.Company.Pride);

        // Negative control 1: pride cap prevents the round, explains the block, and leaves purse intact.
        c.Company.Pride = c.Rules.Data.Crew.MostVictory - 1;
        var fortuneBefore = c.Company.Fortune;
        var moraleBefore = c.Company.Morale;
        Assert.Contains("pride", c.CannotStandDrinks, StringComparison.OrdinalIgnoreCase);
        var blocked = c.StandDrinks();
        Assert.False(blocked.Done);
        Assert.Equal(fortuneBefore, c.Company.Fortune);
        Assert.Equal(moraleBefore, c.Company.Morale);

        // Negative control 2: protected retirement savings cannot pay for drinks.
        c.Company.Pride = 0;
        c.Company.Fortune = 1000;
        c.Company.ProtectedSavings = 900; // only 100 spendable < 160
        Assert.NotNull(c.CannotStandDrinks);
        Assert.False(c.StandDrinks().Done);
        Assert.Equal(1000, c.Company.Fortune);

        // Negative control 3: unavailable at sea.
        c.Company.ProtectedSavings = 0;
        Assert.True(c.LeavePort().Done);
        Assert.NotNull(c.CannotStandDrinks);
        Assert.False(c.StandDrinks().Done);
    }

    [Fact]
    public void Issue195_5_Mutiny_ship_selection_pay_boundary_and_final_morale_outcomes()
    {
        static Career TriggerMutiny(double chest, ulong seed = 7, double pride = 0, bool commandExpensive = false)
        {
            var c = Start(seed);
            var leader = Hire(c, Job.Quartermaster);
            leader.Loyalty = 8;
            leader.WarnedUntil = 90;
            Attach(c, "Cheap Sloop", "sloop");
            var pricey = Attach(c, "Rich Frigate", "frigate");
            if (commandExpensive)
            {
                var skipper = Hire(c, Job.Boatswain);
                Assert.True(c.Assign(pricey, skipper).Done);
            }
            c.Player.Fit(crew: 40);
            c.Company.Chest = chest;
            c.Company.Pride = pride;
            Assert.True(c.LeavePort().Done);
            c.Company.Morale = 5;
            c.Company.Grief = 40;
            c.Company.Began = c.Day - 1500;
            c.Pass(2);
            return c;
        }

        // 40 flagship + 6 sloop min + 14 frigate min => check exact 5 pesos/hand boundary using Men.
        var probe = TriggerMutiny(2000);
        var step = Assert.IsType<SceneStep>(probe.Scene?.Now);
        Assert.Contains("Rich Frigate", step.Story);
        Assert.Contains("Rich Frigate", step.Choices.Single(x => x.Key == "face").Detail);
        Assert.Contains("Rich Frigate", step.Choices.Single(x => x.Key == "go").Detail);
        Assert.Contains("half the chest", step.Choices.Single(x => x.Key == "go").Detail, StringComparison.OrdinalIgnoreCase);

        // Pay outcome -> morale 45.
        probe.Choose("pay");
        Assert.Equal(45, probe.Company.Morale);
        Assert.Contains(probe.State.Prizes, p => p.Name == "Rich Frigate");

        // Let them go outcome -> morale 38, loses threatened ship, half chest, up to half flagship hands.
        var go = TriggerMutiny(2000);
        var crewBefore = go.Player.Crew;
        go.Choose("go");
        Assert.Equal(38, go.Company.Morale);
        Assert.Equal(1000, go.Company.Chest);
        Assert.Equal(crewBefore - Math.Floor(Math.Min(crewBefore * 0.5, crewBefore - go.Flagship.MinCrew)), go.Player.Crew);
        Assert.DoesNotContain(go.State.Prizes, p => p.Name == "Rich Frigate");
        Assert.Contains(go.State.Prizes, p => p.Name == "Cheap Sloop");

        // Face them down success -> morale 32.
        Career? facedSuccess = null;
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var attempt = TriggerMutiny(2000, seed, pride: 15);
            attempt.Choose("face");
            if (attempt.Company.Morale == 32)
            {
                facedSuccess = attempt;
                break;
            }
        }
        Assert.NotNull(facedSuccess);
        Assert.Contains(facedSuccess!.State.Prizes, p => p.Name == "Rich Frigate");

        // Negative control 1: payment boundary — 60% of chest below Men * 5 disables "pay".
        var needed = (go.Rules.Ships["sloop"].MinCrew + go.Rules.Ships["frigate"].MinCrew + 40) * 5;
        var justUnderChest = Math.Floor((needed - 1) / 0.6);
        var under = TriggerMutiny(justUnderChest);
        var payChoice = under.Scene!.Now!.Choices.Single(x => x.Key == "pay");
        Assert.NotNull(payChoice.Closed);
        Assert.Contains("5 per hand", payChoice.Closed);
        Assert.Throws<ArgumentException>(() => under.Choose("pay"));

        // Negative control 2: commanded prize is spared even when more expensive.
        var commanded = TriggerMutiny(2000, commandExpensive: true);
        Assert.Contains("Cheap Sloop", commanded.Scene!.Now!.Story);
        Assert.DoesNotContain("Rich Frigate", commanded.Scene.Now.Story);

        // Negative control 3: morale 10 at sea does not trigger mutiny.
        var calm = Start();
        Assert.True(calm.LeavePort().Done);
        calm.Company.Morale = 10;
        calm.Company.Grief = 0;
        calm.Company.Chest = 20000;
        calm.Pass(1);
        Assert.Null(calm.Scene);
    }

    // -------------------------------------------------------------------------
    // Issue #196: Officers & flagship skills
    // -------------------------------------------------------------------------

    [Fact]
    public void Issue196_1_Officer_recruitment_constraints_and_prize_passenger_decline_or_accept()
    {
        var c = Start();
        c.Company.Fortune = 5000;
        foreach (var job in Enum.GetValues<Job>())
        {
            var sample = new Officer { Id = "x", Name = "Sample", Job = job, Temperament = Disposition.Steady, Skill = 2 };
            Assert.False(string.IsNullOrWhiteSpace(c.SpecialistEffect(sample)));
        }

        // Capture a merchant carrying a specialist passenger: decline and keep prize.
        var passengerId = c.Rules.Data.Officers.Roster.First(p => p.Value.Passenger).Key;
        var passengerJob = c.Rules.Data.Officers.Roster[passengerId].Job;
        Assert.True(c.LeavePort().Done);
        var merchant = c.State.Vessels.First(v => v.Trade == Trade.Merchant && v.Nation == Nation.Spain);
        merchant.Passenger = passengerId;
        merchant.Lying = false;
        merchant.Position = c.Player.Position + new Vec2(120, 0);
        merchant.Way = [merchant.Position, c.Rules.Chart.Places[merchant.To]];
        c.State.UntilLooked = 0;
        c.Step();
        var hull = c.World.Find(merchant.Ship)!;
        c.Player.Fit(crew: c.Flagship.MinCrew + hull.Class.MinCrew + 20);
        c.Take(hull);

        Assert.Equal(passengerId, c.PrizeSpecialist?.Id);
        Assert.Null(c.CannotSignSpecialist);
        // Decline passenger (do not sign) and keep prize cleanly.
        Assert.True(c.DecidePrize(PrizeFate.Keep).Done);
        Assert.Single(c.State.Prizes);
        Assert.DoesNotContain(c.State.Officers, o => o.Id == passengerId);

        // Negative control 1: duplicate job blocks passenger invitation with clear reason.
        var dup = Start();
        Hire(dup, passengerJob);
        Assert.True(dup.LeavePort().Done);
        var m2 = dup.State.Vessels.First(v => v.Trade == Trade.Merchant && v.Nation == Nation.Spain);
        m2.Passenger = passengerId;
        m2.Lying = false;
        m2.Position = dup.Player.Position + new Vec2(120, 0);
        m2.Way = [m2.Position, dup.Rules.Chart.Places[m2.To]];
        dup.State.UntilLooked = 0;
        dup.Step();
        dup.Take(dup.World.Find(m2.Ship)!);
        Assert.Contains("already have", dup.CannotSignSpecialist, StringComparison.OrdinalIgnoreCase);
        Assert.False(dup.SignSpecialist().Done);

        // Negative control 2: full 6-slot roster blocks shore recruitment with no charge.
        var full = Start();
        full.Company.Fortune = 5000;
        foreach (var j in new[] { Job.Quartermaster, Job.Navigator, Job.MasterGunner, Job.Boatswain, Job.Carpenter, Job.Surgeon })
            Hire(full, j);
        var cookProfile = full.Rules.Data.Officers.Roster.First(p => !p.Value.Passenger && p.Value.Job == Job.Cook);
        Assert.True(Call(full, cookProfile.Value.HireAt).Done);
        var candidate = full.Candidates.Single(o => o.Id == cookProfile.Key);
        var purseBefore = full.Purse;
        Assert.Contains("All six", full.CannotRecruit(candidate), StringComparison.OrdinalIgnoreCase);
        Assert.False(full.RecruitOfficer(candidate).Done);
        Assert.Equal(purseBefore, full.Purse);
    }

    [Fact]
    public void Issue196_2_and_3_Navigator_speed_detached_command_suspension_and_storm_range()
    {
        var c = Start();
        var baseSailing = c.SailingFactor;
        var nav = Hire(c, Job.Navigator, skill: 2);
        Assert.Equal(1.07, c.SailingFactor / baseSailing, 6);

        // Storm warning just outside vs just inside 1.5x lookout range.
        Assert.True(c.LeavePort().Done);
        const int radius = 400;
        var range = c.LookoutRange * 1.5;
        c.World.Weather!.Brew(c.Player.Position + new Vec2(radius + range + 1, 0), radius, 60);
        Assert.Null(c.NavigatorWarning);
        c.World.Weather.Brew(c.Player.Position + new Vec2(radius + range - 1, 0), radius, 60);
        Assert.Contains("bearing 090°", c.NavigatorWarning);
        Assert.Contains("m to its edge", c.NavigatorWarning);

        // Assign navigator to a prize: keeps roster slot, suspends sailing speed & storm range.
        Assert.True(Call(c, "tortuga").Done);
        var prize = Attach(c);
        Assert.True(c.Assign(prize, nav).Done);
        Assert.Single(c.State.Officers);
        Assert.Null(c.Aboard(Job.Navigator));
        Assert.Equal(baseSailing, c.SailingFactor, 6);
        Assert.Equal(1.0, c.FittingsTravelFactor(prize), 6); // negative control: prize does not gain navigator factor

        Assert.True(c.LeavePort().Done);
        c.World.Weather!.Brew(c.Player.Position + new Vec2(radius + range - 1, 0), radius, 60);
        Assert.Null(c.NavigatorWarning); // negative control: extended warning gone when navigator is away

        // Recall navigator: restores 7% sailing bonus immediately.
        Assert.True(Call(c, "tortuga").Done);
        Assert.True(c.Assign(prize, null).Done);
        Assert.Equal(1.07, c.SailingFactor / baseSailing, 6);
    }

    [Fact]
    public void Issue196_4_Cook_vs_boatswain_tradeoff_and_reassignment_controls()
    {
        var c = Start();
        var cook = Hire(c, Job.Cook, skill: 2);
        var bosun = Hire(c, Job.Boatswain, skill: 2);
        Assert.Contains("+6 target morale", c.SpecialistEffect(cook));
        Assert.Contains($"+{0.12:P0} boarding", c.SpecialistEffect(bosun));
        Assert.Contains($"+{0.20:P0} sail work", c.SpecialistEffect(bosun));

        // Docked: cook adds 0.
        Assert.Equal(0, c.MoraleCauses.Where(x => x.Why.Contains(cook.Name)).Sum(x => x.Points));

        // Fed at sea: cook adds +3 per skill (+6); boatswain adds +12% boarding and +20% sail work.
        Assert.True(c.LeavePort().Done);
        c.Step();
        Assert.Equal(6, c.MoraleCauses.Where(x => x.Why.Contains(cook.Name)).Sum(x => x.Points));
        Assert.Equal(1.12, c.BoardingFactor, 6);
        Assert.Equal(1.20, c.Player.Effects.SailWork, 6);

        // Negative control 1: cook bonus vanishes when provisions run out or crew is hungry.
        c.Company.Cargo[Good.Provisions] = 0;
        Assert.Equal(0, c.MoraleCauses.Where(x => x.Why.Contains(cook.Name)).Sum(x => x.Points));
        c.Company.Cargo[Good.Provisions] = 10;
        c.Company.Hungry = 1;
        Assert.Equal(0, c.MoraleCauses.Where(x => x.Why.Contains(cook.Name)).Sum(x => x.Points));

        // Negative control 2: reassigning boatswain to a prize suspends boarding and sail-work bonuses.
        Assert.True(Call(c, "tortuga").Done);
        var prize = Attach(c);
        Assert.True(c.Assign(prize, bosun).Done);
        Assert.Equal(1.0, c.BoardingFactor, 6);
        Assert.Equal(1.0, c.Player.Effects.SailWork, 6);
    }

    [Fact]
    public void Issue196_5_Officer_warning_thresholds_promise_rewards_and_departure_conditions()
    {
        var c = Start();
        var officer = Hire(c, Job.Carpenter, skill: 2);
        officer.Loyalty = 30;
        Assert.True(c.LeavePort().Done);
        c.Pass(1);
        // Negative control 1: loyalty == 30 does not start a warning.
        Assert.False(c.HasOfficerWarning(officer));

        // Loyalty 29 starts a 45-day warning, visible in OfficerReport.
        officer.Loyalty = 29;
        c.Pass(1);
        Assert.True(c.HasOfficerWarning(officer));
        Assert.Equal(c.Day + 45, officer.WarnedUntil, 6);
        Assert.Contains("38", c.OfficerReport(officer));

        // Negative control 2: loyalty 37 does not clear warning; 38 clears it.
        officer.Loyalty = 37;
        c.Pass(1);
        Assert.True(c.HasOfficerWarning(officer));
        officer.Loyalty = 38;
        c.Pass(1);
        Assert.False(c.HasOfficerWarning(officer));

        // Fulfilling a promise adds +1 skill (capped at 3), +25 loyalty, and +3 word.
        var questCareer = Start();
        questCareer.Company.Fortune = 5000;
        var (id, profile) = questCareer.Rules.Data.Officers.Roster.First(p => !p.Value.Passenger && p.Value.SettleAt is not null);
        Assert.True(Call(questCareer, profile.HireAt).Done);
        Assert.True(questCareer.RecruitOfficer(questCareer.Candidates.Single(o => o.Id == id)).Done);
        var quester = questCareer.State.Officers.Single(o => o.Id == id);
        quester.Skill = 2;
        quester.Loyalty = 50;
        var wordBefore = questCareer.State.Renown.Word;
        Assert.True(questCareer.ChooseOfficer(quester, "promise").Done);
        Assert.True(Call(questCareer, profile.AskAt).Done);
        Assert.True(questCareer.ChooseOfficer(quester, "ask").Done);
        Assert.True(Call(questCareer, profile.SettleAt!).Done);
        if (profile.Good is { } good) questCareer.Company.Cargo[good] = profile.Tons;
        Assert.True(questCareer.ChooseOfficer(quester, "settle").Done);
        Assert.Equal(3, quester.Skill);
        Assert.Equal(75, quester.Loyalty);
        var expectedWord = Math.Clamp(wordBefore + 3 * (1.3 - wordBefore / 100), 0, 100);
        Assert.Equal(expectedWord, questCareer.State.Renown.Word, 6);

        // Negative control 3: expired warning stays inert at sea and executes only on entering port.
        var exp = Start();
        var reckless = Hire(exp, Job.MasterGunner);
        reckless.Loyalty = 15;
        exp.Company.Chest = 1000;
        Assert.True(exp.LeavePort().Done);
        exp.Pass(1);
        Assert.True(exp.HasOfficerWarning(reckless));
        exp.Pass(46);
        Assert.Contains(reckless, exp.State.Officers); // still aboard at sea
        Assert.Equal(1000, exp.Company.Chest);
        Assert.True(Call(exp, "tortuga").Done);
        Assert.DoesNotContain(reckless, exp.State.Officers);
        Assert.Contains(reckless.Id, exp.State.DepartedOfficers);
        Assert.Equal(820, exp.Company.Chest);
    }

    [Theory]
    [InlineData(30, 33.0, "+3 now: 30 → 33", "word 30 to 33 of 100")]
    [InlineData(50, 52.4, "+2.4 now: 50 → 52.4", "word 50 to 52.4 of 100")]
    [InlineData(80, 81.5, "+1.5 now: 80 → 81.5", "word 80 to 81.5 of 100")]
    [InlineData(100, 100.0, "+0 now: 100 → 100", "word 100 to 100 of 100")]
    public void Issue196_5_Officer_promise_word_quote_settlement_and_log_match_across_word_levels(
        double startWord, double expectedEndWord, string expectedPreview, string expectedLogChange)
    {
        var c = Start();
        c.Company.Fortune = 5000;
        var profile = c.Rules.Data.Officers.Roster["maryBlake"];
        Assert.True(Call(c, profile.HireAt).Done);
        Assert.True(c.RecruitOfficer(c.Candidates.Single(o => o.Id == "maryBlake")).Done);
        var mary = c.State.Officers.Single(o => o.Id == "maryBlake");
        mary.Skill = 2;
        mary.Loyalty = 50;

        Assert.True(c.ChooseOfficer(mary, "promise").Done);
        Assert.True(Call(c, profile.AskAt).Done);
        Assert.True(c.ChooseOfficer(mary, "ask").Done);
        Assert.True(Call(c, profile.SettleAt!).Done);
        c.State.Renown.Word = startWord;

        // Both the Officers banner and the live settle button advertise base + computed scaled Word accurately.
        Assert.Contains("+3 base word", c.OfficerPromiseRewardSummary);
        Assert.Contains(expectedPreview, c.OfficerPromiseRewardSummary);
        Assert.DoesNotContain("+3 word", c.OfficerPromiseRewardSummary);

        var settleChoice = c.OfficerChoices(mary).Single(ch => ch.Key == "settle");
        Assert.Null(settleChoice.Closed);
        Assert.Contains("+1 skill (2 → 3)", settleChoice.Title);
        Assert.Contains("+25 loyalty", settleChoice.Title);
        Assert.Contains("+3 base word", settleChoice.Title);
        Assert.Contains(expectedPreview, settleChoice.Title);

        Assert.True(c.ChooseOfficer(mary, "settle").Done);
        Assert.Equal(3, mary.Skill);
        Assert.Equal(75, mary.Loyalty);
        Assert.Equal(expectedEndWord, c.State.Renown.Word, 6);

        var wordLog = c.Log.Last(entry => entry.Kind == LogKind.Name && entry.Text.Contains(mary.Name));
        Assert.Equal(expectedLogChange, wordLog.Change);

        // Negative control: second settlement is rejected and leaves Word/skill/loyalty unchanged.
        Assert.False(c.ChooseOfficer(mary, "settle").Done);
        Assert.Equal(expectedEndWord, c.State.Renown.Word, 6);
        Assert.Equal(3, mary.Skill);
        Assert.Equal(75, mary.Loyalty);
    }

    [Fact]
    public void Issue196_5_Max_skill_officer_promise_preview_notes_skill_cap_and_does_not_exceed_three()
    {
        var c = Start();
        c.Company.Fortune = 5000;
        var profile = c.Rules.Data.Officers.Roster["inesVidal"];
        Assert.True(Call(c, profile.HireAt).Done);
        Assert.True(c.RecruitOfficer(c.Candidates.Single(o => o.Id == "inesVidal")).Done);
        var ines = c.State.Officers.Single(o => o.Id == "inesVidal");
        Assert.Equal(3, ines.Skill);
        ines.Loyalty = 50;

        Assert.True(c.ChooseOfficer(ines, "promise").Done);
        Assert.True(Call(c, profile.AskAt).Done);
        Assert.True(c.ChooseOfficer(ines, "ask").Done);
        Assert.True(Call(c, profile.SettleAt!).Done);
        c.State.Renown.Word = 50;

        var settleChoice = c.OfficerChoices(ines).Single(ch => ch.Key == "settle");
        Assert.Contains("skill 3/3 (max)", settleChoice.Title);
        Assert.Contains("+2.4 now: 50 → 52.4", settleChoice.Title);
        Assert.True(c.ChooseOfficer(ines, "settle").Done);
        Assert.Equal(3, ines.Skill);
        Assert.Equal(75, ines.Loyalty);
        Assert.Equal(52.4, c.State.Renown.Word, 6);
    }

    // -------------------------------------------------------------------------
    // Issue #197: Tavern advice
    // -------------------------------------------------------------------------

    [Fact]
    public void Issue197_1_Repeatable_topics_and_independent_one_time_states()
    {
        var c = Start();
        Assert.True(Call(c, "antigua").Done);
        c.State.Ports["antigua"].Heat = 6;
        c.State.Standing[Nation.England] = 10;
        c.Company.Fortune = 5000;
        Assert.True(c.AcceptHonour().Done);

        var service = c.BartenderService();
        var fitting = c.BartenderFitting(Fitting.CleanHull);
        var intro = c.BartenderCourtship();
        Assert.True(c.GuardInterceptsTavern);
        Assert.NotNull(c.PendingTavernRecognition());

        Assert.True(c.SettleTavernGuard("leave").Done);
        Assert.NotNull(c.AcknowledgeTavernRecognition());

        var loaded = Reload(c);
        Assert.False(loaded.GuardInterceptsTavern);
        Assert.Null(loaded.PendingTavernRecognition());
        Assert.Equal(service, loaded.BartenderService());
        Assert.Equal(fitting, loaded.BartenderFitting(Fitting.CleanHull));
        Assert.Equal(intro, loaded.BartenderCourtship());

        // Negative control 1: settled watch cannot be settled a second time.
        Assert.False(loaded.SettleTavernGuard("leave").Done);

        // Negative control 2: Envoy cover cannot consult bartender topics.
        for (ulong seed = 1; seed <= 32; seed++)
        {
            var cov = Start(seed);
            cov.State.Standing[Nation.Spain] = -100;
            Assert.False(Call(cov, "havana").Done);
            if (!cov.EnterUnderCover(ShoreCover.Envoy, ShoreWatch.Night, ShoreBribe.Generous).Done) continue;
            Assert.False(cov.CanConsultBartender);
            Assert.Null(cov.BartenderService());
            Assert.Null(cov.BartenderWanted());
            Assert.Empty(cov.BartenderWantedLeads());
            return;
        }
        Assert.Fail("Could not establish Envoy cover control.");
    }

    [Fact]
    public void Issue197_2_Outside_letters_vs_location_filtered_30_day_historical_report()
    {
        var c = Start();
        Assert.True(Call(c, "portRoyal").Done);
        c.State.Notebook.Clear();
        var prices = Career.Goods.ToDictionary(g => g, g => (int)Math.Round(c.Rules.Data.Goods[g].Price));
        string[] ports = ["tortuga", "havana", "baracoa", "antigua", "curacao"];
        for (var i = 0; i < ports.Length; i++)
            c.State.Notebook[ports[i]] = new Report(ports[i], $"Packet {i + 1}", i + 1, 1000, 0, 0, 200, "Gov", "", prices);
        c.State.Notebook["portRoyal"] = new Report("portRoyal", "Here", 99, 1000, 0, 0, 200, "Gov", "", prices);
        c.State.Notebook["santiago"] = new Report("santiago", "Your own visit", 99, 1000, 0, 0, 200, "Gov", "", prices);

        var letters = c.Rumours();
        Assert.Equal(4, letters.Count);
        Assert.DoesNotContain(letters, l => l.Contains("Port Royal") || l.Contains("Santiago"));

        var day30 = new DateOnly(1692, 6, 7).AddDays(30);
        c.World.Skip(day30.DayNumber - c.Date.DayNumber);
        c.State.Calendar = (int)c.Day;
        c.State.Moved = c.Day;

        var report = c.TavernReport();
        Assert.NotNull(report);
        Assert.Equal("Port Royal earthquake", report!.Title);
        Assert.Contains(c.HistoryReports, h => h.Title == report.Title);

        // Negative control 1: wrong location returns null.
        c.State.InPort = "tortuga";
        Assert.Null(c.TavernReport());

        // Negative control 2: day 31 expires the historical report.
        c.State.InPort = "portRoyal";
        c.World.Skip(1);
        c.State.Calendar = (int)c.Day;
        c.State.Moved = c.Day;
        Assert.Null(c.TavernReport());
    }

    [Fact]
    public void Issue197_2_History_report_index_selects_non_first_citation_explicitly()
    {
        var c = Start();
        var afterWreck = new DateOnly(1715, 8, 10);
        c.World.Skip(afterWreck.DayNumber - c.Date.DayNumber);
        c.State.Calendar = (int)c.Day;
        c.State.Moved = c.Day;

        Assert.Equal(4, c.HistoryReports.Count);
        Assert.Equal("The treasure fleet wreck", c.HistoryReports[0].Title);
        Assert.Equal(0, c.HistoryReportIndex("The treasure fleet wreck"));
        Assert.Equal(2, c.HistoryReportIndex("Port Royal earthquake"));
        Assert.Equal("Port Royal earthquake", c.HistoryReports[c.HistoryReportIndex("Port Royal earthquake")].Title);
        Assert.Equal(3, c.HistoryReportIndex("Tremors in Jamaica"));

        // Negative controls: absent, empty or null titles never alias to index 0.
        Assert.Equal(-1, c.HistoryReportIndex("No such report"));
        Assert.Equal(-1, c.HistoryReportIndex(""));
        Assert.Equal(-1, c.HistoryReportIndex(null));
    }

    [Fact]
    public void Issue197_3_Fitting_lead_for_already_fitted_flagship_and_closed_yard_warning()
    {
        var c = Start();
        Assert.True(Call(c, "portRoyal").Done);
        var local = c.FittingOffers.First();
        c.State.Fittings.Add(local);
        var localLead = Assert.IsType<TavernAdvice>(c.BartenderFitting(local));
        Assert.Equal("portRoyal", localLead.Port);

        // Close every port offering a rare fitting (e.g., BronzeCannon).
        var rare = Fitting.BronzeCannon;
        var sellers = c.WhereFitted(rare).ToArray();
        Assert.NotEmpty(sellers);
        foreach (var seller in sellers)
        {
            var ruler = c.RulerOf(seller);
            if (Career.Crowns.Contains(ruler)) c.State.Standing[ruler] = -100;
        }
        // Only assert closed-yard fallback if all sellers are crown ports (none open).
        if (sellers.All(p => c.Refusal(p) is not null))
        {
            var closed = Assert.IsType<TavernAdvice>(c.BartenderFitting(rare));
            Assert.Contains("closed", closed.Text, StringComparison.OrdinalIgnoreCase);
            Assert.NotNull(c.Refusal(closed.Port!));
        }

        // Negative control: invalid enum returns null.
        Assert.Null(c.BartenderFitting((Fitting)999));
    }

    [Fact]
    public void Issue197_4_Shore_contact_priority_and_minor_haven_present_vs_away_captain()
    {
        var c = Start();
        Assert.True(Call(c, "tortuga").Done);
        var contact = c.Rules.Data.Partners.First(p => !c.Town(p.Port).Haven && c.IsActivePort(p.Port));
        c.State.Partners.Add(new Partner { Id = contact.Id, Relationship = Relationship.Partners });
        var committed = Assert.IsType<TavernAdvice>(c.BartenderCourtship());
        Assert.Equal(contact.Port, committed.Port);
        Assert.Contains(contact.Name, committed.Text);

        // Closed harbour for committed partner gives explicit access advice.
        c.State.Standing[c.RulerOf(contact.Port)] = -100;
        var closedPartner = Assert.IsType<TavernAdvice>(c.BartenderCourtship());
        Assert.Contains("closed", closedPartner.Text, StringComparison.OrdinalIgnoreCase);

        // Negative control 1: estranged/betrayed partner is neither committed nor suggested as unmet.
        var betrayed = Start();
        Assert.True(Call(betrayed, "tortuga").Done);
        betrayed.State.Partners.Add(new Partner { Id = contact.Id, Relationship = Relationship.Estranged, Betrayed = true });
        Assert.DoesNotContain(contact.Name, betrayed.BartenderCourtship()?.Text ?? "");

        // Minor haven: direct passage talk works only when the named ship is lying at this haven.
        var havenCareer = Start();
        var haven = Visit(havenCareer, SettlementKind.Haven);
        var home = havenCareer.MajorHavenFor(haven)!;
        var two = havenCareer.State.Rivals.Where(r => r.Status == RivalStatus.Active && havenCareer.RivalShip(r) is not null).Take(2).ToArray();
        two[0].Home = home;
        two[1].Home = home;
        havenCareer.RivalShip(two[0])!.Lying = true;
        havenCareer.RivalShip(two[0])!.MinorHavenCall = haven.Mark;
        havenCareer.RivalShip(two[0])!.To = "baracoa";
        havenCareer.RivalShip(two[1])!.Lying = false;
        havenCareer.RivalShip(two[1])!.MinorHavenCall = null;

        Assert.Contains(two[0], havenCareer.HavenContacts(haven));
        Assert.Contains(two[1], havenCareer.HavenContacts(haven));
        Assert.Contains(two[0], havenCareer.SettlementRivals(haven));
        Assert.DoesNotContain(two[1], havenCareer.SettlementRivals(haven));
        Assert.True(havenCareer.HearSettlementRival(haven, two[0]).Done);
        // Negative control 2: away captain is refused for direct passage talk.
        Assert.False(havenCareer.HearSettlementRival(haven, two[1]).Done);
    }

    [Fact]
    public void Issue197_5_Poor_town_governor_hint_and_one_time_milestone_recognition()
    {
        var c = Start();
        Assert.True(Call(c, "portRoyal").Done);
        c.State.Missions.RemoveAll(m => m.State == Progress.Offered);
        c.State.Ports["portRoyal"].Men = 0;
        c.Player.Fit(1, 1, guns: c.Flagship.Guns);

        c.State.Ports["portRoyal"].Wealth = 60;
        Assert.DoesNotContain("governor", c.BartenderService()!.Text, StringComparison.OrdinalIgnoreCase);

        c.State.Ports["portRoyal"].Wealth = 59;
        var poor = c.BartenderService()!;
        Assert.Contains("governor", poor.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("provisions", poor.Text, StringComparison.OrdinalIgnoreCase);

        // Negative control 1: higher-priority service need still takes precedence at low wealth.
        c.State.Ports["portRoyal"].Men = 25;
        Assert.Contains("hands", c.BartenderService()!.Text, StringComparison.OrdinalIgnoreCase);

        // Negative control 2: pirate haven below 60 wealth does not emit a crown governor hint.
        var haven = Start();
        Assert.True(Call(haven, "tortuga").Done);
        haven.State.Missions.RemoveAll(m => m.State == Progress.Offered);
        haven.State.Ports["tortuga"].Men = 0;
        haven.Player.Fit(1, 1, guns: haven.Flagship.Guns);
        haven.State.Ports["tortuga"].Wealth = 20;
        Assert.DoesNotContain("governor", haven.BartenderService()!.Text, StringComparison.OrdinalIgnoreCase);

        // One-time promotion & Top Ten recognition: consumes once, persists, preserves advice.
        c.State.Standing[Nation.England] = 10;
        c.Company.Fortune = 5000;
        Assert.True(c.AcceptHonour().Done);
        var promo = c.AcknowledgeTavernRecognition();
        Assert.NotNull(promo);
        Assert.Contains("Privateer", promo);
        Assert.Null(c.AcknowledgeTavernRecognition()); // Negative control 3: does not repeat.
        var loaded = Reload(c);
        Assert.Null(loaded.PendingTavernRecognition());
        Assert.NotNull(loaded.BartenderService());
    }

    // -------------------------------------------------------------------------
    // Issue #198: Tavern sightings
    // -------------------------------------------------------------------------

    [Fact]
    public void Issue198_1_Inbound_departed_and_stationary_wanted_targets_differentiated()
    {
        var c = Start();
        Assert.True(Call(c, "tortuga").Done);
        c.Pass(5);
        var ids = c.Rules.Data.Fugitives.Keys.Take(3).ToArray();
        Assert.Equal(3, ids.Length);

        Vessel MakeGetaway(string id, string from, string to, double daysAgo)
        {
            var dossier = c.Rules.Data.Fugitives[id];
            var kind = c.Rules.Ships["sloop"];
            var path = c.Rules.Chart.RouteFrom(c.Rules.Chart.Places[from], to);
            var ship = new Vessel
            {
                Id = c.State.NextVessel++, Name = dossier.Ship, Kind = "sloop", Nation = Nation.Pirates, Trade = Trade.Merchant, Temper = "cautious",
                From = from, To = to, Position = path[0], Way = path, Along = 40, Cargo = [], Gold = 0,
                Crew = kind.MinCrew + 5, Guns = 2, Hull = 1, Sails = .8, SailsOn = c.Day - daysAgo, Lying = false, Ship = -1,
            };
            c.State.Vessels.Add(ship);
            c.State.Fugitives[id] = new Fugitive
            {
                Id = id, Opened = c.Day - daysAgo - 1, HidingPlace = 0, EscapeExit = FugitiveExit.NorthGate, PaidWitness = null,
                Status = FugitiveStatus.Fled, Vessel = ship.Id, HidingPort = from,
                Heard = [FugitiveWitness.Lamplighter, FugitiveWitness.Hawker, FugitiveWitness.WharfClerk],
            };
            return ship;
        }

        var inbound = MakeGetaway(ids[0], "baracoa", "tortuga", 2);
        var departed = MakeGetaway(ids[1], "tortuga", "baracoa", 2);
        c.State.Fugitives[ids[2]] = new Fugitive
        {
            Id = ids[2], Opened = c.Day, HidingPlace = 0, EscapeExit = FugitiveExit.NorthGate, PaidWitness = null,
            Status = FugitiveStatus.Investigating, HidingPort = "portRoyal",
        };

        var leads = c.BartenderWantedLeads();
        var inboundLead = leads.Single(l => l.Text.Contains(inbound.Name));
        Assert.Contains("inbound here", inboundLead.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Baracoa", inboundLead.Text);
        Assert.Contains("2 days ago", inboundLead.Text);
        Assert.Equal("tortuga", inboundLead.Port);

        var departedLead = leads.Single(l => l.Text.Contains(departed.Name));
        Assert.Contains("sailed from here 2 days ago", departedLead.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("heading ", departedLead.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("baracoa", departedLead.Port);

        var stationaryLead = leads.Single(l => l.Port == "portRoyal");
        Assert.Contains("stationary ashore", stationaryLead.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("witnesses", stationaryLead.Text, StringComparison.OrdinalIgnoreCase);

        // Negative control 1: expired warrant disappears from wanted leads.
        c.State.Fugitives[ids[2]] = new Fugitive
        {
            Id = ids[2], Opened = Math.Max(0, c.Day - 50), HidingPlace = 0, EscapeExit = FugitiveExit.NorthGate, PaidWitness = null,
            Status = FugitiveStatus.Investigating, HidingPort = "portRoyal",
        };
        c.Pass(50);
        Assert.DoesNotContain(c.BartenderWantedLeads(), l => l.Port == "portRoyal");
    }

    [Fact]
    public void Issue198_2_and_3_Simultaneous_sightings_quiet_state_bounty_and_observation_only()
    {
        var c = Start();
        Assert.True(Call(c, "tortuga").Done);
        foreach (var v in c.State.Vessels) v.Lying = true;
        var here = c.Rules.Chart.Aim("tortuga");

        // Quiet state when no vessel is within 4500 m.
        Assert.Empty(c.BarmaidLeads());

        // Negative control 1: vessel at 4501 m stays outside reach.
        var far = c.State.Vessels.First(v => v.Trade == Trade.Pirate);
        far.From = "tortuga";
        far.To = "baracoa";
        far.Position = here + new Vec2(4501, 0);
        far.Way = [far.Position, c.Rules.Chart.Aim("baracoa")];
        far.Lying = false;
        Assert.Empty(c.BarmaidLeads());
        far.Lying = true;

        Vessel Place(Trade trade, double dist)
        {
            var v = c.State.Vessels.First(x => x.Trade == trade && x.Lying);
            v.From = "tortuga";
            v.To = "baracoa";
            v.Position = here + new Vec2(dist, 0);
            v.Way = [here, c.Rules.Chart.Aim("baracoa")];
            v.Cargo.Clear();
            v.Dispatch = null;
            v.Passenger = null;
            v.Lying = false;
            return v;
        }

        var merchant = Place(Trade.Merchant, 100);
        merchant.Cargo[Good.Luxuries] = 10;
        var goldBefore = merchant.Gold;
        var transport = Place(Trade.Warship, 120);
        transport.Dispatch = new Dispatch("baracoa", Consignment.Payroll, null);
        var pirate = Place(Trade.Pirate, 140);
        pirate.Gold = 320;
        var specVessel = Place(Trade.Merchant, 160);
        var specId = c.Rules.Data.Officers.Roster.First(p => p.Value.Passenger).Key;
        specVessel.Passenger = specId;
        var vesselCount = c.State.Vessels.Count;

        var leads = c.BarmaidLeads().ToDictionary(l => l.Kind);
        Assert.Equal(4, leads.Count);
        Assert.Contains("worth roughly", leads[BarmaidLeadKind.Cargo].Detail, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("roughly", leads[BarmaidLeadKind.Pirate].Detail, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("vacant place", leads[BarmaidLeadKind.Specialist].Detail, StringComparison.OrdinalIgnoreCase);

        foreach (var lead in leads.Values) Assert.True(c.RecordTavernLead(lead).Done);
        Assert.Equal(goldBefore, merchant.Gold);
        Assert.Equal(10, merchant.Cargo[Good.Luxuries]);
        Assert.Equal(vesselCount, c.State.Vessels.Count);

        // Negative control 2: duplicate recording is rejected.
        Assert.False(c.RecordTavernLead(leads[BarmaidLeadKind.Cargo]).Done);

        // Negative control 3: filled job marks specialist lead with block reason instead of vacant place.
        Hire(c, c.Rules.Data.Officers.Roster[specId].Job);
        var blockedSpec = c.BarmaidLeads().Single(l => l.Kind == BarmaidLeadKind.Specialist);
        Assert.Contains("already have", blockedSpec.Detail, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("vacant place", blockedSpec.Detail, StringComparison.OrdinalIgnoreCase);

        // Hostile bounty warning & non-hostile negative control.
        c.State.Standing[Nation.Spain] = -39;
        Assert.Equal(0, c.Bounty(Nation.Spain));
        Assert.Null(c.TavernBountyWarning());
        c.State.Standing[Nation.Spain] = -70;
        Assert.True(c.Bounty(Nation.Spain) > 0);
        Assert.Contains("Spain", c.TavernBountyWarning());
    }

    [Fact]
    public void Issue198_4_and_5_Silver_convoy_range_replacement_waiting_and_expiry()
    {
        var c = Start();
        Assert.True(Call(c, "santiago").Done);
        var at = c.Rules.Chart.Places["santiago"];
        var merchants = c.State.Vessels.Where(v => v.Nation == Nation.Spain && v.Trade == Trade.Merchant).Take(2).ToArray();
        var escort = c.State.Vessels.First(v => v.Nation == Nation.Spain && v.Trade == Trade.Warship);
        c.State.SilverConvoy = new SilverConvoy
        {
            Year = c.Date.Year, GatheringPort = "santiago", DeparturePort = "havana",
            Transports = merchants.Select(v => v.Id).ToList(), Escort = escort.Id,
            Leg = SilverConvoyLeg.Coasting, Stops = ["santiago", "havana"], StopIndex = 1,
        };
        c.State.LastSilverConvoyYear = c.Date.Year;
        foreach (var v in merchants.Append(escort))
        {
            v.From = "santiago";
            v.To = "havana";
            v.Lying = false;
            v.Way = [at, c.Rules.Chart.Places["havana"]];
            v.Position = at + new Vec2(2301, 0);
        }

        // Negative control 1: just outside 2300 m refuses and keeps SilverConvoyLead null.
        Assert.NotNull(c.CannotAskAboutSilverConvoy);
        Assert.False(c.AskAboutSilverConvoy().Done);
        Assert.Null(c.SilverConvoyLead);

        // Inside 2300 m records route and ship count.
        merchants[0].Position = at + new Vec2(2299, 0);
        Assert.Null(c.CannotAskAboutSilverConvoy);
        Assert.True(c.AskAboutSilverConvoy().Done);
        Assert.Equal("santiago", c.SilverConvoyLead!.From);
        Assert.Equal("havana", c.SilverConvoyLead.To);
        Assert.Equal(3, c.SilverConvoyLead.Ships);

        // Replace same category, wait 1 day, and verify 30-day & invalidation expiry.
        foreach (var v in c.State.Vessels) v.Lying = true;
        var here = c.Rules.Chart.Aim("santiago");
        var p1 = c.State.Vessels.First(v => v.Trade == Trade.Pirate);
        p1.From = "santiago"; p1.To = "havana"; p1.Position = here + new Vec2(100, 0);
        p1.Way = [here, c.Rules.Chart.Aim("havana")]; p1.Lying = false;
        var first = c.BarmaidLeads().Single(l => l.Kind == BarmaidLeadKind.Pirate);
        Assert.True(c.RecordTavernLead(first).Done);

        var dayBeforeWait = c.Date.DayNumber;
        Assert.True(c.WaitForTavernNews().Done);
        Assert.Equal(dayBeforeWait + 1, c.Date.DayNumber);

        var p2 = c.State.Vessels.First(v => v.Trade == Trade.Pirate && v.Id != p1.Id);
        p2.From = "santiago"; p2.To = "havana"; p2.Position = here + new Vec2(80, 0);
        p2.Way = [here, c.Rules.Chart.Aim("havana")]; p2.Lying = false;
        p1.Lying = true;
        var second = c.BarmaidLeads().Single(l => l.Kind == BarmaidLeadKind.Pirate);
        Assert.True(c.RecordTavernLead(second).Done);
        Assert.Single(c.State.TavernReports, r => r.Kind == BarmaidLeadKind.Pirate);
        Assert.Equal(p2.Id, c.CurrentTavernReports.Single(r => r.Kind == BarmaidLeadKind.Pirate).VesselId);

        // Day 30 still current; day 31 stale and excluded from CurrentTavernReports.
        c.World.Skip(30);
        Assert.True(c.IsBarmaidLeadCurrent(second));
        c.World.Skip(1);
        Assert.False(c.IsBarmaidLeadCurrent(second));
        Assert.Empty(c.CurrentTavernReports);

        // Negative control 2: waiting while at sea refuses.
        Assert.True(c.LeavePort().Done);
        Assert.False(c.WaitForTavernNews().Done);
    }

    [Fact]
    public void Issue198_5_Cargo_sighting_minimum_quantity_rule_distinguishes_reduction_from_growth()
    {
        var c = Start();
        Assert.True(Call(c, "portRoyal").Done);
        foreach (var v in c.State.Vessels) v.Lying = true;

        var here = c.Rules.Chart.Aim("portRoyal");
        var merchant = c.State.Vessels.First(v => v.Trade == Trade.Merchant);
        merchant.From = "portRoyal";
        merchant.To = "baracoa";
        merchant.Position = here + new Vec2(100, 0);
        merchant.Way = [merchant.Position, c.Rules.Chart.Aim("baracoa")];
        merchant.Cargo.Clear();
        merchant.Cargo[Good.Luxuries] = 10;
        merchant.Dispatch = null;
        merchant.Passenger = null;
        merchant.Lying = false;

        var lead10 = c.BarmaidLeads().Single(l => l.Kind == BarmaidLeadKind.Cargo);
        Assert.Equal(10, lead10.Quantity);
        Assert.True(c.RecordTavernLead(lead10).Done);
        Assert.True(c.IsBarmaidLeadCurrent(lead10));
        Assert.Contains(c.ActivePursuitTracks(), t => t.Sighting == lead10);

        // Hold vessel ID, route, SailsOn and Day constant while varying 10 t -> 9 t, 10 t, 11 t.
        merchant.Cargo[Good.Luxuries] = 9;
        Assert.False(c.IsBarmaidLeadCurrent(lead10));
        Assert.Empty(c.CurrentTavernReports);
        Assert.DoesNotContain(c.ActivePursuitTracks(), t => t.Vessel.Id == merchant.Id);
        var lead9 = c.BarmaidLeads().Single(l => l.Kind == BarmaidLeadKind.Cargo);
        Assert.Equal(9, lead9.Quantity);

        merchant.Cargo[Good.Luxuries] = 10;
        Assert.True(c.IsBarmaidLeadCurrent(lead10));
        Assert.Single(c.CurrentTavernReports, r => r == lead10);
        Assert.Contains(c.ActivePursuitTracks(), t => t.Sighting == lead10);

        // Growth (10 t -> 11 t) satisfies the >= minimum-quantity rule so the 10 t sighting stays current
        // and plotted, the old 10 t report cannot be re-recorded unchanged, and the barmaid offers a fresh 11 t replacement.
        merchant.Cargo[Good.Luxuries] = 11;
        Assert.True(c.IsBarmaidLeadCurrent(lead10));
        Assert.Single(c.CurrentTavernReports, r => r == lead10);
        Assert.Contains(c.ActivePursuitTracks(), t => t.Sighting == lead10);
        Assert.False(c.RecordTavernLead(lead10).Done);

        var lead11 = c.BarmaidLeads().Single(l => l.Kind == BarmaidLeadKind.Cargo);
        Assert.Equal(11, lead11.Quantity);
        Assert.True(c.RecordTavernLead(lead11).Done);
        Assert.Equal(lead11, Assert.Single(c.CurrentTavernReports));
        Assert.Contains(c.ActivePursuitTracks(), t => t.Sighting == lead11);
    }

    // -------------------------------------------------------------------------
    // Issue #199: Tavern traveler
    // -------------------------------------------------------------------------

    [Fact]
    public void Issue199_1_2_and_3_Rotation_prices_jewelry_invariance_and_free_city_report()
    {
        var c = Start();
        Assert.True(Call(c, "tortuga").Done);
        c.Company.Fortune = 20000;

        // Four consecutive categories advance by 4 each month; all 4 empty slots can progress Basic -> Improved.
        var month1 = c.GearOffers().ToArray();
        Assert.Equal(4, month1.Length);
        foreach (var basic in month1)
        {
            var purseBefore = c.Purse;
            Assert.True(c.BuyGear(basic).Done);
            Assert.Equal(purseBefore - basic.Price, c.Purse, 6);
            var improved = c.GearOffers().Single(o => o.Kind == basic.Kind);
            Assert.Equal(2, improved.Tier);
            Assert.Equal(basic.Price * 3, improved.Price);
            Assert.True(c.BuyGear(improved).Done);
            Assert.Equal(purseBefore - basic.Price - improved.Price, c.Purse, 6);
        }
        // Fully owned categories are skipped.
        Assert.Empty(c.GearOffers());

        // Next month rotates to 4 fresh categories.
        c.Pass(c.Date.AddMonths(1).DayNumber - c.Date.DayNumber);
        var month2 = c.GearOffers().ToArray();
        Assert.Equal(4, month2.Length);
        Assert.Empty(month2.Select(o => o.Kind).Intersect(month1.Select(o => o.Kind)));

        // Negative control 1: insufficient funds cannot buy and leaves purse intact.
        c.Company.Fortune = 10;
        c.Company.Chest = 0;
        Assert.False(c.BuyGear(month2[0]).Done);
        Assert.Equal(10, c.Purse, 6);

        // Courtship does not alter deterministic rotation (COM-099), and minor market adds exact 10% premium (COM-100).
        var plain = Start();
        var courting = Start();
        var partner = plain.Rules.Data.Partners.First(p => plain.IsActivePort(p.Port));
        Assert.True(Call(plain, partner.Port).Done);
        Assert.True(Call(courting, partner.Port).Done);
        courting.State.Partners.Add(new Partner { Id = partner.Id, Relationship = Relationship.Courtship });
        Assert.Equal(plain.GearOffers().ToArray(), courting.GearOffers().ToArray());

        var minor = Start();
        var euro = Visit(minor, SettlementKind.European);
        foreach (var offer in minor.GearOffers())
        {
            var majorPrice = Career.GearPrice(offer.Kind, offer.Tier, smallSettlement: false);
            Assert.Equal(majorPrice * 11 / 10, offer.Price);
        }
        // Negative control 2: Mission settlement has no travelling equipment market.
        var mission = Start();
        Visit(mission, SettlementKind.Mission);
        Assert.Null(mission.GearMarket);
        Assert.Empty(mission.GearOffers());

        // Free remote city report (COM-103): zero gold, marks ONLY identified city, single-use per market-month.
        var traveler = Start();
        Assert.True(Call(traveler, "tortuga").Done);
        traveler.State.Notebook.Clear();
        var remote = Assert.IsType<string>(traveler.TravelerCityReportPort());
        Assert.NotEqual("tortuga", remote);
        var gold = traveler.Purse;
        Assert.True(traveler.AcceptTravelerCityReport().Done);
        Assert.Equal(gold, traveler.Purse, 6);
        Assert.Equal([remote], traveler.State.Notebook.Keys.ToArray());

        // Negative control 3: second free report in same market-month is refused, and all-known returns null.
        Assert.Null(traveler.TravelerCityReportPort());
        Assert.False(traveler.AcceptTravelerCityReport().Done);

        var allKnown = Start();
        Assert.True(Call(allKnown, "tortuga").Done);
        var stubPrices = Career.Goods.ToDictionary(g => g, _ => 10);
        foreach (var port in allKnown.ActivePorts)
            allKnown.State.Notebook[port] = new Report(port, "Known", 0, 1000, 0, 0, 200, "Gov", "", stubPrices);
        Assert.Null(allKnown.TravelerCityReportPort());
        Assert.False(allKnown.AcceptTravelerCityReport().Done);
    }
}
