using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed partial class NavalAuditTests(ITestOutputHelper output)
{
    private ITestOutputHelper Report { get; } = output;
    private static readonly GunneryTuning Guns = GameData.Tuning.Gunnery;
    private static readonly SailingTuning Sailing = GameData.Tuning.Sailing;

    private static (Career Career, Ship[] Enemies) AtSea(params Vec2[] offsets) => AtSeaWithSeed(7, offsets);

    private static (Career Career, Ship[] Enemies) AtSeaWithSeed(ulong seed, params Vec2[] offsets)
    {
        var career = NationTests.Start(seed);
        Assert.True(career.LeavePort().Done);
        var at = new Vec2(4300, 1230);
        career.Player.MoveTo(at, 0, 0);
        var vessels = career.State.Vessels.Where(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant })
            .Take(offsets.Length).ToArray();
        GameData.RemoveTraffic(career, vessel => !vessels.Contains(vessel));
        for (var i = 0; i < offsets.Length; i++) TrafficTests.Lay(career, vessels[i], at, offsets[i]);
        return (career, vessels.Select(v => career.World.Find(v.Ship)!).ToArray());
    }

    [Fact]
    public void Prize_can_be_secured_with_another_opponent_still_afloat()
    {
        var (career, enemies) = AtSea(new(52, 0), new(-180, 0));
        var (near, far) = (enemies[0], enemies[1]);
        career.Step(new Command.HoldWind(0, 0), new Command.CutClock(true),
            new Command.Engage(near.Id, false), new Command.Engage(far.Id, false));
        career.World.Strike(near);
        career.Step();
        Assert.Same(near, career.Spoils?.Ship);
        Assert.Same(far, Assert.Single(career.World.Engagement!.Opponents));
        Assert.True(career.DecidePrize(PrizeFate.LetGo).Done);
        Assert.Equal(Fate.Afloat, near.Fate);
        Assert.NotNull(career.World.Engagement);
        Assert.False(career.CanSave);

        far.MoveTo(career.Player.Position + new Vec2(-1350, 0), 0, 0);
        for (var tick = 0; career.World.Engagement is not null && tick < 12 * World.TicksPerSecond; tick++)
            career.Step();

        Assert.Null(career.World.Engagement);
        Assert.Null(career.Spoils);
        Assert.Equal(Fate.Afloat, near.Fate);
        Assert.True(career.CanSave);
    }

    [Fact]
    public void Supplies_guns_and_hands_have_bounded_transfers()
    {
        var (career, enemies) = AtSea(new Vec2(82, 0));
        var her = Assert.Single(enemies);
        her.Fit(guns: 5);
        career.Player.Fit(crew: career.BerthLimit, guns: career.Flagship.Guns - 3);
        var vessel = career.VesselOf(her)!;
        vessel.Cargo[Good.Sugar] = 6;
        career.Take(her);
        Assert.True(career.TakePrizeGuns().Done);
        Assert.Equal(career.Flagship.Guns, career.Player.Guns);
        Assert.Equal(2, her.Guns);
        Assert.Equal(2, vessel.Guns);
        Assert.False(career.TakePrizeGuns().Done);
        var room = career.Room;
        career.Company.Cargo[Good.Sugar] += room;
        var laden = career.Laden;
        Assert.False(career.TakeMen(1).Done);
        Assert.False(career.TakeCargo(Good.Sugar, 4).Done);
        Assert.Equal(laden, career.Laden);
        Assert.True(career.DecidePrize(PrizeFate.Sink).Done);
        var restored = Career.Load(career.Rules, career.Save(), "prize bounty");
        Assert.Equal(career.Player.Guns, restored.Player.Guns);
        Assert.Equal(laden, restored.Laden);
    }

    [Theory]
    [InlineData("pass", 0)]
    [InlineData("sign", 6)]
    public void Wreck_boats_offer_only_people_still_aboard(string decision, int recruits)
    {
        var (career, enemies) = AtSea(new Vec2(76, 0));
        var her = Assert.Single(enemies);
        career.Step(new Command.HoldWind(0, 0), new Command.CutClock(true), new Command.Engage(her.Id, false));
        her.Fit(hull: 0, crew: 24);
        var crew = career.Player.Crew;
        var cargo = career.Laden;
        career.Step();
        Assert.Equal("Boats from the wreck", career.Scene?.Title);
        Assert.False(career.CanSave);
        career.Choose(decision);
        Assert.Null(career.Scene);
        Assert.Equal(crew + recruits, career.Player.Crew);
        Assert.Equal(cargo, career.Laden);
        career.Step();
        Assert.Null(career.Scene);
    }

    [Fact]
    public void Automatic_fire_prefers_the_enemy_in_arc_and_respects_a_deliberate_selection()
    {
        var world = new World(GameData.Tuning, GameData.EmptySea, 17);
        var player = world.AddShip(GameData.Ships["sloop"], default, 0);
        var bow = world.AddShip(GameData.Ships["sloop"], new(0, -60), 0);
        var port = world.AddShip(GameData.Ships["sloop"], new(-80, 0), 0);
        world.Step(new Command.CutClock(true), new Command.HoldWind(0, 0),
            new Command.Engage(bow.Id, false), new Command.Engage(port.Id, false));
        Assert.Same(port, world.FireTarget());
        Assert.Same(bow, world.FireTarget(bow.Id));
        world.Step(new Command.Fire());
        var fired = Assert.Single(world.Events.OfType<WorldEvent.CannonDischarged>());
        Assert.Equal(Side.Port, fired.Side);
        Assert.Equal(player, fired.By);
    }

    [Fact]
    public void A_neutral_or_friendly_hull_intercepts_the_same_incoming_projectile()
    {
        var tuning = Guns with { Shots = new(Guns.Shots)
        {
            [Shot.Round] = Guns.Shots[Shot.Round] with { Nothing = 0, Hull = 1, Sails = 0, Guns = 0, Crew = 0 },
        } };
        foreach (var ally in new[] { false, true })
        {
            var world = new World(GameData.Tuning with { Gunnery = tuning }, GameData.EmptySea, 3);
            var player = world.AddShip(GameData.Ships["sloop"], default, 0);
            var target = world.AddShip(GameData.Ships["sloop"], new(95, 0), 0);
            var extra = world.AddShip(GameData.Ships["sloop"], new(76, 0), 0);
            var captain = world.AddCaptain(extra, Behaviour.Follower);
            world.Step(new Command.CutClock(true), new Command.HoldWind(0, 0), new Command.Engage(target.Id, false));
            if (ally) world.Join(captain, target);
            player.Effects = player.Effects with { Aiming = 100 };
            player.Fit(guns: 12);
            player.Prepare(Shot.Round);
            world.Step(new Command.Fire(target.Id));
            for (var tick = 0; tick < 3 * World.TicksPerSecond && extra.Hull == 1; tick++)
            {
                // Hold each inert fixture on its bearing. Only the shot is moving.
                extra.MoveTo(new(76, 0), 0, 0);
                world.Step();
            }
            Assert.True(extra.Hull < 1);
            Assert.Equal(1, target.Hull);
            Report.WriteLine($"{(ally ? "ally" : "neutral")}, damage {1-extra.Hull:F4}, target {target.Hull:F2}, at tick {world.Tick}");
        }
    }

    [Theory]
    [InlineData("pinnace")]
    [InlineData("sloop")]
    [InlineData("frigate")]
    public void Matched_handling_samples(string kind)
    {
        var type = GameData.Ships[kind];
        Ship At() => new(0, type, default, 0) { Kind = kind };
        void Step(Ship ship, double breeze = 1) => ship.Move(Sailing, Guns, GameData.EmptySea, 90, breeze, 1, 1, World.TickSeconds);
        double Speed(double breeze, ShipEffects effects)
        {
            var ship = At();
            ship.Effects = effects;
            for (var i = 0; i < 8 * World.TicksPerSecond; i++) Step(ship, breeze);
            return ship.Speed;
        }

        var ordinary = ShipEffects.Ordinary;
        var fittings = GameData.Rules.Data.Fittings;
        var cotton = fittings.Types[Fitting.CottonSails].Factor;
        var clean = fittings.Types[Fitting.CleanHull].Factor;
        var copper = fittings.Types[Fitting.CopperPlating].Factor;
        var speeds = new[] { .7, 1, 1.3 }.Select(b => Speed(b, ordinary)).ToArray();
        Assert.True(speeds[0] < speeds[1] && speeds[1] < speeds[2]);
        Report.WriteLine($"{kind} .7, 1, 1.3 wind speed m/s {string.Join(", ", speeds.Select(s => s.ToString("F3")))}");
        Report.WriteLine($"Cotton {Speed(1, ordinary with { Sailing = cotton }):F3}, stacked {Speed(1, ordinary with { Sailing = cotton * clean * (1 + 2 * fittings.Navigator) }):F3}");

        double Turn(Ship ship, double factor, double rig)
        {
            ship.Effects = ordinary with { Turning = factor };
            ship.UnderWay(type.Speed / 2);
            ship.Fit(sails: rig);
            ship.Helm = 1;
            Step(ship);
            return ship.Heading;
        }
        var plain = Turn(At(), 1, 1);
        var plated = Turn(At(), copper, 1);
        var dismasted = Turn(At(), 1, 0);
        Assert.True(plated > plain);
        Assert.Equal(plain, dismasted, 8);
        Report.WriteLine($"Heading after first turn tick, standard {plain:F4}, copper {plated:F4}, dismasted {dismasted:F4}");
        var reefing = At();
        reefing.Sail = Sail.Reduced;
        while (reefing.SailSet > .5) Step(reefing);
        var canvas = reefing.SailSet;
        reefing.Sail = Sail.Full;
        reefing.Emptied();
        Step(reefing);
        reefing.Reload(Guns, World.TickSeconds);
        Assert.Equal(0, reefing.Loaded);
        Assert.InRange(reefing.SailSet, canvas, 1);
        while (reefing.ChangingSail) Step(reefing);
        reefing.Reload(Guns, World.TickSeconds);
        Assert.True(reefing.Loaded > 0);
        reefing.Sail = Sail.Reduced;
        while (reefing.SailSet > 0) Step(reefing);
        reefing.Sail = Sail.Full;
        while (reefing.SailSet < .5) Step(reefing);
        var hoist = reefing.SailSet;
        reefing.Sail = Sail.Reduced;
        Step(reefing);
        Assert.True(reefing.SailSet < hoist);
        Report.WriteLine($"Reef reversed at {canvas:P1}, hoist at {hoist:P1}, loading stayed stopped during work");
    }

    [Fact]
    public void Benchmarks_show_same_hull_overtaking_time_and_aim_calibration()
    {
        foreach (var (name, factor) in new[] { ("Landsman", .8), ("Able Seaman", 1), ("Sea Dog", 1.16), ("Terror", 1.32) })
        {
            var world = new World(GameData.Tuning, GameData.EmptySea, 4);
            var flagship = world.AddShip(GameData.Ships["sloop"], default, 0);
            var opponent = world.AddShip(GameData.Ships["sloop"], new(0, -80), 0);
            opponent.Sail = Sail.Reduced;
            world.EnemyReloading = world.EnemyAccuracy = factor;
            world.Step(new Command.HoldWind(90, 1), new Command.CutClock(true), new Command.Engage(opponent.Id, false));
            for (var i = 0; i < 60 * World.TicksPerSecond && flagship.Position.Z > opponent.Position.Z; i++) world.Step();
            Assert.True(flagship.Position.Z <= opponent.Position.Z);
            Report.WriteLine($"{name} overtake at {world.Tick * World.TickSeconds:F3}s, aim {Guns.AimHelp:F0}°, hurt chance {Guns.EnemyLuck * factor:P1}");
        }
    }

    [Fact]
    public void Environmental_floor_and_shoal_damage_apply_to_all_hulls_in_the_real_chart()
    {
        var sea = SeaData.Of(GameData.Chart);
        var shoal = GameData.Chart.Marks.Values.Where(mark => mark.Offshore()).Select(mark => mark.Spot())
            .First(at => GameData.Chart.FromShoal(at) < 0 && GameData.Chart.FromShore(at) > 25);
        foreach (var (type, expected) in new[] { ("pinnace", 1d), ("brig", .7d), ("frigate", .4d) })
        {
            var hull = GameData.Ships[type];
            var me = new Ship(0, hull, shoal, 0);
            var npc = new Ship(1, hull, shoal, 0);
            foreach (var ship in new[] { me, npc })
            {
                var healthy = ship.Hull;
                ship.Move(Sailing, Guns, sea, 90, 1, 1, 1, World.TickSeconds);
                Assert.True(ship.InShoals);
                ship.Move(Sailing, Guns, sea, 90, 1, 1, 1, World.TickSeconds);
                if (hull.Draught == Draught.Deep) Assert.True(ship.Hull < healthy);
                else Assert.Equal(healthy, ship.Hull);
                ship.Batter(.99, .99);
                Assert.Equal(.12, ship.Hull, 8);
                ship.Fit(hull: .07);
                ship.Batter(0, .99);
                Assert.Equal(.07, ship.Hull, 8);
            }
            Assert.Equal(me.Hull, npc.Hull);
            Report.WriteLine($"{type} ({hull.Draught}), shoal coefficient {expected}, shared floor 12%");
        }
    }

    [Fact]
    public void Battle_clock_transition_does_not_replace_the_breeze()
    {
        foreach (var hull in new[] { "pinnace", "frigate" })
        foreach (var heading in new[] { 0d, 270d })
        foreach (var storm in new[] { false, true })
        {
            var world = new World(GameData.Tuning, GameData.EmptySea, 17, GameData.Weather);
            var player = world.AddShip(GameData.Ships[hull], default, heading);
            var other = world.AddShip(GameData.Ships["sloop"], new(200, 0), 0);
            world.Step(new Command.HoldWind(90, 1), new Command.CutClock(true));
            if (storm) world.Step(new Command.Brew(new Vec2(245, 0), 250, 120));
            var start = (world.Wind.From, world.WindAt(player.Position), player.Heading, player.Position);
            world.Step(new Command.Engage(other.Id, false));
            Assert.NotNull(world.Engagement);
            Assert.Equal(start.From, world.Wind.From);
            Assert.Equal(start.Heading, player.Heading);
            Assert.InRange((player.Position - start.Position).Length, 0, 4);
            var battleStrength = world.WindAt(player.Position);
            other.MoveTo(new(3000, 0), 0, 0);
            for (var i = 0; i < 12 * World.TicksPerSecond && world.Engagement is not null; i++) world.Step();
            Assert.Null(world.Engagement);
            Assert.Equal(start.From, world.Wind.From);
            Report.WriteLine($"{hull} {heading}° storm={storm} wind {start.From:F1}° strength {start.Item2:F3} → {battleStrength:F3} → {world.WindAt(player.Position):F3}");
        }
    }

    [Fact]
    public void Traffic_roles_fit_the_class_and_names_do_not_collide()
    {
        var career = NationTests.Start();
        var history = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var vessel in career.State.Vessels)
        {
            Assert.True(history.Add(vessel.Name));
            var ship = career.Rules.Ships[vessel.Kind];
            Assert.InRange(vessel.Crew, ship.MinCrew, ship.Crew);
            Assert.InRange(vessel.Guns, 0, ship.Guns);
            if (vessel.Trade == Trade.Merchant)
                Assert.InRange(vessel.Guns, 0, Career.ServiceGuns(Trade.Merchant, ship, 1));
        }
        foreach (var (nation, trades) in career.Rules.Data.ShipNames)
        foreach (var (trade, pool) in trades)
        {
            Assert.NotEmpty(pool);
            Assert.Equal(pool.Length, pool.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Report.WriteLine($"{nation} {trade} has {pool.Length} names");
        }
        foreach (var k in new[] { "sloop", "merchantman", "war_galleon" })
        {
            var ship = career.Rules.Ships[k];
            var merchant = Career.ServiceGuns(Trade.Merchant, ship, .5);
            var merchantTop = Career.ServiceGuns(Trade.Merchant, ship, 1);
            var armed = Career.ServiceGuns(Trade.Warship, ship, .5);
            Assert.True(merchantTop <= armed);
            Report.WriteLine($"{k}, merchant guns {merchant}–{merchantTop}, armed guns {armed}–{ship.Guns}");
        }
    }

    [Theory, InlineData("none", 24), InlineData("guns", 6), InlineData("target", 6)]
    public void Measure_twenty_four_gun_ripple(string interruption, int expected)
    {
        var world = new World(GameData.Tuning, GameData.EmptySea, 17);
        var player = world.AddShip(GameData.Ships["ship_of_the_line"], default, 0);
        var other = world.AddShip(GameData.Ships["frigate"], new(225, 0), 0);
        world.Step(new Command.CutClock(true), new Command.HoldWind(0, 0), new Command.Engage(other.Id, false));
        world.Step(new Command.Fire(other.Id));
        var start = world.Tick;
        var last = start;
        var fired = world.Events.OfType<WorldEvent.CannonDischarged>().ToList();
        for (var tick = 0; tick < World.TicksPerSecond && world.Firing(player); tick++)
        {
            if (tick == 10 && interruption == "target") other.Fate = Fate.Sunk;
            if (tick == 10 && interruption == "guns") player.Fit(guns: 2);
            world.Step(new Command.LoadShot(player.Id, Shot.Chain), new Command.SetHelm(player.Id, 1));
            var arriving = world.Events.OfType<WorldEvent.CannonDischarged>().ToArray();
            if (arriving.Length > 0) last = world.Tick;
            fired.AddRange(arriving);
        }
        Assert.Equal(expected, fired.Count);
        Assert.All(fired, shot => Assert.Equal(Shot.Round, shot.Shot));
        Assert.Equal(Shot.Chain, player.Shot);
        Report.WriteLine($"{interruption}, {fired.Count} guns, first-to-last {(last - start) * World.TickSeconds:F3}s");
    }

    [Fact]
    public void Firing_resets_separation_and_darkness_shortens_the_required_distance()
    {
        var world = new World(GameData.Tuning, GameData.EmptySea, 17);
        var player = world.AddShip(GameData.Ships["sloop"], default, 0);
        var other = world.AddShip(GameData.Ships["sloop"], new(900, 0), 0);
        var fight = new Engagement(player, false);
        fight.Join(other);
        var rules = world.Tuning.Engagement;
        Assert.False(fight.Step(player, rules, 1, 1));
        Assert.Equal(1, fight.ApartFor);
        other.MoveTo(new(500, 0), 0, 0);
        Assert.False(fight.Step(player, rules, 1, 1));
        Assert.Equal(0, fight.ApartFor);
        Assert.False(fight.Step(player, rules, .6, 1));
        Assert.Equal(1, fight.ApartFor);
        fight.Observe([new WorldEvent.ShotFired(other, player)], 90, 1);
        Assert.Equal(0, fight.ApartFor);
        Assert.Equal(0, fight.QuietSeconds);
    }

    [Fact]
    public void Matched_incoming_rounds_show_collision_and_damage_conversion()
    {
        const int trials = 128;
        var template = Guns with
        {
            Shots = new(Guns.Shots)
            {
                [Shot.Round] = Guns.Shots[Shot.Round] with { Nothing = 0, Hull = 1, Sails = 0, Guns = 0, Crew = 0 },
            },
        };
        foreach (var (name, luck) in new[] { ("collision control", 1d), ("Landsman", .3), ("Able Seaman", .375), ("Sea Dog", .435), ("Terror", .495) })
        {
            var hits = 0;
            for (var seed = 1; seed <= trials; seed++)
            {
                var tuning = template with { EnemyLuck = luck };
                var gunnery = new Gunnery();
                var flagship = new Ship(0, GameData.Ships["sloop"], new(90, 0), 0);
                var shooter = new Ship(1, GameData.Ships["sloop"], default, 0) { AimedShare = .3 };
                var random = new SimRandom((ulong)seed);
                shooter.Fit(guns: 2);
                shooter.Prepare(Shot.Round);
                List<WorldEvent> events = [];
                Assert.True(gunnery.Fire(shooter, flagship, tuning, random, events));
                for (var tick = 0; tick < 120 && gunnery.Balls.Count > 0; tick++)
                    gunnery.Step([flagship, shooter], tuning, random, events, World.TickSeconds, null);
                if (events.OfType<WorldEvent.BallHit>().Any()) hits++;
            }
            Report.WriteLine($"{name}, 10° traversal, 30% aimed, {hits}/{trials} collided and dealt damage");
            Assert.InRange(hits, 1, trials);
        }
    }

    [Fact]
    public void Write_ship_view_fixtures_if_requested()
    {
        var outputDir = Environment.GetEnvironmentVariable("OTA_NAVAL_VIEW_FIXTURES");
        if (outputDir is null) return;
        Directory.CreateDirectory(outputDir);
        var (prizeCareer, prizeShips) = AtSea(new Vec2(-125, 0), new Vec2(170, 0));
        prizeCareer.Player.MoveTo(prizeCareer.Player.Position, 270, 0);
        prizeCareer.World.Wind.Hold(90, 1);
        prizeCareer.Player.Fit(guns: prizeCareer.Flagship.Guns - 6);
        prizeCareer.State.Peace = prizeCareer.Day + 10;
        var her = prizeShips[0];
        her.Fit(sails: 0, guns: 6, crew: 24);
        var vessel = prizeCareer.VesselOf(her)!;
        (vessel.Sails, vessel.Guns, vessel.Crew) = (her.Sails, her.Guns, her.Crew);
        vessel.Cargo[Good.Sugar] = 3;
        File.WriteAllText(Path.Combine(outputDir, "prize.career"), prizeCareer.Save());
        foreach (var hull in new[] { "pinnace", "sloop", "war_galleon" })
        foreach (var rig in new[] { 1d, .42d, 0d })
        {
            var career = NationTests.Start();
            Assert.True(career.LeavePort().Done);
            var ship = career.World.AddShip(GameData.Ships[hull], new(4300, 1230), 0, hull);
            career.World.TakeCommand(ship, keepOld: false);
            ship.Fit(sails: rig, crew: ship.Class.MinCrew * 2, guns: 6);
            career.Company.Shares = ship.Crew;
            File.WriteAllText(Path.Combine(outputDir, $"{hull}-{rig}.career"), career.Save());
        }
    }

    [Fact]
    public void Baseline_reports_cannon_prices_fitting_quote_and_reload_by_difficulty()
    {
        foreach (var port in new[] { "tortuga", "antigua" })
        {
            var career = NationTests.Start();
            career.Company.Fortune = 9000;
            Assert.True(NationTests.Call(career, port).Done);
            var store = career.State.Ports[port];
            career.Player.Fit(guns: 0);
            var stocked = career.QuoteCannon();
            store.CannonStock = 0;
            store.CannonStockDay = (int)career.Day;
            var dry = career.QuoteCannon();
            Assert.False(career.BuyCannon().Done);
            career.Pass(3);
            Assert.Equal(1, career.QuoteCannon().Stock);
            var yard = career.QuoteYardWork(affordable: false);
            Assert.Equal(career.Flagship.Guns, yard.Guns);
            Assert.True(yard.Total > 0);
            Report.WriteLine($"Yard {port}: {yard.Guns} mounts at {yard.GunPrice} in {yard.Days} days");
            Report.WriteLine($"{port} stocked {stocked.Stock} × {stocked.Buy}, depleted quote {dry.Buy}, three days {career.QuoteCannon().Stock}; chain {career.FittingCost(Fitting.ChainShot)} in {career.FittingDays(Fitting.ChainShot)} days");
        }

        var ship = new Ship(0, GameData.Ships["sloop"], default, 0);
        var gunner = 1 + 2 * GameData.Rules.Data.Fittings.Gunner;
        var multipliers = new[] { .8, 1, 1.16, 1.32 };
        foreach (var crew in new[] { ship.Class.MinCrew, ship.Class.Crew })
        {
            ship.Fit(crew: crew);
            var seconds = Guns.SecondsToLoad / ship.Hands(Guns);
            Report.WriteLine($"{crew} hands, player {seconds:F3}s, Gunner skill 2 {seconds / gunner:F3}s, opposing {string.Join(", ", multipliers.Select(v => (seconds / v).ToString("F3")))}s");
        }
    }
}
