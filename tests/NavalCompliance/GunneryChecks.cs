using OnTheAccount.Sim;

internal sealed partial class Probe
{
    private void GunneryChecks()
    {
        var (elapsed, count, committed) = Ripple();
        Observe("NAV-032", "ripple", null, elapsed,
            "World.Fire, cannon-discharge events, 48 mounted guns at 225 m. Audit NAV-032 measures OTA cadence; PC continuation is random.",
            .750, .001, "s");
        Observe("NAV-032", "ammo-commitment", null, count == 24 && committed,
            "Full broadside while switching to Chain and turning after the first muzzle.", true);
        Observe("NAV-032", "lost-guns", null, Ripple(interrupt: true).Count,
            "World.Fire and a simulated gun loss ten updates into the ripple.", 6);

        Observe("NAV-033", "ready", 5.952, ReadyAfter(),
            "NAV-033 PC counter floor(8×12×100/50)=192 eligible updates at nominal 31 ms. World measures fully Ready after firing a real broadside.",
            5.952, .018, "s");
        Observe("NAV-034", "ready-after-casualties", 5.952, ReadyAfter(180),
            "NAV-034 original reload counter does not reread crew. Sloop fires with 48 hands; 24 remain after 180 OTA updates, with no sail work.",
            8.675, .035, "s");
        Observe("NAV-016", "reload-paused", null, ReadyAfter(reef: true) > ReadyAfter() + .5,
            "World spends time working canvas after a broadside at equal crew. Checks reload delay only.", true);

        var stockRanges = Enum.GetValues<Shot>().Select(shot => ProjectileReach(shot, powder: false)).ToArray();
        var powderRanges = Enum.GetValues<Shot>().Select(shot => ProjectileReach(shot, powder: true)).ToArray();
        for (var i = 0; i < stockRanges.Length; i++)
        {
            var shot = Enum.GetValues<Shot>()[i].ToString().ToLowerInvariant();
            Observe("NAV-021", $"{shot}-stock-reach", new[] { 240, 120, 80 }[i], stockRanges[i],
                "NAV-021 PC base shot table converted with 40 m per entry. Fired projectile travel with fixed target beyond reach and flight jitter isolated.",
                new[] { 240, 120, 80 }[i], .1, "m");
            Observe("NAV-021", $"{shot}-powder-reach", new[] { 320, 160, 120 }[i], powderRanges[i],
                "NAV-021 PC powder shot entries 8/4/3 converted at 40 m. Fired projectile travel isolates the powder fitting from the career commitment limit.",
                new[] { 276, 138, 92 }[i], .1, "m");
        }

        AimAndTrajectory();
        HitConversion();
        Damage();
    }

    private (double Elapsed, int Count, bool Committed) Ripple(bool interrupt = false)
    {
        var world = Ocean(17);
        var player = world.AddShip(ships["ship_of_the_line"], default, 0);
        var target = world.AddShip(ships["frigate"], new(225, 0), 0);
        player.Fit(guns: 48);
        world.Step(new Command.CutClock(true), new Command.HoldWind(0, 0), new Command.Engage(target.Id, false));
        world.Step(new Command.Fire(target.Id));
        var start = world.Tick;
        var end = start;
        var count = 0;
        var committed = true;
        for (var step = 0; step <= 60; step++)
        {
            foreach (var fire in world.Events.OfType<WorldEvent.CannonDischarged>().Where(fire => fire.By == player))
            {
                count++;
                end = world.Tick;
                committed &= fire.Shot == Shot.Round;
            }
            if (!world.Firing(player)) break;
            if (step == 10 && interrupt) player.Fit(guns: 2);
            world.Step(new Command.LoadShot(player.Id, Shot.Chain), new Command.SetHelm(player.Id, 1));
        }
        return ((end - start) * World.TickSeconds, count, committed && player.Shot == Shot.Chain);
    }

    private double ReadyAfter(int? casualtyTick = null, bool reef = false)
    {
        var world = Ocean(17);
        var player = world.AddShip(ships["sloop"], default, 0);
        var target = world.AddShip(ships["frigate"], new(225, 0), 0);
        player.Fit(crew: 48, guns: 12);
        world.Step(new Command.CutClock(true), new Command.HoldWind(0, 0), new Command.Engage(target.Id, false));
        world.Step(new Command.Fire(target.Id));
        Require(!player.Ready, "Reload fixture failed to fire");
        for (var tick = 0; tick < 1_200; tick++)
        {
            if (tick == casualtyTick) player.Fit(crew: 24);
            if (reef && tick == 30) world.Step(new Command.SetSail(player.Id, Sail.Reduced));
            else world.Step();
            if (player.Ready) return (tick + 1) * World.TickSeconds;
        }
        return -1;
    }

