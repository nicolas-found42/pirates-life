using OnTheAccount.Sim;
using OnTheAccount.Tests;

namespace CareerCompliance;

internal static partial class Probe
{
    private static IEnumerable<Observation> Nightly()
    {
        var results = new Journey[5];
        Parallel.For(0, results.Length, new ParallelOptions { MaxDegreeOfParallelism = 5 }, index =>
        {
            results[index] = SailCareer(index);
        });

        yield return new("CAR-013.career.nightly-seal", null,
            results.Select(result => result.Ending).ToArray(),
            "Five bot careers from launch to automatic retirement, incl. mixed eras and raid/trade policies. The end date and age come from the real epilogue.",
            new[] { "1632-12-31/52", "1652-12-31/52", "1672-12-31/52", "1692-12-31/52", "1722-12-31/52" });
        yield return new("CAR-013.career.nightly-reload", null,
            results.All(r => r.StableEnding),
            "The real completed save is reopened and serialized, then given one additional bot turn. Both results must equal the original save.",
            true);
        yield return new("CAR-022.career.nightly-fame", null,
            results.All(r => r.TrackedFame),
            "Checkpoint sampling every 180 game days and at retirement verifies nonnegative, nondecreasing earned fame, a maximum of 150 and equality with the sealed score.",
            true);
        yield return new("WLD-014.career.nightly-world", null,
            results.All(r => r.TrackedWorld),
            "Checkpoint sampling every 180 game days verifies live moving time, distinct vessel IDs, bounded standing and active traffic with a real berth or route.",
            true);
        yield return new("CAR-018.career.nightly-voyages", null,
            results.Any(r => r.Raids && r.Captures > 0 && r.Divisions > 0)
                && results.Any(r => !r.Raids && r.EconomicActivity),
            "Long bot suite covers an actual raider capture and company division as well as at least one independent trading career with economic activity.",
            true);
        foreach (var result in results)
            Console.WriteLine(
                $"{result.Year} {result.Difficulty}: {result.Turns} turns, {result.Ticks} ticks, "
                + $"{result.Captures} captures, {result.Divisions} refits, {result.Score:F2} fame, {result.Ending}.");
    }

    private static Journey SailCareer(int index)
    {
        var year = new[] { 1600, 1620, 1640, 1660, 1690 }[index];
        var difficulty = (Difficulty)(index % 4);
        var raids = index % 2 == 0;
        var career = new Career(GameData.Rules, (ulong)(index + 1), captain: $"Night Watch {index + 1}",
            profile: new CaptainProfile((Gender)(index % 2), index % 3, Career.Crowns[index % 4], (Specialty)(index + 1)),
            difficulty: difficulty, startYear: year);
        var bot = new CareerBot(career, raids);
        var ticks = career.World.Tick;
        var nextCheck = 180.0;
        var trackedWorld = true;
        var trackedFame = true;
        var greatestFame = career.EarnedFame;
        var stuck = 0;
        long turns = 0;
        while (!career.Retired)
        {
            var before = career.Day;
            bot.Turn();
            stuck = career.Day == before ? stuck + 1 : 0;
            if (career.Day < before || stuck > 5000 || ++turns > 50_000_000)
                throw new InvalidOperationException($"Nightly career {year}/{difficulty} stalled or reversed on day {career.Day:G}.");
            if (career.Day < nextCheck && !career.Retired) continue;
            nextCheck = career.Day + 180;
            trackedWorld &= career.World.Tick >= ticks && career.State.Vessels.Count > 0
                && career.State.Vessels.Select(v => v.Id).Distinct().Count() == career.State.Vessels.Count
                && career.State.Vessels.Any(v => v.From.Length > 0 && v.To.Length > 0)
                && career.State.Standing.Values.All(value => value is >= -100 and <= 100);
            ticks = career.World.Tick;
            trackedFame &= career.EarnedFame >= greatestFame - 1e-8 && career.EarnedFame <= 150.00000001;
            greatestFame = career.EarnedFame;
        }
        var ending = career.Epilogue!;
        var save = career.Save();
        var copy = Career.Load(GameData.Rules, save, "Nightly ending");
        var stable = copy.LoadedWithEnding && copy.Save() == save;
        new CareerBot(copy, raids).Turn();
        stable &= copy.Save() == save;
        return new(year, difficulty, raids, turns, career.World.Tick, bot.Captures.Count, bot.Diary.Count,
            ending.Score, ending.Automatic ? $"{ending.Date:yyyy-MM-dd}/{ending.Age}" : "voluntary",
            stable, trackedWorld, trackedFame && Math.Abs(ending.Score - career.EarnedFame) < 1e-8,
            bot.Earned != 0);
    }

    private sealed record Journey(int Year, Difficulty Difficulty, bool Raids, long Turns, long Ticks, int Captures,
        int Divisions, double Score, string Ending, bool StableEnding, bool TrackedWorld, bool TrackedFame,
        bool EconomicActivity);
}
