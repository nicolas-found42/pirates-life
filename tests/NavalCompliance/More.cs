using System.Text.Json.Nodes;
using OnTheAccount.Sim;

internal sealed partial class Probe
{
    private void MoreChecks()
    {
        var rules = new CareerRules(careerData, tuning, weather, ships,
            Load<Dictionary<string, Temperament>>(dataDirectory, "temperaments.json"),
            Load<BoardingData>(dataDirectory, "boardings.json").Tuning,
            new Chart(Load<MapData>(dataDirectory, "map.json")));
        CheckAiming(rules);
        CheckPilot(rules);
        CheckGrapples(rules);
        CheckSpoils(rules);
        CheckSwivels(rules);
        CheckDebris();
    }

    private void CheckAiming(CareerRules rules)
    {
        var kind = ships["sloop"];
        var bronze = careerData.Fittings.Types[Fitting.BronzeCannon].Factor;
        double Spread(double modifier)
        {
            var by = new Ship(0, kind, default, 0) { Effects = ShipEffects.Ordinary with { Aiming = modifier } };
            var target = new Ship(1, kind, new(160, 0), 0);
            by.Fit(guns: 2);
            return Enumerable.Range(1, 256).Select(seed =>
            {
                by.Prepare(Shot.Round);
                var guns = new Gunnery();
                Require(guns.Fire(by, target, tuning.Gunnery, new SimRandom((ulong)seed), []), "Bronze fixture did not fire");
                return Angles.Between(90, guns.Balls.Single().Velocity.Bearing);
            }).Max();
        }
        Observe("NAV-022", "bronze-shot-error", .5, Spread(bronze) / Spread(1),
            "NAV-022 original Bronze halves angular error. OTA observed maximum angular error in 256 paired one-gun aimed shots against a stationary beam target.",
            .8, .004, "ratio");

        bool BearsAt(Difficulty difficulty, double bearing)
        {
            var career = new Career(rules, 13, difficulty: difficulty);
            var by = career.Player;
            by.MoveTo(new(4300, 1230), 0, 0);
            var target = career.World.AddShip(kind, by.Position + Vec2.FromBearing(bearing, 450), 90);
            return career.World.Bears(by, target);
        }
        Observe("NAV-029", "difficulty-bearing-window", false,
            Enum.GetValues<Difficulty>().All(difficulty => BearsAt(difficulty, 97) && !BearsAt(difficulty, 107)),
            "NAV-029 original automatic aim gate shrinks with difficulty. OTA fresh careers compare the actual bearing helper at +7° and +17° on the same stationary target; this does not count aimed projectiles.",
            true);
    }

