using OnTheAccount.Sim;

internal sealed partial class Probe
{
    private void BattleChecks(CareerRules rules)
    {
        Interceptions();
        Escape(rules);
        OpeningFire(rules);
        EnemyPlans();
    }

    private void Interceptions()
    {
        foreach (var ally in new[] { false, true })
        {
            var world = Ocean(3, ForceDamage("hull"));
            var player = world.AddShip(ships["sloop"], default, 0);
            var target = world.AddShip(ships["sloop"], new(95, 0), 0);
            var extra = world.AddShip(ships["sloop"], new(76, 0), 0);
            var captain = world.AddCaptain(extra, Behaviour.Follower);
            world.Step(new Command.CutClock(true), new Command.HoldWind(0, 0), new Command.Engage(target.Id, false));
            if (ally) world.Join(captain, target);
            player.Effects = player.Effects with { Aiming = 100 };
            player.Fit(guns: 12);
            world.Step(new Command.Fire(target.Id));
            var fired = world.Events.OfType<WorldEvent.CannonDischarged>().Any(fire => fire.By == player);
            var hit = false;
            for (var tick = 0; tick < 180 && !hit; tick++)
            {
                extra.MoveTo(new(76, 0), 0, 0);
                world.Step();
                hit = world.Events.OfType<WorldEvent.BallHit>().Any(impact => impact.Ship == extra);
            }
            Observe("NAV-041", ally ? "ally-intercepts" : "neutral-intercepts", null, fired && hit && target.Hull == 1 && extra.Hull < 1,
                "World fires through a 76 m hull toward the target at 95 m; observes projectile damage and intended target unaffected. Original third-party eligibility is unverified.",
                true);
            if (ally)
                Observe("NAV-126", "companion-does-not-block-fire", false, fired,
                    "NAV-126 PC inhibits discharge with active same-side companion inside roughly 30°. OTA ally is directly on beam while player fires.",
                    true);
        }
    }

    private void Escape(CareerRules rules)
    {
        var world = new World(rules.Tuning with { Wind = tuning.Wind with { Gusts = 0 } }, OpenWater, 17);
        var player = world.AddShip(ships["sloop"], new(350, 400), 0);
        var other = world.AddShip(ships["sloop"], player.Position + new Vec2(200, 0), 0);
        world.Step(new Command.HoldWind(0, 0), new Command.Engage(other.Id, false));
        var fight = world.Engagement ?? throw new InvalidOperationException("Escape fixture did not engage");
        var shared = world.Find(other.Id) == other && world.Player == player && player.Position == new Vec2(350, 400);
        Observe("NAV-095", "shared-chart-position", false, shared,
            "NAV-095 PC centers new battle scene on flagship. World engage command retains identities and nonzero world coordinates in a calm.",
            true);
        Step(world, 61);
        Observe("NAV-095", "battle-pace-settles", null, world.BattlePace,
            "World elapsed 62 actual updates after switching to engagement without a clock cut.", 1d, .002, "share");
        Step(world, 3_600);
        var quiet = fight.EscapeDistance(world.Tuning.Engagement, 1);
        Observe("NAV-046", "long-silence-escape-distance", null, quiet,
            "A quiet engagement survives a minute at 200 m; then sample clear-weather escape threshold. NAV-046 PC uses another coordinate scale.",
            258d, .03, "m");
        player.Fit(guns: 2);
        world.Step(new Command.Fire(other.Id));
        var reset = fight.QuietSeconds;
        Observe("NAV-046", "discharge-resets-quiet-time", null, reset,
            "After one quiet minute, an actual broadside resets the engagement timer.", 0d, .017, "s");
        other.MoveTo(player.Position + new Vec2(600, 0), 0, 0);
        var ticks = 0;
        while (ticks < 600 && world.Engagement is not null)
        {
            world.Step();
            ticks++;
        }
        Observe("NAV-046", "sustained-separation", null, ticks * World.TickSeconds,
            "After an actual broadside, push the opponent outside the maximum adopted escape distance and count updates until engagement ends.",
            5d, .025, "s");
    }

