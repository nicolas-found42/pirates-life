using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

internal static partial class Program
{
    private const string Audit249 = "On The Account Boarding/Repel simulation probes for #249; PC comparison from audit 86862d1 ACN boarding rows.";
    private const string Audit251 = "On The Account standalone BladeDrill prototype (campaign Boarding/FaceOff remain command-based); rendered timing and animation clips are outside this portable probe.";
    private const string Audit252 = "On The Account Career confrontation probes for #252; PC comparison from audit 86862d1 ACN confrontation rows.";
    private const string Audit253 = "On The Account Career guarded-crossing probes for #253; PC comparison from audit 86862d1 ACN infiltration rows.";

    private static void ActionAudit249To253()
    {
        Probe249LiveBackdropAndBoundaries();
        Probe251BladePrototype();
        Probe252ConfrontationsAndEndings();
        Probe253GuardedCrossing();
    }

    private static void Probe249LiveBackdropAndBoundaries()
    {
        // ACN-151: live headcounts, reserve and cumulative casualties conserve starting crews, stay stable while idle,
        // and match final BoardingResult totals (no concurrent real-time duel backdrop attrition).
        var scene = new Boarding(Grapple, Tuning with { RoundsToWin = 5 }, 7);
        var idleStable = Enumerable.Range(0, 10).All(_ =>
            scene.Now is not null && scene.Across == 0 && scene.Reserve == 90 && scene.TheirMen == 60 &&
            scene.YourLosses == 0 && scene.TheirLosses == 0);
        scene.Choose("broadside");
        scene.Choose("most");
        var conservedAfterRush = scene.Across + scene.Reserve + scene.YourLosses == scene.StartingYours &&
            scene.TheirMen + scene.TheirLosses == scene.StartingTheirs &&
            scene.Now!.Story.Contains($"{scene.Across} across", StringComparison.Ordinal) &&
            scene.Now.Story.Contains($"{scene.Reserve} held back", StringComparison.Ordinal) &&
            scene.Now.Story.Contains($"{scene.TheirMen} defending", StringComparison.Ordinal);
        var idleMidFight = (scene.Across, scene.Reserve, scene.TheirMen, scene.YourLosses, scene.TheirLosses);
        var stillStable = Enumerable.Range(0, 10).All(_ =>
            (scene.Across, scene.Reserve, scene.TheirMen, scene.YourLosses, scene.TheirLosses) == idleMidFight);
        scene.Choose("reserve");
        var conservedAfterReserve = scene.Reserve == 0 &&
            scene.Across + scene.Reserve + scene.YourLosses == scene.StartingYours &&
            scene.TheirMen + scene.TheirLosses == scene.StartingTheirs;
        while (scene.Now is not null) scene.Choose("press");
        var matchesResult = scene.Result is { } res &&
            res.YourLosses == scene.YourLosses && res.TheirLosses == scene.TheirLosses &&
            scene.Across + scene.Reserve + res.YourLosses == scene.StartingYours &&
            scene.TheirMen + res.TheirLosses == scene.StartingTheirs;

        Measure(151, "boarding.live-concurrent-backdrop-attrition", !idleStable || !stillStable, true, false,
            Audit249 + " PC shows concurrent fighting backdrop with live attrition; On the Account computes casualties strictly per resolved round.");
        Control(151, "boarding.live-counts-reserve-and-casualties-conserved",
            idleStable && stillStable && conservedAfterRush && conservedAfterReserve && matchesResult, true,
            Audit249 + " Verifies live across, reserve, defender and cumulative casualty readouts match final BoardingResult.");

        // Exact 30% cover boundary vs one hand below (ACN-075 supplement): 10 hands -> 2/3 commits 7, holds 3 (exact 30%); 7 hands -> 2/3 commits 5, holds 2 (1 below 3).
        var atExact30 = new Boarding(Grapple with { Yours = Deckhands with { Crew = 10 }, Theirs = Deckhands with { Crew = 10 } }, Tuning with { RoundsToWin = 5 }, 7);
        atExact30.Choose("bow");
        atExact30.Choose("most");
        var oneBelow30 = new Boarding(Grapple with { Yours = Deckhands with { Crew = 7 }, Theirs = Deckhands with { Crew = 10 } }, Tuning with { RoundsToWin = 5 }, 7);
        oneBelow30.Choose("bow");
        oneBelow30.Choose("most");
        Control(75, "boarding.exact-thirty-percent-threshold-and-one-below",
            new[] { atExact30.Reserve == 3 && atExact30.CoverRequired == 3 && atExact30.IsCovered && Chance(atExact30, "withdraw") == 1,
                    oneBelow30.Reserve == 2 && oneBelow30.CoverRequired == 3 && !oneBelow30.IsCovered && Chance(oneBelow30, "withdraw") < 1 },
            new[] { true, true }, Audit249);
    }

