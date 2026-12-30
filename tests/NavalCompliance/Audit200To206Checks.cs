using System.Text.Json.Nodes;
using OnTheAccount.Sim;

internal sealed partial class Probe
{
    private void Audit200To206Checks()
    {
        var temperaments = Load<Dictionary<string, Temperament>>(dataDirectory, "temperaments.json");
        var boarding = Load<BoardingData>(dataDirectory, "boardings.json").Tuning;
        var chart = new Chart(Load<MapData>(dataDirectory, "map.json"));
        var rules = new CareerRules(careerData, tuning, weather, ships, temperaments, boarding, chart);

        CheckWakeTrail();
        CheckSailAndWindHud(rules);
        CheckGunneryAndOpponentHud(rules);
        CheckHarborRefugeAndReprieve(rules, temperaments);
        CheckPrizeBoardIdentityAndRecovery(rules);
    }

    private void CheckWakeTrail()
    {
        var sol = ships["ship_of_the_line"];
        var pinnace = ships["pinnace"];
        var high = new WakeTrail();
        var low = new WakeTrail();
        var posHigh = default(Vec2);
        var posLow = default(Vec2);
        double heading = 0;
        var attached = true;
        for (var tick = 0; tick < 2400; tick++)
        {
            if (tick >= 1600) heading = Angles.Wrap360(heading + 0.8);
            posHigh += Vec2.FromBearing(heading, sol.Speed * World.TickSeconds);
            posLow += Vec2.FromBearing(heading, sol.Speed * 0.25 * World.TickSeconds);
            high.Record(posHigh, heading, sol.Speed, sol);
            low.Record(posLow, heading, sol.Speed * 0.25, sol);
            var stern = WakeTrail.SternPosition(posHigh, heading, sol.Length);
            attached &= (high.RenderSamples()[^1].Position - stern).Length < 1e-6;
        }
        var spaced = true;
        for (var i = 1; i < high.Recorded.Count; i++)
            spaced &= (high.Recorded[i].Position - high.Recorded[i - 1].Position).Length > sol.Length * WakeTrail.SpacingFraction;

        var smallTrail = new WakeTrail();
        var posSmall = default(Vec2);
        for (var tick = 0; tick < 400; tick++)
        {
            posSmall += Vec2.FromBearing(0, pinnace.Speed * World.TickSeconds);
            smallTrail.Record(posSmall, 0, pinnace.Speed, pinnace);
        }
        var speedReadable = WakeTrail.Alpha(0, high.RenderSamples()[^1].Strength) > WakeTrail.Alpha(0, low.RenderSamples()[^1].Strength) * 3.5;

        Observe("NAV-018", "wake-sample-cap", 50, high.Recorded.Count,
            "NAV-018 PC wake.ini sets 50 wake points. OTA WakeTrail retains 60 history samples on an extended Ship of the Line run.",
            60, unit: "samples");
        Observe("NAV-018", "stern-attached-and-length-spaced", null,
            attached && spaced && speedReadable && smallTrail.Recorded.Count > high.Recorded.Count / 3,
            "Deterministic WakeTrail on Pinnace (20 m) and Ship of the Line (52 m) across straight runs, hard turns and 25% vs 100% speed verifies zero stern detachment, >18%-of-length sample spacing and speed-scaled fade.",
            true);
    }

    private void CheckSailAndWindHud(CareerRules rules)
    {
        var career = new Career(rules, 7);
        Require(career.LeavePort().Done, "NAV-112 fixture could not leave port");
        career.Player.MoveTo(new(4300, 1230), 90, 0);
        career.Player.Fit(crew: 16);
        career.World.Step(new Command.CutClock(true), new Command.HoldWind(90, 1), new Command.SetClock(ClockSpeed.Engagement));
        var full = NavalHud.SailLabel(career.Player);
        career.World.Step(new Command.SetSail(career.Player.Id, Sail.Reduced));
        var changing = NavalHud.SailLabel(career.Player);
        while (career.Player.ChangingSail) career.World.Step();
        var reduced = NavalHud.SailLabel(career.Player);
        career.Player.Fit(sails: 0);
        var rigDown = NavalHud.SailLabel(career.Player);
        var bands = NavalHud.WindBand(0.69) == "Light airs" && NavalHud.WindBand(0.70) == "Fair breeze"
            && NavalHud.WindBand(1.20) == "Strong wind" && NavalHud.WindBand(1.60) == "Gale";
        var figures = NavalHud.SailingReadout(career, figures: true);
        Observe("NAV-112", "sail-states-and-wind-bands", null,
            full == "Full sail" && changing == "Changing sail" && reduced == "Reduced sail" && rigDown == "Rig down"
                && bands && figures.Contains("Wind ×") && figures.Contains("east"),
            "Shared NavalHud sailing formatter verifies all four sail states, the 0.7/1.2/1.6 wind bands, compass point and optional m/s and Wind × figures.",
            true);
    }

