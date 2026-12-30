using OnTheAccount.Sim;
using OnTheAccount.Tests;

namespace CareerCompliance;

internal static partial class Probe
{
    private static IEnumerable<Observation> PoliticsAudit() =>
        GovernorRecapScenario()
            .Concat(ScheduledDiplomacySimulation())
            .Concat(BlockadeLifecycleSimulation())
            .Concat(FencingPracticeScenario());

    private static IEnumerable<Observation> GovernorRecapScenario()
    {
        var c = Offshore();
        c.State.Standing[Nation.England] = 0;
        c.With(Nation.England).PendingNotes.Clear();

        // One favorable action for England: take a French merchant prize while England & France are at war.
        var french = c.State.Vessels.First(v => v is { Nation: Nation.France, Trade: Trade.Merchant, Dispatch: null });
        var frenchShip = PlacePoliticalVessel(c, french, new Vec2(-900, 0), "petitGoave");
        c.Take(frenchShip);
        Done(c.DecidePrize(PrizeFate.Sink));
        var afterPrize = c.State.Standing[Nation.England];

        // One unfavorable action for England: take an English merchant.
        var english = c.State.Vessels.First(v => v is { Nation: Nation.England, Trade: Trade.Merchant, Dispatch: null });
        var englishShip = PlacePoliticalVessel(c, english, new Vec2(-900, 0), "portRoyal");
        c.Take(englishShip);
        Done(c.DecidePrize(PrizeFate.Sink));
        var afterOffense = c.State.Standing[Nation.England];

        var journalFavorable = c.Log.Any(l => l.Kind == LogKind.Nation && l.Text.Contains("England", StringComparison.Ordinal)
            && l.Text.Contains(french.Name, StringComparison.Ordinal));
        var journalUnfavorable = c.Log.Any(l => l.Kind == LogKind.Nation && l.Text.Contains("England: worse", StringComparison.Ordinal)
            && l.Text.Contains(english.Name, StringComparison.Ordinal));

        // Different speaker control: visiting a Spanish governor neither returns nor consumes England's notes.
        Call(c, "santiago");
        var wrongSpeakerEmpty = c.ConsumeAudienceRecap(Nation.England).Count == 0;
        var preservedAfterWrongSpeaker = c.PendingAudienceNotes(Nation.England).Count >= 2;

        // Matching speaker trigger after save/reload: English governor recounts both merits and offenses.
        Call(c, "antigua");
        var reloaded = Reopen(c);
        var recap = reloaded.ConsumeAudienceRecap(Nation.England);
        var hasPositive = recap.Any(n => n.Favorable && n.Delta > 0 && n.Action.Contains(french.Name, StringComparison.Ordinal));
        var hasNegative = recap.Any(n => !n.Favorable && n.Delta < 0 && n.Action.Contains(english.Name, StringComparison.Ordinal));

        // Return control: second visit with no new actions has no recap (including after save/reload).
        var returnEmpty = reloaded.ConsumeAudienceRecap(Nation.England).Count == 0
            && Reopen(reloaded).PendingAudienceNotes(Nation.England).Count == 0;

        yield return new("PLT-048.career.governor-visit-recap", null,
            new[]
            {
                afterPrize > 0 && afterOffense < afterPrize,
                journalFavorable && journalUnfavorable,
                wrongSpeakerEmpty && preservedAfterWrongSpeaker,
                hasPositive && hasNegative,
                returnEmpty,
            },
            "Perform one favorable and one unfavorable action for England, verify journal alignment, visit a Spanish governor as a speaker control, then visit and revisit an English governor across save/reload.",
            new[] { true, true, true, true, true });
    }

