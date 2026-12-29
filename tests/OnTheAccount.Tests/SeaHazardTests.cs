using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class SeaHazardTests
{
    [Fact]
    public void A_pale_squall_pushes_the_ship_faster_without_darkening_or_damage()
    {
        World AtSea()
        {
            var tuning = GameData.Tuning with { Wind = GameData.Tuning.Wind with { Gusts = 0 } };
            var world = new World(tuning, GameData.EmptySea, 37, GameData.Weather);
            world.AddShip(GameData.Ships["sloop"], default, 315, "sloop");
            world.Step(new Command.HoldWind(90, 1));
            return world;
        }

        var clear = AtSea();
        var pale = AtSea();
        var dark = AtSea();
        pale.Weather!.Brew(default, 500, 80, fair: true);
        dark.Weather!.Brew(default, 500, 80);
        Assert.Equal(clear.Clearness, pale.Clearness);
        Assert.Equal(0, pale.Weather.Fury(pale.Player.Position));
        Assert.Equal(0, pale.Weather.HarmAt(pale.Player.Position));
        Assert.True(pale.WindAt(pale.Player.Position) > clear.WindAt(clear.Player.Position));
        Assert.True(dark.Clearness < pale.Clearness);
        for (var tick = 0; tick < 3 * World.TicksPerSecond; tick++)
        {
            clear.Step();
            pale.Step();
            dark.Step();
        }

        Assert.True(pale.Player.Position.Length > clear.Player.Position.Length * 1.06,
            $"pale {pale.Player.Position.Length:0.0} m, clear {clear.Player.Position.Length:0.0} m");
        Assert.Equal(1, pale.Player.Hull);
        Assert.Equal(1, pale.Player.Sails);
        Assert.True(dark.Player.Hull < 1);
        Assert.True(dark.Player.Sails < 1);
    }

    [Fact]
    public void Squall_position_and_schedule_survive_a_save_without_consuming_storm_draws()
    {
        var tuning = GameData.Weather;
        var weather = new Weather(tuning, 143);
        var withoutSqualls = new Weather(tuning with { FairClearSeconds = 3000 }, 143);
        var weatherRandom = new SimRandom(91);
        var otherRandom = new SimRandom(91);
        var wind = new Wind(GameData.Tuning.Wind);
        wind.Hold(90, 1);
        var sea = GameData.EmptySea;

        // Older saves contain only the light and dark storm fields.
        weather.Restore(new WeatherState(.1, tuning.ClearSeconds, null));
        Assert.Null(weather.FairSquall);
        for (var second = 0; second < 110; second++)
            weather.Step(weatherRandom, wind, sea, default, 1, 1);
        Assert.NotNull(weather.FairSquall);

        var reload = new Weather(tuning);
        reload.Restore(weather.Save());
        var continued = new SimRandom(weatherRandom.State);

        for (var second = 0; second < 475; second++)
        {
            withoutSqualls.Step(otherRandom, wind, sea, default, 1, 1);
            if (second < 110) continue;
            weather.Step(weatherRandom, wind, sea, default, 1, 1);
            reload.Step(continued, wind, sea, default, 1, 1);
            Assert.Equal(weather.Save(), reload.Save());
            Assert.Equal(withoutSqualls.Save().Storm, weather.Save().Storm);
            Assert.Equal(otherRandom.State, weatherRandom.State);
        }
    }

    [Fact]
    public void A_rock_strike_reports_only_the_initial_impact_while_the_ship_bears_against_it()
    {
        var sea = SeaData.Of(GameData.Chart);
        var world = new World(GameData.Tuning, sea, 41);
        var reef = GameData.Chart.Map.Landmarks.Single(m => m.Name == "Silver Bank");
        var at = reef.Spot() + new Vec2(-36, 0);
        var ship = world.AddShip(GameData.Ships["sloop"], at, 90, "sloop");
        ship.MoveTo(at, 90, ship.Class.Speed);

        double reported = 0;
        var strikes = 0;
        for (var tick = 0; tick < 2 * World.TicksPerSecond; tick++)
        {
            world.Step(new Command.HoldWind(270, 1));
            foreach (var hit in world.Events.OfType<WorldEvent.RockStruck>())
            {
                Assert.Same(reef, hit.Rock);
                reported += hit.HullLost;
                strikes++;
            }
        }

        Assert.Equal(1, strikes);
        Assert.InRange(reported, .08, .14);
        Assert.InRange(1 - ship.Hull - reported, 0, .01);
    }

    [Fact]
    public void A_shallow_sloop_takes_hull_damage_on_reef_rocks_but_crosses_the_same_bank_elsewhere()
    {
        var sea = SeaData.Of(GameData.Chart);
        var tuning = GameData.Tuning;
        var reef = GameData.Chart.Map.Landmarks.Single(m => m.Name == "Silver Bank");
        var bank = GameData.Chart.Map.Banks.Single(b => b.Name == reef.Name);
        var direct = new Ship(0, GameData.Ships["sloop"], reef.Spot() + new Vec2(-75, 0), 90);
        var aBeam = new Ship(1, direct.Class, direct.Position + new Vec2(0, bank.Radius * .4), 90);
        direct.MoveTo(direct.Position, 90, direct.Class.Speed);
        aBeam.MoveTo(aBeam.Position, 90, aBeam.Class.Speed);

        var hit = direct.Move(tuning.Sailing, tuning.Gunnery, sea, 270, 1, 2.5, 1, 2);
        var avoided = aBeam.Move(tuning.Sailing, tuning.Gunnery, sea, 270, 1, 2.5, 1, 2);
        Assert.Same(reef, hit?.Landmark);
        Assert.Equal(1 - direct.Hull, hit!.Value.HullLost);
        Assert.Null(avoided);
        Assert.True(direct.Position.X < reef.X);
        Assert.True(direct.Hull < 1);
        Assert.Equal(1, direct.Sails);
        Assert.True(aBeam.InShoals);
        Assert.Equal(1, aBeam.Hull);

        direct.MoveTo(direct.Position, 270, direct.Class.Speed);
        var before = direct.Hull;
        Assert.Null(direct.Move(tuning.Sailing, tuning.Gunnery, sea, 90, 1, 1, 1, .1));
        Assert.Equal(before, direct.Hull);
    }
}