    private void OpeningFire(CareerRules rules)
    {
        var customRules = new CareerRules(careerData, tuning with { Gunnery = ForceDamage("guns") with { FlightError = 0 } },
            weather, ships, rules.Temperaments, rules.Boarding, rules.Chart);
        var ran = 0;
        var damaged = 0;
        foreach (var seed in Enumerable.Range(1, 24).Select(seed => (ulong)seed))
        {
            var career = new Career(customRules, seed, difficulty: Difficulty.Landsman);
            Require(career.State.Deeds.Prizes == 0 && career.LeavePort().Done, "Opening fixture has prior victories or cannot leave harbor");
            var at = new Vec2(4300, 1230);
            var world = career.World;
            career.Player.MoveTo(at + new Vec2(90, 0), 0, 0);
            career.Player.Fit(guns: 1);
            var shooter = world.AddShip(ships["sloop"], at, 0);
            shooter.Fit(guns: 2);
            shooter.Effects = shooter.Effects with { Aiming = 1_000 };
            world.Step(new Command.CutClock(true), new Command.SetHour(.23), new Command.HoldWind(0, 0), new Command.Engage(shooter.Id, false));
            Require(world.Engagement?.Opponents.Contains(shooter) == true, "Opening hit fixture did not engage");
            Require(world.Fire(shooter, career.Player), "Opening hit fixture did not fire");
            ran++;
            for (var tick = 0; tick < 180 && world.Balls.Count > 0; tick++)
            {
                shooter.MoveTo(at, 0, 0);
                career.Player.MoveTo(at + new Vec2(90, 0), 0, 0);
                world.Step();
            }
            if (career.Player.Guns == 0) damaged++;
        }
        Observe("NAV-037", "lowest-difficulty-last-gun", 0, damaged,
            $"NAV-037 PC Apprentice protects working guns from enemy hits. {ran} new Landsman careers, one incoming gun-only projectile per match, fixed flight distance and one working gun. Measures the number of careers that lose it.",
            5);
        Observe("NAV-123", "incoming-damage-before-a-prize", 0, damaged,
            $"NAV-123 PC Apprentice opening phase prevents conversion before the first capture. {ran} fresh OTA careers with zero prize deeds exercise actual World hostile fire after leaving port.",
            5);
    }

    private void EnemyPlans()
    {
        var temperaments = Load<Dictionary<string, Temperament>>(dataDirectory, "temperaments.json");
        foreach (var name in new[] { "proud", "cautious" })
        {
            var world = Ocean(20);
            var player = world.AddShip(ships["sloop"], default, 0);
            var merchant = world.AddShip(ships["sloop"], new(95, 0), 0);
            var escort = world.AddShip(ships["brig"], new(-115, 0), 0);
            var lead = world.AddCaptain(merchant, Behaviour.Trader, temperaments[name]);
            var guard = world.AddCaptain(escort, Behaviour.Raider, temperaments["steady"]);
            world.Step(new Command.HoldWind(90, 1), new Command.CutClock(true), new Command.Engage(merchant.Id, false));
            world.Join(guard, player);
            var escortFired = false;
            for (var tick = 0; tick < 120; tick++)
            {
                escortFired |= world.Events.OfType<WorldEvent.BroadsideFired>().Any(fire => fire.By == escort);
                world.Step();
            }
            Observe("NAV-043", $"{name}-lead-plan", null, lead.Goal.ToString(),
                "Seeded two-vessel engagement at 95 m and 115 m. Measures the visible plan transition for equal geometry and differing temperament.",
                name == "proud" ? "Outgun" : "Flee");
            if (name == "proud")
                Observe("NAV-044", "escort-releases-broadside", null, escortFired,
                    "A steady escort starts at 115 m and is joined against the player. Detects actual discharge during the first two seconds, with no claim about the PC prior-ball slot test.",
                    true);
        }
    }
}