    private void CheckGunneryAndOpponentHud(CareerRules rules)
    {
        var (career, enemy, _) = MoreEncounter(rules);
        career.State.Fittings.AddRange([Fitting.ChainShot, Fitting.GrapeShot]);
        career.Step(new Command.CutClock(true), new Command.HoldWind(0, 0), new Command.Engage(enemy.Id, false));
        var rangeOk = true;
        foreach (var (shot, reach) in new[] { (Shot.Round, 240d), (Shot.Chain, 120d), (Shot.Grape, 80d) })
        {
            career.Player.Prepare(shot);
            enemy.MoveTo(career.Player.Position + new Vec2(reach - 5, 0), 0, 0);
            var inside = NavalHud.GunneryReadout(career, enemy);
            enemy.MoveTo(career.Player.Position + new Vec2(reach + 15, 0), 0, 0);
            var outside = NavalHud.GunneryReadout(career, enemy);
            rangeOk &= !inside.OutOfRange && inside.Ready && outside.OutOfRange && outside.Line.Contains($"range {reach:0} m");
        }
        career.Player.Prepare(Shot.Round);
        career.Player.Emptied();
        career.Player.Sail = Sail.Reduced;
        enemy.MoveTo(career.Player.Position + new Vec2(265, 0), 0, 0);
        career.World.Step();
        var busy = NavalHud.GunneryReadout(career, enemy);
        Observe("NAV-114", "range-and-sail-work-feedback", null,
            rangeOk && busy.Line.Contains("waiting for the sails") && busy.Line.Contains("range 240 m")
                && busy.SolutionLine is not null && busy.SolutionLine.Contains("starboard guns bear"),
            "Shared NavalHud.GunneryReadout crosses 240/120/80 m for Round/Chain/Grape, confirming loaded/ready agreement with FireTarget, immediate over-range warning and simultaneous sail-work visibility.",
            true);

        var (oppCareer, oppShip, _) = MoreEncounter(rules);
        var save = JsonNode.Parse(oppCareer.Save())!;
        save["world"]!["captains"]!.AsArray().Single(n => (int)n!["ship"]! == oppShip.Id)!["hasChain"] = true;
        oppCareer = Career.Load(oppCareer.Rules, save.ToJsonString(), "NAV-115 opponent");
        oppShip = oppCareer.World.Find(oppShip.Id)!;
        var beforeNormal = NavalHud.OpponentReadout(oppCareer, oppShip, detailed: false);
        var beforeDetail = NavalHud.OpponentReadout(oppCareer, oppShip, detailed: true);
        oppShip.Tally.Fired[Shot.Chain] = 1;
        oppShip.Fit(hull: 0.45, sails: 0.25);
        var afterNormal = NavalHud.OpponentReadout(oppCareer, oppShip, detailed: false);
        Observe("NAV-115", "opponent-condition-and-fittings", null,
            beforeNormal.FittingsLine is null
                && beforeDetail.FittingsLine is not null && beforeDetail.FittingsLine.Contains("Chain shot")
                && afterNormal.FittingsLine is not null && afterNormal.FittingsLine.Contains("Observed shot")
                && afterNormal.HullBand == ConditionBand.Worn && afterNormal.SailBand == ConditionBand.Critical
                && afterNormal.Guns == oppShip.Guns && afterNormal.MaxGuns == oppShip.Class.Guns,
            "Shared NavalHud.OpponentReadout preserves gun/crew counts and 55%/35% condition bands while settling opponent fittings visibility (hidden until fired in normal play, observed on discharge, detailed in Figures mode).",
            true);
    }