    private static void Probe251BladePrototype()
    {
        // ACN-139: deterministic seeded prop placement (indices 2..16), variation across seeds, cleared in Tavern/Garden.
        var deckA1 = new BladeDrill(seed: 7, venue: BladeVenue.Deck);
        var deckA2 = new BladeDrill(seed: 7, venue: BladeVenue.Deck);
        var deckB = new BladeDrill(seed: 19, venue: BladeVenue.Deck);
        var tavern = new BladeDrill(seed: 7, venue: BladeVenue.Tavern);
        var garden = new BladeDrill(seed: 7, venue: BladeVenue.Garden);
        var reproducible = deckA1.Props.SequenceEqual(deckA2.Props);
        var variesAcrossSeeds = !deckA1.Props.SequenceEqual(deckB.Props);
        var placedInRange = deckA1.Props[0] == DeckProp.None && deckA1.Props[1] == DeckProp.None &&
            deckA1.Props.Skip(2).Any(p => p == DeckProp.Gaff) && deckA1.Props.Skip(2).Any(p => p == DeckProp.Bucket);
        var clearedOffDeck = tavern.Props.All(p => p == DeckProp.None) && garden.Props.All(p => p == DeckProp.None);
        Control(139, "blade.seeded-prop-placement-and-venue-clearing",
            reproducible && variesAcrossSeeds && placedInRange && clearedOffDeck, true, Audit251);

        // ACN-140: Gaff strike supports HighChop and LowSlash, adds +25 advantage on hit, and consumes once on BOTH hit and miss.
        var gaffHitHigh = new BladeDrill(seed: 7);
        gaffHitHigh.SetProp(gaffHitHigh.Slot, DeckProp.Gaff);
        var highBeat = gaffHitHigh.Act(BladeMove.HighChop);
        var gaffMissLow = new BladeDrill(seed: 7);
        gaffMissLow.SetProp(gaffMissLow.Slot, DeckProp.Gaff);
        var lowMissBeat = gaffMissLow.Act(BladeMove.LowSlash, forcePropMiss: true);
        Control(140, "blade.gaff-high-low-and-single-use",
            highBeat.Kind == BladeOutcomeKind.PropHit && highBeat.AdvantageDelta == 25 && highBeat.PropConsumed == DeckProp.Gaff &&
            gaffHitHigh.Props[BladeDrill.CenterSlot] == DeckProp.None &&
            lowMissBeat.Kind == BladeOutcomeKind.PropMiss && lowMissBeat.PropConsumed == DeckProp.Gaff &&
            gaffMissLow.Props[BladeDrill.CenterSlot] == DeckProp.None, true, Audit251);

        // ACN-141: Bucket throw (HighChop) and kick (LowSlash), +25 advantage on hit, single consumption on BOTH hit and miss.
        var bucketHitLow = new BladeDrill(seed: 7);
        bucketHitLow.SetProp(bucketHitLow.Slot, DeckProp.Bucket);
        var kickBeat = bucketHitLow.Act(BladeMove.LowSlash);
        var bucketMissHigh = new BladeDrill(seed: 7);
        bucketMissHigh.SetProp(bucketMissHigh.Slot, DeckProp.Bucket);
        var throwMissBeat = bucketMissHigh.Act(BladeMove.HighChop, forcePropMiss: true);
        Control(141, "blade.bucket-throw-kick-and-single-use",
            kickBeat.Kind == BladeOutcomeKind.PropHit && kickBeat.AdvantageDelta == 25 && kickBeat.PropConsumed == DeckProp.Bucket &&
            bucketHitLow.Props[BladeDrill.CenterSlot] == DeckProp.None &&
            throwMissBeat.Kind == BladeOutcomeKind.PropMiss && throwMissBeat.PropConsumed == DeckProp.Bucket &&
            bucketMissHigh.Props[BladeDrill.CenterSlot] == DeckProp.None, true, Audit251);

        // ACN-142: Early Jump vs LowSlash converts to RopeCounter above Landsman; mid-window only evades; Landsman stays defensive.
        var rope = new BladeDrill(seed: 7, difficulty: Difficulty.AbleSeaman);
        rope.StageOpponent(BladeMove.LowSlash, 0.25);
        var ropeBeat = rope.Act(BladeMove.Jump);
        var evadeJump = new BladeDrill(seed: 7, difficulty: Difficulty.AbleSeaman);
        evadeJump.StageOpponent(BladeMove.LowSlash, 0.50);
        var evadeJumpBeat = evadeJump.Act(BladeMove.Jump);
        var easyJump = new BladeDrill(seed: 7, difficulty: Difficulty.Landsman);
        easyJump.StageOpponent(BladeMove.LowSlash, 0.25);
        var easyJumpBeat = easyJump.Act(BladeMove.Jump);
        Control(142, "blade.rope-counter-vs-evade-and-landsman",
            ropeBeat.Kind == BladeOutcomeKind.RopeCounter && ropeBeat.PositionDelta > 0 &&
            evadeJumpBeat.Kind == BladeOutcomeKind.Evade && evadeJumpBeat.PositionDelta == 0 &&
            easyJumpBeat.Kind == BladeOutcomeKind.Evade, true, Audit251);

        // ACN-143: Early Duck vs HighChop converts to DodgeCounter above Landsman; mid-window only evades; Landsman stays defensive.
        var dodge = new BladeDrill(seed: 7, difficulty: Difficulty.AbleSeaman);
        dodge.StageOpponent(BladeMove.HighChop, 0.25);
        var dodgeBeat = dodge.Act(BladeMove.Duck);
        var evadeDuck = new BladeDrill(seed: 7, difficulty: Difficulty.AbleSeaman);
        evadeDuck.StageOpponent(BladeMove.HighChop, 0.50);
        var evadeDuckBeat = evadeDuck.Act(BladeMove.Duck);
        var easyDuck = new BladeDrill(seed: 7, difficulty: Difficulty.Landsman);
        easyDuck.StageOpponent(BladeMove.HighChop, 0.25);
        var easyDuckBeat = easyDuck.Act(BladeMove.Duck);
        Control(143, "blade.dodge-counter-vs-evade-and-landsman",
            dodgeBeat.Kind == BladeOutcomeKind.DodgeCounter && dodgeBeat.PositionDelta > 0 &&
            evadeDuckBeat.Kind == BladeOutcomeKind.Evade && evadeDuckBeat.PositionDelta == 0 &&
            easyDuckBeat.Kind == BladeOutcomeKind.Evade, true, Audit251);

        // ACN-144: Stair footing recovery ignores input with explicit feedback and unlocks immediately on the next legal order.
        var stairs = new BladeDrill(seed: 7, difficulty: Difficulty.AbleSeaman);
        stairs.MoveToSlot(4, triggerStairRecovery: true);
        var startedOnStairs = stairs.Footing == DeckFooting.Stairs;
        var duringRecovery = stairs.Act(BladeMove.Thrust);
        var afterRecovery = stairs.Act(BladeMove.Thrust);
        Control(144, "blade.stair-footing-recovery-and-unlock",
            startedOnStairs &&
            duringRecovery.Kind == BladeOutcomeKind.RecoveryIgnored && duringRecovery.PositionDelta == 0 &&
            afterRecovery.Kind == BladeOutcomeKind.Hit && afterRecovery.PositionDelta == 5 &&
            stairs.Footing == DeckFooting.Clear, true, Audit251);
    }

