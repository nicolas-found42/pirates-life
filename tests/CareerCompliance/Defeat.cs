using OnTheAccount.Sim;
using OnTheAccount.Tests;

namespace CareerCompliance;

internal static partial class Probe
{
    private static IEnumerable<Observation> Recovery()
    {
        var withPrizes = DefeatFixture();
        withPrizes.Player.Fit(crew: 100);
        withPrizes.State.Equipment[Gear.Lockpicks] = 2;
        withPrizes.State.Prizes.Add(new Prize
        {
            Name = "Spare Sloop", Kind = "sloop", Hull = .9, Sails = .9, Guns = 8, Ship = -1,
        });
        withPrizes.State.Prizes.Add(new Prize
        {
            Name = "The Larger Prize", Kind = "brigantine", Hull = .9, Sails = .9, Guns = 12, Ship = -1,
        });
        var captor = PlaceCaptor(withPrizes);
        var before = withPrizes.Day;
        withPrizes.Defeated(captor, sunk: false);
        yield return new("CAR-033.career.spare-hull", null,
            new object[] { withPrizes.AtSea, withPrizes.State.Flagship, withPrizes.Player.Kind, withPrizes.Company.Chest,
                withPrizes.State.Equipment[Gear.Lockpicks], withPrizes.Day - before, withPrizes.Scene is null },
            "Staged crown defeat with two existing prizes, 2,000 chest and retained lockpicks. Verify the actual command transfer, retained half share, unchanged day and no prison scene.",
            new object[] { true, "The Larger Prize", "brigantine", 1000, 2, 0, true });

        var prisoner = DefeatFixture();
        Defeat(prisoner);
        var ransom = Choice(prisoner, "ransom");
        var prisonerDay = prisoner.Day;
        prisoner.Choose("ransom");
        yield return new("CAR-034.career.ransom-and-release", null,
            new object[] { ransom.Label, ransom.Closed is null, prisoner.Company.Fortune,
                prisoner.Loss?.Days ?? -1, Math.Round(prisoner.Day - prisonerDay) },
            "Accept the ransom in the playable sea-defeat scene at 1,000 spendable pesos. Measure the printed quote, actual debit and days at release.",
            new object[] { "Pay 500 pesos", true, 500, 60, 60 });
        var poor = DefeatFixture();
        poor.Company.ProtectedSavings = 701;
        Defeat(poor);
        var red = DefeatFixture();
        Done(red.Hoist(new Ensign(Colours.Red)));
        Defeat(red);
        yield return new("CAR-034.career.ransom-blockers", null,
            new[] { Choice(poor, "ransom").Closed?.Contains("299", StringComparison.Ordinal) == true,
                Choice(red, "ransom").Closed?.Contains("red flag", StringComparison.Ordinal) == true },
            "Capture with 299 spendable and 701 protected savings, and capture under red colors with full spendable funds. Ransom is closed for the distinct reasons.",
            new[] { true, true });

        var wait = DefeatFixture();
        Defeat(wait);
        wait.Choose("wait");
        yield return new("CAR-039.career.release-crew-floor", 40, wait.Player.Crew,
            "Read the actual ship's hands after choosing the full prison wait, compared with the original documented floor on release. Original case can retain more than its floor.", 30);
        yield return new("CAR-037.career.replacement-voyage", null,
            new object[] { wait.Player.Kind, wait.LeavePort().Done, wait.Player.Crew, wait.Company.Cargo[Good.Provisions],
                wait.Loss?.Days ?? -1, wait.Loss?.Next?.Contains("30 hands", StringComparison.Ordinal) == true },
            "Wait out prison, compare the actual new ship and manifest to the loss report and cast off from the release port.",
            new object[] { "sloop", true, 30, 10, 240, true });

        var chances = new List<double>();
        var durations = new List<bool>();
        for (var tier = 0; tier <= 2; tier++)
        {
            var attempt = DefeatFixture();
            if (tier != 0) attempt.State.Equipment[Gear.Lockpicks] = tier;
            Defeat(attempt);
            var option = Choice(attempt, "escape");
            chances.Add(Math.Round(option.Chance ?? -1, 2));
            durations.Add(option.Detail?.StartsWith($"{60 - 12 * tier} days", StringComparison.Ordinal) == true);
        }
        yield return new("CAR-035.career.lockpick-tiers", null, chances,
            "Read the three live prison escape choices on Landsman, from no lockpicks through both retained tiers.",
            new[] { .50, .63, .76 });
        yield return new("CAR-035.career.escape-time-quote", null, durations,
            "The time displayed by escape choices is 60, 48 and 36 days for the three tool conditions.",
            new[] { true, true, true });

        var failed = FirstFailedEscape();
        var second = Choice(failed, "escape");
        yield return new("CAR-040.career.escape-retry", null,
            new object[] { Math.Round(second.Chance ?? -1, 2), failed.WoundDays > 0,
                failed.Scene?.Now?.Story.Contains("60 days have passed", StringComparison.Ordinal) == true },
            "Select the first deterministic failed Landsman escape from seeds 1–12, then inspect the live second chance, injury and pending elapsed days.",
            new object[] { .75, true, true });

        var marooned = DefeatFixture();
        marooned.State.Equipment[Gear.Signal] = 2;
        Defeat(marooned, sunk: true);
        var title = marooned.Scene?.Title;
        var fire = Choice(marooned, "fire");
        marooned.Choose("boat");
        yield return new("CAR-036.career.flare-and-boat", null,
            new object[] { title ?? "absent", fire.Label, Math.Round(fire.Chance ?? -1, 2), marooned.Loss?.Days ?? -1,
                marooned.State.CrewStash is null },
            "Stage a sinking with a retained signal flare, read the actual signal option, then build the boat and record the arrival and absence of a prison stash.",
            new object[] { "Marooned", "Raise your signal flare", .76, 120, true });

        var loyal = DefeatFixture(loyal: true);
        Defeat(loyal);
        loyal.Choose("wait");
        var recovered = Reopen(loyal);
        var claimReady = recovered.HasCrewStashHere && recovered.Company.Chest == 0;
        Done(recovered.RecoverCrewStash());
        yield return new("CAR-037.career.loyal-stash-recovery", null,
            new object[] { loyal.Loss?.Days ?? -1, claimReady, recovered.Company.Chest > 0,
                recovered.State.Fittings.Contains(Fitting.ChainShot), recovered.Company.Cargo[Good.Luxuries] > 0,
                recovered.State.Prizes.Count > 0, !recovered.HasCrewStashHere },
            "A loyal hired officer shortens the staged prison release to 160 days. Reopen the released career and use the actual crew stash action to recover gold, cargo, fittings and the tender.",
            new object[] { 160, true, true, true, true, true, true });

        var least = DefeatFixture();
        least.State.Equipment[Gear.Lockpicks] = 2;
        least.State.Equipment[Gear.Signal] = 1;
        var initial = least.State.Equipment.ToArray();
        Defeat(least);
        least.Choose("wait");
        var open = Reopen(least);
        yield return new("CAR-038.career.landsman-gear-survives", null,
            initial.All(entry => open.State.Equipment.GetValueOrDefault(entry.Key) == entry.Value),
            "Match both seeded gear tiers after Landsman captivity, a release and a new save. This establishes only the zero-loss preset, while exact original item loss rates remain unverified.", true);
    }

