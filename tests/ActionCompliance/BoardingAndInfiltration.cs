using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

internal static partial class Program
{
    private static void BoardingAndInfiltration()
    {
        AdvanceDeckOrders();
        RailResponses();
        BoardingProgress();
        InfiltrationCrossing();
    }

    private static void AdvanceDeckOrders()
    {
        var careers = Enum.GetValues<Difficulty>().Select(difficulty =>
        {
            var career = AtTown();
            career.State.Difficulty = difficulty;
            var loaded = new List<string>();
            foreach (var order in new[] { BoardingPreparation.Standard, BoardingPreparation.Quick, BoardingPreparation.Guarded })
            {
                Require(career.PrepareBoarding(order));
                loaded.Add(Career.Load(career.Rules, career.Save(), "Compliance boarding").DeckPreparation.ToString());
            }
            return loaded;
        }).ToArray();
        const string source = "Production Career.PrepareBoarding and save/load across all four current difficulty levels.";
        Control(81, "boarding.advance-orders-available-at-every-difficulty", careers.All(orders =>
            orders.SequenceEqual(new[] { "Standard", "Quick", "Guarded" })), true, source);
        var approach = new Boarding(Grapple, Tuning, 7);
        Control(81, "boarding.grapple-first-offers-tactics", approach.Now!.Choices.Select(option => option.Key).ToArray(),
            new[] { "broadside", "bow", "surprise", "demand" },
            "Production Boarding opening choice dispatcher for a concealed grapple. This is a tactic test, with sword-selection UI outside scope.");
    }

    private static void RailResponses()
    {
        var fastWins = 0;
        var baselineWins = 0;
        var openGaps = 0;
        var guardRatios = new List<double>();
        const int trials = 1024;
        for (ulong seed = 1; seed <= trials; seed++)
        {
            var quick = Committed("bow", seed: seed,
                situation: Grapple with { Preparation = BoardingPreparation.Quick }, longFight: true);
            var guarded = Committed("bow", seed: seed,
                situation: Grapple with { Preparation = BoardingPreparation.Guarded }, longFight: true);
            quick.Choose("exchange");
            guarded.Choose("exchange");
            if (quick.RoundsWon > quick.RoundsLost)
            {
                openGaps++;
                quick.Choose("rush-gap");
                guarded.Choose("rush-gap");
                fastWins += quick.RoundsWon - 1;
                baselineWins += guarded.RoundsWon - 1;
            }
            else
            {
                quick.Choose("brace");
                guarded.Choose("brace");
                var quickCrewRatio = quick.Across / (double)quick.TheirMen;
                var guardedCrewRatio = guarded.Across / (double)guarded.TheirMen;
                guardRatios.Add((quick.Ratio / quickCrewRatio) / (guarded.Ratio / guardedCrewRatio));
            }
        }

        Control(82, "rail.quick-wins-more-correct-gap-responses",
            openGaps > 100 && fastWins > baselineWins,
            true, "Matched production Boarding outcomes from 1,024 seeds. Compare the same correct gap response with Quick and Guarded preparations.");
        Control(83, "rail.guarded-brace-weakens-opposing-resolve",
            guardRatios.Count > 100 && guardRatios.All(ratio => Math.Abs(ratio - .9) < 1e-9),
            true, "Matched production Boarding outcomes with a correct brace against a holding front. Normalize each actual post-round strength ratio for remaining hands.");
    }