    private double ProjectileReach(Shot shot, bool powder)
    {
        var shooter = new Ship(0, ships["sloop"], default, 0);
        var target = new Ship(1, ships["frigate"], new(500, 0), 0);
        if (powder)
        {
            var factor = careerData.Fittings.Types[Fitting.FinePowder].Factor;
            shooter.Effects = shooter.Effects with { Range = factor, Powder = factor };
        }

        shooter.Fit(guns: 2);
        shooter.Prepare(shot);
        var guns = new Gunnery();
        Require(guns.Fire(shooter, target, tuning.Gunnery with { FlightError = 0 }, new SimRandom(7), []),
            "Range fixture did not fire");
        return guns.Balls.Single().Carries;
    }

    private void AimAndTrajectory()
    {
        var world = Ocean(17);
        var player = world.AddShip(ships["sloop"], default, 0);
        var bow = world.AddShip(ships["sloop"], new(0, -60), 0);
        var port = world.AddShip(ships["sloop"], new(-80, 0), 0);
        world.Step(new Command.CutClock(true), new Command.HoldWind(0, 0),
            new Command.Engage(bow.Id, false), new Command.Engage(port.Id, false));
        var explicitBow = world.FireTarget(bow.Id) == bow;
        world.Step(new Command.Fire());
        var firesToPort = world.Events.OfType<WorldEvent.CannonDischarged>().Any(fire => fire.By == player && fire.Side == Side.Port);
        Observe("NAV-031", "explicit-versus-automatic-target", false, explicitBow && firesToPort,
            "NAV-031 PC automatic weighting lacks OTA explicit target priority. OTA explicitly chooses bow and separately fires port at the other candidate.",
            true);

        var initialOffsets = Enumerable.Range(1, 256).Select(seed => SingleShot((ulong)seed, Shot.Round, aimed: false)).ToArray();
        Observe("NAV-035", "unaimed-opening-scatter", 0, initialOffsets.Max(ball => Angles.Between(90, ball.Velocity.Bearing)),
            "NAV-035 PC unaimed first muzzle is square to beam. Seeded 256 one-gun OTA discharges with AimedShare=0.",
            25.0 / 6, .05, "degrees");
        foreach (var shot in Enum.GetValues<Shot>())
        {
            var ball = SingleShot(1, shot, aimed: true);
            Observe("NAV-036", $"{shot.ToString().ToLowerInvariant()}-flight-speed", null, ball.Velocity.Length,
                "Velocity of the actual opening projectile. PC uses distance per original tick and no independent absolute speed oracle is asserted here.",
                shot == Shot.Round ? 51.6 : 38.7, .001, "m/s");
        }
        var jitter = initialOffsets.Max(ball => Math.Abs(ball.Carries - 90) / ball.Velocity.Length);
        Observe("NAV-036", "flight-jitter-extent", .155, jitter,
            "NAV-036 PC jitter extends five nominal 31 ms steps. OTA measures the largest absolute flight-range offset over 256 fixed-geometry shots.",
            .155, .003, "s");
    }

    private Ball SingleShot(ulong seed, Shot shot, bool aimed)
    {
        var by = new Ship(0, ships["sloop"], default, 0) { AimedShare = aimed ? 1 : 0 };
        var at = new Ship(1, ships["sloop"], new(90, 0), 0);
        by.Fit(guns: 2);
        by.Prepare(shot);
        var guns = new Gunnery();
        Require(guns.Fire(by, at, tuning.Gunnery, new SimRandom(seed), []), "Single-shot fixture failed to fire");
        return guns.Balls.Single();
    }

    private GunneryTuning ForceDamage(string kind) => tuning.Gunnery with
    {
        Shots = new(tuning.Gunnery.Shots)
        {
            [Shot.Round] = tuning.Gunnery.Shots[Shot.Round] with
            {
                Nothing = 0, Hull = kind == "hull" ? 1 : 0, Sails = kind == "sails" ? 1 : 0,
                Guns = kind == "guns" ? 1 : 0, Crew = kind == "crew" ? 1 : 0,
            },
        },
    };