    private static IEnumerable<Observation> ScheduledDiplomacySimulation()
    {
        var c = Offshore();
        var orderDate = new DateOnly(1697, 9, 20);
        // Position just before the 1697-09-20 historical peace orders with an idle English warship at an abroad passage.
        var daysBefore = orderDate.AddDays(-1).DayNumber - c.Date.DayNumber;
        c.World.Skip(daysBefore);
        c.State.Calendar = (long)c.Day;
        c.State.Moved = c.Day;

        var courierHull = c.State.Vessels.First(v => v is { Nation: Nation.England, Trade: Trade.Warship });
        var passage = c.Rules.Chart.Map.Passages.Keys.First();
        courierHull.From = courierHull.To = passage;
        courierHull.Position = c.Rules.Chart.Places[passage];
        courierHull.Lying = true;
        courierHull.Hunting = false;
        courierHull.Dispatch = null;
        courierHull.Prey = null;
        courierHull.SailsOn = c.Day + 60;

        // Control without triggering condition (day before 1697-09-20).
        var beforeDateCount = c.State.History;
        var beforeDateCouriers = c.State.Vessels.Count(v => v.Dispatch?.Decree is { By: Nation.England, With: Nation.France, War: false });
        var beforeDateLog = c.Log.Any(l => l.Text.Contains("20 Sep 1697", StringComparison.Ordinal));

        // Cross the scheduled 1697-09-20 date autonomously.
        c.Pass(1);
        var afterDateCount = c.State.History;
        var datedReport = c.Log.Count(l => l.Kind == LogKind.Nation && l.Text.Contains("Royal orders dated 20 Sep 1697", StringComparison.Ordinal));
        var launched = c.State.Vessels.FirstOrDefault(v => v.Dispatch is { Purpose: Consignment.Peace, Decree: { By: Nation.England, With: Nation.France, War: false } });
        var launchedAbroad = launched is not null && !launched.Lying;

        // Fork for delivery vs loss & autonomous replacement scheduling (42-84 days).
        var deliveryBranch = Reopen(c);
        var lossBranch = Reopen(c);
        var deliveredShip = deliveryBranch.State.Vessels.Single(v => v.Id == launched!.Id);
        Arrive(deliveryBranch, deliveredShip);
        var peaceOnDelivery = !deliveryBranch.AtWar(Nation.England, Nation.France);

        var lostShip = lossBranch.State.Vessels.Single(v => v.Id == launched!.Id);
        var dayLost = lossBranch.Day;
        lossBranch.Lose(lostShip);
        var warStaysOnLoss = lossBranch.AtWar(Nation.England, Nation.France);
        var retry = lossBranch.State.Decrees.FirstOrDefault(d => d.Decree is { By: Nation.England, With: Nation.France, War: false, Lost: 1 });
        var retryWindow = retry is not null ? retry.Due - dayLost : -1;
        var retryInRange = retryWindow is >= 42 and <= 84;

        // Prepare an idle abroad English warship and advance past the queued retry date to verify autonomous replacement launch.
        var spare = lossBranch.State.Vessels.First(v => v is { Nation: Nation.England, Trade: Trade.Warship });
        spare.From = spare.To = passage;
        spare.Position = lossBranch.Rules.Chart.Places[passage];
        spare.Lying = true;
        spare.Hunting = false;
        spare.Dispatch = null;
        spare.Prey = null;
        spare.SailsOn = lossBranch.Day + 120;
        lossBranch.Pass(Math.Ceiling(retryWindow) + 1);
        var replacementLaunched = lossBranch.State.Vessels.Any(v => v.Dispatch is { Purpose: Consignment.Peace, Decree: { By: Nation.England, With: Nation.France, War: false, Lost: 1 } } && !v.Lying);

        // Verify local 150-420 day transition + 45-day third-party news lag + governor newly-reported vs already-known distinction.
        var news = Offshore();
        var pact = news.PactOf(Nation.England, Nation.France)!;
        news.Proclaim(new Decree(Nation.England, Nation.France, War: false, Local: 180));
        Call(news, "curacao");
        var thirdPartyBeforeLag = !news.ReadGovernorRelations(Nation.Netherlands, acknowledge: true).NewlyReported.Any() && pact.Heard;
        news.Pass(46);
        Call(news, "curacao");
        var thirdPartyAfterLag = news.ReadGovernorRelations(Nation.Netherlands, acknowledge: true).NewlyReported.Any(s => s.Contains("England", StringComparison.Ordinal) && s.Contains("France", StringComparison.Ordinal))
            && !pact.Heard;
        var repeatVisitAlreadyKnown = !news.ReadGovernorRelations(Nation.Netherlands, acknowledge: true).NewlyReported.Any();

        yield return new("PLT-014.career.scheduled-diplomacy-and-retry", null,
            new[]
            {
                beforeDateCount == 0 && beforeDateCouriers == 0 && !beforeDateLog,
                afterDateCount == 3 && datedReport == 3 && launchedAbroad,
                peaceOnDelivery && warStaysOnLoss,
                retryInRange && replacementLaunched,
                thirdPartyBeforeLag && thirdPartyAfterLag && repeatVisitAlreadyKnown,
            },
            "Trace the scheduled 1697-09-20 peace launch against a day-before control, branch into delivery vs courier loss and 42-84 day replacement launch, and verify 45-day third-party news lag and audience novelty distinction.",
            new[] { true, true, true, true, true });
    }

