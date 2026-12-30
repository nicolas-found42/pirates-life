using OnTheAccount.Sim;
using OnTheAccount.Tests;

namespace CareerCompliance;

internal static partial class Probe
{
    private static IEnumerable<Observation> Accounting()
    {
        var paid = new List<double>();
        foreach (var preset in Enum.GetValues<Difficulty>())
        {
            var voyage = Start(difficulty: preset);
            voyage.Company.Chest = 12_000;
            var before = voyage.Company.Fortune;
            Done(voyage.Divide());
            paid.Add(voyage.Company.Fortune - before);
        }
        yield return new("CAR-015.career.twelve-thousand-payout", new[] { 600, 1200, 2400, 3600, 6000 }, paid,
            "Four actual divisions of a cash-only 12,000 chest compared with the audited PC share ladder applied to the same nominal amount.",
            new[] { 3000, 3000, 3000, 3000 });

        var c = Start();
        yield return new("CAR-014.career.eligibility", null,
            new[] { c.CannotDivide(c.Forecast()) is null, c.CannotRetire() is null,
                CanDivideOnePeso(c), CanRetireAfterDivision(c) },
            "Port conditions measured on a fresh empty voyage, after adding one peso and after a live division followed by an empty chest.",
            new[] { false, false, true, true });

        c = Start();
        c.Company.Fortune = 150;
        c.Company.Chest = 1200;
        Done(c.Divide());
        c = Reopen(c);
        yield return new("CAR-016.career.reserve-protection", null,
            new[] { c.ProtectedSavings, c.SpendableFortune, c.Company.Fortune },
            "Starting with 150 spendable, divide 1,200, then reopen the settled company. The 300 personal cut can protect 50 while leaving 400 spendable.",
            new[] { 50, 400, 450 });

        c = Start();
        c.Company.Chest = 12_000;
        c.State.Hideout.Gold = 100;
        c.Company.Cargo[Good.Provisions] = 1;
        c.Company.Cargo[Good.Sugar] = 5;
        c.Player.Fit(hull: .6, sails: .7, crew: 40);
        c.Company.Shares = 80;
        var beforeDate = c.Date;
        var expectedCargoProceeds = Math.Round(5 * GameData.Rules.Data.Goods[Good.Sugar].Price * .60);
        var payout = c.Forecast();
        yield return new("CAR-017.career.cargo-liquidation", null,
            new object[] { payout.Extra - expectedCargoProceeds, c.DivisionAssets().Sum(asset => asset.Proceeds) - payout.Extra },
            "Forecast and sale lines for five tons of sugar and one ton of provisions, with the provisions excluded and cargo Worth discounted by 40%.",
            new[] { 0, 0 });
        yield return new("CAR-019.career.losses-keep-peak-shares", null, payout.Each,
            "Division forecast for the seeded 80-share company down to 40 hands. The crew cut is spread over the earlier 80 shares.",
            (12100 + expectedCargoProceeds) * .75 / 80);
        Done(c.Divide());
        yield return new("CAR-018.career.refit-state", null,
            new object[] { c.Date.DayNumber - beforeDate.DayNumber, c.Player.Hull, c.Player.Sails,
                c.Company.Cargo[Good.Provisions] >= 3, c.Company.Chest, c.State.Hideout.Gold, c.Company.Cargo[Good.Sugar] },
            "Execute Divide from damaged hull and rig, near-empty provisions, undivided cash and hideout gold. The result checks simulation state after the refit.",
            new object[] { 120, 1, 1, true, 0, 0, 0 });

        c = Start();
        var advice = c.Forecast() with { Chest = 12_000, Expected = 50 };
        yield return new("CAR-020.career.advice-and-free-choice", null,
            new object[] { c.SuggestedDifficulty(advice with { Each = 75 })?.ToString() ?? "none",
                c.SuggestedDifficulty(advice with { Each = 30 })?.ToString() ?? "none",
                c.SuggestedDifficulty(advice with { Each = 29 })?.ToString() ?? "none",
                c.ChangeDifficulty(Difficulty.Terror).Done, Reopen(c).State.Difficulty.ToString() },
            "Actual payout advice at the 1.5 and 0.6 boundaries, and a nonadjacent selection made away from division and persisted.",
            new object[] { "SeaDog", "none", "Landsman", true, "Terror" });

        c = Start();
        c.Company.Chest = 12_000;
        c.Company.Cargo[Good.Sugar] = 5;
        var afloat = Reopen(c);
        Done(afloat.LeavePort());
        var landBefore = c.Company.Fortune;
        var seaBefore = afloat.Company.Fortune;
        foreach (var ending in new[] { c, afloat })
        {
            // Seed the final instant so the real finalization path can be exercised during the fast run.
            ending.World.Skip(ending.World.DayLimit - ending.Day);
            ending.State.Moved = ending.Day;
            ending.State.Calendar = (long)ending.Day;
            if (!ending.FinishIfDue()) throw new InvalidOperationException("Deadline fixture failed to seal.");
        }
        yield return new("CAR-044.career.final-assets-by-location", null,
            new[] { c.Company.Fortune - landBefore, afloat.Company.Fortune - seaBefore,
                c.Company.Cargo[Good.Sugar], afloat.Company.Cargo[Good.Sugar] },
            "Matched auto-ended careers in port and off Tortuga, measuring both final cuts and the unsold cargo at sea.",
            new[] { (12000 + expectedCargoProceeds) / 4, 3000, 0, 5 });

        c = Start(difficulty: Difficulty.Landsman);
        c.Company.Fortune += 3000;
        Done(c.ChangeDifficulty(Difficulty.Terror));
        var earlier = c.EarnedFame;
        c.Company.Fortune += 3000;
        var peak = c.ExplainFame()[0];
        c.Company.Fortune = c.StartingFortune;
        c = Reopen(c);
        yield return new("CAR-022.career.fame-by-earned-difficulty", null,
            new[] { earlier, peak.Gains.Single(gain => gain.Difficulty == Difficulty.Landsman).BasePoints,
                peak.Gains.Single(gain => gain.Difficulty == Difficulty.Terror).BasePoints,
                peak.Line.Earned, c.ExplainFame()[0].Line.Earned },
            "Two fresh personal fortune peaks under different difficulty settings, followed by a spend and a real save/reopen. Earned Fame and the detailed gains are both read from the career.",
            new[] { 1.5, 2, 2, 4.5, 4.5 });
        yield return new("CAR-022.career.base-fame-pool", 126, c.Fame.Sum(line => line.Weight),
            "The initialized current rating categories, compared with the original display's summed caps. This compares the shown cap without inferring that all original categories are jointly attainable.",
            100);

        c = Start();
        c.Company.Fortune = c.StartingFortune + 29_000;
        c.Company.ProtectedSavings = 10_000;
        c.With(Nation.England).LandAcres = 50;
        yield return new("CAR-023.career.wealth-at-cap", 24, c.ExplainFame()[0].Line.Earned,
            "50 acres and 29,000 pesos above starting funds complete the current Wealth source. The reference 24 is the PC category's audited cap, with its independent 300,000 gold-equivalent threshold.", 20);

        var landsman = Start(difficulty: Difficulty.Landsman);
        var beforeFirst = landsman.State.Fame.FirstMilestoneNoted;
        landsman.Company.Fortune += 1500;
        _ = landsman.Fame;
        var landsmanUnseenReloaded = Reopen(landsman);
        var landsmanFirst = landsmanUnseenReloaded.ConsumeFameMilestone();
        var landsmanReloaded = Reopen(landsmanUnseenReloaded);
        var afterReloadPending = landsmanReloaded.PendingFameMilestone is not null;
        var landsmanIntBefore = (int)landsmanReloaded.EarnedFame;
        landsmanReloaded.Company.Fortune += 1500;
        _ = landsmanReloaded.Fame;
        var landsmanSecondPending = landsmanReloaded.PendingFameMilestone is not null;
        var landsmanLogCount = landsmanReloaded.Log.Count(line => line.Text.StartsWith("First fame earned:", StringComparison.Ordinal));

        var higher = Start(difficulty: Difficulty.AbleSeaman, home: true);
        higher.State.Standing[Nation.England] = 10;
        Done(higher.AcceptHonour());
        var higherFirst = higher.ConsumeFameMilestone();
        var higherIntBefore = (int)higher.EarnedFame;
        higher.State.Standing[Nation.England] = 25;
        Done(higher.AcceptHonour());
        var higherSecondPending = higher.PendingFameMilestone is not null;
        var higherLogCount = higher.Log.Count(line => line.Text.StartsWith("First fame earned:", StringComparison.Ordinal));
        yield return new("CAR-045.career.first-fame-milestone", null,
            new object[]
            {
                beforeFirst,
                landsmanFirst is { Source: "Wealth" } && landsmanFirst.Message.Contains("Captain’s record", StringComparison.Ordinal),
                landsmanReloaded.State.Fame.FirstMilestoneNoted,
                afterReloadPending,
                landsmanSecondPending,
                landsmanLogCount,
                (int)landsmanReloaded.EarnedFame > landsmanIntBefore,
                higherFirst is { Source: "Rank" } && higherFirst.Message.Contains("Captain’s record", StringComparison.Ordinal),
                higherSecondPending,
                higherLogCount,
                (int)higher.EarnedFame > higherIntBefore,
            },
            "Trigger the first positive fame gain on Landsman (fractional +0.75 from Wealth) and Able Seaman (+2.5 from Rank), reload, and trigger subsequent integer-crossing fame gains. The first-gain explanation fires once per career across presets, persists across reload, names the source and Captain's record, and never replays on later increases.",
            new object[] { false, true, true, false, false, 1, true, true, false, 1, true });
    }

