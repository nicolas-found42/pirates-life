using OnTheAccount.Sim;

internal sealed partial class Probe
{
    private void CareerChecks()
    {
        var chart = new Chart(Load<MapData>(dataDirectory, "map.json"));
        var rules = new CareerRules(careerData, tuning, weather, ships,
            Load<Dictionary<string, Temperament>>(dataDirectory, "temperaments.json"),
            Load<BoardingData>(dataDirectory, "boardings.json").Tuning, chart);
        FittingChecks(rules);
        TrafficChecks(rules);
        ChartChecks(rules);
        PrizeChecks(rules);
        BattleChecks(rules);
    }

    private void FittingChecks(CareerRules rules)
    {
        var career = new Career(rules, 7);
        var player = career.Player;
        Observe("NAV-025", "opening-shot-unlocks", true, player.CanLoad(Shot.Chain) && player.CanLoad(Shot.Grape),
            "NAV-025 recorded PC Revenge opened with both unlocks. Measures a fresh default OTA career before any refit.",
            false);

        career.Company.Fortune = 1_000_000;
        string[] fittedShotNames = ["chain", "grape"];
        var types = new[] { Fitting.ChainShot, Fitting.GrapeShot };
        for (var i = 0; i < types.Length; i++)
        {
            var day = career.Day;
            var reply = career.FitShip(types[i]);
            var ammo = i == 0 ? Shot.Chain : Shot.Grape;
            Observe("NAV-025", $"{fittedShotNames[i]}-yard-use", null, reply.Done && career.Player.CanLoad(ammo),
                "Starting port, normal yard purchase followed by physical ammunition capability.", true);
            Observe("NAV-025", $"{fittedShotNames[i]}-yard-days", null, career.Day - day,
                "Actual calendar cost of fitting ammunition at the starting port, after a successful yard purchase.",
                1d, .001, "days");
        }

        var sloop = new Career(rules, 8);
        Observe("NAV-024", "sloop-hammock-berths", 112, sloop.Capacity("sloop", [Fitting.Hammocks]),
            "NAV-024 PC 75-hand Sloop plus floor(75/2). OTA fitting capacity query at 75 base berths, before any reserve loading.",
            90, unit: "fighting berths");
    }