    private static IEnumerable<Observation> BlockadeLifecycleSimulation()
    {
        // Control without rank-2 precondition: rank 1 governors never offer a blockade.
        var rankOneOffered = false;
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var probe = new Career(GameData.Rules, seed);
            probe.State.Peace = double.MaxValue;
            foreach (var port in probe.ActivePorts.Where(p => probe.RulerOf(p) == Nation.England).Take(4).ToArray())
            {
                probe.With(Nation.England).Rank = 1;
                probe.State.Standing[Nation.England] = 30;
                if (probe.State.InPort is not null) Done(probe.LeavePort());
                probe.Stand(probe.Rules.Chart.Aim(port), 0);
                if (!probe.EnterPort().Done) continue;
                if (probe.Offers.Any(m => m.Kind == Errand.Blockade && m.Giver == Giver.Governor)) rankOneOffered = true;
            }
        }

        // Trigger with rank-2 precondition: accept real blockade and check explicit 520 m / 20 day / player-station terms.
        var (c, job) = FindGovernorJob(Errand.Blockade);
        var brief = c.MissionBrief(job);
        var explicitTerms = brief.Contains("520 m", StringComparison.Ordinal)
            && brief.Contains("20 days", StringComparison.Ordinal)
            && brief.Contains("You hold station", StringComparison.Ordinal);
        var enemy = job.Against!.Value;
        var quotedPay = job.Pay;
        c.State.Standing[enemy] = 0;

        // Ensure a real idle enemy warship exists in another enemy harbour for autonomous relief launch.
        var reliefBase = c.ActivePorts.First(p => p != job.To && c.RulerOf(p) == enemy);
        var reliefHull = c.State.Vessels.First(v => v.Nation == enemy && v.Trade == Trade.Warship);
        reliefHull.From = reliefHull.To = reliefBase;
        reliefHull.Position = c.Rules.Chart.Places[reliefBase];
        reliefHull.Lying = true;
        reliefHull.Hunting = false;
        reliefHull.Dispatch = null;
        reliefHull.Prey = null;
        reliefHull.SailsOn = c.Day + 90;

        Done(c.Accept(job));
        Done(c.LeavePort());
        var station = c.Rules.Chart.Aim(job.To);

        // Control outside 520 m station zone: no progress and no relief ship launched.
        c.Player.MoveTo(c.Rules.Chart.Clear(station + new Vec2(750, 0)), 0, 0);
        c.Pass(2);
        var outsideNoProgress = job.Along == 0 && !reliefHull.Hunting;

        // Enter within 520 m: station begins, port alarm fires, and enemy relief warship launches autonomously.
        c.Player.MoveTo(station, 0, 0);
        c.Pass(1);
        var startedStation = job.Along == 1 && reliefHull.Hunting && !reliefHull.Lying && reliefHull.To == job.To
            && c.Log.Any(l => l.Text.Contains($"take up station off {c.PlaceName(job.To)}", StringComparison.Ordinal));

