using OnTheAccount.Sim;

internal sealed partial class Probe
{
    private void FleetScenarios()
    {
        var temperaments = Load<Dictionary<string, Temperament>>(dataDirectory, "temperaments.json");
        var boarding = Load<BoardingData>(dataDirectory, "boardings.json").Tuning;
        var chart = new Chart(Load<MapData>(dataDirectory, "map.json"));
        var rules = new CareerRules(careerData, tuning, weather, ships, temperaments, boarding, chart);
        CheckCaptains(temperaments);
        CheckFlags(rules);
        CheckNavy(rules);
        CheckSilverEscort(rules);
        CheckPlayerDamage(new CareerRules(careerData, tuning with { Gunnery = ForceDamage("hull") with { FlightError = 0 } },
            weather, ships, temperaments, boarding, chart));
    }

    private void CheckCaptains(Dictionary<string, Temperament> tempers)
    {
        var arena = Ocean(7);
        var player = arena.AddShip(ships["sloop"], default, 0);
        var actor = arena.AddShip(ships["sloop"], new(100, 0), 45);
        var tight = tempers["steady"];
        var wide = tempers["wily"];
        arena.Step(new Command.HoldWind(90, 1), new Command.CutClock(true), new Command.SetClock(ClockSpeed.Engagement));
        var distinct = 0;
        foreach (var distance in new[] { 100d, 120, 140, 150 })
        foreach (var heading in new[] { 0d, 45, 90, 135, 180, 225, 270, 315 })
        {
            actor.MoveTo(Vec2.FromBearing(heading, distance), 45, 6);
            var shortCourse = Seamanship.FightHeading(arena, actor, player, tight.FightRange, 0);
            var longCourse = Seamanship.FightHeading(arena, actor, player, wide.FightRange, 0);
            if (Angles.Between(shortCourse, longCourse) > 10) distinct++;
        }
        Observe("NAV-042", "range-specific-helm-orders", null, distinct >= 8,
            "Compare actual fight steering suggestions in 32 shared wind/geometry samples with equal guile. Requires meaningfully different courses when steady and wily preferred ranges differ.",
            true);

        var chainOnly = tempers["hunter"];
        World? fight = null;
        Ship? mine = null;
        Ship? enemy = null;
        Captain? skipper = null;
        for (ulong seed = 1; seed <= 32; seed++)
        {
            fight = Ocean(seed);
            mine = fight.AddShip(ships["sloop"], default, 0);
            enemy = fight.AddShip(ships["sloop"], new(100, 0), 0);
            skipper = fight.AddCaptain(enemy, Behaviour.Raider, chainOnly);
            if (skipper.HasChain && !skipper.HasGrape) break;
        }
        Require(fight is not null && mine is not null && enemy is not null && skipper is { HasChain: true, HasGrape: false },
            "No seeded chain-only captain");
        mine!.Fit(crew: 10);
        enemy!.Fit(crew: 75, guns: 2);
        enemy.Emptied();
        fight!.Step(new Command.HoldWind(90, 0), new Command.CutClock(true), new Command.Engage(enemy.Id, false));
        for (var i = 0; i < 20; i++) fight.Step();
        enemy.Prepare(Shot.Round);
        fight.Step();
        var chain = fight.Events.OfType<WorldEvent.CannonDischarged>().Any(fire => fire.By == enemy && fire.Shot == Shot.Chain);
        Observe("NAV-045", "chain-only-boarder-at-100m", false, skipper!.Goal == Goal.Board && chain,
            "NAV-045 PC tests grape reach before discovering missing grape. OTA chain-only boarding enemy selects and discharges chain at 100 m, outside standard grape reach.",
            true);

        var sea = Ocean(13);
        var flagship = sea.AddShip(ships["sloop"], default, 0);
        var lead = sea.AddShip(ships["sloop"], new(180, 0), 0);
        var second = sea.AddShip(ships["frigate"], new(240, 0), 0);
        var officer = sea.AddCaptain(second, Behaviour.Raider, tempers["steady"]);
        sea.Step(new Command.HoldWind(90, 0), new Command.CutClock(true), new Command.Engage(lead.Id, false));
        sea.Join(officer, flagship);
        second.Fit(sails: 0);
        sea.Step();
        Observe("NAV-050", "dismasted-secondary-strikes", null,
            second.Fate == Fate.Struck && lead.Fate == Fate.Afloat && sea.Engagement?.Opponents.Contains(second) == true,
            "Live battle at 240 m with an afloat principal and a fully dismasted secondary captain. Measures the surrender plan and colors falling before any hull contact.",
            true);

        second.Fate = Fate.Afloat;
        second.Fit(sails: 1);
        officer.Avoid(1);
        second.MoveTo(flagship.Position + new Vec2(32, 0), 0, 0);
        sea.Step();
        var nearMiss = !sea.Events.OfType<WorldEvent.ShipsTouched>().Any(touch => touch.One == second || touch.Other == second);
        second.MoveTo(flagship.Position + new Vec2(1, 0), 0, 0);
        var beforeHull = second.Hull;
        sea.Step();
        var touches = sea.Events.OfType<WorldEvent.ShipsTouched>().Any(touch => touch.One == second || touch.Other == second);
        Observe("NAV-054", "secondary-hull-contact", null, nearMiss && touches,
            "A secondary opponent is placed in a near miss, then brought within model contact range. Verifies a real contact event rather than inferring a PC distance conversion.",
            true);
        Observe("NAV-055", "secondary-contact-without-destruction", null,
            touches && Math.Abs(second.Hull - beforeHull) < .001 && second.Fate != Fate.Sunk,
            "Actual hull-contact event leaves the secondary hull intact in the ordinary roster. Original special flag eligibility is unresolved.",
            true);
    }

