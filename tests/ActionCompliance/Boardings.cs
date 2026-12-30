using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

internal static partial class Program
{
    private const string Deck = "On The Account simulated command choices, starting crews 90 versus 60 unless specified; PC comparison from audit 86862d1 ACN boarding rows.";
    private const string DuelEvidence = "On The Account simulated FaceOff commands, independent seeded runs; 86862d1 audit ACN fencing rows only support cited PC comparisons.";
    private static readonly BoardingSide Deckhands = new() { Crew = 90, Morale = 1, Officers = 1, Condition = 1, Guns = 0 };
    private static readonly BoardingSituation Grapple = new()
    {
        Name = "Compliance grapple", Story = "The hulls touch.", Yours = Deckhands, Theirs = Deckhands with { Crew = 60 },
        Hidden = true, Fear = 0, Trust = .5, Suspicion = .45,
    };
    private static BoardingTuning Tuning => GameData.Boardings.Tuning;

    private static Boarding Committed(string approach = "broadside", string commitment = "most", ulong seed = 7,
        BoardingSituation? situation = null, bool longFight = false)
    {
        var scene = new Boarding(situation ?? Grapple, longFight ? Tuning with { RoundsToWin = 5 } : Tuning, seed);
        scene.Choose(approach);
        scene.Choose(commitment);
        return scene;
    }

    private static void BoardingOrders()
    {
        var opening = new Boarding(Grapple, Tuning, 7);
        Measure(72, "boarding.approach-orders", opening.Now!.Choices.Count(c => c.Key is "broadside" or "bow" or "surprise" && c.Closed is null),
            0, 3, Deck + " PC comparison is the live-duel branch on contact.");
        var hidden = new Boarding(Grapple with { Hidden = false }, Tuning, 7);
        Control(72, "boarding.surprise-needs-concealment", Choice(hidden, "surprise").Closed is not null && Choice(opening, "surprise").Closed is null, true, Deck);
        var reserves = new[] { "third", "most", "all" }.Select(key => Committed(commitment: key).Reserve).ToArray();
        Control(73, "boarding.commit-reserves", reserves, new[] { 60, 30, 0 }, Deck);
        var reinforced = Committed(longFight: true);
        reinforced.Choose("reserve");
        Control(73, "boarding.reserve-all-in", reinforced.Reserve == 0 && reinforced.Now!.Choices.All(c => c.Key != "reserve"), true, Deck);
        var noReserve = Committed(commitment: "all");
        var covered = Committed();
        Control(75, "boarding.withdrawal-risk-with-and-without-cover",
            Chance(covered, "withdraw") == 1 && Chance(noReserve, "withdraw") > .45 && Chance(noReserve, "withdraw") < 1, true, Deck);
        covered.Choose("withdraw");
        Control(75, "boarding.withdrawal-covered-outcome", covered.Result!.End.ToString(), "Withdrew", Deck);
        var terms = new HashSet<int>();
        var refused = false;
        for (ulong seed = 1; seed <= 120; seed++)
        {
            var negotiator = Committed(seed: seed, longFight: true);
            var ratio = negotiator.Ratio;
            var initiallyQuoted = Chance(negotiator, "terms");
            negotiator.Choose("terms");
            if (negotiator.Result is { End: BoardingEnd.CapturedOnTerms } result) terms.Add(result.Prize);
            else refused |= negotiator.Ratio < ratio && initiallyQuoted > 0 && Choice(negotiator, "terms").Closed is not null;
        }
        Control(74, "boarding.terms-prize-share-and-refusal", terms.SetEquals([75]) && refused, true, Deck);

        var betterGuard = false;
        var betterQuick = false;
        for (ulong seed = 1; seed <= 250 && (!betterGuard || !betterQuick); seed++)
        {
            var quick = Committed("bow", seed: seed, situation: Grapple with { Preparation = BoardingPreparation.Quick }, longFight: true);
            var guard = Committed("bow", seed: seed, situation: Grapple with { Preparation = BoardingPreparation.Guarded }, longFight: true);
            var bracing = quick.RoundsLost >= quick.RoundsWon;
            foreach (var scene in new[] { quick, guard })
            {
                scene.Choose("exchange");
                scene.Choose(bracing ? "brace" : "rush-gap");
                if (scene.Now!.Choices.Any(c => c.Key == "exchange"))
                    throw new InvalidOperationException("Rail preparation allowed another exchange.");
            }
            betterGuard |= bracing && guard.RoundsWon > quick.RoundsWon;
            betterQuick |= !bracing && quick.RoundsWon > guard.RoundsWon;
        }
        Control(78, "boarding.preparation-can-change-matched-result", new[] { betterGuard, betterQuick }, new[] { true, true }, Deck);

        var original = new Boarding(Grapple, Tuning, 7);
        var resting = (original.Reserve, original.TheirMen);
        var countsStay = Enumerable.Range(0, 20).All(_ => original.Now is not null && resting == (original.Reserve, original.TheirMen));
        original.Choose("broadside");
        original.Choose("most");
        Control(94, "boarding.action-pulse-changes-headcounts", countsStay && original.Across < 60 && original.TheirMen < resting.TheirMen,
            true, Deck + " The sim has no idle tick for decisions; repeated Now reads are a control, not an elapsed-time playback test.");
        Control(71, "boarding.two-rounds-end-ordinary-boardings", Enumerable.Range(1, 40).All(seed =>
        {
            var scene = Committed(seed: (ulong)seed);
            while (scene.Now is not null) scene.Choose("press");
            return scene.Result is not null && (scene.RoundsWon == 2 || scene.RoundsLost == 2 || scene.Across == 0 || scene.TheirMen == 0);
        }), true, Deck);

        RepelBoarders();
        BoardingStatistics();
    }

