using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class ActionAudit242To248Tests
{
    private const string Target = "baracoa";

    private static Career AtTown(int garrison = 30, int fort = 0, ulong seed = 7, bool hostile = false, Difficulty difficulty = Difficulty.AbleSeaman)
    {
        var career = new Career(GameData.Rules, seed, difficulty: difficulty);
        career.State.Peace = double.MaxValue;
        Assert.True(career.LeavePort().Done);
        var harbour = GameData.Chart.Map.Harbours[Target];
        career.Player.MoveTo(harbour.Anchorage(), harbour.Seaward, 0);
        var town = career.State.Ports[Target];
        town.Garrison = garrison;
        town.Fort = fort;
        if (hostile) career.State.Standing[Nation.Spain] = -100;
        return career;
    }

    private static ShoreWalk GateWalk(Career career) =>
        Enumerable.Range(-4, 9).Select(i => career.SendScouts(i * 13))
            .FirstOrDefault(walk => walk is not null && career.ShoreTownTarget(walk) == Target)
        ?? throw new InvalidOperationException("Baracoa fixture cannot reach the landward gate.");

    private static SceneStep OpenAndLand(Career career, bool highWalls = false, bool highTreasury = false)
    {
        Assert.True(career.BeginAssault(Target).Done);
        var walls = career.Scene!.Now!.Choices.Where(c => c.Key.StartsWith("walls-", StringComparison.Ordinal)).ToArray();
        career.Choose(highWalls ? walls[^1].Key : walls[0].Key);
        var treasury = career.Scene!.Now!.Choices.Where(c => c.Key.StartsWith("treasury-", StringComparison.Ordinal)).ToArray();
        career.Choose(highTreasury ? treasury[^1].Key : treasury[0].Key);
        career.Choose("land");
        return career.Scene!.Now!;
    }

    // ── #242: Show what a landing will cost before the captain commits ──

    [Fact]
    public void Issue242_1_HostileApproach_LandingFloor_PrizeHands_And_FriendlyGate()
    {
        var hostile = AtTown(garrison: 100, fort: 40, hostile: true);
        Assert.Equal(Target, hostile.ClosedHarbour);
        var brief = hostile.AssaultAt(Target)!;
        Assert.Equal(100, brief.Garrison);
        Assert.Equal(40, brief.Fort);
        Assert.True(brief.LandableCrew >= Career.MinimumLandingHands);
        Assert.NotNull(hostile.PlanCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None));
        Assert.NotNull(hostile.PlanCover(ShoreCover.Fisherman, ShoreWatch.Night, ShoreBribe.None));
        Assert.NotNull(hostile.PlanCover(ShoreCover.Envoy, ShoreWatch.Daylight, ShoreBribe.None));

        // Fixed 18-spare-hand floor applies equally to a 12-defender hamlet and a 100-defender garrison.
        foreach (var garrison in new[] { 12, 100 })
        {
            var c = AtTown(garrison: garrison, fort: 0);
            c.Player.Fit(crew: c.Flagship.MinCrew + 17);
            var blocked = c.BeginAssault(Target);
            Assert.False(blocked.Done);
            Assert.Contains("18 hands", blocked.Text);
            Assert.Null(c.Scene);

            c.Player.Fit(crew: c.Flagship.MinCrew + 18);
            Assert.True(c.BeginAssault(Target).Done);
            Assert.NotNull(c.Scene);
            c.Choose("leave");
        }

        // Prize contribution: 0 below MinCrew, 0 at MinCrew, positive above MinCrew, 0 when Withdraw or outside HelpRange.
        var fleet = AtTown(garrison: 100, fort: 0);
        var baseHands = fleet.AssaultAt(Target)!.LandableCrew;
        var prizeShip = fleet.World.AddShip(fleet.Flagship, fleet.Player.Position + new Vec2(35, 0), 0, fleet.Player.Kind);
        var prize = new Prize
        {
            Name = "Audited Prize", Kind = prizeShip.Kind, Hull = 1, Sails = 1, Guns = prizeShip.Guns,
            Ship = prizeShip.Id, Crew = prizeShip.Crew,
        };
        fleet.State.Prizes.Add(prize);
        prizeShip.Fit(crew: fleet.Flagship.MinCrew - 2);
        Assert.Equal(baseHands, fleet.AssaultAt(Target)!.LandableCrew);

        prizeShip.Fit(crew: fleet.Flagship.MinCrew);
        Assert.Equal(baseHands, fleet.AssaultAt(Target)!.LandableCrew);

        prizeShip.Fit(crew: fleet.Flagship.MinCrew + 9);
        Assert.Equal(baseHands + 9, fleet.AssaultAt(Target)!.LandableCrew);

        prize.Order = FleetOrder.Withdraw;
        Assert.Equal(baseHands, fleet.AssaultAt(Target)!.LandableCrew);

        prize.Order = FleetOrder.Attack;
        prizeShip.MoveTo(fleet.Player.Position + new Vec2(fleet.Rules.Data.Meeting.HelpRange + 5, 0), 0, 0);
        Assert.Equal(baseHands, fleet.AssaultAt(Target)!.LandableCrew);

        // Hostile silent-fort approach reflects exact 17-blocked vs 18-open EntryBlocked state.
        var hostileSilent = AtTown(garrison: 100, fort: 0, hostile: true);
        hostileSilent.Player.Fit(crew: hostileSilent.Flagship.MinCrew + 17);
        Assert.NotNull(hostileSilent.AssaultAt(Target)!.EntryBlocked);
        hostileSilent.Player.Fit(crew: hostileSilent.Flagship.MinCrew + 18);
        Assert.Null(hostileSilent.AssaultAt(Target)!.EntryBlocked);

        // Friendly land approach reaches the gate but does NOT open peaceful town services.
        var friendly = AtTown(garrison: 12, fort: 0, hostile: false);
        Assert.Null(friendly.Refusal(Target));
        var walk = GateWalk(friendly);
        Assert.Equal(Target, friendly.ShoreTownTarget(walk));
        Assert.True(friendly.MarchOnTown(walk, Target).Done);
        Assert.Null(friendly.State.InPort);
        Assert.Equal("The keeper at the gate", friendly.Scene!.Now!.Heading);
        friendly.Choose("leave");
    }

    [Fact]
    public void Issue242_2_LandwardShortcutBoundary_SeaBombardment_And_OverlandTradeoff()
    {
        // 12 defenders triggers the landward shortcut with disclosed split, odds and +18% live-fort resistance.
        var twelve = AtTown(garrison: 12, fort: 35);
        var walk12 = GateWalk(twelve);
        var day12 = twelve.Day;
        Assert.True(twelve.MarchOnTown(walk12, Target).Done);
        Assert.Equal(6.0, (twelve.Day - day12 - walk12.TimeAshore) * 24, 6);
        Assert.Equal("The keeper at the gate", twelve.Scene!.Now!.Heading);
        Assert.Contains("+18%", twelve.Scene.Now.Story);
        var demand = Assert.Single(twelve.Scene.Now.Choices, c => c.Key == "demand-watch");
        Assert.NotNull(demand.Chance);
        Assert.Contains("+18%", demand.Workings!);
        Assert.Null(twelve.Bombarding);
        Assert.Equal(35, twelve.State.Ports[Target].Fort);
        twelve.Choose("leave");

        // Negative control: 13 defenders skips the shortcut and requires standard wall allocation.
        var thirteen = AtTown(garrison: 13, fort: 35);
        var walk13 = GateWalk(thirteen);
        var day13 = thirteen.Day;
        Assert.True(thirteen.MarchOnTown(walk13, Target).Done);
        Assert.Equal(6.0, (thirteen.Day - day13 - walk13.TimeAshore) * 24, 6);
        Assert.Equal("Take the walls", thirteen.Scene!.Now!.Heading);
        Assert.Contains("+18%", thirteen.Scene.Now.Story);
        var liveOdds = thirteen.Scene.Now.Choices.First().Chance!.Value;

        var silent = AtTown(garrison: 13, fort: 0);
        Assert.True(silent.MarchOnTown(GateWalk(silent), Target).Done);
        var silentOdds = silent.Scene!.Now!.Choices.First().Chance!.Value;
        Assert.True(liveOdds < silentOdds);

        // Large garrison (100 defenders) overland against live fort: +6h, +18% resistance (118 effective defenders), fort stays live.
        var bigLive = AtTown(garrison: 100, fort: 40);
        var bigSilent = AtTown(garrison: 100, fort: 0);
        var walkBig = GateWalk(bigLive);
        var dayBig = bigLive.Day;
        Assert.True(bigLive.MarchOnTown(walkBig, Target).Done);
        Assert.Equal(6.0, (bigLive.Day - dayBig - walkBig.TimeAshore) * 24, 6);
        Assert.Equal("Take the walls", bigLive.Scene!.Now!.Heading);
        Assert.Contains("against 118 effective defenders", bigLive.Scene.Now.Choices.First().Workings!);
        Assert.Null(bigLive.Bombarding);
        Assert.Equal(40, bigLive.State.Ports[Target].Fort);
        Assert.True(bigSilent.MarchOnTown(GateWalk(bigSilent), Target).Done);
        Assert.Contains("against 100 effective defenders", bigSilent.Scene!.Now!.Choices.First().Workings!);
        Assert.True(bigLive.Scene.Now.Choices.First().Chance < bigSilent.Scene.Now.Choices.First().Chance);
        bigLive.Choose("leave");
        bigSilent.Choose("leave");

        // Sea approach against live fort invokes bombardment with visible battery arc and disengage.
        var sea = AtTown(garrison: 100, fort: 40);
        var battery = sea.BatteryAt(Target);
        Assert.True(battery.HalfArc > 0 && battery.Range > 0);
        var insideArc = battery.Position + Vec2.FromBearing(battery.Heading, battery.Range * 0.5);
        var behindBattery = battery.Position + Vec2.FromBearing(battery.Heading + 180, battery.Range * 0.5);
        Assert.True(battery.Covers(insideArc));
        Assert.False(battery.Covers(behindBattery));
        Assert.True(sea.BeginAssault(Target).Done);
        Assert.Equal(Target, sea.Bombarding);
        Assert.NotNull(sea.World.Engagement);
        Assert.Null(sea.Scene);

        // Disengaging clears bombardment while preserving inflicted fort damage across save/reload.
        sea.BatteryShip!.Fit(hull: 0.5);
        sea.Player.MoveTo(battery.Position + Vec2.FromBearing(battery.Heading, 1200), battery.Heading, 0);
        for (var i = 0; i < 15 * World.TicksPerSecond && sea.World.Engagement is not null; i++) sea.Step();
        Assert.Null(sea.Bombarding);
        var damagedFort = sea.State.Ports[Target].Fort;
        Assert.InRange(damagedFort, 1, 39);
        var reloadedSea = Career.Load(GameData.Rules, sea.Save(), "Partial bombardment");
        Assert.Equal(damagedFort, reloadedSea.State.Ports[Target].Fort);
    }

    [Fact]
    public void Issue242_3_PlansQuoteClamps_SixteenPercentWallBonus_And_ReversibleAllocations()
    {
        var career = AtTown(garrison: 60, fort: 36);
        var town = career.State.Ports[Target];
        Assert.Equal(324, career.AssaultAt(Target)!.PlansPrice);

        town.Fort = 0;
        town.Garrison = 0;
        Assert.Equal(150, career.AssaultAt(Target)!.PlansPrice);

        town.Fort = 100;
        town.Garrison = 1500;
        Assert.Equal(1200, career.AssaultAt(Target)!.PlansPrice);

        // Negative control: insufficient purse cannot buy plans and leaves funds unchanged.
        town.Fort = 36;
        town.Garrison = 60;
        career.Company.Chest = 323;
        career.Company.Fortune = 0;
        Assert.False(career.BuyAssaultPlans(Target).Done);
        Assert.Equal(323, career.Purse);

        // Buying plans charges exact quote once and increases wall strength by +16%.
        career.Company.Chest = 1000;
        var unplanned = AtTown(garrison: 50, fort: 0);
        Assert.True(unplanned.BeginAssault(Target).Done);
        var baseChoice = unplanned.Scene!.Now!.Choices.First();
        var baseOdds = baseChoice.Chance!.Value;
        unplanned.Choose("leave");

        Assert.True(unplanned.BuyAssaultPlans(Target).Done);
        Assert.False(unplanned.BuyAssaultPlans(Target).Done);
        var restoredPlans = Career.Load(GameData.Rules, unplanned.Save(), "Bought plans");
        Assert.True(restoredPlans.AssaultAt(Target)!.Plans);
        Assert.False(restoredPlans.BuyAssaultPlans(Target).Done);
        Assert.True(restoredPlans.BeginAssault(Target).Done);
        var plannedChoice = restoredPlans.Scene!.Now!.Choices.First();
        Assert.True(plannedChoice.Chance!.Value > baseOdds);
        Assert.Contains("+16% wall strength", plannedChoice.Workings!);
        // Verify exact +16% wall-strength ratio in displayed effective attackers.
        static double EffectiveAttackers(string workings) =>
            double.Parse(workings.Split(' ')[0], System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(EffectiveAttackers(plannedChoice.Workings!) / EffectiveAttackers(baseChoice.Workings!), 1.12, 1.20);
        restoredPlans.Choose("leave");

        // Preview all 40/60/80% wall & 25/50/75% treasury shares + rounded remainder, then back out intact.
        var oddHands = AtTown(garrison: 100, fort: 0);
        oddHands.Player.Fit(crew: oddHands.Flagship.MinCrew + 18);
        Assert.True(oddHands.BeginAssault(Target).Done);
        Assert.Equal(new[] { "walls-7", "walls-11", "walls-14" },
            oddHands.Scene!.Now!.Choices.Where(c => c.Key.StartsWith("walls-", StringComparison.Ordinal)).Select(c => c.Key).ToArray());
        oddHands.Choose("walls-7"); // 11 remaining -> round(2.75)=3, round(5.5)=6, round(8.25)=8; retreats 8, 5, 3
        Assert.Equal(new[] { "treasury-3", "treasury-6", "treasury-8" },
            oddHands.Scene!.Now!.Choices.Where(c => c.Key.StartsWith("treasury-", StringComparison.Ordinal)).Select(c => c.Key).ToArray());
        oddHands.Choose("treasury-6");
        Assert.Contains("5 guarding the retreat", oddHands.Scene!.Now!.Story);
        oddHands.Choose("leave");
        var preview = AtTown(garrison: 100, fort: 0);
        var purseBefore = preview.Purse;
        var crewBefore = preview.Player.Crew;
        var dayBefore = preview.Day;
        var standingBefore = preview.State.Standing[Nation.Spain];
        Assert.True(preview.BeginAssault(Target).Done);
        var wallKeys = preview.Scene!.Now!.Choices.Where(c => c.Key.StartsWith("walls-", StringComparison.Ordinal)).Select(c => c.Key).ToArray();
        Assert.Equal(new[] { "walls-13", "walls-19", "walls-26" }, wallKeys);
        preview.Choose("walls-13");
        var treasuryKeys = preview.Scene!.Now!.Choices.Where(c => c.Key.StartsWith("treasury-", StringComparison.Ordinal)).Select(c => c.Key).ToArray();
        Assert.Equal(new[] { "treasury-5", "treasury-10", "treasury-14" }, treasuryKeys);
        preview.Choose("treasury-10");
        Assert.Contains("9 guarding the retreat", preview.Scene!.Now!.Story);

        preview.Choose("back-treasury");
        Assert.Equal("Secure the treasury and the boats", preview.Scene!.Now!.Heading);
        preview.Choose("back-walls");
        Assert.Equal("Take the walls", preview.Scene!.Now!.Heading);
        preview.Choose("leave");

        Assert.Null(preview.Scene);
        Assert.Equal(purseBefore, preview.Purse);
        Assert.Equal(crewBefore, preview.Player.Crew);
        Assert.Equal(dayBefore, preview.Day);
        Assert.Equal(standingBefore, preview.State.Standing[Nation.Spain]);
        Assert.Equal(0, preview.State.Ports[Target].AssaultUntil);
    }

    // ── #243: Make assault reactions and defeat consequences predictable ──

    [Fact]
    public void Issue243_1_ReliefColumnAndBarricade_PairedResponses_MatchPreviews()
    {
        ulong reliefSeed = 0, barricadeSeed = 0;
        for (ulong s = 1; s <= 50 && (reliefSeed == 0 || barricadeSeed == 0); s++)
        {
            var probe = AtTown(garrison: 60, fort: 0, seed: s);
            var step = OpenAndLand(probe);
            if (reliefSeed == 0 && step.Heading == "A relief column") reliefSeed = s;
            if (barricadeSeed == 0 && step.Heading == "The street is blocked") barricadeSeed = s;
        }
        Assert.True(reliefSeed > 0 && barricadeSeed > 0);

        // Relief column: cover lowers wall strength (odds) and expected casualties vs hold.
        var holdRun = AtTown(garrison: 60, fort: 0, seed: reliefSeed);
        var coverRun = AtTown(garrison: 60, fort: 0, seed: reliefSeed);
        var reliefStep = OpenAndLand(holdRun);
        OpenAndLand(coverRun);
        var holdChoice = Assert.Single(reliefStep.Choices, c => c.Key == "hold");
        var coverChoice = Assert.Single(reliefStep.Choices, c => c.Key == "cover");
        Assert.True(coverChoice.Chance < holdChoice.Chance);
        Assert.Contains("Expected losses:", holdChoice.Detail);
        Assert.Contains("Expected losses:", coverChoice.Detail);

        // Compare actual casualties when both win (large crew) on matched relief event — must actually execute (no silent skip).
        Career? holdWin = null, coverWin = null;
        SceneStep? matchedReliefStep = null;
        for (ulong s = 1; s <= 60; s++)
        {
            var h = AtTown(garrison: 45, fort: 0, seed: s);
            var cv = AtTown(garrison: 45, fort: 0, seed: s);
            h.Player.Fit(crew: 120);
            cv.Player.Fit(crew: 120);
            var step = OpenAndLand(h, highWalls: true);
            if (step.Heading != "A relief column") continue;
            OpenAndLand(cv, highWalls: true);
            h.Choose("hold");
            cv.Choose("cover");
            if (h.Scene!.Now!.Heading == "Set terms" && cv.Scene!.Now!.Heading == "Set terms")
            {
                (holdWin, coverWin, matchedReliefStep) = (h, cv, step);
                break;
            }
        }
        Assert.NotNull(matchedReliefStep);
        var matchedHold = Assert.Single(matchedReliefStep!.Choices, c => c.Key == "hold");
        var matchedCover = Assert.Single(matchedReliefStep.Choices, c => c.Key == "cover");
        holdWin!.Choose("ransom");
        coverWin!.Choose("ransom");
        Assert.True(coverWin.LastTownVictory!.Casualties < holdWin.LastTownVictory!.Casualties);
        Assert.Contains($"Expected losses: {holdWin.LastTownVictory.Casualties} on victory", matchedHold.Detail);
        Assert.Contains($"Expected losses: {coverWin.LastTownVictory.Casualties} on victory", matchedCover.Detail);

        // Barricade: detour (flank) lowers losses and recovery vs rush from the exact same state.
        Career? rushWin = null, detourWin = null;
        SceneStep? barricadeStep = null;
        for (ulong s = 1; s <= 60; s++)
        {
            var r = AtTown(garrison: 35, fort: 0, seed: s);
            var d = AtTown(garrison: 35, fort: 0, seed: s);
            r.Player.Fit(crew: 140);
            d.Player.Fit(crew: 140);
            var step = OpenAndLand(r, highWalls: true, highTreasury: false);
            if (step.Heading != "The street is blocked") continue;
            OpenAndLand(d, highWalls: true, highTreasury: false);
            r.Choose("rush");
            d.Choose("flank");
            if (r.Scene!.Now!.Heading == "Set terms" && d.Scene!.Now!.Heading == "Set terms")
            {
                (rushWin, detourWin, barricadeStep) = (r, d, step);
                break;
            }
        }
        Assert.NotNull(barricadeStep);
        var rushChoice = Assert.Single(barricadeStep!.Choices, c => c.Key == "rush");
        var detourChoice = Assert.Single(barricadeStep.Choices, c => c.Key == "flank");
        Assert.True(detourChoice.Chance < rushChoice.Chance);
        Assert.Contains("Treasury recovery", rushChoice.Detail);
        Assert.Contains("Treasury recovery", detourChoice.Detail);

        var rushChest = rushWin!.Company.Chest;
        var detourChest = detourWin!.Company.Chest;
        rushWin.Choose("plunder");
        detourWin.Choose("plunder");
        Assert.True(detourWin.LastTownVictory!.Casualties < rushWin.LastTownVictory!.Casualties);
        Assert.True(detourWin.Company.Chest - detourChest < rushWin.Company.Chest - rushChest);
    }

    [Fact]
    public void Issue243_2_ZeroDefenderSurrender_AcceptVsPress_ShowsLossesAndRecovery()
    {
        // Zero defenders always reaches surrender terms across distinct seeds (negative control against Relief/Barricade).
        for (ulong s = 1; s <= 10; s++)
        {
            var probe = AtTown(garrison: 0, fort: 0, seed: s);
            var step = OpenAndLand(probe);
            Assert.Equal("A white cloth at the gate", step.Heading);
        }

        // With 18 spare hands (walls 14 = 80%, treasury 1 = 25% of 4), recovery is below the 100% cap so accept vs press clearly diverge.
        var acceptRun = AtTown(garrison: 0, fort: 0, seed: 7);
        var pressRun = AtTown(garrison: 0, fort: 0, seed: 7);
        foreach (var c in new[] { acceptRun, pressRun }) c.Player.Fit(crew: c.Flagship.MinCrew + 18);
        var stepAccept = OpenAndLand(acceptRun, highWalls: true, highTreasury: false);
        OpenAndLand(pressRun, highWalls: true, highTreasury: false);
        var acceptChoice = Assert.Single(stepAccept.Choices, c => c.Key == "accept");
        var pressChoice = Assert.Single(stepAccept.Choices, c => c.Key == "press");
        Assert.Contains("Expected losses: 0", acceptChoice.Detail);
        Assert.Contains("Expected losses: 0", pressChoice.Detail);
        Assert.Contains("Treasury recovery", acceptChoice.Detail);
        Assert.Contains("Treasury recovery", pressChoice.Detail);
        Assert.NotEqual(acceptChoice.Detail, pressChoice.Detail);

        var chestBefore = acceptRun.Company.Chest;
        acceptRun.Choose("accept");
        pressRun.Choose("press");
        acceptRun.Choose("plunder");
        pressRun.Choose("plunder");
        Assert.Equal(0, acceptRun.LastTownVictory!.Casualties);
        Assert.Equal(0, pressRun.LastTownVictory!.Casualties);
        Assert.True(pressRun.Company.Chest - chestBefore > acceptRun.Company.Chest - chestBefore);
    }

    [Fact]
    public void Issue243_3_DefenderLosses_WallAllocations_CappingAndSmallGarrisonShortcut()
    {
        // Two wins with 40% vs 80% wall allocation against same original garrison follow round(walls * 0.24 / max(0.5, prot)).
        var lowWalls = AtTown(garrison: 30, fort: 0, seed: 7);
        var highWalls = AtTown(garrison: 30, fort: 0, seed: 7);
        lowWalls.Player.Fit(crew: 100);
        highWalls.Player.Fit(crew: 100);
        var stepLow = OpenAndLand(lowWalls, highWalls: false);
        OpenAndLand(highWalls, highWalls: true);
        var reaction = stepLow.Choices.Where(c => c.Chance.HasValue).MaxBy(c => c.Chance)!.Key;
        var prot = reaction switch { "hold" => 1.18, "cover" => 0.54, "rush" => 1.28, "flank" => 0.72, "accept" => 0.49, _ => 0.97 };
        var expectedLowLosses = Math.Min(30, (int)Math.Round(37 * 0.24 / Math.Max(0.5, prot)));
        var expectedHighLosses = Math.Min(30, (int)Math.Round(74 * 0.24 / Math.Max(0.5, prot)));
        lowWalls.Choose(reaction);
        highWalls.Choose(reaction);
        Assert.Equal("Set terms", lowWalls.Scene!.Now!.Heading);
        Assert.Equal("Set terms", highWalls.Scene!.Now!.Heading);
        lowWalls.Choose("ransom");
        highWalls.Choose("ransom");
        Assert.Equal(expectedLowLosses, lowWalls.LastTownVictory!.GarrisonLosses);
        Assert.Equal(expectedHighLosses, highWalls.LastTownVictory!.GarrisonLosses);
        Assert.True(highWalls.LastTownVictory.GarrisonLosses > lowWalls.LastTownVictory.GarrisonLosses);
        Assert.Equal(30 - highWalls.LastTownVictory.GarrisonLosses, highWalls.State.Ports[Target].Garrison);
        Assert.Equal(highWalls.State.Ports[Target].Garrison, highWalls.LastTownVictory.RemainingGarrison);
        var reloadedHigh = Career.Load(GameData.Rules, highWalls.Save(), "Garrison after win");
        Assert.Equal(highWalls.LastTownVictory.RemainingGarrison, reloadedHigh.AssaultAt(Target)!.Garrison);

        // Floor-at-zero cap control: tiny garrison (3) never goes negative.
        var tiny = AtTown(garrison: 3, fort: 0, seed: 7);
        OpenAndLand(tiny, highWalls: true);
        tiny.Choose(tiny.Scene!.Now!.Choices.Where(c => c.Chance.HasValue).MaxBy(c => c.Chance)!.Key);
        tiny.Choose("ransom");
        Assert.Equal(3, tiny.LastTownVictory!.GarrisonLosses);
        Assert.Equal(0, tiny.State.Ports[Target].Garrison);
        Assert.Equal(0, tiny.LastTownVictory.RemainingGarrison);

        // Small-garrison shortcut (12 defenders, byLand): walls = hands * 2 / 3, protection = 0.58.
        var shortcut = AtTown(garrison: 12, fort: 0, seed: 7);
        var hands = shortcut.AssaultAt(Target)!.LandableCrew;
        var expectedWalls = hands * 2 / 3;
        var expectedLosses = Math.Min(12, (int)Math.Round(expectedWalls * 0.24 / 0.58));
        Assert.True(shortcut.MarchOnTown(GateWalk(shortcut), Target).Done);
        shortcut.Choose("demand-watch");
        Assert.Equal("Set terms", shortcut.Scene!.Now!.Heading);
        shortcut.Choose("ransom");
        Assert.Equal(expectedLosses, shortcut.LastTownVictory!.GarrisonLosses);
        Assert.Equal(12 - expectedLosses, shortcut.State.Ports[Target].Garrison);
    }

    [Fact]
    public void Issue243_4_Withdrawal_CatastrophicOneAndTwoSurvivors_And_RecoverablePrisonFlow()
    {
        // 1) Voluntary withdrawal returns survivors without arrest and explains why.
        var withdraw = AtTown(garrison: 120, fort: 0, seed: 7);
        var dayBefore = withdraw.Day;
        OpenAndLand(withdraw);
        withdraw.Choose("withdraw");
        Assert.Equal("Back to the ships", withdraw.Scene!.Now!.Heading);
        Assert.Contains("no capture", withdraw.Scene.Now.Story, StringComparison.OrdinalIgnoreCase);
        withdraw.Choose("return");
        Assert.Null(withdraw.ArrestAshore);
        Assert.Null(withdraw.Scene);
        Assert.Equal(dayBefore + 1, withdraw.Day, 8);

        // 2) Catastrophic non-withdrawal rout at the 18-hand minimum vs massive garrison returns without arrest and explains the guaranteed-survivor cap.
        ulong barricadeRoutSeed = 0;
        for (ulong s = 1; s <= 40 && barricadeRoutSeed == 0; s++)
        {
            var probe = AtTown(garrison: 800, fort: 0, seed: s);
            probe.Player.Fit(crew: probe.Flagship.MinCrew + 18);
            if (OpenAndLand(probe, highWalls: true, highTreasury: true).Heading == "The street is blocked")
                barricadeRoutSeed = s;
        }
        Assert.True(barricadeRoutSeed > 0);
        var catastrophic = AtTown(garrison: 800, fort: 0, seed: barricadeRoutSeed);
        catastrophic.Player.Fit(crew: catastrophic.Flagship.MinCrew + 18);
        OpenAndLand(catastrophic, highWalls: true, highTreasury: true);
        catastrophic.Choose("rush");
        Assert.Equal("Back to the ships", catastrophic.Scene!.Now!.Heading);
        Assert.Contains("losses cap at party size minus one", catastrophic.Scene.Now.Story);
        Assert.Contains("no capture", catastrophic.Scene.Now.Story, StringComparison.OrdinalIgnoreCase);
        catastrophic.Choose("return");
        Assert.Null(catastrophic.ArrestAshore);
        Assert.Equal(catastrophic.Flagship.MinCrew + 6, catastrophic.Player.Crew);
        var reloadedRout = Career.Load(GameData.Rules, catastrophic.Save(), "After catastrophic rout");
        Assert.Equal(catastrophic.Player.Crew, reloadedRout.Player.Crew);
        Assert.True(reloadedRout.AssaultAt(Target)!.DaysUntilSafeToRaid > 0);

        // 3) Direct 1-survivor and 2-survivor boundary checks on TownLanding (verifying the hard party.Total - 1 cap and guaranteed-survivor text).
        var oneHandLanding = new TownLanding("Baracoa", 12, 1.0, 2, 0.01, false, new SimRandom(7), () => { },
            (_, _) => throw new InvalidOperationException("Unexpected victory"), _ => TownTerms.Withdraw, (_, _, _, _) => { }, byLand: true);
        var oneScene = oneHandLanding.Open();
        oneScene.Choose("demand-watch");
        Assert.Equal("Back to the ships", oneScene.Now!.Heading);
        Assert.Contains("only 1 of the 2", oneScene.Now.Story);
        Assert.Contains("guaranteed survivor rule", oneScene.Now.Story);

        var twoHandLanding = new TownLanding("Baracoa", 12, 1.0, 3, 0.01, false, new SimRandom(7), () => { },
            (_, _) => throw new InvalidOperationException("Unexpected victory"), _ => TownTerms.Withdraw, (_, _, _, _) => { }, byLand: true);
        var twoScene = twoHandLanding.Open();
        twoScene.Choose("demand-watch");
        Assert.Equal("Back to the ships", twoScene.Now!.Heading);
        Assert.Contains("2 of the 3", twoScene.Now.Story);
        Assert.Contains("no capture", twoScene.Now.Story, StringComparison.OrdinalIgnoreCase);

        var twoResult = new LandingResult(new(14, 3, 1), 16, 0, Won: false);
        Assert.Equal(2, twoResult.Survivors);
        Assert.False(twoResult.Decisive(800));

        // 4) Recoverable prison flow: ShoreArrest escape returns company cleanly to sea, while failed run blocks retry cleanly.
        var escaped = false;
        var caughtAgainThenRansomed = false;
        for (ulong seed = 1; seed <= 80 && !(escaped && caughtAgainThenRansomed); seed++)
        {
            var jail = AtTown(garrison: 60, fort: 0, seed: seed, hostile: true);
            jail.Company.Chest = 1000;
            if (jail.EnterUnderCover(ShoreCover.Envoy, ShoreWatch.Night, ShoreBribe.None).Done) continue;
            Assert.NotNull(jail.ArrestAshore);
            var reply = jail.ResolveArrest(ArrestChoice.Run, EscapePassage.WaitForRelief);
            if (reply.Done)
            {
                Assert.Null(jail.ArrestAshore);
                Assert.True(jail.AtSea);
                Assert.True(jail.CanSave);
                escaped = true;
            }
            else
            {
                Assert.True(jail.ArrestAshore!.TriedToRun);
                Assert.False(jail.ResolveArrest(ArrestChoice.Run).Done);
                Assert.True(jail.ResolveArrest(ArrestChoice.Ransom).Done);
                Assert.Null(jail.ArrestAshore);
                Assert.True(jail.AtSea);
                caughtAgainThenRansomed = true;
            }
        }
        Assert.True(escaped && caughtAgainThenRansomed);
    }

    // ── #244: Show the full cost of taking cash, stores, or control of a town ──

    [Fact]
    public void Issue244_1_TermsCostAndOpportunityCost_RansomTruncation_And_WordEffect()
    {
        // Purse < Wealth bounds treasury; compare 100% survival vs partial survival.
        var full = AtTown(garrison: 0, fort: 0, seed: 7);
        full.State.Ports[Target].Purse = 1003;
        full.State.Ports[Target].Wealth = 5000;
        var partial = AtTown(garrison: 25, fort: 0, seed: 7);
        partial.State.Ports[Target].Purse = 1003;
        partial.State.Ports[Target].Wealth = 5000;
        partial.Player.Fit(crew: 70);

        OpenAndLand(full);
        full.Choose("accept");
        var terms = full.Scene!.Now!;
        var ransom = Assert.Single(terms.Choices, c => c.Key == "ransom");
        var transfer = Assert.Single(terms.Choices, c => c.Key == "ruler-France");
        Assert.Contains("0 pesos", transfer.Label);
        Assert.Contains("forgoes 451 pesos ransom", transfer.Detail);
        Assert.Contains("Exact-peso truncation", ransom.Detail);
        Assert.Contains("truncated to whole pesos = 451", ransom.Workings!);

        var passive = AtTown(garrison: 0, fort: 0, seed: 7);
        passive.State.Ports[Target].Purse = 1003;
        passive.State.Ports[Target].Wealth = 5000;
        passive.Pass(3);
        var cargoBefore = full.Company.Cargo.ToDictionary(p => p.Key, p => p.Value);
        var chestBefore = full.Company.Chest;
        var wordBefore = full.State.Renown.Word;
        var spainBefore = full.State.Standing[Nation.Spain];
        full.Choose("ransom");
        Assert.Equal(451, full.Company.Chest - chestBefore);
        Assert.True(full.State.Renown.Word > wordBefore);
        Assert.True(full.State.Standing[Nation.Spain] < spainBefore);
        Assert.Empty(full.State.Ports[Target].RaidUntil);
        Assert.Equal(passive.State.Ports[Target].Stores[Good.Sugar], full.State.Ports[Target].Stores[Good.Sugar], 8);
        foreach (var good in Career.Goods.Where(g => g != Good.Provisions))
            Assert.Equal(cargoBefore[good], full.Company.Cargo[good], 8);
        var reloadedRansom = Career.Load(GameData.Rules, full.Save(), "Ransom persisted");
        Assert.Equal(full.Company.Chest, reloadedRansom.Company.Chest, 8);
        Assert.Equal(full.State.Renown.Word, reloadedRansom.State.Renown.Word, 8);
        Assert.Equal(full.State.Ports[Target].Purse, reloadedRansom.State.Ports[Target].Purse, 8);
        Assert.Equal(full.State.Ports[Target].AssaultUntil, reloadedRansom.State.Ports[Target].AssaultUntil, 8);

        // Partial survival gives a strictly lower ransom quote than 100% survival on the same purse/wealth.
        var partialStep = OpenAndLand(partial, highWalls: false, highTreasury: false);
        partial.Choose(partialStep.Choices.Where(c => c.Chance.HasValue).MaxBy(c => c.Chance)!.Key);
        Assert.Equal("Set terms", partial.Scene!.Now!.Heading);
        var partialChest = partial.Company.Chest;
        partial.Choose("ransom");
        Assert.True(partial.LastTownVictory!.Casualties > 0);
        Assert.True(partial.Company.Chest - partialChest < 451);

        // Negative control: Wealth < Purse also caps treasury at Wealth.
        var lowWealth = AtTown(garrison: 0, fort: 0, seed: 7);
        lowWealth.State.Ports[Target].Purse = 5000;
        lowWealth.State.Ports[Target].Wealth = 1003;
        OpenAndLand(lowWealth);
        lowWealth.Choose("accept");
        var lowChest = lowWealth.Company.Chest;
        lowWealth.Choose("ransom");
        Assert.Equal(451, lowWealth.Company.Chest - lowChest);
    }

    [Fact]
    public void Issue244_2_OccupationThreshold149Vs150_Exclusions_And_SingleStandingUpdate()
    {
        // Exact 149 vs 150 boundary against 100 original defenders.
        Assert.False(new LandingResult(new(100, 30, 19), 0, 0, true).Decisive(100));
        Assert.True(new LandingResult(new(100, 30, 20), 0, 0, true).Decisive(100));

        // Live 149-survivor case blocks transfer with exact threshold explanation; choosing throws (negative control).
        var shortParty = AtTown(garrison: 100, fort: 0, seed: 7);
        shortParty.State.Ports[Target].DefenceLoss = 0.5;
        shortParty.State.Ports[Target].AssaultPlans = true;
        shortParty.Company.Morale = 100;
        shortParty.Player.Fit(crew: shortParty.Flagship.MinCrew + 149);
        var step = OpenAndLand(shortParty, highWalls: true);
        shortParty.Choose(step.Choices.Where(c => c.Chance.HasValue).MaxBy(c => c.Chance)!.Key);
        Assert.Equal("Set terms", shortParty.Scene!.Now!.Heading);
        var blockedTransfer = Assert.Single(shortParty.Scene.Now.Choices, c => c.Key == "ruler-France");
        Assert.Contains("at least 150", blockedTransfer.Closed!);
        Assert.Throws<ArgumentException>(() => shortParty.Choose("ruler-France"));
        Assert.Equal(Nation.Spain, shortParty.RulerOf(Target));

        // Last-harbour exclusion (negative control).
        var lastPort = AtTown(garrison: 0, fort: 0, seed: 7);
        foreach (var k in lastPort.State.Ports.Keys.Where(p => lastPort.RulerOf(p) == Nation.Spain && p != Target).ToArray())
            lastPort.State.Ports[k].Ruler = Nation.France;
        OpenAndLand(lastPort);
        lastPort.Choose("accept");
        var lastBlocked = Assert.Single(lastPort.Scene!.Now!.Choices, c => c.Key == "new-ruler");
        Assert.Contains("last harbour", lastBlocked.Closed!);
        Assert.Throws<ArgumentException>(() => lastPort.Choose("new-ruler"));

        // Hostile successor crown is excluded (negative control).
        var hostilePatron = AtTown(garrison: 0, fort: 0, seed: 7);
        hostilePatron.State.Standing[Nation.France] = -100;
        OpenAndLand(hostilePatron);
        hostilePatron.Choose("accept");
        var noCrown = Assert.Single(hostilePatron.Scene!.Now!.Choices, c => c.Key == "new-ruler");
        Assert.Contains("No crown willing to deal", noCrown.Closed!);

        // Live 150-survivor case against 100 original defenders succeeds, resets plans, and persists across save/reload.
        var fullOccupiers = AtTown(garrison: 100, fort: 0, seed: 7);
        fullOccupiers.State.Ports[Target].DefenceLoss = 0.5;
        fullOccupiers.State.Ports[Target].AssaultPlans = true;
        fullOccupiers.Company.Morale = 100;
        fullOccupiers.Player.Fit(crew: fullOccupiers.Flagship.MinCrew + 170);
        var occStep = OpenAndLand(fullOccupiers, highWalls: true);
        fullOccupiers.Choose(occStep.Choices.Where(c => c.Chance.HasValue).MaxBy(c => c.Chance)!.Key);
        Assert.Equal("Set terms", fullOccupiers.Scene!.Now!.Heading);
        var openTransfer = Assert.Single(fullOccupiers.Scene.Now.Choices, c => c.Key == "ruler-France");
        Assert.Null(openTransfer.Closed);
        fullOccupiers.Choose("ruler-France");
        Assert.True(fullOccupiers.LastTownVictory!.Survivors >= 150);
        Assert.Equal(Nation.France, fullOccupiers.RulerOf(Target));
        Assert.False(fullOccupiers.State.Ports[Target].AssaultPlans);
        var reloadedTransfer = Career.Load(GameData.Rules, fullOccupiers.Save(), "Live 150-survivor transfer");
        Assert.Equal(Nation.France, reloadedTransfer.RulerOf(Target));
        Assert.False(reloadedTransfer.State.Ports[Target].AssaultPlans);

        // Preview-vs-actual standing parity for commissioned (LawfulThanks) and outlawed (Black flag) captains.
        foreach (var outlawed in new[] { false, true })
        {
            var probe = AtTown(garrison: 0, fort: 0, seed: 7);
            probe.With(Nation.France).Rank = 1;
            probe.State.Standing[Nation.France] = 20;
            if (outlawed) probe.Hoist(new Ensign(Colours.Black));
            OpenAndLand(probe);
            probe.Choose("accept");
            var fBefore = probe.State.Standing[Nation.France];
            var sBefore = probe.State.Standing[Nation.Spain];
            var detail = Assert.Single(probe.Scene!.Now!.Choices, c => c.Key == "ruler-France").Detail;
            probe.Choose("ruler-France");
            var fade = 3 * (probe.Rules.Data.Standing.FadePerMonth / 30.0);
            var fDelta = Math.Round(probe.State.Standing[Nation.France] - fBefore + fade, 1);
            var sDelta = Math.Round(probe.State.Standing[Nation.Spain] - sBefore - fade, 1);
            Assert.Contains($"+{fDelta:0.#}", detail);
            Assert.Contains($"{sDelta:0.#}", detail);
        }

        // Eligible transfer previews and applies the exact total standing changes (including ordinary enemy gratitude) ONCE.
        var valid = AtTown(garrison: 0, fort: 0, seed: 7);
        OpenAndLand(valid);
        valid.Choose("accept");
        var spainBefore = valid.State.Standing[Nation.Spain];
        var franceBefore = valid.State.Standing[Nation.France];
        var choice = Assert.Single(valid.Scene!.Now!.Choices, c => c.Key == "ruler-France");
        var capture = valid.Rules.Data.Standing.Capture;
        var enemyThanks = capture * 3.0 * valid.Rules.Data.Standing.EnemyThanks * (1 - franceBefore / 150.0);
        var expectedPatronGain = enemyThanks + capture * 1.25;
        var expectedFormerLoss = capture * 3.0;
        Assert.Contains($"+{expectedPatronGain:0.#}", choice.Detail);
        Assert.Contains($"-{expectedFormerLoss:0.#}", choice.Detail);

        var threeDayFade = 3 * (valid.Rules.Data.Standing.FadePerMonth / 30.0);
        valid.Choose("ruler-France");
        Assert.Equal(Nation.France, valid.RulerOf(Target));
        Assert.Equal(franceBefore + expectedPatronGain - threeDayFade, valid.State.Standing[Nation.France], 8);
        Assert.Equal(spainBefore - expectedFormerLoss + threeDayFade, valid.State.Standing[Nation.Spain], 8);
        Assert.Null(valid.Scene);
        // Negative control: scene is closed so transfer cannot settle a second time.
        Assert.Null(valid.Scene);
    }

    [Fact]
    public void Issue244_3_PlunderHaulQuotes_OneTonRoomCap_WealthCut_And_UniformRulerRule()
    {
        // Adequate hold room vs 1-ton free hold cap.
        var spacious = AtTown(garrison: 0, fort: 0, seed: 7);
        var tight = AtTown(garrison: 0, fort: 0, seed: 7);
        foreach (var c in new[] { spacious, tight })
        {
            var t = c.State.Ports[Target];
            t.Stores[Good.Sugar] = 120;
            t.Stores[Good.Tobacco] = 100;
            t.Stores[Good.Cocoa] = 80;
            c.Company.Cargo[Good.Provisions] = 0;
        }
        tight.Company.Cargo[Good.Logwood] = tight.Hold - 1.0;

        OpenAndLand(spacious, highWalls: false, highTreasury: true);
        spacious.Choose("press");
        OpenAndLand(tight, highWalls: false, highTreasury: true);
        tight.Choose("press");

        var spaciousQuote = Assert.Single(spacious.Scene!.Now!.Choices, c => c.Key == "plunder");
        var tightQuote = Assert.Single(tight.Scene!.Now!.Choices, c => c.Key == "plunder");
        Assert.Contains("1 tons of stores", tightQuote.Detail);
        Assert.Contains("hold has 1 t free", tightQuote.Detail);
        Assert.Contains("regardless of ruler", spaciousQuote.Detail);
        Assert.Contains("no crown exemption", spaciousQuote.Workings!);

        var tightLadenBefore = tight.Laden;
        var sugarBefore = spacious.State.Ports[Target].Stores[Good.Sugar];
        var spaciousSugarBefore = spacious.Company.Cargo[Good.Sugar];
        var dayBefore = spacious.Day;
        spacious.Choose("plunder");
        tight.Choose("plunder");

        Assert.True(spacious.Laden > 10);
        Assert.True(spacious.Company.Cargo[Good.Sugar] - spaciousSugarBefore <= Math.Floor(sugarBefore * 0.15) + 1e-8);
        Assert.Contains("1 tons of stores", tight.LastTownVictory!.Outcome);
        Assert.True(tight.Laden - tightLadenBefore <= 1.0 + 1e-6 && tight.Laden <= tight.Hold + 1e-6);
        foreach (var good in Career.Goods)
            Assert.True(spacious.State.Ports[Target].RaidUntil[good] >= dayBefore + 25);
        var reloadedPlunder = Career.Load(GameData.Rules, spacious.Save(), "Plunder persisted");
        foreach (var good in Career.Goods)
            Assert.Equal(spacious.State.Ports[Target].RaidUntil[good], reloadedPlunder.State.Ports[Target].RaidUntil[good], 8);

        // Uniform -18% post-payment wealth cut applies identically across different ruling crowns (Spain vs France).
        static double PostPaymentWealthRatio(Nation ruler)
        {
            var c = AtTown(garrison: 0, fort: 0, seed: 7);
            var t = c.State.Ports[Target];
            if (ruler != Nation.Spain) t.Ruler = ruler;
            t.Purse = 4000;
            t.Wealth = 4000;
            var chest = c.Company.Chest;
            OpenAndLand(c, highWalls: false, highTreasury: true);
            c.Choose("press");
            c.Choose("plunder");
            var paid = c.Company.Chest - chest;
            var passive = AtTown(garrison: 0, fort: 0, seed: 7);
            var pt = passive.State.Ports[Target];
            if (ruler != Nation.Spain) pt.Ruler = ruler;
            pt.Purse = 4000 - paid;
            pt.Wealth = 4000 - paid;
            passive.Pass(3);
            return t.Wealth / pt.Wealth;
        }
        var spainRatio = PostPaymentWealthRatio(Nation.Spain);
        var franceRatio = PostPaymentWealthRatio(Nation.France);
        Assert.InRange(spainRatio, 0.80, 0.84);
        Assert.Equal(spainRatio, franceRatio, 4);
    }

    [Fact]
    public void Issue244_4_NinetyDayLockAcrossTerms_TruceSeparation_And_AiRaidDistinction()
    {
        foreach (var term in new[] { "plunder", "ransom", "ruler-France", "withdraw" })
        {
            var c = AtTown(garrison: 0, fort: 0, seed: 7);
            var start = c.Day;
            OpenAndLand(c);
            if (term == "withdraw")
            {
                c.Choose("withdraw");
                c.Choose("return");
            }
            else
            {
                c.Choose("accept");
                c.Choose(term);
            }
            Assert.Equal(90, c.State.Ports[Target].AssaultUntil - start, 8);
            var savedLock = Career.Load(GameData.Rules, c.Save(), $"Lock after {term}");
            Assert.Equal(c.State.Ports[Target].AssaultUntil, savedLock.State.Ports[Target].AssaultUntil, 8);
            savedLock.Pass(savedLock.State.Ports[Target].AssaultUntil - savedLock.Day - 0.01);
            Assert.NotNull(savedLock.AssaultAt(Target)!.EntryBlocked);
            Assert.Equal(1, savedLock.AssaultAt(Target)!.DaysUntilSafeToRaid);
            Assert.False(savedLock.BeginAssault(Target).Done);
            savedLock.Pass(savedLock.State.Ports[Target].AssaultUntil - savedLock.Day);
            Assert.Null(savedLock.AssaultAt(Target)!.EntryBlocked);
            Assert.Equal(0, savedLock.AssaultAt(Target)!.DaysUntilSafeToRaid);
        }

        // Truce is exposed separately from the 90-day lock (both alone and alongside an active lock).
        var truce = AtTown(garrison: 20, fort: 0, seed: 7);
        truce.State.Missions.Add(new Mission
        {
            Id = 9101, Kind = Errand.Envoy, Giver = Giver.Governor, For = Nation.England,
            From = "portRoyal", To = Target, Title = "Truce letter", Story = "",
            Pay = 1, Standing = 1, Days = 20, Until = truce.Day + 20, State = Progress.Taken,
        });
        var brief = truce.AssaultAt(Target)!;
        Assert.True(brief.TruceActive);
        Assert.Equal(0, brief.DaysUntilSafeToRaid);
        Assert.Contains("under a truce", brief.EntryBlocked!);
        Assert.False(truce.BeginAssault(Target).Done);

        // AI raid weakens town readiness & wealth but sets NO 90-day player lock and does NOT bar BeginAssault.
        var ai = new Career(GameData.Rules, 7);
        ai.Company.Chest = 2000;
        Assert.True(ai.LeavePort().Done);
        var haven = ai.Settlements.First(s => s.Kind == SettlementKind.Haven);
        ai.Player.MoveTo(ai.Rules.Chart.Aim(haven.Mark), 0, 0);
        Assert.True(ai.VisitSettlement(haven).Done);
        var raidedPort = ai.HavenRaidTargets(ai.Rules.Chart.Marks[haven.Mark].Spot()).First();
        var raided = ai.State.Ports[raidedPort];
        raided.Fort = 0;
        raided.Garrison = 25;
        var wealthBefore = raided.Wealth;
        Assert.True(ai.CommissionHavenRaid(raidedPort).Done);
        var raider = ai.State.Vessels.Single(v => v.Dispatch?.Purpose == Consignment.PirateRaid && v.To == raidedPort);
        Assert.True(ai.LeaveSettlement().Done);
        if (raider.Lying) ai.Pass(raider.SailsOn - ai.Day + 0.4);
        var routeLength = Enumerable.Range(1, raider.Way.Length - 1).Sum(i => (raider.Way[i] - raider.Way[i - 1]).Length);
        raider.SailsOn = ai.Day - 1;
        raider.Along = routeLength + 100;
        ai.Pass(0.2);
        Assert.True(raided.Wealth < wealthBefore);
        Assert.True(ai.DefenceReadiness(raidedPort) < 0.99);
        var raidedHarbour = ai.Rules.Chart.Map.Harbours[raidedPort];
        ai.Player.MoveTo(raidedHarbour.Anchorage(), raidedHarbour.Seaward, 0);
        var afterAiBrief = ai.AssaultAt(raidedPort)!;
        Assert.Equal(0, afterAiBrief.DaysUntilSafeToRaid);
        Assert.Null(afterAiBrief.EntryBlocked);
        Assert.True(ai.BeginAssault(raidedPort).Done);
        ai.Choose("leave");
    }

    [Fact]
    public void Issue244_5_PostVictoryServiceAccess_AllFourRangeAndHarbourCombinations()
    {
        // 1) In range + Open harbour (after transfer to France).
        var inOpen = AtTown(garrison: 0, fort: 0, seed: 7, hostile: true);
        OpenAndLand(inOpen);
        inOpen.Choose("accept");
        inOpen.Choose("ruler-France");
        Assert.Equal(Target, inOpen.Offing);
        Assert.Null(inOpen.Refusal(Target));
        Assert.True(inOpen.EnterPort().Done);

        // 2) In range + Closed harbour (hostile Spain after ransom) preserves cover access.
        var inClosed = AtTown(garrison: 0, fort: 0, seed: 7, hostile: true);
        OpenAndLand(inClosed);
        inClosed.Choose("accept");
        inClosed.Choose("ransom");
        Assert.Equal(Target, inClosed.Offing);
        Assert.NotNull(inClosed.Refusal(Target));
        Assert.False(inClosed.EnterPort().Done);
        Assert.Equal(Target, inClosed.ClosedHarbour);
        Assert.NotNull(inClosed.PlanCover(ShoreCover.Fisherman, ShoreWatch.Night, ShoreBribe.None));

        // 3) Out of range + Open harbour: direct EnterPort refused until returning to buoys.
        var outOpen = AtTown(garrison: 0, fort: 0, seed: 7, hostile: true);
        OpenAndLand(outOpen);
        outOpen.Choose("accept");
        outOpen.Choose("ruler-France");
        outOpen.Player.MoveTo(outOpen.Player.Position + new Vec2(400, 0), 0, 0);
        Assert.Null(outOpen.Offing);
        Assert.Null(outOpen.Refusal(Target));
        Assert.False(outOpen.EnterPort().Done);

        // 4) Out of range + Closed harbour: direct entry & cover both require returning to buoys first.
        var outClosed = AtTown(garrison: 0, fort: 0, seed: 7, hostile: true);
        OpenAndLand(outClosed);
        outClosed.Choose("accept");
        outClosed.Choose("ransom");
        outClosed.Player.MoveTo(outClosed.Player.Position + new Vec2(400, 0), 0, 0);
        Assert.Null(outClosed.Offing);
        Assert.NotNull(outClosed.Refusal(Target));
        Assert.Null(outClosed.ClosedHarbour);
        Assert.False(outClosed.EnterPort().Done);
    }

    // ── #245: Let shore parties navigate, recover treasure, and find their ship ──

    [Fact]
    public void Issue245_1_SloopCrewThreshold_LaunchBearings_EightSteps_And_Bounds()
    {
        var c = AtTown(garrison: 10, fort: 0, seed: 7);
        Assert.Equal("sloop", c.Player.Kind);
        Assert.Equal(8, c.Flagship.MinCrew);
        Assert.Equal(14, c.MinimumShoreCrew);

        // 13 hands fails and explicitly reports both spare (6) and total (14) requirements.
        c.Player.Fit(crew: 13);
        var why13 = c.CannotSendScouts(0);
        Assert.NotNull(why13);
        Assert.Contains("6 spare", why13);
        Assert.Contains("14 total", why13);
        Assert.Null(c.SendScouts(0));

        // 14 hands succeeds for all three launch bearings (0, -42, +42) with exact beach headings.
        c.Player.Fit(crew: 14);
        var inward = (c.Rules.Chart.Seaward(c.Player.Position) * -1).Bearing;
        var beaches = new[] { 0, -42, 42 }.Select(offset => (Offset: offset, Walk: c.SendScouts(offset))).ToArray();
        Assert.All(beaches, entry =>
        {
            Assert.NotNull(entry.Walk);
            Assert.Equal(c.Player.Position, entry.Walk!.Ship);
            Assert.True(c.Rules.Chart.FromShore(entry.Walk.Beach) <= -6);
            var actualBearing = (entry.Walk.Beach - c.Player.Position).Bearing;
            Assert.Equal(0, Angles.Between(actualBearing, Angles.Wrap360(inward + entry.Offset)), 6);
        });
        Assert.Equal(3, beaches.Select(b => b.Walk!.Beach).Distinct().Count());

        var walk = beaches[0].Walk!;
        for (var i = 0; i < 8; i++)
            Assert.Equal(32.0, (c.ShoreStep(walk, i * 45) - walk.Party).Length, 6);

        // Negative controls: water step, >450 m step, and 97-point (96-segment, raised from audited 80 in #208) trail cap leave party in place with reason and return route.
        var pos = walk.Party;
        var waterBlocked = c.WalkAshore(walk, walk.Ship);
        Assert.False(waterBlocked.Done);
        Assert.Equal(pos, walk.Party);

        var farBlocked = c.WalkAshore(walk, walk.Beach + new Vec2(451, 0));
        Assert.False(farBlocked.Done);
        Assert.Contains("450 m", farBlocked.Text);
        Assert.Equal(pos, walk.Party);

        var safeStep = Enumerable.Range(0, 8).Select(i => c.ShoreStep(walk, i * 45))
            .First(at => c.CannotWalkAshore(walk, at) is null);
        Assert.True(c.WalkAshore(walk, safeStep).Done);
        while (walk.Trail.Count < Career.ShoreWalkMaxTrail)
            Assert.True(c.WalkAshore(walk, walk.Trail.Count % 2 == 0 ? safeStep : walk.Beach).Done);
        var atCap = walk.Party;
        var capBlocked = c.WalkAshore(walk, atCap == safeStep ? walk.Beach : safeStep);
        Assert.False(capBlocked.Done);
        Assert.Contains($"{Career.ShoreWalkMaxTrail} points", capBlocked.Text);
        Assert.Equal(atCap, walk.Party);

        // Return route remains viable even after hitting trail limit.
        Assert.True(c.ReturnScouts(walk).Done);
        Assert.Equal(walk.Ship, c.Player.Position);
        Assert.False(c.ReturnScouts(walk).Done);
    }

    [Fact]
    public void Issue245_2_And_3_InlandMarks_TreasureFootLead_NinetyMetreBoundary_And_SingleChest()
    {
        var c = new Career(GameData.Rules, 7);
        var hunt = c.State.Treasures.First(h => !h.AtSea);
        Assert.True(c.MatchTreasure(hunt, hunt.Mark).Done);
        Assert.True(c.LeavePort().Done);
        var aim = c.Rules.Chart.Aim(hunt.Mark);
        var markSpot = c.Rules.Chart.Marks[hunt.Mark].Spot();

        // Position ship outside 90 m of aim (90.1 m away) yet still near shore so scouts can land.
        var outward = c.Rules.Chart.Seaward(aim);
        var outsideShip = aim + Vec2.FromBearing(outward.Bearing, 90.5);
        c.Player.MoveTo(outsideShip, 0, 0);
        Assert.False(c.AtTreasure(hunt));
        Assert.Empty(c.ExpeditionRoutes(hunt));

        // Walk to mark on foot (use inland beach nearest mark).
        var walk = new ShoreWalk(c.Player.Position, markSpot);
        var marks = c.NearbyShoreMarks(walk, 2);
        Assert.InRange(marks.Count, 1, 2);
        Assert.Equal(hunt.Mark, marks[0].Key);
        Assert.True(marks[0].Reached);
        Assert.All(marks, m => Assert.False(c.Rules.Chart.Marks[m.Key].Offshore()));
        Assert.All(marks, m => Assert.True(m.Distance <= Career.ShoreWalkRange));

        var leads = c.ShoreTreasureLeads(walk);
        var lead = Assert.Single(leads, l => l.Hunt.Id == hunt.Id);
        Assert.True(lead.Reached);
        Assert.False(lead.ShipInRange);
        Assert.True(lead.ShipToAnchorageDistance > 90);

        // Returning logs the landmark & bearing back to the ship and persists across save/reload.
        Assert.True(c.ReturnScouts(walk).Done);
        Assert.Contains(c.Log, entry => entry.Text.Contains(lead.MarkName, StringComparison.Ordinal) && entry.Text.Contains("within 90 m", StringComparison.Ordinal));
        var reloadedLead = Career.Load(GameData.Rules, c.Save(), "Shore treasure lead logged");
        Assert.Contains(reloadedLead.Log, entry => entry.Text.Contains(lead.MarkName, StringComparison.Ordinal) && entry.Text.Contains("within 90 m", StringComparison.Ordinal));

        // Move ship just inside 90 m boundary (89.9 m): AtTreasure opens and single expedition awards exactly one chest.
        c.Player.MoveTo(aim + Vec2.FromBearing(outward.Bearing, 89.9), 0, 0);
        Assert.True(c.AtTreasure(hunt));
        var inRangeWalk = new ShoreWalk(c.Player.Position, markSpot);
        Assert.True(Assert.Single(c.ShoreTreasureLeads(inRangeWalk), l => l.Hunt.Id == hunt.Id).ShipInRange);

        var chestBefore = c.Company.Chest;
        for (var leg = 0; leg < Career.ExpeditionLegs; leg++)
        {
            var routes = c.ExpeditionRoutes(hunt);
            Assert.NotEmpty(routes);
            var clue = c.ExpeditionClue(hunt);
            var correct = routes.Single(r => clue.Contains(r.Landmark switch
            {
                ExpeditionLandmark.FigTree => "roots have swallowed",
                ExpeditionLandmark.DryCairn => "piled by hand",
                ExpeditionLandmark.SplitRock => "axe-cut",
                ExpeditionLandmark.ReedFord => "reeds hide your knees",
                ExpeditionLandmark.StoneBridge => "stones bear your weight",
                ExpeditionLandmark.FallenPalm => "cross on the trunk",
                ExpeditionLandmark.LimeKiln => "burned shells",
                ExpeditionLandmark.TwinStones => "two standing stones",
                _ => "lost its bucket",
            }, StringComparison.OrdinalIgnoreCase));
            Assert.True(c.FollowExpedition(hunt, correct.Index).Done);
        }
        Assert.True(hunt.Solved);
        Assert.Equal(chestBefore + hunt.Reward, c.Company.Chest);
        // Negative control: solved chart cannot be recovered a second time or listed again (including after reload).
        Assert.False(c.FollowExpedition(hunt, 0).Done);
        Assert.Empty(c.ShoreTreasureLeads(inRangeWalk));
        var reloadedSolved = Career.Load(GameData.Rules, c.Save(), "Solved treasure persisted");
        var restoredHunt = reloadedSolved.State.Treasures.Single(h => h.Id == hunt.Id);
        Assert.True(restoredHunt.Solved);
        Assert.False(reloadedSolved.FollowExpedition(restoredHunt, 0).Done);
        Assert.Empty(reloadedSolved.ShoreTreasureLeads(new ShoreWalk(reloadedSolved.Player.Position, markSpot)));
    }

    // ── #246: Make tactical land battles count in a campaign siege ──

    [Fact]
    public void Issue246_PracticeBoard_Objectives_ManpowerAccounting_And_RosterDisclosure()
    {
        // Campaign siege against 100 defenders stays on wall assignments and settles once.
        var campaign = AtTown(garrison: 100, fort: 0);
        campaign.State.Ports[Target].DefenceLoss = 0.5;
        campaign.Player.Fit(crew: 160);
        Assert.True(campaign.BeginAssault(Target).Done);
        Assert.Equal("Take the walls", campaign.Scene!.Now!.Heading);
        var step = campaign.Scene.Now;
        campaign.Choose(step.Choices.Where(c => c.Key.StartsWith("walls-", StringComparison.Ordinal)).Last().Key);
        campaign.Choose(campaign.Scene.Now!.Choices.First(c => c.Key.StartsWith("treasury-", StringComparison.Ordinal)).Key);
        campaign.Choose("land");
        campaign.Choose(campaign.Scene.Now!.Choices.Where(c => c.Chance.HasValue).MaxBy(c => c.Chance)!.Key);
        Assert.Equal("Set terms", campaign.Scene.Now!.Heading);
        campaign.Choose("ransom");
        Assert.Null(campaign.Scene); // settles once

        // Both practice endpoints (gate victory & breaking defenders) + defeat are terminal and leave career untouched.
        var untouched = AtTown(garrison: 20, fort: 0);
        var dayBefore = untouched.Day;
        var crewBefore = untouched.Player.Crew;
        var purseBefore = untouched.Purse;
        var brief = untouched.AssaultAt(Target)!;

        var gateWin = new TownDrill(brief.LandableCrew, brief.Garrison, brief.Readiness, ally: false);
        var gateVet = gateWin.Units.Single(u => u.Role == DrillRole.Veterans);
        gateWin.OrderMove(gateVet, new(2, 1));
        gateWin.OrderMove(gateVet, new(4, 1));
        gateWin.OrderAttack(gateVet, gateWin.Units.Single(u => u.Role == DrillRole.Watch));
        gateWin.OrderMove(gateVet, TownDrill.Gate);
        Assert.Contains("secure the gate", gateWin.Result!);
        var ordersAtGateWin = gateWin.Orders;
        gateWin.OrderMove(gateVet, new(5, 1)); // negative control: terminal drill ignores further orders
        Assert.Equal(ordersAtGateWin, gateWin.Orders);
        Assert.Equal(gateWin.EmbarkedHands, gateWin.CompanyReturningHands + gateWin.CompanyCasualties);

        var breakWin = new TownDrill(90, 6, 1, ally: false);
        foreach (var d in breakWin.Units.Where(u => !u.Friendly && u.Role != DrillRole.Watch)) d.Morale = 0;
        var bv = breakWin.Units.Single(u => u.Role == DrillRole.Veterans);
        breakWin.OrderMove(bv, new(2, 1));
        breakWin.OrderMove(bv, new(4, 1));
        breakWin.OrderAttack(bv, breakWin.Units.Single(u => u.Role == DrillRole.Watch));
        Assert.Equal("The defending force has broken.", breakWin.Result);
        Assert.Empty(breakWin.EligibleFormations);
        Assert.Null(breakWin.NextDefender);

        Assert.Equal(dayBefore, untouched.Day);
        Assert.Equal(crewBefore, untouched.Player.Crew);
        Assert.Equal(purseBefore, untouched.Purse);
        Assert.Equal(20, untouched.State.Ports[Target].Garrison);

        // Fixed 7x5 board exposes two distinct legal opening routes (north clear road and south grove lane) and explains fixed west-edge deployment.
        var routes = new TownDrill(90, 20, 1, false);
        var veterans = routes.Units.Single(u => u.Role == DrillRole.Veterans);
        var muskets = routes.Units.Single(u => u.Role == DrillRole.Muskets);
        Assert.Null(routes.MoveBlocked(veterans, new(2, 1)));
        Assert.Null(routes.MoveBlocked(muskets, new(1, 3)));
        Assert.Contains("Fixed 7×5", routes.PreDeploymentBrief);
        Assert.Contains("west-edge deployment", routes.PreDeploymentBrief);
        Assert.Contains("no alternate anchors", routes.PreDeploymentBrief);

        // Manpower accounting: 101 available hands (remainder -> Veterans) and 170 embarked hands (20 in reserve) reconcile company vs allies cleanly.
        var odd = new TownDrill(101, 100, 1, false);
        Assert.Equal(101, odd.EmbarkedHands);
        Assert.Equal(101, odd.FieldedCompanyHands);
        Assert.Equal(0, odd.ReservedHands);
        Assert.Equal(35, odd.Units.Single(u => u.Role == DrillRole.Veterans).Hands);
        Assert.Equal(101, odd.CompanyReturningHands);
        Assert.Equal(101, odd.ReturningHands);

        var large = new TownDrill(170, 100, 1, ally: true);
        Assert.Equal(170, large.EmbarkedHands);
        Assert.Equal(150, large.FieldedCompanyHands);
        Assert.Equal(20, large.ReservedHands);
        Assert.Equal(6, large.AlliedHands);
        // At start: company returning equals embarked (170), never inflated by local guides.
        Assert.Equal(170, large.CompanyReturningHands);
        Assert.Equal(6, large.AlliedSteadyHands);
        var vetLarge = large.Units.Single(u => u.Role == DrillRole.Veterans);
        var guidesLarge = large.Units.Single(u => u.Role == DrillRole.Guides);
        vetLarge.Hands -= 4;
        vetLarge.Morale = 0;
        guidesLarge.Hands -= 1;
        large.Withdraw();
        Assert.Equal(4, large.CompanyCasualties);
        Assert.Equal(vetLarge.Hands, large.CompanyRoutedHands);
        Assert.Equal(166, large.CompanyReturningHands);
        Assert.Equal(large.EmbarkedHands, large.CompanyReturningHands + large.CompanyCasualties);
        Assert.Equal(1, large.AlliedCasualties);
        Assert.Equal(5, large.AlliedSteadyHands);
        Assert.Equal(5, large.Casualties);
        Assert.Equal(vetLarge.Hands, large.Rejoined);
        Assert.Equal(large.FieldedCompanyHands + large.AlliedHands, large.SteadyHands + large.Rejoined + large.Casualties);
        Assert.Equal(large.SteadyHands + large.Rejoined + large.ReservedHands, large.ReturningHands);

        // Roster invariance across garrison sizes, difficulties and regional ports (ACN-035, ACN-036, ACN-154).
        foreach (var difficulty in new[] { Difficulty.Landsman, Difficulty.Terror })
        {
            var c = AtTown(garrison: 100, fort: 0, difficulty: difficulty);
            foreach (var port in new[] { "baracoa", "veracruz", "havana", "portRoyal" })
            {
                if (!c.State.Ports.ContainsKey(port)) continue;
                var d = new TownDrill(101, c.State.Ports[port].Garrison, 1, ally: true);
                Assert.Equal(new[] { DrillRole.Militia, DrillRole.Watch, DrillRole.Horse },
                    d.Units.Where(u => !u.Friendly).Select(u => u.Role).ToArray());
                Assert.DoesNotContain(d.Units, u => !u.Friendly && u.Role == DrillRole.Guides);
            }
        }
    }

    // ── #247: Give field commanders readable movement, cover, and facing choices ──

    [Fact]
    public void Issue247_TurnOrder_DiagonalAndSightBlocks_CoverReveal_And_Modifiers()
    {
        var drill = new TownDrill(90, 30, 1, ally: true);
        var veterans = drill.Units.Single(u => u.Role == DrillRole.Veterans);
        var muskets = drill.Units.Single(u => u.Role == DrillRole.Muskets);
        var guides = drill.Units.Single(u => u.Role == DrillRole.Guides);
        var militia = drill.Units.Single(u => u.Role == DrillRole.Militia);
        var watch = drill.Units.Single(u => u.Role == DrillRole.Watch);
        var horse = drill.Units.Single(u => u.Role == DrillRole.Horse);

        // Eligible formations, rotating next defender, same formation acting twice, and OrderBlocked feedback for enemy/routed units.
        Assert.Equal(4, drill.EligibleFormations.Count);
        Assert.Equal(militia, drill.NextDefender);
        Assert.Contains("Opposing", drill.OrderBlocked(watch)!);
        veterans.Morale = 0;
        Assert.Contains("routed", drill.OrderBlocked(veterans)!);
        veterans.Morale = 80;

        // Scout spends 1 order, rotates defender, and does NOT rally morale.
        muskets.Morale = 37;
        drill.Scout(muskets);
        Assert.Equal(1, drill.Orders);
        Assert.Equal(37, muskets.Morale);
        Assert.Equal(watch, drill.NextDefender);

        // Stationary reorientation and diagonal move rejected with explicit rules; vertical move keeps facing; same unit can act twice.
        Assert.Contains("no stationary turn", drill.MoveBlocked(veterans, veterans.At)!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("no stationary turn", drill.MovePreview(veterans, veterans.At).Summary, StringComparison.OrdinalIgnoreCase);
        var diagReason = drill.MoveBlocked(veterans, new(1, 0));
        Assert.Contains("no diagonal", diagReason!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Diagonal", drill.MovePreview(veterans, new(1, 0)).Summary);
        drill.OrderMove(veterans, new(1, 0));
        Assert.Equal(new DrillCell(0, 1), veterans.At);

        var moveUp = drill.MovePreview(veterans, new(0, 0));
        Assert.Equal(1, moveUp.NewFacing);
        Assert.Contains("Path (1,2) → (1,1)", moveUp.Summary);
        Assert.Contains("unchanged", moveUp.Summary.Replace("stays", "unchanged"));
        drill.OrderMove(veterans, new(0, 0));
        Assert.Equal(1, veterans.Facing);
        drill.OrderMove(veterans, new(2, 0)); // same formation acts a second time in a row
        Assert.Equal(new DrillCell(2, 0), veterans.At);
        Assert.Equal(3, drill.Orders);

        // Wall-blocked move & shot show obstruction; diagonal taxicab distance rejects (3,1)=4 and accepts (2,1)=3.
        veterans.At = new(4, 2);
        Assert.Contains("wall", drill.MoveBlocked(veterans, new(6, 2))!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Blocked by wall at (6,3)", drill.MovePreview(veterans, new(6, 2)).Summary);

        (muskets.At, watch.At) = (new(2, 1), new(2, 3));
        Assert.Contains("blocked by a wall", drill.AttackBlocked(muskets, watch)!);
        Assert.False(drill.CanAttack(muskets, watch));

        (muskets.At, watch.At) = (new(2, 1), new(5, 0));
        Assert.Contains("taxicab distance 4", drill.AttackBlocked(muskets, watch)!);
        watch.At = new(4, 0);
        Assert.Null(drill.AttackBlocked(muskets, watch));

        // Woodland movement: intermediate grove crossing (Guides (0,4)->(2,4) across grove (1,4)) and 2-step grove entry are both blocked with cost shown.
        Assert.Equal("Beyond one move.", drill.MoveBlocked(guides, new(2, 4)));
        var crossPreview = drill.MovePreview(guides, new(2, 4));
        Assert.Equal(3, crossPreview.Cost);
        Assert.Contains("+1 woodland cost", crossPreview.Summary);
        Assert.Contains("Path (1,5) → (2,5) → (3,5)", crossPreview.Summary);
        Assert.Contains("Cost 3/2", crossPreview.Summary);
        var orders = drill.Orders;
        drill.OrderMove(guides, new(2, 4));
        Assert.Equal(orders, drill.Orders);
        Assert.Equal(new DrillCell(0, 4), guides.At);
        Assert.Null(drill.MoveBlocked(guides, new(1, 4))); // 1-step into grove is legal

        // Horse crossing two groves (4,2)->(4,4) costs 4 > 3 and is blocked.
        horse.At = new(4, 2);
        Assert.Equal("Beyond one move.", drill.MoveBlocked(horse, new(4, 4)));
        Assert.Equal(4, drill.MovePreview(horse, new(4, 4)).Cost);

        // Woodland 2-step into grove blocked equally for ordinary units and guides; proximity alone (without scout, entry, or defender firing) does not reveal.
        var proxDrill = new TownDrill(90, 30, 1, ally: true);
        var proxVet = proxDrill.Units.Single(u => u.Role == DrillRole.Veterans);
        var proxGuides = proxDrill.Units.Single(u => u.Role == DrillRole.Guides);
        var proxMilitia = proxDrill.Units.Single(u => u.Role == DrillRole.Militia);
        proxDrill.Scout(proxDrill.Units.Single(u => u.Role == DrillRole.AssaultParty)); // advances defender turn past Militia so Militia does not fire
        (proxVet.At, proxGuides.At) = (new(1, 3), new(1, 3));
        Assert.Equal("Beyond one move.", proxDrill.MoveBlocked(proxVet, new(3, 3)));
        Assert.Equal("Beyond one move.", proxDrill.MoveBlocked(proxGuides, new(3, 3)));
        Assert.False(proxDrill.Visible(proxMilitia));
        proxDrill.OrderMove(proxVet, new(2, 3));
        Assert.False(proxDrill.Visible(proxMilitia)); // proximity without scouting, entry or firing does not reveal

        // Firing reveals a concealed defender, and once revealed, moving back into cover does NOT re-hide it.
        var fireReveal = new TownDrill(90, 30, 1, false);
        var fm = fireReveal.Units.Single(u => u.Role == DrillRole.Militia);
        var fv = fireReveal.Units.Single(u => u.Role == DrillRole.Veterans);
        Assert.False(fireReveal.Visible(fm));
        fv.At = new(2, 3);
        fireReveal.Scout(fireReveal.Units.Single(u => u.Role == DrillRole.AssaultParty)); // AssaultParty at (0,2) is 5 away so cannot spot; Militia replies by firing at Veterans
        Assert.True(fireReveal.Visible(fm));
        fm.At = new(3, 3); // move back inside grove
        Assert.True(fireReveal.Visible(fm)); // stays visible

        // Concealed vs revealed defence contact: stepping onto hidden Militia reveals & stops without ambush bonus; when another defender is next, Militia does not even get an ambush shot.
        var contactDrill = new TownDrill(90, 30, 1, false);
        var cm = contactDrill.Units.Single(u => u.Role == DrillRole.Militia);
        var cv = contactDrill.Units.Single(u => u.Role == DrillRole.Veterans);
        contactDrill.Scout(contactDrill.Units.Single(u => u.Role == DrillRole.AssaultParty)); // advances watch from Militia to Watch
        cv.At = new(3, 3);
        var cvHandsBefore = cv.Hands;
        contactDrill.OrderMove(cv, cm.At);
        Assert.True(contactDrill.Visible(cm));
        Assert.Equal(new DrillCell(3, 3), cv.At); // stopped before entry
        Assert.Equal(cvHandsBefore, cv.Hands); // no hidden ambush damage (Watch replied out of range)

        // Front vs Flank (x1.30, +9 shock) and Horse clear charge vs Horse into grove agree 100% with preview and flat ground has no elevation effect.
        var fresh = new TownDrill(90, 90, 1, false);
        var v = fresh.Units.Single(u => u.Role == DrillRole.Veterans);
        var w = fresh.Units.Single(u => u.Role == DrillRole.Watch);
        (v.At, w.At, w.Hands) = (new(4, 1), new(5, 1), 60);
        var frontPrev = fresh.AttackPreview(v, w);
        v.At = new(5, 0);
        var flankPrev = fresh.AttackPreview(v, w);
        Assert.True(flankPrev.Loss > frontPrev.Loss);
        Assert.Contains("Flank (×1.30, +9 shock)", flankPrev.Detail);
        Assert.Equal(12 + 4 * flankPrev.Loss + 9, flankPrev.Shock);

        var horseDrill = new TownDrill(90, 90, 1, false);
        var hv = horseDrill.Units.Single(u => u.Role == DrillRole.Veterans);
        var hh = horseDrill.Units.Single(u => u.Role == DrillRole.Horse);
        (hh.At, hh.Hands, hv.At, hv.Hands) = (new(3, 3), 50, new(3, 4), 100);
        var horseOpen = horseDrill.AttackPreview(hh, hv);
        hv.At = new(4, 3);
        var horseGrove = horseDrill.AttackPreview(hh, hv);
        Assert.True(horseOpen.Loss > horseGrove.Loss);
        Assert.Contains("Mounted charge (0.60/hand, +7 shock)", horseOpen.Detail);
        Assert.Contains("Grove cover (horse 0.24/hand × 0.65)", horseGrove.Detail);

        (v.At, w.At, w.Hands) = (new(4, 1), new(5, 1), 60);
        var expected = fresh.AttackPreview(v, w);
        var wBefore = w.Hands;
        var mBefore = w.Morale;
        fresh.OrderAttack(v, w);
        Assert.Equal(expected.Loss, wBefore - w.Hands);
        Assert.Equal(Math.Min(mBefore, expected.Shock), mBefore - w.Morale);
        Assert.True(w.Routed);

        // Flat ground symmetry control: same front matchup at (1,0)->(2,0) vs (4,1)->(5,1) yields identical force.
        var sym = new TownDrill(90, 90, 1, false);
        var sv = sym.Units.Single(u => u.Role == DrillRole.Veterans);
        var sw = sym.Units.Single(u => u.Role == DrillRole.Watch);
        (sv.At, sw.At, sw.Hands) = (new(1, 0), new(2, 0), 60);
        var p1 = sym.AttackPreview(sv, sw);
        (sv.At, sw.At) = (new(4, 1), new(5, 1));
        var p2 = sym.AttackPreview(sv, sw);
        Assert.Equal(p1.Loss, p2.Loss);
        Assert.Equal(p1.Shock, p2.Shock);
    }

    // ── #248: Make formation strengths and morale explainable before a fight ──

    [Fact]
    public void Issue248_Roles_CavalryTwoWayMobility_Volleys_MoraleBands_And_MeleeRules()
    {
        var drill = new TownDrill(90, 60, 1, ally: true);
        var assault = drill.Units.Single(u => u.Role == DrillRole.AssaultParty);
        var muskets = drill.Units.Single(u => u.Role == DrillRole.Muskets);
        var veterans = drill.Units.Single(u => u.Role == DrillRole.Veterans);
        var guides = drill.Units.Single(u => u.Role == DrillRole.Guides);
        var militia = drill.Units.Single(u => u.Role == DrillRole.Militia);
        var watch = drill.Units.Single(u => u.Role == DrillRole.Watch);
        var horse = drill.Units.Single(u => u.Role == DrillRole.Horse);

        // No artillery or grenade roles exist; max range is 3; guides reach 2; watch reaches 2 (not 3).
        Assert.Equal(3, drill.Units.Max(u => u.Range));
        Assert.DoesNotContain(Enum.GetNames<DrillRole>(), n => n.Contains("Artillery") || n.Contains("Grenade"));
        Assert.Equal(2, guides.Range);
        Assert.Equal(2, watch.Range);
        Assert.Equal(3, muskets.Range);
        Assert.Equal(3, militia.Range);
        Assert.Equal(1, assault.Range);
        Assert.Equal(1, veterans.Range);
        Assert.Equal(1, horse.Range);
        Assert.All(Enum.GetValues<DrillRole>(), role => Assert.False(string.IsNullOrWhiteSpace(TownDrill.RoleSummary(role))));

        // Distance 1..4 checks for AssaultParty (1), Muskets (3), Guides (2), Watch (2), Veterans (1), Horse (1), Militia (3).
        watch.At = new(5, 1);
        watch.Hands = 100;
        for (var dist = 1; dist <= 4; dist++)
        {
            var pos = new DrillCell(5 - dist, 1);
            assault.At = muskets.At = veterans.At = guides.At = pos;
            Assert.Equal(dist <= 1, drill.CanAttack(assault, watch));
            Assert.Equal(dist <= 1, drill.CanAttack(veterans, watch));
            Assert.Equal(dist <= 2, drill.CanAttack(guides, watch));
            Assert.Equal(dist <= 3, drill.CanAttack(muskets, watch));
            Assert.Equal(dist <= 2, drill.CanAttack(watch, muskets));
        }
        // Adjacent strength ranking with matched 30 hands against clear Watch: Veterans (0.70) > Watch (0.65) > Horse open (0.60) > AssaultParty (0.36) = Muskets adjacent (0.36).
        (assault.At, veterans.At, muskets.At, watch.At) = (new(4, 1), new(4, 1), new(4, 1), new(5, 1));
        Assert.True(drill.AttackPreview(veterans, watch).Loss > drill.AttackPreview(assault, watch).Loss);
        Assert.Equal(drill.AttackPreview(assault, watch).Loss, drill.AttackPreview(muskets, watch).Loss);
        muskets.At = new(3, 1); // dist 2 volley (0.50/hand) exceeds adjacent musket (0.36/hand)
        Assert.True(drill.AttackPreview(muskets, watch).Loss > drill.AttackPreview(assault, watch).Loss);

        // Cavalry AI pursues in BOTH horizontal directions (West AND East) with 3-square clear-road reach.
        var westDrill = new TownDrill(90, 30, 1, false);
        foreach (var u in westDrill.Units.Where(u => !u.Friendly && u.Role != DrillRole.Horse)) u.Morale = 0;
        var wHorse = westDrill.Units.Single(u => u.Role == DrillRole.Horse);
        var wVet = westDrill.Units.Single(u => u.Role == DrillRole.Veterans);
        wVet.At = new(0, 0);
        wHorse.At = new(5, 0);
        westDrill.Scout(wVet);
        Assert.Equal(new DrillCell(2, 0), wHorse.At);
        Assert.Equal(-1, wHorse.Facing);

        var eastDrill = new TownDrill(90, 30, 1, false);
        foreach (var u in eastDrill.Units.Where(u => !u.Friendly && u.Role != DrillRole.Horse)) u.Morale = 0;
        var eHorse = eastDrill.Units.Single(u => u.Role == DrillRole.Horse);
        var eVet = eastDrill.Units.Single(u => u.Role == DrillRole.Veterans);
        foreach (var u in eastDrill.Units.Where(u => u.Friendly && u != eVet)) u.Morale = 0;
        eVet.At = new(6, 0);
        eHorse.At = new(1, 0);
        eHorse.Facing = -1;
        eastDrill.Scout(eVet);
        Assert.Equal(new DrillCell(4, 0), eHorse.At);
        Assert.Equal(1, eHorse.Facing);

        // Ranged clear vs covered rounding, 1-hand target elimination, and zero variance across repeated runs.
        var observedClear = new HashSet<int>();
        var observedCover = new HashSet<int>();
        for (var trial = 0; trial < 5; trial++)
        {
            var clearShot = new TownDrill(90, 150, 1, false);
            var cm = clearShot.Units.Single(u => u.Role == DrillRole.Muskets);
            var cw = clearShot.Units.Single(u => u.Role == DrillRole.Watch);
            (cm.At, cm.Hands, cw.At, cw.Hands) = (new(1, 1), 100, new(4, 1), 100);
            clearShot.OrderAttack(cm, cw);
            observedClear.Add(100 - cw.Hands);

            var coverShot = new TownDrill(90, 150, 1, false);
            var gm = coverShot.Units.Single(u => u.Role == DrillRole.Muskets);
            var gw = coverShot.Units.Single(u => u.Role == DrillRole.Watch);
            (gm.At, gm.Hands, gw.At, gw.Hands) = (new(1, 3), 100, new(4, 3), 100);
            coverShot.OrderAttack(gm, gw);
            observedCover.Add(100 - gw.Hands);
        }
        Assert.Equal(new[] { 50 }, observedClear.ToArray());
        Assert.Equal(new[] { 33 }, observedCover.ToArray()); // ceil(100 * 0.50 * 0.65 = 32.5) = 33

        var oneHandDrill = new TownDrill(90, 150, 1, false);
        var om = oneHandDrill.Units.Single(u => u.Role == DrillRole.Muskets);
        var ow = oneHandDrill.Units.Single(u => u.Role == DrillRole.Watch);
        (om.At, ow.At, ow.Hands) = (new(1, 1), new(4, 1), 1);
        var oneHand = oneHandDrill.AttackPreview(om, ow);
        Assert.Equal(1, oneHand.Loss);
        Assert.Contains("eliminates target", oneHand.Detail);
        oneHandDrill.OrderAttack(om, ow);
        Assert.Equal(0, ow.Hands);
        Assert.False(ow.Routed);
        Assert.Equal("Out of action", TownDrill.MoraleBand(ow));

        // Morale bands and rout warning; steady (75) vs near-rout (1) produce identical preview AND actual attack power.
        static int ActualAttackLoss(int morale)
        {
            var d = new TownDrill(90, 60, 1, false);
            var v = d.Units.Single(u => u.Role == DrillRole.Veterans);
            var w = d.Units.Single(u => u.Role == DrillRole.Watch);
            (v.At, v.Morale, w.At, w.Hands) = (new(4, 1), morale, new(5, 1), 50);
            d.OrderAttack(v, w);
            return 50 - w.Hands;
        }
        var moraleCheck = new TownDrill(90, 60, 1, false);
        var mv = moraleCheck.Units.Single(u => u.Role == DrillRole.Veterans);
        var mw = moraleCheck.Units.Single(u => u.Role == DrillRole.Watch);
        (mv.At, mw.At, mw.Hands) = (new(4, 1), new(5, 1), 50);
        mv.Morale = 75;
        Assert.Equal("Steady", TownDrill.MoraleBand(mv));
        var strong75 = moraleCheck.AttackPreview(mv, mw).Loss;
        mv.Morale = 40;
        Assert.Equal("Shaken", TownDrill.MoraleBand(mv));
        mv.Morale = 10;
        Assert.Equal("Near rout", TownDrill.MoraleBand(mv));
        mv.Morale = 1;
        Assert.Equal(strong75, moraleCheck.AttackPreview(mv, mw).Loss);
        Assert.Equal(ActualAttackLoss(75), ActualAttackLoss(1));
        mw.Morale = 15;
        Assert.Contains("breaks target (rout)", moraleCheck.AttackPreview(mv, mw).Detail);
        mv.Morale = 0;
        Assert.Equal("Routed", TownDrill.MoraleBand(mv));

        // Matched favourable melee AND separate disadvantaged melee on Landsman vs AbleSeaman: identical deterministic outcomes, no instant-rout/beginner rule, attacker holds square with 0 self morale cost.
        var easyCareer = AtTown(garrison: 20, fort: 0, difficulty: Difficulty.Landsman);
        var stdCareer = AtTown(garrison: 20, fort: 0, difficulty: Difficulty.AbleSeaman);
        var easyBrief = easyCareer.AssaultAt(Target)!;
        var stdBrief = stdCareer.AssaultAt(Target)!;

        // 1) Favourable melee (Veterans vs 10 Watch): identical across difficulties, holds square, 0 self morale cost, discloses advance cost.
        var easyFav = new TownDrill(easyBrief.LandableCrew, easyBrief.Garrison, easyBrief.Readiness, false);
        var stdFav = new TownDrill(stdBrief.LandableCrew, stdBrief.Garrison, stdBrief.Readiness, false);
        foreach (var d in new[] { easyFav, stdFav })
        {
            var dv = d.Units.Single(u => u.Role == DrillRole.Veterans);
            var dw = d.Units.Single(u => u.Role == DrillRole.Watch);
            var dm = d.Units.Single(u => u.Role == DrillRole.Militia);
            dm.At = new(5, 3); // screened from (4,1) by wall (5,2) so only attack self-cost is observed
            (dv.At, dw.At, dw.Hands) = (new(4, 1), new(5, 1), 10);
            var beforeAt = dv.At;
            var beforeMorale = dv.Morale;
            var preview = d.AttackPreview(dv, dw);
            Assert.Contains("attacker holds square (advancing takes a separate move order; 0 self morale cost)", preview.Detail);
            d.OrderAttack(dv, dw);
            Assert.Equal(beforeAt, dv.At);
            Assert.Equal(beforeMorale, dv.Morale); // Militia screened by wall; attacker paid 0 self morale cost
        }
        Assert.Equal(easyFav.Casualties, stdFav.Casualties);
        Assert.Equal(easyFav.Units.Single(u => u.Role == DrillRole.Watch).Hands, stdFav.Units.Single(u => u.Role == DrillRole.Watch).Hands);

        // 2) Separate disadvantaged melee (3 AssaultParty vs 25 Watch): neither side instantly routs, attacker holds square with 0 self morale cost on its own attack.
        var easyDis = new TownDrill(easyBrief.LandableCrew, easyBrief.Garrison, easyBrief.Readiness, false);
        var stdDis = new TownDrill(stdBrief.LandableCrew, stdBrief.Garrison, stdBrief.Readiness, false);
        foreach (var d in new[] { easyDis, stdDis })
        {
            var da = d.Units.Single(u => u.Role == DrillRole.AssaultParty);
            var dw = d.Units.Single(u => u.Role == DrillRole.Watch);
            var dm = d.Units.Single(u => u.Role == DrillRole.Militia);
            dm.At = new(5, 3); // screened from (4,1) by wall (5,2) so defender reply does not confound self-morale check
            (da.At, da.Hands, dw.At, dw.Hands) = (new(4, 1), 3, new(5, 1), 25);
            var beforeAt = da.At;
            var beforeMorale = da.Morale;
            d.OrderAttack(da, dw);
            Assert.Equal(beforeAt, da.At);
            Assert.False(da.Routed);
            Assert.False(dw.Routed);
            Assert.Equal(beforeMorale, da.Morale); // attack itself has 0 self morale cost
            Assert.Equal(23, dw.Hands); // ceil(3 * 0.36 = 1.08) = 2 losses
        }
        Assert.Equal(easyDis.Casualties, stdDis.Casualties);
        Assert.Equal(easyDis.Units.Single(u => u.Role == DrillRole.Watch).Hands, stdDis.Units.Single(u => u.Role == DrillRole.Watch).Hands);
    }
}