    private void CheckFlags(CareerRules rules)
    {
        (Career Career, Ship Enemy) Setup(ulong seed, Colours colours, double fear, double word, double crew)
        {
            var (career, enemy, vessel) = MoreEncounter(rules, seed);
            career.State.Flag = new Ensign(colours, colours == Colours.Nation ? Nation.England : Nation.Pirates);
            career.State.Renown.Fear = fear;
            career.State.Renown.Word = word;
            career.Player.Fit(crew: 75);
            career.Player.Morale = 4;
            enemy.Fit(crew: crew);
            enemy.Morale = 1;
            vessel.Wits = double.MaxValue;
            return (career, enemy);
        }

        var (disguise, fooled) = Setup(7, Colours.Nation, 20, 50, 38);
        fooled.MoveTo(disguise.Player.Position + new Vec2(60, 0), 0, 0);
        var word = disguise.State.Renown.Word;
        var standing = disguise.State.Standing[Nation.England];
        disguise.Step(new Command.HoldWind(90, 0), new Command.SetHour(.4), new Command.CutClock(true),
            new Command.Engage(fooled.Id, WithGunfire: true));
        Observe("NAV-049", "false-colours-opening", false,
            disguise.State.Flag.Kind == Colours.Own && fooled.Loaded < fooled.Guns * .2
                && disguise.State.Renown.Word < word - 5 && disguise.State.Standing[Nation.England] < standing - 5,
            "NAV-049 original inspected approach had no deception check. A credulous merchant receives the borrowed flag and begins the engagement unloaded; the player loses word and standing.",
            true);

        int hailed = 0, refused = 0, surrendered = 0, boarded = 0;
        foreach (var seed in Enumerable.Range(1, 12).Select(seed => (ulong)seed))
        {
            var (career, enemy) = Setup(seed, Colours.Black, 90, 95, 12);
            var station = career.Player.Position;
            enemy.MoveTo(station + new Vec2(220, 0), 0, 0);
            career.Step(new Command.HoldWind(90, 0), new Command.SetHour(.4), new Command.CutClock(true),
                new Command.Engage(enemy.Id, false));
            if (enemy.Fate != Fate.Afloat) continue;
            enemy.MoveTo(career.Player.Position + new Vec2(170, 0), 0, 0);
            career.Step();
            if (enemy.Fate == Fate.Struck) hailed++;
            else
            {
                for (var tick = 0; tick < 6; tick++) career.Step();
                if (enemy.Fate == Fate.Afloat) refused++;
                enemy.MoveTo(career.Player.Position + new Vec2(1, 0), 0, 0);
                career.Step();
                if (career.Spoils?.Ship == enemy) surrendered++;
                if (career.Scene is Boarding or Repel) boarded++;
            }
        }
        Observe("NAV-048", "single-hail-at-range", null, hailed >= 3 && refused > 0 && hailed + refused == 12,
            "In twelve matching calm pursuits, cross the 200 m hail boundary under a reputable black flag. A sailor who refuses remains afloat through six more close ticks.",
            true);
        Observe("NAV-052", "contact-after-declined-hail", null, surrendered > 0 && surrendered + boarded == refused,
            "Take the above hail refusals to actual hull contact. Measure capitulation into the prize scene versus a boarding scene. Conditions differ from the original difficulty-based random gate.",
            true);
    }

