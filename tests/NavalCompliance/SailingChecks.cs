using OnTheAccount.Sim;

internal sealed partial class Probe
{
    private void SailingChecks()
    {
        foreach (var (kind, pcWind, designWind) in new[]
        {
            ("brig", 5d / 14, .43), ("west_indiaman", 8d / 14, .71), ("ship_of_the_line", .5, .57),
        })
        {
            var normal = TravelSample(kind).Speed;
            var strong = TravelSample(kind, strength: 1.3).Speed;
            Observe("NAV-012", kind, pcWind, (strong / normal - 1) / .3,
                "NAV-012 PC battle wind strength coefficient by hull family. OTA measured at usual and 1.3 wind, open ocean at settled battle pace.",
                designWind, .006, "slope");
        }

        var irons = TravelSample("sloop", ClockSpeed.Travel, heading: 5, ticks: 60);
        Observe("NAV-013", "sloop-headway", true, irons.Speed > 0,
            "NAV-013 PC Apprentice travel positive floor. OTA holds close into the wind for 60 ticks without helm.", false);

        var normalSloop = TravelSample("sloop");
        var damaged = TravelSample("sloop", condition: .5);
        var damagedTravel = TravelSample("sloop", ClockSpeed.Travel, condition: .5);
        var healthyTravel = TravelSample("sloop", ClockSpeed.Travel);
        Observe("NAV-014", "first-push", 1.0, FirstDrive(.5) / FirstDrive(1),
            "NAV-014 PC drive penalty skips stationary start. OTA runs one World tick, matched headings, full canvas, and equal hull/rig loss.",
            .5, .001, "ratio");
        Observe("NAV-014", "battle-drive", 1 - (16 + 50d) / 133, damaged.Speed / normalSloop.Speed,
            "NAV-014 PC moving damage formula with 50 hull and 50 sail damage and integer hull division. OTA actual settled World movement.",
            .5, .002, "ratio");
        Observe("NAV-079", "travel-drive", .75, damagedTravel.Speed / healthyTravel.Speed,
            "NAV-079 PC Apprentice positive travel target at half hull and sails. OTA actual settled inland-free travel movement.",
            .5, .002, "ratio");

        var normalTurn = FirstTurn("sloop");
        var dismastedTurn = FirstTurn("sloop", condition: 0);
        Observe("NAV-010", "first-turn-after-dismasting", .4, dismastedTurn / normalTurn,
            "NAV-010 PC first blend 1/40 vs 1/16 after dismasting. OTA equal initial speed, full canvas, one helm update.",
            1, .001, "ratio");
        Observe("NAV-015", "small-craft-turn-at-rated-speed", null, FirstTurn("pinnace") > normalTurn,
            "One helm tick in a Pinnace and Sloop, each at its own rated speed; tests the intended ordering, without equating class speeds or original helm units.",
            true);
        Observe("NAV-019", "copper-first-turn", 5d / 3, FirstTurn("sloop", fitting: Fitting.CopperPlating) / normalTurn,
            "NAV-019 PC same stored turn plus copper increment. OTA uses shipped Copper Plating factor and measures first angular response.",
            1.22, .002, "ratio");
        Observe("NAV-119", "travel-turn-response", null, FirstTurn("sloop", clock: ClockSpeed.Travel) > normalTurn,
            "Same hull, speed and helm, immediate travel versus battle tick. PC uses other divisors, with no comparable one-tick ratio assumed.",
            true);

        foreach (var (id, fitting, pc, design) in new[]
        {
            ("NAV-020", Fitting.CottonSails, 1.25, 1.13),
            ("NAV-026", Fitting.CleanHull, 1d, 1.08),
        })
        {
            var speed = TravelSample("sloop", fitting: fitting).Speed;
            Observe(id, "settled-speed", pc, speed / normalSloop.Speed,
                "Shipped fitting factor applied to a Sloop in fixed wind; compared settled stock and fitted battle speed. PC has no separate Clean Hull slot.",
                design, .002, "ratio");
        }

        Observe("NAV-027", "reefing-time", 1d, (double)SailTicks(null) / SailTicks(Fitting.LightSails),
            "Two equal 16-hand Sloops reef through actual World ticks; one applies shipped yard Light Sails effect. PC no independent light sails slot.",
            1.35, .08, "rate ratio");
        Observe("NAV-016", "work-reversal", false, ReversesSail(),
            "Start reefing through 12 World ticks, then command full sail while work is incomplete. PC blocks opposite order during the timer.",
            true);

        WeatherChecks();
    }

    private Ship TravelSample(string kind, ClockSpeed clock = ClockSpeed.Engagement, double heading = 101.25,
        double strength = 1, double condition = 1, Fitting? fitting = null, int ticks = 3600)
    {
        var world = Ocean(1);
        var ship = world.AddShip(ships[kind], default, heading);
        ship.Fit(hull: condition, sails: condition);
        if (fitting is { } name)
            ship.Effects = ship.Effects with { Sailing = careerData.Fittings.Types[name].Factor };
        world.Step(new Command.CutClock(true), new Command.HoldWind(0, strength), new Command.SetClock(clock));
        Step(world, ticks);
        return ship;
    }

    private double FirstDrive(double condition)
    {
        var world = Ocean(1);
        var ship = world.AddShip(ships["sloop"], default, 101.25);
        ship.Fit(hull: condition, sails: condition);
        world.Step(new Command.CutClock(true), new Command.HoldWind(0, 1), new Command.SetClock(ClockSpeed.Engagement));
        return ship.Speed;
    }