    private static void Probe252ConfrontationsAndEndings()
    {
        // ACN-145: Two distinct boardable hulls and day/dusk/night/storm light produce distinct Venue/HullClass/Light cues
        // while keeping the unified command boarding scene without 3D deck stage cameras.
        Boarding GrappleAt(string shipKind, double? hour, bool dusk = false, bool storm = false)
        {
            var career = new Career(GameData.Rules, 7);
            if (career.State.InPort is not null) Require(career.LeavePort());
            career.State.Peace = double.MaxValue;
            var vessel = career.State.Vessels.First(v => v.Trade == Trade.Merchant && v.Nation == Nation.England);
            vessel.Kind = shipKind;
            MakeNearby(career, vessel, new Vec2(-10472, -360), "nevis");
            var foe = career.World.Find(vessel.Ship)!;
            foe.Fit(crew: 80);
            var targetHour = dusk
                ? 1 - career.World.Weather!.NightShare + career.World.Weather.Tuning.DuskShare * 0.40
                : hour!.Value;
            career.Step(new Command.SetHour(targetHour));
            if (storm)
            {
                career.Step(new Command.Brew(career.Player.Position, 420, 600));
                if (career.World.Weather?.Storm is { } s) s.Age = 20;
            }
            career.Step(new Command.CutClock(true), new Command.Engage(foe.Id, WithGunfire: false));
            foe.MoveTo(career.Player.Position + new Vec2(1, 0), career.Player.Heading, 0);
            career.Step();
            return career.Scene as Boarding ?? throw new InvalidOperationException($"Expected Boarding for {shipKind} at hour {targetHour}.");
        }

        var sloopDay = GrappleAt("sloop", 0.50);
        var galleonDusk = GrappleAt("war_galleon", null, dusk: true);
        var galleonNight = GrappleAt("war_galleon", 0.94);
        var sloopStorm = GrappleAt("sloop", 0.50, storm: true);
        Measure(145, "confrontation.separate-3d-deck-stages", false, true, false,
            Audit252 + " On the Account uses one command boarding sheet across hulls rather than separate 3D deck cameras.");
        Control(145, "confrontation.hull-and-light-venue-cues",
            sloopDay.HullClass != galleonDusk.HullClass &&
            sloopDay.Light == "Daylight" && galleonDusk.Light == "Dusk" &&
            galleonNight.Light == "Night" && sloopStorm.Light == "Storm squall" &&
            Choice(sloopDay, "surprise").Closed is not null &&
            Choice(galleonDusk, "surprise").Closed is not null &&
            Choice(galleonNight, "surprise").Closed is null &&
            Choice(sloopStorm, "surprise").Closed is null, true, Audit252);

        // ACN-149: Small-garrison (<=12) landward gate demand opens "The keeper at the gate" with odds-quoted demand reaching Set terms -> LastTownVictory,
        // without launching a rampart fencing finale.
        var gateWin = AtTown(garrison: 6, fort: 35, seed: 7);
        Require(gateWin.MarchOnTown(GateWalk(gateWin), Target));
        var heading = gateWin.Scene!.Now!.Heading;
        var hasOdds = Choice(gateWin.Scene, "demand-watch").Chance is > 0 and <= 1;
        gateWin.Choose("demand-watch");
        var reachedTerms = gateWin.Scene?.Now?.Heading == "Set terms";
        if (reachedTerms) gateWin.Choose("ransom");
        var gateLeave = AtTown(garrison: 12, fort: 35, seed: 7);
        Require(gateLeave.MarchOnTown(GateWalk(gateLeave), Target));
        gateLeave.Choose("leave");
        Measure(149, "confrontation.rampart-duel-sequence", false, true, false,
            Audit252 + " Small-garrison landward assault resolves via gate demand rather than a 3D rampart duel.");
        Control(149, "confrontation.small-garrison-gate-demand-and-aftermath",
            heading == "The keeper at the gate" && hasOdds && reachedTerms &&
            gateWin.LastTownVictory is not null && gateLeave.Scene is null && gateLeave.CanSave, true, Audit252);

        // ACN-150: Captain attire/kit summary distinguishes basic vs upgraded gear in the same scene, selects the actual opponent portrait,
        // and supplies an explicit fallback when no opponent portrait exists.
        var attireCareer = new Career(GameData.Rules, 7);
        if (attireCareer.State.InPort is not null) Require(attireCareer.LeavePort());
        attireCareer.State.Peace = double.MaxValue;
        var targetVessel = attireCareer.State.Vessels.First(v => v.Trade == Trade.Merchant && v.Nation == Nation.England);
        MakeNearby(attireCareer, targetVessel, new Vec2(-10472, -360), "nevis");
        var oppShip = attireCareer.World.Find(targetVessel.Ship)!;
        oppShip.Fit(crew: 80);
        attireCareer.Step(new Command.CutClock(true), new Command.Engage(oppShip.Id, WithGunfire: false));
        oppShip.MoveTo(attireCareer.Player.Position + new Vec2(1, 0), attireCareer.Player.Heading, 0);
        attireCareer.Step();
        var activeBoard = (Boarding)attireCareer.Scene!;
        var basicBrief = attireCareer.ConfrontationSummary(activeBoard);
        attireCareer.State.Equipment[Gear.Sword] = 2;
        attireCareer.State.Equipment[Gear.Armor] = 2;
        var upgradedBrief = attireCareer.ConfrontationSummary(activeBoard);
        var fallbackCareer = AtTown();
        var fallbackBrief = fallbackCareer.ConfrontationSummary(new Boarding(Grapple, Tuning, 7));
        Measure(150, "confrontation.3d-captain-attire-model", false, true, false,
            Audit252 + " On the Account renders 2D opponent portraits and captain kit summaries rather than 3D captain models.");
        Control(150, "confrontation.kit-distinction-and-portrait-fallback",
            !basicBrief.HasUpgradedKit && upgradedBrief.HasUpgradedKit &&
            basicBrief.KitSummary != upgradedBrief.KitSummary &&
            basicBrief.PortraitKey is not null && basicBrief.PortraitKey == upgradedBrief.PortraitKey &&
            fallbackBrief.PortraitKey is null && fallbackBrief.PortraitCaption.Contains("No opponent portrait", StringComparison.Ordinal),
            true, Audit252);

        // ACN-152: Both Capture and Surrender (Yielded) reach Spoils once with outcome preserved and Loss == null.
        (bool ReachedSpoils, bool SingleCommit, string? Outcome) RunVictory(bool surrender)
        {
            for (ulong s = 1; s <= 40; s++)
            {
                var c = new Career(GameData.Rules, s);
                if (c.State.InPort is not null) Require(c.LeavePort());
                c.State.Peace = double.MaxValue;
                c.State.Renown.Fear = surrender ? 95 : 0;
                c.State.Renown.Word = 10;
                var v = c.State.Vessels.First(x => x.Trade == Trade.Merchant && x.Nation == Nation.England);
                v.Hunting = true;
                MakeNearby(c, v, new Vec2(-10472, -360), "nevis");
                var foe = c.World.Find(v.Ship)!;
                c.Player.Fit(crew: 75);
                foe.Fit(crew: surrender ? 30 : 35);
                c.Step(new Command.CutClock(true), new Command.Engage(foe.Id, WithGunfire: false));
                foe.MoveTo(c.Player.Position + new Vec2(1, 0), c.Player.Heading, 0);
                c.Step();
                if (c.Scene is not Boarding board) continue;
                if (surrender)
                {
                    c.Choose("demand");
                    if (board.Result?.End != BoardingEnd.Yielded) continue;
                }
                else
                {
                    c.Choose("broadside");
                    c.Choose("most");
                    while (c.Scene is Boarding) c.Choose("press");
                    if (board.Result?.End != BoardingEnd.Captured) continue;
                }
                var prizesAfter = c.State.Deeds.Prizes;
                c.Choose("press"); // no-op once scene closed
                return (c.Spoils is not null && c.Loss is null, c.State.Deeds.Prizes == prizesAfter, c.Spoils?.Outcome);
            }
            throw new InvalidOperationException($"Could not stage {(surrender ? "surrender" : "capture")} victory.");
        }

        var cap = RunVictory(surrender: false);
        var yld = RunVictory(surrender: true);
        Measure(152, "confrontation.staged-3d-victory-camera", false, true, false,
            Audit252 + " On the Account transitions to Spoils/PrizeSheet with outcome summary rather than a 3D victory camera clip.");
        Control(152, "confrontation.capture-and-surrender-reach-prize-handling",
            cap.ReachedSpoils && cap.SingleCommit && cap.Outcome is not null &&
            yld.ReachedSpoils && yld.SingleCommit && yld.Outcome is not null, true, Audit252);

        // ACN-153: Thrown back (with >=30% reserve) keeps the flagship (Loss == null, GrappleRest > 0),
        // whereas ShipLost (uncovered) commits defeat to Captivity/Loss.
        (bool ThrownBackKeptShip, bool ShipLostDefeated) RunDefeats()
        {
            var thrownBackOk = false;
            var shipLostOk = false;
            for (ulong s = 1; s <= 60 && (!thrownBackOk || !shipLostOk); s++)
            {
                foreach (var commit in new[] { "third", "all" })
                {
                    if (commit == "third" && thrownBackOk) continue;
                    if (commit == "all" && shipLostOk) continue;
                    var c = new Career(GameData.Rules, s);
                    if (c.State.InPort is not null) Require(c.LeavePort());
                    c.State.Peace = double.MaxValue;
                    var v = c.State.Vessels.First(x => x.Trade == Trade.Warship && x.Nation == Nation.Spain);
                    MakeNearby(c, v, new Vec2(-10472, -360), "nevis");
                    var foe = c.World.Find(v.Ship)!;
                    c.Player.Fit(crew: 12);
                    foe.Fit(crew: 160);
                    c.Step(new Command.CutClock(true), new Command.Engage(foe.Id, WithGunfire: false));
                    foe.MoveTo(c.Player.Position + new Vec2(1, 0), c.Player.Heading, 0);
                    c.Step();
                    if (c.Scene is not Boarding board) continue;
                    c.Choose("broadside");
                    c.Choose(commit);
                    while (c.Scene == board) c.Choose("press");
                    if (commit == "third" && board.Result?.End == BoardingEnd.ThrownBack)
                        thrownBackOk = c.AtSea && c.Loss is null && c.Scene is null && c.State.GrappleRest > 0;
                    if (commit == "all" && board.Result?.End == BoardingEnd.ShipLost)
                        shipLostOk = (c.Scene is Decision || c.Loss is not null) && c.Spoils is null;
                }
            }
            return (thrownBackOk, shipLostOk);
        }

        var defeats = RunDefeats();
        Measure(153, "confrontation.staged-3d-defeat-camera", false, true, false,
            Audit252 + " On the Account separates ThrownBack parting from ShipLost captivity/LossSheet rather than playing a 3D defeat camera clip.");
        Control(153, "confrontation.thrown-back-versus-ship-lost",
            defeats.ThrownBackKeptShip && defeats.ShipLostDefeated, true, Audit252);
    }