    private void CheckNavy(CareerRules rules)
    {
        Nation[] nations = [Nation.England, Nation.France, Nation.Spain, Nation.Netherlands];
        var rosters = Enumerable.Range(1, 20).Select(seed => new Career(rules, (ulong)seed).State.Vessels).ToArray();
        void Count(Trade trade, string id, int[] target)
        {
            var average = rosters.SelectMany(vessels => vessels).Where(v => v.Trade == trade)
                .GroupBy(v => v.Nation).ToDictionary(v => v.Key, v => v.Count());
            var counts = nations.Select(nation => average[nation] / (double)rosters.Length).ToArray();
            Observe(id, "seeded-opening-count-by-flag", null, counts,
                "Average actual opening roster across 20 seeded standard careers, England, France, Spain and Netherlands. The original launch table covers different route predicates, so opening counts are current design only.",
                target);
        }
        Count(Trade.Merchant, "NAV-103", [36, 34, 58, 40]);
        Count(Trade.Warship, "NAV-104", [6, 6, 12, 4]);
        var merchants = rosters.SelectMany(x => x).Where(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant }).ToArray();
        var tradeGalleonShare = merchants.Count(v => v.Kind == "trade_galleon") / (double)merchants.Length;
        Observe("NAV-103", "spanish-trade-galleon-share", null, tradeGalleonShare,
            "Actual Spanish opening merchant class mix. Sample checks the adopted 17/100 draw weight without projecting it onto inter-port encounters.",
            .17, .04, "share");
        var warships = rosters.SelectMany(x => x).Where(v => v is { Nation: Nation.Spain, Trade: Trade.Warship }).ToArray();
        Observe("NAV-104", "spanish-armed-galleon-share", null,
            warships.Count(v => v.Kind is "fast_galleon" or "war_galleon" or "flag_galleon") / (double)warships.Length,
            "Actual Spanish navy classes, checking the combined 31/100 galleon draw across 20 seeds. Does not claim observed rates of privateer meetings.",
            .31, .07, "share");

