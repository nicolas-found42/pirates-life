using OnTheAccount.Sim;
using OnTheAccount.Tests;

namespace CareerCompliance;

internal static partial class Probe
{
    private static IEnumerable<Observation> Fast(string output) =>
        QuestCareers().Concat(Archives(output)).Concat(Opening()).Concat(SignupCampaign())
            .Concat(Logs(output)).Concat(Accounting()).Concat(Promotion()).Concat(CareerRollChecks(output))
            .Concat(Specialties()).Concat(Recovery()).Concat(WorldEvents()).Concat(PoliticalScenarios());

    private static Career Start(
        Difficulty difficulty = Difficulty.AbleSeaman, int year = 1690, Nation nation = Nation.England,
        Specialty specialty = Specialty.Gunnery, bool home = false, int portrait = 2, ulong seed = 7) =>
        new(GameData.Rules, seed, profile: new CaptainProfile(Gender.Woman, portrait, nation, specialty),
            difficulty: difficulty, startYear: year, homePort: home);

    private static void Done(Reply result)
    {
        if (!result.Done) throw new InvalidOperationException($"Career action failed: {result.Text}");
    }

    private static Career Reopen(Career career) => Career.Load(career.Rules, career.Save(), "Compliance fixture");

    private static IEnumerable<Observation> Opening()
    {
        var years = new[] { 1600, 1620, 1640, 1660, 1680, 1690 };
        var openings = years.Select(year => Start(year: year, home: true)).ToArray();
        yield return new("CAR-003.career.opening-years", years[..^1], openings.Select(c => c.Date.Year).ToArray(),
            "Actual career constructors from the shipping data, compared with the five PC sign-up years in CAR-003. This measures initialized years and leaves menu availability to a UI probe.", years);
        yield return new("CAR-003.career.default-year", 1660, new Career(GameData.Rules, 7).Date.Year,
            "Default simulation constructor viewed at its first world date, compared with the PC default year recorded in CAR-001. Title menu defaults are separate.", 1690);
        var latest = openings[^1];
        yield return new("CAR-003.career.default-markets", null,
            new[] { latest.ActivePorts.Count(), latest.IsActivePort("coro") ? 1 : 0, latest.IsActivePort("gibraltar") ? 1 : 0 },
            "Shipping 1690 world after captain creation, recording active market count and the Coro and Gibraltar ports.", new[] { 53, 1, 1 });
        yield return new("CAR-003.career.era-sovereignty", null, openings.Select(c => c.RulerOf("portRoyal").ToString()).ToArray(),
            "Port Royal's effective ruler from the initialized political state across the six 1600–1690 eras.",
            new[] { "Spain", "Spain", "Spain", "England", "England", "England" });
        yield return new("CAR-003.career.era-wars", null,
            openings.Select(c => c.AtWar(Nation.France, Nation.Spain)).ToArray(),
            "France and Spain's actual pair state from the six distinct opening simulations.",
            new[] { false, true, true, true, true, true });

        var host = Reopen(Start(year: 1660, home: true));
        var haven = Reopen(Start(year: 1660));
        var easy = Start(year: 1660, difficulty: Difficulty.Landsman);
        yield return new("CAR-002.career.berth", null,
            new[] { host.State.InPort, haven.State.InPort, host.RulerOf(host.State.InPort!).ToString(),
                haven.RulerOf(haven.State.InPort!).ToString() },
            "Same England captain launched with the home option and the haven option, then saved and reopened. This measures the resulting berth and ruler, separately from the preview UI.",
            new[] { "barbados", "tortuga", "England", "Pirates" });
        yield return new("CAR-004.career.1660-english-manifest", new object[] { "sloop", 40, 8, 100 },
            new object[] { host.Player.Kind, host.Player.Crew, host.Player.Guns, host.Company.Fortune },
            "Loaded 1660 English Able Seaman manifest compared with the audited PC 1660 English start table before its Apprentice bonus.",
            new object[] { "brigantine", 46, 20, 1000 });
        yield return new("CAR-004.career.beginner-bonus", 500, easy.Company.Fortune - host.Company.Fortune,
            "Matched 1660 English captains at Able Seaman and Landsman, compared with the PC Apprentice opening bonus.",
            500);
        yield return new("CAR-005.career.profile-roundtrip", null,
            host.State.Profile == new CaptainProfile(Gender.Woman, 2, Nation.England, Specialty.Gunnery)
                && host.ChangeDifficulty(Difficulty.Terror).Done
                && Reopen(host).State.Profile == host.State.Profile,
            "Capture appearance and background from the saved profile after changing difficulty and reloading. This measures the retained portrait choice, separately from the ending's rendered image.",
            true);
        var presets = Enum.GetValues<Difficulty>();
        yield return new("CAR-006.career.difficulty-count", 5, presets.Length,
            "Four presets exercised through Career.ChangeDifficulty, alongside the PC's five experience levels.", 4);
        var enemy = new List<double>();
        foreach (var preset in presets)
        {
            Done(host.ChangeDifficulty(preset));
            enemy.Add(Math.Round(host.World.EnemyAccuracy, 2));
            enemy.Add(Math.Round(host.World.EnemyReloading, 2));
        }
        yield return new("CAR-006.career.enemy-aim-and-reload", null, enemy,
            "Enemy accuracy and reload factors in the instantiated world after each in-career change, before combat caps.",
            new[] { .80, .80, 1.00, 1.00, 1.16, 1.16, 1.32, 1.32 });
    }