        // Branch A: leave station -> progress pauses and missing deadline fails the contract.
        var interrupted = Reopen(c);
        var interruptedJob = interrupted.Orders.Single(m => m.Id == job.Id);
        interrupted.Player.MoveTo(interrupted.Rules.Chart.Clear(station + new Vec2(750, 0)), 0, 0);
        interrupted.Pass(3);
        var pausedOutside = interruptedJob.Along == 1;
        interrupted.Pass(Math.Ceiling(interruptedJob.Until - interrupted.Day) + 2);
        var failedOnExpiry = interrupted.State.Missions.Single(m => m.Id == job.Id).State == Progress.Failed;

        // Branch B: hold station for full 20 days -> completion, 8-point standing loss, and exact quoted payout on hand-in.
        for (var d = 0; d < 25 && job.State == Progress.Taken; d++)
        {
            c.Player.MoveTo(station, 0, 0);
            c.Pass(1);
        }
        var completed = job.State == Progress.Done && c.State.Standing[enemy] <= -7.9;
        var chestBefore = c.Company.Chest;
        Call(c, job.From);
        var paidQuoted = Math.Abs(c.Company.Chest - chestBefore - quotedPay) < 0.01;

        yield return new("PLT-027.career.blockade-launch-and-relief", null,
            new[]
            {
                !rankOneOffered && explicitTerms,
                outsideNoProgress && startedStation,
                pausedOutside && failedOnExpiry,
                completed && paidQuoted,
            },
            "Compare rank-1 exclusion against rank-2 blockade offer terms, verify outside-520m control vs inside-520m station start and autonomous relief warship launch, and branch into interrupted failure vs completed 8-point loss and quoted payout.",
            new[] { true, true, true, true });
    }

    private static IEnumerable<Observation> FencingPracticeScenario()
    {
        var c = Start(difficulty: Difficulty.Landsman, home: true);
        // Control 1: unwounded Landsman receives no invitation.
        var unwounded = c.CanPracticeFencing;

        // Wound the captain and verify difficulty and speaker controls.
        c.State.Wound = 30;
        var ableSeaman = Reopen(c);
        Done(ableSeaman.ChangeDifficulty(Difficulty.AbleSeaman));
        var higherDifficulty = ableSeaman.CanPracticeFencing;

        var haven = Reopen(c);
        Call(haven, "tortuga");
        var pirateHaven = haven.CanPracticeFencing;

        // Trigger: wounded Landsman at a crown governor receives the optional fencing invitation.
        var offered = c.CanPracticeFencing;
        var purseBefore = c.Purse;
        var crewBefore = c.Player.Crew;
        var woundBefore = c.WoundDays;
        var standingBefore = c.State.Standing[Nation.England];
        var reply = c.BeginFencingPractice();
        var openedPractice = reply.Done && c.Scene is FaceOff { Practice: true };

        string[] moves = ["bargain", "bluff", "strike"];
        for (var i = 0; i < 6 && c.Scene is not null; i++)
            c.Choose(moves[i % moves.Length]);

        var resolved = c.Scene is null;
        var journalLogged = c.Log.Any(l => l.Kind == LogKind.Port && l.Text.Contains("fencing master", StringComparison.Ordinal));
        var safeOutcome = c.Purse == purseBefore && c.Player.Crew == crewBefore
            && c.WoundDays == woundBefore && c.State.Standing[Nation.England] == standingBefore;
        // Return control: cleared immediately and after save/reload.
        var clearedOnReturn = !c.CanPracticeFencing && !Reopen(c).CanPracticeFencing;

        // Control: optional boarding preparation remains available independently.
        var boardingIndependent = c.PrepareBoarding(BoardingPreparation.Guarded).Done
            && c.DeckPreparation == BoardingPreparation.Guarded;

        yield return new("PLT-051.career.wounded-novice-fencing-practice", null,
            new[]
            {
                !unwounded && !higherDifficulty && !pirateHaven,
                offered && openedPractice,
                resolved && journalLogged && safeOutcome,
                clearedOnReturn && boardingIndependent,
            },
            "Compare unwounded, higher-difficulty, and haven controls against a wounded Landsman at an English governor, complete the playable fencing practice bout, confirm safe state and journal note, verify cleared invitation on return/reload, and confirm independent boarding practice.",
            new[] { true, true, true, true });
    }
}