    private static bool CanDivideOnePeso(Career career)
    {
        career.Company.Chest = 1;
        return career.CannotDivide(career.Forecast()) is null;
    }

    private static bool CanRetireAfterDivision(Career career)
    {
        Done(career.Divide());
        return career.Company.Chest == 0 && career.CannotRetire() is null;
    }

    private static IEnumerable<Observation> CareerRollChecks(string output)
    {
        var career = Start();
        var roll = new CareerRoll(Path.Combine(output, "career-roll"));
        var saves = new SaveFolder(Path.Combine(output, "retirement-saves"));
        career.Company.Chest = 900;
        var opening = career.Save();
        for (var index = 13; index > 0; index--)
        {
            var other = Career.Load(career.Rules, opening.Replace(career.State.Captain, $"Captain {index:D2}", StringComparison.Ordinal), "Roll fixture");
            other.AssignCareerRecord();
            Done(other.ChangeDifficulty(Difficulty.SeaDog));
            Done(other.Retire());
            roll.Record(other);
            if (index != 1) continue;
            saves.Write("Last", other.Save());
            roll.Record(Career.Load(other.Rules, saves.Read("Last"), "Archived captain"));
            saves.Delete("Last");
        }
        var records = roll.Top();
        yield return new("CAR-031.career.durable-top-limit", 10, records.Count,
            "Thirteen independently completed careers recorded through the archive API, compared with the original Hall of Champions limit.", 12);
        yield return new("CAR-031.career.ordering-and-dedup", null,
            records.Select(entry => entry.Captain).ToArray(),
            "Equal-score careers written in reverse name order. Reopening one registered career and deleting its playable slot leave the sorted name list intact.",
            Enumerable.Range(1, 12).Select(index => $"Captain {index:D2}").ToArray());
        yield return new("CAR-030.career.roll-breakdown", null,
            records.All(entry => entry.FinalDifficulty == Difficulty.SeaDog && entry.Fame.Length == 7),
            "All real archived ending records returned by the roll retain the final preset and seven category values. UI presentation and dated recap behavior are separate.", true);
    }
}