    private void HitConversion()
    {
        var config = ForceDamage("hull");
        var normalPowers = new[] { .8, 1, 1.16, 1.32 };
        var hits = new int[normalPowers.Length];
        var contacts = 0;
        for (ulong seed = 1; seed <= 2048; seed++)
        {
            if (!Converts(config with { EnemyLuck = 1 }, seed, 1)) continue;
            contacts++;
            for (var i = 0; i < hits.Length; i++)
                if (Converts(config, seed, normalPowers[i])) hits[i]++;
        }
        Require(contacts > 500, "Conversion fixture has too few geometric contacts");
        for (var i = 0; i < hits.Length; i++)
        {
            var name = new[] { "landsman", "able-seaman", "sea-dog", "terror" }[i];
            Observe("NAV-030", $"conditional-conversion-{name}", i == 3 ? 1 : null, (double)hits[i] / contacts,
                $"NAV-030: PC post-capture incoming damage at difficulties ≥3 always passes the luck roll. OTA pairs 2,048 one-round trials; {contacts} verified contacts at luck=1. Lower PC levels lack a safe one-to-one mapping.",
                new[] { .30, .375, .435, .495 }[i], .042, "share");
        }

        bool Converts(GunneryTuning guns, ulong seed, double accuracy)
        {
            var flagship = new Ship(0, ships["sloop"], new(90, 0), 0);
            var shooter = new Ship(1, ships["sloop"], default, 0) { AimedShare = .3 };
            shooter.Fit(guns: 2);
            var gunnery = new Gunnery();
            var random = new SimRandom(seed);
            List<WorldEvent> events = [];
            Require(gunnery.Fire(shooter, flagship, guns, random, events, accuracy), "Incoming shot did not start");
            for (var tick = 0; tick < 180 && gunnery.Balls.Count > 0; tick++)
                gunnery.Step([flagship, shooter], guns, random, events, World.TickSeconds, null);
            return events.OfType<WorldEvent.BallHit>().Any(hit => hit.Ship == flagship && hit.HullLost > 0);
        }
    }

    private void Damage()
    {
        double[] RollDamage(string kind, bool reduced = false, bool strongFrames = false, double casualtyShare = 1)
        {
            var rules = ForceDamage(kind);
            var gunboat = new Ship(0, ships["sloop"], default, 0);
            var shell = new Ball(gunboat, gunboat, Shot.Round, default, new(50, 0), 180);
            shell.Fly(4);
            var samples = new double[1024];
            for (var i = 0; i < samples.Length; i++)
            {
                var target = new Ship(1, ships["sloop"], new(200, 0), 0);
                if (reduced)
                    target = Ship.Restore(target.Save() with { Sail = Sail.Reduced, SailSet = 0 }, target.Class);
                target.Effects = target.Effects with
                {
                    HullGuard = strongFrames ? careerData.Fittings.Types[Fitting.StrongFrames].Factor : 1,
                    CasualtyShare = casualtyShare,
                };
                target.Fit(crew: 75);
                target.Take(shell, rules, new SimRandom((ulong)i + 1));
                samples[i] = kind switch
                {
                    "hull" => 1 - target.Hull,
                    "sails" => 1 - target.Sails,
                    _ => 75 - target.Crew,
                };
            }
            return samples;
        }

        var hull = RollDamage("hull");
        var full = RollDamage("sails");
        var reefed = RollDamage("sails", reduced: true);
        var ordinary = RollDamage("crew");
        var frames = RollDamage("hull", strongFrames: true);
        var treated = RollDamage("crew", casualtyShare: 1 / 1.16);
        Observe("NAV-038", "sloop-hull-maximum", .38, hull.Max(),
            "NAV-038 PC size 4 gets 1–38 integer damage. 1,024 OTA forced, non-raking unarmored impacts, no powder.", .3746, .0018, "share");
        Observe("NAV-039", "full-sail-maximum", .25, full.Max(),
            "NAV-039 PC size 4 full-sail ceiling. Seeded OTA impact branch with full sail.", .2497, .0017, "share");
        Observe("NAV-039", "reduced-sail-maximum", .12, reefed.Max(),
            "NAV-039 PC size 4 battle-sail ceiling. Seeded OTA impact branch at fully reduced canvas.", .1299, .0017, "share");
        Observe("NAV-127", "sloop-crew-maximum", 7, ordinary.Max(),
            "NAV-127 PC 1+rand%(3+floor(75/16)). Maximum of 1,024 OTA crew-only impacts at 75 fighting hands.", 8, unit: "hands");
        var pcArmorMean = Enumerable.Range(0, 100).Average(roll => 1 + roll / 4);
        var pcPlainMean = Enumerable.Range(0, 150).Average(roll => 1 + roll / 4);
        Observe("NAV-023", "strong-frames", pcArmorMean / pcPlainMean, frames.Average() / hull.Average(),
            "NAV-023 PC mean of 1+floor(roll/4) across 100 armored and 150 unarmored outcomes. OTA matched 1,024 unarmored and fitted impacts.", .8, .015, "ratio");
        Observe("NAV-040", "immediate-treatment", false, treated.Average() < ordinary.Average() * .9 && treated.Average() > ordinary.Average() * .82,
            "NAV-040 PC surgeon credit applied after battle. OTA matches hits with an isolated skill-two casualty share, measuring crew saved during battle.", true);
    }
}