    private static void RepelBoarders()
    {
        var scene = new Repel(Grapple.Name, Grapple.Yours, Grapple.Theirs, Tuning, 7);
        Control(76, "repel.holding-rail-improves-odds", Chance(scene, "hold") > Chance(scene, "counter"), true, Deck);
        scene.Choose("yield");
        Control(76, "repel.yield-with-no-more-losses", scene.Result!.End == RepelEnd.GaveUp && scene.Result.YourLosses == 0, true, Deck);
        var escalated = false;
        for (ulong seed = 1; seed <= 80 && !escalated; seed++)
        {
            scene = new Repel(Grapple.Name, Grapple.Yours, Grapple.Theirs, Tuning, seed);
            var initial = Chance(scene, "cut");
            scene.Choose("cut");
            escalated = scene.Now is not null && Chance(scene, "cut") > initial && Chance(scene, "cut") <= .9;
        }
        Control(77, "repel.failed-cut-can-improve-next-odds", escalated, true, Deck);
    }

    private static void BoardingStatistics()
    {
        const int trials = 4096;
        var equal = Grapple with { Yours = Deckhands with { Crew = 60 }, Trust = 0, Suspicion = .45 };
        var tuning = Tuning with { Broadside = new ApproachTuning { FirstRush = 1, Room = 500, UnderGuns = 0 } };
        var total = 0;
        var underCover = 0;
        for (ulong i = 1; i <= trials; i++)
        {
            var board = new Boarding(equal, tuning, i);
            board.Choose("broadside");
            board.Choose("all");
            total += board.RoundsWon;
            board = Committed(seed: i);
            board.Choose("withdraw");
            if (board.Result!.End == BoardingEnd.Withdrew) underCover++;
        }
        Control(72, "boarding.equal-effective-force-winning-share", total / (double)trials, .5,
            Deck + " 4,096 seeds and a symmetric, gunless control approach; only tests the current odds curve.", .04);
        Control(75, "boarding.covered-withdrawal-seeded-share", underCover / (double)trials, 1,
            Deck + " 4,096 seeds, one-third kept in reserve.");
    }