    private static void Probe253GuardedCrossing()
    {
        // ACN-102: No hay-bale hide/emerge state during crossing; post-arrest WaitForRelief is the documented delay-and-escape option.
        var caught = CoverOutcome(ShoreCover.Fisherman, ShoreWatch.Night, caught: true);
        var hasHidePassage = Enum.GetNames<ShorePassage>().Any(n => n.Contains("Hide", StringComparison.OrdinalIgnoreCase));
        var reliefImproves = caught.EscapeChance(EscapePassage.WaitForRelief) > caught.EscapeChance(EscapePassage.Quay);
        Measure(102, "cover.hay-concealment-breaks-pursuit", hasHidePassage, true, false,
            Audit253 + " Planning crossing has no hay-bale hide state; WaitForRelief (+14%, +6h) is offered after arrest.");
        Control(102, "cover.post-arrest-relief-evasion-option", reliefImproves, true, Audit253);

        // ACN-103: No climbable-wall traversal; BackLane is the documented lower-exposure alternate route.
        var hasWallPassage = Enum.GetNames<ShorePassage>().Any(n => n.Contains("Wall", StringComparison.OrdinalIgnoreCase));
        var planner = AtTown(80, 10, hostile: true);
        var quayNight = Cover(planner, ShoreCover.Merchant, ShoreWatch.Night, passage: ShorePassage.Quay);
        var laneNight = Cover(planner, ShoreCover.Merchant, ShoreWatch.Night, passage: ShorePassage.BackLane);
        Measure(103, "cover.climbable-wall-shortcut", hasWallPassage, true, false,
            Audit253 + " Planning crossing uses Quay vs BackLane rather than climbable walls.");
        Control(103, "cover.back-lane-reduces-night-exposure-for-six-hours",
            Math.Abs((quayNight.Exposure - laneNight.Exposure) - .11) < 1e-8 && Math.Abs((laneNight.Delay - quayNight.Delay) * 24 - 6) < 1e-8,
            true, Audit253);

        // ACN-104: No rear-knockout guard removal; town garrison is unchanged across both successful crossing and arrest.
        var entered = CoverOutcome(ShoreCover.Merchant, ShoreWatch.Night, caught: false);
        var baselineGarrison = AtTown(hostile: true).State.Ports[Target].Garrison;
        var garrisonUnchanged = entered.State.Ports[Target].Garrison == baselineGarrison &&
            caught.State.Ports[Target].Garrison == baselineGarrison;
        Measure(104, "cover.rear-knockout-removes-guard", !garrisonUnchanged, true, false,
            Audit253 + " Planning crossing has no sentry knockout action; garrison headcount is unchanged on entry or arrest.");
        Control(104, "cover.garrison-preserved-across-crossing", garrisonUnchanged, true, Audit253);

        // ACN-109: Planning-sheet guidance (non-colour risk band, day/night delta, commit/discovery rules) instead of cycling timed hints.
        var envoyGuide = planner.DescribeCover(ShoreCover.Envoy, ShoreWatch.Night, ShoreBribe.None, ShorePassage.BackLane)!;
        var merchGuide = planner.DescribeCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None, ShorePassage.Quay)!;
        Measure(109, "cover.timed-cycling-stealth-hints", false, true, false,
            Audit253 + " Guidance stays readable on the planning sheet (plus dismissible first-voyage Coach cue) instead of cycling timed tutorial slots.");
        Control(109, "cover.planning-guidance-and-envoy-standing-delta",
            envoyGuide.RiskBand is "LOW" or "MODERATE" or "HIGH" or "SEVERE" &&
            envoyGuide.RoutePreview.Contains("−11 pts at night", StringComparison.Ordinal) &&
            merchGuide.RoutePreview.Contains("−6 pts by day", StringComparison.Ordinal) &&
            envoyGuide.DiscoveryRule.Contains("−8 standing", StringComparison.Ordinal) &&
            merchGuide.DiscoveryRule.Contains("−4 standing", StringComparison.Ordinal), true, Audit253);

