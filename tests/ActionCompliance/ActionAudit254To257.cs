using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

internal static partial class Program
{
    private const string Audit254 = "Deterministic Cover, Harbour Arrest, and Ship-Loss Captivity probes for #254 (ACN-114..ACN-118).";
    private const string DanceAudit = "Deterministic DanceRehearsal beat-clock, cue-offset, directional-step, flourish, streak, and penalty probes for #255 (ACN-123..ACN-132). Live rendered-frame timestamping and audio sync remain separate coordinator checks.";
    private const string Audit257 = "Deterministic Fugitive bounty, third-port pending delivery, release Word/hold-cap, and full-roster probes for #257 (ACN-156..ACN-161).";

    private static void ActionAudit254To257()
    {
        Audit254CoverAndPrison();
        Audit255DanceAndRehearsal();
        Audit257FugitiveSettlements();
    }

    private static void Audit254CoverAndPrison()
    {
        // ACN-116: clear hold-space and port-stock stops under merchant cover without charging.
        var fullHold = CoverOutcome(ShoreCover.Merchant, ShoreWatch.Daylight, false);
        fullHold.Company.Cargo[Good.Sugar] += fullHold.Room;
        var purseBeforeFull = fullHold.Purse;
        var fullBlocked = !fullHold.BuyCoverProvisions().Done && fullHold.QuoteCoverProvisions()?.Blocked is not null
            && Math.Abs(fullHold.Purse - purseBeforeFull) < 1e-8;

        var emptyStock = CoverOutcome(ShoreCover.Merchant, ShoreWatch.Daylight, false);
        emptyStock.State.Ports[Target].Stores[Good.Provisions] = 0;
        var purseBeforeEmpty = emptyStock.Purse;
        var stockBlocked = !emptyStock.BuyCoverProvisions().Done && emptyStock.QuoteCoverProvisions()?.Blocked is not null
            && Math.Abs(emptyStock.Purse - purseBeforeEmpty) < 1e-8;

        Control(116, "cover.stock-and-hold-stops", fullBlocked && stockBlocked, true, Audit254);

        // ACN-117: wound penalty (-16 pts) on otherwise identical harbour arrest and [0.05, 0.95] clamp.
        Career? unwounded = null;
        Career? wounded = null;
        for (ulong seed = 1; seed <= 120; seed++)
        {
            var a = AtTown(seed: seed, hostile: true);
            a.EnterUnderCover(ShoreCover.Envoy, ShoreWatch.Daylight, ShoreBribe.None);
            var b = AtTown(seed: seed, hostile: true);
            b.State.Wound = 10;
            b.EnterUnderCover(ShoreCover.Envoy, ShoreWatch.Daylight, ShoreBribe.None);
            if (a.ArrestAshore is not null && b.ArrestAshore is not null)
            {
                (unwounded, wounded) = (a, b);
                break;
            }
        }
        if (unwounded is null || wounded is null)
            throw new InvalidOperationException("No matched wounded/unwounded harbour arrest seed found.");

        var woundDelta = Math.Round(unwounded.EscapeChance(EscapePassage.Quay) - wounded.EscapeChance(EscapePassage.Quay), 2);
        var waitDelta = Math.Round(wounded.EscapeChance(EscapePassage.WaitForRelief) - wounded.EscapeChance(EscapePassage.Quay), 2);
        var boundsOk = wounded.EscapeChance(EscapePassage.Quay) >= .05 && unwounded.EscapeChance(EscapePassage.WaitForRelief) <= .95;
        Control(117, "arrest.wound-penalty-and-bounds", new[] { woundDelta, waitDelta, boundsOk ? 1.0 : 0.0 },
            new[] { .16, .14, 1.0 }, Audit254);

        // ACN-118: lockpick tiers (0/1/2 -> +0/+13/+26 pts & 60/48/36 nominal days), difficulty, 95% cap, and <=240d boundary including ransom guard.
        var tier0 = PrisonWith(seed: 1, lockpicks: 0, difficulty: Difficulty.AbleSeaman);
        var tier1 = PrisonWith(seed: 1, lockpicks: 1, difficulty: Difficulty.AbleSeaman);
        var tier2 = PrisonWith(seed: 1, lockpicks: 2, difficulty: Difficulty.AbleSeaman);
        var terror = PrisonWith(seed: 1, lockpicks: 0, difficulty: Difficulty.Terror);
        var oddsOk = Math.Abs(Chance(tier1.Scene!, "escape") - Chance(tier0.Scene!, "escape") - .13) < 1e-8
            && Math.Abs(Chance(tier2.Scene!, "escape") - Chance(tier0.Scene!, "escape") - .26) < 1e-8
            && Chance(terror.Scene!, "escape") < Chance(tier0.Scene!, "escape");
        var waitsOk = Choice(tier0.Scene!, "escape").Detail.StartsWith("60 days", StringComparison.Ordinal)
            && Choice(tier1.Scene!, "escape").Detail.StartsWith("48 days", StringComparison.Ordinal)
            && Choice(tier2.Scene!, "escape").Detail.StartsWith("36 days", StringComparison.Ordinal);

        var capSeen = false;
        var ransomGuardedAtBoundary = false;
        for (ulong seed = 1; seed <= 60; seed++)
        {
            var probe = PrisonWith(seed, lockpicks: 2, difficulty: Difficulty.AbleSeaman);
            var start = probe.Day;
            while (probe.Scene is { } scene)
            {
                var esc = Choice(scene, "escape");
                if (esc.Chance is { } c && Math.Abs(c - .95) < 1e-8) capSeen = true;
                probe.Choose(esc.Closed is null ? "escape" : "wait");
            }
            if (probe.Day - start > 240.0001)
                throw new InvalidOperationException("Ship-loss confinement exceeded 240 days.");
        }
        for (ulong seed = 1; seed <= 80 && !ransomGuardedAtBoundary; seed++)
        {
            var probe = PrisonWith(seed, lockpicks: 0, difficulty: Difficulty.Terror);
            probe.Company.Fortune = 5000;
            var start = probe.Day;
            while (probe.Scene is { } scene)
            {
                var esc = Choice(scene, "escape");
                if (esc.Closed is not null)
                {
                    ransomGuardedAtBoundary |= Choice(scene, "ransom").Closed is not null;
                    probe.Choose("wait");
                }
                else probe.Choose("escape");
            }
            if (probe.Day - start > 240.0001)
                throw new InvalidOperationException("Ship-loss confinement exceeded 240 days.");
        }
        Control(118, "prison.lockpick-tiers-difficulty-and-240-cap",
            new[] { oddsOk, waitsOk, capSeen, ransomGuardedAtBoundary },
            new[] { true, true, true, true }, Audit254);
    }