    private static void FaceOffs()
    {
        var proud = new FaceOffSituation(Grapple.Name, FaceOffTemperament.Proud, true, 0);
        var known = new FaceOff(proud, 7);
        var unknown = new FaceOff(proud with { Known = false }, 7);
        Control(79, "faceoff.known-approach-odds", new[] { Chance(known, "strike"), Chance(known, "bluff"), Chance(known, "bargain") },
            new[] { .52, .73, .31 }, DuelEvidence);
        Control(138, "faceoff.temperament-changes-favoured-opening", new FaceOff(proud with { Temperament = FaceOffTemperament.Calculating }, 7)
            .Now!.Choices.MaxBy(c => c.Chance)!.Key, "strike", DuelEvidence);
        Control(79, "faceoff.unknown-hides-explicit-odds", unknown.Now!.Choices.All(c => c.Chance is null), true, DuelEvidence);

        var clean = new FaceOff(proud, 7);
        var sword = new FaceOff(proud with { SwordTier = 2 }, 7);
        var pistol = new FaceOff(proud with { PistolTier = 2 }, 7);
        var jacket = new FaceOff(proud with { JacketTier = 2 }, 7);
        var openingPistolBonus = Chance(pistol, "strike") - Chance(clean, "strike");
        Control(96, "faceoff.sword-only-affects-strike", Math.Round(Chance(sword, "strike") - Chance(clean, "strike"), 2), .10, DuelEvidence);
        foreach (var scene in new[] { clean, pistol, jacket }) scene.Choose("bargain");
        Control(96, "faceoff.jacket-benefits-a-switch-to-strike", Math.Round(Chance(jacket, "strike") - Chance(clean, "strike"), 2), .08, DuelEvidence);
        Control(97, "faceoff.pistol-only-affects-opening-strike", new[] { Math.Round(openingPistolBonus, 2), Chance(pistol, "strike") - Chance(clean, "strike") },
            new[] { .14, 0 }, DuelEvidence);
        var guard = new FaceOff(proud with { LastApproach = FaceOffApproach.Bluff, Repetitions = 2 }, 7);
        Control(164, "faceoff.repeated-bluff-has-opportunity-cost", Math.Round(Chance(known, "bluff") - Chance(guard, "bluff"), 2), .26, DuelEvidence);
        var difficulty = new FaceOff(proud with { DifficultyPressure = .1 }, 7);
        Control(162, "faceoff.difficulty-affects-odds", Chance(known, "strike") - Chance(difficulty, "strike"), .1, DuelEvidence, 1e-8);
        Control(163, "faceoff.result-updates-after-an-approach", clean.Won + clean.Lost, 1, DuelEvidence);
        Control(84, "faceoff.reading-orders-does-not-spend-an-exchange", Enumerable.Range(0, 20).All(_ =>
            known.Now is not null && known.Won == 0 && known.Lost == 0), true, DuelEvidence + " Choice-only simulation, no runtime timing claim.");

        var release = Enumerable.Range(1, 100).Select(seed =>
        {
            var scene = new FaceOff(proud, (ulong)seed);
            scene.Choose("bluff");
            scene.Choose("strike");
            return scene;
        }).FirstOrDefault(scene => scene.Won == 2) ?? throw new InvalidOperationException("No seeded rival victory.");
        release.Choose("release");
        Control(80, "faceoff.unconditional-release-outcome", release.Result!.End.ToString(), "Release", DuelEvidence);

        var guardLosses = 0;
        var warded = 0;
        const int trials = 4096;
        for (ulong seed = 1; seed <= trials; seed++)
        {
            var scene = new FaceOff(proud with { ArmorTier = 2 }, seed);
            scene.Choose("strike");
            if (scene.Lost != 1) continue;
            guardLosses++;
            // Finish without choosing Strike again so Result.Wounded is the first exchange's state.
            while (scene.Result is null)
                scene.Choose(scene.Won == 2 ? "release" : "bluff");
            if (!scene.Result.Wounded) warded++;
        }
        if (guardLosses == 0) throw new InvalidOperationException("No armour trials reached a losing strike.");
        Control(98, "faceoff.armour-conditional-wound-prevention", warded / (double)guardLosses, .5,
            DuelEvidence + " 4,096 seeds, denominator is the losing opening Strikes; later exchanges are all Bluff.", .05);
    }
}