    private static Career DefeatFixture(ulong seed = 7, bool loyal = false)
    {
        var c = new Career(GameData.Rules, seed, difficulty: Difficulty.Landsman);
        if (loyal)
        {
            c.Company.Fortune = 2000;
            Done(c.RecruitOfficer(c.Candidates.First()));
            c.State.Officers.Single().Loyalty = 85;
            c.State.Fittings.Add(Fitting.ChainShot);
            c.State.Fittings.Add(Fitting.CopperPlating);
        }
        Done(c.LeavePort());
        c.Company.Chest = 2000;
        c.Company.Fortune = 1000;
        c.Company.Cargo[Good.Luxuries] = 10;
        c.State.Standing[Nation.Spain] = -60;
        return c;
    }

    private static void Defeat(Career career, bool sunk = false) => career.Defeated(PlaceCaptor(career), sunk);

    private static Ship PlaceCaptor(Career c)
    {
        var enemy = c.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Warship });
        var at = new Vec2(300, -300);
        c.Player.MoveTo(at, 90, 5);
        enemy.Lying = false;
        enemy.To = "santiago";
        enemy.Position = at + new Vec2(80, 0);
        enemy.Way = c.Rules.Chart.RouteFrom(enemy.Position, enemy.To);
        enemy.Along = 0;
        c.State.UntilLooked = 0;
        c.Step();
        return c.World.Find(enemy.Ship) ?? throw new InvalidOperationException("The staged Spanish warship did not appear.");
    }

    private static SceneChoice Choice(Career career, string key) =>
        career.Scene?.Now?.Choices.Single(choice => choice.Key == key)
        ?? throw new InvalidOperationException($"No {key} choice in the staged defeat.");

    private static Career FirstFailedEscape()
    {
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var c = DefeatFixture(seed);
            Defeat(c);
            c.Choose("escape");
            if (c.Scene is not null) return c;
        }
        throw new InvalidOperationException("The 12 seeded prison escapes all succeeded.");
    }
}