    private void CheckPilot(CareerRules rules)
    {
        var position = (from x in Enumerable.Range(13, 43)
                        from z in Enumerable.Range(4, 20)
                        let point = new Vec2(x * 100, z * 100)
                        where rules.Chart.FromShoal(point) > 250 && rules.Chart.FromShore(point) > 250
                        select point).First();
        var world = new World(tuning, rules.Sea, 11, startYear: 1690);
        var player = world.AddShip(ships["sloop"], position, 0);
        world.Step(new Command.SetClock(ClockSpeed.Engagement), new Command.CutClock(true), new Command.HoldWind(90, 0));
        Step(world, 59);
        Observe("NAV-071", "calm-battle-drift", 0, (player.Position - position).Length,
            "NAV-071 original battle movement has no current vector. OTA one actual battle-paced second at a chart location outside return flow, shelter and Florida, no sail drive.",
            Math.Sqrt(2.4 * 2.4 + .35 * .35), .01, "m");

        Observe("NAV-072", "january-july-trade-shift", 0,
            Passage.TradeShift(new DateOnly(1690, 7, 16)) - Passage.TradeShift(new DateOnly(1690, 1, 15)),
            "NAV-072 older wind code lacks calendar input. OTA season rule compares its January trough and July peak without sampling separate random sequences.",
            32d, .02, "degrees");
        var front = Enumerable.Range(1, 28).Select(day => new DateOnly(1690, 1, day))
            .First(date => date.DayNumber % 19 == 9);
        var northwest = new Vec2(-4300, 1300);
        Observe("NAV-073", "regional-front-selector", false,
            Passage.Norther(front, northwest) == 1 && Passage.Norther(front.AddDays(4), northwest) == 0
                && Passage.Norther(front.AddMonths(6), northwest) == 0 && Passage.Norther(front, position) == 0,
            "NAV-073 source found no regional fronts in original conditions. OTA selector evaluates front day, nearby off-day, summer, and east of northwest region.",
            true);

        var wind = new World(tuning, OpenWater, 17);
        wind.AddShip(ships["sloop"], default, 0);
        wind.Step(new Command.HoldWind(90, 1), new Command.SetClock(ClockSpeed.Engagement));
        Step(wind, 60);
        var gust = wind.Wind.Gusts.FirstOrDefault(g => g.Radius > 0);
        Require(gust is not null, "Gust fixture did not generate a local gust");
        Observe("NAV-075", "local-gust-boost", 1d, wind.WindAt(gust!.Position) / wind.WindAt(new Vec2(10_000, 10_000)),
            "NAV-075 original battle strength draw is global. OTA fixed ambient wind with seeded actual gust, comparing center and a point far outside patches.",
            1.35, .006, "ratio");
    }

