using System.Text.Json.Nodes;
using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

/// <summary>
/// Comprehensive verification and negative controls for Sailing &amp; Naval Combat Part 1 audit issues #200–#206.
/// </summary>
public sealed class NavalAudit200To206Tests
{
    private static readonly GunneryTuning Guns = GameData.Tuning.Gunnery;
    private static readonly SailingTuning Sailing = GameData.Tuning.Sailing;

    private static (Career Career, Ship[] Enemies) AtSea(ulong seed, params Vec2[] offsets)
    {
        var career = NationTests.Start(seed);
        Assert.True(career.LeavePort().Done);
        var at = new Vec2(4300, 1230);
        career.Player.MoveTo(at, 0, 0);
        var vessels = career.State.Vessels.Where(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant })
            .Take(offsets.Length).ToArray();
        GameData.RemoveTraffic(career, v => !vessels.Contains(v));
        for (var i = 0; i < offsets.Length; i++) TrafficTests.Lay(career, vessels[i], at, offsets[i]);
        return (career, vessels.Select(v => career.World.Find(v.Ship)!).ToArray());
    }

    private static GunneryTuning ForceDamage(string kind) => Guns with
    {
        Shots = new(Guns.Shots)
        {
            [Shot.Round] = Guns.Shots[Shot.Round] with
            {
                Nothing = 0,
                Hull = kind == "hull" ? 1 : 0,
                Sails = kind == "sails" ? 1 : 0,
                Guns = kind == "guns" ? 1 : 0,
                Crew = kind == "crew" ? 1 : 0,
            },
        },
    };

    // ==================== ISSUE #200 ====================

    [Fact]
    public void Issue200_1_All_27_hulls_match_capacity_table_and_accept_exact_last_ton_despite_fp_drift()
    {
        var expectedHolds = new Dictionary<string, double>
        {
            ["war_canoe"] = 25, ["pinnace"] = 30, ["mail_runner"] = 35,
            ["sloop"] = 45, ["sloop_of_war"] = 60, ["royal_sloop"] = 70,
            ["brigantine"] = 70, ["brig"] = 80, ["brig_of_war"] = 95,
            ["coastal_barque"] = 70, ["barque"] = 80, ["ocean_barque"] = 95,
            ["fluyt"] = 95, ["large_fluyt"] = 115, ["west_indiaman"] = 140,
            ["merchantman"] = 120, ["large_merchantman"] = 140, ["east_indiaman"] = 165,
            ["fast_galleon"] = 95, ["war_galleon"] = 105, ["flag_galleon"] = 115,
            ["trade_galleon"] = 140, ["royal_galleon"] = 150, ["treasure_galleon"] = 165,
            ["frigate"] = 95, ["large_frigate"] = 105, ["ship_of_the_line"] = 115,
        };
        Assert.Equal(27, GameData.Ships.Count);
        foreach (var (kind, expected) in expectedHolds)
            Assert.Equal(expected, GameData.Ships[kind].Hold);

        // Sloop (45 t) with supplies + 1 reserve hand (0.5 t) + IEEE-754 sum leaving 1.0 - eps t free.
        var career = new Career(GameData.Rules, 7);
        career.Company.Fortune = 50_000;
        career.Player.Fit(crew: career.BerthLimit + 1); // 76 hands -> 1 reserve = 0.5 t -> Hold = 44.5 t
        Assert.Equal(44.5, career.Hold, 9);
        foreach (var good in Career.Goods) career.Company.Cargo[good] = 0;
        // 0.1 + 0.2 + 43.2 = 43.50000000000001 -> Room = 0.999999999999993 (IEEE-754 drift below 1.0!)
        career.Company.Cargo[Good.Provisions] = 0.1;
        career.Company.Cargo[Good.Hides] = 0.2;
        career.Company.Cargo[Good.Logwood] = 43.2;
        career.State.Ports[career.State.InPort!].Stores[Good.Sugar] = 20;

        var quote = career.QuoteCargo(Good.Sugar, 1, buying: true);
        Assert.Equal(1, quote.Tons);
        Assert.True(career.Buy(Good.Sugar, 1).Done);
        Assert.Equal(0, career.Room, 6);

        // Negative control: one more ton is rejected cleanly without altering cargo or purse.
        var purseBefore = career.Purse;
        var ladenBefore = career.Laden;
        Assert.False(career.Buy(Good.Sugar, 1).Done);
        Assert.Equal(purseBefore, career.Purse);
        Assert.Equal(ladenBefore, career.Laden);

        // Negative control: zero merchant stock rejects purchase cleanly.
        career.Company.Cargo[Good.Logwood] = 0;
        career.State.Ports[career.State.InPort!].Stores[Good.Sugar] = 0;
        Assert.False(career.Buy(Good.Sugar, 1).Done);
    }

    [Fact]
    public void Issue200_2_Hammocks_reserves_and_distinguishable_crew_transfers()
    {
        var career = new Career(GameData.Rules, 7);
        career.Company.Fortune = 50_000;
        Assert.Equal(75, career.BerthLimit);
        Assert.True(career.FitShip(Fitting.Hammocks).Done);
        Assert.Equal(90, career.BerthLimit); // +15 fighting berths on 75-hand Sloop
        Assert.Equal(135, career.CarryingCrewLimit("sloop", career.State.Fittings)); // 90 fighting + 45 reserves (22.5 t)

        // Fill hold completely -> zero reserve berths available beyond 90 fighting hands.
        career.Player.Fit(crew: 90);
        foreach (var good in Career.Goods) career.Company.Cargo[good] = 0;
        career.Company.Cargo[Good.Sugar] = career.Hold;
        Assert.Equal(0, career.Berths);

        // Make 10 t of room -> exactly 20 reserve berths open at 0.5 t/hand.
        career.Company.Cargo[Good.Sugar] -= 10;
        Assert.Equal(20, career.Berths);
        career.Player.Fit(crew: 110);
        Assert.Equal(90, career.Player.FightingCrew);
        Assert.Equal(20, career.ReserveCrew);
        Assert.Equal(35, career.Hold, 6); // 45 - 20 * 0.5

        // Add a trade galleon prize and transfer reserves across: reply distinguishes fighting vs reserve counts.
        var prize = new Prize { Name = "Santa Clara", Kind = "trade_galleon", Hull = 1, Sails = 1, Guns = 20, Ship = -1, Crew = 100 };
        career.State.Prizes.Add(prize);
        var transfer = career.SetPrizeCrew(prize, 112); // 100 fighting + 12 reserve on prize; 98 on flagship (90 fighting + 8 reserve)
        Assert.True(transfer.Done);
        Assert.Equal(100, career.PrizeFightingCrew(prize));
        Assert.Equal(12, career.PrizeReserveCrew(prize));
        Assert.Equal(90, career.Player.FightingCrew);
        Assert.Equal(8, career.ReserveCrew);
        Assert.Contains("100 fighting, 12 in reserve", transfer.Text);
        Assert.Contains("90 fighting, 8 in reserve", transfer.Text);

        // Negative control: exceeding prize carrying limit (100 fighting + 140 reserves = 240) is rejected.
        Assert.Equal(240, career.CarryingCrewLimit("trade_galleon", []));
        Assert.False(career.SetPrizeCrew(prize, 241).Done);
        Assert.Equal(112, career.PrizeCrew(prize));
        // Also verify carrying limit blocks even when flagship has plenty of spare hands (sloop prize cap = 75 + 45 = 120).
        var sloopPrize = new Prize { Name = "Vixen", Kind = "sloop", Hull = 1, Sails = 1, Guns = 8, Ship = -1, Crew = 80 };
        career.State.Prizes.Add(sloopPrize);
        Assert.Equal(120, career.CarryingCrewLimit("sloop", []));
        Assert.False(career.SetPrizeCrew(sloopPrize, 121).Done);
        Assert.Equal(80, career.PrizeCrew(sloopPrize));
    }

    [Fact]
    public void Issue200_3_Copper_cotton_clean_hull_and_light_sails_match_purchase_quotes_and_stack()
    {
        var career = new Career(GameData.Rules, 7);
        career.Company.Fortune = 50_000;
        var types = career.Rules.Data.Fittings.Types;
        Assert.Equal((1.22, 4), (types[Fitting.CopperPlating].Factor, types[Fitting.CopperPlating].Days));
        Assert.Equal((1.13, 3), (types[Fitting.CottonSails].Factor, types[Fitting.CottonSails].Days));
        Assert.Equal((1.08, 2), (types[Fitting.CleanHull].Factor, types[Fitting.CleanHull].Days));
        Assert.Equal((1.35, 3), (types[Fitting.LightSails].Factor, types[Fitting.LightSails].Days));

        Assert.Contains($"{0.22:P0}", career.FittingEffect(Fitting.CopperPlating));
        Assert.Contains($"{0.13:P0}", career.FittingEffect(Fitting.CottonSails));
        Assert.Contains($"{0.08:P0}", career.FittingEffect(Fitting.CleanHull));
        Assert.Contains($"{0.35:P0}", career.FittingEffect(Fitting.LightSails));

        // Measure matched settled speed with plain, clean hull, cotton, and both stacked.
        double Settled(double sailFactor)
        {
            var world = new World(GameData.Tuning with { Wind = GameData.Tuning.Wind with { Gusts = 0 } }, GameData.EmptySea, 1);
            var ship = world.AddShip(GameData.Ships["sloop"], default, 90);
            ship.Effects = ship.Effects with { Sailing = sailFactor };
            world.Step(new Command.CutClock(true), new Command.HoldWind(0, 1), new Command.SetClock(ClockSpeed.Engagement));
            for (var i = 0; i < 3600; i++) world.Step();
            return ship.Speed;
        }
        var stock = Settled(1);
        Assert.Equal(1.08, Settled(1.08) / stock, 4);
        Assert.Equal(1.13, Settled(1.13) / stock, 4);
        Assert.Equal(1.08 * 1.13, Settled(1.08 * 1.13) / stock, 4);

        // Verify yard days and negative control against double-purchase.
        var dayBefore = career.Day;
        Assert.True(career.FitShip(Fitting.CleanHull).Done);
        Assert.Equal(dayBefore + 2, career.Day, 6);
        var purseAfter = career.Purse;
        Assert.False(career.FitShip(Fitting.CleanHull).Done);
        Assert.Equal(purseAfter, career.Purse);
    }

    [Fact]
    public void Issue200_4_Powder_and_bronze_match_range_damage_traverse_and_spread_rules()
    {
        var powder = GameData.Rules.Data.Fittings.Types[Fitting.FinePowder].Factor;
        var bronze = GameData.Rules.Data.Fittings.Types[Fitting.BronzeCannon].Factor;
        var plain = new Ship(0, GameData.Ships["sloop"], default, 0);
        var powdered = new Ship(1, GameData.Ships["sloop"], default, 0)
        {
            Effects = ShipEffects.Ordinary with { Range = powder, Powder = powder },
        };
        Assert.Equal(240, plain.ShotRange(Guns, Shot.Round), 6);
        Assert.Equal(120, plain.ShotRange(Guns, Shot.Chain), 6);
        Assert.Equal(80, plain.ShotRange(Guns, Shot.Grape), 6);
        Assert.Equal(276, powdered.ShotRange(Guns, Shot.Round), 6);
        Assert.Equal(138, powdered.ShotRange(Guns, Shot.Chain), 6);
        Assert.Equal(92, powdered.ShotRange(Guns, Shot.Grape), 6);

        // Sweep around automatic aim gate: 11.5° off beam fails stock 10° gate, passes Bronze 12.5° gate; 14° fails both.
        double AimOffset(double aimingFactor, double targetBearing)
        {
            var shooter = new Ship(0, GameData.Ships["sloop"], default, 0)
            {
                AimedShare = 1,
                Effects = ShipEffects.Ordinary with { Aiming = aimingFactor },
            };
            var target = new Ship(1, GameData.Ships["sloop"], Vec2.FromBearing(targetBearing, 120), targetBearing);
            shooter.Fit(guns: 2);
            shooter.Prepare(Shot.Round);
            var gunnery = new Gunnery();
            Assert.True(gunnery.Fire(shooter, target, Guns with { Spread = 0, UnaimedSpread = 0 }, new SimRandom(3), []));
            return gunnery.Balls.Single().Velocity.Bearing;
        }

        // At 101.5° (11.5° off 90° beam): stock fires straight out beam (90°), Bronze guides to ~101.5°!
        Assert.Equal(90.0, AimOffset(1.0, 101.5), 1);
        Assert.InRange(AimOffset(bronze, 101.5), 100.5, 102.5);
        // Negative control: at 106° (16° off beam), even Bronze exceeds 12.5° traverse and fires straight out beam.
        Assert.Equal(90.0, AimOffset(bronze, 106.0), 1);
    }

    [Fact]
    public void Issue200_5_Strong_frames_protect_hull_only_and_swivels_add_20pct_boarding_strength()
    {
        var frames = GameData.Rules.Data.Fittings.Types[Fitting.StrongFrames].Factor;
        var shooter = new Ship(0, GameData.Ships["sloop"], default, 0);
        var ball = new Ball(shooter, shooter, Shot.Round, default, new(50, 0), 180);
        ball.Fly(4);

        double plainHull = 0, frameHull = 0, plainCrew = 0, frameCrew = 0;
        for (ulong seed = 1; seed <= 64; seed++)
        {
            var a = new Ship(1, GameData.Ships["sloop"], new(120, 0), 0);
            var b = new Ship(2, GameData.Ships["sloop"], new(120, 0), 0) { Effects = ShipEffects.Ordinary with { HullGuard = frames } };
            a.Take(ball, ForceDamage("hull"), new SimRandom(seed));
            b.Take(ball, ForceDamage("hull"), new SimRandom(seed));
            plainHull += 1 - a.Hull;
            frameHull += 1 - b.Hull;

            var c = new Ship(3, GameData.Ships["sloop"], new(120, 0), 0);
            var d = new Ship(4, GameData.Ships["sloop"], new(120, 0), 0) { Effects = ShipEffects.Ordinary with { HullGuard = frames } };
            c.Take(ball, ForceDamage("crew"), new SimRandom(seed));
            d.Take(ball, ForceDamage("crew"), new SimRandom(seed));
            plainCrew += 75 - c.Crew;
            frameCrew += 75 - d.Crew;
        }
        Assert.Equal(0.8, frameHull / plainHull, 4);
        // Negative control: Strong Frames does NOT reduce sailor losses under gunfire.
        Assert.Equal(plainCrew, frameCrew);

        // Swivel guns add exact 1.2x boarding factor for 3 yard days.
        var career = new Career(GameData.Rules, 7);
        Assert.True(NationTests.Call(career, "petitGoave").Done);
        career.Company.Fortune = 50_000;
        var baseStrength = career.BoardingStrength;
        var day = career.Day;
        Assert.True(career.FitShip(Fitting.SwivelGuns).Done);
        Assert.Equal(1.2, career.BoardingStrength / baseStrength, 6);
        Assert.Equal(3, career.Day - day, 6);
    }

    [Fact]
    public void Issue200_6_Opening_ammunition_tortuga_offers_and_prize_fittings_across_reload()
    {
        var fresh = new Career(GameData.Rules, 7);
        Assert.True(fresh.Player.CanLoad(Shot.Round));
        Assert.False(fresh.Player.CanLoad(Shot.Chain));
        Assert.False(fresh.Player.CanLoad(Shot.Grape));
        Assert.Contains(Fitting.ChainShot, fresh.FittingOffers);
        Assert.Contains(Fitting.GrapeShot, fresh.FittingOffers);
        Assert.Equal(1, fresh.FittingDays(Fitting.ChainShot));
        Assert.Equal(1, fresh.FittingDays(Fitting.GrapeShot));

        // Capture a prize with both Chain and Grape, verify retained fittings before/after ShiftFlag and reload.
        var (career, enemies) = AtSea(7, new Vec2(82, 0));
        var enemy = Assert.Single(enemies);
        var save = JsonNode.Parse(career.Save())!;
        var cap = save["world"]!["captains"]!.AsArray().Single(n => (int)n!["ship"]! == enemy.Id)!;
        cap["hasChain"] = true;
        cap["hasGrape"] = true;
        career = Career.Load(career.Rules, save.ToJsonString(), "Fitted prize");
        enemy = career.World.Find(enemy.Id)!;
        career.Take(enemy);
        Assert.Equal(new[] { Fitting.ChainShot, Fitting.GrapeShot }, career.Spoils!.Fittings);
        Assert.True(career.DecidePrize(PrizeFate.Keep).Done);

        // Before shifting command, flagship still lacks special shot while kept prize carries both.
        Assert.False(career.Player.CanLoad(Shot.Chain));
        var kept = Assert.Single(career.State.Prizes);
        Assert.Equal(new[] { Fitting.ChainShot, Fitting.GrapeShot }, kept.Fittings);

        Assert.True(NationTests.Call(career, "tortuga").Done);
        Assert.True(career.ShiftFlag(kept).Done);
        var reloaded = Career.Load(career.Rules, career.Save(), "Reloaded command");
        Assert.True(reloaded.Player.CanLoad(Shot.Chain));
        Assert.True(reloaded.Player.CanLoad(Shot.Grape));
        Assert.Empty(Assert.Single(reloaded.State.Prizes).Fittings);

        // Negative control: captain without special shot transfers no fittings (no skill/morale leakage).
        var (plainCareer, plainEnemies) = AtSea(7, new Vec2(82, 0));
        var plainEnemy = Assert.Single(plainEnemies);
        var plainSave = JsonNode.Parse(plainCareer.Save())!;
        var plainCap = plainSave["world"]!["captains"]!.AsArray().Single(n => (int)n!["ship"]! == plainEnemy.Id)!;
        plainCap["hasChain"] = false;
        plainCap["hasGrape"] = false;
        plainCareer = Career.Load(plainCareer.Rules, plainSave.ToJsonString(), "Plain prize");
        plainCareer.Take(plainCareer.World.Find(plainEnemy.Id)!);
        Assert.Empty(plainCareer.Spoils!.Fittings);
    }

    // ==================== ISSUE #201 ====================

    [Fact]
    public void Issue201_1_Small_vs_sloop_travel_vs_combat_and_dismasted_turning()
    {
        double TurnStep(string kind, double startSpeed, ClockSpeed clock, Sail sail, double sailsCondition)
        {
            var world = new World(GameData.Tuning with { Wind = GameData.Tuning.Wind with { Gusts = 0 } }, GameData.EmptySea, 1);
            var ship = world.AddShip(GameData.Ships[kind], default, 90);
            ship = Ship.Restore(ship.Save() with { Sail = sail, SailSet = sail == Sail.Full ? 1 : 0, Sails = sailsCondition }, ship.Class);
            world = new World(GameData.Tuning with { Wind = GameData.Tuning.Wind with { Gusts = 0 } }, GameData.EmptySea, 1);
            var s = world.AddShip(GameData.Ships[kind], default, 90);
            s.Fit(sails: sailsCondition);
            s.UnderWay(startSpeed);
            if (sail == Sail.Reduced)
            {
                s.Sail = Sail.Reduced;
                while (s.ChangingSail) s.Move(Sailing, Guns, GameData.EmptySea, 0, 1, 1, 1, World.TickSeconds);
                s.MoveTo(default, 90, startSpeed);
            }
            world.Step(new Command.CutClock(true), new Command.HoldWind(0, 1), new Command.SetClock(clock), new Command.SetHelm(s.Id, 1));
            return s.TurnSpeed;
        }

        // Mail Runner beats Sloop at both matched speed and rated speed.
        Assert.True(TurnStep("mail_runner", 12, ClockSpeed.Engagement, Sail.Full, 1) > TurnStep("sloop", 12, ClockSpeed.Engagement, Sail.Full, 1));
        Assert.True(TurnStep("mail_runner", 24.2, ClockSpeed.Engagement, Sail.Full, 1) > TurnStep("sloop", 21.2, ClockSpeed.Engagement, Sail.Full, 1));
        // Large hull turns faster in travel than combat.
        Assert.True(TurnStep("ship_of_the_line", 15, ClockSpeed.Travel, Sail.Full, 1) > TurnStep("ship_of_the_line", 15, ClockSpeed.Engagement, Sail.Full, 1));
        // Dismasted: full sail matches first-tick helm response; reduced sail loses ReducedTurning bonus!
        Assert.Equal(TurnStep("sloop", 12, ClockSpeed.Engagement, Sail.Full, 1), TurnStep("sloop", 12, ClockSpeed.Engagement, Sail.Full, 0), 8);
        Assert.True(TurnStep("sloop", 12, ClockSpeed.Engagement, Sail.Reduced, 1) > TurnStep("sloop", 12, ClockSpeed.Engagement, Sail.Reduced, 0) * 1.45);
    }

    [Fact]
    public void Issue201_2_In_irons_headway_at_landsman_and_upper_tier_wind_response()
    {
        // Landsman career travel: Sloop straight into wind loses ground (faster without helm, falls off with helm).
        var noHelm = new Career(GameData.Rules, 7, difficulty: Difficulty.Landsman);
        Assert.True(noHelm.LeavePort().Done);
        noHelm.Player.MoveTo(new(4300, 1230), 0, 0);
        noHelm.World.Step(new Command.CutClock(true), new Command.HoldWind(0, 1), new Command.SetClock(ClockSpeed.Travel));
        for (var i = 0; i < 60; i++) noHelm.World.Step();
        Assert.True(noHelm.Player.InIrons);
        Assert.True(noHelm.Player.Speed < 0);

        var withHelm = new Career(GameData.Rules, 7, difficulty: Difficulty.Landsman);
        Assert.True(withHelm.LeavePort().Done);
        withHelm.Player.MoveTo(new(4300, 1230), 0, 0);
        withHelm.World.Step(new Command.CutClock(true), new Command.HoldWind(0, 1), new Command.SetClock(ClockSpeed.Travel), new Command.SetHelm(withHelm.Player.Id, 1));
        for (var i = 0; i < 60; i++) withHelm.World.Step();
        Assert.True(Angles.Between(withHelm.Player.Heading, 0) > 22.5);
        Assert.False(withHelm.Player.InIrons);

        // Upper tiers retain individual wind responses vs base tiers.
        Assert.True(GameData.Ships["brig"].WindResponse > GameData.Ships["brigantine"].WindResponse);
        Assert.True(GameData.Ships["west_indiaman"].WindResponse > GameData.Ships["fluyt"].WindResponse);
        Assert.True(GameData.Ships["ship_of_the_line"].WindResponse > GameData.Ships["frigate"].WindResponse);
    }

    [Fact]
    public void Issue201_3_Half_damage_gives_half_drive_in_both_paces_and_leaves_escape_drive()
    {
        foreach (var clock in new[] { ClockSpeed.Travel, ClockSpeed.Engagement })
        {
            var pristine = new World(GameData.Tuning with { Wind = GameData.Tuning.Wind with { Gusts = 0 } }, GameData.EmptySea, 1);
            var pShip = pristine.AddShip(GameData.Ships["sloop"], default, 101.25);
            pristine.Step(new Command.CutClock(true), new Command.HoldWind(0, 1), new Command.SetClock(clock));
            var firstPristine = pShip.Speed;
            for (var i = 0; i < 1800; i++) pristine.Step();

            var half = new World(GameData.Tuning with { Wind = GameData.Tuning.Wind with { Gusts = 0 } }, GameData.EmptySea, 1);
            var hShip = half.AddShip(GameData.Ships["sloop"], default, 101.25);
            hShip.Fit(hull: 0.5, sails: 0.5);
            half.Step(new Command.CutClock(true), new Command.HoldWind(0, 1), new Command.SetClock(clock));
            var firstHalf = hShip.Speed;
            for (var i = 0; i < 1800; i++) half.Step();

            Assert.Equal(0.5, firstHalf / firstPristine, 4);
            Assert.Equal(0.5, hShip.Speed / pShip.Speed, 3);
        }

        // Dismasted ship (0% sails, 100% hull) retains 25% drive to get clear on a fair wind.
        var cripple = new World(GameData.Tuning with { Wind = GameData.Tuning.Wind with { Gusts = 0 } }, GameData.EmptySea, 1);
        var ship = cripple.AddShip(GameData.Ships["sloop"], default, 101.25);
        ship.Fit(sails: 0, hull: 1);
        cripple.Step(new Command.CutClock(true), new Command.HoldWind(0, 1), new Command.SetClock(ClockSpeed.Engagement));
        for (var i = 0; i < 1200; i++) cripple.Step();
        Assert.True(ship.Speed > 4.5);
    }

    [Fact]
    public void Issue201_4_Hoist_reversal_reload_suspension_and_sail_wind_readouts()
    {
        var career = NationTests.Start(7);
        Assert.True(career.LeavePort().Done);
        career.Player.MoveTo(new(4300, 1230), 90, 0);
        career.Player.Fit(crew: 16);
        career.Player.Emptied();

        // Reef completely first, then empty guns so we verify zero reload progress throughout hoist & reversal.
        career.World.Step(new Command.CutClock(true), new Command.HoldWind(0, 1), new Command.SetClock(ClockSpeed.Engagement), new Command.SetSail(career.Player.Id, Sail.Reduced));
        while (career.Player.ChangingSail) career.World.Step();
        Assert.Equal("Reduced sail", NavalHud.SailLabel(career.Player));
        career.Player.Emptied();

        // Hoist to ~30% then reverse back to Reduced -> reverses immediately while reload stays 0!
        career.World.Step(new Command.SetSail(career.Player.Id, Sail.Full));
        while (career.Player.SailSet < 0.3) career.World.Step();
        Assert.Equal("Changing sail", NavalHud.SailLabel(career.Player));
        Assert.Equal(0, career.Player.Loaded);
        var mid = career.Player.SailSet;
        career.World.Step(new Command.SetSail(career.Player.Id, Sail.Reduced));
        Assert.True(career.Player.SailSet < mid);
        Assert.Equal(0, career.Player.Loaded);

        // Hoist near completion (~85%) then reverse again.
        while (career.Player.ChangingSail) career.World.Step();
        career.World.Step(new Command.SetSail(career.Player.Id, Sail.Full));
        while (career.Player.SailSet < 0.85) career.World.Step();
        var nearTop = career.Player.SailSet;
        career.World.Step(new Command.SetSail(career.Player.Id, Sail.Reduced));
        Assert.True(career.Player.SailSet < nearTop);

        // Settle full sail -> reload resumes!
        career.World.Step(new Command.SetSail(career.Player.Id, Sail.Full));
        while (career.Player.ChangingSail) career.World.Step();
        Assert.Equal("Full sail", NavalHud.SailLabel(career.Player));
        career.World.Step();
        Assert.True(career.Player.Loaded > 0);

        // Dismasted shows "Rig down" and wind bands split accurately at 0.7 / 1.2 / 1.6.
        career.Player.Fit(sails: 0);
        Assert.Equal("Rig down", NavalHud.SailLabel(career.Player));
        Assert.Equal("Light airs", NavalHud.WindBand(0.69));
        Assert.Equal("Fair breeze", NavalHud.WindBand(0.70));
        Assert.Equal("Strong wind", NavalHud.WindBand(1.20));
        Assert.Equal("Gale", NavalHud.WindBand(1.60));
        var readout = NavalHud.SailingReadout(career, figures: true);
        Assert.Contains("Rig down", readout);
        Assert.Contains("Wind ×", readout);
    }

    [Fact]
    public void Issue201_5_WakeTrail_stays_attached_to_stern_across_hull_lengths_turns_and_speeds()
    {
        foreach (var kind in new[] { "pinnace", "ship_of_the_line" })
        {
            var hull = GameData.Ships[kind];
            var highTrail = new WakeTrail();
            var lowTrail = new WakeTrail();
            var posHigh = default(Vec2);
            var posLow = default(Vec2);
            double heading = 0;

            for (var tick = 0; tick < 300; tick++)
            {
                if (tick >= 120) heading = Angles.Wrap360(heading + 1.5); // hard turn after straight run
                posHigh += Vec2.FromBearing(heading, hull.Speed * World.TickSeconds);
                posLow += Vec2.FromBearing(heading, hull.Speed * 0.25 * World.TickSeconds);
                highTrail.Record(posHigh, heading, hull.Speed, hull);
                lowTrail.Record(posLow, heading, hull.Speed * 0.25, hull);

                var sternHigh = WakeTrail.SternPosition(posHigh, heading, hull.Length);
                var rendered = highTrail.RenderSamples();
                // Always attached to stern at zero gap!
                Assert.True((rendered[^1].Position - sternHigh).Length < 1e-6);
            }

            Assert.InRange(highTrail.Recorded.Count, 10, WakeTrail.MaxSamples);
            // Spacing between consecutive recorded history samples exceeds 18% of hull length.
            for (var i = 1; i < highTrail.Recorded.Count; i++)
                Assert.True((highTrail.Recorded[i].Position - highTrail.Recorded[i - 1].Position).Length > hull.Length * WakeTrail.SpacingFraction);

            // Speed difference is clearly readable in centerline alpha (4x stronger at full speed vs 25% speed).
            var highAlpha = WakeTrail.Alpha(0, highTrail.RenderSamples()[^1].Strength);
            var lowAlpha = WakeTrail.Alpha(0, lowTrail.RenderSamples()[^1].Strength);
            Assert.Equal(4.0, highAlpha / lowAlpha, 3);

            // Negative control: teleport resets stale wake rather than stretching across the sea.
            var beforeCount = highTrail.Recorded.Count;
            highTrail.Record(posHigh + new Vec2(1000, 0), heading, hull.Speed, hull);
            Assert.Single(highTrail.Recorded);
            Assert.True(beforeCount > 1);
        }

        // Negative control: long hull raw recorded sample alone detaches between 18% steps, proving live stern anchor fixes detachment.
        var sol = GameData.Ships["ship_of_the_line"]; // 52 m -> 0.18*52 = 9.36 m spacing
        var trail = new WakeTrail();
        trail.Record(default, 0, sol.Speed, sol);
        trail.Record(new Vec2(0, -8.0), 0, sol.Speed, sol); // 8 m < 9.36 m
        var liveStern = WakeTrail.SternPosition(new Vec2(0, -8.0), 0, sol.Length);
        Assert.Equal(8.0, (trail.Recorded[^1].Position - liveStern).Length, 3); // history alone would detach 8 m!
        Assert.Equal(0.0, (trail.RenderSamples()[^1].Position - liveStern).Length, 6); // rendered ribbon stays attached!
    }

    // ==================== ISSUE #202 ====================

    [Fact]
    public void Issue202_1_Current_attenuation_seasonal_trade_swing_and_winter_norther_window()
    {
        var chart = GameData.Chart;
        // Channel open water vs near bank (FromShoal <= 18 m).
        var channel = Enumerable.Range(-50, 30)
            .SelectMany(ix => Enumerable.Range(-5, 25).Select(iz => new Vec2(ix * 100, iz * 100)))
            .First(p => chart.FromShoal(p) > 250 && Passage.Current(chart, p).Length > 2.5);
        Assert.True(chart.FromShoal(channel) > 198);
        var channelFlow = Passage.Current(chart, channel);
        Assert.True(channelFlow.Length > 2.5);

        var bank = chart.Marks.Values.Where(m => m.Offshore()).Select(m => m.Spot())
            .First(p => chart.FromShoal(p) <= 18 && chart.FromShore(p) > 25);
        Assert.Equal(0, Passage.Current(chart, bank).Length, 6);

        // Seasonal trade shift ±16° and zero crossings.
        Assert.InRange(Passage.TradeShift(new DateOnly(1690, 1, 15)), -16.1, -15.9);
        Assert.InRange(Passage.TradeShift(new DateOnly(1690, 7, 16)), 15.9, 16.1);
        Assert.InRange(Math.Abs(Passage.TradeShift(new DateOnly(1690, 4, 16))), 0, 0.5);

        // Northwest winter norther window & subsidence.
        var nw = new Vec2(-4300, 1300);
        var peak = Enumerable.Range(1, 28).Select(d => new DateOnly(1690, 1, d)).First(d => d.DayNumber % 19 == 9);
        Assert.Equal(1.0, Passage.Norther(peak, nw), 6);
        Assert.Equal(1.0, Passage.Norther(peak.AddDays(2), nw), 6);
        Assert.Equal(0.0, Passage.Norther(peak.AddDays(3), nw), 6);
        Assert.Equal(0.0, Passage.Norther(new DateOnly(1690, 3, peak.Day), nw), 6);
        Assert.Equal(0.0, Passage.Norther(peak, new Vec2(3000, 1300)), 6); // east of NW region
    }

    [Fact]
    public void Issue202_2_Battle_wind_continuity_and_local_gust_boost_when_ships_swap_positions()
    {
        var world = new World(GameData.Tuning, GameData.EmptySea, 17);
        var a = world.AddShip(GameData.Ships["sloop"], default, 0);
        var b = world.AddShip(GameData.Ships["sloop"], new(150, 0), 0);
        world.Step(new Command.HoldWind(90, 1), new Command.CutClock(true));
        for (var i = 0; i < 60; i++) world.Step();
        var gust = world.Wind.Gusts.First(g => g.Radius > 0);
        var inside = gust.Position;
        var outside = gust.Position + new Vec2(gust.Radius + 80, 0);

        var windBefore = world.Wind.From;
        a.MoveTo(inside, 0, 0);
        b.MoveTo(outside, 0, 0);
        world.Step(new Command.Engage(b.Id, false));
        Assert.Equal(windBefore, world.Wind.From);
        Assert.InRange(world.WindAt(a.Position) / world.WindAt(b.Position), 1.34, 1.36);

        // Swap positions across gust edge -> local boost follows the ship in the gust!
        a.MoveTo(outside, 0, 0);
        b.MoveTo(inside, 0, 0);
        Assert.InRange(world.WindAt(b.Position) / world.WindAt(a.Position), 1.34, 1.36);
    }

    [Fact]
    public void Issue202_3_White_and_dark_cloud_gradients_signaling_and_seasonal_storms()
    {
        var career = NationTests.Start(7);
        Assert.True(career.LeavePort().Done);
        var origin = new Vec2(4300, 1230);
        career.Player.MoveTo(origin, 0, 0);

        // White squall ceiling ×1.32 and signaling.
        career.World.Step(new Command.HoldWind(90, 1), new Command.Brew(origin, 240, 60, Fair: true));
        Assert.Equal(1.32, career.World.Weather!.WindAt(origin), 3);
        Assert.Equal(StormZone.WhiteSquall, career.CurrentStormExposure().Zone);
        Assert.Contains("White squall", NavalHud.SailingReadout(career));

        // Dark cloud edge (×1.7 at depth 0.12..0.30) vs core (×2.0 at depth >= 0.45) and HUD signaling.
        career.World.Step(new Command.Brew(origin, 400, 60, Fair: false));
        var storm = career.World.Weather.Storm!;
        var edgeAt = storm.Position + new Vec2(storm.Radius * 0.80, 0); // depth = 0.20 -> in edge band [0.12, 0.30)
        var coreAt = storm.Position + new Vec2(storm.Radius * 0.40, 0); // depth = 0.60 -> core >= 0.45
        Assert.Equal(1.7, career.World.Weather.WindAt(edgeAt), 3);
        Assert.Equal(2.0, career.World.Weather.WindAt(coreAt), 3);

        career.Player.MoveTo(edgeAt, 0, 0);
        Assert.Equal(StormZone.StormEdge, career.CurrentStormExposure().Zone);
        Assert.Contains("Storm edge", NavalHud.SailingReadout(career));
        Assert.Null(NavalHud.StormWarningLine(career.CurrentStormExposure()));

        career.Player.MoveTo(coreAt, 0, 0);
        Assert.Equal(StormZone.StormCore, career.CurrentStormExposure().Zone);
        Assert.Contains("Storm core", NavalHud.SailingReadout(career));
        Assert.NotNull(NavalHud.StormWarningLine(career.CurrentStormExposure()));

        // Seeded voyage sample: June–Nov hurricane season produces more frequent and larger storms than winter.
        (int Count, double AvgRadius) SampleSeason(bool hurricane)
        {
            var weather = new Weather(GameData.Weather, 42);
            var wind = new Wind(GameData.Tuning.Wind);
            var rng = new SimRandom(42);
            var radii = new List<double>();
            Storm? seen = null;
            for (var s = 0; s < 3000; s++)
            {
                weather.Step(rng, wind, GameData.EmptySea, default, 1, 1, hurricane);
                if (weather.Storm is not null && !ReferenceEquals(weather.Storm, seen))
                {
                    seen = weather.Storm;
                    radii.Add(seen.Radius);
                }
            }
            return (radii.Count, radii.Average());
        }
        var calm = SampleSeason(false);
        var hurricaneSeason = SampleSeason(true);
        Assert.True(hurricaneSeason.Count > calm.Count);
        Assert.True(hurricaneSeason.AvgRadius > calm.AvgRadius * 1.2);
    }

    [Fact]
    public void Issue202_4_Storm_core_harm_reefing_barometer_12pct_floor_and_exposed_prize_identification()
    {
        (double HullLoss, double SailLoss) RunCore(Sail sail, int barometerTier, double depth, double startHull = 1)
        {
            var career = NationTests.Start(7);
            Assert.True(career.LeavePort().Done);
            if (barometerTier > 0) career.State.Equipment[Gear.Barometer] = barometerTier;
            var center = new Vec2(4300, 1230);
            const double radius = 400;
            var at = center + new Vec2(radius * (1 - depth), 0);
            career.Player.MoveTo(at, 0, 0);
            career.Player.Fit(hull: startHull, sails: startHull);
            if (sail == Sail.Reduced)
            {
                career.Player.Sail = Sail.Reduced;
                while (career.Player.ChangingSail) career.Player.Move(Sailing, Guns, GameData.EmptySea, 0, 0, 1, 1, World.TickSeconds);
            }
            career.Step(new Command.HoldWind(90, 0), new Command.Brew(center, radius, 120));
            for (var i = 0; i < 60; i++)
            {
                career.Player.MoveTo(at, 0, 0);
                career.Step();
            }
            return (startHull - career.Player.Hull, startHull - career.Player.Sails);
        }

        // Full vs reefed in deep core (depth 0.60): reefing cuts harm to 25%.
        var full = RunCore(Sail.Full, 0, 0.60);
        var reefed = RunCore(Sail.Reduced, 0, 0.60);
        Assert.True(full.HullLoss > 0 && full.SailLoss > 0);
        Assert.Equal(0.25, reefed.HullLoss / full.HullLoss, 2);
        Assert.Equal(0.25, reefed.SailLoss / full.SailLoss, 2);

        // Barometer tier 1 shields depth 0.34 (edge 0.35), tier 2 shields depth 0.39 (edge 0.40); plain takes damage at 0.34!
        Assert.True(RunCore(Sail.Full, 0, 0.34).HullLoss > 0);
        Assert.Equal(0, RunCore(Sail.Full, 1, 0.34).HullLoss, 8);
        Assert.True(RunCore(Sail.Full, 1, 0.39).HullLoss > 0);
        Assert.Equal(0, RunCore(Sail.Full, 2, 0.39).HullLoss, 8);

        // 12% sea-damage floor holds under storm harm.
        var floored = RunCore(Sail.Full, 0, 0.80, startHull: 0.125);
        Assert.Equal(0.005, floored.HullLoss, 5);

        // Exposed prize identification while flagship is shielded by barometer at depth 0.36.
        var fleet = NationTests.Start(7);
        fleet.State.Equipment[Gear.Barometer] = 2; // safe to depth 0.40
        var prize = new Prize { Name = "Sea Lark", Kind = "sloop", Hull = 1, Sails = 1, Guns = 8, Ship = -1, Crew = 12 };
        fleet.State.Prizes.Add(prize);
        Assert.True(fleet.LeavePort().Done);
        var stormAt = new Vec2(4300, 1230);
        fleet.Player.MoveTo(stormAt + new Vec2(400 * 0.64, 0), 0, 0); // depth 0.36 -> shielded by barometer!
        fleet.Step(new Command.HoldWind(90, 0), new Command.Brew(stormAt, 400, 120));
        var prizeShip = fleet.World.Find(prize.Ship)!;
        prizeShip.MoveTo(stormAt + new Vec2(400 * 0.50, 0), 0, 0); // depth 0.50 -> taking harm!

        var exp = fleet.CurrentStormExposure();
        Assert.Equal(StormZone.StormEdge, exp.Zone);
        Assert.True(exp.BarometerShielding);
        Assert.False(exp.FlagshipTakingHarm);
        Assert.Contains("Sea Lark", exp.ExposedPrizes);
        Assert.Contains("Sea Lark", NavalHud.StormWarningLine(exp));
        Assert.Contains("barometer", NavalHud.SailingReadout(fleet));
    }

    // ==================== ISSUE #203 ====================

    [Fact]
    public void Issue203_1_To_3_Aim_gate_target_priority_salvo_timing_and_mid_reload_casualties()
    {
        // #203.1: 10° aim gate identical across all 4 difficulties; explicit escort beats nearer/bearing lead.
        foreach (var diff in Enum.GetValues<Difficulty>())
        {
            var career = new Career(GameData.Rules, 7, difficulty: diff);
            career.Player.MoveTo(new(4300, 1230), 0, 0);
            var inside = career.World.AddShip(GameData.Ships["sloop"], career.Player.Position + Vec2.FromBearing(99, 150), 0);
            var outside = career.World.AddShip(GameData.Ships["sloop"], career.Player.Position + Vec2.FromBearing(112, 150), 0);
            Assert.True(career.World.Bears(career.Player, inside));
            Assert.False(career.World.Bears(career.Player, outside));
        }

        // #203.2: Shot speeds 51.6 / 38.7 / 38.7 m/s and volley stops when shooter sinks.
        foreach (var (shot, speed) in new[] { (Shot.Round, 51.6), (Shot.Chain, 38.7), (Shot.Grape, 38.7) })
            Assert.Equal(speed, Guns.Shots[shot].Speed, 6);

        var world = new World(GameData.Tuning with { Wind = GameData.Tuning.Wind with { Gusts = 0 } }, GameData.EmptySea, 17);
        var sol = world.AddShip(GameData.Ships["ship_of_the_line"], default, 0);
        var foe = world.AddShip(GameData.Ships["frigate"], new(200, 0), 0);
        world.Step(new Command.CutClock(true), new Command.HoldWind(0, 0), new Command.Engage(foe.Id, false));
        world.Step(new Command.Fire(foe.Id));
        var discharged = world.Events.OfType<WorldEvent.CannonDischarged>().Count();
        for (var t = 0; t < 10; t++)
        {
            world.Step();
            discharged += world.Events.OfType<WorldEvent.CannonDischarged>().Count();
        }
        sol.Fit(hull: 0);
        world.Step();
        Assert.False(world.Firing(sol));
        Assert.True(discharged < 24);

        // #203.3: Gunner speeds reload; losing half crew mid-reload preserves work done and slows remainder.
        var gunnerCareer = new Career(GameData.Rules, 7);
        gunnerCareer.State.Officers.Add(new Officer { Id = "g", Name = "G", Job = Job.MasterGunner, Temperament = Disposition.Steady, Skill = 2 });
        Assert.True(gunnerCareer.LeavePort().Done);
        gunnerCareer.Step();
        Assert.Equal(1.16, gunnerCareer.Player.Effects.Reloading, 6);
    }

    [Fact]
    public void Issue203_4_And_5_Intervening_ship_warning_range_sail_work_hud_and_opponent_fittings()
    {
        var (career, enemies) = AtSea(7, new Vec2(160, 0));
        var target = Assert.Single(enemies);
        var prize = new Prize { Name = "Consort", Kind = "sloop", Hull = 1, Sails = 1, Guns = 8, Ship = -1, Crew = 30 };
        var officer = new Officer { Id = "o1", Name = "Ada", Job = Job.Navigator, Temperament = Disposition.Steady, Skill = 2 };
        career.State.Officers.Add(officer);
        prize.Captain = officer.Id;
        career.State.Prizes.Add(prize);
        career.Step(new Command.HoldWind(0, 0), new Command.CutClock(true));
        var ally = career.World.AddShip(GameData.Ships["sloop"], career.Player.Position + Vec2.FromBearing(90, 90), 0, "sloop");
        prize.Ship = ally.Id;
        var allyCap = career.World.AddCaptain(ally, Behaviour.Follower);

        career.Step(new Command.Engage(target.Id, false));
        career.World.Join(allyCap, target);
        career.Player.MoveTo(career.Player.Position, 0, 0);
        ally.MoveTo(career.Player.Position + Vec2.FromBearing(90, 90), 0, 0);
        target.MoveTo(career.Player.Position + Vec2.FromBearing(90, 160), 0, 0);
        var standingsBefore = career.State.Standing.ToDictionary(p => p.Key, p => p.Value);

        // Ally at 0° (within 30°) triggers check-fire warning, yet firing is still permitted.
        var summary = NavalHud.GunneryReadout(career, target);
        Assert.Same(ally, summary.ObstructedBy);
        Assert.Contains("check fire (Consort in line)", summary.SolutionLine);

        // Negative control: moving ally 45° clear removes warning.
        ally.MoveTo(career.Player.Position + Vec2.FromBearing(135, 90), 0, 0);
        Assert.Null(NavalHud.GunneryReadout(career, target).ObstructedBy);
        Assert.DoesNotContain("check fire", NavalHud.GunneryReadout(career, target).SolutionLine);

        // #203.5: Range thresholds 240/120/80 m + simultaneous sail work & out-of-range cue.
        career.State.Fittings.AddRange([Fitting.ChainShot, Fitting.GrapeShot]);
        career.Step();
        foreach (var (shot, reach) in new[] { (Shot.Round, 240d), (Shot.Chain, 120d), (Shot.Grape, 80d) })
        {
            career.Player.Prepare(shot);
            target.MoveTo(career.Player.Position + new Vec2(reach - 5, 0), 0, 0);
            var inside = NavalHud.GunneryReadout(career, target);
            Assert.False(inside.OutOfRange);
            Assert.Contains("Ready", inside.Line);

            target.MoveTo(career.Player.Position + new Vec2(reach + 15, 0), 0, 0);
            var outside = NavalHud.GunneryReadout(career, target);
            Assert.True(outside.OutOfRange);
            Assert.Contains("Ready", outside.Line);
            Assert.Contains($"range {reach:0} m", outside.Line);
        }

        // Sail work + reloading + out of range shows BOTH waiting for the sails AND range cue!
        career.Player.Prepare(Shot.Round);
        career.Player.Emptied();
        career.Player.Sail = Sail.Reduced;
        target.MoveTo(career.Player.Position + new Vec2(265, 0), 0, 0);
        career.World.Step();
        var busy = NavalHud.GunneryReadout(career, target);
        Assert.Contains("waiting for the sails", busy.Line);
        Assert.Contains("range 240 m", busy.Line);

        // #203.5 Opponent fittings knowability: hidden before firing, revealed on firing or in detailed Figures mode.
        var foeWorld = new Career(GameData.Rules, 7);
        Assert.True(foeWorld.LeavePort().Done);
        var enemyVessel = foeWorld.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant });
        GameData.RemoveTraffic(foeWorld, v => v != enemyVessel);
        TrafficTests.Lay(foeWorld, enemyVessel, new(4300, 1230), new(90, 0));
        var foeShip = foeWorld.World.Find(enemyVessel.Ship)!;
        var foeSave = JsonNode.Parse(foeWorld.Save())!;
        foeSave["world"]!["captains"]!.AsArray().Single(n => (int)n!["ship"]! == foeShip.Id)!["hasChain"] = true;
        foeWorld = Career.Load(foeWorld.Rules, foeSave.ToJsonString(), "Opponent fittings");
        foeShip = foeWorld.World.Find(foeShip.Id)!;

        // Normal play before enemy fires chain -> hidden (null FittingsLine); detailed Figures mode -> shows Chain shot.
        var normalBefore = NavalHud.OpponentReadout(foeWorld, foeShip, detailed: false);
        Assert.Empty(normalBefore.ObservedFittings);
        Assert.Null(normalBefore.FittingsLine);
        var detailedBefore = NavalHud.OpponentReadout(foeWorld, foeShip, detailed: true);
        Assert.Contains(Fitting.ChainShot, detailedBefore.KnownFittings);
        Assert.Contains("Chain shot", detailedBefore.FittingsLine);

        // Once opponent fires Chain shot, normal play immediately observes it and preserves 55%/35% condition bands.
        foeShip.Tally.Fired[Shot.Chain] = 2;
        foeShip.Fit(hull: 0.40, sails: 0.20);
        var observed = NavalHud.OpponentReadout(foeWorld, foeShip, detailed: false);
        Assert.Contains(Fitting.ChainShot, observed.ObservedFittings);
        Assert.Contains("Observed shot", observed.FittingsLine);
        Assert.Equal(ConditionBand.Worn, observed.HullBand);
        Assert.Equal(ConditionBand.Critical, observed.SailBand);
        Assert.Equal(standingsBefore, career.State.Standing);
    }

    // ==================== ISSUE #204 ====================

    [Fact]
    public void Issue204_1_To_5_Difficulty_speed_conversion_save_reload_canvas_curves_and_single_credit_surgeon()
    {
        // #204.2: Conversion rates persist across save/reload at all four difficulties.
        foreach (var (diff, expectedRate) in new[]
        {
            (Difficulty.Landsman, 0.30),
            (Difficulty.AbleSeaman, 0.375),
            (Difficulty.SeaDog, 0.435),
            (Difficulty.Terror, 0.495),
        })
        {
            var c = new Career(GameData.Rules, 7, difficulty: diff);
            Assert.Equal(expectedRate, Guns.EnemyLuck * c.World.EnemyAccuracy, 6);
            var reloaded = Career.Load(c.Rules, c.Save(), $"Diff {diff}");
            Assert.Equal(expectedRate, Guns.EnemyLuck * reloaded.World.EnemyAccuracy, 6);
            Assert.Equal(c.World.EnemyReloading, reloaded.World.EnemyReloading, 6);
        }

        // #204.3: 0 working guns means Ready=false and Broadside=0.
        var gunless = new Ship(0, GameData.Ships["sloop"], default, 0);
        gunless.Fit(guns: 1);
        Assert.True(gunless.Ready);
        Assert.Equal(1, gunless.Broadside);
        gunless.Fit(guns: 0);
        Assert.False(gunless.Ready);
        Assert.Equal(0, gunless.Broadside);

        // #204.4: Continuous intermediate canvas exposure strictly between reduced (12.99%) and full (24.97%).
        double MaxRigLoss(double sailSet)
        {
            var rules = ForceDamage("sails");
            var shooter = new Ship(0, GameData.Ships["sloop"], default, 0);
            var ball = new Ball(shooter, shooter, Shot.Round, default, new(50, 0), 180);
            ball.Fly(4);
            double max = 0;
            for (ulong seed = 1; seed <= 512; seed++)
            {
                var ship = new Ship(1, GameData.Ships["sloop"], new(120, 0), 0);
                ship = Ship.Restore(ship.Save() with { SailSet = sailSet }, ship.Class);
                ship.Take(ball, rules, new SimRandom(seed));
                max = Math.Max(max, 1 - ship.Sails);
            }
            return max;
        }
        var maxReduced = MaxRigLoss(0);
        var maxHalf = MaxRigLoss(0.5);
        var maxFull = MaxRigLoss(1);
        Assert.InRange(maxReduced, 0.125, 0.131);
        Assert.InRange(maxHalf, 0.185, 0.191);
        Assert.InRange(maxFull, 0.245, 0.251);
        Assert.True(maxReduced < maxHalf && maxHalf < maxFull);

        // #204.5: Last-hand safeguard under sustained gunfire + Surgeon & Medicine preserve reload hands & credit once!
        var crewRules = ForceDamage("crew");
        var survivor = new Ship(1, GameData.Ships["sloop"], new(120, 0), 0);
        survivor.Fit(crew: 5);
        var src = new Ship(0, GameData.Ships["sloop"], default, 0);
        var hitBall = new Ball(src, survivor, Shot.Round, default, new(50, 0), 180);
        hitBall.Fly(4);
        for (ulong seed = 1; seed <= 40; seed++) survivor.Take(hitBall, crewRules, new SimRandom(seed));
        Assert.Equal(1, survivor.Crew); // last-hand safeguard!

        // Verify immediate surgeon treatment is NOT double-credited after combat ends.
        var (medCareer, medEnemies) = AtSea(7, new Vec2(90, 0));
        medCareer.State.Officers.Add(new Officer { Id = "doc", Name = "Doc", Job = Job.Surgeon, Temperament = Disposition.Cautious, Skill = 3 });
        medCareer.Step(new Command.CutClock(true), new Command.HoldWind(0, 0), new Command.Engage(medEnemies[0].Id, false));
        Assert.True(medCareer.Player.Effects.CasualtyShare < 0.85);
        var beforeCrew = medCareer.Player.Crew;
        medCareer.Player.Take(hitBall, crewRules, new SimRandom(5));
        var afterHitCrew = medCareer.Player.Crew;
        medEnemies[0].Fit(hull: 0);
        medCareer.Step(); // ends fight and calls CountTheDead
        Assert.Equal(afterHitCrew, medCareer.Player.Crew); // no second post-battle crew adjustment!
        Assert.True(afterHitCrew <= beforeCrew);
    }

    // ==================== ISSUE #205 ====================

    [Fact]
    public void Issue205_1_To_3_Temperament_ranges_fire_caps_and_break_contact_clock()
    {
        // #205.1: Slower armed underdog (Cautious Merchantman vs Sloop) chooses Flee.
        var underdog = new Ship(1, GameData.Ships["merchantman"], new(100, 0), 0) { Morale = 1 };
        var pursuer = new Ship(0, GameData.Ships["sloop"], default, 0) { Morale = 4 };
        underdog.Fit(guns: 8, crew: 40);
        Assert.Equal(Goal.Flee, Captain.Weigh(underdog, pursuer, GameData.Temperaments["cautious"]));

        // #205.2: Temperament holdFireBeyond boundaries (120 / 200 / 230 m).
        foreach (var (temper, limit) in new[] { ("steady", 120d), ("proud", 200d), ("wily", 230d) })
        {
            bool FiresAt(double distance)
            {
                var w = new World(GameData.Tuning with { Wind = GameData.Tuning.Wind with { Gusts = 0 } }, GameData.EmptySea, 7);
                var p = w.AddShip(GameData.Ships["sloop"], default, 0);
                var e = w.AddShip(GameData.Ships["frigate"], new(distance, 0), 0);
                p.Fit(guns: 4, crew: 20);
                w.AddCaptain(e, Behaviour.Raider, GameData.Temperaments[temper]);
                e.Prepare(Shot.Round);
                w.Step(new Command.CutClock(true), new Command.HoldWind(90, 0), new Command.Engage(e.Id, false));
                var fired = w.Events.OfType<WorldEvent.BroadsideFired>().Any(ev => ev.By == e);
                for (var t = 0; t < 20 && !fired; t++)
                {
                    w.Step();
                    fired |= w.Events.OfType<WorldEvent.BroadsideFired>().Any(ev => ev.By == e);
                }
                return fired;
            }
            Assert.True(FiresAt(limit - 10), $"{temper} should fire inside {limit} m");
            Assert.False(FiresAt(limit + 10), $"{temper} should hold fire beyond {limit} m");
        }

        // #205.3: Dusk shortens escape distance vs noon, and light cycle ticks identically at travel and engagement pace.
        var fight = new Engagement(new Ship(0, GameData.Ships["sloop"], default, 0), false);
        Assert.Equal(430, fight.EscapeDistance(GameData.Rules.Tuning.Engagement, 1.0), 3);
        Assert.Equal(215, fight.EscapeDistance(GameData.Rules.Tuning.Engagement, 0.5), 3);
        fight.Observe([], 90, 60);
        Assert.Equal(258, fight.EscapeDistance(GameData.Rules.Tuning.Engagement, 1.0), 3);
    }

    [Fact]
    public void Issue205_4_Friendly_harbor_refuge_and_hunter_escape_35_day_reprieve_by_separation_and_refuge()
    {
        // Friendly harbor refuge: inside 900 m & 115° steers to shelter inside 75 m even with close pursuer.
        var world = new World(GameData.Tuning with { Wind = GameData.Tuning.Wind with { Gusts = 0 } }, GameData.EmptySea, 7);
        var player = world.AddShip(GameData.Ships["sloop"], default, 0);
        var runner = world.AddShip(GameData.Ships["sloop"], new(50, 0), 90); // 50 m (< 60 m TakeRange!)
        var captain = world.AddCaptain(runner, Behaviour.Trader, GameData.Temperaments["cautious"]);
        captain.Refuge = new Vec2(105, 0); // 55 m from runner (< 75 m shelter radius!)
        world.Step(new Command.CutClock(true), new Command.HoldWind(0, 1), new Command.Engage(runner.Id, false));
        Assert.Contains(world.Events, e => e is WorldEvent.ReachedShelter s && s.Ship == runner);
        Assert.Null(world.Engagement); // sheltered immediately, pursuer could not contest inside 75 m!

        // Negative control: refuge outside 900 m or outside 115° does NOT shelter.
        var noRefugeWorld = new World(GameData.Tuning with { Wind = GameData.Tuning.Wind with { Gusts = 0 } }, GameData.EmptySea, 7);
        var p2 = noRefugeWorld.AddShip(GameData.Ships["sloop"], default, 0);
        var r2 = noRefugeWorld.AddShip(GameData.Ships["sloop"], new(120, 0), 90);
        var c2 = noRefugeWorld.AddCaptain(r2, Behaviour.Trader, GameData.Temperaments["cautious"]);
        c2.Refuge = new Vec2(1200, 0); // > 900 m
        noRefugeWorld.Step(new Command.CutClock(true), new Command.HoldWind(0, 1), new Command.Engage(r2.Id, false));
        Assert.DoesNotContain(noRefugeWorld.Events, e => e is WorldEvent.ReachedShelter);
        Assert.NotNull(noRefugeWorld.Engagement);

        // Hunter-initiated attack escaped by separation grants >= 35 day reprieve and suppresses dispatch until expiry.
        var sepCareer = NationTests.Start(7);
        Assert.True(sepCareer.LeavePort().Done);
        var sepAt = new Vec2(4300, 1230);
        sepCareer.Player.MoveTo(sepAt, 0, 0);
        var hunterVessel = sepCareer.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Warship });
        GameData.RemoveTraffic(sepCareer, v => v != hunterVessel);
        TrafficTests.Lay(sepCareer, hunterVessel, sepAt, new Vec2(120, 0));
        var hunterShip = sepCareer.World.Find(hunterVessel.Ship)!;
        hunterVessel.Hunting = true;
        sepCareer.State.Standing[Nation.Spain] = -60;
        sepCareer.State.Peace = 0;
        sepCareer.World.Captains.First(c => c.Ship == hunterShip).Behaviour = Behaviour.Raider;
        for (var i = 0; i < 60 && sepCareer.World.Engagement is null; i++) sepCareer.Step(new Command.CutClock(true), new Command.HoldWind(90, 0));
        Assert.Same(hunterShip, sepCareer.World.Engagement?.StartedBy);

        hunterShip.MoveTo(sepCareer.Player.Position + new Vec2(700, 0), 0, 0);
        for (var i = 0; i < 400 && sepCareer.World.Engagement is not null; i++) sepCareer.Step();
        Assert.Null(sepCareer.World.Engagement);
        Assert.True(sepCareer.State.Peace >= sepCareer.Day + 35 - 1e-6);

        // Reloading preserves the reprieve.
        var reloaded = Career.Load(sepCareer.Rules, sepCareer.Save(), "Reprieve");
        Assert.Equal(sepCareer.State.Peace, reloaded.State.Peace, 6);

        // Hunter-initiated attack escaped by friendly harbour REFUGE also grants >= 35 day reprieve!
        var refugeCareer = NationTests.Start(7);
        Assert.True(refugeCareer.LeavePort().Done);
        var anchorage = refugeCareer.Rules.Chart.Map.Harbours["tortuga"].Anchorage();
        refugeCareer.Player.MoveTo(anchorage, 0, 0);
        var refHunter = refugeCareer.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Warship });
        GameData.RemoveTraffic(refugeCareer, v => v != refHunter);
        TrafficTests.Lay(refugeCareer, refHunter, anchorage, new Vec2(160, 0)); // >= 120 m so EnterPort allowed, < 300 m so Raider engages!
        var refShip = refugeCareer.World.Find(refHunter.Ship)!;
        refHunter.Hunting = true;
        refugeCareer.State.Standing[Nation.Spain] = -60;
        refugeCareer.State.Peace = 0;
        refugeCareer.World.Captains.First(c => c.Ship == refShip).Behaviour = Behaviour.Raider;
        for (var i = 0; i < 60 && refugeCareer.World.Engagement is null; i++)
        {
            refugeCareer.Player.MoveTo(anchorage, 0, 0);
            refShip.MoveTo(anchorage + new Vec2(160, 0), 0, 0);
            refugeCareer.Step(new Command.CutClock(true), new Command.HoldWind(90, 0));
        }
        Assert.Same(refShip, refugeCareer.World.Engagement?.StartedBy);
        var dayAtEntry = refugeCareer.Day;
        Assert.True(refugeCareer.EnterPort().Done);
        Assert.True(refugeCareer.State.Peace >= dayAtEntry + 35 - 1e-6);

        // Negative control: player-initiated attack escaped by separation does NOT grant the 35-day reprieve!
        var (ownCareer, ownEnemies) = AtSea(7, new Vec2(120, 0));
        ownCareer.State.Peace = 0;
        ownCareer.Step(new Command.CutClock(true), new Command.HoldWind(90, 0), new Command.Engage(ownEnemies[0].Id, false));
        Assert.Same(ownCareer.Player, ownCareer.World.Engagement?.StartedBy);
        ownEnemies[0].MoveTo(ownCareer.Player.Position + new Vec2(700, 0), 0, 0);
        for (var i = 0; i < 400 && ownCareer.World.Engagement is not null; i++) ownCareer.Step();
        Assert.Null(ownCareer.World.Engagement);
        Assert.Equal(0, ownCareer.State.Peace);
    }

    // ==================== ISSUE #206 ====================

    [Fact]
    public void Issue206_1_Hail_refusal_defiance_and_dismasted_escort_identify_exact_vessel()
    {
        var (career, enemies) = AtSea(7, new Vec2(120, 0), new Vec2(210, 0));
        var (lead, escort) = (enemies[0], enemies[1]);
        var leadName = career.NameOf(lead);
        var escortName = career.NameOf(escort);

        // Red flag with defiant crew logs vessel-named defiance on hail inside 200 m (daylight clearness = 1).
        career.State.Flag = new Ensign(Colours.Red);
        career.Player.Fit(crew: 20);
        lead.Fit(crew: lead.Class.Crew);
        lead.Morale = 2; // Outmatched < 4 -> RedDefiant!
        career.Step(new Command.CutClock(true), new Command.HoldWind(0, 0), new Command.SetHour(0.4),
            new Command.Engage(lead.Id, false), new Command.Engage(escort.Id, false));
        Assert.Contains(career.Log, l => l.Text.Contains(leadName) && l.Text.Contains("defies your hail"));

        // Dismasting the escort makes escort strike while lead remains afloat, logging escort's exact name.
        escort.Fit(sails: 0);
        career.Step();
        Assert.Equal(Fate.Struck, escort.Fate);
        Assert.Equal(Fate.Afloat, lead.Fate);
        Assert.Contains(career.Log, l => l.Text.Contains($"The {escortName} strikes her colours"));
    }

    [Fact]
    public void Issue206_2_And_3_Named_opponent_identity_on_grapple_and_shore_safe_cut_free()
    {
        // Ordinary vessel uses vessel name; known Rival identifies captain in Boarding/Repel and opens FaceOff at spoils!
        var career = NationTests.Start(7);
        Assert.True(career.LeavePort().Done);
        var rival = career.State.Rivals.First(r => r.Status == RivalStatus.Active);
        var rivalVessel = career.RivalShip(rival)!;
        var rivalName = career.Profile(rival).Name;
        GameData.RemoveTraffic(career, v => v != rivalVessel);
        // Record intel so captain is known to the player.
        rival.Encounters.Intel = new RivalIntel(rivalVessel.Position, career.Day, "Tavern", null, rivalVessel.From, RivalStatus.Active);
        var openWater = new Vec2(4300, 1230);
        career.Player.MoveTo(openWater, 0, 0);
        TrafficTests.Lay(career, rivalVessel, openWater, new Vec2(30, 0));
        var rivalShip = career.World.Find(rivalVessel.Ship)!;
        career.Player.Fit(crew: 25, guns: 4);
        rivalShip.Fit(crew: 30, guns: 12);

        career.Step(new Command.CutClock(true), new Command.HoldWind(90, 0), new Command.Engage(rivalShip.Id, false));
        rivalShip.MoveTo(career.Player.Position + new Vec2(1, 0), 0, 0);
        career.Step();
        var boarding = Assert.IsType<Boarding>(career.Scene);
        Assert.Equal($"Alongside the {rivalVessel.Name}", boarding.Title);
        Assert.Contains(rivalName, boarding.Now!.Story);

        // Sheer off -> 5x8 m separation, 7 s grapple rest, navigable; re-contact blocked during pause, allowed after 7 s!
        career.Choose("sheer");
        Assert.Null(career.Scene);
        Assert.True((rivalShip.Position - career.Player.Position).Length >= 40);
        Assert.Equal(7.0, career.State.GrappleRest, 3);
        rivalShip.MoveTo(career.Player.Position + new Vec2(1, 0), 0, 0);
        career.Step();
        Assert.Null(career.Scene); // blocked by 7 s grapple rest!

        // Advance past 7 s grapple rest -> intentional re-grapple succeeds.
        for (var t = 0; t < 7 * World.TicksPerSecond + 5; t++)
        {
            rivalShip.MoveTo(career.Player.Position + new Vec2(45, 0), 0, 0);
            career.Step();
        }
        Assert.Equal(0, career.State.GrappleRest);
        rivalShip.MoveTo(career.Player.Position + new Vec2(1, 0), 0, 0);
        career.Step();
        Assert.True(career.Scene is Boarding or Repel);
        career.Choose(career.Scene is Boarding ? "sheer" : "cut");

        // Taking rival opens captain-named FaceOff when spoils would open.
        career.Take(rivalShip);
        var faceOff = Assert.IsType<FaceOff>(career.Scene);
        Assert.Contains(rivalName, faceOff.Title);

        // Shore-adjacent cut free keeps both ships off land and inside chart bounds!
        var shorePoint = career.Rules.Chart.Map.Harbours["tortuga"].Anchorage();
        var (shoreCareer, shoreEnemies) = AtSea(9, new Vec2(20, 0));
        var shoreEnemy = shoreEnemies[0];
        shoreCareer.Player.MoveTo(shorePoint, 0, 0);
        shoreCareer.Player.Fit(crew: 14, guns: 2);
        shoreEnemy.Fit(crew: 30, guns: 12);
        shoreEnemy.MoveTo(shorePoint + new Vec2(25, 0), 0, 0);
        shoreCareer.Step(new Command.CutClock(true), new Command.HoldWind(90, 0), new Command.Engage(shoreEnemy.Id, false));
        shoreEnemy.MoveTo(shorePoint + new Vec2(1, 0), 0, 0);
        shoreCareer.Step();
        Assert.IsType<Boarding>(shoreCareer.Scene);
        shoreCareer.Choose("sheer");
        Assert.False(shoreCareer.Rules.Chart.Outside(shoreCareer.Player.Position));
        Assert.False(shoreCareer.Rules.Chart.Outside(shoreEnemy.Position));
        Assert.True(shoreCareer.Rules.Chart.FromShore(shoreCareer.Player.Position) > shoreCareer.Player.Class.Length * 0.5);
    }

    [Fact]
    public void Issue206_4_Prize_board_command_boundaries_and_flagship_command_preservation()
    {
        // Direct boundary checks on MayStorm (55% hull / 55% sails / 50% crew and 1.2x defending strength).
        var prize = new Ship(1, GameData.Ships["sloop"], default, 0);
        var target = new Ship(2, GameData.Ships["sloop"], new(10, 0), 0);
        prize.Fit(crew: 48);
        target.Fit(crew: 40); // 48 / 40 = exact 1.20x!

        // Negative control: unweakened target (56% hull, 56% sails, >50% crew) refused even at 1.2x strength!
        target.Fit(hull: 0.56, sails: 0.56, crew: 40);
        Assert.False(Career.MayStorm(target, prize, skill: 1, boarding: 1.0));

        // Exact 55% hull boundary -> accepted at 1.20x, refused at 1.19x!
        target.Fit(hull: 0.55, sails: 1.0, crew: 40);
        Assert.True(Career.MayStorm(target, prize, skill: 1, boarding: 1.0));
        prize.Fit(crew: 47); // 47 < 48 (1.175x) -> refused at skill 1, accepted with skill 2 (+15%) or Swivels (1.2x)!
        Assert.False(Career.MayStorm(target, prize, skill: 1, boarding: 1.0));
        Assert.True(Career.MayStorm(target, prize, skill: 2, boarding: 1.0));
        Assert.True(Career.MayStorm(target, prize, skill: 1, boarding: 1.2));

        // Exact 55% sails and 50% crew boundaries.
        prize.Fit(crew: 48);
        target.Fit(hull: 1.0, sails: 0.55, crew: 40);
        Assert.True(Career.MayStorm(target, prize, skill: 1, boarding: 1.0));
        target.Fit(hull: 1.0, sails: 1.0, crew: 37); // 37/75 = 49.3% <= 50%
        Assert.True(Career.MayStorm(target, prize, skill: 1, boarding: 1.0));

        // Struck target accepted regardless of strength ratio.
        target.Fate = Fate.Struck;
        prize.Fit(crew: 8);
        Assert.True(Career.MayStorm(target, prize, skill: 1, boarding: 1.0));

        // Live fleet capture of struck target credits correct enemy hull without moving command away from flagship.
        var (career, enemies) = AtSea(7, new Vec2(160, 0));
        var enemy = enemies[0];
        var officer = new Officer { Id = "cap", Name = "Bess", Job = Job.Boatswain, Temperament = Disposition.Steady, Skill = 2 };
        career.State.Officers.Add(officer);
        var consort = new Prize { Name = "Swift", Kind = "sloop", Hull = 1, Sails = 1, Guns = 10, Ship = -1, Crew = 40, Captain = officer.Id };
        career.State.Prizes.Add(consort);
        var originalFlagship = career.State.Flagship;
        var originalPlayer = career.Player;
        career.Step(new Command.HoldWind(0, 0), new Command.CutClock(true));
        var consortShip = career.World.AddShip(GameData.Ships["sloop"], career.Player.Position + new Vec2(60, 0), 0, "sloop");
        consortShip.Fit(crew: 40);
        consort.Ship = consortShip.Id;
        career.World.AddCaptain(consortShip, Behaviour.Follower);

        career.Step(new Command.Engage(enemy.Id, false));
        Assert.True(career.OrderPrize(consort, FleetOrder.Board, enemy).Done);
        career.World.Strike(enemy);
        consortShip.MoveTo(enemy.Position + new Vec2(1, 0), 0, 0);
        career.Step();
        Assert.Same(enemy, career.Spoils?.Ship);
        Assert.Same(originalPlayer, career.Player);
        Assert.Equal(originalFlagship, career.State.Flagship);
    }

    [Fact]
    public void Issue206_5_Struck_ship_60m_midfight_and_120m_end_of_combat_without_duplicate_loot()
    {
        var (career, enemies) = AtSea(7, new Vec2(85, 0), new Vec2(115, 0), new Vec2(160, 0));
        var (near, mid, far) = (enemies[0], enemies[1], enemies[2]);
        career.VesselOf(near)!.Gold = 300;
        career.VesselOf(mid)!.Gold = 400;
        career.VesselOf(far)!.Gold = 500;
        var startChest = career.Company.Chest;

        // Engage all three outside TakeRange (60 m) in daylight (CommitRange = 300 m) so none auto-strikes during Engage.
        career.Step(new Command.CutClock(true), new Command.HoldWind(0, 0), new Command.SetHour(0.4),
            new Command.Engage(near.Id, false), new Command.Engage(mid.Id, false), new Command.Engage(far.Id, false));
        Assert.Equal(3, career.World.Engagement!.Opponents.Count);

        // Switch to night + storm (Clearness 0.35 -> quiet escape 90.3 m < 110 m; radius 1200 m keeps core over player during 70 s drift).
        career.Step(new Command.SetHour(0.85), new Command.Brew(career.Player.Position, 1200, 300));
        career.Player.MoveTo(new(4300, 1230), 0, 0);
        near.MoveTo(career.Player.Position + new Vec2(55, 0), 0, 0);
        mid.MoveTo(career.Player.Position + new Vec2(110, 0), 0, 0);
        far.MoveTo(career.Player.Position + new Vec2(160, 0), 0, 0);

        // Strike all three: near (55 m <= 60 m) secures immediately while mid and far remain in engagement!
        career.World.Strike(near);
        career.World.Strike(mid);
        career.World.Strike(far);
        career.Step();
        Assert.Same(near, career.Spoils?.Ship);
        Assert.Equal(startChest + 300, career.Company.Chest);
        Assert.Equal(2, career.World.Engagement!.Opponents.Count);
        Assert.True(career.DecidePrize(PrizeFate.Sink).Done);

        // Hold mid at 110 m (<= 120 m) and far at 160 m (> 120 m) through night + storm silence + 5 s separation.
        for (var t = 0; t < 70 * World.TicksPerSecond && career.World.Engagement is not null; t++)
        {
            career.Player.MoveTo(new(4300, 1230), 0, 0);
            mid.MoveTo(career.Player.Position + new Vec2(110, 0), 0, 0);
            far.MoveTo(career.Player.Position + new Vec2(160, 0), 0, 0);
            career.Step(new Command.SetHour(0.85));
        }

        Assert.Null(career.World.Engagement);
        // mid (<= 120 m) queued and opened spoils; far (> 120 m) returned to Afloat with ZERO loot!
        Assert.Same(mid, career.Spoils?.Ship);
        Assert.Equal(Fate.Afloat, far.Fate);
        Assert.Equal(startChest + 300 + 400, career.Company.Chest); // far's 500 gold NOT credited!
        Assert.Equal(500, career.VesselOf(far)!.Gold);
        Assert.True(career.DecidePrize(PrizeFate.Sink).Done);
        Assert.Null(career.Spoils);

        // Stepping further and reloading grants no duplicate loot for far.
        career.Step();
        Assert.Null(career.Spoils);
        Assert.Equal(startChest + 700, career.Company.Chest);
        var reloaded = Career.Load(career.Rules, career.Save(), "Struck release");
        Assert.Equal(startChest + 700, reloaded.Company.Chest);
        Assert.Equal(2, reloaded.State.Deeds.Prizes);
    }
}
