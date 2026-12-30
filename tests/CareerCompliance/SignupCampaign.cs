using OnTheAccount.Sim;
using OnTheAccount.Tests;

namespace CareerCompliance;

internal static partial class Probe
{
    private static readonly Difficulty[] SignupLevels =
        [Difficulty.Landsman, Difficulty.AbleSeaman, Difficulty.SeaDog, Difficulty.Terror];
    private static readonly Nation[] SignupPatrons =
        [Nation.England, Nation.Spain, Nation.France, Nation.Netherlands];

    private static IEnumerable<Observation> SignupCampaign()
    {
        int[] years = [1600, 1620, 1640, 1660, 1680, 1690];
        Specialty[] specialties = [Specialty.Gunnery, Specialty.Cunning, Specialty.Charm,
            Specialty.Medicine, Specialty.Navigation];
        int profiles = 0, manifests = 0, english = 0, latest = 0;
        foreach (var year in years)
        foreach (var difficulty in SignupLevels)
        foreach (var specialty in specialties)
        foreach (var home in new[] { false, true })
        {
            var captain = SignupStart(GameData.Rules, difficulty, 7, year, home, specialty);
            var rules = captain.Rules;
            var berth = Career.EmbarkationPort(rules, Nation.England, year, home);
            var kit = Career.StartingKitFor(rules, Nation.England, year, difficulty);
            if (captain.Date == new DateOnly(year, 3, 1) &&
                captain.State.Difficulty == difficulty &&
                captain.State.Profile == new CaptainProfile(Gender.Woman, 2, Nation.England, specialty))
                profiles++;
            if (captain.State.InPort == berth && captain.IsActivePort(berth) &&
                captain.State.Standing[Nation.England] == 5 && captain.Player.Kind == kit.Ship &&
                captain.Men == kit.Crew && captain.Player.Guns == kit.Guns &&
                captain.Purse == kit.Fortune && captain.Company.Cargo[Good.Provisions] == kit.Provisions)
                manifests++;

            if (year == 1660)
            {
                var restored = Career.Load(rules, captain.Save(), "Signup compliance");
                if (restored.State.InPort == (home ? "barbados" : "tortuga") &&
                    restored.RulerOf(restored.State.InPort!) == (home ? Nation.England : Nation.Pirates) &&
                    restored.State.Profile == captain.State.Profile && restored.State.Difficulty == difficulty &&
                    restored.Date == new DateOnly(1660, 3, 1) &&
                    restored.State.Standing[Nation.England] == 5 && restored.Player.Kind == "brigantine" &&
                    restored.Men == 46 && restored.Player.Guns == 20 &&
                    restored.Purse == (difficulty == Difficulty.Landsman ? 1500 : 1000) &&
                    restored.Company.Cargo[Good.Provisions] == 10)
                    english++;
            }

            if (year == 1690 && captain.IsActivePort("coro") && captain.IsActivePort("gibraltar") &&
                SignupPatrons.All(a => SignupPatrons.Where(b => a != b)
                    .All(b => captain.AtWar(a, b) == (a == Nation.France || b == Nation.France))))
                latest++;
        }

        yield return new("CAR-003.career.signup-era-options", null, profiles,
            "Seed 7. Construct the six eras with four difficulty levels, five specialties and both berth choices. Check opening date and retained profile.", 240);
        yield return new("CAR-002.career.signup-preview-matrix", null, manifests,
            "For each English opening in the era matrix, compare the preview helpers with the created date's open port, patron standing, hull, crew, guns, cash and provisions.", 240);
        yield return new("CAR-004.career.signup-manifest-reload", null, english,
            "Save and reload all 1660 English openings in the matrix. Check the fixed kit, opening date, profile, allegiance and each of Barbados and Tortuga.", 40);
        yield return new("WLD-107.career.signup-1690-politics", null, latest,
            "All seed 7 English 1690 starts in the matrix have Coro and Gibraltar open, and France at war with England, Spain and the Netherlands.", 40);

        var markets = new[] { 1660, 1690 }.Select(year =>
        {
            var career = Start(year: year, home: true);
            string[] ports = ["barbados", "havana", "gibraltar", "coro"];
            var treasuries = ports.Select(id =>
            {
                if (!career.IsActivePort(id)) return null;
                var port = career.State.Ports[id];
                return new double[] { port.Wealth, port.Purse };
            }).ToArray();
            var wars = SignupPatrons.SelectMany((first, i) =>
                SignupPatrons.Skip(i + 1).Select(second => career.AtWar(first, second))).ToArray();
            return new { Ports = career.ActivePorts.Count(), Funds = treasuries, Wars = wars };
        }).ToArray();
        yield return new("CAR-003.career.signup-markets", null, markets,
            "Compare seed 7 English home starts in 1660 and 1690. Wealth and purse in Barbados, Havana, Gibraltar and Coro (null when closed). Wars in pair order England, Spain, France, Netherlands.",
            new[]
            {
                new { Ports = 52, Funds = new double[]?[] { [6270, 6270], [6270, 6270], [3040, 3040], null },
                    Wars = new[] { true, false, true, true, false, false } },
                new { Ports = 53, Funds = new double[]?[] { [6600, 6600], [6600, 6600], [3200, 3200], [3200, 3200] },
                    Wars = new[] { false, true, false, true, false, true } },
            });

        yield return new("CAR-006.career.engaged-reloading", null,
            SignupLevels.Select(SignupLoading).ToArray(),
            "Seed 7. Compare an engaged sloop and a non-opponent sloop after twelve ticks of partial loading. Check that the non-opponent still fires at factor one.",
            new[] { new[] { .8, 1 }, new[] { 1d, 1 }, new[] { 1.16, 1 }, new[] { 1.32, 1 } });

        var tuning = GameData.Tuning;
        var contactRules = new CareerRules(GameData.Rules.Data, tuning with { Gunnery = tuning.Gunnery with { EnemyLuck = 1 } },
            GameData.Weather, GameData.Ships, GameData.Temperaments, GameData.Boardings.Tuning, GameData.Chart);
        ulong[] seeds = [1, 3, 6, 12, 9, 10];
        var shots = seeds.Select(seed =>
        {
            var contact = SignupShot(contactRules, Difficulty.AbleSeaman, seed);
            var trials = SignupLevels.Select(level => SignupShot(GameData.Rules, level, seed)).ToArray();
            return new
            {
                Contact = contact.Hit,
                SamePath = trials.All(shot => shot.Velocity == contact.Velocity && shot.Range == contact.Range),
                Aim = trials.Select(shot => Math.Round(shot.Aim, 4)).ToArray(),
                Hits = string.Concat(trials.Select(shot => shot.Hit ? "1" : "0")),
            };
        }).ToArray();
        var expectedShots = new[] { "0000", "0000", "0111", "0011", "0001", "1111" }
            .Select((hits, index) => new { Contact = index != 0, SamePath = true, Aim = new[] { .80, 1, 1.16, 1.32 }, Hits = hits })
            .ToArray();
        yield return new("CAR-006.career.matched-enemy-fire", null, shots,
            "Matched 1660 English enemies at six seeds with an independent guaranteed hit on contact. Hold both hulls and wind fixed through impact. Include a geometry miss, a contact miss and each difficulty threshold.", expectedShots);

        var shore = SignupLevels.Select(level => new
        {
            Plan = SignupShore(level),
            Arrests = new[] { SignupArrest(level, 4), SignupArrest(level, 12) },
        }).ToArray();
        var baseline = shore[1].Plan.Exposure;
        yield return new("CAR-006.career.shore-pressure", null, shore.Select(x => new
            {
                Delta = Math.Round((x.Plan.Exposure - baseline) * 100, 6),
                x.Plan.Delay, x.Plan.Capped, x.Plan.Blocked, x.Arrests,
            }).ToArray(),
            "Closed Barbados at England standing −60. Compare daylight merchant entry at each preset and perform it at seeds 4 and 12. Check capped night exposure and a refused, unaffordable bribe.",
            new[] { -10d, 0, 8, 16 }.Select((delta, i) => new
            {
                Delta = delta, Delay = .25, Capped = new[] { .71, .81, .85, .85 }[i], Blocked = true,
                Arrests = new[] { i >= 2, i >= 1 },
            }).ToArray());
    }