    private void TrafficChecks(CareerRules rules)
    {
        var sample = Enumerable.Range(1, 16).Select(seed => new Career(rules, (ulong)seed)).ToArray();
        var merchants = sample.SelectMany(career => career.State.Vessels)
            .Where(vessel => vessel.Trade == Trade.Merchant && vessel.Kind == "sloop").ToArray();
        Require(merchants.Length >= 20, "Insufficient civilian sloops in the 16-seed launch sample");
        var sameNames = sample.Any(career => career.State.Vessels.Select(v => v.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()
            != career.State.Vessels.Count);
        Observe("NAV-100", "unique-live-ship-names", null, !sameNames,
            "Compare live opening roster names case-insensitively across 16 independently seeded careers; no claim about pool sizes or namespace exhaustions.",
            true);
        Observe("NAV-101", "sloop-opening-bounds", null, merchants.All(v => v.Crew is >= 21 and <= 41),
            $"Observed {merchants.Length} merchant Sloops in 16 opening fleets; verify the adopted launch bounds.", true);
        Observe("NAV-102", "sloop-opening-gun-maximum", null, merchants.Max(v => v.Guns),
            $"Maximum observed across {merchants.Length} opening merchant Sloops in 16 seeds; no equivalence with a specific original port alert is assumed.",
            6, unit: "guns");

        var landsman = new Career(rules, 17, difficulty: Difficulty.Landsman);
        var terror = new Career(rules, 17, difficulty: Difficulty.Terror);
        Observe("NAV-011", "difficulty-fire-rate-wiring", null,
            landsman.World.EnemyReloading < 1 && terror.World.EnemyReloading > 1,
            "Fresh career difficulties supply the naval reload multipliers. This observation covers live difficulty wiring, not the independent opponent movement comparison.",
            true);
    }

    private void ChartChecks(CareerRules rules)
    {
        var reef = rules.Chart.Map.Landmarks.Single(landmark => landmark.Name == "Silver Bank");
        var at = reef.Spot() + new Vec2(-36, 0);
        var world = new World(tuning, rules.Sea, 41);
        var ship = world.AddShip(ships["sloop"], at, 90);
        ship.UnderWay(ship.Class.Speed);
        var stopped = false;
        double damage = 0;
        for (var i = 0; i < 120; i++)
        {
            world.Step(new Command.HoldWind(270, 1));
            if (world.Events.OfType<WorldEvent.RockStruck>().SingleOrDefault() is not { } impact) continue;
            stopped = ship.Speed == 0 && impact.Rock == reef;
            damage += impact.HullLost;
            break;
        }
        Observe("NAV-080", "speed-at-impact", false, stopped,
            "NAV-080 PC rock impact typically reduces but does not zero speed. OTA drives at Silver Bank and reads the live impact event.",
            true);
        Observe("NAV-080", "direct-impact-hull-damage", null, damage >= .08 && damage <= .14,
            "Direct Silver Bank impact with an unfitted Sloop reaches the observed bounded damage band.", true);

        var shoal = rules.Chart.Marks.Values.Where(mark => mark.Offshore()).Select(mark => mark.Spot())
            .First(position => rules.Chart.FromShoal(position) < 0 && rules.Chart.FromShore(position) > 25);
        foreach (var kind in new[] { "pinnace", "frigate" })
        {
            var arena = new World(tuning, rules.Sea, 9);
            var first = arena.AddShip(ships[kind], shoal, 0);
            var second = arena.AddShip(ships[kind], shoal + new Vec2(1, 0), 0);
            first.Fit(hull: .121);
            second.Fit(hull: .121);
            arena.Step(new Command.SetClock(ClockSpeed.Engagement), new Command.CutClock(true), new Command.HoldWind(90, 1));
            Step(arena, 239);
            var bothExposed = first.InShoals && second.InShoals;
            var expected = kind == "frigate" ? .12 : .121;
            Observe("NAV-017", $"{kind}-shoal-hull-floor", null,
                bothExposed && Math.Abs(first.Hull - expected) < .0001 && Math.Abs(second.Hull - expected) < .0001,
                "Matched ships start at 12.1% hull over one real chart shoal. Deep draught is damaged to the shared floor; shallow draught does not take grounding damage.",
                true);
        }
    }

    private void PrizeChecks(CareerRules rules)
    {
        var career = new Career(rules, 7);
        career.State.Peace = double.MaxValue;
        Require(career.LeavePort().Done, "Prize fixture could not leave port");
        var at = new Vec2(4300, 1230);
        career.Player.MoveTo(at, 0, 0);
        var merchant = career.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant });
        foreach (var rival in career.State.Rivals)
            if (career.RivalShip(rival) is { } rivalShip && rivalShip != merchant)
                career.EndRival(rival, RivalStatus.Retired);
        career.State.Vessels.RemoveAll(v => v != merchant);
        (merchant.Lying, merchant.To, merchant.Position) = (false, "santiago", at + new Vec2(76, 0));
        (merchant.Way, merchant.Along) = (rules.Chart.RouteFrom(merchant.Position, merchant.To), 0);
        career.State.UntilLooked = 0;
        career.Step();
        var ship = career.World.Find(merchant.Ship) ?? throw new InvalidOperationException("Prize fixture did not materialize");
        ship.MoveTo(at + new Vec2(76, 0), 0, 0);
        career.Step(new Command.HoldWind(0, 0), new Command.CutClock(true), new Command.Engage(ship.Id, false));
        Require(career.World.Engagement?.Opponents.Contains(ship) == true, "Prize fixture did not engage");
        ship.Fit(hull: 0, crew: 24);
        var crew = career.Player.Crew;
        career.Step();
        var sunk = ship.Fate == Fate.Sunk;
        Observe("NAV-056", "sunk-after-first-update", false, sunk,
            "NAV-056 ordinary PC sinking advances over multiple updates. OTA career starts with 24 people aboard a zero-hull opponent and runs one actual tick.",
            true);
        var offered = career.Scene?.Title == "Boats from the wreck";
        if (offered) career.Choose("sign");
        Observe("NAV-059", "wreck-survivors-signed", null, career.Player.Crew - crew,
            "Player accepts the wreck recruitment offer for a 24-person wreck within 120 m. PC audit verifies a displayed rescue count only, without proving equivalent crew credit.",
            6d, unit: "hands");
    }
}