    private static void BoardingProgress()
    {
        var withoutCasualties = Tuning with
        {
            WinnerLosses = 0,
            LoserLosses = 0,
            Broadside = Tuning.Broadside with { UnderGuns = 0 },
        };
        var intactCrewsSettleByRounds = Enumerable.Range(1, 80).All(seed =>
        {
            var scene = new Boarding(Grapple, withoutCasualties, (ulong)seed);
            scene.Choose("broadside");
            scene.Choose("most");
            while (scene.Result is null && scene.RoundsWon + scene.RoundsLost < 5)
                scene.Choose("press");
            return scene.Result is { YourLosses: 0, TheirLosses: 0 } &&
                (scene.RoundsWon == 2 || scene.RoundsLost == 2) &&
                scene.Across == 60 && scene.TheirMen == 60;
        });
        Control(92, "boarding.round-edge-can-settle-intact-crews", intactCrewsSettleByRounds, true,
            "Production boardings at fixed nondepleting strengths across 80 seeds. A two-round edge resolves the engagement with both sides still present.");

        var early = Committed(longFight: true);
        var description = early.Now!.Story;
        var presentsCrews = description.Contains($"{early.Across} across", StringComparison.Ordinal) &&
            description.Contains($"{early.Reserve} held back", StringComparison.Ordinal) &&
            description.Contains($"{early.TheirMen} defending", StringComparison.Ordinal);
        var statedEdge = early.RoundsWon > early.RoundsLost
            ? "You have the upper hand" : early.RoundsWon == early.RoundsLost ? "It hangs in the balance" : "It is going badly";
        Control(93, "boarding.readout-reports-crews-and-round-edge", presentsCrews && early.Now!.Heading == statedEdge, true,
            "Production Boarding response readout compared with live crew counters and round tally. Presentation speed is outside scope.");

        var lone = new Boarding(Grapple with { Yours = Deckhands with { Crew = 1 }, Theirs = Deckhands with { Crew = 1 } },
            withoutCasualties, 7);
        lone.Choose("broadside");
        lone.Choose("all");
        Control(95, "boarding.lone-fighters-contribute-strength-at-normal-odds",
            lone.Across == 1 && lone.TheirMen == 1 && Math.Abs(Chance(lone, "press") - .5) < 1e-9, true,
            "Production Boarding with one crew per side on equal footing, no guns or casualties, before a second round. Measures strength and one response, with animation tempo outside scope.");
    }

    private static void InfiltrationCrossing()
    {
        var career = CoverOutcome(ShoreCover.Merchant, ShoreWatch.Night, false);
        var before = (career.Player.Position, career.Player.Heading, career.Day);
        career.Step(new Command.SetHelm(career.Player.Id, 1));
        var after = (career.Player.Position, career.Player.Heading, career.Day);
        Control(99, "cover.crossing-resolves-at-commitment-and-blocks-helm",
            career.CoverPort == Target && career.UnderCover && !career.AtSea && before == after, true,
            "Completed production cover crossing at hostile Baracoa. Send a normal helm command while admitted ashore and compare position, heading and clock.");

        const string pressure = "Production cover quote at the same hostile harbour and guards, from Landsman to Terror.";
        var risks = Enum.GetValues<Difficulty>().Select(difficulty =>
        {
            var visitor = AtTown(80, 10, hostile: true);
            visitor.State.Difficulty = difficulty;
            return Cover(visitor, ShoreCover.Merchant, ShoreWatch.Daylight);
        }).ToArray();
        Control(106, "cover.difficulty-raises-exposure-without-travel-speed",
            risks.Zip(risks.Skip(1)).All(pair => pair.First.Exposure < pair.Second.Exposure) &&
            risks.All(plan => plan.Delay == .25), true, pressure);

        var night = AtTown(80, 10, hostile: true);
        var dayQuay = Cover(night, ShoreCover.Merchant, ShoreWatch.Daylight);
        var nightQuay = Cover(night, ShoreCover.Merchant, ShoreWatch.Night);
        var nightLane = Cover(night, ShoreCover.Merchant, ShoreWatch.Night, passage: ShorePassage.BackLane);
        var start = night.Day;
        night.EnterUnderCover(ShoreCover.Merchant, ShoreWatch.Night, ShoreBribe.None, ShorePassage.BackLane);
        Control(108, "cover.night-and-route-affect-risk-and-elapsed-time",
            nightQuay.Exposure < dayQuay.Exposure && nightLane.Exposure < nightQuay.Exposure &&
            night.UnderCover && Math.Abs(night.Day - start - .75) < 1e-9, true,
            "Production Night plus Back Lane entry at hostile Baracoa. Probes loss of time and lower exposure, with light geometry outside scope.");
    }
}