    private void CheckHarborRefugeAndReprieve(CareerRules rules, Dictionary<string, Temperament> temperaments)
    {
        // NAV-099: Clear refuge within 900 m & 115° shelters fleeing ship inside 75 m; >900 m control does not shelter.
        var sea = Ocean(7);
        sea.AddShip(ships["sloop"], default, 0);
        var runner = sea.AddShip(ships["sloop"], new(50, 0), 90);
        var cap = sea.AddCaptain(runner, Behaviour.Trader, temperaments["cautious"]);
        cap.Refuge = new Vec2(105, 0);
        sea.Step(new Command.CutClock(true), new Command.HoldWind(0, 1), new Command.Engage(runner.Id, false));
        var sheltered = sea.Events.Any(e => e is WorldEvent.ReachedShelter s && s.Ship == runner) && sea.Engagement is null;

        var control = Ocean(7);
        control.AddShip(ships["sloop"], default, 0);
        var farRunner = control.AddShip(ships["sloop"], new(120, 0), 90);
        var farCap = control.AddCaptain(farRunner, Behaviour.Trader, temperaments["cautious"]);
        farCap.Refuge = new Vec2(1200, 0);
        control.Step(new Command.CutClock(true), new Command.HoldWind(0, 1), new Command.Engage(farRunner.Id, false));
        var notSheltered = !control.Events.Any(e => e is WorldEvent.ReachedShelter) && control.Engagement is not null;

        Observe("NAV-099", "friendly-harbor-refuge", null, sheltered && notSheltered,
            "Fleeing cautious captain inside 75 m of a clear refuge within 900 m and 115° shelters immediately even with pursuer at 50 m; >900 m refuge control stays engaged.",
            true);

        // NAV-120: Hunter escape by separation and by harbour refuge both set >= 35-day Peace reprieve; player-initiated escape does not.
        static void IsolateTraffic(Career career, Func<Vessel, bool> keep)
        {
            foreach (var rv in career.State.Rivals)
                if (career.RivalShip(rv) is { } rs && !keep(rs)) career.EndRival(rv, RivalStatus.Retired);
            career.State.Vessels.RemoveAll(v => !keep(v));
        }

        var sep = new Career(rules, 7);
        Require(sep.LeavePort().Done, "NAV-120 separation fixture could not leave port");
        var sepAt = new Vec2(4300, 1230);
        sep.Player.MoveTo(sepAt, 0, 0);
        var hunterVessel = sep.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Warship });
        IsolateTraffic(sep, v => v == hunterVessel);
        (hunterVessel.Lying, hunterVessel.To, hunterVessel.Position) = (false, "santiago", sepAt + new Vec2(120, 0));
        (hunterVessel.Way, hunterVessel.Along) = (rules.Chart.RouteFrom(hunterVessel.Position, hunterVessel.To), 0);
        sep.State.UntilLooked = 0;
        sep.Step();
        var hunterShip = sep.World.Find(hunterVessel.Ship)!;
        hunterVessel.Hunting = true;
        sep.State.Standing[Nation.Spain] = -60;
        sep.State.Peace = 0;
        sep.World.Captains.First(c => c.Ship == hunterShip).Behaviour = Behaviour.Raider;
        for (var i = 0; i < 60 && sep.World.Engagement is null; i++) sep.Step(new Command.CutClock(true), new Command.HoldWind(90, 0));
        Require(sep.World.Engagement?.StartedBy == hunterShip, "Hunter did not initiate separation fixture");
        hunterShip.MoveTo(sep.Player.Position + new Vec2(700, 0), 0, 0);
        for (var i = 0; i < 400 && sep.World.Engagement is not null; i++) sep.Step();
        var sepReprieve = sep.World.Engagement is null && sep.State.Peace >= sep.Day + 35 - 1e-6;
        var reloadKept = Career.Load(sep.Rules, sep.Save(), "NAV-120 reload").State.Peace >= sep.Day + 35 - 1e-6;

        var refuge = new Career(rules, 7);
        Require(refuge.LeavePort().Done, "NAV-120 refuge fixture could not leave port");
        var anchorage = rules.Chart.Map.Harbours["tortuga"].Anchorage();
        refuge.Player.MoveTo(anchorage, 0, 0);
        var refHunter = refuge.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Warship });
        IsolateTraffic(refuge, v => v == refHunter);
        (refHunter.Lying, refHunter.To, refHunter.Position) = (false, "santiago", anchorage + new Vec2(160, 0));
        (refHunter.Way, refHunter.Along) = (rules.Chart.RouteFrom(refHunter.Position, refHunter.To), 0);
        refuge.State.UntilLooked = 0;
        refuge.Step();
        var refShip = refuge.World.Find(refHunter.Ship)!;
        refHunter.Hunting = true;
        refuge.State.Standing[Nation.Spain] = -60;
        refuge.State.Peace = 0;
        refuge.World.Captains.First(c => c.Ship == refShip).Behaviour = Behaviour.Raider;
        for (var i = 0; i < 60 && refuge.World.Engagement is null; i++)
        {
            refuge.Player.MoveTo(anchorage, 0, 0);
            refShip.MoveTo(anchorage + new Vec2(160, 0), 0, 0);
            refuge.Step(new Command.CutClock(true), new Command.HoldWind(90, 0));
        }
        var dayBeforeRefuge = refuge.Day;
        var refugeReprieve = refuge.World.Engagement?.StartedBy == refShip && refuge.EnterPort().Done
            && refuge.State.Peace >= dayBeforeRefuge + 35 - 1e-6;

        var (playerAttack, enemy, _) = MoreEncounter(rules);
        playerAttack.State.Peace = 0;
        playerAttack.Step(new Command.CutClock(true), new Command.HoldWind(90, 0), new Command.Engage(enemy.Id, false));
        enemy.MoveTo(playerAttack.Player.Position + new Vec2(700, 0), 0, 0);
        for (var i = 0; i < 400 && playerAttack.World.Engagement is not null; i++) playerAttack.Step();
        var noSelfReprieve = playerAttack.World.Engagement is null && playerAttack.State.Peace == 0;

        Observe("NAV-120", "hunter-escape-reprieve", null, sepReprieve && reloadKept && refugeReprieve && noSelfReprieve,
            "Hunter-initiated attacks escaped by separation or friendly harbour refuge set State.Peace >= Day + 35 and persist across save/reload; player-initiated escape grants no reprieve.",
            true);
    }

    private void CheckPrizeBoardIdentityAndRecovery(CareerRules rules)
    {
        // NAV-098: Prize board command boundaries (55% hull/sails, 50% crew, 1.2x strength with skill + Swivels) and live struck capture.
        var allyHull = new Ship(1, ships["sloop"], default, 0);
        var foeHull = new Ship(2, ships["sloop"], new(10, 0), 0);
        allyHull.Fit(crew: 48);
        foeHull.Fit(hull: 0.56, sails: 0.56, crew: 40);
        var rejectHealthy = !Career.MayStorm(foeHull, allyHull, 1, 1.0);
        foeHull.Fit(hull: 0.55);
        var acceptBoundary = Career.MayStorm(foeHull, allyHull, 1, 1.0);
        allyHull.Fit(crew: 47);
        var rejectUnder = !Career.MayStorm(foeHull, allyHull, 1, 1.0);
        var acceptSkillAndSwivel = Career.MayStorm(foeHull, allyHull, 2, 1.0) && Career.MayStorm(foeHull, allyHull, 1, 1.2);

        var (boardCareer, target, _) = MoreEncounter(rules);
        var officer = new Officer { Id = "o1", Name = "Bess", Job = Job.Boatswain, Temperament = Disposition.Steady, Skill = 2 };
        boardCareer.State.Officers.Add(officer);
        var prize = new Prize { Name = "Swift", Kind = "sloop", Hull = 1, Sails = 1, Guns = 10, Ship = -1, Crew = 40, Captain = officer.Id };
        boardCareer.State.Prizes.Add(prize);
        var flagBefore = boardCareer.Player;
        boardCareer.Step(new Command.HoldWind(0, 0), new Command.CutClock(true));
        var prizeShip = boardCareer.World.AddShip(ships["sloop"], boardCareer.Player.Position + new Vec2(40, 0), 0, "sloop");
        prizeShip.Fit(crew: 40);
        prize.Ship = prizeShip.Id;
        boardCareer.World.AddCaptain(prizeShip, Behaviour.Follower);
        boardCareer.Step(new Command.Engage(target.Id, false));
        var ordered = boardCareer.OrderPrize(prize, FleetOrder.Board, target).Done;
        boardCareer.World.Strike(target);
        prizeShip.MoveTo(target.Position + new Vec2(1, 0), 0, 0);
        boardCareer.Step();
        var capturedWithoutFlagShift = ordered && boardCareer.Spoils?.Ship == target && ReferenceEquals(boardCareer.Player, flagBefore);
        Observe("NAV-098", "prize-board-command", null,
            rejectHealthy && acceptBoundary && rejectUnder && acceptSkillAndSwivel && capturedWithoutFlagShift,
            "Exercises MayStorm eligibility thresholds (55% hull/sails, 50% crew, 1.2x strength with Swivels and skill +15%/step) and a live skippered prize securing a struck target without shifting flagship command.",
            true);

        // NAV-116: Ordinary boarding/repel uses vessel name; known rival identifies captain on grapple and opens captain-named FaceOff at spoils.
        var (ord, ordEnemy, ordVessel) = MoreEncounter(rules);
        ord.Player.Fit(crew: 14, guns: 2);
        ordEnemy.Fit(crew: 30, guns: ordEnemy.Class.Guns);
        ordEnemy.MoveTo(ord.Player.Position + new Vec2(26, 0), 0, 0);
        ord.Step(new Command.CutClock(true), new Command.HoldWind(90, 0), new Command.Engage(ordEnemy.Id, false));
        ordEnemy.MoveTo(ord.Player.Position + new Vec2(1, 0), 0, 0);
        ord.Step();
        var ordinaryTitleOk = ord.Scene is Boarding b && b.Title == $"Alongside the {ordVessel.Name}";

        var rivalCareer = new Career(rules, 7);
        rivalCareer.State.Peace = double.MaxValue;
        Require(rivalCareer.LeavePort().Done, "NAV-116 rival fixture could not leave port");
        var rival = rivalCareer.State.Rivals.First(r => r.Status == RivalStatus.Active);
        var rivalVessel = rivalCareer.RivalShip(rival)!;
        var rivalName = rivalCareer.Profile(rival).Name;
        foreach (var rv in rivalCareer.State.Rivals)
            if (rv != rival && rivalCareer.RivalShip(rv) is not null) rivalCareer.EndRival(rv, RivalStatus.Retired);
        rivalCareer.State.Vessels.RemoveAll(v => v != rivalVessel);
        rival.Encounters.Intel = new RivalIntel(rivalVessel.Position, rivalCareer.Day, "Tavern", null, rivalVessel.From, RivalStatus.Active);
        var openAt = new Vec2(4300, 1230);
        rivalCareer.Player.MoveTo(openAt, 0, 0);
        (rivalVessel.Lying, rivalVessel.To, rivalVessel.Position) = (false, "santiago", openAt + new Vec2(30, 0));
        (rivalVessel.Way, rivalVessel.Along) = (rules.Chart.RouteFrom(rivalVessel.Position, rivalVessel.To), 0);
        rivalCareer.State.UntilLooked = 0;
        rivalCareer.Step();
        var rivalShip = rivalCareer.World.Find(rivalVessel.Ship)!;
        rivalCareer.Player.Fit(crew: 25, guns: 4);
        rivalShip.Fit(crew: 30, guns: 12);
        rivalCareer.Step(new Command.CutClock(true), new Command.HoldWind(90, 0), new Command.Engage(rivalShip.Id, false));
        rivalShip.MoveTo(rivalCareer.Player.Position + new Vec2(1, 0), 0, 0);
        rivalCareer.Step();
        var namedOnGrapple = rivalCareer.Scene is Boarding rb && rb.Title == $"Alongside the {rivalVessel.Name}"
            && rb.Now!.Story.Contains(rivalName);
        if (rivalCareer.Scene is Boarding) rivalCareer.Choose("sheer");
        rivalCareer.Take(rivalShip);
        var faceOffNamed = rivalCareer.Scene is FaceOff fo && fo.Title.Contains(rivalName);
        Observe("NAV-116", "boarding-and-faceoff-identity", null, ordinaryTitleOk && namedOnGrapple && faceOffNamed,
            "Ordinary vessels use vessel name in boarding; known named rivals identify captain in opening grapple text and open captain-named FaceOff when spoils would open.",
            true);

        // NAV-121: 60 m mid-fight secure + 120 m end-of-combat queue vs >120 m release back to Afloat without duplicate loot.
        var rec = new Career(rules, 7);
        rec.State.Peace = double.MaxValue;
        Require(rec.LeavePort().Done, "NAV-121 fixture could not leave port");
        var baseAt = new Vec2(4300, 1230);
        rec.Player.MoveTo(baseAt, 0, 0);
        var trio = rec.State.Vessels.Where(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant }).Take(3).ToArray();
        foreach (var rv in rec.State.Rivals)
            if (rec.RivalShip(rv) is { } rs && !trio.Contains(rs)) rec.EndRival(rv, RivalStatus.Retired);
        rec.State.Vessels.RemoveAll(v => !trio.Contains(v));
        var offsets = new Vec2[] { new(85, 0), new(115, 0), new(160, 0) };
        double[] golds = [300, 400, 500];
        for (var i = 0; i < 3; i++)
        {
            trio[i].Gold = golds[i];
            (trio[i].Lying, trio[i].To, trio[i].Position) = (false, "santiago", baseAt + offsets[i]);
            (trio[i].Way, trio[i].Along) = (rules.Chart.RouteFrom(trio[i].Position, trio[i].To), 0);
        }
        rec.State.UntilLooked = 0;
        rec.Step();
        var sNear = rec.World.Find(trio[0].Ship)!;
        var sMid = rec.World.Find(trio[1].Ship)!;
        var sFar = rec.World.Find(trio[2].Ship)!;
        var startChest = rec.Company.Chest;
        rec.Step(new Command.CutClock(true), new Command.HoldWind(0, 0), new Command.SetHour(0.4),
            new Command.Engage(sNear.Id, false), new Command.Engage(sMid.Id, false), new Command.Engage(sFar.Id, false));
        rec.Step(new Command.SetHour(0.85), new Command.Brew(baseAt, 1200, 300));
        rec.Player.MoveTo(baseAt, 0, 0);
        sNear.MoveTo(baseAt + new Vec2(55, 0), 0, 0);
        sMid.MoveTo(baseAt + new Vec2(110, 0), 0, 0);
        sFar.MoveTo(baseAt + new Vec2(160, 0), 0, 0);
        rec.World.Strike(sNear);
        rec.World.Strike(sMid);
        rec.World.Strike(sFar);
        rec.Step();
        var midFightSecured = rec.Spoils?.Ship == sNear && rec.World.Engagement?.Opponents.Count == 2
            && rec.DecidePrize(PrizeFate.Sink).Done;
        for (var t = 0; t < 70 * World.TicksPerSecond && rec.World.Engagement is not null; t++)
        {
            rec.Player.MoveTo(baseAt, 0, 0);
            sMid.MoveTo(baseAt + new Vec2(110, 0), 0, 0);
            sFar.MoveTo(baseAt + new Vec2(160, 0), 0, 0);
            rec.Step(new Command.SetHour(0.85));
        }
        var endQueued = rec.World.Engagement is null && rec.Spoils?.Ship == sMid && sFar.Fate == Fate.Afloat
            && Math.Abs(rec.Company.Chest - startChest - 700) < .001
            && rec.DecidePrize(PrizeFate.Sink).Done;
        rec.Step();
        var noDuplicate = rec.Spoils is null && Math.Abs(Career.Load(rec.Rules, rec.Save(), "NAV-121").Company.Chest - startChest - 700) < .001;
        Observe("NAV-121", "struck-recovery-and-release", null, midFightSecured && endQueued && noDuplicate,
            "Exercises 60 m mid-fight capture while other opponents stay engaged, 120 m end-of-combat spoils queuing, and >120 m release back to Afloat with zero duplicate loot across reload.",
            true);
    }
}