    private static Career PrisonWith(ulong seed, int lockpicks, Difficulty difficulty)
    {
        var career = new Career(GameData.Rules, seed);
        career.State.Difficulty = difficulty;
        if (lockpicks > 0) career.State.Equipment[Gear.Lockpicks] = lockpicks;
        career.Pass(10);
        Require(career.LeavePort());
        career.State.Standing[Nation.Spain] = -60;
        var captor = career.State.Vessels.First(v => v is { Trade: Trade.Warship, Nation: Nation.Spain });
        MakeNearby(career, captor, new Vec2(300, -300), "santiago");
        career.Defeated(career.World.Find(captor.Ship), sunk: false);
        if (career.Scene?.Title != "Taken prisoner")
            throw new InvalidOperationException("Expected Taken prisoner scene.");
        return career;
    }

    private static void Audit255DanceAndRehearsal()
    {
        // ACN-123: three- and four-beat meter residue counts across levels 0-4 (0/3, 1/4, 2/5, 3/6, 4/7).
        var fourBeatResidues = Enumerable.Range(0, 5)
            .Select(level => Enumerable.Range(0, level + 3).Count(roll => DanceRehearsal.MeterForResidue(level, roll) == 4))
            .ToArray();
        var threeBeat = new DanceRehearsal(Difficulty.Landsman, seed: 7, firstPlay: true, meterOverride: 3);
        var fourBeat = new DanceRehearsal(Difficulty.SeaDog, seed: 7, firstPlay: true, meterOverride: 4);
        Measure(123, "dance.three-and-four-beat-meter",
            fourBeatResidues.Concat([threeBeat.Meter, fourBeat.Meter]).ToArray(),
            new[] { 0, 1, 2, 3, 4, 3, 4 },
            new[] { 0, 1, 2, 3, 4, 3, 4 }, DanceAudit);

        // ACN-124: original cue track inventory (7 three-beat, 5 four-beat), cue-offset beat clock, and muted input window agreement.
        var offsetsExact = Enumerable.Range(0, threeBeat.Steps.Length)
            .All(i => Math.Abs((threeBeat.CueOffsets[i + 1] - threeBeat.CueOffsets[i]) - threeBeat.Track.BeatSeconds) < 1e-5);
        var inTime = new DanceRehearsal(Difficulty.Landsman, seed: 11, firstPlay: true, meterOverride: 3);
        inTime.Advance(inTime.Track.BeatSeconds * 0.10);
        var hit = inTime.Submit(inTime.CurrentExpectedStep);
        var late = new DanceRehearsal(Difficulty.Landsman, seed: 11, firstPlay: true, meterOverride: 3);
        var expired = late.Advance(late.Track.BeatSeconds + 0.02);
        Control(124, "dance.cue-offsets-and-muted-window",
            DanceRehearsal.ThreeBeatTracks.Length == 7 && DanceRehearsal.FourBeatTracks.Length == 5
            && offsetsExact && hit is { Verdict: StepVerdict.Flourish } && expired.Count == 1 && expired[0].Verdict == StepVerdict.Miss,
            true, DanceAudit);

        // ACN-125, ACN-126, ACN-127: forward/back, lateral left/right, and circling left/right cues + directional mistake feedback.
        bool ExerciseDirectionPair(DanceStep firstStep, DanceStep secondStep)
        {
            var seenFirst = false;
            var seenSecond = false;
            var mismatchClear = false;
            for (ulong seed = 1; seed <= 30 && !(seenFirst && seenSecond && mismatchClear); seed++)
            {
                var d = new DanceRehearsal(Difficulty.SeaDog, seed, firstPlay: true);
                while (!d.Finished)
                {
                    var expected = d.CurrentExpectedStep;
                    if (expected == firstStep || expected == secondStep)
                    {
                        if (!mismatchClear)
                        {
                            var wrong = expected == firstStep ? secondStep : firstStep;
                            d.Advance(d.CurrentBeatDuration * 0.10);
                            var probe = d.Submit(wrong);
                            mismatchClear = probe is null
                                && d.LastFeedback.Contains(DanceRehearsal.StepLabel(wrong), StringComparison.Ordinal)
                                && d.LastFeedback.Contains(DanceRehearsal.StepLabel(expected), StringComparison.Ordinal);
                            var recovered = d.Submit(expected);
                            if (recovered is null) return false;
                        }
                        else
                        {
                            d.Advance(d.CurrentBeatDuration * 0.10);
                            if (d.Submit(expected) is null) return false;
                        }
                        if (expected == firstStep) seenFirst = true;
                        else seenSecond = true;
                    }
                    else
                    {
                        d.Advance(d.CurrentBeatDuration * 0.10);
                        d.Submit(expected);
                    }
                    if (!d.Finished) d.Advance(d.TimeToNextBeat + 1e-4);
                }
            }
            return seenFirst && seenSecond && mismatchClear;
        }

        Control(125, "dance.forward-and-back-steps", ExerciseDirectionPair(DanceStep.Forward, DanceStep.Back), true, DanceAudit);
        Control(126, "dance.lateral-steps", ExerciseDirectionPair(DanceStep.Left, DanceStep.Right), true, DanceAudit);
        Control(127, "dance.circling-steps", ExerciseDirectionPair(DanceStep.CircleLeft, DanceStep.CircleRight), true, DanceAudit);

        // ACN-128: 8-step patterns, difficulty-expanded pool rejecting prior and <pool/3, repeatable fixed seed & varied seeds.
        var repA = new DanceRehearsal(Difficulty.AbleSeaman, seed: 42);
        var repB = new DanceRehearsal(Difficulty.AbleSeaman, seed: 42);
        var varied = Enumerable.Range(1, 20).Select(s => string.Join(",", new DanceRehearsal(Difficulty.AbleSeaman, (ulong)s).PatternIndices)).Distinct().Count();
        var poolRuleOk = Enumerable.Range(1, 25).All(s =>
        {
            var r = new DanceRehearsal(Difficulty.SeaDog, (ulong)s);
            for (var round = 0; round < r.PatternIndices.Length; round++)
            {
                var pool = Math.Clamp(r.DifficultyLevel + 6 + round, 6, DanceRehearsal.PatternTable.Length);
                if (r.PatternIndices[round] < pool / 3 || r.PatternIndices[round] >= pool) return false;
                if (round > 0 && r.PatternIndices[round] == r.PatternIndices[round - 1]) return false;
            }
            return r.Steps.Length == r.PatternIndices.Length * DanceRehearsal.StepsPerPattern;
        });
        Control(128, "dance.pattern-progression-and-seed-variation",
            repA.Steps.SequenceEqual(repB.Steps) && varied > 1 && poolRuleOk, true, DanceAudit);

        // ACN-129: first-play help, auto-off thresholds 500/(d+1), later manual restore, and text/key cues usable muted.
        var thresholds = Enumerable.Range(0, 4).Select(DanceRehearsal.HelpAutoOffScore).ToArray();
        var helpRun = new DanceRehearsal(Difficulty.Terror, seed: 7, firstPlay: true);
        var startedVisible = helpRun.HelpVisible;
        while (!helpRun.Finished)
        {
            helpRun.Advance(helpRun.CurrentBeatDuration * 0.05);
            helpRun.Submit(helpRun.CurrentExpectedStep);
            if (!helpRun.Finished) helpRun.Advance(helpRun.TimeToNextBeat + 1e-4);
        }
        var autoHidden = helpRun.Score > DanceRehearsal.HelpAutoOffScore(helpRun.DifficultyLevel) && !helpRun.HelpVisible;
        helpRun.ToggleHelp();
        var restored = helpRun.HelpVisible && helpRun.HelpPinned;
        var repeatHighDiff = new DanceRehearsal(Difficulty.Terror, seed: 7, firstPlay: false);
        Control(129, "dance.first-play-help-and-auto-off",
            thresholds.SequenceEqual(new[] { 500, 250, 166, 125 }) && startedVisible && autoHidden && restored && !repeatHighDiff.HelpVisible,
            true, DanceAudit);

        // ACN-130: flourish timing thresholds scaling with difficulty + easy vs high difficulty discrimination.
        var flourishTable = Enumerable.Range(0, 5).Select(DanceRehearsal.EarlyFlourishUnits)
            .Concat(Enumerable.Range(0, 5).Select(DanceRehearsal.LateFlourishMarginUnits)).ToArray();
        Measure(130, "dance.flourish-windows-by-difficulty", flourishTable,
            new[] { 200, 180, 160, 140, 120, 25, 20, 15, 10, 5 },
            new[] { 200, 180, 160, 140, 120, 25, 20, 15, 10, 5 }, DanceAudit);

        var easyFlourish = new DanceRehearsal(Difficulty.Landsman, seed: 7);
        easyFlourish.Advance(easyFlourish.CurrentBeatDuration * 0.17);
        var easyVerdict = easyFlourish.Submit(easyFlourish.CurrentExpectedStep)!.Verdict;

        var hardOrdinary = new DanceRehearsal(Difficulty.Terror, seed: 7);
        hardOrdinary.Advance(hardOrdinary.CurrentBeatDuration * 0.17);
        var hardVerdict = hardOrdinary.Submit(hardOrdinary.CurrentExpectedStep)!.Verdict;

        var lateEdge = new DanceRehearsal(Difficulty.Landsman, seed: 7);
        lateEdge.Advance(lateEdge.CurrentBeatDuration * 0.985);
        var lateEdgeVerdict = lateEdge.Submit(lateEdge.CurrentExpectedStep)!.Verdict;

        var doubleWrong = new DanceRehearsal(Difficulty.Landsman, seed: 7);
        var wrongStep = doubleWrong.CurrentExpectedStep == DanceStep.Forward ? DanceStep.Back : DanceStep.Forward;
        doubleWrong.Advance(doubleWrong.CurrentBeatDuration * 0.05);
        doubleWrong.Submit(wrongStep);
        doubleWrong.Submit(wrongStep);
        var suppressedVerdict = doubleWrong.Submit(doubleWrong.CurrentExpectedStep)!.Verdict;

        Control(130, "dance.flourish-versus-ordinary-and-miss",
            easyVerdict == StepVerdict.Flourish && hardVerdict == StepVerdict.Correct
            && lateEdgeVerdict == StepVerdict.Flourish && suppressedVerdict == StepVerdict.Correct,
            true, DanceAudit);

        // ACN-131: streak flourish scoring vs isolated ordinary steps + history delta reconciliation.
        var flourishRun = new DanceRehearsal(Difficulty.AbleSeaman, seed: 9);
        var ordinaryRun = new DanceRehearsal(Difficulty.AbleSeaman, seed: 9);
        while (!flourishRun.Finished)
        {
            flourishRun.Advance(flourishRun.CurrentBeatDuration * 0.05);
            flourishRun.Submit(flourishRun.CurrentExpectedStep);
            if (!flourishRun.Finished) flourishRun.Advance(flourishRun.TimeToNextBeat + 1e-4);

            ordinaryRun.Advance(ordinaryRun.CurrentBeatDuration * 0.50);
            ordinaryRun.Submit(ordinaryRun.CurrentExpectedStep);
            if (!ordinaryRun.Finished) ordinaryRun.Advance(ordinaryRun.TimeToNextBeat + 1e-4);
        }
        var sumMatches = flourishRun.History.Sum(h => h.Delta) == flourishRun.Score
            && ordinaryRun.History.Sum(h => h.Delta) == ordinaryRun.Score;
        Control(131, "dance.streak-and-flourish-scoring",
            flourishRun.Score > ordinaryRun.Score && flourishRun.BestStreak == flourishRun.Steps.Length
            && ordinaryRun.BestStreak == 0 && flourishRun.Grade == RehearsalGrade.Perfect
            && ordinaryRun.Grade == RehearsalGrade.Passing && sumMatches,
            true, DanceAudit);

        // ACN-132: mistake penalty divisors (4, 3, 2, 2) and live late-mistake score erasure.
        var divisors = Enumerable.Range(0, 4).Select(DanceRehearsal.MistakeDivisor).ToArray();
        Measure(132, "dance.mistake-penalty-by-difficulty", divisors,
            new[] { 4, 3, 2, 2 }, new[] { 4, 3, 2, 2 }, DanceAudit);

        var penaltyRun = new DanceRehearsal(Difficulty.SeaDog, seed: 9);
        for (var i = 0; i < 6; i++)
        {
            penaltyRun.Advance(penaltyRun.CurrentBeatDuration * 0.05);
            penaltyRun.Submit(penaltyRun.CurrentExpectedStep);
            penaltyRun.Advance(penaltyRun.TimeToNextBeat + 1e-4);
        }
        var scoreBeforeMiss = penaltyRun.Score;
        var miss = penaltyRun.Advance(penaltyRun.CurrentBeatDuration + 0.02);
        var expectedPenalty = scoreBeforeMiss / 2;
        Control(132, "dance.late-mistake-reduces-score-and-streak",
            miss.Count == 1 && miss[0].Delta == -expectedPenalty
            && penaltyRun.Score == scoreBeforeMiss - expectedPenalty && penaltyRun.Streak == 0,
            true, DanceAudit);

        // ACN-121 & ACN-134: kidnapped exclusion, voluntary 6h timed dance without relationship change, and 0/1/2/3 + <50/50-249/>=250 thresholds.
        var career = AtTown();
        var contact = career.Rules.Data.Partners.First();
        Enter(career, contact.Port);
        career.State.Partners.Add(new Partner { Id = contact.Id, Relationship = Relationship.Confidant, Memory = contact.Preference });
        career.State.Kidnapping = new KidnappingCase
        {
            PartnerId = contact.Id, CaptorName = "Colonel Mendoza", VesselId = -1, VesselName = "San Jorge",
            FromPort = contact.Port, ToPort = contact.Correspondent, StartedDay = career.Day,
        };
        var blockedWhenKidnapped = !career.CanRehearseWith(contact) && !career.FinishSocialRehearsal(contact, 3).Done;
        career.State.Kidnapping = null;

        var dayBefore = career.Day;
        Require(career.FinishSocialRehearsal(contact, 1));
        var oneCueNoReport = career.Knows(contact.Correspondent)?.Source != contact.Name
            && career.PartnerRecord(contact)?.LastRehearsal is { Grade: RehearsalGrade.Poor, AwardedReport: false };
        Require(career.FinishSocialRehearsal(contact, 3));
        var threeCuePerfect = career.Knows(contact.Correspondent)?.Source == contact.Name
            && career.PartnerRecord(contact)?.LastRehearsal is { Grade: RehearsalGrade.Perfect, AwardedReport: true };

        var danceBefore = career.Day;
        Require(career.FinishDanceRehearsal(contact, flourishRun));
        var danceRecorded = Math.Abs((career.Day - danceBefore) * 24 - 6.0) < 1e-8
            && career.PartnerStatus(contact) == Relationship.Confidant
            && career.PartnerRecord(contact)?.LastRehearsal is { Mode: DanceRehearsal.ModeName, Grade: RehearsalGrade.Perfect, AwardedReport: true };

        Control(121, "rehearsal.kidnapped-excluded-and-dance-voluntary",
            blockedWhenKidnapped && Math.Abs((danceBefore - dayBefore) * 24 - 12.0) < 1e-8 && danceRecorded,
            true, DanceAudit);
        Control(134, "rehearsal.conversation-and-dance-thresholds",
            oneCueNoReport && threeCuePerfect
            && DanceRehearsal.GradeForScore(49) == RehearsalGrade.Poor
            && DanceRehearsal.GradeForScore(50) == RehearsalGrade.Passing
            && DanceRehearsal.GradeForScore(249) == RehearsalGrade.Passing
            && DanceRehearsal.GradeForScore(250) == RehearsalGrade.Perfect,
            true, DanceAudit);
    }