    private static Career SignupStart(CareerRules rules, Difficulty level, ulong seed,
        int year = 1660, bool home = true, Specialty specialty = Specialty.Charm) =>
        new(rules, seed, profile: new CaptainProfile(Gender.Woman, 2, Nation.England, specialty),
            difficulty: level, startYear: year, homePort: home);

    private static Vec2 SignupEnemyPosition => new(4300, 1230);
    private static Vec2 SignupCaptainPosition => new(4390, 1230);

    private static (World World, Ship Enemy, Ship Captain) SignupEngage(Career career)
    {
        Done(career.LeavePort());
        var world = career.World;
        career.Player.MoveTo(SignupCaptainPosition, 0, 0);
        var enemy = world.AddShip(GameData.Ships["sloop"], SignupEnemyPosition, 0);
        enemy.Fit(guns: 2);
        world.Step(new Command.CutClock(true), new Command.SetHour(.23), new Command.HoldWind(0, 0),
            new Command.Engage(enemy.Id, false));
        if (world.Engagement?.Opponents.Contains(enemy) != true)
            throw new InvalidOperationException("The signup trial did not engage the sloop.");
        return (world, enemy, career.Player);
    }

    private static double[] SignupLoading(Difficulty level)
    {
        var (world, enemy, captain) = SignupEngage(SignupStart(GameData.Rules, level, 7));
        var control = world.AddShip(GameData.Ships["sloop"], new Vec2(4300, 1750), 0);
        control.Fit(guns: 2);
        if (world.Engagement!.Opponents.Contains(control))
            throw new InvalidOperationException("The loading control unexpectedly joined combat.");
        enemy.Emptied();
        control.Emptied();
        for (var i = 0; i < 12; i++)
            world.Step();
        var actual = enemy.Save().Loading;
        var neutral = control.Save().Loading;
        if (actual is <= 0 or >= 1 || neutral is <= 0 or >= 1)
            throw new InvalidOperationException("Loading must be in progress in both sloops.");
        control.Prepare(Shot.Round);
        if (!world.Fire(control, captain))
            throw new InvalidOperationException("The control failed to fire.");
        return [Math.Round(actual / neutral, 6), world.Balls.Single().AccuracyAgainstFlagship];
    }

