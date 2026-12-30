using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class ActionAudit249To253Tests
{
    [Fact]
    public void KnockedOffStairsDoesNotCostAnotherOrder()
    {
        var drill = new BladeDrill(7, reactiveOpponent: true);
        drill.MoveToSlot(12);
        drill.StageOpponent(BladeMove.HighChop, 0.95);
        drill.TickReactive(0.1);
        Assert.Equal(10, drill.Slot);
        Assert.Equal(0, drill.RecoveryBeats);
        Assert.NotEqual(BladeOutcomeKind.RecoveryIgnored, drill.Act(BladeMove.Thrust).Kind);
    }

    [Fact]
    public void BladeFeedbackUsesActualChangesAtTheRailAndAdvantageFloor()
    {
        var drill = new BladeDrill(7, Difficulty.Landsman);
        drill.StageOpponent(BladeMove.Thrust);
        var punished = drill.Act(BladeMove.Taunt);
        Assert.Equal(0, punished.AdvantageDelta);
        Assert.Contains("costs 0 advantage", punished.Summary);
        drill.MoveToSlot(15);
        drill.SetProp(15, DeckProp.Gaff);
        var hit = drill.Act(BladeMove.HighChop);
        Assert.Equal(5, hit.PositionDelta);
        Assert.Contains("+5 position", hit.Summary);
    }

    private static readonly BoardingSide Ninety = new() { Crew = 90, Morale = 1, Officers = 1, Condition = 1, Guns = 4 };
    private static readonly BoardingSide Sixty = new() { Crew = 60, Morale = 1, Officers = 1, Condition = 1, Guns = 4 };
    private static readonly BoardingSituation StandardGrapple = new()
    {
        Name = "Audit grapple",
        Story = "The hulls touch.",
        Yours = Ninety,
        Theirs = Sixty,
        Hidden = true,
        Suspicion = .45,
        Fear = .4,
        Trust = .6,
    };

    private static BoardingTuning Tuning => GameData.Boardings.Tuning;

    // -------------------------------------------------------------------------
    // Issue #249 — Boarding crew, terms, repel, preparation, and live counts
    // -------------------------------------------------------------------------

    [Fact]
    public void Issue249_C1_ApproachFrontageDetectionAndReserveMovement()
    {
        var opening = new Boarding(StandardGrapple, Tuning, 7);
        Assert.Contains("win 2 rounds or clear her deck", opening.Now!.Story);
        Assert.Contains("frontage 80", opening.Now.Choices.Single(c => c.Key == "broadside").Detail);
        Assert.Contains("26 fit", opening.Now.Choices.Single(c => c.Key == "bow").Detail);
        Assert.Contains("frontage 40", opening.Now.Choices.Single(c => c.Key == "surprise").Detail);
        Assert.Contains("×0.45", opening.Now.Choices.Single(c => c.Key == "surprise").Detail);

        // Compare 1/3, 2/3, and all reserves from 90 hands.
        var reserves = new[] { "third", "most", "all" }.Select(commit =>
        {
            var b = new Boarding(StandardGrapple, Tuning with { RoundsToWin = 5 }, 7);
            b.Choose("bow");
            Assert.Contains("in reserve", b.Now!.Choices.Single(c => c.Key == commit).Detail);
            b.Choose(commit);
            return b.Reserve;
        }).ToArray();
        Assert.Equal(new[] { 60, 30, 0 }, reserves);

        // Calling reinforcements moves every reserve hand across and conserves totals.
        var board = new Boarding(StandardGrapple, Tuning with { RoundsToWin = 5 }, 7);
        board.Choose("bow");
        board.Choose("most");
        var beforeAcross = board.Across;
        var beforeReserve = board.Reserve;
        Assert.Contains($"{beforeAcross} → {beforeAcross + beforeReserve}", board.Now!.Choices.Single(c => c.Key == "reserve").Detail);
        board.Choose("reserve");
        Assert.Equal(0, board.Reserve);
        Assert.Equal(board.StartingYours, board.Across + board.Reserve + board.YourLosses);
        Assert.Equal(board.StartingTheirs, board.TheirMen + board.TheirLosses);
        Assert.Contains($"{beforeReserve} → 0 held back", board.Now!.Story);

        // Negative/fault controls:
        // 1) Surprise closed when not hidden and rejected if forced.
        var plain = new Boarding(StandardGrapple with { Hidden = false }, Tuning, 7);
        Assert.NotNull(plain.Now!.Choices.Single(c => c.Key == "surprise").Closed);
        Assert.Throws<ArgumentException>(() => plain.Choose("surprise"));
        // 2) Reinforce unavailable once reserve is empty.
        Assert.DoesNotContain(board.Now!.Choices, c => c.Key == "reserve");
        Assert.Throws<ArgumentException>(() => board.Choose("reserve"));
        // 3) Refused surrender demand closes surprise.
        var demanded = new Boarding(StandardGrapple with { Fear = 0 }, Tuning, 1);
        demanded.Choose("demand");
        if (demanded.Now is not null)
        {
            Assert.NotNull(demanded.Now.Choices.Single(c => c.Key == "surprise").Closed);
            Assert.Throws<ArgumentException>(() => demanded.Choose("surprise"));
        }
    }

    [Fact]
    public void Issue249_C2_TermsQuoteRefusalResolveAndExactThirtyPercentCover()
    {
        // Terms quote distinguishes 75% prize vs 100% capture, states refusal resolve ×1.3, and locks after one attempt.
        var sawAccepted = false;
        var sawRefused = false;
        for (ulong seed = 1; seed <= 120 && (!sawAccepted || !sawRefused); seed++)
        {
            var b = new Boarding(StandardGrapple, Tuning with { RoundsToWin = 5 }, seed);
            b.Choose("bow");
            b.Choose("most");
            var termsChoice = b.Now!.Choices.Single(c => c.Key == "terms");
            Assert.Contains("One-time offer: 75% prize vs 100% full capture", termsChoice.Detail);
            Assert.Contains("×1.3", termsChoice.Detail);
            var ratioBefore = b.Ratio;
            var resolveBefore = b.TheirResolve;
            b.Choose("terms");
            if (b.Result is { End: BoardingEnd.CapturedOnTerms } res)
            {
                Assert.Equal(75, res.Prize);
                sawAccepted = true;
            }
            else
            {
                Assert.Equal(resolveBefore * 1.3, b.TheirResolve, 8);
                Assert.True(b.Ratio < ratioBefore);
                Assert.Contains("×1.3", b.Now!.Story);
                Assert.NotNull(b.Now.Choices.Single(c => c.Key == "terms").Closed);
                // Negative control: second terms call rejected.
                Assert.Throws<ArgumentException>(() => b.Choose("terms"));
                sawRefused = true;
            }
        }
        Assert.True(sawAccepted && sawRefused);

        // Covered withdrawal: exactly 30% reserve (10 hands, 2/3 commits 7 -> 3 held = 30%) vs one hand below (7 hands, 2/3 commits 5 -> 2 held, threshold 3).
        var at30 = new Boarding(StandardGrapple with { Yours = Ninety with { Crew = 10, Guns = 0 }, Theirs = Sixty with { Crew = 10, Guns = 0 } }, Tuning with { RoundsToWin = 5 }, 7);
        at30.Choose("bow");
        at30.Choose("most");
        Assert.Equal(3, at30.Reserve);
        Assert.Equal(3, at30.CoverRequired);
        Assert.True(at30.IsCovered);
        Assert.Equal(1.0, at30.Now!.Choices.Single(c => c.Key == "withdraw").Chance);
        at30.Choose("withdraw");
        Assert.Equal(BoardingEnd.Withdrew, at30.Result!.End);

        var oneBelow = new Boarding(StandardGrapple with { Yours = Ninety with { Crew = 7, Guns = 0 }, Theirs = Sixty with { Crew = 10, Guns = 0 } }, Tuning with { RoundsToWin = 5 }, 7);
        oneBelow.Choose("bow");
        oneBelow.Choose("most");
        Assert.Equal(2, oneBelow.Reserve);
        Assert.Equal(3, oneBelow.CoverRequired);
        Assert.False(oneBelow.IsCovered);
        var withdrawChance = oneBelow.Now!.Choices.Single(c => c.Key == "withdraw").Chance!.Value;
        Assert.Equal(0.45 + 0.5 * Odds.FromRatio(oneBelow.Ratio), withdrawChance, 8);
        Assert.True(withdrawChance < 1.0);
        Assert.Contains("Uncovered", oneBelow.Now.Choices.Single(c => c.Key == "withdraw").Detail);

        // Negative control: uncovered withdrawal risks ShipLost on failure and extra 24% losses on escape.
        var sawLost = false;
        var sawEscapedWithLosses = false;
        for (ulong seed = 1; seed <= 80 && (!sawLost || !sawEscapedWithLosses); seed++)
        {
            var risky = new Boarding(StandardGrapple with { Yours = Ninety with { Crew = 20, Guns = 0 }, Theirs = Sixty with { Crew = 40, Guns = 0 } }, Tuning with { RoundsToWin = 5 }, seed);
            risky.Choose("bow");
            risky.Choose("all");
            if (risky.Now is null) continue;
            var lossesBefore = risky.YourLosses;
            var expectedExtra = (int)Math.Round(risky.Across * Tuning.LoserLosses);
            risky.Choose("withdraw");
            if (risky.Result!.End == BoardingEnd.ShipLost) sawLost = true;
            else if (risky.Result.End == BoardingEnd.Withdrew && risky.Result.YourLosses == lossesBefore + expectedExtra)
                sawEscapedWithLosses = true;
        }
        Assert.True(sawLost && sawEscapedWithLosses);
    }

    [Fact]
    public void Issue249_C3_RepelHoldCounterYieldAndConsecutiveCutFreeCap()
    {
        var repel = new Repel("La Fortuna", Ninety, Sixty, Tuning with { RoundsToWin = 5 }, 7);
        var holdChance = repel.Now!.Choices.Single(c => c.Key == "hold").Chance!.Value;
        var counterChance = repel.Now.Choices.Single(c => c.Key == "counter").Chance!.Value;
        Assert.True(holdChance > counterChance);

        // Negative control: invalid choice rejected.
        Assert.Throws<ArgumentException>(() => repel.Choose("parry"));

        // Yield ends immediately with 0 casualties and refuses further orders.
        repel.Choose("yield");
        Assert.Equal(RepelEnd.GaveUp, repel.Result!.End);
        Assert.Equal(0, repel.Result.YourLosses);
        Assert.Throws<ArgumentException>(() => repel.Choose("hold"));

        // Consecutive failed cut attempts escalate by +0.20 per try up to the 0.90 cap.
        var sawCap = false;
        for (ulong seed = 1; seed <= 200 && !sawCap; seed++)
        {
            var cutTest = new Repel("La Fortuna", Ninety with { Crew = 30 }, Sixty with { Crew = 60 }, Tuning with { RoundsToWin = 5 }, seed);
            var chances = new List<double>();
            while (cutTest.Now is not null && chances.Count < 4)
            {
                var c = cutTest.Now.Choices.Single(x => x.Key == "cut").Chance!.Value;
                Assert.InRange(c, 0.30, 0.90);
                chances.Add(c);
                cutTest.Choose("cut");
            }
            if (chances.Count == 4 && chances[1] > chances[0] && Math.Abs(chances[^1] - 0.90) < 1e-9)
                sawCap = true;
        }
        Assert.True(sawCap);

        // Hold -> ThrownBack, Counter -> TookHer, Cut -> CutFree via real Career settlement.
        var cutSettled = false;
        for (ulong seed = 1; seed <= 60 && !cutSettled; seed++)
        {
            var career = OffOpenSea(seed);
            var vessel = career.State.Vessels.First(v => v.Trade == Trade.Warship && v.Nation == Nation.Spain);
            PlaceNear(career, vessel);
            var foe = career.World.Find(vessel.Ship)!;
            career.Player.Fit(crew: 12);
            foe.Fit(crew: foe.Class.Crew, guns: 0);
            var shipId = career.Player.Id;
            career.Step(new Command.CutClock(true), new Command.Engage(foe.Id, WithGunfire: false));
            foe.MoveTo(career.Player.Position + new Vec2(1, 0), career.Player.Heading, 0);
            career.Step();
            if (career.Scene is not Repel r) continue;
            career.Choose("cut");
            if (r.Result?.End == RepelEnd.CutFree)
            {
                Assert.True(career.AtSea);
                Assert.Equal(shipId, career.Player.Id);
                Assert.Null(career.Loss);
                Assert.Null(career.Spoils);
                Assert.True(career.State.GrappleRest > 0);
                cutSettled = true;
            }
        }
        Assert.True(cutSettled);
    }

    [Fact]
    public void Issue249_C4_PreparedRailExchangeAheadAndBehindWithoutForcingBestChoice()
    {
        var sawAhead = false;
        var sawBehindOrTied = false;
        for (ulong seed = 1; seed <= 40 && (!sawAhead || !sawBehindOrTied); seed++)
        {
            var quick = new Boarding(StandardGrapple with { Yours = Sixty, Theirs = Sixty, Preparation = BoardingPreparation.Quick }, Tuning with { RoundsToWin = 5 }, seed);
            var guarded = new Boarding(StandardGrapple with { Yours = Sixty, Theirs = Sixty, Preparation = BoardingPreparation.Guarded }, Tuning with { RoundsToWin = 5 }, seed);
            foreach (var b in new[] { quick, guarded })
            {
                b.Choose("bow");
                b.Choose("most");
            }
            var ahead = quick.RoundsWon > quick.RoundsLost;
            Assert.Contains("Quick", quick.Now!.Choices.Single(c => c.Key == "exchange").Detail);
            Assert.Contains("Guarded", guarded.Now!.Choices.Single(c => c.Key == "exchange").Detail);

            quick.Choose("exchange");
            guarded.Choose("exchange");
            // Both preparations show identical cue story and hide numeric Chance so neither button spoils a forced choice.
            Assert.Equal(quick.Now!.Story, guarded.Now!.Story);
            var qBrace = quick.Now.Choices.Single(c => c.Key == "brace");
            var qRush = quick.Now.Choices.Single(c => c.Key == "rush-gap");
            var gBrace = guarded.Now.Choices.Single(c => c.Key == "brace");
            Assert.Null(qBrace.Chance);
            Assert.Null(qRush.Chance);
            Assert.Contains("×1.42", qRush.Detail);
            Assert.Contains("×1.25", qBrace.Detail);
            Assert.Contains("×0.9", gBrace.Detail);
            Assert.Contains("×0.83", gBrace.Detail);

            // Backing out does NOT consume the one-time exchange.
            quick.Choose("back-rail");
            Assert.False(quick.ExchangeUsed);
            Assert.Contains(quick.Now!.Choices, c => c.Key == "exchange");
            quick.Choose("exchange");

            var correct = ahead ? "rush-gap" : "brace";
            var resolveBefore = guarded.TheirResolve;
            quick.Choose(correct);
            guarded.Choose(correct);
            Assert.True(quick.ExchangeUsed);
            Assert.True(guarded.ExchangeUsed);
            // Negative control: offered once only.
            Assert.DoesNotContain(quick.Now!.Choices, c => c.Key == "exchange");
            Assert.Throws<ArgumentException>(() => quick.Choose("exchange"));
            if (!ahead)
            {
                Assert.Equal(resolveBefore * 0.9, guarded.TheirResolve, 8);
                sawBehindOrTied = true;
            }
            else sawAhead = true;
        }
        Assert.True(sawAhead && sawBehindOrTied);

        // Negative control: Standard preparation never offers a rail exchange.
        var standard = new Boarding(StandardGrapple with { Preparation = BoardingPreparation.Standard }, Tuning with { RoundsToWin = 5 }, 7);
        standard.Choose("bow");
        standard.Choose("most");
        Assert.DoesNotContain(standard.Now!.Choices, c => c.Key == "exchange");
        Assert.Throws<ArgumentException>(() => standard.Choose("exchange"));
    }

    [Fact]
    public void Issue249_C5_IdlePauseCausesNoCasualtiesAndLiveCountsConserveTotals()
    {
        var board = new Boarding(StandardGrapple, Tuning with { RoundsToWin = 5 }, 7);
        for (var i = 0; i < 15; i++)
        {
            Assert.Equal(0, board.YourLosses);
            Assert.Equal(0, board.TheirLosses);
            Assert.Equal(90, board.Reserve);
            Assert.Equal(60, board.TheirMen);
            Assert.NotNull(board.Now);
        }

        // Negative control: rejected input during pause does not drain crew.
        Assert.Throws<ArgumentException>(() => board.Choose("press"));
        Assert.Equal(0, board.YourLosses);
        Assert.Equal(0, board.TheirLosses);

        board.Choose("broadside");
        board.Choose("most");
        var snapshot = (board.Across, board.Reserve, board.TheirMen, board.YourLosses, board.TheirLosses);
        Assert.True(board.YourLosses > 0 || board.TheirLosses > 0);
        Assert.Equal(board.StartingYours, board.Across + board.Reserve + board.YourLosses);
        Assert.Equal(board.StartingTheirs, board.TheirMen + board.TheirLosses);
        for (var i = 0; i < 15; i++)
            Assert.Equal(snapshot, (board.Across, board.Reserve, board.TheirMen, board.YourLosses, board.TheirLosses));

        while (board.Now is not null) board.Choose("press");
        Assert.Equal(board.YourLosses, board.Result!.YourLosses);
        Assert.Equal(board.TheirLosses, board.Result.TheirLosses);
        Assert.Equal(board.StartingYours, board.Across + board.Reserve + board.Result.YourLosses);
        Assert.Equal(board.StartingTheirs, board.TheirMen + board.Result.TheirLosses);
    }

    // -------------------------------------------------------------------------
    // Issue #250 — Rival intelligence, release, preparation, gear, and tempo
    // -------------------------------------------------------------------------

    [Fact]
    public void Issue250_C1_ConflictingTemperamentReportsInformOpeningWithoutCertainty()
    {
        var proud = new FaceOff(new("Captain A", FaceOffTemperament.Proud, true, 0), 7);
        var calc = new FaceOff(new("Captain A", FaceOffTemperament.Calculating, true, 0), 7);
        Assert.Equal("bluff", proud.Now!.Choices.MaxBy(c => c.Chance)!.Key);
        Assert.Equal("strike", calc.Now!.Choices.MaxBy(c => c.Chance)!.Key);
        Assert.All(proud.Now.Choices, c => Assert.InRange(c.Chance!.Value, .07, .95));
        Assert.Contains("Bluff is strong", Career.TemperamentBrief(FaceOffTemperament.Proud));
        Assert.Contains("Strike is strong", Career.TemperamentBrief(FaceOffTemperament.Calculating));
        Assert.Contains("never guaranteed", Career.TemperamentBrief(FaceOffTemperament.Proud));

        // Negative controls:
        // 1) Unknown rival hides all explicit chances and workings.
        var unknown = new FaceOff(new("Captain A", FaceOffTemperament.Proud, false, 0), 7);
        Assert.All(unknown.Now!.Choices, c => { Assert.Null(c.Chance); Assert.Null(c.Workings); });
        // 2) Repeating the same clue source never unlocks temperament.
        var career = NationTests.Start(1);
        var here = career.State.InPort!;
        var rival = career.State.Rivals.First(r => career.RivalShip(r) is { Lying: true } v && v.From == here);
        Assert.True(career.AskAboutRival(rival, RivalClueSource.Tavern).Done);
        Assert.True(career.AskAboutRival(rival, RivalClueSource.Tavern).Done);
        Assert.Null(career.RivalIntel(rival)!.Temperament);
        Assert.True(career.AskAboutRival(rival, RivalClueSource.Contacts).Done);
        Assert.NotNull(career.RivalIntel(rival)!.Temperament);
    }

    [Fact]
    public void Issue250_C2_UnconditionalReleaseCooldownBoundaryDaySixAndDaySeven()
    {
        Career? won = null;
        Rival? rival = null;
        Ship? ship = null;
        for (ulong seed = 1; seed <= 30 && won is null; seed++)
        {
            var c = NationTests.Start(seed);
            var r = c.State.Rivals[0];
            var v = c.RivalShip(r)!;
            c.LeavePort();
            TrafficTests.Lay(c, v, new Vec2(-900, 0), new Vec2(120, 0), "tortuga");
            var s = c.World.Find(v.Ship)!;
            s.Fit(crew: s.Class.MinCrew);
            c.Take(s);
            var scene = Assert.IsType<FaceOff>(c.Scene);
            while (scene.Won < 2 && scene.Lost < 2)
                c.Choose((scene.Won + scene.Lost) % 2 == 0 ? "bargain" : "bluff");
            if (scene.Won == 2) (won, rival, ship) = (c, r, s);
        }
        Assert.NotNull(won);
        var releaseChoice = won!.Scene!.Now!.Choices.Single(c => c.Key == "release");
        Assert.Contains("7 days", releaseChoice.Detail);
        var chestBefore = won.Company.Chest;
        var wordBefore = won.State.Renown.Word;
        var releasedDay = won.Day;

        won.Choose("release");
        Assert.Null(won.Spoils);
        Assert.Equal(chestBefore, won.Company.Chest);
        Assert.Equal(wordBefore, won.State.Renown.Word);
        Assert.False(rival!.Encounters.Allied);
        Assert.False(rival.Encounters.Dealt);
        Assert.Equal(releasedDay + 7, rival.Encounters.CanFaceAfter, 6);

        // Negative control: Day + 6 (and Day + 6.99) still blocks a new face-off.
        won.Pass(6.0);
        won.Take(ship!);
        Assert.Null(won.Scene);
        Assert.Null(won.Spoils);
        won.Pass(0.99);
        won.Take(ship!);
        Assert.Null(won.Scene);

        // Eligible again at Day + 7.
        won.Pass(0.02);
        won.Take(ship!);
        Assert.IsType<FaceOff>(won.Scene);
    }

    [Fact]
    public void Issue250_C3_AdvancePreparationLockInBeginnerDefaultsAndCancel()
    {
        foreach (var diff in Enum.GetValues<Difficulty>())
        {
            var c = NationTests.Start();
            c.State.Difficulty = diff;
            Assert.Equal(BoardingPreparation.Standard, c.DeckPreparation);
            Assert.True(c.PrepareBoarding(BoardingPreparation.Quick).Done);
            Assert.True(c.PrepareBoarding(BoardingPreparation.Guarded).Done);
            Assert.Equal(BoardingPreparation.Guarded, Career.Load(GameData.Rules, c.Save(), "prep").DeckPreparation);
        }

        // Negative controls:
        // 1) Invalid enum value rejected.
        var locked = OffOpenSea(7);
        Assert.False(locked.PrepareBoarding((BoardingPreparation)99).Done);
        // 2) Locked once a boarding scene is active.
        var vessel = locked.State.Vessels.First(v => v.Trade == Trade.Merchant && v.Nation == Nation.England);
        PlaceNear(locked, vessel);
        var foe = locked.World.Find(vessel.Ship)!;
        foe.Fit(crew: 80);
        locked.Step(new Command.CutClock(true), new Command.Engage(foe.Id, WithGunfire: false));
        foe.MoveTo(locked.Player.Position + new Vec2(1, 0), locked.Player.Heading, 0);
        locked.Step();
        Assert.IsType<Boarding>(locked.Scene);
        Assert.False(locked.PrepareBoarding(BoardingPreparation.Quick).Done);
        Assert.Equal(BoardingPreparation.Standard, locked.DeckPreparation);
    }

    [Fact]
    public void Issue250_C4_AheadBehindAndLoneFighterStatusAtBothEnds()
    {
        var noLosses = Tuning with { WinnerLosses = 0, LoserLosses = 0, Broadside = Tuning.Broadside with { UnderGuns = 0 } };
        var lone = new Boarding(StandardGrapple with
        {
            Yours = Ninety with { Crew = 1, Guns = 0 },
            Theirs = Sixty with { Crew = 1, Guns = 0 },
        }, noLosses, 7);
        lone.Choose("broadside");
        lone.Choose("all");
        Assert.Equal(1, lone.Across);
        Assert.Equal(1, lone.TheirMen);
        Assert.Equal(0.5, lone.Now!.Choices.Single(c => c.Key == "press").Chance!.Value, 8);
        Assert.True(lone.Now.Heading is "You have the upper hand" or "It is going badly");

        // Negative control: FaceOff rejects ending choices before two wins.
        var duel = new FaceOff(new("Rival", FaceOffTemperament.Proud, true, 0), 7);
        Assert.Throws<ArgumentException>(() => duel.Choose("capture"));
        Assert.Throws<ArgumentException>(() => duel.Choose("release"));
    }

    [Fact]
    public void Issue250_C5_GearTiersEffectsTimingArmourWoundAndChanceClamp()
    {
        var baseSit = new FaceOffSituation("Rival", FaceOffTemperament.Proud, true, 0);
        var plain = new FaceOff(baseSit, 7);
        var baseStrike = plain.Now!.Choices.Single(c => c.Key == "strike").Chance!.Value;
        var baseBluff = plain.Now.Choices.Single(c => c.Key == "bluff").Chance!.Value;

        // Sword tier 1 (+5%) and tier 2 (+10%) apply on opening AND later Strike, never Bluff/Bargain.
        foreach (var tier in new[] { 1, 2 })
        {
            var s = new FaceOff(baseSit with { SwordTier = tier }, 7);
            Assert.Equal(baseStrike + .05 * tier, s.Now!.Choices.Single(c => c.Key == "strike").Chance!.Value, 6);
            Assert.Equal(baseBluff, s.Now.Choices.Single(c => c.Key == "bluff").Chance!.Value, 6);
            Assert.Contains($"Blade +{tier * 5}%", s.Now.Choices.Single(c => c.Key == "strike").Workings);
            s.Choose("bargain");
            Assert.Equal(baseStrike + .05 * tier, s.Now!.Choices.Single(c => c.Key == "strike").Chance!.Value, 6);
        }

        // Pistol tier 1 (+7%) and tier 2 (+14%) apply ONLY on opening Strike.
        foreach (var tier in new[] { 1, 2 })
        {
            var p = new FaceOff(baseSit with { PistolTier = tier }, 7);
            Assert.Equal(baseStrike + .07 * tier, p.Now!.Choices.Single(c => c.Key == "strike").Chance!.Value, 6);
            Assert.Contains($"Pistol +{tier * 7}% (opening only)", p.Now.Choices.Single(c => c.Key == "strike").Workings);
            p.Choose("bargain");
            // Negative control: zero pistol bonus after exchange 1.
            Assert.Equal(baseStrike, p.Now!.Choices.Single(c => c.Key == "strike").Chance!.Value, 6);
            Assert.DoesNotContain("Pistol", p.Now.Choices.Single(c => c.Key == "strike").Workings);
        }

        // Jacket tier 1 (+4%) and tier 2 (+8%) apply ONLY when switching from another approach to Strike.
        foreach (var tier in new[] { 1, 2 })
        {
            var jSwitch = new FaceOff(baseSit with { JacketTier = tier }, 7);
            // Negative control: zero on opening Strike.
            Assert.Equal(baseStrike, jSwitch.Now!.Choices.Single(c => c.Key == "strike").Chance!.Value, 6);
            jSwitch.Choose("bargain");
            Assert.Equal(baseStrike + .04 * tier, jSwitch.Now!.Choices.Single(c => c.Key == "strike").Chance!.Value, 6);
            Assert.Contains($"Jacket +{tier * 4}% (switch)", jSwitch.Now.Choices.Single(c => c.Key == "strike").Workings);

            // Negative control: zero when repeating Strike -> Strike.
            var jRepeat = new FaceOff(baseSit with { JacketTier = tier }, 7);
            jRepeat.Choose("strike");
            Assert.Equal(baseStrike - .13, jRepeat.Now!.Choices.Single(c => c.Key == "strike").Chance!.Value, 6);
        }

        // Armor never alters hit chance, only wound prevention (0% / 25% / 50%).
        var armored = new FaceOff(baseSit with { ArmorTier = 2 }, 7);
        Assert.Equal(baseStrike, armored.Now!.Choices.Single(c => c.Key == "strike").Chance!.Value, 6);
        var (losses0, warded0, losses2, warded2) = (0, 0, 0, 0);
        for (ulong seed = 1; seed <= 800; seed++)
        {
            var a0 = new FaceOff(baseSit with { ArmorTier = 0 }, seed);
            a0.Choose("strike");
            if (a0.Lost == 1) { losses0++; if (!a0.Wounded) warded0++; }
            var a2 = new FaceOff(baseSit with { ArmorTier = 2 }, seed);
            a2.Choose("strike");
            if (a2.Lost == 1) { losses2++; if (!a2.Wounded) warded2++; }
        }
        Assert.True(losses0 > 100 && warded0 == 0);
        Assert.InRange(warded2 / (double)losses2, 0.40, 0.60);

        // Clamp bounds: upper .95 and lower .07 with explicit workings note.
        var high = new FaceOff(new("Rival", FaceOffTemperament.Calculating, true, .19, SwordTier: 2, PistolTier: 2), 7);
        var highStrike = high.Now!.Choices.Single(c => c.Key == "strike");
        Assert.Equal(.95, highStrike.Chance!.Value, 8);
        Assert.Contains("Clamped to 7%–95%", highStrike.Workings);

        var low = new FaceOff(new("Rival", FaceOffTemperament.Cautious, true, -.19, FaceOffApproach.Strike, 3, DifficultyPressure: .12), 7);
        var lowStrike = low.Now!.Choices.Single(c => c.Key == "strike");
        Assert.Equal(.07, lowStrike.Chance!.Value, 8);
        Assert.Contains("Clamped to 7%–95%", lowStrike.Workings);
    }

    [Fact]
    public void Issue250_C6_PlayerPacedVsReactiveModeDifficultyAndTauntRecovery()
    {
        // Campaign FaceOff: player-paced, difficulty lowers odds.
        var easyFace = new FaceOff(new("Rival", FaceOffTemperament.Proud, true, 0, DifficultyPressure: -.05), 7);
        var hardFace = new FaceOff(new("Rival", FaceOffTemperament.Proud, true, 0, DifficultyPressure: .08), 7);
        Assert.True(easyFace.Now!.Choices.Single(c => c.Key == "strike").Chance > hardFace.Now!.Choices.Single(c => c.Key == "strike").Chance);

        // Prototype reactive mode: faster intervals on harder difficulty, legal counters, and taunt distribution with recovery.
        var easyDrill = new BladeDrill(seed: 7, difficulty: Difficulty.Landsman, reactiveOpponent: true);
        var hardDrill = new BladeDrill(seed: 7, difficulty: Difficulty.Terror, reactiveOpponent: true);
        Assert.True(easyDrill.ReactionIntervalTicks > hardDrill.ReactionIntervalTicks);
        Assert.Equal(BladeMove.Parry, hardDrill.ChooseReactiveMove(BladeMove.Thrust, 0.5));
        Assert.Equal(BladeMove.Duck, hardDrill.ChooseReactiveMove(BladeMove.HighChop, 0.5));
        Assert.Equal(BladeMove.Jump, hardDrill.ChooseReactiveMove(BladeMove.LowSlash, 0.5));

        // Negative control: before 25% progress, reactive AI does not auto-counter HighChop/LowSlash.
        Assert.NotEqual(BladeMove.Duck, hardDrill.ChooseReactiveMove(BladeMove.HighChop, 0.15));

        // Seeded taunt response yields thrust/high/low distribution and leaves a viable recovery counter next beat.
        var seen = new Dictionary<BladeMove, int> { [BladeMove.Thrust] = 0, [BladeMove.HighChop] = 0, [BladeMove.LowSlash] = 0 };
        for (ulong s = 1; s <= 120; s++)
        {
            var d = new BladeDrill(seed: s, difficulty: Difficulty.AbleSeaman, reactiveOpponent: true);
            var taunt = d.Act(BladeMove.Taunt);
            Assert.Equal(BladeOutcomeKind.TauntSuccess, taunt.Kind);
            Assert.Equal(20, taunt.AdvantageDelta);
            seen[d.OpponentState]++;
            var recovery = d.Act(BladeDrill.LegalCounterFor(d.OpponentState));
            Assert.True(recovery.Kind is BladeOutcomeKind.Parry or BladeOutcomeKind.Evade);
        }
        Assert.True(seen[BladeMove.Thrust] > seen[BladeMove.HighChop] && seen[BladeMove.HighChop] > 10 && seen[BladeMove.LowSlash] > 10);

        // Negative control: taunting into an active attack is punished.
        var punished = new BladeDrill(seed: 7);
        punished.StageOpponent(BladeMove.HighChop, 0.5);
        var badTaunt = punished.Act(BladeMove.Taunt);
        Assert.Equal(BladeOutcomeKind.TauntPunished, badTaunt.Kind);
        Assert.Equal(-20, badTaunt.AdvantageDelta);
    }

    // -------------------------------------------------------------------------
    // Issue #251 — Playable blade counter & deck interaction prototype
    // -------------------------------------------------------------------------

    [Fact]
    public void Issue251_C1_AttackHeightsCuesPositionShiftAndThrustClash()
    {
        Assert.Contains("HIGH CHOP", BladeDrill.AttackCue(BladeMove.HighChop));
        Assert.Contains("LOW SLASH", BladeDrill.AttackCue(BladeMove.LowSlash));
        Assert.Contains("STRAIGHT THRUST", BladeDrill.AttackCue(BladeMove.Thrust));

        var chop = new BladeDrill(7);
        chop.SetProp(chop.Slot, DeckProp.None);
        var chopHit = chop.Act(BladeMove.HighChop);
        Assert.Equal(BladeOutcomeKind.Hit, chopHit.Kind);
        Assert.Equal(10, chopHit.PositionDelta);

        var slash = new BladeDrill(7);
        slash.SetProp(slash.Slot, DeckProp.None);
        var slashHit = slash.Act(BladeMove.LowSlash);
        Assert.Equal(BladeOutcomeKind.Hit, slashHit.Kind);
        Assert.Equal(10, slashHit.PositionDelta);

        var unopposedThrust = new BladeDrill(7);
        var thrustHit = unopposedThrust.Act(BladeMove.Thrust);
        Assert.Equal(BladeOutcomeKind.Hit, thrustHit.Kind);
        Assert.Equal(5, thrustHit.PositionDelta);

        // Mirrored thrust past half progress clashes (0 position shift).
        var clash = new BladeDrill(7);
        clash.StageOpponent(BladeMove.Thrust, 0.55);
        var clashBeat = clash.Act(BladeMove.Thrust);
        Assert.Equal(BladeOutcomeKind.Clash, clashBeat.Kind);
        Assert.Equal(0, clashBeat.PositionDelta);
        Assert.Contains("clash", clashBeat.Summary, StringComparison.OrdinalIgnoreCase);

        // Negative controls:
        // 1) Opposed attack countered by opponent misses with 0 position delta.
        var countered = new BladeDrill(7);
        countered.SetProp(countered.Slot, DeckProp.None);
        countered.StageOpponent(BladeMove.Duck, 0.5);
        var miss = countered.Act(BladeMove.HighChop);
        Assert.Equal(BladeOutcomeKind.Miss, miss.Kind);
        Assert.Equal(0, miss.PositionDelta);
        // 2) Mirrored thrust below 0.5 does NOT clash.
        var earlyThrust = new BladeDrill(7);
        earlyThrust.StageOpponent(BladeMove.Thrust, 0.30);
        Assert.Equal(BladeOutcomeKind.Hit, earlyThrust.Act(BladeMove.Thrust).Kind);
    }

    [Fact]
    public void Issue251_C2_CountersTimingWindowAndBeginnerParryFallback()
    {
        foreach (var (attack, counter) in new[] { (BladeMove.HighChop, BladeMove.Duck), (BladeMove.LowSlash, BladeMove.Jump), (BladeMove.Thrust, BladeMove.Parry) })
        {
            // Early <= 1/6 fails (on Landsman so early Jump/Duck does not convert to Rope/Dodge).
            var early = new BladeDrill(7, Difficulty.Landsman);
            early.StageOpponent(attack, BladeDrill.CounterWindowOpen);
            Assert.Equal(BladeOutcomeKind.TooEarlyHit, early.Act(counter).Kind);

            // Valid inside (1/6, 4/5) succeeds.
            var valid = new BladeDrill(7, Difficulty.AbleSeaman);
            valid.StageOpponent(attack, 0.50);
            var validBeat = valid.Act(counter);
            Assert.True(validBeat.Kind is BladeOutcomeKind.Evade or BladeOutcomeKind.Parry);
            Assert.Equal(0, validBeat.PositionDelta);

            // Late >= 4/5 fails.
            var late = new BladeDrill(7, Difficulty.AbleSeaman);
            late.StageOpponent(attack, BladeDrill.CounterWindowClose);
            Assert.Equal(BladeOutcomeKind.TooLateHit, late.Act(counter).Kind);
        }

        // Beginner Parry fallback on Landsman vs exact counter required on AbleSeaman.
        var beginner = new BladeDrill(7, Difficulty.Landsman);
        beginner.StageOpponent(BladeMove.HighChop, 0.50);
        var fb = beginner.Act(BladeMove.Parry);
        Assert.Equal(BladeOutcomeKind.BeginnerParryFallback, fb.Kind);

        // Negative control: AbleSeaman rejects Parry against HighChop and LowSlash.
        var able = new BladeDrill(7, Difficulty.AbleSeaman);
        able.StageOpponent(BladeMove.HighChop, 0.50);
        Assert.Equal(BladeOutcomeKind.WrongCounterHit, able.Act(BladeMove.Parry).Kind);
        able.StageOpponent(BladeMove.LowSlash, 0.50);
        Assert.Equal(BladeOutcomeKind.WrongCounterHit, able.Act(BladeMove.Parry).Kind);
    }

    [Fact]
    public void Issue251_C3_TauntsAndEarlyRopeAndDodgeCountersVsEvadeOnly()
    {
        // Taunt against vulnerable (Idle / Defensive) vs ready (Attacking).
        var vsDefense = new BladeDrill(7);
        vsDefense.StageOpponent(BladeMove.Parry, 0.5);
        Assert.Equal(BladeOutcomeKind.TauntSuccess, vsDefense.Act(BladeMove.Taunt).Kind);

        // Early Jump vs LowSlash -> RopeCounter (+15); mid-window -> Evade only (0).
        var rope = new BladeDrill(7, Difficulty.AbleSeaman);
        rope.StageOpponent(BladeMove.LowSlash, 0.25);
        var ropeBeat = rope.Act(BladeMove.Jump);
        Assert.Equal(BladeOutcomeKind.RopeCounter, ropeBeat.Kind);
        Assert.Equal(15, ropeBeat.PositionDelta);
        Assert.Equal(15, ropeBeat.AdvantageDelta);

        var evadeJump = new BladeDrill(7, Difficulty.AbleSeaman);
        evadeJump.StageOpponent(BladeMove.LowSlash, 0.50);
        var evadeJumpBeat = evadeJump.Act(BladeMove.Jump);
        Assert.Equal(BladeOutcomeKind.Evade, evadeJumpBeat.Kind);
        Assert.Equal(0, evadeJumpBeat.PositionDelta);

        // Early Duck vs HighChop -> DodgeCounter (+15); mid-window -> Evade only (0).
        var dodge = new BladeDrill(7, Difficulty.AbleSeaman);
        dodge.StageOpponent(BladeMove.HighChop, 0.25);
        var dodgeBeat = dodge.Act(BladeMove.Duck);
        Assert.Equal(BladeOutcomeKind.DodgeCounter, dodgeBeat.Kind);
        Assert.Equal(15, dodgeBeat.PositionDelta);

        // Negative controls:
        // 1) Landsman does not convert early Jump/Duck into Rope/Dodge counter.
        var landsman = new BladeDrill(7, Difficulty.Landsman);
        landsman.StageOpponent(BladeMove.LowSlash, 0.25);
        Assert.Equal(BladeOutcomeKind.Evade, landsman.Act(BladeMove.Jump).Kind);
        // 2) Outside center track (|TrackPosition| > 6, i.e. slot 15 -> +7), early Jump does not convert.
        var edge = new BladeDrill(7, Difficulty.AbleSeaman);
        edge.MoveToSlot(15, triggerStairRecovery: false);
        edge.StageOpponent(BladeMove.LowSlash, 0.25);
        Assert.Equal(BladeOutcomeKind.Evade, edge.Act(BladeMove.Jump).Kind);
    }

    [Fact]
    public void Issue251_C4_SeededPropsHighLowUsesAndSingleConsumptionOnHitAndMiss()
    {
        var a1 = new BladeDrill(seed: 11, venue: BladeVenue.Deck);
        var a2 = new BladeDrill(seed: 11, venue: BladeVenue.Deck);
        var b = new BladeDrill(seed: 29, venue: BladeVenue.Deck);
        Assert.Equal(a1.Props, a2.Props);
        Assert.NotEqual(a1.Props, b.Props);
        Assert.All(new BladeDrill(11, venue: BladeVenue.Tavern).Props, p => Assert.Equal(DeckProp.None, p));
        Assert.All(new BladeDrill(11, venue: BladeVenue.Garden).Props, p => Assert.Equal(DeckProp.None, p));

        foreach (var prop in new[] { DeckProp.Gaff, DeckProp.Bucket })
        {
            foreach (var move in new[] { BladeMove.HighChop, BladeMove.LowSlash })
            {
                var hitDrill = new BladeDrill(7);
                hitDrill.SetProp(hitDrill.Slot, prop);
                var hit = hitDrill.Act(move);
                Assert.Equal(BladeOutcomeKind.PropHit, hit.Kind);
                Assert.Equal(25, hit.AdvantageDelta);
                Assert.Equal(prop, hit.PropConsumed);
                Assert.Equal(DeckProp.None, hitDrill.Props[BladeDrill.CenterSlot]);

                var missDrill = new BladeDrill(7);
                missDrill.SetProp(missDrill.Slot, prop);
                var miss = missDrill.Act(move, forcePropMiss: true);
                Assert.Equal(BladeOutcomeKind.PropMiss, miss.Kind);
                Assert.Equal(0, miss.AdvantageDelta);
                Assert.Equal(prop, miss.PropConsumed);
                Assert.Equal(DeckProp.None, missDrill.Props[BladeDrill.CenterSlot]);

                // Negative control: repeating the move on the same slot never re-uses the consumed prop.
                var second = missDrill.Act(move);
                Assert.Equal(DeckProp.None, second.PropConsumed);
                Assert.NotEqual(BladeOutcomeKind.PropHit, second.Kind);
            }

            // Negative control: Thrust never consumes Gaff or Bucket.
            var thrustDrill = new BladeDrill(7);
            thrustDrill.SetProp(thrustDrill.Slot, prop);
            var thrustBeat = thrustDrill.Act(BladeMove.Thrust);
            Assert.Equal(DeckProp.None, thrustBeat.PropConsumed);
            Assert.Equal(prop, thrustDrill.Props[BladeDrill.CenterSlot]);
        }
    }

    [Fact]
    public void Issue251_C5_StairFootingRecoveryRejectsInputAndUnlocksNextBeat()
    {
        var drill = new BladeDrill(7);
        // Move to slot 10, then HighChop (+2 slots) enters stair slot 12 and triggers recovery.
        drill.MoveToSlot(10, triggerStairRecovery: false);
        drill.SetProp(10, DeckProp.None);
        Assert.Equal(DeckFooting.Clear, drill.Footing);
        var enterStairs = drill.Act(BladeMove.HighChop);
        Assert.Equal(BladeOutcomeKind.Hit, enterStairs.Kind);
        Assert.Equal(12, drill.Slot);
        Assert.Equal(DeckFooting.Stairs, drill.Footing);
        Assert.Equal(1, drill.RecoveryBeats);
        Assert.Contains("STAIRS RECOVERY", drill.Cue);

        var during = drill.Act(BladeMove.HighChop);
        Assert.Equal(BladeOutcomeKind.RecoveryIgnored, during.Kind);
        Assert.Equal(0, during.PositionDelta);
        Assert.Equal(12, drill.Slot);
        Assert.Equal(0, drill.RecoveryBeats);

        // Next legal action immediately executes with no lockout.
        drill.SetProp(12, DeckProp.None);
        var after = drill.Act(BladeMove.Thrust);
        Assert.Equal(BladeOutcomeKind.Hit, after.Kind);
        Assert.Equal(13, drill.Slot);
        Assert.Equal(DeckFooting.Clear, drill.Footing);

        // Negative control: clear slot never rejects orders.
        var clear = new BladeDrill(7);
        Assert.Equal(0, clear.RecoveryBeats);
        Assert.NotEqual(BladeOutcomeKind.RecoveryIgnored, clear.Act(BladeMove.Thrust).Kind);
    }

    [Fact]
    public void Issue251_C6_ReactiveClockRefreshesCueOnStrikeStartAndResolvesTimeout()
    {
        var drill = new BladeDrill(seed: 7, difficulty: Difficulty.AbleSeaman, venue: BladeVenue.Deck, reactiveOpponent: true);
        // After a clean counter, the opponent returns to Idle and Cue describes idle guard.
        drill.StageOpponent(BladeMove.HighChop, 0.50);
        Assert.Equal(BladeOutcomeKind.Evade, drill.Act(BladeMove.Duck).Kind);
        Assert.Equal(BladeMove.Idle, drill.OpponentState);
        Assert.Contains("pauses in guard", drill.Cue);

        // Advancing the reactive clock past ReactionIntervalTicks starts a new strike and rebuilds Cue immediately.
        var stepSeconds = (drill.ReactionIntervalTicks + 1) / 60.0;
        Assert.True(drill.TickReactive(stepSeconds));
        Assert.True(drill.OpponentState is BladeMove.HighChop or BladeMove.LowSlash or BladeMove.Thrust);
        Assert.Equal(0.05, drill.OpponentProgress, 6);
        Assert.StartsWith(BladeDrill.AttackCue(drill.OpponentState), drill.Cue);
        Assert.DoesNotContain("pauses in guard", drill.Cue);

        // Continuing reactive ticks past 1.0 lands TooLateHit and keeps Cue/progress aligned with the next state.
        var landed = false;
        for (var i = 0; i < 60 && !landed; i++)
        {
            drill.TickReactive(0.05);
            if (drill.LastBeat?.Kind == BladeOutcomeKind.TooLateHit) landed = true;
        }
        Assert.True(landed);
        Assert.StartsWith(BladeDrill.AttackCue(drill.OpponentState), drill.Cue);
        if (drill.OpponentState == BladeMove.Idle) Assert.Equal(0, drill.OpponentProgress, 6);

        // Negative control: practice mode leaves reactive clock inactive and Cue unchanged.
        var practice = new BladeDrill(seed: 7, difficulty: Difficulty.AbleSeaman, venue: BladeVenue.Deck, reactiveOpponent: false);
        var beforeCue = practice.Cue;
        Assert.False(practice.TickReactive(1.0));
        Assert.Equal(BladeMove.Idle, practice.OpponentState);
        Assert.Equal(beforeCue, practice.Cue);
    }

    // -------------------------------------------------------------------------
    // Issue #252 — Confrontation venue, triggers, attire/portraits, and endings
    // -------------------------------------------------------------------------

    [Fact]
    public void Issue252_C1_TwoHullsDayDuskNightAndStormHiddenApproachBoundaries()
    {
        Boarding Stage(string kind, double? hour, bool dusk = false, double? stormAge = null)
        {
            var c = OffOpenSea(7);
            var v = c.State.Vessels.First(x => x.Trade == Trade.Merchant && x.Nation == Nation.England);
            v.Kind = kind;
            PlaceNear(c, v);
            var foe = c.World.Find(v.Ship)!;
            foe.Fit(crew: 80);
            var targetHour = dusk
                ? 1 - c.World.Weather!.NightShare + c.World.Weather.Tuning.DuskShare * 0.40
                : hour!.Value;
            c.Step(new Command.SetHour(targetHour));
            if (stormAge is { } age)
            {
                c.Step(new Command.Brew(c.Player.Position, 420, 600));
                c.World.Weather!.Storm!.Age = age;
            }
            c.Step(new Command.CutClock(true), new Command.Engage(foe.Id, WithGunfire: false));
            foe.MoveTo(c.Player.Position + new Vec2(1, 0), c.Player.Heading, 0);
            c.Step();
            return Assert.IsType<Boarding>(c.Scene);
        }

        var sloopDay = Stage("sloop", 0.50);
        var galleonDusk = Stage("war_galleon", null, dusk: true);
        var galleonNight = Stage("war_galleon", 0.94);
        var sloopStorm = Stage("sloop", 0.50, stormAge: 20); // Fury = 1.0 > 0.5 in daylight
        var sloopWeakStorm = Stage("sloop", 0.50, stormAge: 4); // Power = 0.4 -> Fury <= 0.5

        Assert.Equal("Sloop", sloopDay.HullClass);
        Assert.Equal("War galleon", galleonDusk.HullClass);
        Assert.Equal("Daylight", sloopDay.Light);
        Assert.Equal("Dusk", galleonDusk.Light);
        Assert.Equal("Night", galleonNight.Light);
        Assert.Equal("Storm squall", sloopStorm.Light);
        Assert.NotNull(sloopDay.Venue);
        Assert.NotEqual(sloopDay.Venue, galleonDusk.Venue);

        // Darkness > 0.6 or Fury > 0.5 enables surprise; Dusk (<= 0.6) and weak storm (<= 0.5) keep it closed.
        Assert.NotNull(sloopDay.Now!.Choices.Single(c => c.Key == "surprise").Closed);
        Assert.NotNull(galleonDusk.Now!.Choices.Single(c => c.Key == "surprise").Closed);
        Assert.NotNull(sloopWeakStorm.Now!.Choices.Single(c => c.Key == "surprise").Closed);
        Assert.Null(galleonNight.Now!.Choices.Single(c => c.Key == "surprise").Closed);
        Assert.Null(sloopStorm.Now!.Choices.Single(c => c.Key == "surprise").Closed);

        // Negative control (regression guard): daytime storm must NOT falsely claim "in the dark".
        Assert.DoesNotContain("in the dark", sloopStorm.Now.Story);
        Assert.Contains("storm squall", sloopStorm.Now.Story);
    }

    [Fact]
    public void Issue252_C2_CourtshipDisputeTavernWatchAndSmallGarrisonGateTriggers()
    {
        // 1) Letter-triggered courtship dispute.
        var partnerCareer = NationTests.Start(7);
        var contact = partnerCareer.Rules.Data.Partners.First();
        Assert.True(NationTests.Call(partnerCareer, contact.Port).Done);
        partnerCareer.State.Partners.Add(new Partner
        {
            Id = contact.Id,
            Relationship = Relationship.Courtship,
            Memory = contact.Preference,
            Favour = true,
            Gift = true,
            LetterPort = contact.Correspondent,
            LetterRead = true,
            CrisisStarts = partnerCareer.Day + 5,
        });
        // Negative control: not offered before CrisisStarts.
        Assert.DoesNotContain(partnerCareer.PartnerChoices(contact), c => c.Key.StartsWith("dispute-", StringComparison.Ordinal));
        partnerCareer.Pass(5);
        var disputeKeys = partnerCareer.PartnerChoices(contact).Where(c => c.Key.StartsWith("dispute-", StringComparison.Ordinal)).Select(c => c.Key).ToArray();
        Assert.Equal(new[] { "dispute-face", "dispute-negotiate", "dispute-leave" }, disputeKeys);
        Assert.True(partnerCareer.ChoosePartner(contact, "dispute-negotiate").Done);
        Assert.DoesNotContain(partnerCareer.PartnerChoices(contact), c => c.Key.StartsWith("dispute-", StringComparison.Ordinal));

        // 2) Tavern watch challenge.
        var tavernCareer = NationTests.Start(7);
        Assert.True(NationTests.Call(tavernCareer, "baracoa").Done);
        var town = tavernCareer.State.Ports["baracoa"];
        town.Men = 40;
        town.Heat = 5;
        // Negative control: Heat 5 does not trigger intercept.
        Assert.False(tavernCareer.GuardInterceptsTavern);
        town.Heat = 6;
        Assert.True(tavernCareer.GuardInterceptsTavern);
        tavernCareer.State.Renown.Word = 54;
        Assert.False(tavernCareer.SettleTavernGuard("testimony").Done);
        Assert.Equal(8, town.Heat);
        Assert.False(tavernCareer.GuardInterceptsTavern);

        // 3) Small-garrison landward gate demand (<=12) vs full wall assignment (13).
        var gate12 = OffBaracoa(garrison: 6, fort: 35);
        var walk12 = FindBaracoaWalk(gate12);
        Assert.True(gate12.MarchOnTown(walk12, "baracoa").Done);
        Assert.Equal("The keeper at the gate", gate12.Scene!.Now!.Heading);
        var demand = gate12.Scene.Now.Choices.Single(c => c.Key == "demand-watch");
        Assert.NotNull(demand.Chance);
        Assert.NotNull(demand.Workings);
        gate12.Choose("demand-watch");
        Assert.Equal("Set terms", gate12.Scene.Now!.Heading);
        gate12.Choose("ransom");
        Assert.NotNull(gate12.LastTownVictory);

        // Negative control: garrison 13 skips weak-gate shortcut.
        var gate13 = OffBaracoa(garrison: 13, fort: 35);
        Assert.True(gate13.MarchOnTown(FindBaracoaWalk(gate13), "baracoa").Done);
        Assert.Equal("Take the walls", gate13.Scene!.Now!.Heading);
    }

    [Fact]
    public void Issue252_C3_BasicVsUpgradedGearKitAndOpponentPortraitWithFallback()
    {
        var c = OffOpenSea(7);
        var target = c.State.Vessels.First(v => v.Trade == Trade.Merchant && v.Nation == Nation.England);
        target.Temper = "proud";
        var bystander = c.State.Vessels.First(v => v != target && v.Trade == Trade.Warship);
        bystander.Temper = "hunter";
        PlaceNear(c, target);
        PlaceNear(c, bystander);
        var targetShip = c.World.Find(target.Ship)!;
        var bystanderShip = c.World.Find(bystander.Ship)!;
        targetShip.Fit(crew: 80);
        c.Step(new Command.CutClock(true), new Command.Engage(targetShip.Id, WithGunfire: false));
        targetShip.MoveTo(c.Player.Position + new Vec2(1, 0), c.Player.Heading, 0);
        c.Step();
        var board = Assert.IsType<Boarding>(c.Scene);
        // Move bystander even closer than the grappled ship — negative control ensuring portrait stays on actual opponent.
        bystanderShip.MoveTo(c.Player.Position + new Vec2(0.2, 0), c.Player.Heading, 0);

        var basic = c.ConfrontationSummary(board);
        Assert.False(basic.HasUpgradedKit);
        Assert.Contains("Basic sea rig", basic.KitSummary);
        Assert.Equal("captain_proud", basic.PortraitKey);
        Assert.Contains(target.Name, basic.PortraitCaption);

        c.State.Equipment[Gear.Sword] = 2;
        c.State.Equipment[Gear.Pistol] = 2;
        c.State.Equipment[Gear.Jacket] = 2;
        c.State.Equipment[Gear.Armor] = 2;
        var upgraded = c.ConfrontationSummary(board);
        Assert.True(upgraded.HasUpgradedKit);
        Assert.Contains("+10% Strike", upgraded.KitSummary);
        Assert.Contains("+14% opening Strike", upgraded.KitSummary);
        Assert.Contains("+8% switch to Strike", upgraded.KitSummary);
        Assert.Contains("50% wound ward", upgraded.KitSummary);
        Assert.Equal(basic.PortraitKey, upgraded.PortraitKey);

        // Negative control: fallback when no opponent ship/portrait is present.
        var noOpp = NationTests.Start(7).ConfrontationSummary(new Boarding(StandardGrapple, Tuning, 7));
        Assert.Null(noOpp.PortraitKey);
        Assert.Contains("No opponent portrait", noOpp.PortraitCaption);
    }

    [Fact]
    public void Issue252_C4_VictoryCaptureSurrenderAndDefeatThrownBackVsShipLost()
    {
        var sawCapture = false;
        var sawYield = false;
        var sawThrownBack = false;
        var sawShipLost = false;

        for (ulong seed = 1; seed <= 60 && !(sawCapture && sawYield && sawThrownBack && sawShipLost); seed++)
        {
            if (!sawYield)
            {
                var c = OffOpenSea(seed);
                c.State.Renown.Fear = 95;
                c.State.Renown.Word = 10;
                var v = c.State.Vessels.First(x => x.Trade == Trade.Merchant && x.Nation == Nation.England);
                v.Hunting = true;
                PlaceNear(c, v);
                var foe = c.World.Find(v.Ship)!;
                c.Player.Fit(crew: 75);
                foe.Fit(crew: 30);
                c.Step(new Command.CutClock(true), new Command.Engage(foe.Id, WithGunfire: false));
                foe.MoveTo(c.Player.Position + new Vec2(1, 0), c.Player.Heading, 0);
                c.Step();
                if (c.Scene is Boarding b)
                {
                    c.Choose("demand");
                    if (b.Result?.End == BoardingEnd.Yielded)
                    {
                        var prizes = c.State.Deeds.Prizes;
                        c.Choose("demand"); // Negative control: no double commit
                        Assert.Equal(prizes, c.State.Deeds.Prizes);
                        Assert.NotNull(c.Spoils);
                        Assert.Null(c.Loss);
                        Assert.Contains("Surrendered on demand", c.Spoils!.Outcome);
                        sawYield = true;
                    }
                }
            }

            if (!sawCapture)
            {
                var c = OffOpenSea(seed);
                c.State.Renown.Fear = 0;
                c.State.Renown.Word = 10;
                var v = c.State.Vessels.First(x => x.Trade == Trade.Merchant && x.Nation == Nation.England);
                v.Hunting = true;
                PlaceNear(c, v);
                var foe = c.World.Find(v.Ship)!;
                c.Player.Fit(crew: 75);
                foe.Fit(crew: 35);
                c.Step(new Command.CutClock(true), new Command.Engage(foe.Id, WithGunfire: false));
                foe.MoveTo(c.Player.Position + new Vec2(1, 0), c.Player.Heading, 0);
                c.Step();
                if (c.Scene is Boarding b)
                {
                    c.Choose("broadside");
                    c.Choose("most");
                    while (c.Scene == b) c.Choose("press");
                    if (b.Result?.End == BoardingEnd.Captured)
                    {
                        Assert.NotNull(c.Spoils);
                        Assert.Null(c.Loss);
                        Assert.Contains("Captured by boarding", c.Spoils!.Outcome);
                        sawCapture = true;
                    }
                }
            }

            foreach (var commit in new[] { "third", "all" })
            {
                if (commit == "third" && sawThrownBack) continue;
                if (commit == "all" && sawShipLost) continue;
                var c = OffOpenSea(seed);
                var v = c.State.Vessels.First(x => x.Trade == Trade.Warship && x.Nation == Nation.Spain);
                PlaceNear(c, v);
                var foe = c.World.Find(v.Ship)!;
                c.Player.Fit(crew: 12);
                foe.Fit(crew: 160);
                c.Step(new Command.CutClock(true), new Command.Engage(foe.Id, WithGunfire: false));
                foe.MoveTo(c.Player.Position + new Vec2(1, 0), c.Player.Heading, 0);
                c.Step();
                if (c.Scene is not Boarding b) continue;
                c.Choose("broadside");
                c.Choose(commit);
                while (c.Scene == b) c.Choose("press");
                if (commit == "third" && b.Result?.End == BoardingEnd.ThrownBack)
                {
                    Assert.True(c.AtSea);
                    Assert.Null(c.Loss);
                    Assert.Null(c.Scene);
                    Assert.True(c.State.GrappleRest > 0);
                    sawThrownBack = true;
                }
                else if (commit == "all" && b.Result?.End == BoardingEnd.ShipLost)
                {
                    Assert.Null(c.Spoils);
                    Assert.True(c.Scene is Decision || c.Loss is not null);
                    sawShipLost = true;
                }
            }
        }
        Assert.True(sawCapture && sawYield && sawThrownBack && sawShipLost);
    }

    // -------------------------------------------------------------------------
    // Issue #253 — Guarded crossing reading, evasion, and navigation
    // -------------------------------------------------------------------------

    [Fact]
    public void Issue253_C1_RouteDifficultyAndDayNightBackLaneSixHourPreview()
    {
        var hostile = OffHostileBaracoa();
        var dayQuay = hostile.PlanCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None, ShorePassage.Quay)!;
        var dayLane = hostile.PlanCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None, ShorePassage.BackLane)!;
        var nightQuay = hostile.PlanCover(ShoreCover.Merchant, ShoreWatch.Night, ShoreBribe.None, ShorePassage.Quay)!;
        var nightLane = hostile.PlanCover(ShoreCover.Merchant, ShoreWatch.Night, ShoreBribe.None, ShorePassage.BackLane)!;

        Assert.Equal(.06, dayQuay.Exposure - dayLane.Exposure, 8);
        Assert.Equal(.11, nightQuay.Exposure - nightLane.Exposure, 8);
        Assert.Equal(.25, dayLane.Delay - dayQuay.Delay, 8);
        Assert.Equal(.25, nightLane.Delay - nightQuay.Delay, 8);

        var exposures = Enum.GetValues<Difficulty>().Select(d =>
        {
            var c = OffHostileBaracoa();
            c.State.Difficulty = d;
            return c.PlanCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None)!.Exposure;
        }).ToArray();
        Assert.True(exposures[0] < exposures[1] && exposures[1] < exposures[2] && exposures[2] < exposures[3]);

        // Negative controls:
        // 1) Open harbour returns null plan and null guidance.
        var friendly = OffBaracoa(garrison: 20, fort: 0);
        Assert.Null(friendly.PlanCover(ShoreCover.Merchant, ShoreWatch.Night, ShoreBribe.None));
        Assert.Null(friendly.DescribeCover(ShoreCover.Merchant, ShoreWatch.Night, ShoreBribe.None));
        // 2) Unaffordable bribe blocks commitment without advancing clock.
        (hostile.Company.Chest, hostile.Company.Fortune) = (0, 0);
        var beforeDay = hostile.Day;
        Assert.NotNull(hostile.PlanCover(ShoreCover.Merchant, ShoreWatch.Night, ShoreBribe.Generous)!.Blocked);
        Assert.False(hostile.EnterUnderCover(ShoreCover.Merchant, ShoreWatch.Night, ShoreBribe.Generous).Done);
        Assert.Equal(beforeDay, hostile.Day);
    }

    [Fact]
    public void Issue253_C2_ConcealmentTraversalInterventionEvaluationAndGarrisonInvariant()
    {
        var baselineGarrison = OffHostileBaracoa().State.Ports["baracoa"].Garrison;
        Career? entered = null;
        Career? caught = null;
        for (ulong seed = 1; seed <= 80 && (entered is null || caught is null); seed++)
        {
            var c = OffHostileBaracoa(seed);
            var ok = c.EnterUnderCover(ShoreCover.Fisherman, ShoreWatch.Night, ShoreBribe.None, ShorePassage.BackLane).Done;
            if (ok && entered is null) entered = c;
            else if (!ok && caught is null) caught = c;
        }
        Assert.NotNull(entered);
        Assert.NotNull(caught);
        Assert.Equal(baselineGarrison, entered!.State.Ports["baracoa"].Garrison);
        Assert.Equal(baselineGarrison, caught!.State.Ports["baracoa"].Garrison);
        Assert.True(caught.EscapeChance(EscapePassage.WaitForRelief) > caught.EscapeChance(EscapePassage.Quay));

        // Negative controls: invalid ShorePassage / EscapePassage enums rejected cleanly.
        Assert.Null(OffHostileBaracoa().PlanCover(ShoreCover.Merchant, ShoreWatch.Night, ShoreBribe.None, (ShorePassage)99));
        Assert.False(caught.ResolveArrest(ArrestChoice.Run, (EscapePassage)99).Done);
    }

    [Fact]
    public void Issue253_C3_CommitmentImmediateRollArrestAndEnvoyVsOtherStandingLoss()
    {
        Career Arrested(ShoreCover guise)
        {
            for (ulong seed = 1; seed <= 80; seed++)
            {
                var c = OffHostileBaracoa(seed);
                c.State.Standing[Nation.Spain] = -50;
                if (!c.EnterUnderCover(guise, ShoreWatch.Night, ShoreBribe.None).Done && c.ArrestAshore is not null)
                    return c;
            }
            throw new InvalidOperationException($"No arrest found for {guise}.");
        }

        var envoyArrest = Arrested(ShoreCover.Envoy);
        var fishArrest = Arrested(ShoreCover.Fisherman);
        Assert.Equal(5, envoyArrest.State.Ports["baracoa"].Inspection);
        Assert.Equal(-58, envoyArrest.State.Standing[Nation.Spain], 6); // -8 standing for Envoy
        Assert.Equal(-54, fishArrest.State.Standing[Nation.Spain], 6);  // -4 standing for Fisherman
        Assert.Equal(420, envoyArrest.ArrestAshore!.Ransom);
        Assert.Equal(180, fishArrest.ArrestAshore!.Ransom);

        // Negative controls:
        // 1) Arrested captain cannot leave cover or visit any giver.
        Assert.False(envoyArrest.LeaveCover().Done);
        Assert.False(envoyArrest.CanVisitUnderCover(Giver.Governor));
        Assert.False(envoyArrest.CanVisitUnderCover(Giver.Tavern));
        // 2) Unfunded ransom keeps arrest intact.
        (envoyArrest.Company.Chest, envoyArrest.Company.Fortune) = (0, 0);
        Assert.False(envoyArrest.ResolveArrest(ArrestChoice.Ransom).Done);
        Assert.NotNull(envoyArrest.ArrestAshore);
    }

    [Fact]
    public void Issue253_C4_NightDangerNonColourIndicatorsAndExitWayfinding()
    {
        var calm = OffHostileBaracoa();
        calm.State.Difficulty = Difficulty.Landsman;
        var calmGuide = calm.DescribeCover(ShoreCover.Fisherman, ShoreWatch.Night, ShoreBribe.Generous, ShorePassage.BackLane)!;

        var risky = OffHostileBaracoa();
        risky.State.Difficulty = Difficulty.Terror;
        risky.State.Ports["baracoa"].Inspection = 20;
        var riskyGuide = risky.DescribeCover(ShoreCover.Envoy, ShoreWatch.Night, ShoreBribe.None, ShorePassage.Quay)!;

        Assert.Equal("LOW", calmGuide.RiskBand);
        Assert.True(riskyGuide.RiskBand is "HIGH" or "SEVERE");
        Assert.Contains("−11 pts at night", calmGuide.RoutePreview);
        Assert.Contains("[Exit]", calmGuide.ExitHint);
        Assert.Contains("[Exit]", riskyGuide.ExitHint);
        Assert.Contains(riskyGuide.Doors, d => d.Place == "Governor" && d.Open);
        Assert.Contains(riskyGuide.Doors, d => d.Place == "Tavern" && !d.Open);
    }

    [Fact]
    public void Issue253_C5_GovernorTavernValidVsIneligibleAccessAndSingleExitSettlement()
    {
        Career Admitted(ShoreCover guise)
        {
            for (ulong seed = 1; seed <= 80; seed++)
            {
                var c = OffHostileBaracoa(seed);
                if (c.EnterUnderCover(guise, ShoreWatch.Night, ShoreBribe.Generous, ShorePassage.BackLane).Done)
                    return c;
            }
            throw new InvalidOperationException($"No admitted crossing for {guise}.");
        }

        // Envoy reaches Governor once, refused at Tavern & Merchant.
        var envoy = Admitted(ShoreCover.Envoy);
        Assert.Equal(ShoreCover.Envoy, envoy.CoverGuise);
        Assert.True(envoy.CanVisitUnderCover(Giver.Governor));
        Assert.False(envoy.CanVisitUnderCover(Giver.Tavern));
        Assert.False(envoy.CanVisitUnderCover(Giver.Merchant));
        Assert.True(envoy.AskCoverNews().Done);
        Assert.False(envoy.AskCoverNews().Done); // Negative control: once per visit
        Assert.False(envoy.AskCoverTavernNews().Done); // Negative control: ineligible tavern
        Assert.False(envoy.BuyCoverProvisions().Done); // Negative control: ineligible merchant

        // Merchant reaches Tavern & Merchant, refused at Governor.
        var merchant = Admitted(ShoreCover.Merchant);
        Assert.True(merchant.CanVisitUnderCover(Giver.Tavern));
        Assert.True(merchant.CanVisitUnderCover(Giver.Merchant));
        Assert.False(merchant.CanVisitUnderCover(Giver.Governor));
        Assert.True(merchant.AskCoverTavernNews().Done);
        Assert.False(merchant.AskCoverTavernNews().Done);

        // Fisherman reaches Tavern & Pilot, refused at Governor & Merchant, and exits cleanly once.
        var fisherman = Admitted(ShoreCover.Fisherman);
        Assert.True(fisherman.CanVisitUnderCover(Giver.Tavern));
        Assert.True(fisherman.CanVisitContactsUnderCover);
        Assert.False(fisherman.CanVisitUnderCover(Giver.Governor));
        Assert.True(fisherman.AskCoverNews().Done);
        Assert.True(fisherman.AskCoverTavernNews().Done);

        var exit = fisherman.LeaveCover();
        Assert.True(exit.Done);
        Assert.Null(fisherman.CoverPort);
        Assert.Null(fisherman.CoverGuise);
        Assert.True(fisherman.AtSea);
        Assert.True(fisherman.CanSave);
        // Negative control: second exit rejected.
        Assert.False(fisherman.LeaveCover().Done);
    }

    // -------------------------------------------------------------------------
    // Independent Audit Regression & Edge-Case Controls (#249 - #253)
    // -------------------------------------------------------------------------

    [Fact]
    public void Issue249_C3_RepelHoldCounterAndYieldSettleDistinctCareerStates()
    {
        var sawThrownBack = false;
        var sawTookHer = false;
        var sawYield = false;

        for (ulong seed = 1; seed <= 80 && !(sawThrownBack && sawTookHer && sawYield); seed++)
        {
            foreach (var action in new[] { "hold", "counter", "yield" })
            {
                if (action == "hold" && sawThrownBack) continue;
                if (action == "counter" && sawTookHer) continue;
                if (action == "yield" && sawYield) continue;

                var c = OffOpenSea(seed);
                var vessel = c.State.Vessels.First(v => v.Trade == Trade.Warship && v.Nation == Nation.Spain);
                PlaceNear(c, vessel);
                var foe = c.World.Find(vessel.Ship)!;
                // Enemy with 0 guns, better sails, and slightly larger crew picks Goal.Board organically;
                // player hull & boatswain advantage lets Hold -> ThrownBack and Counter -> TookHer succeed cleanly.
                if (action == "yield")
                {
                    c.Player.Fit(crew: 12);
                    foe.Fit(crew: foe.Class.Crew, guns: 0);
                }
                else
                {
                    c.State.Difficulty = Difficulty.Landsman;
                    c.Player.Fit(hull: 1.0, sails: 0.5, crew: 42, guns: 12);
                    foe.Fit(hull: 0.3, sails: 1.0, crew: 50, guns: 0);
                }
                c.Step(new Command.CutClock(true), new Command.Engage(foe.Id, WithGunfire: false));
                foe.MoveTo(c.Player.Position + new Vec2(1, 0), c.Player.Heading, 0);
                c.Step();
                if (c.Scene is not Repel r) continue;

                var shipId = c.Player.Id;
                var crewBefore = c.Player.Crew;
                while (c.Scene == r) c.Choose(action);
                if (action == "hold" && r.Result?.End == RepelEnd.ThrownBack)
                {
                    Assert.True(c.AtSea);
                    Assert.Equal(shipId, c.Player.Id);
                    Assert.Null(c.Spoils);
                    Assert.Null(c.Loss);
                    Assert.True(c.State.GrappleRest > 0);
                    Assert.Equal(Math.Max(1, crewBefore - r.Result.YourLosses), c.Player.Crew, 6);
                    sawThrownBack = true;
                }
                else if (action == "counter" && r.Result?.End == RepelEnd.TookHer)
                {
                    Assert.NotNull(c.Spoils);
                    Assert.Null(c.Loss);
                    Assert.Contains("Counter-boarded and captured", c.Spoils!.Outcome);
                    sawTookHer = true;
                }
                else if (action == "yield" && r.Result?.End == RepelEnd.GaveUp)
                {
                    Assert.Equal(0, r.Result.YourLosses);
                    Assert.Null(c.Spoils);
                    Assert.True(c.Scene is Decision || c.Loss is not null);
                    sawYield = true;
                }
            }
        }
        Assert.True(sawThrownBack && sawTookHer && sawYield);
    }

    [Fact]
    public void Issue250_ArmorTierOneWoundWardPracticeTextAndCooldownPersistence()
    {
        // Armor tier 1 (~25% wound ward, never changes hit odds).
        var baseSit = new FaceOffSituation("Rival", FaceOffTemperament.Proud, true, 0);
        var plainStrike = new FaceOff(baseSit, 7).Now!.Choices.Single(c => c.Key == "strike").Chance!.Value;
        var tier1 = new FaceOff(baseSit with { ArmorTier = 1 }, 7);
        Assert.Equal(plainStrike, tier1.Now!.Choices.Single(c => c.Key == "strike").Chance!.Value, 6);
        var (losses, warded) = (0, 0);
        for (ulong seed = 1; seed <= 800; seed++)
        {
            var bout = new FaceOff(baseSit with { ArmorTier = 1 }, seed);
            bout.Choose("strike");
            if (bout.Lost == 1) { losses++; if (!bout.Wounded) warded++; }
        }
        Assert.True(losses > 100);
        Assert.InRange(warded / (double)losses, 0.17, 0.33);

        // Negative control: practice bout with armor must NOT advertise armor wound-warding alongside "No real injury".
        var practice = new FaceOff(baseSit with { Practice = true, ArmorTier = 2 }, 7);
        var strikeDetail = practice.Now!.Choices.Single(c => c.Key == "strike").Detail;
        Assert.Contains("No real injury", strikeDetail);
        Assert.DoesNotContain("prevent a wound", strikeDetail);

        // 7-day unconditional release cooldown persists across save/reload.
        Career? released = null;
        string? rivalId = null;
        for (ulong seed = 1; seed <= 30 && released is null; seed++)
        {
            var c = NationTests.Start(seed);
            var r = c.State.Rivals[0];
            var v = c.RivalShip(r)!;
            c.LeavePort();
            TrafficTests.Lay(c, v, new Vec2(-900, 0), new Vec2(120, 0), "tortuga");
            var s = c.World.Find(v.Ship)!;
            s.Fit(crew: s.Class.MinCrew);
            c.Take(s);
            var scene = Assert.IsType<FaceOff>(c.Scene);
            while (scene.Won < 2 && scene.Lost < 2)
                c.Choose((scene.Won + scene.Lost) % 2 == 0 ? "bargain" : "bluff");
            if (scene.Won == 2)
            {
                c.Choose("release");
                (released, rivalId) = (c, r.Id);
            }
        }
        Assert.NotNull(released);
        var expectedUntil = released!.State.Rivals.Single(r => r.Id == rivalId).Encounters.CanFaceAfter;
        var reloaded = Career.Load(GameData.Rules, released.Save(), "release cooldown");
        var reloadedRival = reloaded.State.Rivals.Single(r => r.Id == rivalId);
        Assert.Equal(expectedUntil, reloadedRival.Encounters.CanFaceAfter, 6);
    }

    [Fact]
    public void Issue251_TooEarlyNeverConvertsToSpecialCounterAndReactiveIdleAllowsHits()
    {
        // Regression: progress <= 1/6 (Too Early) must produce TooEarlyHit even on AbleSeaman/SeaDog/Terror,
        // NEVER RopeCounter or DodgeCounter!
        foreach (var diff in new[] { Difficulty.AbleSeaman, Difficulty.SeaDog, Difficulty.Terror })
        {
            foreach (var (attack, counter) in new[] { (BladeMove.HighChop, BladeMove.Duck), (BladeMove.LowSlash, BladeMove.Jump), (BladeMove.Thrust, BladeMove.Parry) })
            {
                foreach (var tooEarly in new[] { 0.05, 0.10, BladeDrill.CounterWindowOpen })
                {
                    var d = new BladeDrill(7, diff);
                    d.StageOpponent(attack, tooEarly);
                    var beat = d.Act(counter);
                    Assert.Equal(BladeOutcomeKind.TooEarlyHit, beat.Kind);
                    Assert.True(beat.PositionDelta < 0);
                }
            }
        }

        // Positive control: inside (1/6, 1/3) STILL converts to RopeCounter / DodgeCounter above Landsman.
        var rope = new BladeDrill(7, Difficulty.AbleSeaman);
        rope.StageOpponent(BladeMove.LowSlash, 0.25);
        Assert.Equal(BladeOutcomeKind.RopeCounter, rope.Act(BladeMove.Jump).Kind);

        var dodge = new BladeDrill(7, Difficulty.Terror);
        dodge.StageOpponent(BladeMove.HighChop, 0.25);
        Assert.Equal(BladeOutcomeKind.DodgeCounter, dodge.Act(BladeMove.Duck).Kind);

        // Regression: attacking an Idle reactive opponent must allow clean hits AND AI counters scaled by difficulty
        // (not 100% impossible misses!).
        int CountHits(Difficulty diff)
        {
            var hits = 0;
            for (ulong s = 1; s <= 120; s++)
            {
                var d = new BladeDrill(seed: s, difficulty: diff, venue: BladeVenue.Deck, reactiveOpponent: true);
                d.SetProp(d.Slot, DeckProp.None);
                var beat = d.Act(BladeMove.HighChop);
                if (beat.Kind == BladeOutcomeKind.Hit) hits++;
            }
            return hits;
        }

        var easyHits = CountHits(Difficulty.Landsman);
        var hardHits = CountHits(Difficulty.Terror);
        Assert.True(easyHits > hardHits, $"Expected Landsman ({easyHits}) to land more hits vs Idle reactive AI than Terror ({hardHits}).");
        Assert.InRange(easyHits, 70, 115);
        Assert.InRange(hardHits, 15, 65);

        // Regression: TickReactive timeout applies height-consistent position penalty (-10 Chop/Slash, -5 Thrust) and readable MoveName.
        var chopTimeout = new BladeDrill(7, Difficulty.AbleSeaman, BladeVenue.Deck, reactiveOpponent: true);
        chopTimeout.StageOpponent(BladeMove.HighChop, 0.90);
        chopTimeout.TickReactive(0.5);
        Assert.Equal(BladeOutcomeKind.TooLateHit, chopTimeout.LastBeat!.Kind);
        Assert.Equal(-10, chopTimeout.LastBeat.PositionDelta);
        Assert.Contains("High Chop", chopTimeout.LastBeat.Summary);

        var thrustTimeout = new BladeDrill(7, Difficulty.AbleSeaman, BladeVenue.Deck, reactiveOpponent: true);
        thrustTimeout.StageOpponent(BladeMove.Thrust, 0.90);
        thrustTimeout.TickReactive(0.5);
        Assert.Equal(BladeOutcomeKind.TooLateHit, thrustTimeout.LastBeat!.Kind);
        Assert.Equal(-5, thrustTimeout.LastBeat.PositionDelta);
        Assert.Contains("Thrust", thrustTimeout.LastBeat.Summary);
    }

    [Fact]
    public void Issue252_PracticePortraitConsistencyAndAllDisputeAndWatchBranches()
    {
        // Regression: Governor's fencing practice bout portrait matches caption (no "No opponent portrait" contradiction).
        var fencing = NationTests.Start(7);
        fencing.State.Difficulty = Difficulty.Landsman;
        fencing.State.Wound = 10;
        Assert.True(NationTests.Call(fencing, "portRoyal").Done);
        Assert.True(fencing.CanPracticeFencing);
        Assert.True(fencing.BeginFencingPractice().Done);
        var brief = fencing.ConfrontationSummary(fencing.Scene!);
        Assert.Equal("captain_cautious", brief.PortraitKey);
        Assert.Contains("Fencing master", brief.PortraitCaption);
        Assert.DoesNotContain("No opponent portrait", brief.PortraitCaption);

        // All three courtship dispute resolutions (face, negotiate with purse check, leave) + save/reload persistence.
        Career DisputeFixture(double purse)
        {
            var c = NationTests.Start(7);
            var p = c.Rules.Data.Partners.First();
            Assert.True(NationTests.Call(c, p.Port).Done);
            c.Pass(10);
            (c.Company.Chest, c.Company.Fortune) = (purse, 0);
            c.State.Partners.Add(new Partner
            {
                Id = p.Id, Relationship = Relationship.Courtship, Memory = p.Preference,
                Favour = true, Gift = true, LetterPort = p.Correspondent, LetterDue = 1, LetterRead = true, CrisisStarts = 8,
            });
            return c;
        }

        var face = DisputeFixture(0);
        var faceContact = face.Rules.Data.Partners.First();
        var heatBefore = face.State.Ports[faceContact.Port].Heat;
        var wordBefore = face.State.Renown.Word;
        Assert.True(face.ChoosePartner(faceContact, "dispute-face").Done);
        Assert.Equal(heatBefore + 8, face.State.Ports[faceContact.Port].Heat, 6);
        Assert.True(face.State.Renown.Word > wordBefore);
        var reloadedFace = Career.Load(GameData.Rules, face.Save(), "dispute persisted");
        Assert.True(reloadedFace.PartnerRecord(faceContact)!.DisputeHeard);

        // Negative control: negotiate blocked below 90 pesos.
        var broke = DisputeFixture(89);
        var brokeContact = broke.Rules.Data.Partners.First();
        Assert.NotNull(broke.PartnerChoices(brokeContact).Single(x => x.Key == "dispute-negotiate").Closed);
        Assert.False(broke.ChoosePartner(brokeContact, "dispute-negotiate").Done);
        Assert.True(broke.ChoosePartner(brokeContact, "dispute-leave").Done);
        Assert.Equal(89, broke.Purse, 6);

        // Tavern watch: papers with/without rank, testimony at 54.9 (fail +2 heat) vs 55.0 (succeed), and leave.
        Career WatchFixture(double word, bool withRank)
        {
            var c = NationTests.Start(7);
            Assert.True(NationTests.Call(c, "baracoa").Done);
            c.State.Ports["baracoa"].Men = 40;
            c.State.Ports["baracoa"].Heat = 6;
            c.State.Renown.Word = word;
            if (withRank) c.With(Nation.Spain).Rank = 1;
            return c;
        }

        var fracFail = WatchFixture(54.9, withRank: false);
        Assert.False(fracFail.SettleTavernGuard("testimony").Done);
        Assert.Equal(8, fracFail.State.Ports["baracoa"].Heat, 6);

        var exactPass = WatchFixture(55.0, withRank: false);
        var willingBefore = exactPass.Willing;
        Assert.True(exactPass.SettleTavernGuard("testimony").Done);
        Assert.Equal(6, exactPass.State.Ports["baracoa"].Heat, 6);
        Assert.True(exactPass.Willing > willingBefore);

        var papersFail = WatchFixture(50, withRank: false);
        Assert.False(papersFail.SettleTavernGuard("papers").Done);
        Assert.Equal(8, papersFail.State.Ports["baracoa"].Heat, 6);

        var papersPass = WatchFixture(50, withRank: true);
        Assert.True(papersPass.SettleTavernGuard("papers").Done);
        Assert.Equal(6, papersPass.State.Ports["baracoa"].Heat, 6);

        var leaveWatch = WatchFixture(50, withRank: false);
        Assert.True(leaveWatch.SettleTavernGuard("leave").Done);
        Assert.Equal(6, leaveWatch.State.Ports["baracoa"].Heat, 6);
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    private static Career OffOpenSea(ulong seed)
    {
        var c = new Career(GameData.Rules, seed);
        if (c.State.InPort is not null) Assert.True(c.LeavePort().Done);
        c.State.Peace = double.MaxValue;
        return c;
    }

    private static void PlaceNear(Career career, Vessel vessel)
    {
        var at = new Vec2(-10472, -360);
        career.Player.MoveTo(at, 0, 0);
        TrafficTests.Lay(career, vessel, at, new Vec2(120, 0), "nevis");
    }

    private static Career OffBaracoa(int garrison, int fort, ulong seed = 7)
    {
        var c = NationTests.Start(seed);
        Assert.True(c.LeavePort().Done);
        var harbour = c.Rules.Chart.Map.Harbours["baracoa"];
        c.Player.MoveTo(harbour.Anchorage(), harbour.Seaward, 0);
        c.State.Ports["baracoa"].Garrison = garrison;
        c.State.Ports["baracoa"].Fort = fort;
        return c;
    }

    private static Career OffHostileBaracoa(ulong seed = 7)
    {
        var c = NationTests.Start(seed);
        c.State.Standing[Nation.Spain] = -100;
        Assert.False(NationTests.Call(c, "baracoa").Done);
        return c;
    }

    private static ShoreWalk FindBaracoaWalk(Career c) =>
        Enumerable.Range(-4, 9).Select(i => c.SendScouts(i * 13))
            .First(w => w is not null && c.ShoreTownTarget(w) == "baracoa")!;
}
