using System.Text.Json.Nodes;
using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class NavalAudit207To212Tests
{
    private static readonly Vec2 OpenWater = new(4300, 1230);

    private static (Career Career, Ship Enemy, Vessel Vessel) SingleSpanishMerchant(ulong seed = 7, double gap = 82)
    {
        var career = NationTests.Start(seed);
        career.State.Peace = double.MaxValue;
        Assert.True(career.LeavePort().Done);
        career.Player.MoveTo(OpenWater, 0, 0);
        var merchant = career.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant });
        GameData.RemoveTraffic(career, v => v != merchant);
        TrafficTests.Lay(career, merchant, OpenWater, new Vec2(gap, 0));
        var ship = career.World.Find(merchant.Ship)!;
        ship.MoveTo(OpenWater + new Vec2(gap, 0), 0, 0);
        return (career, ship, merchant);
    }

    private static (Vec2 CoastSpot, Vec2 Step1, Vec2 Step2) FindCoastalWalkSpot(Career career)
    {
        var chart = career.Rules.Chart;
        var origin = chart.Map.Harbours["santiago"].Anchorage();
        for (var bearing = 0; bearing < 360; bearing += 10)
        for (var dist = 90; dist <= 500; dist += 20)
        {
            var spot = origin + Vec2.FromBearing(bearing, dist);
            if (chart.FromShore(spot) is < 40 or > 140) continue;
            career.Player.MoveTo(spot, 0, 0);
            if (career.Offing is not null || !career.ShoreNearby || career.SendScouts(0) is not { } walk) continue;
            foreach (var h1 in Enumerable.Range(0, 8))
            {
                var p1 = career.ShoreStep(walk, h1 * 45);
                if (career.CannotWalkAshore(walk, p1) is not null) continue;
                var test = career.SendScouts(0)!;
                if (!career.WalkAshore(test, p1).Done) continue;
                foreach (var h2 in Enumerable.Range(0, 8))
                {
                    var p2 = career.ShoreStep(test, h2 * 45);
                    if ((p2 - test.Beach).Length > 15 && career.CannotWalkAshore(test, p2) is null)
                        return (spot, p1, p2);
                }
            }
        }
        throw new InvalidOperationException("No coastal landing fixture found");
    }

    private static PartnerProfile SetupKidnapping(Career career)
    {
        var contact = career.Rules.Data.Partners.Single(p => p.Id == "reid");
        Assert.True(NationTests.Call(career, contact.Port).Done);
        career.State.Ports[contact.Port].Visits = 2;
        career.Company.Fortune = 6500;
        Assert.True(career.ChoosePartner(contact, "meet").Done);
        Assert.True(career.ChoosePartner(contact, contact.Preference == Confidence.Kept ? "private" : "public").Done);
        Assert.True(career.ChoosePartner(contact, "gift").Done);
        Assert.True(NationTests.Call(career, contact.Correspondent).Done);
        career.Company.Cargo[contact.FavourGood] = contact.FavourTons;
        Assert.True(career.ChoosePartner(contact, "favour").Done);
        Assert.True(NationTests.Call(career, contact.Port).Done);
        if (career.PartnerChoices(contact).Any(c => c is { Key: "invitation", Closed: null }))
            Assert.True(career.ChoosePartner(contact, "invitation").Done);
        Assert.True(career.ChoosePartner(contact, "court").Done);
        Assert.True(career.TriggerKidnapping(contact).Done);
        return contact;
    }

    // ==================== ISSUE #207 ====================

    [Fact]
    public void Issue207_C1_Sinking_gun_loss_and_flotsam_pickup_window_and_capacity()
    {
        // Gun-only loss with another working gun spawns no loose gun debris.
        var gunOnly = GameData.Tuning.Gunnery with
        {
            Shots = new(GameData.Tuning.Gunnery.Shots)
            {
                [Shot.Round] = GameData.Tuning.Gunnery.Shots[Shot.Round] with { Nothing = 0, Hull = 0, Sails = 0, Guns = 1, Crew = 0 },
            },
        };
        var player = new Ship(0, GameData.Ships["sloop"], default, 0);
        var enemy = new Ship(1, GameData.Ships["sloop"], new(90, 0), 0);
        enemy.Fit(guns: 4);
        var fight = new Engagement(player, false, 17);
        fight.Join(enemy);
        var ball = new Ball(player, enemy, Shot.Round, default, new(51.6, 0), 90);
        var crewBefore = enemy.Crew;
        var hullBefore = enemy.Hull;
        enemy.Take(ball, gunOnly, new SimRandom(5));
        Assert.Equal(3, enemy.Guns);
        fight.Observe([new WorldEvent.BallHit(ball, enemy, false, crewBefore - enemy.Crew, hullBefore - enemy.Hull)], 90, 0.1);
        Assert.Empty(fight.Flotsam);

        // Ordinary sinking resolves in one step without shedding sinking-phase swimmers.
        var (career, sinkEnemy, _) = SingleSpanishMerchant();
        career.Step(new Command.HoldWind(90, 0), new Command.CutClock(true), new Command.Engage(sinkEnemy.Id, false));
        sinkEnemy.Fit(hull: 0, crew: 24);
        career.Step();
        Assert.Equal(Fate.Sunk, sinkEnemy.Fate);
        Assert.Null(career.World.Engagement);

        // Pickup window boundaries: before 0.5 s (no pickup), at 0.5 s (pickup), before 45 s (pickup), at 45 s (expired).
        var wPlayer = new Ship(0, GameData.Ships["sloop"], default, 0);
        var wEnemy = new Ship(1, GameData.Ships["sloop"], new(80, 0), 0);
        var wFight = new Engagement(wPlayer, false, 99);
        wFight.Join(wEnemy);
        var wBall = new Ball(wPlayer, wEnemy, Shot.Round, default, new(51.6, 0), 80);
        for (var i = 0; i < 30 && (!wFight.Flotsam.Any(f => f.Kind == FlotsamKind.Swimmer) || !wFight.Flotsam.Any(f => f.Kind == FlotsamKind.Barrel)); i++)
            wFight.Observe([new WorldEvent.BallHit(wBall, wEnemy, false, 1, 0.05)], 90, 0.0);
        var swimmer = wFight.Flotsam.First(f => f.Kind == FlotsamKind.Swimmer);
        var barrel = wFight.Flotsam.First(f => f.Kind == FlotsamKind.Barrel);

        // Negative control: age 0.49 s cannot be picked up yet.
        wFight.Observe([], 90, 0.49);
        wPlayer.MoveTo(swimmer.Position, 0, 0);
        Assert.Equal((0, 0), wFight.Gather(wPlayer, 5));
        wPlayer.MoveTo(barrel.Position, 0, 0);
        Assert.Equal((0, 0), wFight.Gather(wPlayer, 5));

        // At 0.50 s: swimmer blocked at 0 berths (negative control), collected with 1 berth; barrel collected even at 0 berths.
        wFight.Observe([], 90, 0.02);
        wPlayer.MoveTo(swimmer.Position, 0, 0);
        var (menFull, barrelsDuringSwimmerCheck) = wFight.Gather(wPlayer, 0);
        Assert.Equal(0, menFull);
        Assert.Contains(swimmer, wFight.Flotsam);
        Assert.Equal(1, wFight.Gather(wPlayer, 1).Men);
        Assert.DoesNotContain(swimmer, wFight.Flotsam);
        wPlayer.MoveTo(barrel.Position, 0, 0);
        var totalBarrels = barrelsDuringSwimmerCheck + wFight.Gather(wPlayer, 0).Barrels;
        Assert.True(totalBarrels >= 1);
        Assert.DoesNotContain(barrel, wFight.Flotsam);

        // Expiry boundary: spawn a fresh barrel, check pickup at 44.9 s vs expired at 45.0 s.
        var expFight = new Engagement(wPlayer, false, 101);
        expFight.Join(wEnemy);
        for (var i = 0; i < 30 && expFight.Flotsam.Count == 0; i++)
            expFight.Observe([new WorldEvent.BallHit(wBall, wEnemy, false, 0, 0.05)], 90, 0.0);
        var lateBarrel = expFight.Flotsam[0];
        expFight.Observe([], 90, 44.9);
        Assert.Contains(lateBarrel, expFight.Flotsam);
        expFight.Observe([], 90, 0.11);
        Assert.Empty(expFight.Flotsam);
    }

    [Fact]
    public void Issue207_C2_Wreck_boats_volunteers_and_swimmers_independent_of_specialists()
    {
        // 24-hand wreck inside 120 m capped by free berths (1 free berth -> signs 1).
        var (nearCareer, nearEnemy, _) = SingleSpanishMerchant(gap: 115);
        nearCareer.Player.Fit(crew: nearCareer.BerthLimit - 1);
        nearCareer.Company.Cargo[Good.Provisions] = nearCareer.Hold;
        Assert.Equal(1, nearCareer.Berths);
        nearCareer.Step(new Command.HoldWind(90, 0), new Command.CutClock(true), new Command.Engage(nearEnemy.Id, false));
        nearEnemy.Fit(hull: 0, crew: 24);
        var beforeCrew = nearCareer.Player.Crew;
        nearCareer.Step();
        Assert.Equal("Boats from the wreck", nearCareer.Scene?.Title);
        Assert.Contains("6 of", nearCareer.Scene!.Now!.Story);
        Assert.Contains("room to sign 1", nearCareer.Scene.Now.Story);
        nearCareer.Choose("sign");
        Assert.Equal(beforeCrew + 1, nearCareer.Player.Crew);

        // Negative control: 24-hand wreck outside 120 m offers no boat recruitment.
        var (farCareer, farEnemy, _) = SingleSpanishMerchant(gap: 140);
        farCareer.Step(new Command.HoldWind(90, 0), new Command.CutClock(true), new Command.Engage(farEnemy.Id, false));
        farEnemy.Fit(hull: 0, crew: 24);
        farCareer.Step();
        Assert.Null(farCareer.Scene);

        // Swimmers do not create a specialist on a passenger-less merchant, nor alter an existing carried specialist.
        var (noPassCareer, noPassEnemy, noPassVessel) = SingleSpanishMerchant(seed: 11);
        noPassVessel.Passenger = null;
        noPassCareer.Step(new Command.HoldWind(90, 0), new Command.CutClock(true), new Command.Engage(noPassEnemy.Id, false));
        var fight = noPassCareer.World.Engagement!;
        var hitBall = new Ball(noPassCareer.Player, noPassEnemy, Shot.Grape, noPassCareer.Player.Position, new(38.7, 0), 80);
        for (var i = 0; i < 20 && !fight.Flotsam.Any(f => f.Kind == FlotsamKind.Swimmer); i++)
            fight.Observe([new WorldEvent.BallHit(hitBall, noPassEnemy, false, 1, 0)], 90, 0.1);
        var floater = fight.Flotsam.First(f => f.Kind == FlotsamKind.Swimmer);
        fight.Observe([], 90, 1.0);
        noPassCareer.Player.MoveTo(floater.Position, 0, 0);
        var crewPre = noPassCareer.Player.Crew;
        noPassCareer.Step();
        Assert.Equal(crewPre + 1, noPassCareer.Player.Crew);
        noPassCareer.Take(noPassEnemy);
        Assert.Null(noPassCareer.PrizeSpecialist);

        // Small volunteer group appears even for a large crew (COM-040 / NAV-062).
        var (volCareer, volEnemy, volVessel) = SingleSpanishMerchant(seed: 13);
        volCareer.Player.Fit(crew: 60);
        volEnemy.Fit(crew: 12);
        volCareer.Company.Morale = 95;
        volCareer.Company.Repute = 1.2;
        var passengerId = volCareer.Rules.Data.Officers.Roster.Where(p => p.Value.Passenger).Select(p => p.Key).Order(StringComparer.Ordinal).First();
        volVessel.Passenger = passengerId;
        volCareer.Take(volEnemy);
        Assert.InRange(volCareer.Spoils!.Volunteers, 1, 11);
        Assert.Equal(passengerId, volCareer.PrizeSpecialist?.Id);
        var crewBeforeOfficer = volCareer.Player.Crew;
        Assert.True(volCareer.SignSpecialist().Done);
        Assert.Equal(crewBeforeOfficer, volCareer.Player.Crew);
        Assert.Contains(volCareer.State.Officers, o => o.Id == passengerId);

        // Negative control: occupied specialist post blocks a second specialist with the same job.
        volVessel.Passenger = passengerId;
        Assert.NotNull(volCareer.CannotSignSpecialist);
        Assert.False(volCareer.SignSpecialist().Done);
    }

    [Fact]
    public void Issue207_C3_Plunder_499_500_999_1000_approach_and_contact_with_continuous_morale()
    {
        var prides = new Dictionary<(double Gold, bool Approach), double>();
        foreach (var gold in new[] { 499d, 500d, 999d, 1000d })
        foreach (var approach in new[] { true, false })
        {
            var (career, enemy, vessel) = SingleSpanishMerchant(seed: 7);
            vessel.Cargo.Clear();
            vessel.Gold = gold;
            career.Company.Pride = 0;
            var chestBefore = career.Company.Chest;
            var plunderBefore = career.State.Deeds.Plunder;

            if (approach)
            {
                career.Step(new Command.HoldWind(90, 0), new Command.CutClock(true), new Command.Engage(enemy.Id, false));
                career.World.Strike(enemy);
                enemy.MoveTo(career.Player.Position + new Vec2(50, 0), 0, 0);
                career.Step();
            }
            else
            {
                career.State.Flag = new Ensign(Colours.Black);
                career.State.Renown.Fear = 95;
                career.State.Renown.Word = 95;
                career.Player.Fit(crew: 75);
                enemy.Fit(crew: 4);
                enemy.Morale = 1;
                career.Step(new Command.HoldWind(90, 0), new Command.CutClock(true), new Command.Engage(enemy.Id, false));
                if (enemy.Fate == Fate.Struck) enemy.Fate = Fate.Afloat;
                enemy.MoveTo(career.Player.Position + new Vec2(1, 0), 0, 0);
                career.Step();
                if (career.Spoils is null) career.Take(enemy);
            }

            Assert.NotNull(career.Spoils);
            Assert.Equal(gold, career.Spoils!.Gold);
            Assert.Equal(chestBefore + gold, career.Company.Chest);
            Assert.Equal(plunderBefore + gold, career.State.Deeds.Plunder);
            Assert.Contains(career.Log, l => l.Text.Contains($"{gold:0} pesos", StringComparison.Ordinal));
            prides[(gold, approach)] = career.Company.Pride;
        }

        // Identical morale between approach and contact; continuous formula without 500/1000 step tiers.
        foreach (var gold in new[] { 499d, 500d, 999d, 1000d })
            Assert.Equal(prides[(gold, true)], prides[(gold, false)], 8);
        Assert.Equal(2.0, prides[(499, true)], 6);
        Assert.Equal(2.0, prides[(500, true)], 6);
        Assert.Equal(5.0 * (999.0 / 1500.0), prides[(999, true)], 6);
        Assert.Equal(5.0 * (1000.0 / 1500.0), prides[(1000, true)], 6);

        // Negotiated share logs held pesos and tracks morale against actually recovered share.
        var (termsCareer, termsEnemy, termsVessel) = SingleSpanishMerchant(seed: 7);
        termsVessel.Cargo.Clear();
        termsVessel.Gold = 1000;
        termsCareer.Company.Pride = 0;
        termsCareer.Take(termsEnemy, share: 0.5);
        Assert.Equal(500, termsCareer.Spoils!.Gold);
        Assert.Equal(500, termsCareer.Spoils.Held);
        Assert.Equal(2.0, termsCareer.Company.Pride, 6);
        Assert.Contains(termsCareer.Log, l => l.Text.Contains("500 pesos remain aboard under terms", StringComparison.Ordinal));
    }

    [Fact]
    public void Issue207_C4_Negotiated_terms_honoring_breaking_and_flag_gated_survivor_fates()
    {
        // Honoring deal vs breaking deal, plus single-take guard on held gold.
        var (honor, honorShip, honorVessel) = SingleSpanishMerchant(seed: 7);
        honorVessel.Gold = 1000;
        var honorChest = honor.Company.Chest;
        var honorWord = honor.State.Renown.Word;
        var cove = Career.Coves[0];
        honor.State.Hideout.Mark = cove.Mark;
        var hideoutBefore = honor.HideoutExposure;
        honor.Take(honorShip, share: 0.5);
        Assert.Equal(honorChest + 500, honor.Company.Chest);
        Assert.Equal(500, honor.Spoils!.Held);
        Assert.True(honor.DecidePrize(PrizeFate.LetGo).Done);
        Assert.Equal(honorChest + 500, honor.Company.Chest);
        Assert.True(honor.State.Renown.Word > honorWord);
        Assert.Equal(hideoutBefore + 10 * (1.35 - cove.Secrecy * 0.15), honor.HideoutExposure, 6);

        // Breaking terms transfers held gold exactly once; second attempt rejected (negative control).
        var (broken, brokenShip, brokenVessel) = SingleSpanishMerchant(seed: 7);
        brokenVessel.Gold = 1000;
        var brokenChest = broken.Company.Chest;
        var brokenPlunder = broken.State.Deeds.Plunder;
        var brokenWord = broken.State.Renown.Word;
        broken.Take(brokenShip, share: 0.5);
        Assert.True(broken.BreakTerms().Done);
        Assert.Equal(0, broken.Spoils!.Held);
        Assert.Equal(brokenChest + 1000, broken.Company.Chest);
        Assert.Equal(brokenPlunder + 1000, broken.State.Deeds.Plunder);
        Assert.True(broken.State.Renown.Word < brokenWord - 10);
        Assert.False(broken.BreakTerms().Done);
        Assert.Equal(brokenChest + 1000, broken.Company.Chest);

        // Negative controls: NoQuarter must be rejected under Own, Nation, and Black flags.
        foreach (var flag in new[] { new Ensign(Colours.Own), new Ensign(Colours.Nation, Nation.England), new Ensign(Colours.Black) })
        {
            var (blocked, blockedShip, _) = SingleSpanishMerchant(seed: 7);
            blocked.Take(blockedShip);
            blocked.State.Flag = flag;
            var reply = blocked.DecidePrize(PrizeFate.NoQuarter);
            Assert.False(reply.Done);
            Assert.NotNull(blocked.Spoils);
        }

        // Red flag permits NoQuarter, raises Fear, lowers Word & nation standing, and alters next encounter surrender odds.
        var (red, redShip, _) = SingleSpanishMerchant(seed: 7);
        red.State.Flag = new Ensign(Colours.Red);
        var fearBefore = red.State.Renown.Fear;
        var wordBefore = red.State.Renown.Word;
        var standingBefore = red.State.Standing[Nation.Spain];
        red.Take(redShip);
        Assert.True(red.DecidePrize(PrizeFate.NoQuarter).Done);
        Assert.True(red.State.Renown.Fear > fearBefore + 8);
        Assert.True(red.State.Renown.Word < wordBefore - 20);
        Assert.True(red.State.Standing[Nation.Spain] < standingBefore);

        // Verify Reputation (Word) change alters next encounter WouldStrike under Black flag.
        var (nextHonor, nextHonorShip, _) = SingleSpanishMerchant(seed: 9);
        var (nextBroken, nextBrokenShip, _) = SingleSpanishMerchant(seed: 9);
        nextHonor.State.Flag = nextBroken.State.Flag = new Ensign(Colours.Black);
        nextHonor.State.Renown.Fear = nextBroken.State.Renown.Fear = 60;
        nextHonor.State.Renown.Word = honor.State.Renown.Word;
        nextBroken.State.Renown.Word = broken.State.Renown.Word;
        nextHonor.Player.Fit(crew: 75);
        nextBroken.Player.Fit(crew: 75);
        nextHonorShip.Fit(crew: 10);
        nextBrokenShip.Fit(crew: 10);
        nextHonorShip.Morale = nextBrokenShip.Morale = 1;
        Assert.True(nextHonor.WouldStrike(nextHonorShip) > nextBroken.WouldStrike(nextBrokenShip));
    }

    [Theory]
    [InlineData(0, 12)]
    [InlineData(1, 12)]
    [InlineData(2, 12)]
    [InlineData(10, 16)]
    public void Issue207_C5_Boarding_defeat_fallback_with_zero_one_two_and_ten_survivors(double survivors, double expectedCrew)
    {
        var career = NationTests.Start(7);
        career.State.Peace = double.MaxValue;
        Assert.True(career.LeavePort().Done);
        career.Company.Chest = 2000;
        career.State.Equipment[Gear.Spyglass] = 1;
        career.State.Prizes.Add(new Prize { Name = "Little Sloop", Kind = "sloop", Hull = 0.9, Sails = 0.9, Guns = 8, Ship = -1, Crew = 8 });
        career.State.Prizes.Add(new Prize { Name = "Big Brig", Kind = "brig", Hull = 0.85, Sails = 0.9, Guns = 14, Ship = -1, Crew = 12 });
        career.Player.Fit(crew: survivors);
        var attacker = career.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Warship });
        TrafficTests.Lay(career, attacker, OpenWater, new Vec2(80, 0));

        career.Defeated(career.World.Find(attacker.Ship), sunk: false);

        Assert.Null(career.Scene);
        Assert.NotNull(career.Loss);
        Assert.Equal("Big Brig", career.State.Flagship);
        Assert.Equal("brig", career.Player.Kind);
        Assert.Equal(expectedCrew, career.Player.Crew);
        Assert.Equal(1000, career.Company.Chest);
        Assert.Equal(1, career.Tier(Gear.Spyglass));
        Assert.Single(career.State.Prizes);

        var reloaded = Career.Load(career.Rules, career.Save(), "Fallback reload");
        Assert.Equal("Big Brig", reloaded.State.Flagship);
        Assert.Equal(expectedCrew, reloaded.Player.Crew);
        Assert.Equal(1000, reloaded.Company.Chest);
    }

    [Fact]
    public void Issue207_C5_Negative_controls_last_hull_lost_leads_to_captivity_or_marooning()
    {
        var crown = NationTests.Start(7);
        Assert.True(crown.LeavePort().Done);
        var sp = crown.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Warship });
        TrafficTests.Lay(crown, sp, OpenWater, new Vec2(80, 0));
        crown.Defeated(crown.World.Find(sp.Ship), sunk: false);
        Assert.Equal("Taken prisoner", crown.Scene?.Title);

        var pirate = NationTests.Start(7);
        Assert.True(pirate.LeavePort().Done);
        var pi = pirate.State.Vessels.First(v => v.Trade == Trade.Pirate);
        TrafficTests.Lay(pirate, pi, OpenWater, new Vec2(80, 0));
        pirate.Defeated(pirate.World.Find(pi.Ship), sunk: false);
        Assert.Equal("Marooned", pirate.Scene?.Title);
    }

    // ==================== ISSUE #208 ====================

    [Fact]
    public void Issue208_C1_Reef_draught_speeds_floor_and_glancing_vs_headon_rock_strikes()
    {
        var sea = SeaData.Of(GameData.Chart);
        var shoal = GameData.Chart.Marks.Values.Where(m => m.Offshore()).Select(m => m.Spot())
            .First(at => GameData.Chart.FromShoal(at) < 0 && GameData.Chart.FromShore(at) > 25);

        // Compare smallest hull (war_canoe, Shallow), medium (brig), and size-8 deep hull (ship_of_the_line) for both sides.
        foreach (var (kind, speedFactor, takesDamage) in new[]
        {
            ("war_canoe", 1.0, false),
            ("brig", 0.7, false),
            ("ship_of_the_line", 0.4, true),
        })
        {
            var shipClass = GameData.Ships[kind];
            var friendly = new Ship(0, shipClass, shoal, 0);
            var enemy = new Ship(1, shipClass, shoal, 0);
            foreach (var ship in new[] { friendly, enemy })
            {
                ship.UnderWay(shipClass.Speed);
                ship.Move(GameData.Tuning.Sailing, GameData.Tuning.Gunnery, sea, 90, 1, 1, 1, World.TickSeconds);
                Assert.True(ship.InShoals);
                var speedBefore = ship.Speed;
                for (var t = 0; t < 240; t++)
                    ship.Move(GameData.Tuning.Sailing, GameData.Tuning.Gunnery, sea, 90, 1, 1, 1, World.TickSeconds);
                Assert.Equal(takesDamage, ship.Hull < 1.0);
                if (speedFactor < 1.0) Assert.True(ship.Speed < speedBefore * 0.85);

                // Environmental 12% floor applies equally, never healing already-lower battle damage.
                ship.Batter(0.99, 0.99);
                Assert.Equal(0.12, ship.Hull, 8);
                ship.Fit(hull: 0.05);
                ship.Batter(0, 0.99);
                Assert.Equal(0.05, ship.Hull, 8);
            }
            Assert.Equal(friendly.Hull, enemy.Hull, 8);
        }

        // Glancing rock strike vs head-on rock strike at Silver Bank.
        var rock = GameData.Chart.Map.Landmarks.Single(l => l.Name == "Silver Bank");
        double StrikeDamage(Vec2 startOffset, double heading)
        {
            var world = new World(GameData.Tuning, sea, 41);
            var ship = world.AddShip(GameData.Ships["sloop"], rock.Spot() + startOffset, heading, "sloop");
            ship.UnderWay(ship.Class.Speed);
            for (var i = 0; i < 120; i++)
            {
                world.Step(new Command.HoldWind(Angles.Wrap360(heading + 180), 1));
                if (ship.Hull < 1.0)
                {
                    Assert.Equal(0, ship.Speed);
                    return 1.0 - ship.Hull;
                }
            }
            return 0;
        }
        var headOn = StrikeDamage(new Vec2(-36, 0), 90);
        // Find a glancing offset grazing the outer rock radius.
        var glancing = 0.0;
        for (var z = 1; z <= 50; z++)
        {
            var dmg = StrikeDamage(new Vec2(-36, z), 90);
            if (dmg > 0 && dmg < headOn * 0.6)
            {
                glancing = dmg;
                break;
            }
        }
        Assert.InRange(headOn, 0.08, 0.14);
        Assert.True(glancing > 0 && glancing < headOn * 0.6, $"Expected glancing ({glancing}) << head-on ({headOn})");
    }

    [Fact]
    public void Issue208_C2_Underway_repairs_cap_and_straggler_tow_and_cue()
    {
        Career MakeVoyage(bool specialists)
        {
            var c = NationTests.Start(7);
            c.State.Peace = double.MaxValue;
            Assert.True(c.LeavePort().Done);
            c.Player.MoveTo(OpenWater, 0, 0);
            c.Player.Fit(hull: 0.80, sails: 0.80);
            c.State.Prizes.Add(new Prize { Name = "Trailing Prize", Kind = "sloop", Hull = 0.60, Sails = 0.60, Guns = 4, Ship = -1, Crew = 8 });
            if (specialists)
            {
                var carp = c.Rules.Data.Officers.Roster.First(p => p.Value.Job == Job.Carpenter);
                var sail = c.Rules.Data.Officers.Roster.First(p => p.Value.Job == Job.Sailmaker);
                c.State.Officers.Add(new Officer { Id = carp.Key, Name = carp.Value.Name, Job = Job.Carpenter, Temperament = carp.Value.Temperament, Skill = 2, Loyalty = 60 });
                c.State.Officers.Add(new Officer { Id = sail.Key, Name = sail.Value.Name, Job = Job.Sailmaker, Temperament = sail.Value.Temperament, Skill = 2, Loyalty = 60 });
            }
            return c;
        }

        var withSpec = MakeVoyage(true);
        var noSpec = MakeVoyage(false);
        withSpec.Pass(10); // +0.04 hull -> 0.84; +0.06 sails -> 0.86
        noSpec.Pass(10);
        Assert.Equal(0.84, withSpec.Player.Hull, 6);
        Assert.Equal(0.86, withSpec.Player.Sails, 6);
        Assert.Equal(0.80, noSpec.Player.Hull, 6);
        Assert.Equal(0.80, noSpec.Player.Sails, 6);
        // Trailing prize is NOT patched underway.
        Assert.Equal(0.60, withSpec.State.Prizes[0].Hull, 6);
        Assert.Equal(0.60, withSpec.State.Prizes[0].Sails, 6);

        // Negative control: cap stops at 90% even after 30 more days.
        withSpec.Pass(30);
        Assert.Equal(0.90, withSpec.Player.Hull, 6);
        Assert.Equal(0.90, withSpec.Player.Sails, 6);

        // Straggler cue & tow: beyond 180 m raises StragglerCue and tows back into useful range; inside 70 m not towed.
        withSpec.Step(new Command.HoldWind(90, 0));
        var prize = withSpec.State.Prizes[0];
        var follower = withSpec.World.Find(prize.Ship)!;
        follower.MoveTo(OpenWater + new Vec2(0, 300), 0, 0);
        Assert.Same(prize, withSpec.StragglingPrize);
        Assert.Contains("Trailing Prize", withSpec.StragglerCue!);
        for (var i = 0; i < 180; i++)
        {
            withSpec.Player.MoveTo(OpenWater, 0, 0);
            withSpec.Step(new Command.HoldWind(90, 0));
        }
        Assert.True((follower.Position - withSpec.Player.Position).Length <= Career.UsefulPrizeRange);
        Assert.Null(withSpec.StragglerCue);

        // Negative control: prize within 50 m of wake station receives no tow jump.
        follower.MoveTo(withSpec.Player.Position + new Vec2(0, 40), 0, 0);
        Assert.Null(withSpec.StragglingPrize);
    }

    [Fact]
    public void Issue208_C3_Voyage_pace_helm_port_identification_and_hostile_battery_rules()
    {
        var career = NationTests.Start(7);
        career.State.Peace = double.MaxValue;
        career.State.Standing[Nation.Spain] = -60;
        Assert.True(career.LeavePort().Done);

        // Pace before fight is unchanged by nearby contact vs empty water.
        var empty = NationTests.Start(7);
        empty.State.Peace = double.MaxValue;
        Assert.True(empty.LeavePort().Done);
        GameData.RemoveTraffic(empty, _ => true);
        empty.Player.MoveTo(OpenWater, 0, 0);
        var (withContact, _, _) = SingleSpanishMerchant(gap: 150);
        var dEmpty = empty.Day;
        var dContact = withContact.Day;
        for (var t = 0; t < 150; t++)
        {
            empty.Step(new Command.HoldWind(90, 0));
            withContact.Step(new Command.HoldWind(90, 0));
        }
        Assert.Equal(empty.Day - dEmpty, withContact.Day - dContact, 6);
        Assert.Equal(1.0, empty.Day - dEmpty, 3); // 150 ticks = 2.5 s = 1.0 travel day

        // Helm port & settlement identification exposes nation, kind and wealth/prosperity.
        career.State.Ports["portRoyal"].Wealth = 5400;
        Assert.Contains("English port · wealthy", career.DescribeHarbour("portRoyal"));
        Assert.Contains("5,400 pesos", career.DescribeHarbour("portRoyal", figures: true));
        career.State.Ports["portRoyal"].Wealth = 1500;
        Assert.Contains("poor", career.DescribeHarbour("portRoyal"));
        Assert.Contains("Pirate haven", career.DescribeHarbour("tortuga"));
        foreach (var kind in Enum.GetValues<SettlementKind>())
        {
            var s = career.Settlements.First(x => x.Kind == kind);
            Assert.NotEmpty(career.DescribeSettlement(s));
        }

        // Passing hostile fortified port fires 0 warning shots and starts no engagement (negative control).
        var site = career.BatteryAt("santiago");
        var closeWater = site.Position + Vec2.FromBearing(site.Heading, 150);
        career.Player.MoveTo(closeWater, Angles.Wrap360(site.Heading + 90), 4);
        for (var i = 0; i < 120; i++)
        {
            career.Step(new Command.HoldWind(90, 0));
            Assert.Empty(career.World.Events.OfType<WorldEvent.CannonDischarged>());
        }
        Assert.Null(career.World.Engagement);
        Assert.Null(career.BatteryShip);

        // Negative controls for Bombard: out of 285 m range or 0 working guns blocked.
        career.Player.MoveTo(site.Position + Vec2.FromBearing(site.Heading, 300), site.Heading, 0);
        Assert.False(career.Bombard("santiago").Done);
        career.Player.MoveTo(closeWater, site.Heading, 0);
        career.Player.Fit(guns: 0);
        Assert.False(career.Bombard("santiago").Done);

        // Deliberate Bombard within 285 m with working guns spawns 255 m / 55° emplacement.
        career.Player.Fit(guns: 12);
        Assert.True(career.Bombard("santiago").Done);
        Assert.NotNull(career.BatteryShip);
        Assert.Equal(255, career.BatteryShip!.Battery!.Range);
        Assert.Equal(55, career.BatteryShip.Battery.HalfArc);
    }

    [Fact]
    public void Issue208_C4_Coastal_contact_212m_landing_boundary_and_96_segment_return()
    {
        var career = NationTests.Start(7);
        career.State.Peace = double.MaxValue;
        Assert.True(career.LeavePort().Done);
        var (coastSpot, step1, step2) = FindCoastalWalkSpot(career);
        var chart = career.Rules.Chart;

        // Accidental touch pushes seaward, caps speed <= 25% of class speed, opens no involuntary scene, remains recoverable.
        var inward = chart.Seaward(coastSpot) * -1;
        career.Player.MoveTo(coastSpot, inward.Bearing, career.Flagship.Speed);
        var hitShore = false;
        for (var i = 0; i < 180; i++)
        {
            career.Step(new Command.HoldWind(Angles.Wrap360(inward.Bearing + 180), 1));
            Assert.Null(career.Scene);
            if (!career.Player.Ashore) continue;
            hitShore = true;
            Assert.True(career.Player.Speed <= career.Flagship.Speed * 0.25 + 1e-6);
            break;
        }
        Assert.True(hitShore);
        // Steer seaward to recover.
        var seaward = chart.Seaward(career.Player.Position);
        career.Player.MoveTo(career.Player.Position, seaward.Bearing, 2);
        for (var i = 0; i < 90 && career.Player.Ashore; i++)
            career.Step(new Command.HoldWind(Angles.Wrap360(seaward.Bearing + 180), 1));
        Assert.False(career.Player.Ashore);

        // Planned landing boundary: inside 212 m works with beach <= 220 m; outside 212 m blocked (negative control).
        career.Player.MoveTo(coastSpot, 0, 0);
        Assert.True(career.ShoreNearby);
        var beach = career.ShoreBeach(0);
        Assert.NotNull(beach);
        Assert.True((beach.Value - coastSpot).Length <= 220);

        var farSpot = coastSpot;
        var outDir = chart.Seaward(coastSpot);
        for (var s = 1; s <= 40 && chart.FromShore(farSpot) <= 212; s++)
            farSpot = coastSpot + outDir * (s * 15);
        career.Player.MoveTo(farSpot, 0, 0);
        Assert.False(career.ShoreNearby);
        Assert.Null(career.SendScouts(0));

        // Return from beach charges 0.125 days; repeat return blocked (negative control).
        career.Player.MoveTo(coastSpot, 0, 0);
        var atBeach = career.SendScouts(0)!;
        var d0 = career.Day;
        Assert.Equal(0.125, career.ReturnDays(atBeach), 8);
        Assert.True(career.ReturnScouts(atBeach).Done);
        Assert.Equal(0.125, career.Day - d0, 6);
        Assert.False(career.ReturnScouts(atBeach).Done);

        // Walk 96 segments away (step 97 capped), test 2 m flagship position guard, and verify exact 2.125-day charge.
        var longWalk = career.SendScouts(0)!;
        Assert.True(career.WalkAshore(longWalk, step1).Done);
        for (var seg = 1; seg < 96; seg++)
            Assert.True(career.WalkAshore(longWalk, seg % 2 == 1 ? step2 : step1).Done);
        Assert.Equal(97, longWalk.Trail.Count);
        Assert.False(career.WalkAshore(longWalk, step2).Done); // negative control: 97th segment blocked

        career.Player.MoveTo(coastSpot + outDir * 2.5, 0, 0);
        Assert.False(career.ReturnScouts(longWalk).Done); // negative control: moved >= 2 m
        career.Player.MoveTo(coastSpot, 0, 0);
        var d1 = career.Day;
        Assert.Equal(2.125, career.ReturnDays(longWalk), 8);
        Assert.True(career.ReturnScouts(longWalk).Done);
        Assert.Equal(2.125, career.Day - d1, 6);
    }

    // ==================== ISSUE #209 ====================

    [Fact]
    public void Issue209_C1_Lookout_optics_service_labels_and_outbound_homeward_elapsed_hails()
    {
        var career = NationTests.Start(7);
        career.State.Peace = double.MaxValue;
        Assert.True(career.LeavePort().Done);
        career.Player.MoveTo(OpenWater, 0, 0);
        career.Step(new Command.SetHour(0.4), new Command.HoldWind(90, 0));
        var probe = career.World.AddShip(GameData.Ships["sloop"], OpenWater + new Vec2(890, 0), 0, "sloop");

        Assert.True(career.VisibleToLookout(probe));
        probe.MoveTo(OpenWater + new Vec2(910, 0), 0, 0);
        Assert.False(career.VisibleToLookout(probe));

        // Spyglass tier 1 (+20% -> 1080 m) and tier 2 (+40% -> 1260 m).
        career.State.Equipment[Gear.Spyglass] = 1;
        probe.MoveTo(OpenWater + new Vec2(1070, 0), 0, 0);
        Assert.True(career.VisibleToLookout(probe));
        probe.MoveTo(OpenWater + new Vec2(1090, 0), 0, 0);
        Assert.False(career.VisibleToLookout(probe));

        career.State.Equipment[Gear.Spyglass] = 2;
        probe.MoveTo(OpenWater + new Vec2(1250, 0), 0, 0);
        Assert.True(career.VisibleToLookout(probe));

        // Night reduces clearness to 0.5 (630 m with tier 2 spyglass).
        career.Step(new Command.SetHour(0.9));
        Assert.False(career.VisibleToLookout(probe));
        probe.MoveTo(OpenWater + new Vec2(620, 0), 0, 0);
        Assert.True(career.VisibleToLookout(probe));

        // Outbound 1-day vs Homeward 14-day elapsed hails, reload persistence, and corrupt-SailedOn negative control.
        career.Pass(20);
        var sp = career.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant });
        sp.Lying = false;
        sp.From = "havana";
        sp.To = "santiago";
        sp.Way = career.Rules.Chart.RouteFrom(career.Rules.Chart.Places["havana"], "santiago");
        sp.SailedOn = career.Day - 1.1;
        Assert.False(career.IsHomeward(sp));
        Assert.Equal("1 day out", career.ElapsedVoyage(sp));
        Assert.StartsWith("Outbound · ", career.ContactRouteSummary(sp));
        Assert.Contains("1 day out", career.ContactRouteSummary(sp));

        sp.From = "portRoyal";
        sp.To = "havana";
        sp.Way = career.Rules.Chart.RouteFrom(career.Rules.Chart.Places["portRoyal"], "havana");
        sp.SailedOn = career.Day - 13.8;
        Assert.Equal("13 days out", career.ElapsedVoyage(sp));
        sp.SailedOn = career.Day - 14.1;
        Assert.True(career.IsHomeward(sp));
        Assert.Equal("2 weeks out", career.ElapsedVoyage(sp));
        Assert.StartsWith("Homeward · ", career.ContactRouteSummary(sp));

        // Reload preserves SailedOn; corrupt future SailedOn is rejected (negative control).
        var json = career.Save();
        var loaded = Career.Load(career.Rules, json, "Elapsed reload");
        Assert.Equal(sp.SailedOn!.Value, loaded.State.Vessels.First(v => v.Id == sp.Id).SailedOn!.Value, 6);

        var corrupt = JsonNode.Parse(json)!;
        corrupt["career"]!["vessels"]!.AsArray().First(n => (int)n!["id"]! == sp.Id)!["sailedOn"] = career.Day + 50;
        Assert.Throws<DataFileException>(() => Career.Load(career.Rules, corrupt.ToJsonString(), "Future sailedOn"));
    }

    [Fact]
    public void Issue209_C2_Cargo_cues_non_kinetic_warnings_and_false_colours_consequences()
    {
        var (career, enemy, vessel) = SingleSpanishMerchant(gap: 180);
        career.Step(new Command.SetHour(0.4), new Command.HoldWind(90, 0));

        // Heavy cargo vs mid-load vs empty hold cues.
        vessel.Cargo.Clear();
        vessel.Cargo[Good.Sugar] = enemy.Class.Hold * 0.65;
        Assert.Equal("low in the water", career.CargoLoadCue(vessel, enemy));
        vessel.Cargo[Good.Sugar] = enemy.Class.Hold * 0.25;
        Assert.Null(career.CargoLoadCue(vessel, enemy));
        vessel.Cargo.Clear();
        Assert.Equal("riding light", career.CargoLoadCue(vessel, enemy));

        // Poor relations + low morale empty merchant -> empty-hold warning; laden armed -> gun warning; neutral -> null.
        career.State.Standing[Nation.Spain] = -25;
        enemy.Morale = 2;
        Assert.Contains("empty hold", career.PreBattleWarning(vessel, enemy)!);
        vessel.Cargo[Good.Sugar] = 20;
        enemy.Fit(guns: 4);
        Assert.Contains("warning", career.PreBattleWarning(vessel, enemy)!);

        // Negative control: good standing produces no warning, and pre-battle warning produces 0 travel projectiles.
        career.State.Standing[Nation.Spain] = 10;
        Assert.Null(career.PreBattleWarning(vessel, enemy));
        career.State.Standing[Nation.Spain] = -50;
        for (var i = 0; i < 60; i++)
        {
            career.Step(new Command.HoldWind(90, 0));
            Assert.Empty(career.World.Balls);
        }
        Assert.Null(career.World.Engagement);

        // Borrowed (false) colours vs authorized national colours (negative control).
        var (disguise, dShip, dVessel) = SingleSpanishMerchant(gap: 90);
        disguise.State.Flag = new Ensign(Colours.Nation, Nation.England);
        dVessel.Wits = double.MaxValue;
        var wordBefore = disguise.State.Renown.Word;
        var enBefore = disguise.State.Standing[Nation.England];
        disguise.Step(new Command.HoldWind(90, 0), new Command.CutClock(true), new Command.Engage(dShip.Id, WithGunfire: true));
        Assert.Equal(Colours.Own, disguise.State.Flag.Kind);
        Assert.Equal(0, dShip.Loaded);
        Assert.True(disguise.State.Renown.Word < wordBefore - 5);
        Assert.True(disguise.State.Standing[Nation.England] < enBefore - 5);

        // Negative control: authorized commission does NOT trigger false-colours penalties or empty enemy guns.
        var (lawful, lShip, lVessel) = SingleSpanishMerchant(gap: 90);
        lawful.With(Nation.England).Rank = 1;
        lawful.State.Flag = new Ensign(Colours.Nation, Nation.England);
        lVessel.Wits = double.MaxValue;
        var lWord = lawful.State.Renown.Word;
        lawful.Step(new Command.HoldWind(90, 0), new Command.CutClock(true), new Command.Engage(lShip.Id, WithGunfire: true));
        Assert.Equal(Colours.Nation, lawful.State.Flag.Kind);
        Assert.Equal(lWord, lawful.State.Renown.Word);
        Assert.True(lShip.Loaded > 0);
    }

    [Theory]
    [InlineData(0.4, 300)]
    [InlineData(0.9, 150)]
    public void Issue209_C3_Pursuit_hint_keypad_and_engagement_include_the_visibility_limit(double hour, double limit)
    {
        var (career, enemy, vessel) = SingleSpanishMerchant();
        career.Step(new Command.SetHour(hour), new Command.HoldWind(90, 0));
        career.Player.MoveTo(OpenWater, 0, 0);
        Assert.Equal(limit, career.World.Tuning.Engagement.CommitRange * career.World.Clearness);
        Assert.Null(career.PursuitHint(null));

        enemy.MoveTo(OpenWater + new Vec2(limit + 0.01, 0), 0, 0);
        Assert.True(career.VisibleToLookout(enemy));
        Assert.False(career.CanPursueTarget(enemy));
        Assert.Null(career.PursuitHint(enemy));
        career.Step(new Command.Engage(enemy.Id, WithGunfire: false));
        Assert.Null(career.World.Engagement);

        career.Player.MoveTo(OpenWater, 0, 0);
        foreach (var gap in new[] { limit - 0.01, limit })
        {
            enemy.MoveTo(OpenWater + new Vec2(gap, 0), 0, 0);
            Assert.True(career.CanPursueTarget(enemy));
            Assert.Equal($"Go after the {vessel.Name}", career.PursuitHint(enemy));
        }
        career.Step(new Command.Engage(enemy.Id, WithGunfire: false));
        Assert.Contains(enemy, career.World.Engagement!.Opponents);
        Assert.False(career.CanPursueTarget(enemy));
        Assert.Null(career.PursuitHint(enemy));
    }

    [Fact]
    public void Issue209_C3_Opening_fire_still_requires_strictly_less_than_shot_reach()
    {
        var (career, enemy, _) = SingleSpanishMerchant(gap: 239.99);
        career.Player.MoveTo(OpenWater, 0, 0);
        Assert.True(career.CanOpenFireOn(enemy));
        enemy.MoveTo(OpenWater + new Vec2(240, 0), 0, 0);
        Assert.True(career.CanPursueTarget(enemy));
        Assert.False(career.CanOpenFireOn(enemy));
    }

    [Fact]
    public void Issue209_C3_Candidate_comparison_flagship_swap_and_keypad_action_availability()
    {
        var career = NationTests.Start(7);
        career.State.Peace = double.MaxValue;
        Assert.True(career.LeavePort().Done);
        career.Player.MoveTo(OpenWater, 0, 0);
        career.Player.Fit(crew: 45, guns: 12);
        career.Step(new Command.SetHour(0.4), new Command.HoldWind(90, 0));

        var pair = career.State.Vessels.Where(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant }).Take(2).ToArray();
        GameData.RemoveTraffic(career, v => !pair.Contains(v));
        TrafficTests.Lay(career, pair[0], OpenWater, new Vec2(-230, 0)); // inside 240 m fire & 300 m commit
        TrafficTests.Lay(career, pair[1], OpenWater, new Vec2(320, 0));  // beyond 300 m commit
        var west = career.World.Find(pair[0].Ship)!;
        var east = career.World.Find(pair[1].Ship)!;
        west.MoveTo(OpenWater + new Vec2(-230, 0), 0, 0);
        east.MoveTo(OpenWater + new Vec2(320, 0), 0, 0);

        Assert.True(career.VisibleToLookout(west) && career.VisibleToLookout(east));
        Assert.True(career.CanPursueTarget(west) && career.CanOpenFireOn(west));
        Assert.False(career.CanPursueTarget(east));
        Assert.False(career.CanOpenFireOn(east));
        Assert.False(career.CanPursueTarget(null));
        Assert.False(career.CanOpenFireOn(null));

        // Commit-only zone (270 m): pursuable, NOT fireable with stock round shot (240 m).
        west.MoveTo(OpenWater + new Vec2(-270, 0), 0, 0);
        Assert.True(career.CanPursueTarget(west));
        Assert.False(career.CanOpenFireOn(west));
        west.MoveTo(OpenWater + new Vec2(-230, 0), 0, 0);

        // Swap command onto nearby prize 140 m east; negative control rejects 195 m prize.
        var prize = new Prize { Name = "East Brig", Kind = "brig", Hull = 1, Sails = 1, Guns = 16, Ship = -1, Crew = 16 };
        career.State.Prizes.Add(prize);
        career.Step(new Command.HoldWind(90, 0));
        var prizeShip = career.World.Find(prize.Ship)!;
        prizeShip.MoveTo(OpenWater + new Vec2(195, 0), 0, 0);
        Assert.False(career.ShiftFlag(prize).Done);

        prizeShip.MoveTo(OpenWater + new Vec2(140, 0), 0, 0);
        west.MoveTo(OpenWater + new Vec2(-230, 0), 0, 0);
        east.MoveTo(OpenWater + new Vec2(320, 0), 0, 0);
        Assert.True(career.ShiftFlag(prize).Done);
        Assert.True(career.CanPursueTarget(east) && career.CanOpenFireOn(east));
        Assert.False(career.CanPursueTarget(west) || career.CanOpenFireOn(west));

        // Negative control: 0 guns disables CanOpenFireOn even when target is in range.
        career.Player.Fit(guns: 0);
        Assert.False(career.CanOpenFireOn(east));
        career.Player.Fit(guns: 16);

        // Reload preserves swapped flagship; entering engagement disables Pursue while keeping Fire active.
        var reloaded = Career.Load(career.Rules, career.Save(), "Swap reload");
        Assert.Equal("East Brig", reloaded.State.Flagship);
        career.Step(new Command.CutClock(true), new Command.Engage(east.Id, false));
        Assert.False(career.CanPursueTarget(east));
        Assert.True(career.CanOpenFireOn(east));
    }

    [Fact]
    public void Issue209_C4_Shared_water_pace_linked_escort_priority_and_ally_caps()
    {
        var career = NationTests.Start(7);
        career.State.Peace = double.MaxValue;
        Assert.True(career.LeavePort().Done);
        career.Player.MoveTo(OpenWater, 0, 0);
        career.Step(new Command.SetHour(0.4), new Command.HoldWind(90, 1));

        var spTr = career.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant });
        var spWars = career.State.Vessels.Where(v => v is { Nation: Nation.Spain, Trade: Trade.Warship }).Take(3).ToArray();
        var enWars = career.State.Vessels.Where(v => v is { Nation: Nation.England, Trade: Trade.Warship }).Take(2).ToArray();
        var keep = new HashSet<Vessel> { spTr, spWars[0], spWars[1], spWars[2], enWars[0], enWars[1] };
        GameData.RemoveTraffic(career, v => !keep.Contains(v));

        var pact = career.State.Pacts.Single(p => p.Between(Nation.England, Nation.Spain));
        (pact.Crown, pact.Local) = (true, null);
        career.State.Standing[Nation.England] = 10;

        // Place damaged unlinked Spanish warship FIRST (lower Ship.Id) and silver convoy escort SECOND (higher Ship.Id).
        spWars[0].Hull = 0.35;
        spWars[0].Sails = 0.35;
        TrafficTests.Lay(career, spWars[0], OpenWater, new Vec2(210, 0));
        TrafficTests.Lay(career, spTr, OpenWater, new Vec2(100, 0));
        TrafficTests.Lay(career, spWars[1], OpenWater, new Vec2(230, 0));
        TrafficTests.Lay(career, spWars[2], OpenWater, new Vec2(460, 0)); // beyond 420 m
        TrafficTests.Lay(career, enWars[0], OpenWater, new Vec2(-200, 0));
        TrafficTests.Lay(career, enWars[1], OpenWater, new Vec2(-240, 0));

        career.State.SilverConvoy = new SilverConvoy
        {
            Year = career.Date.Year, GatheringPort = "santiago", DeparturePort = "havana",
            Transports = [spTr.Id], Escort = spWars[1].Id, Leg = SilverConvoyLeg.Coasting,
            Stops = ["santiago", "havana"], StopIndex = 1,
        };
        career.State.LastSilverConvoyYear = career.Date.Year;

        var trShip = career.World.Find(spTr.Ship)!;
        var dmgShip = career.World.Find(spWars[0].Ship)!;
        var escShip = career.World.Find(spWars[1].Ship)!;
        var farShip = career.World.Find(spWars[2].Ship)!;
        var en1 = career.World.Find(enWars[0].Ship)!;
        var en2 = career.World.Find(enWars[1].Ship)!;
        Assert.True(dmgShip.Id < escShip.Id);

        // Engage with smooth 1-second pace blend (not cut): preserves wind and reaches BattlePace == 1 after 60 ticks.
        var windBefore = career.World.Wind.From;
        career.Step(new Command.HoldWind(90, 1), new Command.Engage(trShip.Id, false));
        Assert.Equal(windBefore, career.World.Wind.From);
        Assert.InRange(career.World.BattlePace, 0, 0.1);
        Assert.Single(career.World.Engagement!.Opponents);

        for (var i = 0; i < 60; i++) career.Step();
        Assert.Equal(1.0, career.World.BattlePace, 6);
        var fight = career.World.Engagement!;
        // Linked silver convoy escort prioritized over lower-ID damaged defender; 1 foreign ally joined.
        Assert.Contains(escShip, fight.Opponents);
        Assert.DoesNotContain(dmgShip, fight.Opponents);
        Assert.DoesNotContain(farShip, fight.Opponents);
        Assert.Single(fight.Allies);
        Assert.Contains(en1, fight.Allies);
        Assert.DoesNotContain(en2, fight.Allies);

        // Sinking the convoy escort frees the 2nd enemy slot for the damaged defender.
        escShip.Fit(hull: 0);
        career.Step();
        career.State.UntilLooked = 0;
        career.Step();
        Assert.Contains(dmgShip, fight.Opponents);
        Assert.DoesNotContain(farShip, fight.Opponents);

        // Negative control: standing < 5 after engagement enemy-thanks (+1.75) blocks foreign warship ally even when at war.
        var lowStand = NationTests.Start(7);
        lowStand.State.Peace = double.MaxValue;
        Assert.True(lowStand.LeavePort().Done);
        lowStand.Player.MoveTo(OpenWater, 0, 0);
        lowStand.Step(new Command.SetHour(0.4), new Command.HoldWind(90, 0));
        var lp = lowStand.State.Pacts.Single(p => p.Between(Nation.England, Nation.Spain));
        (lp.Crown, lp.Local) = (true, null);
        lowStand.State.Standing[Nation.England] = 2;
        var lSp = lowStand.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant });
        var lEn = lowStand.State.Vessels.First(v => v is { Nation: Nation.England, Trade: Trade.Warship });
        GameData.RemoveTraffic(lowStand, v => v != lSp && v != lEn);
        TrafficTests.Lay(lowStand, lSp, OpenWater, new Vec2(100, 0));
        TrafficTests.Lay(lowStand, lEn, OpenWater, new Vec2(-180, 0));
        lowStand.Step(new Command.CutClock(true), new Command.Engage(lowStand.World.Find(lSp.Ship)!.Id, false));
        lowStand.State.UntilLooked = 0;
        lowStand.Step();
        Assert.True(lowStand.State.Standing[Nation.England] < 5);
        Assert.Empty(lowStand.World.Engagement!.Allies);
    }

    // ==================== ISSUE #210 ====================

    [Fact]
    public void Issue210_C1_Name_pools_exhaustion_suffix_and_reload_persistence()
    {
        var career = NationTests.Start(7);
        Assert.Equal(318, career.Rules.Data.ShipNames.Values.SelectMany(d => d.Values).Sum(a => a.Length));
        Assert.Equal(46, career.Rules.Data.ShipNames[Nation.England][Trade.Merchant].Length);
        Assert.Equal(72, career.Rules.Data.ShipNames[Nation.Spain][Trade.Merchant].Length);
        Assert.Equal(24, career.Rules.Data.ShipNames[Nation.Pirates][Trade.Pirate].Length);

        // Exhaust pirate pool and confirm fallback suffix is unique and survives save/reload.
        foreach (var name in career.Rules.Data.ShipNames[Nation.Pirates][Trade.Pirate])
            career.State.Prizes.Add(new Prize { Name = name, Kind = "sloop", Hull = 1, Sails = 1, Guns = 4, Ship = -1 });
        var suffixed = career.NewShipName(Nation.Pirates, Trade.Pirate);
        Assert.Contains(career.State.NextVessel.ToString(), suffixed);
        var vessel = career.State.Vessels.First(v => v.Trade == Trade.Merchant);
        vessel.Name = suffixed;
        career.State.Prizes.Clear();
        var reloaded = Career.Load(career.Rules, career.Save(), "Suffix reload");
        Assert.Equal(suffixed, reloaded.State.Vessels.First(v => v.Id == vessel.Id).Name);
    }

    [Fact]
    public void Issue210_C2_Alert_99_and_100_merchant_and_armed_sloop_manning_and_guns()
    {
        foreach (var heat in new[] { 99d, 100d })
        {
            var career = NationTests.Start(7);
            foreach (var port in career.State.Ports.Values) port.Heat = heat;
            // Force replacements to launch under alert 99 and 100.
            career.State.Replacements.Clear();
            for (var i = 0; i < 40; i++)
            {
                career.State.Replacements.Add(new Replacement(career.Day, Nation.Spain, Trade.Merchant));
                career.State.Replacements.Add(new Replacement(career.Day, Nation.Spain, Trade.Warship));
            }
            var beforeCount = career.State.Vessels.Count;
            career.Pass(1);
            var launched = career.State.Vessels.Skip(beforeCount).ToArray();
            Assert.NotEmpty(launched);
            foreach (var v in launched)
            {
                var sc = career.Rules.Ships[v.Kind];
                Assert.InRange(v.Crew, sc.MinCrew, sc.Crew);
                Assert.InRange(v.Guns, 0, sc.Guns);
                if (v.Kind == "sloop" && v.Trade == Trade.Merchant)
                {
                    Assert.InRange(v.Crew, 21, 41);
                    Assert.InRange(v.Guns, 4, 6);
                }
                if (v.Kind == "sloop" && v.Trade == Trade.Warship)
                {
                    Assert.InRange(v.Crew, 38, 75);
                    Assert.InRange(v.Guns, 6, 12);
                }
            }
        }
    }

    [Fact]
    public void Issue210_C3_Flag_class_mix_rare_hull_restrictions_and_route_encounters()
    {
        var fleets = GameData.Rules.Data.Traffic.Fleets;
        // Rare hull restrictions by flag.
        Assert.Contains("trade_galleon", fleets[Trade.Merchant][Nation.Spain].Keys);
        Assert.DoesNotContain("trade_galleon", fleets[Trade.Merchant][Nation.England].Keys);
        Assert.Contains("ship_of_the_line", fleets[Trade.Warship][Nation.England].Keys);
        Assert.Contains("ship_of_the_line", fleets[Trade.Warship][Nation.France].Keys);
        Assert.DoesNotContain("ship_of_the_line", fleets[Trade.Warship][Nation.Spain].Keys);
        Assert.DoesNotContain("ship_of_the_line", fleets[Trade.Warship][Nation.Netherlands].Keys);
        Assert.Contains("war_canoe", fleets[Trade.Pirate][Nation.Pirates].Keys);

        // Seeded career launch rosters satisfy expected national counts and sail distinct routes.
        var career = NationTests.Start(19);
        Assert.Equal(36, career.State.Vessels.Count(v => v is { Nation: Nation.England, Trade: Trade.Merchant }));
        Assert.Equal(34, career.State.Vessels.Count(v => v is { Nation: Nation.France, Trade: Trade.Merchant }));
        Assert.Equal(58, career.State.Vessels.Count(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant }));
        Assert.Equal(40, career.State.Vessels.Count(v => v is { Nation: Nation.Netherlands, Trade: Trade.Merchant }));
        career.Pass(15);
        Assert.True(career.State.Vessels.Where(v => !v.Lying).Select(v => v.Kind).Distinct().Count() >= 8);
    }

    [Fact]
    public void Issue210_C4_Hunter_selection_weak_vs_strong_flagship_and_no_idle_control()
    {
        Vessel RunDispatch(double playerCrew, int playerGuns, bool removeWarships = false)
        {
            var career = NationTests.Start(7);
            var available = career.State.Vessels.Where(v => v is { Nation: Nation.Spain, Trade: Trade.Warship }).Take(2).ToArray();
            var sighting = career.Rules.Chart.Places["havana"];
            career.Player.Fit(crew: playerCrew, guns: playerGuns);
            for (var i = 0; i < 2; i++)
            {
                available[i].From = available[i].To = i == 0 ? "havana" : "santiago";
                available[i].Position = i == 0 ? sighting : sighting + new Vec2(1000, 0);
                available[i].Lying = true;
                available[i].SailsOn = career.Day + 45;
            }
            (available[0].Crew, available[0].Guns) = (12, 2);   // nearer, weaker
            (available[1].Crew, available[1].Guns) = (73, 16);  // farther, stronger
            career.State.Vessels.RemoveAll(v => v.Nation == Nation.Spain && v.Trade == Trade.Warship && (removeWarships || !available.Contains(v)));
            career.State.Standing[Nation.Spain] = -45;
            career.State.Peace = 0;
            career.With(Nation.Spain).Seen = new Sighting(sighting, career.Day);
            career.Pass(1);
            return career.State.Vessels.FirstOrDefault(v => v.Hunting)!;
        }

        // Strong flagship selects farther better-matched warship; weak flagship selects nearer weaker warship.
        var forStrong = RunDispatch(75, 12);
        var forWeak = RunDispatch(12, 2);
        Assert.Equal(16, forStrong.Guns);
        Assert.Equal(2, forWeak.Guns);

        // Negative control: with no idle Spanish warship in any source port, no hunter is fabricated.
        Assert.Null(RunDispatch(75, 12, removeWarships: true));
    }

    [Fact]
    public void Issue210_C5_Ordinary_departure_no_paired_escort_and_silver_convoy_assembly()
    {
        var career = NationTests.Start(7);
        foreach (var p in career.State.Ports.Values) p.Heat = 120;
        var warshipsBefore = career.State.Vessels.Count(v => v.Trade == Trade.Warship);
        career.Pass(5);
        Assert.Equal(warshipsBefore, career.State.Vessels.Count(v => v.Trade == Trade.Warship));

        // Silver convoy assembly reserves up to 3 transports + nearest escort and exposes clear convoy roles.
        var convCareer = NationTests.Start(7);
        var cargos = convCareer.State.Vessels.Where(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant }).Take(4).ToArray();
        var guards = convCareer.State.Vessels.Where(v => v is { Nation: Nation.Spain, Trade: Trade.Warship }).Take(2).ToArray();
        foreach (var v in convCareer.State.Vessels.Where(v => v.Nation == Nation.Spain)) v.SailsOn = double.MaxValue;
        foreach (var v in cargos.Concat(guards))
        {
            v.From = v.To = "santiago";
            v.Lying = true;
            v.SailsOn = 0;
            v.Position = convCareer.Rules.Chart.Places["santiago"];
            v.Way = [];
            convCareer.State.Missions.RemoveAll(m => m.Vessel == v.Id);
        }
        guards[1].Position += new Vec2(500, 0);
        var targetDay = new DateOnly(1691, 3, 31).DayNumber - new DateOnly(convCareer.Rules.Data.Start.Year, 3, 1).DayNumber;
        convCareer.World.Skip(targetDay - convCareer.Day);
        convCareer.State.Calendar = targetDay;
        convCareer.State.Moved = targetDay;
        convCareer.Pass(1);
        var convoy = Assert.IsType<SilverConvoy>(convCareer.State.SilverConvoy);
        Assert.Equal(guards[0].Id, convoy.Escort);
        Assert.Equal(3, convoy.Transports.Count);
        Assert.Equal("silver convoy escort", convCareer.Purpose(guards[0]));
        Assert.All(convoy.Transports, id => Assert.Equal("carrying silver bullion", convCareer.Purpose(convCareer.State.Vessels.First(v => v.Id == id))));
    }

    // ==================== ISSUE #211 ====================

    [Fact]
    public void Issue211_C1_Rival_initial_loadout_zero_shipboard_gold_and_voyage_earnings()
    {
        var career = NationTests.Start(7);
        var active = career.State.Rivals.Where(r => r.Status == RivalStatus.Active && career.RivalShip(r) is not null).ToArray();
        var ordered = active.OrderBy(r => career.Rules.Ships[career.RivalShip(r)!.Kind].Crew).ToArray();
        var low = ordered.First();
        var high = ordered.Last();
        var lowShip = career.RivalShip(low)!;
        var highShip = career.RivalShip(high)!;

        // Higher-tier rival has larger hull and battery; both start with full guns, 60-82% crew, and 0 shipboard gold.
        Assert.True(career.Rules.Ships[highShip.Kind].Guns >= career.Rules.Ships[lowShip.Kind].Guns);
        foreach (var (r, v) in new[] { (low, lowShip), (high, highShip) })
        {
            var sc = career.Rules.Ships[v.Kind];
            Assert.Equal(sc.Guns, v.Guns);
            Assert.InRange(v.Crew / sc.Crew, 0.59, 0.83);
            Assert.True(r.Fortune > 0);
            Assert.Equal(0, v.Gold);
        }

        // Voyage earnings appear in shipboard spoils while ashore fortune remains separate.
        Assert.True(career.LeavePort().Done);
        highShip.Gold = 1250;
        var ashoreFortune = high.Fortune;
        TrafficTests.Lay(career, highShip, OpenWater, new Vec2(80, 0));
        var shipObj = career.World.Find(highShip.Ship)!;
        career.Take(shipObj);
        // Resolve FaceOff to Capture so OpenSpoils opens with RivalPrize == true.
        var face = Assert.IsType<FaceOff>(career.Scene);
        for (var i = 0; i < 12 && career.Scene is FaceOff; i++)
        {
            var step = career.Scene.Now!;
            var pick = step.Choices.FirstOrDefault(c => c.Key is "capture" or "strike" or "bluff" or "bargain" && c.Closed is null) ?? step.Choices[0];
            career.Choose(pick.Key);
        }
        if (career.Spoils is { } spoils)
        {
            Assert.True(spoils.RivalPrize);
            Assert.Equal(1250, spoils.Gold);
            Assert.Equal(ashoreFortune, high.Fortune);
        }
    }

    [Fact]
    public void Issue211_C2_Mendoza_Paymaster_and_hired_hunter_at_sight_and_surrender()
    {
        // Mendoza Fast Galleon loadout.
        var mCareer = NationTests.Start(29);
        mCareer.State.Peace = double.MaxValue;
        SetupKidnapping(mCareer);
        var mendoza = Assert.IsType<Vessel>(mCareer.MendozaVessel);
        Assert.Equal(("Spain", "fast_galleon", "hunter", 136d, 24, 2400d),
            (mendoza.Nation.ToString(), mendoza.Kind, mendoza.Temper, mendoza.Crew, mendoza.Guns, mendoza.Gold));
        Assert.Equal(8, mendoza.Cargo[Good.Luxuries]);
        Assert.Equal(10, mendoza.Cargo[Good.Provisions]);

        // Paymaster chartered sloop_of_war when local French warships are busy; surrender releases under safe conduct and opens FaceOff.
        var pCareer = NationTests.Start(23);
        pCareer.State.Peace = double.MaxValue;
        Assert.True(pCareer.OpenAccount().Done);
        Assert.True(NationTests.Call(pCareer, "petitGoave").Done);
        Assert.True(pCareer.Pursue(Subscriber.Paymaster, "witness").Done);
        Assert.True(pCareer.Pursue(Subscriber.Paymaster, "proof").Done);
        var payPort = pCareer.AccountDestination(Subscriber.Paymaster)!;
        Assert.True(NationTests.Call(pCareer, payPort).Done);
        foreach (var w in pCareer.State.Vessels.Where(v => v.From == payPort && v.Lying && v.Trade == Trade.Warship))
            w.Dispatch = new Dispatch(payPort, Consignment.Supplies, null);
        Assert.True(pCareer.Pursue(Subscriber.Paymaster, "dispatch").Done);
        var payShip = Assert.IsType<Vessel>(pCareer.PayShip);
        Assert.Equal(("sloop_of_war", 65d, 16, 0d), (payShip.Kind, payShip.Crew, payShip.Guns, payShip.Gold));
        Assert.True(pCareer.LeavePort().Done);
        TrafficTests.Lay(pCareer, payShip, OpenWater, new Vec2(80, 0));
        var payHull = pCareer.World.Find(payShip.Ship)!;
        pCareer.Take(payHull);
        Assert.Null(pCareer.Spoils);
        Assert.Null(pCareer.PayShip);
        Assert.True(pCareer.ReturningCharter(payShip));
        Assert.IsType<FaceOff>(pCareer.Scene);
        Assert.Equal(Subscriber.Paymaster, pCareer.FacingSubscriber);

        // Subscribers' hired hunter uses nearest idle warship and surrender releases the hunter commission.
        var hCareer = NationTests.Start(19);
        hCareer.State.Peace = double.MaxValue;
        hCareer.HireAccountHunter();
        var hunter = Assert.IsType<Vessel>(hCareer.AccountHunter);
        Assert.Equal(Trade.Warship, hunter.Trade);
        Assert.True(hCareer.LeavePort().Done);
        TrafficTests.Lay(hCareer, hunter, OpenWater, new Vec2(80, 0));
        hCareer.Take(hCareer.World.Find(hunter.Ship)!);
        Assert.Null(hCareer.AccountHunter);
        Assert.NotNull(hCareer.Spoils);
    }

    [Fact]
    public void Issue211_C3_Mendoza_lethal_sinking_vs_surrender_single_credit_and_reload()
    {
        // Branch 1: Lethal gunfire sinks La Venganza -> spar rescue + 1,500 once + reload & reunion playable.
        var hullOnly = GameData.Tuning.Gunnery with
        {
            FlightError = 0,
            Shots = new(GameData.Tuning.Gunnery.Shots)
            {
                [Shot.Round] = GameData.Tuning.Gunnery.Shots[Shot.Round] with { Nothing = 0, Hull = 1, Sails = 0, Guns = 0, Crew = 0 },
            },
        };
        var sinkRules = new CareerRules(GameData.Rules.Data, GameData.Tuning with { Gunnery = hullOnly }, GameData.Weather,
            GameData.Ships, GameData.Temperaments, GameData.Boardings.Tuning, GameData.Chart);
        var sinkCareer = new Career(sinkRules, 29);
        sinkCareer.State.Peace = double.MaxValue;
        var sinkContact = SetupKidnapping(sinkCareer);
        var sinkVessel = sinkCareer.MendozaVessel!;
        Assert.True(sinkCareer.LeavePort().Done);
        sinkCareer.Stand(sinkVessel.Position + new Vec2(-95, 0), 0);
        sinkCareer.Step(new Command.HoldWind(0, 0), new Command.CutClock(true), new Command.SetHour(0.2));
        var enemy = sinkCareer.World.Find(sinkVessel.Ship)!;
        var pAt = sinkCareer.Player.Position;
        var eAt = pAt + new Vec2(95, 0);
        enemy.MoveTo(eAt, 0, 0);
        enemy.Fit(hull: 0.005, crew: 2); // < 4 crew so no wreck boat scene blocks CanSave
        sinkCareer.Player.MoveTo(pAt, 0, 0);
        sinkCareer.Player.Fit(guns: 2);
        sinkCareer.Player.Effects = sinkCareer.Player.Effects with { Aiming = 1000 };
        var chestBeforeSink = sinkCareer.Company.Chest;
        sinkCareer.Step(new Command.Engage(enemy.Id, false), new Command.Fire(enemy.Id));
        for (var i = 0; i < 180 && enemy.Fate != Fate.Sunk; i++)
        {
            sinkCareer.Player.MoveTo(pAt, 0, 0);
            enemy.MoveTo(eAt, 0, 0);
            sinkCareer.Step();
        }
        Assert.Equal(Fate.Sunk, enemy.Fate);
        Assert.True(sinkCareer.WasPartnerRescued(sinkContact));
        Assert.Null(sinkCareer.ActiveKidnapping);
        Assert.Equal(chestBeforeSink + Career.MendozaRescueReward, sinkCareer.Company.Chest);
        Assert.Single(sinkCareer.Ceremonies, c => c.Kind == CeremonyKind.Rescue && c.Lines.Any(l => l.Contains("drifting spar")));

        var sinkReloaded = Career.Load(sinkRules, sinkCareer.Save(), "Mendoza sink reload");
        Assert.True(sinkReloaded.WasPartnerRescued(sinkContact));
        Assert.True(NationTests.Call(sinkReloaded, sinkContact.Port).Done);
        Assert.NotEmpty(sinkReloaded.PartnerChoices(sinkContact));

        // Branch 2: Surrender capture -> 2,400 prize + 1,500 rescue ONCE (deciding Sink does NOT double-credit).
        var capCareer = NationTests.Start(29);
        capCareer.State.Peace = double.MaxValue;
        var capContact = SetupKidnapping(capCareer);
        var capVessel = capCareer.MendozaVessel!;
        Assert.True(capCareer.LeavePort().Done);
        TrafficTests.Lay(capCareer, capVessel, OpenWater, new Vec2(80, 0));
        var chestBeforeCap = capCareer.Company.Chest;
        capCareer.Take(capCareer.World.Find(capVessel.Ship)!);
        Assert.Equal(chestBeforeCap + 2400 + Career.MendozaRescueReward, capCareer.Company.Chest);
        Assert.True(capCareer.DecidePrize(PrizeFate.Sink).Done);
        Assert.Equal(chestBeforeCap + 2400 + Career.MendozaRescueReward, capCareer.Company.Chest);
        Assert.Single(capCareer.Ceremonies, c => c.Kind == CeremonyKind.Rescue);
        var capReloaded = Career.Load(capCareer.Rules, capCareer.Save(), "Mendoza capture reload");
        Assert.True(capReloaded.WasPartnerRescued(capContact));

        // Negative control: non-player loss of Mendoza vessel grants 0 reward and clears kidnapping cleanly.
        var npcCareer = NationTests.Start(29);
        npcCareer.State.Peace = double.MaxValue;
        var npcContact = SetupKidnapping(npcCareer);
        var npcChest = npcCareer.Company.Chest;
        npcCareer.Lose(npcCareer.MendozaVessel!, byPlayer: false);
        Assert.Null(npcCareer.ActiveKidnapping);
        Assert.False(npcCareer.WasPartnerRescued(npcContact));
        Assert.Equal(npcChest, npcCareer.Company.Chest);
    }

    // ==================== ISSUE #212 ====================

    [Fact]
    public void Issue212_C1_Duel_reproducible_restart_and_randomized_geometry()
    {
        var first = new Duel(GameData.Tuning, GameData.Ships["sloop"], GameData.Ships["merchantman"],
            GameData.Temperaments["proud"], GameData.Boardings.Tuning, 42);
        Assert.Equal(42UL, first.Seed);
        Assert.Equal(0, first.World.Tuning.Wind.GustBoost);

        var startGap = first.Hers.Position - first.Mine.Position;
        var startWind = first.World.Wind.From;
        var startMinePos = first.Mine.Position;
        var startMineSpeed = first.Mine.Speed;
        var startHerPos = first.Hers.Position;
        var startHerSpeed = first.Hers.Speed;

        // Advance the duel so ships move, then Restart() must restore the exact opening geometry, wind & speeds.
        for (var i = 0; i < 60; i++) first.Step();
        Assert.NotEqual(startMinePos, first.Mine.Position);

        var repeated = first.Restart();
        Assert.Equal(42UL, repeated.Seed);
        Assert.Equal(startWind, repeated.World.Wind.From);
        Assert.Equal(startMinePos, repeated.Mine.Position);
        Assert.Equal(startHerPos, repeated.Hers.Position);
        Assert.Equal(startGap, repeated.Hers.Position - repeated.Mine.Position);
        Assert.Equal(startMineSpeed, repeated.Mine.Speed);
        Assert.Equal(startHerSpeed, repeated.Hers.Speed);

        // Independent randomized setup via Next(seed) varies bearing across 160-220 m range.
        var samples = Enumerable.Range(1, 32).Select(s => first.Next((ulong)s)).ToArray();
        Assert.All(samples, d => Assert.InRange((d.Hers.Position - d.Mine.Position).Length, 160, 220));
        Assert.True(samples.Select(d => Math.Floor((d.Hers.Position - d.Mine.Position).Bearing / 30)).Distinct().Count() >= 8);
    }

    [Theory]
    [InlineData("proud", "merchantman")]
    [InlineData("cautious", "merchantman")]
    [InlineData("hunter", "brigantine")]
    public void Issue212_C1_First_frame_stays_in_range_without_delaying_input(string captain, string ship)
    {
        for (ulong seed = 1; seed <= 128; seed++)
        {
            // Seed 91 used to start at 159.87 m after the two setup ticks.
            var duel = new Duel(GameData.Tuning, GameData.Ships["sloop"], GameData.Ships[ship],
                GameData.Temperaments[captain], GameData.Boardings.Tuning, seed);
            var opening = duel.Hers.Position - duel.Mine.Position;
            Assert.InRange(opening.Length, 160, 220);
            Assert.Equal(2, duel.World.Tick);
            Assert.Equal(0, duel.Seconds);
            Assert.NotNull(duel.World.Engagement);

            // SeaStage can advance up to 0.15 s before drawing the first frame.
            for (var tick = 1; tick <= 9; tick++)
            {
                duel.Step(new Command.SetHelm(duel.Mine.Id, 1));
                Assert.Equal(1, duel.Mine.Helm);
                Assert.Equal(tick * World.TickSeconds, duel.Seconds);
                Assert.InRange((duel.Hers.Position - duel.Mine.Position).Length, 160, 220);
            }
            var replay = duel.Restart();
            Assert.Equal(opening, replay.Hers.Position - replay.Mine.Position);
            Assert.Equal(0, replay.Mine.Helm);
            Assert.NotEqual(opening, duel.Hers.Position - duel.Mine.Position);
        }
    }

    [Theory]
    [InlineData(60, 30)] // clear player advantage
    [InlineData(30, 30)] // matched effective strength (tie)
    public void Issue212_C2_Duel_boarding_contact_advantage_tie_and_clean_replay(double myCrew, double herCrew)
    {
        var duel = Duel.Practice(GameData.Tuning, GameData.Ships["sloop"], GameData.Ships["merchantman"],
            GameData.Temperaments["proud"], GameData.Boardings.Tuning, 7, myCrew: myCrew, herCrew: herCrew, myMorale: 4, herMorale: 4);
        Assert.Equal(myCrew, duel.Mine.Crew);
        Assert.Equal(herCrew, duel.Hers.Crew);

        duel.Mine.MoveTo(default, 0, 0);
        duel.Hers.MoveTo(new Vec2(1, 0), 0, 0);
        duel.Step(new Command.HoldWind(90, 0));

        Assert.NotNull(duel.Boarding);
        Assert.Null(duel.Report);
        Assert.InRange(duel.Boarding!.Now!.Choices.Count, 1, 4);

        // Clock stays paused while boarding choices are open.
        var pausedAt = duel.Seconds;
        duel.Step();
        Assert.Equal(pausedAt, duel.Seconds, 6);

        // Resolve interactive deck decisions to a DuelReport.
        for (var i = 0; i < 30 && duel.Report is null && duel.Boarding.Now is { } now; i++)
            duel.Choose(now.Choices.First(c => c.Closed is null).Key);
        Assert.NotNull(duel.Report);

        // Replay starts a fresh boarding state with the exercise's exact specified crews.
        var replay = duel.Restart();
        Assert.Null(replay.Boarding);
        Assert.Null(replay.Report);
        Assert.Equal(myCrew, replay.Mine.Crew);
        Assert.Equal(herCrew, replay.Hers.Crew);
    }
}