    private static (bool Hit, double Aim, Vec2 Velocity, double Range) SignupShot(
        CareerRules rules, Difficulty level, ulong seed)
    {
        var (world, enemy, captain) = SignupEngage(SignupStart(rules, level, seed));
        if (!world.Fire(enemy, captain))
            throw new InvalidOperationException("The engaged sloop failed to fire.");
        var ball = world.Balls.Single();
        var hit = false;
        for (var step = 0; step < 180 && world.Balls.Count > 0; step++)
        {
            enemy.MoveTo(SignupEnemyPosition, 0, 0);
            captain.MoveTo(SignupCaptainPosition, 0, 0);
            world.Step();
            hit |= world.Events.OfType<WorldEvent.BallHit>().Any(e => e.Ship == captain);
        }
        if (world.Balls.Count != 0)
            throw new InvalidOperationException("The signup trial shot did not resolve.");
        return (hit, ball.AccuracyAgainstFlagship, ball.Velocity, ball.Carries);
    }

    private static Career SignupClosedBarbados(Difficulty level, ulong seed)
    {
        var career = SignupStart(GameData.Rules, level, seed);
        Done(career.LeavePort());
        career.State.Standing[Nation.England] = -60;
        var harbour = career.Rules.Chart.Map.Harbours["barbados"];
        career.Stand(harbour.Anchorage(), harbour.Seaward);
        return career;
    }

    private static (double Exposure, double Delay, double Capped, bool Blocked) SignupShore(Difficulty level)
    {
        var career = SignupClosedBarbados(level, 7);
        var plan = DaylightMerchant(career);
        career.State.Renown.Fear = 100;
        career.State.Ports["barbados"].Inspection = 80;
        var high = career.PlanCover(ShoreCover.Envoy, ShoreWatch.Night, ShoreBribe.None)!;
        (career.Company.Chest, career.Company.Fortune) = (0, 0);
        var blocked = career.PlanCover(ShoreCover.Merchant, ShoreWatch.Night, ShoreBribe.Generous)!;
        var day = career.Day;
        var reply = career.EnterUnderCover(ShoreCover.Merchant, ShoreWatch.Night, ShoreBribe.Generous);
        return (plan.Exposure, plan.Delay, Math.Round(high.Exposure, 6),
            blocked.Blocked != null && !reply.Done && !career.UnderCover && career.Day == day);
    }

    private static CoverPlan DaylightMerchant(Career career)
    {
        var plan = career.PlanCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None);
        if (plan is null || plan.Harbour != "barbados" || plan.Blocked != null)
            throw new InvalidOperationException("The daylight merchant approach must be available at Barbados.");
        return plan;
    }

    private static bool SignupArrest(Difficulty level, ulong seed)
    {
        var career = SignupClosedBarbados(level, seed);
        DaylightMerchant(career);
        var reply = career.EnterUnderCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None);
        var arrested = career.ArrestAshore != null;
        if (!career.UnderCover || reply.Done == arrested)
            throw new InvalidOperationException("The merchant outcome disagrees with the career's status.");
        return arrested;
    }
}