    private (Career Career, Ship Ship, Vessel Vessel) MoreEncounter(CareerRules rules, ulong seed = 7)
    {
        var career = new Career(rules, seed);
        career.State.Peace = double.MaxValue;
        Require(career.LeavePort().Done, "Supplementary fixture could not leave port");
        var at = new Vec2(4300, 1230);
        career.Player.MoveTo(at, 0, 0);
        var merchant = career.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant });
        foreach (var rival in career.State.Rivals)
            if (career.RivalShip(rival) is { } ship && ship != merchant)
                career.EndRival(rival, RivalStatus.Retired);
        career.State.Vessels.RemoveAll(v => v != merchant);
        (merchant.Lying, merchant.To, merchant.Position) = (false, "santiago", at + new Vec2(82, 0));
        (merchant.Way, merchant.Along) = (rules.Chart.RouteFrom(merchant.Position, merchant.To), 0);
        career.State.UntilLooked = 0;
        career.Step();
        var enemy = career.World.Find(merchant.Ship) ?? throw new InvalidOperationException("Merchant did not materialize");
        return (career, enemy, merchant);
    }

    private void CheckGrapples(CareerRules rules)
    {
        var (career, enemy, _) = MoreEncounter(rules);
        var player = career.Player;
        player.MoveTo(player.Position, 0, 0);
        player.Fit(crew: 14, guns: 2);
        enemy.Fit(crew: 30, guns: enemy.Class.Guns);
        enemy.MoveTo(player.Position + new Vec2(26, 0), 0, 0);
        career.Step(new Command.HoldWind(90, 0), new Command.CutClock(true), new Command.Engage(enemy.Id, false));
        var before = career.Scene is null;
        enemy.MoveTo(player.Position + new Vec2(1, 0), 0, 0);
        career.Step();
        Observe("NAV-051", "lead-boarding-on-contact", null, before && career.Scene is Boarding,
            "From a near miss, close the last nautical gap on the lead enemy and run a career update. Observe interactive Boarding on hull touch.",
            true);
        if (career.Scene is Boarding) career.Choose("sheer");
        var gap = (enemy.Position - player.Position).Length;
        enemy.MoveTo(player.Position + new Vec2(1, 0), 0, 0);
        career.Step();
        Observe("NAV-053", "sheer-and-grapple-rest", false, gap >= 40 && career.Scene is null && career.State.GrappleRest > 0,
            "NAV-053 original enters surrender or duel on contact. OTA sheers from the live boarding deck, opens a measurable gap and resists immediate re-contact during grace.",
            true);

        bool CanPursue(double gap)
        {
            var w = new World(rules.Tuning, OpenWater, 11);
            w.AddShip(ships["sloop"], default, 0);
            var target = w.AddShip(ships["sloop"], new(gap, 0), 0);
            w.Step(new Command.HoldWind(0, 0), new Command.Engage(target.Id, false));
            return w.Engagement?.Opponents.Contains(target) == true;
        }
        Observe("NAV-092", "chase-boundary", null, CanPursue(299.99) && !CanPursue(300.01),
            "Career tuning and actual World engagement command within and outside 300 m in clear weather. No claim about the original selector or raw distance conversion.",
            true);
    }

    private void CheckSpoils(CareerRules rules)
    {
        var (career, ship, vessel) = MoreEncounter(rules);
        var save = JsonNode.Parse(career.Save())!;
        var captain = save["world"]!["captains"]!.AsArray().Single(node => (int)node!["ship"]! == ship.Id)!;
        captain["hasChain"] = true;
        captain["hasGrape"] = true;
        var shipId = ship.Id;
        career = Career.Load(career.Rules, save.ToJsonString(), "Prize fitting scenario");
        ship = career.World.Find(shipId)!;
        vessel = career.VesselOf(ship)!;
        vessel.Gold = 800;
        ship.Fit(crew: 30, guns: 6);
        var chest = career.Company.Chest;
        career.Take(ship, .5);
        var spoil = career.Spoils ?? throw new InvalidOperationException("No spoil state for a surrendered merchant");
        Observe("NAV-061", "prize-ammunition-fittings", null, spoil.Fittings.Order().Select(fitting => fitting.ToString()).ToArray(),
            "A captured ordinary merchant captain has both shot flags. Checks the fittings actually transferred into the prize state, without assuming title-to-title hardware completeness.",
            new[] { "ChainShot", "GrapeShot" });
        var word = career.State.Renown.Word;
        var worked = career.BreakTerms().Done;
        var second = career.BreakTerms().Done;
        Observe("NAV-066", "held-gold-once", false,
            worked && !second && spoil.Held == 0 && Math.Abs(career.Company.Chest - chest - 800) < .001 && career.State.Renown.Word < word,
            "NAV-066 original does not expose separately withheld terms. OTA takes a 400/800 settlement, breaks terms once and compares actual chest and word.",
            true);

        var beforeWord = career.State.Renown.Word;
        var released = career.DecidePrize(PrizeFate.LetGo).Done;
        Observe("NAV-067", "mercy-leaves-prize-afloat", null, released && ship.Fate == Fate.Afloat && career.State.Renown.Word > beforeWord,
            "Ordinary prize is released through the actual outcome command, comparing afloat state and reputation. This does not exercise the no-quarter branch.",
            true);

        (int Offers, bool Transferred) Volunteers(int crew)
        {
            var (test, enemy, _) = MoreEncounter(rules);
            enemy.Fit(crew: crew);
            test.Company.Morale = 95;
            test.Company.Repute = 1.2;
            test.Player.Fit(crew: test.BerthLimit - 1);
            test.Company.Cargo[Good.Provisions] = test.Hold - Career.TonsPerReserve;
            test.Take(enemy);
            var offered = test.Spoils!.Volunteers;
            var men = test.Men;
            if (offered > 0) test.TakeMen(offered);
            return (offered, test.Men == men + Math.Min(2, offered));
        }
        var vigorous = Volunteers(30);
        var battered = Volunteers(9);
        Observe("NAV-062", "survivors-and-berths", null, vigorous.Offers > battered.Offers && vigorous.Transferred && battered.Transferred,
            "Matched career seed, 30 or nine surviving enemy hands, one fighting berth and 0.5 t left for a reserve. Contacts go through prize recruitment.",
            true);
    }

    private void CheckSwivels(CareerRules rules)
    {
        var career = new Career(rules, 7);
        Require(career.LeavePort().Done, "Swivel fixture could not leave port");
        career.Player.MoveTo(rules.Chart.Map.Harbours["petitGoave"].Anchorage(), 0, 0);
        Require(career.EnterPort().Done, "Swivel fixture could not reach the shipwright");
        career.Company.Fortune = 1_000_000;
        var day = career.Day;
        var strength = career.BoardingStrength;
        Require(career.FitShip(Fitting.SwivelGuns).Done, "Swivel fixture could not purchase a fitting");
        Observe("NAV-028", "yard-boarding-strength", 1d, career.BoardingStrength / strength,
            "NAV-028 original fittings have no swivel slot. The actual shipwright action changes the flagship factor supplied to an interactive boarding.",
            1.2, .001, "ratio");
        Observe("NAV-028", "yard-days", null, career.Day - day,
            "Observed calendar time spent at the Petit Goave shipwright fitting swivels.", 3d, .001, "days");
    }

    private void CheckDebris()
    {
        var gunRules = ForceDamage("guns");
        var swimmers = 0;
        var barrels = 0;
        var drops = 0;
        var noBerth = true;
        var expires = true;
        for (ulong seed = 1; seed <= 768; seed++)
        {
            var player = new Ship(0, ships["sloop"], default, 0);
            var enemy = new Ship(1, ships["sloop"], new(90, 0), 0);
            var fight = new Engagement(player, false, seed);
            fight.Join(enemy);
            var shot = new Ball(player, enemy, Shot.Round, default, new(51.6, 0), 90);
            enemy.Fit(guns: 2);
            var hull = enemy.Hull;
            var crew = enemy.Crew;
            var raking = enemy.Take(shot, gunRules, new SimRandom(seed));
            Require(enemy.Guns == 1, "Gun-only strike did not leave another working gun");
            fight.Observe([new WorldEvent.BallHit(shot, enemy, raking, crew - enemy.Crew, hull - enemy.Hull)], 0, 0);
            drops += fight.Flotsam.Count;
            fight.Observe([new WorldEvent.BallHit(shot, enemy, false, 1, .03)], 0, 0);
            swimmers += fight.Flotsam.Count(x => x.Kind == FlotsamKind.Swimmer);
            barrels += fight.Flotsam.Count(x => x.Kind == FlotsamKind.Barrel);
            if (fight.Flotsam.FirstOrDefault(x => x.Kind == FlotsamKind.Swimmer) is { } floater)
            {
                fight.Observe([], 0, 1);
                player.MoveTo(floater.Position, 0, 0);
                noBerth &= fight.Gather(player, 0).Men == 0 && fight.Gather(player, 1).Men == 1;
            }
            fight.Observe([], 0, 45);
            expires &= fight.Flotsam.Count == 0;
        }
        Observe("NAV-057", "swimmer-drop-share", 1d / 3, swimmers / 768d,
            "768 seeded eligible opponent events with positive crew loss. Compare original one-in-three and the actual simulated flotsam list.",
            1d / 3, .052, "share");
        Observe("NAV-057", "barrel-drop-share", .5, barrels / 768d,
            "768 seeded eligible opponent events with positive hull loss. Compare original one-in-two and actual simulated flotsam.",
            .5, .052, "share");
        Observe("NAV-057", "berths-and-expiry", false, noBerth && expires,
            "When a swimmer spawns, gather within the ship footprint after one second, comparing zero and one free berth. Original pickup has no berth check.",
            true);
        Observe("NAV-058", "gun-only-drop-share", .5, drops / 768d,
            "Gun-only hit models a working gun lost with another still working. PC can create dedicated sinking gun debris. Measures the campaign flotsam list, excluding transient visuals.",
            0d, .001, "share");
    }
}
