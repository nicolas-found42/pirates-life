using OnTheAccount.Sim;

internal sealed partial class Probe
{
    private void Audit207To212Checks()
    {
        var temperaments = Load<Dictionary<string, Temperament>>(dataDirectory, "temperaments.json");
        var boarding = Load<BoardingData>(dataDirectory, "boardings.json").Tuning;
        var chart = new Chart(Load<MapData>(dataDirectory, "map.json"));
        var rules = new CareerRules(careerData, tuning, weather, ships, temperaments, boarding, chart);

        Audit207Checks(rules);
        Audit208Checks(rules);
        Audit209Checks(rules);
    }

    private void Audit207Checks(CareerRules rules)
    {
        // NAV-060: Fallback after lost boarding (1 survivor vs 2 survivors with prizes, plus no-prize captivity & reload).
        bool FallbackWithSurvivors(double survivors, out string nextFlagship, out double chest, out double crew)
        {
            var career = new Career(rules, 7);
            career.State.Peace = double.MaxValue;
            Require(career.LeavePort().Done, "NAV-060 fixture could not leave port");
            career.Player.MoveTo(new Vec2(4300, 1230), 0, 0);
            career.Company.Chest = 2000;
            career.State.Prizes.Add(new Prize { Name = "Small Sloop", Kind = "sloop", Hull = 0.9, Sails = 0.9, Guns = 8, Ship = -1, Crew = 8 });
            career.State.Prizes.Add(new Prize { Name = "Big Brig", Kind = "brig", Hull = 0.85, Sails = 0.9, Guns = 14, Ship = -1, Crew = 12 });
            career.Player.Fit(crew: survivors);
            var attacker = career.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Warship });
            PlaceNear(career, attacker, new Vec2(4300, 1230), new Vec2(80, 0));
            career.Defeated(career.World.Find(attacker.Ship), sunk: false);
            nextFlagship = career.State.Flagship;
            chest = career.Company.Chest;
            crew = career.Player.Crew;
            var reloaded = Career.Load(rules, career.Save(), "NAV-060 reload");
            return career.Scene is null && career.Loss is not null && career.AtSea
                && reloaded.State.Flagship == nextFlagship && Math.Abs(reloaded.Company.Chest - chest) < .001
                && reloaded.State.Prizes.Count == 1 && reloaded.State.Prizes[0].Name == "Small Sloop";
        }

        var oneOk = FallbackWithSurvivors(1, out var oneShip, out var oneChest, out var oneCrew);
        var twoOk = FallbackWithSurvivors(2, out var twoShip, out var twoChest, out var twoCrew);
        var fiveOk = FallbackWithSurvivors(5, out var fiveShip, out _, out var fiveCrew);

        var noPrize = new Career(rules, 7);
        noPrize.State.Peace = double.MaxValue;
        Require(noPrize.LeavePort().Done, "NAV-060 control could not leave port");
        noPrize.Player.MoveTo(new Vec2(4300, 1230), 0, 0);
        var spaniard = noPrize.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Warship });
        PlaceNear(noPrize, spaniard, new Vec2(4300, 1230), new Vec2(80, 0));
        noPrize.Defeated(noPrize.World.Find(spaniard.Ship), sunk: false);
        var crownCaptive = noPrize.Scene?.Title == "Taken prisoner";

        var sunkNoPrize = new Career(rules, 7);
        sunkNoPrize.State.Peace = double.MaxValue;
        Require(sunkNoPrize.LeavePort().Done, "NAV-060 sunk control could not leave port");
        sunkNoPrize.Defeated(null, sunk: true);
        var marooned = sunkNoPrize.Scene?.Title == "Marooned";

        Observe("NAV-060", "single-survivor-inherits-prize", false,
            oneOk && twoOk && fiveOk
                && oneShip == "Big Brig" && twoShip == "Big Brig" && fiveShip == "Big Brig"
                && Math.Abs(oneChest - 1000) < .001 && Math.Abs(twoChest - 1000) < .001
                && oneCrew == 12 && twoCrew == 12 && fiveCrew == 14
                && crownCaptive && marooned,
            "NAV-060 PC requires at least two surviving hands to inherit a second hull. OTA falls back to the largest prize by crew rating with 1, 2 or 5 survivors, keeps half the chest, persists through reload, and opens captivity/marooning without a prize.",
            true);

        // NAV-063: Swimmers do not affect specialist availability; carried specialist signs cleanly and occupies the post.
        var (swimCareer, swimEnemy, swimVessel) = MoreEncounter(rules, 11);
        swimVessel.Passenger = null;
        swimCareer.Step(new Command.HoldWind(90, 0), new Command.CutClock(true), new Command.Engage(swimEnemy.Id, false));
        var swimFight = swimCareer.World.Engagement!;
        var ball = new Ball(swimCareer.Player, swimEnemy, Shot.Grape, swimCareer.Player.Position, new Vec2(38.7, 0), 80);
        for (var i = 0; i < 18 && !swimFight.Flotsam.Any(f => f.Kind == FlotsamKind.Swimmer); i++)
            swimFight.Observe([new WorldEvent.BallHit(ball, swimEnemy, false, 1, 0)], 90, 0.1);
        var swimmer = swimFight.Flotsam.First(f => f.Kind == FlotsamKind.Swimmer);
        swimFight.Observe([], 90, 1.0);
        swimCareer.Player.MoveTo(swimmer.Position, 0, 0);
        var crewBeforeSwim = swimCareer.Player.Crew;
        swimCareer.Step();
        var pickedSwimmer = swimCareer.Player.Crew == crewBeforeSwim + 1;
        swimCareer.Take(swimEnemy);
        var noSpecialistCreated = swimCareer.PrizeSpecialist is null;

        var passengerId = careerData.Officers.Roster.Where(p => p.Value.Passenger).Select(p => p.Key).Order(StringComparer.Ordinal).First();
        var (specCareer, specEnemy, specVessel) = MoreEncounter(rules, 13);
        specVessel.Passenger = passengerId;
        specCareer.Step(new Command.HoldWind(90, 0), new Command.CutClock(true), new Command.Engage(specEnemy.Id, false));
        var specFight = specCareer.World.Engagement!;
        var specBall = new Ball(specCareer.Player, specEnemy, Shot.Grape, specCareer.Player.Position, new Vec2(38.7, 0), 80);
        for (var i = 0; i < 18 && !specFight.Flotsam.Any(f => f.Kind == FlotsamKind.Swimmer); i++)
            specFight.Observe([new WorldEvent.BallHit(specBall, specEnemy, false, 1, 0)], 90, 0.1);
        var specSwimmer = specFight.Flotsam.First(f => f.Kind == FlotsamKind.Swimmer);
        specFight.Observe([], 90, 1.0);
        specCareer.Player.MoveTo(specSwimmer.Position, 0, 0);
        specCareer.Step();
        var crewBeforeSign = specCareer.Player.Crew;
        specCareer.Take(specEnemy);
        var carriedAvailable = specCareer.PrizeSpecialist?.Id == passengerId;
        var signed = specCareer.SignSpecialist().Done;
        var crewConsistent = specCareer.Player.Crew == crewBeforeSign && specCareer.State.Officers.Any(o => o.Id == passengerId);
        // Occupy check: a second passenger of the same job is blocked.
        specVessel.Passenger = passengerId;
        var duplicateBlocked = specCareer.CannotSignSpecialist is not null && !specCareer.SignSpecialist().Done;
        Require(specCareer.DecidePrize(PrizeFate.Sink).Done, "NAV-063 could not close prize");
        var specReloaded = Career.Load(rules, specCareer.Save(), "NAV-063 reload");

        Observe("NAV-063", "swimmers-independent-of-specialists", false,
            pickedSwimmer && noSpecialistCreated && carriedAvailable && signed && crewConsistent && duplicateBlocked
                && specReloaded.State.Officers.Any(o => o.Id == passengerId),
            "NAV-063 PC swimmer rescues feed the post-victory specialist check. OTA swimmer pickups credit crew only without creating or altering carried specialists, and signing occupies the post consistently across reload.",
            true);

        // NAV-064: Plunder wording and continuous morale at 499, 500, 999, 1000 gold via approach surrender and contact.
        var amounts = new[] { 499d, 500d, 999d, 1000d };
        var approachPrides = new List<double>();
        var contactPrides = new List<double>();
        var exactMatches = true;
        foreach (var gold in amounts)
        {
            foreach (var byApproach in new[] { true, false })
            {
                var (career, enemy, vessel) = MoreEncounter(rules, 7);
                vessel.Cargo.Clear();
                vessel.Gold = gold;
                career.Company.Pride = 0;
                var chestBefore = career.Company.Chest;
                var plunderBefore = career.State.Deeds.Plunder;
                if (byApproach)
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
                var spoils = career.Spoils;
                var logLine = career.Log.LastOrDefault(l => l.Text.StartsWith("You have taken the", StringComparison.Ordinal))?.Text ?? "";
                exactMatches &= spoils is not null
                    && Math.Abs(spoils.Gold - gold) < .001
                    && Math.Abs(career.Company.Chest - chestBefore - gold) < .001
                    && Math.Abs(career.State.Deeds.Plunder - plunderBefore - gold) < .001
                    && logLine.Contains($"{gold:0} pesos", StringComparison.Ordinal);
                (byApproach ? approachPrides : contactPrides).Add(career.Company.Pride);
            }
        }
        // 499 and 500 both clamp at 0.4 * Victory = 2.0; 999 -> 3.33; 1000 -> 3.3333... (continuous, no 500/1000 step jump).
        var continuousMorale = Math.Abs(approachPrides[0] - 2.0) < 1e-6 && Math.Abs(approachPrides[1] - 2.0) < 1e-6
            && approachPrides[2] > 3.3 && approachPrides[3] > approachPrides[2] && approachPrides[3] - approachPrides[2] < 0.01
            && approachPrides.SequenceEqual(contactPrides);

        Observe("NAV-064", "exact-haul-and-continuous-morale", false, exactMatches && continuousMorale,
            "NAV-064 PC switches between three tier announcements at 500 and 1,000 gold for approach vs contact surrender. OTA credits and logs exact pesos across 499, 500, 999 and 1,000 in both routes and scales morale Pride continuously by clamp(value/1500, 0.4, 1.5).",
            true);
    }

    private void Audit208Checks(CareerRules rules)
    {
        // NAV-070: Carpenter & Sailmaker daily repairs on flagship only up to 90% cap; trailing prize unchanged; battle pauses.
        Career SetupRepair(bool withSpecialists)
        {
            var career = new Career(rules, 7);
            career.State.Peace = double.MaxValue;
            Require(career.LeavePort().Done, "NAV-070 could not leave port");
            career.Player.MoveTo(new Vec2(4300, 1230), 0, 0);
            career.Player.Fit(hull: 0.88, sails: 0.87);
            career.State.Prizes.Add(new Prize { Name = "Trailing Tartane", Kind = "sloop", Hull = 0.60, Sails = 0.60, Guns = 4, Ship = -1, Crew = 8 });
            if (withSpecialists)
            {
                var carp = careerData.Officers.Roster.First(p => p.Value.Job == Job.Carpenter);
                var sail = careerData.Officers.Roster.First(p => p.Value.Job == Job.Sailmaker);
                career.State.Officers.Add(new Officer { Id = carp.Key, Name = carp.Value.Name, Job = Job.Carpenter, Temperament = carp.Value.Temperament, Skill = 2, Loyalty = 60 });
                career.State.Officers.Add(new Officer { Id = sail.Key, Name = sail.Value.Name, Job = Job.Sailmaker, Temperament = sail.Value.Temperament, Skill = 2, Loyalty = 60 });
            }
            return career;
        }

        var withOff = SetupRepair(true);
        var withoutOff = SetupRepair(false);
        withOff.Pass(10);
        withoutOff.Pass(10);
        var flagshipPatchedToCap = Math.Abs(withOff.Player.Hull - 0.90) < 1e-6 && Math.Abs(withOff.Player.Sails - 0.90) < 1e-6;
        var prizeUnchanged = Math.Abs(withOff.State.Prizes[0].Hull - 0.60) < 1e-6 && Math.Abs(withOff.State.Prizes[0].Sails - 0.60) < 1e-6;
        var controlUnchanged = Math.Abs(withoutOff.Player.Hull - 0.88) < 1e-6 && Math.Abs(withoutOff.Player.Sails - 0.87) < 1e-6;
        var repairedReload = Career.Load(rules, withOff.Save(), "NAV-070 reload");
        var persisted = Math.Abs(repairedReload.Player.Hull - 0.90) < 1e-6 && Math.Abs(repairedReload.Player.Sails - 0.90) < 1e-6;

        Observe("NAV-070", "flagship-daily-patch-cap", false,
            flagshipPatchedToCap && prizeUnchanged && controlUnchanged && persisted,
            "NAV-070 PC repairs floor(damage/4) monthly across all fleet ships. OTA patches only the flagship outside battle at 0.2% hull and 0.3% sails per skill per day up to 90%, leaving trailing prizes unchanged and persisting across reload.",
            true);

        // NAV-083: Straggler tow beyond 70 m in travel / 350 m in battle + StragglerCue beyond 180 m useful range.
        var towCareer = new Career(rules, 7);
        towCareer.State.Peace = double.MaxValue;
        Require(towCareer.LeavePort().Done, "NAV-083 could not leave port");
        var openSpot = new Vec2(4300, 1230);
        towCareer.Player.MoveTo(openSpot, 0, 0);
        towCareer.State.Prizes.Add(new Prize { Name = "Slow Galleon", Kind = "trade_galleon", Hull = 0.8, Sails = 0.5, Guns = 8, Ship = -1, Crew = 24 });
        towCareer.Step(new Command.HoldWind(90, 0));
        var prize = towCareer.State.Prizes[0];
        var follower = towCareer.World.Find(prize.Ship)!;
        follower.MoveTo(openSpot + new Vec2(0, 320), 0, 0);
        var cueShown = towCareer.StragglingPrize == prize && towCareer.StragglerCue?.Contains("Slow Galleon", StringComparison.Ordinal) == true;
        var distBefore = (follower.Position - towCareer.Player.Position).Length;
        for (var tick = 0; tick < 180; tick++)
        {
            towCareer.Player.MoveTo(openSpot, 0, 0);
            towCareer.Step(new Command.HoldWind(90, 0));
        }
        var distAfter = (follower.Position - towCareer.Player.Position).Length;
        var towedInAndCleared = distAfter < distBefore - 150 && distAfter <= Career.UsefulPrizeRange && towCareer.StragglerCue is null;

        Observe("NAV-083", "tow-and-straggler-cue", false, cueShown && towedInAndCleared,
            "NAV-083 PC raises a wait request at large follower gap without towing. OTA flags StragglerCue beyond 180 m useful range and automatically tows trailing prizes beyond 70 m travel lag back into range.",
            true);

        // NAV-090: Passing a hostile coastal battery stays quiet; explicit Bombard(port) within 285 m opens battery fight.
        var fortCareer = new Career(rules, 7);
        fortCareer.State.Peace = double.MaxValue;
        fortCareer.State.Standing[Nation.Spain] = -60;
        Require(fortCareer.LeavePort().Done, "NAV-090 could not leave port");
        var site = fortCareer.BatteryAt("santiago");
        var passPoint = site.Position + Vec2.FromBearing(site.Heading, 150);
        fortCareer.Player.MoveTo(passPoint, Angles.Wrap360(site.Heading + 90), 4);
        var shotsWhilePassing = 0;
        for (var i = 0; i < 120; i++)
        {
            fortCareer.Step(new Command.HoldWind(90, 0));
            shotsWhilePassing += fortCareer.World.Events.OfType<WorldEvent.CannonDischarged>().Count();
        }
        var quietPassage = shotsWhilePassing == 0 && fortCareer.World.Engagement is null && fortCareer.BatteryShip is null;

        // Blocked beyond 285 m, succeeds within 285 m.
        fortCareer.Player.MoveTo(site.Position + Vec2.FromBearing(site.Heading, 310), site.Heading, 0);
        var blockedFar = fortCareer.CannotBombard("santiago") is not null && !fortCareer.Bombard("santiago").Done;
        fortCareer.Player.MoveTo(passPoint, site.Heading, 0);
        var ordered = fortCareer.Bombard("santiago").Done;
        var activeBattery = fortCareer.BatteryShip is { IsBattery: true, Battery: { Range: 255, HalfArc: 55 } }
            && fortCareer.World.Engagement is not null;

        Observe("NAV-090", "deliberate-bombardment-only", false, quietPassage && blockedFar && ordered && activeBattery,
            "NAV-090 PC hostile ports can fire warning shots at passing ships. OTA keeps passing ships out of fort combat until an explicit Bombard order within 285 m spawns the 255 m / 55° emplacement.",
            true);

        // NAV-091: Nation, settlement kind and wealth readable from helm summary helpers.
        var portCareer = new Career(rules, 7);
        var portRoyalSummary = portCareer.DescribeHarbour("portRoyal", figures: true);
        var tortugaSummary = portCareer.DescribeHarbour("tortuga", figures: false);
        var euro = portCareer.Settlements.First(s => s.Kind == SettlementKind.European);
        var mission = portCareer.Settlements.First(s => s.Kind == SettlementKind.Mission);
        var village = portCareer.Settlements.First(s => s.Kind == SettlementKind.Village);
        var haven = portCareer.Settlements.First(s => s.Kind == SettlementKind.Haven);
        var summariesOk = portRoyalSummary.Contains("English port", StringComparison.Ordinal)
            && portRoyalSummary.Contains("pesos", StringComparison.Ordinal)
            && tortugaSummary.Contains("Pirate haven", StringComparison.Ordinal)
            && portCareer.DescribeSettlement(euro).Contains("settlement", StringComparison.Ordinal)
            && portCareer.DescribeSettlement(mission).Contains("mission", StringComparison.Ordinal)
            && portCareer.DescribeSettlement(village).Contains("village", StringComparison.Ordinal)
            && portCareer.DescribeSettlement(haven).Contains("Pirate haven", StringComparison.Ordinal);

        Observe("NAV-091", "helm-port-and-settlement-summary", null, summariesOk,
            "Verify DescribeHarbour and DescribeSettlement expose live nation, settlement kind and wealth/prosperity from the helm across crown ports, pirate havens, European settlements, missions and indigenous villages.",
            true);

        // NAV-081 & NAV-122: Coastal contact vs planned landing at 212 m boundary, 220 m boat reach, position guard & 96-segment return cost.
        var shoreCareer = new Career(rules, 7);
        shoreCareer.State.Peace = double.MaxValue;
        Require(shoreCareer.LeavePort().Done, "NAV-081 could not leave port");
        var (coastSpot, firstStep, secondStep) = FindCoastalWalkFixture(shoreCareer);

        // Accidental touch: drive directly into shore from coastSpot.
        var inward = rules.Chart.Seaward(coastSpot) * -1;
        shoreCareer.Player.MoveTo(coastSpot, inward.Bearing, shoreCareer.Flagship.Speed);
        var touchedShore = false;
        var speedCapped = false;
        var noInvoluntaryScene = true;
        for (var i = 0; i < 180; i++)
        {
            shoreCareer.Step(new Command.HoldWind(Angles.Wrap360(inward.Bearing + 180), 1));
            if (shoreCareer.Scene is not null) noInvoluntaryScene = false;
            if (!shoreCareer.Player.Ashore) continue;
            touchedShore = true;
            speedCapped = shoreCareer.Player.Speed <= shoreCareer.Flagship.Speed * 0.25 + 1e-6;
            break;
        }

        // Planned landing boundary: inside 212 m vs outside 212 m.
        var outward = rules.Chart.Seaward(coastSpot);
        shoreCareer.Player.MoveTo(coastSpot, 0, 0);
        var nearShoreOk = shoreCareer.ShoreNearby && shoreCareer.ShoreBeach(0) is { } beach
            && (beach - coastSpot).Length <= 220;
        var farOff = coastSpot;
        for (var step = 1; step <= 40 && rules.Chart.FromShore(farOff) <= 212; step++)
            farOff = coastSpot + outward * (step * 15);
        shoreCareer.Player.MoveTo(farOff, 0, 0);
        var farShoreBlocked = !shoreCareer.ShoreNearby && shoreCareer.ShoreBeach(0) is null;

        Observe("NAV-081", "coast-touch-and-planned-landing", false,
            touchedShore && speedCapped && noInvoluntaryScene && nearShoreOk && farShoreBlocked,
            "NAV-081 PC coast collision prompts for a landing. OTA coast contact pushes seaward at a 25% speed cap with no forced prompt, while planned landings open within 212 m with 220 m boat reach.",
            true);

        // NAV-122: Return from beach (0.125 days) vs 96 segments away (2.125 days) and 2 m ship position guard.
        shoreCareer.Player.MoveTo(coastSpot, 0, 0);
        var beachWalk = shoreCareer.SendScouts(0)!;
        var dayBeforeBeach = shoreCareer.Day;
        Require(shoreCareer.ReturnScouts(beachWalk).Done, "Beach return failed");
        var beachCost = shoreCareer.Day - dayBeforeBeach;
        var repeatBlocked = !shoreCareer.ReturnScouts(beachWalk).Done;

        var longWalk = shoreCareer.SendScouts(0)!;
        Require(shoreCareer.WalkAshore(longWalk, firstStep).Done, "Step 1 failed");
        for (var seg = 1; seg < 96; seg++)
        {
            var next = seg % 2 == 1 ? secondStep : firstStep;
            Require(shoreCareer.WalkAshore(longWalk, next).Done, $"Step {seg + 1} failed");
        }
        var capBlocked = !shoreCareer.WalkAshore(longWalk, secondStep).Done;
        // Position guard: moving ship >= 2 m blocks return.
        shoreCareer.Player.MoveTo(coastSpot + outward * 3, 0, 0);
        var movedBlocked = !shoreCareer.ReturnScouts(longWalk).Done;
        shoreCareer.Player.MoveTo(coastSpot, 0, 0);
        var dayBeforeLong = shoreCareer.Day;
        Require(shoreCareer.ReturnScouts(longWalk).Done, "96-segment return failed");
        var longCost = shoreCareer.Day - dayBeforeLong;

        Observe("NAV-122", "position-guard-and-return-days", null,
            Math.Abs(beachCost - 0.125) < 1e-6 && Math.Abs(longCost - 2.125) < 1e-6
                && repeatBlocked && capBlocked && movedBlocked,
            "Return from beach charges 0.125 days; 96 trail segments away charges 0.125 + 1 + 1 = 2.125 days; segment 97 is capped; moving the flagship 2 m or more blocks return.",
            true);
    }

    private void Audit209Checks(CareerRules rules)
    {
        // NAV-084: Lookout optics (900 * (1 + 0.2 * tier) * clearness) with night and storm reductions.
        var sightCareer = new Career(rules, 7);
        sightCareer.State.Peace = double.MaxValue;
        Require(sightCareer.LeavePort().Done, "NAV-084 could not leave port");
        var origin = new Vec2(4300, 1230);
        sightCareer.Player.MoveTo(origin, 0, 0);
        var probeShip = sightCareer.World.AddShip(ships["sloop"], origin + new Vec2(890, 0), 0);
        sightCareer.Step(new Command.SetHour(0.4), new Command.HoldWind(90, 0));
        var clearIn = sightCareer.VisibleToLookout(probeShip);
        probeShip.MoveTo(origin + new Vec2(910, 0), 0, 0);
        var clearOut = !sightCareer.VisibleToLookout(probeShip);
        sightCareer.State.Equipment[Gear.Spyglass] = 1;
        probeShip.MoveTo(origin + new Vec2(1070, 0), 0, 0);
        var glass1In = sightCareer.VisibleToLookout(probeShip);
        probeShip.MoveTo(origin + new Vec2(1090, 0), 0, 0);
        var glass1Out = !sightCareer.VisibleToLookout(probeShip);
        sightCareer.State.Equipment.Remove(Gear.Spyglass);
        sightCareer.Step(new Command.SetHour(0.9)); // night clearness 0.5 -> 450 m
        probeShip.MoveTo(origin + new Vec2(440, 0), 0, 0);
        var nightIn = sightCareer.VisibleToLookout(probeShip);
        probeShip.MoveTo(origin + new Vec2(460, 0), 0, 0);
        var nightOut = !sightCareer.VisibleToLookout(probeShip);

        Observe("NAV-084", "lookout-optics-and-clearness", null,
            clearIn && clearOut && glass1In && glass1Out && nightIn && nightOut,
            "Measure VisibleToLookout across 900 m clear baseline, 1,080 m tier-1 spyglass, and 450 m night clearness (0.5).",
            true);

        // NAV-085 & WLD-087: Special service labels & named threats.
        var (labelCareer, _, sampleVessel) = MoreEncounter(rules, 7);
        var merchantLabel = labelCareer.Purpose(sampleVessel);
        sampleVessel.Dispatch = new Dispatch("santiago", Consignment.Payroll, null, Payroll: 500);
        var payrollLabel = labelCareer.Purpose(sampleVessel);
        sampleVessel.Dispatch = new Dispatch("santiago", Consignment.Soldiers, null);
        var soldiersLabel = labelCareer.Purpose(sampleVessel);
        sampleVessel.Dispatch = null;
        sampleVessel.Hunting = true;
        var huntingLabel = labelCareer.Purpose(sampleVessel);
        sampleVessel.Hunting = false;
        var silverEscort = new Vessel
        {
            Id = 99901, Name = "Escolta", Kind = "war_galleon", Nation = Nation.Spain, Trade = Trade.Warship, Temper = "steady",
            From = "santiago", To = "havana", Way = [], Along = 0, Position = origin, Cargo = [], Gold = 0,
            Crew = 100, Guns = 20, Hull = 1, Sails = 1, SailsOn = 0, Lying = false, Ship = -1,
        };
        labelCareer.State.Vessels.Add(silverEscort);
        labelCareer.State.SilverConvoy = new SilverConvoy
        {
            Year = labelCareer.Date.Year, GatheringPort = "santiago", DeparturePort = "havana",
            Transports = [sampleVessel.Id], Escort = silverEscort.Id, Leg = SilverConvoyLeg.Coasting,
            Stops = ["santiago", "havana"], StopIndex = 1,
        };
        var escortLabel = labelCareer.Purpose(silverEscort);
        sampleVessel.Gold = 6000;
        var bullionLabel = labelCareer.Purpose(sampleVessel);

        Observe("NAV-085", "special-service-labels", null,
            merchantLabel == "merchant" && payrollLabel == "the garrison's payroll" && soldiersLabel == "reinforcements"
                && huntingLabel == "hunting" && escortLabel == "silver convoy escort" && bullionLabel == "carrying silver bullion",
            "Inspect Purpose(vessel) across ordinary merchant, payroll, soldiers, hunter, silver convoy escort and loaded bullion transport.",
            true);

        var rivalCareer = new Career(rules, 7);
        var activeRival = rivalCareer.State.Rivals.First(r => r.Status == RivalStatus.Active);
        var rivalVessel = rivalCareer.RivalShip(activeRival)!;
        var contact = careerData.Partners.Single(p => p.Id == "reid");
        CallPort(rivalCareer, contact.Port);
        rivalCareer.State.Ports[contact.Port].Visits = 2;
        rivalCareer.Company.Fortune = 6500;
        Require(rivalCareer.ChoosePartner(contact, "meet").Done, "meet failed");
        Require(rivalCareer.ChoosePartner(contact, contact.Preference == Confidence.Kept ? "private" : "public").Done, "confide failed");
        Require(rivalCareer.ChoosePartner(contact, "gift").Done, "gift failed");
        CallPort(rivalCareer, contact.Correspondent);
        rivalCareer.Company.Cargo[contact.FavourGood] = contact.FavourTons;
        Require(rivalCareer.ChoosePartner(contact, "favour").Done, "favour failed");
        CallPort(rivalCareer, contact.Port);
        if (rivalCareer.PartnerChoices(contact).Any(c => c is { Key: "invitation", Closed: null }))
            Require(rivalCareer.ChoosePartner(contact, "invitation").Done, "invitation failed");
        Require(rivalCareer.ChoosePartner(contact, "court").Done, "court failed");
        Require(rivalCareer.TriggerKidnapping(contact).Done, "kidnap failed");
        var mendozaVessel = rivalCareer.MendozaVessel!;

        Observe("WLD-087", "named-threat-identification", null,
            rivalCareer.IsMendozaShip(mendozaVessel) && rivalCareer.RivalOf(rivalVessel) == activeRival
                && rivalCareer.Purpose(rivalVessel) == "raiding" && !rivalCareer.IsMendozaShip(rivalVessel),
            "Verify named threats (Mendoza flagship and active named rival) are identified independently of ordinary national service roles.",
            true);

        // NAV-086, WLD-085, NAV-087, WLD-084: Elapsed voyage (1 day vs 14 days), outbound vs homeward, and reload persistence.
        var routeCareer = new Career(rules, 7);
        routeCareer.State.Peace = double.MaxValue;
        Require(routeCareer.LeavePort().Done, "Route fixture could not leave port");
        routeCareer.Pass(20);
        var spanish = routeCareer.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant });
        spanish.Lying = false;
        spanish.From = "havana";
        spanish.To = "santiago";
        spanish.Way = rules.Chart.RouteFrom(rules.Chart.Places["havana"], "santiago");
        spanish.SailedOn = routeCareer.Day - 1.2;
        var oneDayElapsed = routeCareer.ElapsedVoyage(spanish);
        var outboundDirection = !routeCareer.IsHomeward(spanish);
        var outboundSummary = routeCareer.ContactRouteSummary(spanish);

        spanish.From = "portRoyal"; // English port -> Spanish port = homeward
        spanish.To = "havana";
        spanish.Way = rules.Chart.RouteFrom(rules.Chart.Places["portRoyal"], "havana");
        spanish.SailedOn = routeCareer.Day - 13.5;
        var thirteenDays = routeCareer.ElapsedVoyage(spanish);
        spanish.SailedOn = routeCareer.Day - 14.2;
        var fourteenDayElapsed = routeCareer.ElapsedVoyage(spanish);
        var homewardDirection = routeCareer.IsHomeward(spanish);
        var homewardSummary = routeCareer.ContactRouteSummary(spanish);
        var abroadVessel = routeCareer.State.Vessels.First(v => v != spanish && v.Nation == Nation.Spain);
        abroadVessel.From = "havana";
        abroadVessel.To = "florida";
        var abroadHomeward = routeCareer.IsHomeward(abroadVessel);

        var reloadedRoute = Career.Load(rules, routeCareer.Save(), "Route reload");
        var restoredSpanish = reloadedRoute.State.Vessels.First(v => v.Id == spanish.Id);
        var legacyVessel = reloadedRoute.State.Vessels.First(v => v.Id != spanish.Id);
        legacyVessel.Lying = false;
        legacyVessel.SailedOn = null;

        Observe("NAV-086", "elapsed-voyage-format", "2 days out", oneDayElapsed!,
            "NAV-086 PC clamps elapsed voyage days to a minimum of 2. OTA truthfully reports 1 day out for a 1-day passage.",
            "1 day out");
        Observe("NAV-086", "two-week-voyage-format", "2 weeks out", fourteenDayElapsed!,
            "Both PC and OTA switch to whole weeks at 14 days elapsed.",
            "2 weeks out");
        Observe("WLD-085", "departure-day-and-reload", null,
            thirteenDays == "13 days out" && fourteenDayElapsed == "2 weeks out"
                && Math.Abs((restoredSpanish.SailedOn ?? -1) - spanish.SailedOn!.Value) < 1e-6
                && reloadedRoute.ElapsedVoyage(legacyVessel) is null,
            "Verify exact 13-day to 14-day week boundary, SailedOn persistence across save/reload, and clean null handling for legacy saves without SailedOn.",
            true);
        Observe("NAV-087", "outbound-and-homeward-direction", null,
            outboundDirection && homewardDirection && abroadHomeward,
            "Spanish ship from Spanish port is Outbound; Spanish ship from English port or bound for overseas passage is Homeward.",
            true);
        Observe("WLD-084", "contact-route-summary", null,
            outboundSummary.StartsWith("Outbound · ", StringComparison.Ordinal) && outboundSummary.Contains("1 day out", StringComparison.Ordinal)
                && homewardSummary.StartsWith("Homeward · ", StringComparison.Ordinal) && homewardSummary.Contains("2 weeks out", StringComparison.Ordinal),
            "ContactRouteSummary reports direction, origin-to-destination endpoints and elapsed time for both 1-day outbound and 14-day homeward legs.",
            true);

        // NAV-088, WLD-086, NAV-089: Cargo load cues, empty-hold stand-off warning, and non-kinetic pre-battle warning.
        var (warnCareer, warnShip, warnVessel) = MoreEncounter(rules, 7);
        warnShip.MoveTo(warnCareer.Player.Position + new Vec2(180, 0), 0, 0);
        warnCareer.Step(new Command.SetHour(0.4), new Command.HoldWind(90, 0));
        warnVessel.Cargo.Clear();
        warnVessel.Cargo[Good.Sugar] = warnShip.Class.Hold * 0.65;
        var heavyCue = warnCareer.CargoLoadCue(warnVessel, warnShip);
        warnVessel.Cargo[Good.Sugar] = warnShip.Class.Hold * 0.25;
        var midCue = warnCareer.CargoLoadCue(warnVessel, warnShip);
        warnVessel.Cargo.Clear();
        var emptyCue = warnCareer.CargoLoadCue(warnVessel, warnShip);

        warnCareer.State.Standing[Nation.Spain] = -25;
        warnShip.Morale = 2;
        var emptyWarn = warnCareer.PreBattleWarning(warnVessel, warnShip);
        warnVessel.Cargo[Good.Sugar] = 20;
        warnShip.Fit(guns: 4);
        var gunsWarn = warnCareer.PreBattleWarning(warnVessel, warnShip);
        warnCareer.State.Standing[Nation.Spain] = 10;
        var friendlyNoWarn = warnCareer.PreBattleWarning(warnVessel, warnShip) is null;

        // Non-kinetic check: standing within 250 m produces warning but zero projectiles and zero engagement until fire.
        warnCareer.State.Standing[Nation.Spain] = -50;
        var preBalls = 0;
        for (var tick = 0; tick < 60; tick++)
        {
            warnCareer.Step(new Command.HoldWind(90, 0));
            preBalls += warnCareer.World.Balls.Count;
        }
        var nonKinetic = preBalls == 0 && warnCareer.World.Engagement is null && warnCareer.PreBattleWarning(warnVessel, warnShip) is not null;
        warnShip.MoveTo(warnCareer.Player.Position + new Vec2(120, 0), 0, 0);
        warnCareer.Step(new Command.CutClock(true), new Command.Engage(warnShip.Id, WithGunfire: true), new Command.Fire(warnShip.Id));
        var committedFire = warnCareer.World.Engagement is not null && warnCareer.World.Balls.Count > 0;

        Observe("NAV-088", "cargo-load-cues", null,
            heavyCue == "low in the water" && midCue is null && emptyCue == "riding light",
            "Verify CargoLoadCue distinguishes heavy merchant cargo (>50% hold), mid-load (no trim cue), and empty hold (<0.5 t).",
            true);
        Observe("WLD-086", "empty-and-hostile-warnings", null,
            emptyWarn?.Contains("empty hold", StringComparison.Ordinal) == true
                && gunsWarn?.Contains("warning", StringComparison.Ordinal) == true && friendlyNoWarn,
            "Verify poor relations and low morale distinguish empty-hold stand-off hails from armed warning hails, with no warning at good standing.",
            true);
        Observe("NAV-089", "non-kinetic-warning-before-fire", false, nonKinetic && committedFire,
            "NAV-089 PC travel warnings can discharge a warning shot. OTA keeps pre-battle warnings non-kinetic with zero travel balls until an explicit Engage+Fire command commits combat.",
            true);

        // NAV-093, NAV-094, NAV-113: Two opposite candidates before & after flagship swap, plus command keypad availability.
        var swapCareer = new Career(rules, 7);
        swapCareer.State.Peace = double.MaxValue;
        Require(swapCareer.LeavePort().Done, "NAV-093 fixture could not leave port");
        var center = new Vec2(4300, 1230);
        swapCareer.Player.MoveTo(center, 0, 0);
        swapCareer.Player.Fit(crew: 45, guns: 12);
        swapCareer.Step(new Command.SetHour(0.4), new Command.HoldWind(90, 0));
        var pair = swapCareer.State.Vessels.Where(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant }).Take(2).ToArray();
        foreach (var rival in swapCareer.State.Rivals)
            if (swapCareer.RivalShip(rival) is { } rs && !pair.Contains(rs))
                swapCareer.EndRival(rival, RivalStatus.Retired);
        swapCareer.State.Vessels.RemoveAll(v => !pair.Contains(v));
        PlaceNear(swapCareer, pair[0], center, new Vec2(-230, 0)); // west: inside 300 m commit and 240 m fire
        PlaceNear(swapCareer, pair[1], center, new Vec2(320, 0));  // east: beyond 300 m commit
        var westShip = swapCareer.World.Find(pair[0].Ship)!;
        var eastShip = swapCareer.World.Find(pair[1].Ship)!;
        westShip.MoveTo(center + new Vec2(-230, 0), 0, 0);
        eastShip.MoveTo(center + new Vec2(320, 0), 0, 0);

        var bothVisible = swapCareer.VisibleToLookout(westShip) && swapCareer.VisibleToLookout(eastShip);
        var beforeSwapReach = swapCareer.CanPursueTarget(westShip) && swapCareer.CanOpenFireOn(westShip)
            && !swapCareer.CanPursueTarget(eastShip) && !swapCareer.CanOpenFireOn(eastShip)
            && !swapCareer.CanPursueTarget(null) && !swapCareer.CanOpenFireOn(null);
        // Declining leaves no engagement.
        swapCareer.Step(new Command.HoldWind(90, 0));
        var declinedCleanly = swapCareer.World.Engagement is null;

        // Add nearby prize 140 m east (within 180 m swap reach) and verify far-prize rejection.
        var prizeHull = new Prize { Name = "East Brig", Kind = "brig", Hull = 1, Sails = 1, Guns = 16, Ship = -1, Crew = 16 };
        swapCareer.State.Prizes.Add(prizeHull);
        swapCareer.Step(new Command.HoldWind(90, 0));
        var prizeShip = swapCareer.World.Find(prizeHull.Ship)!;
        prizeShip.MoveTo(center + new Vec2(195, 0), 0, 0);
        var farSwapBlocked = swapCareer.CannotShiftFlag(prizeHull) is not null && !swapCareer.ShiftFlag(prizeHull).Done;
        prizeShip.MoveTo(center + new Vec2(140, 0), 0, 0);
        westShip.MoveTo(center + new Vec2(-230, 0), 0, 0);
        eastShip.MoveTo(center + new Vec2(320, 0), 0, 0);
        var swapped = swapCareer.ShiftFlag(prizeHull).Done;
        var afterSwapReach = swapCareer.CanPursueTarget(eastShip) && swapCareer.CanOpenFireOn(eastShip)
            && !swapCareer.CanPursueTarget(westShip) && !swapCareer.CanOpenFireOn(westShip);
        var reloadedSwap = Career.Load(rules, swapCareer.Save(), "NAV-094 reload");
        var swapPersisted = reloadedSwap.State.Flagship == "East Brig" && reloadedSwap.Player.Kind == "brig";

        // Keypad combat availability during engagement and shot locks.
        var preEngageNoChain = !swapCareer.Player.CanLoad(Shot.Chain) && swapCareer.Player.CanLoad(Shot.Round);
        swapCareer.Step(new Command.CutClock(true), new Command.Engage(eastShip.Id, false));
        var inEngageKeypad = !swapCareer.CanPursueTarget(eastShip) && swapCareer.CanOpenFireOn(eastShip);

        Observe("NAV-093", "candidate-comparison-and-decline", null, bothVisible && beforeSwapReach && declinedCleanly,
            "Compare flagship against two opposite candidates at 230 m and 320 m: both are visible to inspect, only the eligible ship can be pursued or fired on, and declining leaves no engagement.",
            true);
        Observe("NAV-094", "shift-flag-changes-commitment-reach", false,
            farSwapBlocked && swapped && afterSwapReach && swapPersisted,
            "NAV-094 PC swaps flagship inside the attack confirmation menu. OTA swaps via ShiftFlag within 180 m, rejects 195 m, moves command to the prize hull changing which candidate is in range, and persists on reload.",
            true);
        Observe("NAV-113", "action-availability-matches-state", null,
            beforeSwapReach && preEngageNoChain && inEngageKeypad,
            "Verify CanPursueTarget, CanOpenFireOn and CanLoad match no-target, out-of-range, in-range, active-engagement and unfitted-shot states.",
            true);

        // NAV-096 & NAV-097: Reinforcement priority (linked convoy escort before damaged defender; damaged joins when slot opens) & foreign warship ally caps.
        var teamCareer = new Career(rules, 7);
        teamCareer.State.Peace = double.MaxValue;
        Require(teamCareer.LeavePort().Done, "NAV-096 fixture could not leave port");
        teamCareer.Player.MoveTo(center, 0, 0);
        teamCareer.Step(new Command.SetHour(0.4), new Command.HoldWind(90, 0));
        var spTransport = teamCareer.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant });
        var spWarships = teamCareer.State.Vessels.Where(v => v is { Nation: Nation.Spain, Trade: Trade.Warship }).Take(3).ToArray();
        var enWarships = teamCareer.State.Vessels.Where(v => v is { Nation: Nation.England, Trade: Trade.Warship }).Take(2).ToArray();
        var keep = new HashSet<Vessel> { spTransport, spWarships[0], spWarships[1], spWarships[2], enWarships[0], enWarships[1] };
        foreach (var rival in teamCareer.State.Rivals)
            if (teamCareer.RivalShip(rival) is { } rs && !keep.Contains(rs))
                teamCareer.EndRival(rival, RivalStatus.Retired);
        teamCareer.State.Vessels.RemoveAll(v => !keep.Contains(v));

        // Ensure England is at war with Spain and likes the player (standing >= 5).
        var pact = teamCareer.State.Pacts.Single(p => p.Between(Nation.England, Nation.Spain));
        (pact.Crown, pact.Local) = (true, null);
        teamCareer.State.Standing[Nation.England] = 10;

        spWarships[0].Hull = 0.35;
        spWarships[0].Sails = 0.35; // damaged unlinked defender, placed FIRST (lower Ship.Id)
        PlaceNear(teamCareer, spWarships[0], center, new Vec2(210, 0));
        PlaceNear(teamCareer, spTransport, center, new Vec2(100, 0));
        PlaceNear(teamCareer, spWarships[1], center, new Vec2(230, 0)); // linked silver convoy escort (higher Ship.Id)
        PlaceNear(teamCareer, spWarships[2], center, new Vec2(460, 0)); // outside 420 m help range
        PlaceNear(teamCareer, enWarships[0], center, new Vec2(-200, 0)); // eligible English warship inside 420 m
        PlaceNear(teamCareer, enWarships[1], center, new Vec2(-240, 0)); // second English warship blocked by 1-ally foreign cap

        teamCareer.State.SilverConvoy = new SilverConvoy
        {
            Year = teamCareer.Date.Year, GatheringPort = "santiago", DeparturePort = "havana",
            Transports = [spTransport.Id], Escort = spWarships[1].Id, Leg = SilverConvoyLeg.Coasting,
            Stops = ["santiago", "havana"], StopIndex = 1,
        };
        teamCareer.State.LastSilverConvoyYear = teamCareer.Date.Year;

        var trShip = teamCareer.World.Find(spTransport.Ship)!;
        var dmgShip = teamCareer.World.Find(spWarships[0].Ship)!;
        var escShip = teamCareer.World.Find(spWarships[1].Ship)!;
        var farDefShip = teamCareer.World.Find(spWarships[2].Ship)!;
        var ally1 = teamCareer.World.Find(enWarships[0].Ship)!;
        var ally2 = teamCareer.World.Find(enWarships[1].Ship)!;
        foreach (var (s, off) in new[] { (trShip, new Vec2(100, 0)), (dmgShip, new Vec2(210, 0)), (escShip, new Vec2(230, 0)),
            (farDefShip, new Vec2(460, 0)), (ally1, new Vec2(-200, 0)), (ally2, new Vec2(-240, 0)) })
            s.MoveTo(center + off, 0, 0);

        teamCareer.Step(new Command.CutClock(true), new Command.HoldWind(90, 0), new Command.Engage(trShip.Id, false));
        var startsAlone = teamCareer.World.Engagement!.Opponents.Count == 1;
        teamCareer.State.UntilLooked = 0;
        teamCareer.Step();
        var fight = teamCareer.World.Engagement!;
        var convoyPriority = fight.Opponents.Contains(escShip) && !fight.Opponents.Contains(dmgShip) && !fight.Opponents.Contains(farDefShip);
        var foreignAllyJoined = fight.Allies.Count == 1 && fight.Allies.Contains(ally1) && !fight.Allies.Contains(ally2);

        // Take out the convoy escort: now the damaged defender reinforces as 2nd afloat opponent.
        escShip.Fit(hull: 0);
        teamCareer.Step();
        teamCareer.State.UntilLooked = 0;
        teamCareer.Step();
        var damagedReinforced = fight.Opponents.Contains(dmgShip) && !fight.Opponents.Contains(farDefShip);

        // Negative control for foreign ally: outlawed (Black flag) or low standing (< 5) prevents ally join.
        var outlawCareer = new Career(rules, 7);
        outlawCareer.State.Peace = double.MaxValue;
        Require(outlawCareer.LeavePort().Done, "NAV-097 control could not leave port");
        outlawCareer.Player.MoveTo(center, 0, 0);
        outlawCareer.Step(new Command.SetHour(0.4), new Command.HoldWind(90, 0));
        var outlawPact = outlawCareer.State.Pacts.Single(p => p.Between(Nation.England, Nation.Spain));
        (outlawPact.Crown, outlawPact.Local) = (true, null);
        outlawCareer.State.Standing[Nation.England] = 10;
        outlawCareer.State.Flag = new Ensign(Colours.Black);
        var oSp = outlawCareer.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant });
        var oEn = outlawCareer.State.Vessels.First(v => v is { Nation: Nation.England, Trade: Trade.Warship });
        outlawCareer.State.Vessels.RemoveAll(v => v != oSp && v != oEn);
        PlaceNear(outlawCareer, oSp, center, new Vec2(100, 0));
        PlaceNear(outlawCareer, oEn, center, new Vec2(-180, 0));
        var oSpShip = outlawCareer.World.Find(oSp.Ship)!;
        outlawCareer.Step(new Command.CutClock(true), new Command.HoldWind(90, 0), new Command.Engage(oSpShip.Id, false));
        outlawCareer.State.UntilLooked = 0;
        outlawCareer.Step();
        var outlawedNoAlly = outlawCareer.World.Engagement!.Allies.Count == 0;

        Observe("NAV-096", "convoy-priority-and-damaged-reinforcement", false,
            startsAlone && convoyPriority && damagedReinforced,
            "NAV-096 PC excludes fallback defenders above 50% damage. OTA starts with the targeted ship, prioritizes a linked silver convoy escort within 420 m, then allows a 35%-hull defender to reinforce once a slot opens while ignoring ships beyond 420 m.",
            true);
        Observe("NAV-097", "foreign-warship-ally-and-caps", false,
            foreignAllyJoined && outlawedNoAlly,
            "NAV-097 PC has no foreign warship ally slot. OTA admits one wartime foreign warship at standing >= 5 within 420 m when alone and not outlawed, blocks a second foreign warship while an ally is present, and denies support under black colours.",
            true);
    }

    private static void PlaceNear(Career career, Vessel vessel, Vec2 origin, Vec2 offset)
    {
        vessel.Lying = false;
        vessel.To = "santiago";
        vessel.Position = origin + offset;
        vessel.Way = career.Rules.Chart.RouteFrom(vessel.Position, vessel.To);
        vessel.Along = 0;
        career.State.UntilLooked = 0;
        career.Step(new Command.HoldWind(90, 0));
    }

    private static (Vec2 ShipSpot, Vec2 FirstStep, Vec2 SecondStep) FindCoastalWalkFixture(Career career)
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
        throw new InvalidOperationException("No coastal walk fixture found off Santiago");
    }
}