        // ACN-110: Explicit non-colour [Open]/[Closed] destination access per guise plus [Exit] instruction instead of 3D directional arrows.
        var envoyDoors = Career.CoverDoors(ShoreCover.Envoy);
        var merchDoors = Career.CoverDoors(ShoreCover.Merchant);
        var fishDoors = Career.CoverDoors(ShoreCover.Fisherman);
        Measure(110, "cover.in-world-directional-arrows", false, true, false,
            Audit253 + " Permitted destinations and exit are indicated via text [Open]/[Closed]/[Exit] markers rather than 3D arrows.");
        Control(110, "cover.non-colour-destination-access-and-exit-signage",
            envoyDoors.Single(d => d.Place == "Governor").Open && !envoyDoors.Single(d => d.Place == "Tavern").Open &&
            merchDoors.Single(d => d.Place == "Merchant").Open && merchDoors.Single(d => d.Place == "Tavern").Open && !merchDoors.Single(d => d.Place == "Governor").Open &&
            fishDoors.Single(d => d.Place == "Tavern").Open && fishDoors.Single(d => d.Place == "Harbour pilot").Open && !fishDoors.Single(d => d.Place == "Governor").Open &&
            envoyGuide.ExitHint.Contains("[Exit]", StringComparison.Ordinal), true, Audit253);
    }
}