    private static void Audit257FugitiveSettlements()
    {
        // ACN-159: visiting a third port leaves the bounty pending and chest unchanged until issuer delivery.
        var (career, caught) = CatchFugitive(7);
        var issuer = career.FugitivePort(caught);
        var thirdPort = career.Rules.Data.Towns.Keys.First(p =>
            p != issuer && p != career.FugitiveHidingPort(caught) && career.IsActivePort(p) && career.PortAllowsEntry(p));
        var chestBefore = career.Company.Chest;
        Enter(career, thirdPort);
        var blockedAtThird = !career.ResolveFugitive(caught, "hand-in").Done
            && Math.Abs(career.Company.Chest - chestBefore) < 1e-8
            && caught.Status == FugitiveStatus.Caught;
        Enter(career, issuer);
        Require(career.ResolveFugitive(caught, "hand-in"));
        Control(159, "warrant.third-port-leaves-bounty-pending",
            blockedAtThird && Math.Abs(career.Company.Chest - chestBefore - career.FugitiveBounty(caught)) < 1e-8
            && caught.Status == FugitiveStatus.HandedIn,
            true, Audit257);

        // ACN-160: release adds 3 Word points (scaled by WordAfter curve -> exact +3.0 at Word 30) and credit caps at hold free space (local 8 t vs moved 12 t).
        var (localCareer, localCase) = Enumerable.Range(1, 60).Select(s => CatchFugitive((ulong)s))
            .First(x => x.Career.FugitiveHidingPort(x.Case) == x.Career.FugitivePort(x.Case));
        localCareer.State.Renown.Word = 30;
        localCareer.State.Ports[localCareer.State.InPort!].Stores[Good.Provisions] = 40;
        var roomToLeave = 3.0;
        localCareer.Company.Cargo[Good.Sugar] += Math.Max(0, localCareer.Room - roomToLeave);
        var provBefore = localCareer.Company.Cargo[Good.Provisions];
        Require(localCareer.ResolveFugitive(localCase, "release"));
        var wordDelta = localCareer.State.Renown.Word - 30;
        Require(localCareer.ResolveFugitive(localCase, "favour"));
        Control(160, "warrant.release-word-and-hold-cap",
            localCareer.FugitiveSupplyCredit(localCase) == 8
            && Math.Abs(wordDelta - 3) < 1e-8
            && Math.Abs(localCareer.Company.Cargo[Good.Provisions] - provBefore - 3) < 1e-8
            && !localCareer.ResolveFugitive(localCase, "favour").Done,
            true, Audit257);

        // ACN-161: full 6-officer roster blocks recruitment while keeping fugitive Caught until a slot opens.
        var (fullCareer, prisoner) = CatchFugitive(7);
        fullCareer.Company.Fortune = 5000;
        var job = fullCareer.FugitiveJob(prisoner);
        foreach (var other in Enum.GetValues<Job>().Where(j => j != job).Take(6))
        {
            var entry = fullCareer.Rules.Data.Officers.Roster.First(p => p.Value.Job == other && p.Key != prisoner.Id);
            fullCareer.State.Officers.Add(new Officer
            {
                Id = entry.Key, Name = entry.Value.Name, Job = entry.Value.Job,
                Temperament = entry.Value.Temperament, Skill = entry.Value.Skill, Loyalty = entry.Value.Loyalty,
            });
        }
        var blockedFull = !fullCareer.ResolveFugitive(prisoner, "recruit").Done && prisoner.Status == FugitiveStatus.Caught;
        Require(fullCareer.DismissOfficer(fullCareer.State.Officers[0]));
        Require(fullCareer.ResolveFugitive(prisoner, "recruit"));
        Control(161, "warrant.full-roster-blocks-recruitment",
            blockedFull && prisoner.Status == FugitiveStatus.Recruited
            && fullCareer.State.Officers.Any(o => o.Id == prisoner.Id && o.Job == job)
            && !fullCareer.ResolveFugitive(prisoner, "recruit").Done,
            true, Audit257);
    }
}