        var career = new Career(rules, 7);
        var available = career.State.Vessels.Where(v => v is { Nation: Nation.Spain, Trade: Trade.Warship }).Take(2).ToArray();
        var sighting = rules.Chart.Places["havana"];
        career.Player.Fit(crew: 75, guns: 12);
        for (var i = 0; i < available.Length; i++)
        {
            var ship = available[i];
            ship.From = ship.To = i == 0 ? "havana" : "santiago";
            ship.Position = i == 0 ? sighting : sighting + new Vec2(1_000, 0);
            ship.Lying = true;
            ship.SailsOn = career.Day + 45;
        }
        (available[0].Crew, available[0].Guns) = (12, 2);
        (available[1].Crew, available[1].Guns) = (73, 16);
        career.State.Vessels.RemoveAll(v => v.Nation == Nation.Spain && v.Trade == Trade.Warship && !available.Contains(v));
        career.State.Standing[Nation.Spain] = -45;
        career.State.Peace = 0;
        career.With(Nation.Spain).Seen = new Sighting(sighting, career.Day);
        career.Pass(1);
        Observe("NAV-105", "hunter-chooses-better-match", null, available[1].Hunting && !available[0].Hunting,
            "In the actual daily dispatch, choose between two previously idle patrols. The more distant patrol is 1,000 m from sighting but falls much closer to the required strength.",
            true);
    }

    private void CheckSilverEscort(CareerRules rules)
    {
        var career = new Career(rules, 7);
        var cargos = career.State.Vessels.Where(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant }).Take(4).ToArray();
        var guards = career.State.Vessels.Where(v => v is { Nation: Nation.Spain, Trade: Trade.Warship }).Take(2).ToArray();
        var staged = cargos.Concat(guards).ToArray();
        foreach (var vessel in career.State.Vessels.Where(v => v.Nation == Nation.Spain)) vessel.SailsOn = double.MaxValue;
        foreach (var vessel in staged)
        {
            vessel.From = vessel.To = "santiago";
            vessel.Lying = true;
            vessel.SailsOn = 0;
            vessel.Position = rules.Chart.Places["santiago"];
            vessel.Way = [];
            career.State.Missions.RemoveAll(m => m.Vessel == vessel.Id);
        }
        guards[1].Position += new Vec2(500, 0);
        var day = new DateOnly(1691, 3, 31).DayNumber - new DateOnly(careerData.Start.Year, 3, 1).DayNumber;
        career.World.Skip(day - career.Day);
        career.State.Calendar = day;
        career.State.Moved = day;
        career.Pass(1);
        var convoy = career.State.SilverConvoy;
        Observe("NAV-106", "silver-convoy-reserves-escort", null,
            convoy?.Escort == guards[0].Id && convoy.Transports.Count == 3 && convoy.Transports.All(id => cargos.Any(v => v.Id == id)),
            "At annual assembly, four available transports and two idle warships are staged in a Spanish port. The calendar runs the real convoy creation, selecting three transports and the nearest escort.",
            true);
    }

    private void CheckPlayerDamage(CareerRules rules)
    {
        double DamageAt(Difficulty difficulty, ulong seed)
        {
            var career = new Career(rules, seed, difficulty: difficulty);
            var world = career.World;
            var cannon = career.Player;
            var origin = new Vec2(4300, 1230);
            var targetAt = origin + new Vec2(90, 0);
            cannon.MoveTo(origin, 0, 0);
            cannon.Fit(guns: 2);
            cannon.Effects = cannon.Effects with { Aiming = 1_000 };
            var target = world.AddShip(ships["sloop"], targetAt, 0);
            world.Step(new Command.SetHour(.4), new Command.CutClock(true), new Command.HoldWind(90, 0), new Command.Engage(target.Id, false));
            world.Step(new Command.Fire(target.Id));
            for (var tick = 0; tick < 180 && world.Balls.Count > 0; tick++)
            {
                cannon.MoveTo(origin, 0, 0);
                target.MoveTo(targetAt, 0, 0);
                world.Step();
            }
            return 1 - target.Hull;
        }
        var samples = Enumerable.Range(1, 8).Select(seed => (Landsman: DamageAt(Difficulty.Landsman, (ulong)seed),
            Normal: DamageAt(Difficulty.AbleSeaman, (ulong)seed))).ToArray();
        Require(samples.Count(p => p.Landsman > 0 && p.Normal > 0) >= 3, "Insufficient matched hull hits");
        Observe("NAV-124", "apprentice-hull-bonus", .03,
            samples.Where(pair => pair.Landsman > 0 && pair.Normal > 0).Average(pair => pair.Landsman - pair.Normal),
            "NAV-124 PC lowest difficulty adds three points of hull damage on unmarked targets. Seed-paired actual player fire at a stationary ordinary Sloop in Landsman and Able Seaman; forced hull-only outcome, isolates the offensive modifier.",
            0d, .001, "share");
    }
}