    private double FirstTurn(string kind, double condition = 1, Fitting? fitting = null, ClockSpeed clock = ClockSpeed.Engagement)
    {
        var world = Ocean(1);
        var ship = world.AddShip(ships[kind], default, 101.25);
        ship.Fit(sails: condition);
        ship.UnderWay(ship.Class.Speed);
        if (fitting is { } name)
            ship.Effects = ship.Effects with { Turning = careerData.Fittings.Types[name].Factor };
        world.Step(new Command.CutClock(true), new Command.HoldWind(0, 1), new Command.SetClock(clock), new Command.SetHelm(ship.Id, 1));
        return ship.TurnSpeed;
    }

    private int SailTicks(Fitting? fitting)
    {
        var world = Ocean(1);
        var ship = world.AddShip(ships["sloop"], default, 101.25);
        ship.Fit(crew: 16);
        if (fitting is { } name)
            ship.Effects = ship.Effects with { SailWork = careerData.Fittings.Types[name].Factor };
        world.Step(new Command.CutClock(true), new Command.HoldWind(0, 1),
            new Command.SetClock(ClockSpeed.Engagement), new Command.SetSail(ship.Id, Sail.Reduced));
        while (ship.ChangingSail && world.Tick < 600) world.Step();
        Require(!ship.ChangingSail, "Sail did not settle in ten seconds");
        return (int)world.Tick;
    }

    private bool ReversesSail()
    {
        var world = Ocean(1);
        var ship = world.AddShip(ships["sloop"], default, 101.25);
        ship.Fit(crew: 16);
        world.Step(new Command.CutClock(true), new Command.HoldWind(0, 1),
            new Command.SetClock(ClockSpeed.Engagement), new Command.SetSail(ship.Id, Sail.Reduced));
        Step(world, 11);
        var changing = ship.ChangingSail;
        var before = ship.SailSet;
        world.Step(new Command.SetSail(ship.Id, Sail.Full));
        return changing && before < 1 && ship.SailSet > before;
    }

    private void WeatherChecks()
    {
        var world = new World(tuning with { Wind = tuning.Wind with { Gusts = 0 } }, OpenWater, 11, weather);
        var player = world.AddShip(ships["sloop"], default, 90);
        var other = world.AddShip(ships["sloop"], new(150, 0), 90);
        world.Step(new Command.CutClock(true), new Command.HoldWind(115, 1.1), new Command.SetHour(.2));
        var initialHour = world.Weather!.Hour;
        var initialWind = world.Wind.From;
        world.Step(new Command.Engage(other.Id, false));
        var afterWind = world.Wind.From;
        Step(world, 599);
        var period = 10 / (world.Weather.Hour - initialHour);
        Observe("NAV-047", "light-cycle", 9_600 * .031, period,
            "NAV-047 PC nominal 9,600 × 31 ms. OTA hour delta over 600 battle ticks, using separate weather clock.", 240, .02, "s");
        Observe("NAV-074", "wind-on-entry", null, afterWind == initialWind && world.Engagement is not null,
            "Commanded fixed 115° breeze before engagement. Checks continuity through World clock switch only, without extrapolating the PC random wind course.", true);

        var storm = new World(tuning with { Wind = tuning.Wind with { Gusts = 0 } }, OpenWater, 11, weather);
        var flagship = storm.AddShip(ships["sloop"], default, 0);
        var escort = storm.AddShip(ships["sloop"], new(40, 0), 0);
        storm.Step(new Command.HoldWind(0, 0), new Command.Brew(default, 400, 300));
        Step(storm, 75);
        Observe("NAV-076", "dark-cloud-centre", null, storm.Weather!.WindAt(storm.Weather.Storm!.Position),
            "Brewed dark storm during World ticks. Sample center weather multiplier after gathering; original raw wind scale is outside this observation.",
            2d, .006, "multiplier");
        Observe("NAV-077", "exposed-hull-harm", false,
            flagship.Hull < 1 && escort.Hull < 1 && flagship.Sails < 1 && escort.Sails < 1,
            "Two exposed Sloops in an active cloud. NAV-077 PC cloud branch damages sails only.", true);

        double Calendar(bool near, ClockSpeed clock)
        {
            var sample = Ocean(19);
            sample.AddShip(ships["sloop"], default, 0);
            if (near) sample.AddShip(ships["sloop"], new(70, 0), 0);
            sample.Step(new Command.HoldWind(0, 0), new Command.CutClock(true), new Command.SetClock(clock));
            Step(sample, 149);
            return sample.Day;
        }
        Observe("NAV-078", "travel-near-contact", null, Calendar(true, ClockSpeed.Travel) / Calendar(false, ClockSpeed.Travel),
            "Fixed 150 OTA ticks, with and without a contact 70 m away. The original audit supplies no matched range-to-clock oracle.",
            1d, .001, "ratio");
        Observe("NAV-078", "travel-calendar-days", null, Calendar(true, ClockSpeed.Travel),
            "150 travel ticks with a nearby ship, one day per 2.5 s at the adopted pace.", 1d, .001, "days");
        Observe("NAV-078", "battle-calendar-days", null, Calendar(true, ClockSpeed.Engagement),
            "150 battle ticks with the clock cut to the engagement rate, one day per 180 s at the adopted pace.",
            2.5 / 180, .001, "days");
    }
}