    private static IEnumerable<Observation> Logs(string output)
    {
        var career = Start(home: true);
        var offer = career.Offers.First(mission => career.CannotTake(mission) is null);
        Done(career.Accept(offer));
        var missionStart = career.Log[^1];
        var initial = career.Log.Count;
        var folder = new SaveFolder(Path.Combine(output, "career-log-saves"));

        foreach (var checkpoint in new[] { 79, 80, 81, 399, 400, 401, 999 })
        {
            for (var i = initial + 1; i <= checkpoint; i++)
                Done(career.RenameFleetVessel(null, $"Marker {i:D4}"));
            initial = checkpoint;
            folder.Write("Chronicle", career.Save());
            career = Career.Load(career.Rules, folder.Read("Chronicle"), "Chronicle");
            var lost = checkpoint <= 400 ? 0 : ((checkpoint - 401) / 100 + 1) * 100;
            var oldest = career.Log[0].Text;
            var last = career.Log[^1].Text;
            yield return new($"SYT-028.career.live-{checkpoint}", checkpoint,
                career.Log.Count, $"Real rename actions reached a cumulative {checkpoint} log lines, then the slot was written and reopened. Reference is the PC standard writer's 999 eligible-record capacity.", checkpoint - lost);
            yield return new($"SYT-028.career.marker-{checkpoint}", null,
                last.EndsWith($"Marker {checkpoint:D4}.", StringComparison.Ordinal)
                    && (lost == 0 || oldest.EndsWith($"Marker {lost + 1:D4}.", StringComparison.Ordinal)),
                "The first retained and latest generated markers verify order and prune behavior after an actual save and reload.", true);
        }

        var taken = career.Orders.Single(mission => mission.Id == offer.Id);
        yield return new("SYT-028.career.orders-survive", null,
            !career.Log.Contains(missionStart) && taken.State == Progress.Taken && taken.Story == offer.Story
                && taken.Until == offer.Until && taken.Title == offer.Title,
            "The acceptance log line was pruned through live actions. The resumed mission kept its title, deadline, active status and Orders brief.", true);

        // Use precisely identified synthetic lines to exercise a large imported save through the same production loader.
        career.State.Log.Clear();
        career.State.Log.AddRange(Enumerable.Range(1, 999).Select(i => new LogLine(career.Day, LogKind.Sea, $"Imported marker {i:D4}")));
        folder.Write("Imported Chronicle", career.Save());
        var imported = Career.Load(career.Rules, folder.Read("Imported Chronicle"), "Imported Chronicle");
        yield return new("SYT-028.career.import-999-roundtrip", new object[] { 999, true, true },
            new object[] { imported.Log.Count, imported.Log[0].Text == "Imported marker 0001", imported.Log[^1].Text == "Imported marker 0999" },
            "Synthetic 999-line chronicle saved and reopened, compared with the matching PC 999-line imported profile. This measures storage and marker retention, independent of the UI.", new object[] { 999, true, true });
        Done(imported.RenameFleetVessel(null, "Imported append"));
        folder.Write("Imported Chronicle", imported.Save());
        imported = Career.Load(career.Rules, folder.Read("Imported Chronicle"), "Imported Chronicle after append");
        yield return new("SYT-028.career.append-imported", null,
            new object[] { imported.Log.Count, imported.Log[0].Text, imported.Log[^1].Text.EndsWith("Imported append.", StringComparison.Ordinal) },
            "One game action appended to an oversized imported chronicle before saving and opening again, exercising the batch prune policy.",
            new object[] { 900, "Imported marker 0101", true });
    }
}
