using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class ActionAudit254To257Tests
{
    private const string HostilePort = "baracoa";

    // =========================================================================
    // Issue #254 · Covert Visit & Prison Escape (ACN-114 .. ACN-118)
    // =========================================================================

    [Fact]
    public void Cover_guises_compare_day_and_night_watch_costs_and_outcomes_before_commitment()
    {
        var career = HostileOffBaracoa(seed: 7);
        var mDay = career.PlanCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None)!;
        var mNight = career.PlanCover(ShoreCover.Merchant, ShoreWatch.Night, ShoreBribe.None)!;
        var fDay = career.PlanCover(ShoreCover.Fisherman, ShoreWatch.Daylight, ShoreBribe.None)!;
        var fNight = career.PlanCover(ShoreCover.Fisherman, ShoreWatch.Night, ShoreBribe.None)!;
        var eDay = career.PlanCover(ShoreCover.Envoy, ShoreWatch.Daylight, ShoreBribe.None)!;
        var eNight = career.PlanCover(ShoreCover.Envoy, ShoreWatch.Night, ShoreBribe.None)!;

        // Equal detection factors: night helps Merchant (-17 pts) & Fisherman (-4 pts), hurts Envoy (+17 pts).
        Assert.Equal(.17, mDay.Exposure - mNight.Exposure, 6);
        Assert.Equal(.04, fDay.Exposure - fNight.Exposure, 6);
        Assert.Equal(-.17, eDay.Exposure - eNight.Exposure, 6);
        Assert.Equal(6.0, mDay.Delay * 24, 6);
        Assert.Equal(12.0, mNight.Delay * 24, 6);
        Assert.Equal(6.0, eDay.Delay * 24, 6);
        Assert.Equal(12.0, eNight.Delay * 24, 6);

        // Back lane adds 6 hours and cuts 6 pts day / 11 pts night.
        var mDayLane = career.PlanCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None, ShorePassage.BackLane)!;
        var mNightLane = career.PlanCover(ShoreCover.Merchant, ShoreWatch.Night, ShoreBribe.None, ShorePassage.BackLane)!;
        Assert.Equal(.06, mDay.Exposure - mDayLane.Exposure, 6);
        Assert.Equal(.11, mNight.Exposure - mNightLane.Exposure, 6);
        Assert.Equal(12.0, mDayLane.Delay * 24, 6);
        Assert.Equal(18.0, mNightLane.Delay * 24, 6);

        // Negative control 1: invalid enum values return null plan and refuse commitment.
        Assert.Null(career.PlanCover((ShoreCover)99, ShoreWatch.Daylight, ShoreBribe.None));
        Assert.False(career.EnterUnderCover(ShoreCover.Merchant, (ShoreWatch)99, ShoreBribe.None).Done);

        // Negative control 2: open harbour offers no covert plan.
        var friendly = NationTests.Start(7);
        Assert.Null(friendly.PlanCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None));
        Assert.False(friendly.EnterUnderCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None).Done);

        // Negative control 3: once under cover, second plan/entry is refused.
        var ashore = CoverResult(ShoreCover.Merchant, ShoreWatch.Night, caught: false);
        Assert.Null(ashore.PlanCover(ShoreCover.Fisherman, ShoreWatch.Daylight, ShoreBribe.None));
        Assert.False(ashore.EnterUnderCover(ShoreCover.Fisherman, ShoreWatch.Daylight, ShoreBribe.None).Done);
    }

    [Fact]
    public void Cover_bribes_and_disguise_reduce_exposure_and_charge_once_without_double_charging()
    {
        var career = HostileOffBaracoa(seed: 7);
        career.Company.Chest = 200;
        career.Company.Fortune = 0;

        var none = career.PlanCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None)!;
        var discreet = career.PlanCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.Discreet)!;
        var generous = career.PlanCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.Generous)!;
        Assert.Equal(.09, none.Exposure - discreet.Exposure, 6);
        Assert.Equal(.19, none.Exposure - generous.Exposure, 6);
        Assert.Equal(.09, Career.CoverBribeReduction(ShoreBribe.Discreet), 6);
        Assert.Equal(.19, Career.CoverBribeReduction(ShoreBribe.Generous), 6);

        // Disguise tiers subtract 7 pts/tier for Merchant only.
        var fishBefore = career.PlanCover(ShoreCover.Fisherman, ShoreWatch.Daylight, ShoreBribe.None)!.Exposure;
        var envoyBefore = career.PlanCover(ShoreCover.Envoy, ShoreWatch.Daylight, ShoreBribe.None)!.Exposure;
        career.State.Equipment[Gear.Disguise] = 1;
        var t1 = career.PlanCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None)!;
        career.State.Equipment[Gear.Disguise] = 2;
        var t2 = career.PlanCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None)!;
        Assert.Equal(.07, none.Exposure - t1.Exposure, 6);
        Assert.Equal(.14, none.Exposure - t2.Exposure, 6);

        // Negative control 1: disguise does not discount Fisherman or Envoy exposure.
        Assert.Equal(fishBefore, career.PlanCover(ShoreCover.Fisherman, ShoreWatch.Daylight, ShoreBribe.None)!.Exposure, 6);
        Assert.Equal(envoyBefore, career.PlanCover(ShoreCover.Envoy, ShoreWatch.Daylight, ShoreBribe.None)!.Exposure, 6);

        // Negative control 2: insufficient funds blocks commitment with zero charge and zero elapsed time.
        var broke = HostileOffBaracoa(seed: 7);
        (broke.Company.Chest, broke.Company.Fortune) = (49, 0);
        var dayBefore = broke.Day;
        Assert.NotNull(broke.PlanCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.Discreet)!.Blocked);
        Assert.False(broke.EnterUnderCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.Discreet).Done);
        Assert.Equal(49, broke.Purse, 6);
        Assert.Equal(dayBefore, broke.Day, 6);
        Assert.False(broke.UnderCover);

        // Positive + Negative control 3: generous bribe (120) charges exactly once up front and cannot be double-charged.
        var payer = HostileOffBaracoa(seed: 7);
        (payer.Company.Chest, payer.Company.Fortune) = (200, 0);
        payer.EnterUnderCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.Generous);
        Assert.Equal(80, payer.Purse, 6);
        Assert.True(payer.UnderCover);
        Assert.False(payer.EnterUnderCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.Discreet).Done);
        Assert.Equal(80, payer.Purse, 6);
    }

    [Fact]
    public void Merchant_cover_provisions_enforce_premium_disguise_discount_three_ton_cap_and_stops()
    {
        var t0 = CoverResult(ShoreCover.Merchant, ShoreWatch.Daylight, caught: false, disguise: 0);
        var t1 = CoverResult(ShoreCover.Merchant, ShoreWatch.Daylight, caught: false, disguise: 1);
        var t2 = CoverResult(ShoreCover.Merchant, ShoreWatch.Daylight, caught: false, disguise: 2);
        var baseStock = 30.0;
        t0.State.Ports[HostilePort].Stores[Good.Provisions] = baseStock;
        t1.State.Ports[HostilePort].Stores[Good.Provisions] = baseStock;
        t2.State.Ports[HostilePort].Stores[Good.Provisions] = baseStock;

        Assert.Equal(.25, t0.CoverProvisionsPremium, 6);
        Assert.Equal(.15, t1.CoverProvisionsPremium, 6);
        Assert.Equal(.05, t2.CoverProvisionsPremium, 6);
        Assert.True(t0.QuoteCoverProvisions()!.Cost > t1.QuoteCoverProvisions()!.Cost);
        Assert.True(t1.QuoteCoverProvisions()!.Cost > t2.QuoteCoverProvisions()!.Cost);

        // Buy one ton at a time up to 3 tons; inventory, stock, funds update every time.
        t0.Company.Cargo[Good.Sugar] += Math.Max(0, t0.Room - 3.0);
        for (var i = 1; i <= 3; i++)
        {
            var purseBefore = t0.Purse;
            var cargoBefore = t0.Company.Cargo[Good.Provisions];
            var stockBefore = t0.State.Ports[HostilePort].Stores[Good.Provisions];
            var quote = t0.QuoteCoverProvisions()!;
            Assert.Null(quote.Blocked);
            Assert.True(t0.BuyCoverProvisions().Done);
            Assert.Equal(i, t0.CoverProvisionsBought);
            Assert.Equal(purseBefore - quote.Cost, t0.Purse, 6);
            Assert.Equal(cargoBefore + 1, t0.Company.Cargo[Good.Provisions], 6);
            Assert.Equal(stockBefore - 1, t0.State.Ports[HostilePort].Stores[Good.Provisions], 6);
        }
        // 4th ton stops cleanly at boat limit without charging.
        var purseAtCap = t0.Purse;
        Assert.Contains("three tons", t0.QuoteCoverProvisions()!.Blocked!);
        Assert.False(t0.BuyCoverProvisions().Done);
        Assert.Equal(purseAtCap, t0.Purse, 6);

        // Negative control 1: full hold blocks purchase cleanly.
        var fullHold = CoverResult(ShoreCover.Merchant, ShoreWatch.Daylight, caught: false);
        fullHold.Company.Cargo[Good.Sugar] += fullHold.Room;
        var fullPurse = fullHold.Purse;
        Assert.Contains("hold is full", fullHold.QuoteCoverProvisions()!.Blocked!);
        Assert.False(fullHold.BuyCoverProvisions().Done);
        Assert.Equal(fullPurse, fullHold.Purse, 6);

        // Negative control 2: empty port stock blocks purchase cleanly.
        var noStock = CoverResult(ShoreCover.Merchant, ShoreWatch.Daylight, caught: false);
        noStock.State.Ports[HostilePort].Stores[Good.Provisions] = 0;
        var noStockPurse = noStock.Purse;
        Assert.Contains("no provisions", noStock.QuoteCoverProvisions()!.Blocked!);
        Assert.False(noStock.BuyCoverProvisions().Done);
        Assert.Equal(noStockPurse, noStock.Purse, 6);

        // Negative control 3: fisherman and envoy cannot buy covert provisions.
        var fisher = CoverResult(ShoreCover.Fisherman, ShoreWatch.Daylight, caught: false);
        Assert.Null(fisher.QuoteCoverProvisions());
        Assert.False(fisher.BuyCoverProvisions().Done);
    }

    [Fact]
    public void Harbour_arrest_escape_applies_day_night_envoy_wound_and_delay_with_bounds_and_single_retry()
    {
        var dayMerch = CoverResult(ShoreCover.Merchant, ShoreWatch.Daylight, caught: true);
        var nightMerch = CoverResult(ShoreCover.Merchant, ShoreWatch.Night, caught: true);
        var dayEnvoy = CoverResult(ShoreCover.Envoy, ShoreWatch.Daylight, caught: true);
        var nightEnvoy = CoverResult(ShoreCover.Envoy, ShoreWatch.Night, caught: true);

        Assert.Equal(.48, dayMerch.EscapeChance(EscapePassage.Quay), 6);
        Assert.Equal(.70, nightMerch.EscapeChance(EscapePassage.Quay), 6);
        Assert.Equal(.28, dayEnvoy.EscapeChance(EscapePassage.Quay), 6);
        Assert.Equal(.50, nightEnvoy.EscapeChance(EscapePassage.Quay), 6);
        Assert.Equal(.62, dayMerch.EscapeChance(EscapePassage.WaitForRelief), 6);
        Assert.Equal(.84, nightMerch.EscapeChance(EscapePassage.WaitForRelief), 6);

        // Matched wounded vs unwounded arrest (-16 pts) and [0.05, 0.95] cap verification.
        var woundedDayEnvoy = CoverResult(ShoreCover.Envoy, ShoreWatch.Daylight, caught: true, wounded: true);
        Assert.Equal(.12, woundedDayEnvoy.EscapeChance(EscapePassage.Quay), 6);
        Assert.Equal(.26, woundedDayEnvoy.EscapeChance(EscapePassage.WaitForRelief), 6);
        Assert.InRange(woundedDayEnvoy.EscapeChance(EscapePassage.Quay), .05, .95);
        Assert.InRange(nightMerch.EscapeChance(EscapePassage.WaitForRelief), .05, .95);

        // Negative control 1: invalid escape passage is rejected without changing state or time.
        var invalidBefore = dayEnvoy.Day;
        Assert.False(dayEnvoy.ResolveArrest(ArrestChoice.Run, (EscapePassage)99).Done);
        Assert.Equal(invalidBefore, dayEnvoy.Day, 6);
        Assert.False(dayEnvoy.ArrestAshore!.TriedToRun);

        // Negative control 2: LeaveCover cannot bypass an active arrest.
        Assert.False(dayEnvoy.LeaveCover().Done);

        // Positive + Negative control 3: successful run reunites crew intact; failed run wounds & bars BOTH routes.
        var sawEscape = false;
        var sawFail = false;
        for (ulong seed = 1; seed <= 60 && !(sawEscape && sawFail); seed++)
        {
            var probe = HostileOffBaracoa(seed);
            var crewBefore = probe.Player.Crew;
            var chestBefore = probe.Company.Chest;
            if (probe.EnterUnderCover(ShoreCover.Envoy, ShoreWatch.Night, ShoreBribe.None).Done) continue;
            var arrestedDay = probe.Day;
            var run = probe.ResolveArrest(ArrestChoice.Run, EscapePassage.WaitForRelief);
            Assert.Equal(.25, probe.Day - arrestedDay, 6);
            if (run.Done)
            {
                Assert.True(probe.AtSea);
                Assert.Null(probe.ArrestAshore);
                Assert.Equal(crewBefore, probe.Player.Crew, 6);
                Assert.Equal(chestBefore, probe.Company.Chest, 6);
                sawEscape = true;
            }
            else
            {
                Assert.True(probe.ArrestAshore!.TriedToRun);
                Assert.True(probe.WoundDays > 0);
                var woundAfterFail = probe.WoundDays;
                var dayAfterFail = probe.Day;
                Assert.False(probe.ResolveArrest(ArrestChoice.Run, EscapePassage.Quay).Done);
                Assert.False(probe.ResolveArrest(ArrestChoice.Run, EscapePassage.WaitForRelief).Done);
                Assert.Equal(woundAfterFail, probe.WoundDays);
                Assert.Equal(dayAfterFail, probe.Day, 6);
                sawFail = true;
            }
        }
        Assert.True(sawEscape && sawFail);
    }

    [Fact]
    public void Ship_loss_prison_scales_odds_and_waits_with_lockpicks_difficulty_and_enforces_caps()
    {
        var t0 = ShipLossPrison(seed: 1, lockpicks: 0, difficulty: Difficulty.AbleSeaman);
        var t1 = ShipLossPrison(seed: 1, lockpicks: 1, difficulty: Difficulty.AbleSeaman);
        var t2 = ShipLossPrison(seed: 1, lockpicks: 2, difficulty: Difficulty.AbleSeaman);
        var landsman = ShipLossPrison(seed: 1, lockpicks: 0, difficulty: Difficulty.Landsman);
        var terror = ShipLossPrison(seed: 1, lockpicks: 0, difficulty: Difficulty.Terror);

        var c0 = t0.Scene!.Now!.Choices.Single(c => c.Key == "escape");
        var c1 = t1.Scene!.Now!.Choices.Single(c => c.Key == "escape");
        var c2 = t2.Scene!.Now!.Choices.Single(c => c.Key == "escape");
        var cLands = landsman.Scene!.Now!.Choices.Single(c => c.Key == "escape");
        var cTerror = terror.Scene!.Now!.Choices.Single(c => c.Key == "escape");

        Assert.Equal(.40, c0.Chance!.Value, 6);
        Assert.Equal(.53, c1.Chance!.Value, 6);
        Assert.Equal(.66, c2.Chance!.Value, 6);
        Assert.True(cLands.Chance!.Value > c0.Chance!.Value);
        Assert.True(cTerror.Chance!.Value < c0.Chance!.Value);
        Assert.StartsWith("60 days", c0.Detail);
        Assert.StartsWith("48 days", c1.Detail);
        Assert.StartsWith("36 days", c2.Detail);
        Assert.Contains("Cap 95%", c2.Workings);
        Assert.Contains("max 240 d", c2.Workings);

        // Verify 95% cap, successive +25% retry jump, <= 240 day boundary, late ransom guard, and clean return to campaign play.
        var sawRetryJump = false;
        var saw95Cap = false;
        var sawDeepestCellAndRansomGuard = false;
        var sawCleanReturn = false;

        for (ulong seed = 1; seed <= 80; seed++)
        {
            var fast = ShipLossPrison(seed, lockpicks: 2, difficulty: Difficulty.AbleSeaman);
            var start = fast.Day;
            while (fast.Scene is { } scene)
            {
                var esc = scene.Now!.Choices.Single(c => c.Key == "escape");
                var prev = esc.Chance!.Value;
                if (Math.Abs(prev - .95) < 1e-8) saw95Cap = true;
                fast.Choose(esc.Closed is null ? "escape" : "wait");
                if (fast.Scene is { } next)
                {
                    var nextChance = next.Now!.Choices.Single(c => c.Key == "escape").Chance!.Value;
                    if (Math.Abs(nextChance - Math.Min(.95, prev + .25)) < 1e-8) sawRetryJump = true;
                }
            }
            Assert.True(fast.Day - start <= 240.0001);
            if (fast.State.InPort is not null && fast.Player.Fate == Fate.Afloat && fast.Player.Crew >= fast.Flagship.MinCrew)
                sawCleanReturn = true;
        }

        // Negative control 1 & 2: at 180 nominal days (days + 60 >= 240), BOTH escape AND ransom close so confinement never exceeds 240d.
        for (ulong seed = 1; seed <= 80 && !sawDeepestCellAndRansomGuard; seed++)
        {
            var hard = ShipLossPrison(seed, lockpicks: 0, difficulty: Difficulty.Terror);
            hard.Company.Fortune = 5000;
            var start = hard.Day;
            while (hard.Scene is { } scene)
            {
                var esc = scene.Now!.Choices.Single(c => c.Key == "escape");
                var ransom = scene.Now!.Choices.Single(c => c.Key == "ransom");
                if (esc.Closed is not null)
                {
                    Assert.NotNull(ransom.Closed);
                    Assert.Contains("sooner than a ransom", ransom.Closed);
                    sawDeepestCellAndRansomGuard = true;
                    hard.Choose("wait");
                }
                else hard.Choose("escape");
            }
            Assert.True(hard.Day - start <= 240.0001);
        }

        // Negative control 3: red flag blocks ransom without charging fortune.
        var redFlag = ShipLossPrison(seed: 1, lockpicks: 0, difficulty: Difficulty.AbleSeaman, redFlag: true);
        redFlag.Company.Fortune = 5000;
        var redRansom = redFlag.Scene!.Now!.Choices.Single(c => c.Key == "ransom");
        Assert.NotNull(redRansom.Closed);
        Assert.Contains("red flag", redRansom.Closed);

        Assert.True(sawRetryJump);
        Assert.True(saw95Cap);
        Assert.True(sawDeepestCellAndRansomGuard);
        Assert.True(sawCleanReturn);
    }

    // =========================================================================
    // Issue #255 · Timed Dance Practice & Conversation Rehearsal (ACN-121, 123..132, 134)
    // =========================================================================

    [Fact]
    public void Conversation_rehearsal_enforces_eligibility_boundaries_and_six_hour_voluntary_contract()
    {
        var career = NationTests.Start(7);
        var contact = career.Rules.Data.Partners.First();
        Assert.True(NationTests.Call(career, contact.Port).Done);

        // Negative control 1: stranger and acquaintance cannot rehearse.
        Assert.False(career.CanRehearseWith(contact));
        var startDay = career.Day;
        Assert.False(career.FinishSocialRehearsal(contact, 3).Done);
        Assert.Equal(startDay, career.Day, 6);

        career.State.Partners.Add(new Partner { Id = contact.Id, Relationship = Relationship.Acquaintance });
        Assert.False(career.CanRehearseWith(contact));

        // Promote to Confidant.
        var record = career.PartnerRecord(contact)!;
        record.Relationship = Relationship.Confidant;
        record.Memory = contact.Preference;
        Assert.True(career.CanRehearseWith(contact));

        // Negative control 2: kidnapped contact is ineligible.
        career.State.Kidnapping = new KidnappingCase
        {
            PartnerId = contact.Id, CaptorName = "Colonel Mendoza", VesselId = -1, VesselName = "San Jorge",
            FromPort = contact.Port, ToPort = contact.Correspondent, StartedDay = career.Day,
        };
        Assert.False(career.CanRehearseWith(contact));
        Assert.False(career.FinishSocialRehearsal(contact, 3).Done);
        career.State.Kidnapping = null;

        // Verify exact 0, 1, 2, 3 cue outcomes, 6 hours each, zero relationship change, distinct perfect wording.
        foreach (var (cues, expectedGrade, shouldAward) in new[]
        {
            (0, RehearsalGrade.Poor, false),
            (1, RehearsalGrade.Poor, false),
            (2, RehearsalGrade.Passing, true),
            (3, RehearsalGrade.Perfect, true),
        })
        {
            career.State.Notebook.Clear();
            var before = career.Day;
            var reply = career.FinishSocialRehearsal(contact, cues, 3);
            Assert.True(reply.Done);
            Assert.Equal(.25, career.Day - before, 6);
            Assert.Equal(Relationship.Confidant, career.PartnerStatus(contact));
            Assert.Equal(contact.Preference, career.PartnerRecord(contact)!.Memory);
            Assert.Equal(expectedGrade, career.PartnerRecord(contact)!.LastRehearsal!.Grade);
            Assert.Equal(cues, career.PartnerRecord(contact)!.LastRehearsal!.Score);
            Assert.Equal(shouldAward, career.PartnerRecord(contact)!.LastRehearsal!.AwardedReport);
            Assert.Equal(shouldAward, career.Knows(contact.Correspondent)?.Source == contact.Name);
            if (cues == 3) Assert.Contains("effortlessly", reply.Text);
        }

        // Save/load preserves LastRehearsal intact.
        var loaded = Career.Load(career.Rules, career.Save(), "Rehearsal persisted");
        Assert.Equal(RehearsalGrade.Perfect, loaded.PartnerRecord(contact)!.LastRehearsal!.Grade);
        Assert.Equal(3, loaded.PartnerRecord(contact)!.LastRehearsal!.Score);

        // Negative control 3: off-site port blocks rehearsal.
        Assert.True(NationTests.Call(loaded, contact.Correspondent).Done);
        Assert.False(loaded.CanRehearseWith(contact));
        Assert.False(loaded.FinishSocialRehearsal(contact, 3).Done);
    }

    [Fact]
    public void Dance_rehearsal_exercises_three_and_four_beat_meters_and_muted_cue_clock()
    {
        // Four-beat residue fractions across levels 0-4: 0/3, 1/4, 2/5, 3/6, 4/7.
        for (var level = 0; level <= 4; level++)
        {
            var fourCount = Enumerable.Range(0, level + 3).Count(roll => DanceRehearsal.MeterForResidue(level, roll) == 4);
            Assert.Equal(level, fourCount);
        }

        Assert.Equal(7, DanceRehearsal.ThreeBeatTracks.Length);
        Assert.Equal(5, DanceRehearsal.FourBeatTracks.Length);

        foreach (var meter in new[] { 3, 4 })
        {
            var rehearsal = new DanceRehearsal(Difficulty.AbleSeaman, seed: 17, firstPlay: true, meterOverride: meter);
            Assert.Equal(meter, rehearsal.Meter);
            Assert.Equal(meter, rehearsal.Track.Meter);
            for (var i = 0; i < rehearsal.Steps.Length; i++)
                Assert.Equal(rehearsal.Track.BeatSeconds, rehearsal.CueOffsets[i + 1] - rehearsal.CueOffsets[i], 5);

            // In-window visual cue matches input acceptance without audio.
            rehearsal.Advance(rehearsal.Track.BeatSeconds * 0.10);
            Assert.True(rehearsal.InFlourishWindow);
            var landed = rehearsal.Submit(rehearsal.CurrentExpectedStep);
            Assert.NotNull(landed);
            Assert.Equal(StepVerdict.Flourish, landed!.Verdict);
        }

        // Negative control 1: invalid meter override throws.
        Assert.Throws<ArgumentOutOfRangeException>(() => new DanceRehearsal(Difficulty.Landsman, seed: 1, meterOverride: 5));

        // Negative control 2: negative or NaN Advance throws.
        var clock = new DanceRehearsal(Difficulty.Landsman, seed: 1, meterOverride: 3);
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(-0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(double.NaN));

        // Negative control 3: late arrival after WindowEnd settles expired beat as Miss.
        var expectedFirst = clock.CurrentExpectedStep;
        var expired = clock.Advance(clock.Track.BeatSeconds + 0.05);
        var miss = Assert.Single(expired);
        Assert.Equal(StepVerdict.Miss, miss.Verdict);
        Assert.Equal(expectedFirst, miss.Expected);
        Assert.Null(miss.Entered);
        Assert.Equal(1, clock.CurrentStep);
    }

    [Fact]
    public void Dance_rehearsal_covers_all_directions_error_feedback_pattern_pool_and_seed_reproducibility()
    {
        var seenSteps = new HashSet<DanceStep>();
        var distinctSequences = new HashSet<string>();

        for (ulong seed = 1; seed <= 25; seed++)
        {
            var run = new DanceRehearsal(Difficulty.SeaDog, seed);
            Assert.Equal(DanceRehearsal.DefaultPatternCount * DanceRehearsal.StepsPerPattern, run.Steps.Length);
            distinctSequences.Add(string.Join(",", run.PatternIndices));
            for (var r = 0; r < run.PatternIndices.Length; r++)
            {
                var pool = Math.Clamp(run.DifficultyLevel + 6 + r, 6, DanceRehearsal.PatternTable.Length);
                Assert.InRange(run.PatternIndices[r], pool / 3, pool - 1);
                if (r > 0) Assert.NotEqual(run.PatternIndices[r - 1], run.PatternIndices[r]);
            }
            foreach (var step in run.Steps) seenSteps.Add(step);
        }

        // All 6 steps across forward/back, lateral, and circling are generated, and different seeds vary.
        Assert.True(Enum.GetValues<DanceStep>().All(seenSteps.Contains));
        Assert.True(distinctSequences.Count > 1);

        // Fixed seed reproduces exact same sequence & track.
        var a = new DanceRehearsal(Difficulty.SeaDog, seed: 42);
        var b = new DanceRehearsal(Difficulty.SeaDog, seed: 42);
        Assert.Equal(a.Steps, b.Steps);
        Assert.Equal(a.Track, b.Track);

        // Negative control 1: invalid DanceStep throws.
        Assert.Throws<ArgumentOutOfRangeException>(() => a.Submit((DanceStep)99));

        // Negative control 2: uncorrected directional mismatch produces clear feedback and settles as Miss with wrong Entered step.
        var expected = a.CurrentExpectedStep;
        var wrong = expected == DanceStep.Forward ? DanceStep.CircleLeft : DanceStep.Forward;
        a.Advance(a.CurrentBeatDuration * 0.25);
        Assert.Null(a.Submit(wrong));
        Assert.Contains(DanceRehearsal.StepLabel(wrong), a.LastFeedback);
        Assert.Contains(DanceRehearsal.StepLabel(expected), a.LastFeedback);
        var settled = a.Advance(a.TimeToNextBeat + 0.01);
        var missed = Assert.Single(settled);
        Assert.Equal(StepVerdict.Miss, missed.Verdict);
        Assert.Equal(wrong, missed.Entered);

        // Negative control 3: submitting after rehearsal finishes returns null without mutating score or history.
        a.Advance(100);
        Assert.True(a.Finished);
        var finalScore = a.Score;
        var finalHistory = a.History.Count;
        Assert.Null(a.Submit(DanceStep.Forward));
        Assert.Equal(finalScore, a.Score);
        Assert.Equal(finalHistory, a.History.Count);
    }

    [Fact]
    public void Dance_rehearsal_manages_first_play_help_auto_off_later_restore_and_flourish_windows()
    {
        Assert.Equal(new[] { 500, 250, 166, 125 }, Enumerable.Range(0, 4).Select(DanceRehearsal.HelpAutoOffScore).ToArray());
        Assert.Equal(new[] { 200, 180, 160, 140, 120 }, Enumerable.Range(0, 5).Select(DanceRehearsal.EarlyFlourishUnits).ToArray());
        Assert.Equal(new[] { 25, 20, 15, 10, 5 }, Enumerable.Range(0, 5).Select(DanceRehearsal.LateFlourishMarginUnits).ToArray());

        // First-play help starts enabled even on Terror; auto-hides above 125; ToggleHelp restores it later.
        var first = new DanceRehearsal(Difficulty.Terror, seed: 7, firstPlay: true);
        Assert.True(first.HelpVisible);
        while (!first.Finished)
        {
            first.Advance(first.CurrentBeatDuration * 0.05);
            first.Submit(first.CurrentExpectedStep);
            if (!first.Finished) first.Advance(first.TimeToNextBeat + 1e-4);
        }
        Assert.True(first.Score > 125);
        Assert.False(first.HelpVisible);
        first.ToggleHelp();
        Assert.True(first.HelpVisible);
        Assert.True(first.HelpPinned);

        // Repeat play on high difficulty starts without help, while low difficulty still assists at low score.
        Assert.False(new DanceRehearsal(Difficulty.Terror, seed: 7, firstPlay: false).HelpVisible);
        Assert.True(new DanceRehearsal(Difficulty.Landsman, seed: 7, firstPlay: false).HelpVisible);

        // Near-boundary timing distinguishes Flourish vs Ordinary across easy (Landsman) vs high (Terror) difficulty.
        var easy = new DanceRehearsal(Difficulty.Landsman, seed: 7);
        easy.Advance(easy.CurrentBeatDuration * 0.17); // 170 units (< 200 easy, >= 140 terror)
        Assert.Equal(StepVerdict.Flourish, easy.Submit(easy.CurrentExpectedStep)!.Verdict);

        var hard = new DanceRehearsal(Difficulty.Terror, seed: 7);
        hard.Advance(hard.CurrentBeatDuration * 0.17);
        Assert.Equal(StepVerdict.Correct, hard.Submit(hard.CurrentExpectedStep)!.Verdict);

        // Negative control 1: two prior wrong presses suppress flourish even inside the early flourish window.
        var fumbler = new DanceRehearsal(Difficulty.Landsman, seed: 7);
        var bad = fumbler.CurrentExpectedStep == DanceStep.Forward ? DanceStep.Back : DanceStep.Forward;
        fumbler.Advance(fumbler.CurrentBeatDuration * 0.05);
        fumbler.Submit(bad);
        fumbler.Submit(bad);
        Assert.Equal(StepVerdict.Correct, fumbler.Submit(fumbler.CurrentExpectedStep)!.Verdict);

        // Negative control 2: mid-beat phase (500 units) never earns a flourish at any difficulty.
        foreach (var diff in Enum.GetValues<Difficulty>())
        {
            var mid = new DanceRehearsal(diff, seed: 7);
            mid.Advance(mid.CurrentBeatDuration * 0.50);
            Assert.False(mid.InFlourishWindow);
            Assert.Equal(StepVerdict.Correct, mid.Submit(mid.CurrentExpectedStep)!.Verdict);
        }
    }

    [Fact]
    public void Dance_rehearsal_scoring_rewards_streaks_and_applies_difficulty_scaled_late_mistake_penalties()
    {
        // Streak of flourishes vs isolated ordinary steps on identical seed & difficulty.
        var streakRun = new DanceRehearsal(Difficulty.AbleSeaman, seed: 12);
        var ordinaryRun = new DanceRehearsal(Difficulty.AbleSeaman, seed: 12);
        while (!streakRun.Finished)
        {
            streakRun.Advance(streakRun.CurrentBeatDuration * 0.05);
            var fRes = streakRun.Submit(streakRun.CurrentExpectedStep)!;
            Assert.Contains($"+{fRes.Delta}", fRes.Feedback);
            if (!streakRun.Finished) streakRun.Advance(streakRun.TimeToNextBeat + 1e-4);

            ordinaryRun.Advance(ordinaryRun.CurrentBeatDuration * 0.50);
            var oRes = ordinaryRun.Submit(ordinaryRun.CurrentExpectedStep)!;
            Assert.Contains($"+{oRes.Delta}", oRes.Feedback);
            if (!ordinaryRun.Finished) ordinaryRun.Advance(ordinaryRun.TimeToNextBeat + 1e-4);
        }

        Assert.Equal(streakRun.Score, streakRun.History.Sum(h => h.Delta));
        Assert.Equal(ordinaryRun.Score, ordinaryRun.History.Sum(h => h.Delta));
        Assert.True(streakRun.Score >= DanceRehearsal.PerfectThreshold);
        Assert.InRange(ordinaryRun.Score, DanceRehearsal.PassingThreshold, DanceRehearsal.PerfectThreshold - 1);
        Assert.Equal(RehearsalGrade.Perfect, streakRun.Grade);
        Assert.Equal(RehearsalGrade.Passing, ordinaryRun.Grade);
        Assert.Equal(streakRun.Steps.Length, streakRun.BestStreak);
        Assert.Equal(0, ordinaryRun.BestStreak);

        // Late mistake erases floor(score / clamp(4 - d, 2, 4)) at each difficulty.
        foreach (var (diff, divisor) in new[]
        {
            (Difficulty.Landsman, 4),
            (Difficulty.AbleSeaman, 3),
            (Difficulty.SeaDog, 2),
            (Difficulty.Terror, 2),
        })
        {
            var run = new DanceRehearsal(diff, seed: 12);
            for (var i = 0; i < 8; i++)
            {
                run.Advance(run.CurrentBeatDuration * 0.05);
                run.Submit(run.CurrentExpectedStep);
                run.Advance(run.TimeToNextBeat + 1e-4);
            }
            var beforeMiss = run.Score;
            Assert.True(beforeMiss > 20);
            var miss = Assert.Single(run.Advance(run.CurrentBeatDuration + 0.02));
            var expectedLoss = beforeMiss / divisor;
            Assert.Equal(-expectedLoss, miss.Delta);
            Assert.Equal(beforeMiss - expectedLoss, run.Score);
            Assert.Equal(0, run.Streak);
            Assert.Contains($"−{expectedLoss}", miss.Feedback);
        }

        // Negative control 1: finishing an incomplete dance rehearsal is rejected with zero time/report effect.
        var career = NationTests.Start(7);
        var contact = career.Rules.Data.Partners.First();
        Assert.True(NationTests.Call(career, contact.Port).Done);
        career.State.Partners.Add(new Partner { Id = contact.Id, Relationship = Relationship.Confidant, Memory = contact.Preference });
        var partial = career.StartDanceRehearsal(contact, seed: 12)!;
        var dayBefore = career.Day;
        Assert.False(career.FinishDanceRehearsal(contact, partial).Done);
        Assert.Equal(dayBefore, career.Day, 6);
        Assert.Null(career.Knows(contact.Correspondent));

        // Negative control 2: mistake penalty at score 0 never produces negative score.
        var zeroRun = new DanceRehearsal(Difficulty.Terror, seed: 12);
        var firstMiss = Assert.Single(zeroRun.Advance(zeroRun.CurrentBeatDuration + 0.02));
        Assert.Equal(0, firstMiss.Delta);
        Assert.Equal(0, zeroRun.Score);

        // Negative control 3: duplicate submit on an already-scored beat is ignored (no double scoring).
        var dup = new DanceRehearsal(Difficulty.Landsman, seed: 12);
        dup.Advance(dup.CurrentBeatDuration * 0.05);
        Assert.NotNull(dup.Submit(dup.CurrentExpectedStep));
        var scoreAfterOne = dup.Score;
        Assert.Null(dup.Submit(dup.CurrentExpectedStep));
        Assert.Equal(scoreAfterOne, dup.Score);
    }

    // =========================================================================
    // Issue #256 · Rehearsal Opening, Performance & Result Presentation (ACN-135 .. ACN-137)
    // =========================================================================

    [Fact]
    public void Rehearsal_presentation_tracks_opening_in_progress_standing_graded_endings_and_contact_persistence()
    {
        var career = NationTests.Start(7);
        var contact = career.Rules.Data.Partners.First();
        Assert.True(NationTests.Call(career, contact.Port).Done);
        career.State.Partners.Add(new Partner { Id = contact.Id, Relationship = Relationship.Confidant, Memory = contact.Preference });

        // First timed rehearsal: poor run (< 50) records Poor, no report, flips IsFirstTimedRehearsal -> false on repeat visit.
        Assert.True(career.IsFirstTimedRehearsal);
        var poor = career.StartDanceRehearsal(contact, seed: 7)!;
        Assert.True(poor.HelpVisible);
        poor.Advance(100); // miss all beats
        Assert.Equal(RehearsalGrade.Poor, poor.Grade);
        Assert.True(career.FinishDanceRehearsal(contact, poor).Done);
        Assert.False(career.IsFirstTimedRehearsal);
        Assert.Equal(RehearsalGrade.Poor, career.PartnerRecord(contact)!.LastRehearsal!.Grade);
        Assert.False(career.PartnerRecord(contact)!.LastRehearsal!.AwardedReport);
        Assert.Null(career.Knows(contact.Correspondent));

        // Repeat visit: perfect run (>= 250) updates dossier with matching score, Perfect grade, and correspondent report.
        var perfect = career.StartDanceRehearsal(contact, seed: 7)!;
        while (!perfect.Finished)
        {
            perfect.Advance(perfect.CurrentBeatDuration * 0.05);
            perfect.Submit(perfect.CurrentExpectedStep);
            if (!perfect.Finished) perfect.Advance(perfect.TimeToNextBeat + 1e-4);
        }
        Assert.Equal(RehearsalGrade.Perfect, perfect.Grade);
        var reply = career.FinishDanceRehearsal(contact, perfect);
        Assert.True(reply.Done);
        Assert.Contains($"{perfect.Score} points", reply.Text);
        var last = career.PartnerRecord(contact)!.LastRehearsal!;
        Assert.Equal(perfect.Score, last.Score);
        Assert.Equal(RehearsalGrade.Perfect, last.Grade);
        Assert.True(last.AwardedReport);
        Assert.Equal(contact.Name, career.Knows(contact.Correspondent)?.Source);

        // Save/load retains LastRehearsal & report identically.
        var loaded = Career.Load(career.Rules, career.Save(), "Dance outcome persisted");
        Assert.Equal(last, loaded.PartnerRecord(contact)!.LastRehearsal);
        Assert.Equal(contact.Name, loaded.Knows(contact.Correspondent)?.Source);

        // Negative control 1 & 2: corrupted LastRehearsal (negative score or future day) fails validation on load.
        loaded.PartnerRecord(contact)!.LastRehearsal = last with { Score = -1 };
        Assert.Throws<DataFileException>(() => Career.Load(career.Rules, loaded.Save(), "Negative rehearsal score"));

        loaded.PartnerRecord(contact)!.LastRehearsal = last with { Day = loaded.Day + 50 };
        Assert.Throws<DataFileException>(() => Career.Load(career.Rules, loaded.Save(), "Future rehearsal day"));
    }

    // =========================================================================
    // Issue #257 · Bounty Hunters & Fugitive Cases (ACN-156 .. ACN-161)
    // =========================================================================

    [Fact]
    public void Fugitive_witnesses_and_stakeout_separate_success_wrong_testimony_and_uncovered_exit()
    {
        var (career, f) = Enumerable.Range(1, 50).Select(s => OpenAndArrive((ulong)s))
            .First(x => x.Case.PaidWitness is not null);
        var seed = Enumerable.Range(1, 50).First(s => OpenAndArrive((ulong)s).Case.PaidWitness is not null);

        // Negative control 1: cannot search before hearing all 3 witnesses.
        Assert.False(career.SearchForFugitive(f, FugitiveWitness.Lamplighter, FugitiveExit.NorthGate, FugitiveExit.MarketArch).Done);

        foreach (var w in Enum.GetValues<FugitiveWitness>())
            Assert.True(career.QuestionFugitiveWitness(f, w).Done);

        var clues = career.FugitiveClues(f).ToArray();
        Assert.Equal(3, clues.Length);
        Assert.All(clues, clue => Assert.NotEmpty(Career.FugitiveClueExits(clue)));

        var (trust, exitA, exitB) = Corroborate(career, f);

        // Negative control 2: duplicate exits rejected.
        Assert.False(career.SearchForFugitive(f, trust, exitA, exitA).Done);

        // Negative control 3: fewer than 4 spare hands rejected without changing status.
        career.Player.Fit(crew: career.Flagship.MinCrew + 3);
        Assert.Equal(3, career.FugitiveSpareHands);
        Assert.False(career.SearchForFugitive(f, trust, exitA, exitB).Done);
        Assert.Equal(FugitiveStatus.Investigating, f.Status);

        // Success: 4 spare hands, unpaid witness, actual exit covered -> immediate capture without combat.
        career.Player.Fit(crew: career.Flagship.MinCrew + 4);
        Assert.True(career.SearchForFugitive(f, trust, exitA, exitB).Done);
        Assert.Equal(FugitiveStatus.Caught, f.Status);
        Assert.Null(career.Scene);

        // Failure case A: wrong (paid) testimony -> getaway sloop launched even with real exits covered.
        var (wrongWitnessCareer, fWrongWitness) = OpenAndArrive((ulong)seed);
        foreach (var w in Enum.GetValues<FugitiveWitness>())
            Assert.True(wrongWitnessCareer.QuestionFugitiveWitness(fWrongWitness, w).Done);
        var (_, a1, b1) = Corroborate(wrongWitnessCareer, fWrongWitness);
        Assert.True(wrongWitnessCareer.SearchForFugitive(fWrongWitness, fWrongWitness.PaidWitness!.Value, a1, b1).Done);
        Assert.Equal(FugitiveStatus.Fled, fWrongWitness.Status);
        Assert.Single(wrongWitnessCareer.FugitivePursuits);

        // Failure case B: right testimony, uncovered exit -> getaway sloop launched.
        var (wrongExitCareer, fWrongExit) = OpenAndArrive((ulong)seed);
        foreach (var w in Enum.GetValues<FugitiveWitness>())
            Assert.True(wrongExitCareer.QuestionFugitiveWitness(fWrongExit, w).Done);
        var (goodW, a2, b2) = Corroborate(wrongExitCareer, fWrongExit);
        var uncovered = Enum.GetValues<FugitiveExit>().Where(e => e != a2 && e != b2).ToArray();
        Assert.True(wrongExitCareer.SearchForFugitive(fWrongExit, goodW, uncovered[0], uncovered[1]).Done);
        Assert.Equal(FugitiveStatus.Fled, fWrongExit.Status);
        Assert.Single(wrongExitCareer.FugitivePursuits);
    }

    [Fact]
    public void Fugitive_failed_stakeout_pursuit_recovers_at_sea_and_clears_cleanly_at_refuge()
    {
        var seed = (ulong)Enumerable.Range(1, 50).First(s => OpenAndArrive((ulong)s).Case.PaidWitness is not null);

        // Branch 1: Capture fleeing sloop at sea before refuge.
        var (pursuer, fledA) = OpenAndArrive(seed);
        foreach (var w in Enum.GetValues<FugitiveWitness>()) Assert.True(pursuer.QuestionFugitiveWitness(fledA, w).Done);
        var (_, a, b) = Corroborate(pursuer, fledA);
        Assert.True(pursuer.SearchForFugitive(fledA, fledA.PaidWitness!.Value, a, b).Done);
        var sloop = Assert.Single(pursuer.FugitivePursuits);
        Assert.Equal("sloop", sloop.Kind);
        Assert.Equal(2, sloop.Guns);
        Assert.Equal(.76, sloop.Sails, 6);
        Assert.Equal(pursuer.Rules.Ships["sloop"].MinCrew + 5, sloop.Crew, 6);
        Assert.Contains(sloop.Name, pursuer.FugitiveCaseNextLead(fledA));

        var chestBeforeCapture = pursuer.Company.Chest;
        Assert.True(pursuer.LeavePort().Done);
        var spot = pursuer.Rules.Chart.Clear(sloop.Position + new Vec2(-65, 0));
        TrafficTests.Lay(pursuer, sloop, spot, new Vec2(65, 0), sloop.To);
        pursuer.Take(pursuer.World.Find(sloop.Ship)!);

        Assert.Equal(FugitiveStatus.Caught, fledA.Status);
        Assert.Empty(pursuer.FugitivePursuits);
        Assert.Null(pursuer.Spoils);
        Assert.Equal(chestBeforeCapture, pursuer.Company.Chest, 6); // Negative control 1: capture does not auto-credit bounty.
        Assert.Contains("In custody", pursuer.FugitiveCaseNextLead(fledA));

        // Branch 2: Arrival at refuge ends pursuit cleanly and shows closed state + next lead.
        var (escaper, fledB) = OpenAndArrive(seed);
        foreach (var w in Enum.GetValues<FugitiveWitness>()) Assert.True(escaper.QuestionFugitiveWitness(fledB, w).Done);
        var (_, a2, b2) = Corroborate(escaper, fledB);
        Assert.True(escaper.SearchForFugitive(fledB, fledB.PaidWitness!.Value, a2, b2).Done);
        var escapedBoat = Assert.Single(escaper.FugitivePursuits);
        escaper.Pass(240);

        Assert.Equal(FugitiveStatus.Escaped, fledB.Status);
        Assert.Empty(escaper.FugitivePursuits);
        Assert.DoesNotContain(escapedBoat, escaper.State.Vessels);
        var nextLead = escaper.FugitiveCaseNextLead(fledB);
        Assert.Contains("Pursuit ended", nextLead);
        Assert.Contains("Next available lead", nextLead);

        // Negative control 2: escaped case exposes no settlement choices and rejects resolution.
        Assert.Empty(escaper.FugitiveChoices(fledB));
        Assert.False(escaper.ResolveFugitive(fledB, "hand-in").Done);
        Assert.False(escaper.ResolveFugitive(fledB, "release").Done);
        Assert.False(escaper.ResolveFugitive(fledB, "recruit").Done);
    }

    [Fact]
    public void Fugitive_bounty_credits_once_at_issuer_and_stays_pending_during_travel_and_other_ports()
    {
        var (career, caught) = Catch(seed: 7);
        var issuer = career.FugitivePort(caught);
        var bounty = career.FugitiveBounty(caught);
        var chestBefore = career.Company.Chest;

        // Negative control 1: at sea, bounty remains pending and hand-in is refused.
        Assert.True(career.LeavePort().Done);
        Assert.False(career.ResolveFugitive(caught, "hand-in").Done);
        Assert.Equal(chestBefore, career.Company.Chest, 6);
        Assert.Equal(FugitiveStatus.Caught, caught.Status);

        // Negative control 2: visiting a third non-issuing port leaves bounty pending.
        var third = career.Rules.Data.Towns.Keys.First(p =>
            p != issuer && p != career.FugitiveHidingPort(caught) && career.IsActivePort(p) && career.PortAllowsEntry(p));
        Assert.True(NationTests.Call(career, third).Done);
        Assert.NotNull(career.FugitiveChoices(caught).Single(c => c.Key == "hand-in").Closed);
        Assert.False(career.ResolveFugitive(caught, "hand-in").Done);
        Assert.Equal(chestBefore, career.Company.Chest, 6);
        Assert.Equal(FugitiveStatus.Caught, caught.Status);

        // Positive: returning to issuer credits stated bounty once.
        Assert.True(NationTests.Call(career, issuer).Done);
        Assert.True(career.ResolveFugitive(caught, "hand-in").Done);
        Assert.Equal(chestBefore + bounty, career.Company.Chest, 6);
        Assert.Equal(FugitiveStatus.HandedIn, caught.Status);

        // Negative control 3: repeat delivery is refused (no double payout).
        Assert.False(career.ResolveFugitive(caught, "hand-in").Done);
        Assert.Equal(chestBefore + bounty, career.Company.Chest, 6);
    }

    [Fact]
    public void Fugitive_release_and_recruitment_enforce_word_credit_caps_and_officer_slot_rules()
    {
        // Local (8 t) vs moved (12 t) release credit, +3 Word, hold-space cap, stock cap, and one-use guard.
        var (localCareer, localFug) = Enumerable.Range(1, 60).Select(s => Catch((ulong)s))
            .First(x => x.Career.FugitiveHidingPort(x.Case) == x.Career.FugitivePort(x.Case));
        var (movedCareer, movedFug) = Enumerable.Range(1, 60).Select(s => Catch((ulong)s))
            .First(x => x.Career.FugitiveHidingPort(x.Case) != x.Career.FugitivePort(x.Case));

        Assert.Equal(8, localCareer.FugitiveSupplyCredit(localFug));
        Assert.Equal(12, movedCareer.FugitiveSupplyCredit(movedFug));
        Assert.Contains("+3 Word", localCareer.FugitiveChoices(localFug).Single(c => c.Key == "release").Label);

        // Release adds 3 Word points (exact +3.0 at Word 30 where renown multiplier is 1.0).
        localCareer.State.Renown.Word = 30;
        Assert.True(localCareer.ResolveFugitive(localFug, "release").Done);
        Assert.Equal(33.0, localCareer.State.Renown.Word, 6);

        // Negative control 1: full hold refuses favour without consuming FavourUsed.
        localCareer.Company.Cargo[Good.Sugar] += localCareer.Room;
        Assert.False(localCareer.ResolveFugitive(localFug, "favour").Done);
        Assert.False(localFug.FavourUsed);

        // Free 3 tons of hold space -> loads exactly 3 tons (capped by hold space), then blocks repeat use.
        localCareer.Company.Cargo[Good.Sugar] -= 3;
        localCareer.State.Ports[localCareer.State.InPort!].Stores[Good.Provisions] = 50;
        var provBefore = localCareer.Company.Cargo[Good.Provisions];
        Assert.True(localCareer.ResolveFugitive(localFug, "favour").Done);
        Assert.Equal(provBefore + 3, localCareer.Company.Cargo[Good.Provisions], 6);
        Assert.True(localFug.FavourUsed);
        // Negative control 2: one-use credit cannot be redeemed a second time.
        Assert.False(localCareer.ResolveFugitive(localFug, "favour").Done);

        // Moved case (12 t cap) limited by port stock (5 t).
        Assert.True(movedCareer.ResolveFugitive(movedFug, "release").Done);
        movedCareer.State.Ports[movedCareer.State.InPort!].Stores[Good.Provisions] = 5;
        var movedProvBefore = movedCareer.Company.Cargo[Good.Provisions];
        Assert.True(movedCareer.ResolveFugitive(movedFug, "favour").Done);
        Assert.Equal(movedProvBefore + 5, movedCareer.Company.Cargo[Good.Provisions], 6);

        // Recruitment: full 6-officer roster blocks; occupied role blocks; open slot signs on once.
        var (recruiter, captive) = Catch(seed: 7);
        var job = recruiter.FugitiveJob(captive);

        // Negative control 3a: same job already filled blocks recruitment.
        var sameJob = recruiter.Rules.Data.Officers.Roster.First(p => p.Value.Job == job && p.Key != captive.Id);
        recruiter.State.Officers.Add(new Officer
        {
            Id = sameJob.Key, Name = sameJob.Value.Name, Job = sameJob.Value.Job,
            Temperament = sameJob.Value.Temperament, Skill = sameJob.Value.Skill, Loyalty = sameJob.Value.Loyalty,
        });
        Assert.False(recruiter.ResolveFugitive(captive, "recruit").Done);
        Assert.Equal(FugitiveStatus.Caught, captive.Status);
        recruiter.State.Officers.Clear();

        // Negative control 3b: all 6 slots filled (with different jobs) blocks recruitment.
        foreach (var other in Enum.GetValues<Job>().Where(j => j != job).Take(6))
        {
            var entry = recruiter.Rules.Data.Officers.Roster.First(p => p.Value.Job == other && p.Key != captive.Id);
            recruiter.State.Officers.Add(new Officer
            {
                Id = entry.Key, Name = entry.Value.Name, Job = entry.Value.Job,
                Temperament = entry.Value.Temperament, Skill = entry.Value.Skill, Loyalty = entry.Value.Loyalty,
            });
        }
        Assert.False(recruiter.ResolveFugitive(captive, "recruit").Done);
        Assert.Equal(FugitiveStatus.Caught, captive.Status);

        // Dismiss one officer -> recruitment succeeds once, fills stated role, closes all other resolutions.
        Assert.True(recruiter.DismissOfficer(recruiter.State.Officers[0]).Done);
        Assert.True(recruiter.ResolveFugitive(captive, "recruit").Done);
        Assert.Equal(FugitiveStatus.Recruited, captive.Status);
        Assert.Contains(recruiter.State.Officers, o => o.Id == captive.Id && o.Job == job);
        Assert.False(recruiter.ResolveFugitive(captive, "recruit").Done);
        Assert.False(recruiter.ResolveFugitive(captive, "hand-in").Done);
        Assert.False(recruiter.ResolveFugitive(captive, "release").Done);
    }

    // =========================================================================
    // Independent Audit Regression & Edge-Case Controls (#254 - #257)
    // =========================================================================

    [Fact]
    public void Cover_arrest_preserves_wounded_flag_when_fractional_wound_heals_during_crossing_and_persists_after_resolution()
    {
        // A 1-day wound healing across midnight during a 12h night crossing (0.75 -> 1.25) still applied the -16 pt
        // arrest penalty; ShoreArrest.Wounded must stay true so UI explains the applied penalty accurately.
        Career? fractional = null;
        Career? unwounded = null;
        for (ulong seed = 1; seed <= 120; seed++)
        {
            var a = HostileOffBaracoa(seed);
            a.Pass(0.75);
            a.State.Wound = 1;
            a.EnterUnderCover(ShoreCover.Envoy, ShoreWatch.Night, ShoreBribe.None);

            var b = HostileOffBaracoa(seed);
            b.Pass(0.75);
            b.EnterUnderCover(ShoreCover.Envoy, ShoreWatch.Night, ShoreBribe.None);

            if (a.ArrestAshore is not null && b.ArrestAshore is not null)
            {
                (fractional, unwounded) = (a, b);
                break;
            }
        }
        Assert.NotNull(fractional);
        Assert.NotNull(unwounded);
        Assert.Equal(0, fractional!.WoundDays);
        Assert.True(fractional.ArrestAshore!.Wounded);
        Assert.False(unwounded!.ArrestAshore!.Wounded);
        Assert.Equal(.16, unwounded.EscapeChance(EscapePassage.Quay) - fractional.EscapeChance(EscapePassage.Quay), 6);

        // Post-arrest resolution persists inspection, standing loss, and wound state across save/reload.
        fractional.Company.Chest = 1000;
        Assert.True(fractional.ResolveArrest(ArrestChoice.Ransom).Done);
        var loaded = Career.Load(fractional.Rules, fractional.Save(), "post-arrest");
        Assert.Equal(fractional.State.Ports[HostilePort].Inspection, loaded.State.Ports[HostilePort].Inspection);
        Assert.Equal(fractional.State.Standing[Nation.Spain], loaded.State.Standing[Nation.Spain], 6);
    }

    [Fact]
    public void Dance_rehearsal_respects_manual_help_hide_at_low_difficulty_and_keeps_phase_flourish_boundaries_aligned()
    {
        // Regression: hiding help at Landsman/AbleSeaman (Score < 5) must NOT pop back on after the next step/miss!
        foreach (var diff in new[] { Difficulty.Landsman, Difficulty.AbleSeaman })
        {
            var run = new DanceRehearsal(diff, seed: 7, firstPlay: true);
            Assert.True(run.HelpVisible);
            run.ToggleHelp();
            Assert.False(run.HelpVisible);
            Assert.False(run.HelpPinned);

            // Miss beat 0 (Score remains 0 < 5) -> help must stay hidden.
            run.Advance(run.CurrentBeatDuration + 0.01);
            Assert.Equal(0, run.Score);
            Assert.False(run.HelpVisible);

            // Ordinary step with Score < 5 -> help must STILL stay hidden.
            run.Advance(run.CurrentBeatDuration * 0.50);
            run.Submit(run.CurrentExpectedStep);
            Assert.InRange(run.Score, 1, 4);
            Assert.False(run.HelpVisible);

            // Manual toggle back ON restores and pins help.
            run.ToggleHelp();
            Assert.True(run.HelpVisible);
            Assert.True(run.HelpPinned);
        }

        // Exact flourish phase unit boundary checks match displayed CurrentPhaseUnits / 10.0.
        Assert.True(DanceRehearsal.IsFlourishPhase(0, 199));
        Assert.False(DanceRehearsal.IsFlourishPhase(0, 200));
        Assert.False(DanceRehearsal.IsFlourishPhase(0, 975));
        Assert.True(DanceRehearsal.IsFlourishPhase(0, 976));
        Assert.False(DanceRehearsal.IsFlourishPhase(3, 140));
        Assert.True(DanceRehearsal.IsFlourishPhase(3, 139));
        Assert.False(DanceRehearsal.IsFlourishPhase(3, 990));
        Assert.True(DanceRehearsal.IsFlourishPhase(3, 991));

        // High-score Perfect timed dance (> 250 MaxScore) saves and loads cleanly.
        var career = NationTests.Start(7);
        var contact = career.Rules.Data.Partners.First();
        Assert.True(NationTests.Call(career, contact.Port).Done);
        career.State.Partners.Add(new Partner { Id = contact.Id, Relationship = Relationship.Confidant, Memory = contact.Preference });
        var perfect = career.StartDanceRehearsal(contact, seed: 7)!;
        while (!perfect.Finished)
        {
            perfect.Advance(perfect.CurrentBeatDuration * 0.05);
            perfect.Submit(perfect.CurrentExpectedStep);
            if (!perfect.Finished) perfect.Advance(perfect.TimeToNextBeat + 1e-4);
        }
        Assert.True(perfect.Score > DanceRehearsal.PerfectThreshold);
        Assert.True(career.FinishDanceRehearsal(contact, perfect).Done);
        var reloaded = Career.Load(career.Rules, career.Save(), "high-score dance");
        Assert.Equal(perfect.Score, reloaded.PartnerRecord(contact)!.LastRehearsal!.Score);
        Assert.False(reloaded.IsFirstTimedRehearsal);
    }

    [Fact]
    public void Conversation_and_reload_do_not_reset_timed_rehearsal_help()
    {
        var career = NationTests.Start(7);
        var contact = career.Rules.Data.Partners.First();
        Assert.True(NationTests.Call(career, contact.Port).Done);
        career.State.Partners.Add(new Partner { Id = contact.Id, Relationship = Relationship.Confidant, Memory = contact.Preference });
        var run = career.StartDanceRehearsal(contact, seed: 7)!;
        run.Advance(100);
        Assert.True(career.FinishDanceRehearsal(contact, run).Done);
        Assert.True(career.FinishSocialRehearsal(contact, 2).Done);
        var loaded = Career.Load(career.Rules, career.Save(), "alternate rehearsals");
        Assert.False(loaded.IsFirstTimedRehearsal);
        Assert.Equal(Career.ConversationRehearsalMode, loaded.PartnerRecord(contact)!.LastRehearsal!.Mode);
    }

    [Fact]
    public void Timed_grade_can_recover_from_a_miss_and_only_costs_six_hours_once()
    {
        var career = NationTests.Start(7);
        var contact = career.Rules.Data.Partners.First();
        Assert.True(NationTests.Call(career, contact.Port).Done);
        career.State.Partners.Add(new Partner { Id = contact.Id, Relationship = Relationship.Confidant, Memory = contact.Preference });
        var run = career.StartDanceRehearsal(contact, seed: 7)!;
        run.Advance(run.TimeToNextBeat);
        while (!run.Finished)
        {
            run.Submit(run.CurrentExpectedStep);
            if (!run.Finished) run.Advance(run.TimeToNextBeat);
        }
        Assert.Equal(1, run.Misses);
        Assert.Equal(RehearsalGrade.Perfect, run.Grade);
        var start = career.Day;
        var result = career.FinishDanceRehearsal(contact, run);
        Assert.True(result.Done);
        Assert.False(career.FinishDanceRehearsal(contact, run).Done);
        Assert.DoesNotContain("flawless", result.Text);
        Assert.Equal(start + .25, career.Day, 6);
    }

    [Fact]
    public void Fugitive_release_previews_exact_scaled_word_change_across_starting_word_levels()
    {
        foreach (var (startWord, expectedAfter) in new[] { (30.0, 33.0), (50.0, 52.4), (80.0, 81.5) })
        {
            var (career, caught) = Catch(seed: 7);
            career.State.Renown.Word = startWord;
            var expectedPreview = $"{startWord:0.#} → {expectedAfter:0.#}";
            Assert.Equal(expectedAfter, career.FugitiveReleaseWordAfter, 6);
            var releaseLabel = career.FugitiveChoices(caught).Single(c => c.Key == "release").Label;
            Assert.Contains("+3 Word", releaseLabel);
            Assert.Contains(expectedPreview, releaseLabel);

            Assert.True(career.ResolveFugitive(caught, "release").Done);
            Assert.Equal(expectedAfter, career.State.Renown.Word, 6);
        }
    }

    // =========================================================================
    // Helpers
    // =========================================================================

    private static Career HostileOffBaracoa(ulong seed)
    {
        var career = NationTests.Start(seed);
        career.State.Standing[Nation.Spain] = -100;
        Assert.False(NationTests.Call(career, HostilePort).Done);
        Assert.Equal(HostilePort, career.ClosedHarbour);
        return career;
    }

    private static Career CoverResult(ShoreCover guise, ShoreWatch watch, bool caught, int disguise = 0, bool wounded = false)
    {
        for (ulong seed = 1; seed <= 120; seed++)
        {
            var career = HostileOffBaracoa(seed);
            if (disguise > 0) career.State.Equipment[Gear.Disguise] = disguise;
            if (wounded) career.State.Wound = 12;
            career.EnterUnderCover(guise, watch, ShoreBribe.None);
            if (caught && career.ArrestAshore is not null || !caught && career.CoverPort == HostilePort)
                return career;
        }
        throw new InvalidOperationException("Could not produce requested covert visit outcome within seeds 1..120.");
    }

    private static Career ShipLossPrison(ulong seed, int lockpicks, Difficulty difficulty, bool redFlag = false)
    {
        var career = new Career(GameData.Rules, seed);
        career.State.Difficulty = difficulty;
        if (lockpicks > 0) career.State.Equipment[Gear.Lockpicks] = lockpicks;
        if (redFlag) career.State.Flag = new Ensign(Colours.Red, Nation.Pirates);
        career.Pass(10);
        Assert.True(career.LeavePort().Done);
        career.State.Standing[Nation.Spain] = -60;
        var captor = career.State.Vessels.First(v => v is { Trade: Trade.Warship, Nation: Nation.Spain });
        TrafficTests.Lay(career, captor, new Vec2(300, -300), new Vec2(80, 0), "santiago");
        career.Defeated(career.World.Find(captor.Ship), sunk: false);
        Assert.Equal("Taken prisoner", career.Scene?.Title);
        return career;
    }

    private static (Career Career, Fugitive Case) OpenAndArrive(ulong seed)
    {
        var career = NationTests.Start(seed);
        var lead = Assert.Single(career.FugitiveLeads);
        Assert.True(career.OpenFugitiveCase(lead.Id).Done);
        var record = Assert.Single(career.FugitiveCasesKnown);
        Assert.True(NationTests.Call(career, career.FugitiveHidingPort(record)).Done);
        return (career, record);
    }

    private static (FugitiveWitness Trust, FugitiveExit First, FugitiveExit Second) Corroborate(Career career, Fugitive f)
    {
        var group = career.FugitiveClues(f).GroupBy(c => c.Place).Single(g => g.Count() >= 2);
        var exits = group.SelectMany(Career.FugitiveClueExits).Distinct().ToArray();
        Assert.Equal(2, exits.Length);
        return (group.First().Witness, exits[0], exits[1]);
    }

    private static (Career Career, Fugitive Case) Catch(ulong seed)
    {
        var (career, record) = OpenAndArrive(seed);
        foreach (var w in Enum.GetValues<FugitiveWitness>())
            Assert.True(career.QuestionFugitiveWitness(record, w).Done);
        var (trust, a, b) = Corroborate(career, record);
        Assert.True(career.SearchForFugitive(record, trust, a, b).Done);
        Assert.Equal(FugitiveStatus.Caught, record.Status);
        return (career, record);
    }
}
