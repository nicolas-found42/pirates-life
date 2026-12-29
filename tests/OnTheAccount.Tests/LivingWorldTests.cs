using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class LivingWorldTests
{
    [Theory, InlineData(3), InlineData(47)]
    public void The_Caribbean_survives_a_whole_career_without_the_player(int seed)
    {
        var career = new Career(GameData.Rules, (ulong)seed);
        var start = career.Date;
        var fleet = career.State.Vessels.Count;
        var fewest = fleet;
        var markets = GameData.Rules.Data.Towns;
        var low = markets.Count * Career.Goods.Length;
        var leastVisited = markets.Count;
        var missed = new List<string>();
        var storms = 0;
        var journeys = 0;
        var checkpoint = "";
        for (var year = 1; year <= 32; year++)
        {
            var began = career.Day;
            for (var month = 1; month <= 12; month++)
            {
                var end = start.AddMonths((year - 1) * 12 + month);
                career.Pass(end.DayNumber - career.Date.DayNumber);
                var state = career.State;
                Assert.Equal(end, career.Date);
                Assert.Equal(fleet, state.Vessels.Count + state.Replacements.Count);
                fewest = Math.Min(fewest, state.Vessels.Count);
                var stocked = 0;
                foreach (var (key, port) in state.Ports)
                {
                    Assert.InRange(port.Population, markets[key].Population * .45, markets[key].Population * 2);
                    Assert.InRange(port.Wealth, 1, markets[key].Purse * 2);
                    Assert.InRange(port.Fort, 0, 100);
                    Assert.InRange(port.Post.Count, 0, markets.Count - 1);
                    foreach (var (good, tons) in port.Stores)
                    {
                        Assert.InRange(tons, 0, markets[key].Stores[good].Usual * 6);
                        if (tons >= 1) stocked++;
                    }
                    if (port.StormUntil > career.Day) storms++;
                }
                low = Math.Min(low, stocked);
                if (year == 16 && month == 12) checkpoint = career.Save();
            }

            var arrivals = career.State.Ports.Values.SelectMany(p => p.Landings.Values).Where(l => l.Day >= began).ToArray();
            journeys += arrivals.Length;
            var missedThisYear = 0;
            foreach (var (key, port) in career.State.Ports)
            {
                if (port.Landings.Values.Any(l => l.Day >= began)) continue;
                missedThisYear++;
                missed.Add($"{key} in year {year}");
                // A high average can hide one town permanently cut off from the sea.
                if (year >= 2)
                {
                    var since = start.AddYears(year - 2).DayNumber - start.DayNumber;
                    Assert.True(port.Landings.Values.Any(l => l.Day >= since), $"{key} had no deliveries in years {year - 1} and {year}");
                }
            }
            leastVisited = Math.Min(leastVisited, markets.Count - missedThisYear);
            Assert.All(Career.Goods, good => Assert.Contains(career.State.Ports.Values, p => p.Landings.TryGetValue(good, out var l) && l.Day >= began));
        }

        Assert.Equal(start.AddYears(32), career.Date);
        Assert.True(fewest >= fleet * .6);
        Assert.True(leastVisited >= markets.Count * .9, $"Only {leastVisited} ports took cargo in the leanest year.");
        Assert.True(low > markets.Count * Career.Goods.Length * .85, $"Only {low} markets stocked.");
        Assert.True(storms > 0);
        Assert.All(career.State.Ports.Values, port => Assert.True(port.Post.Count > 0));
        var replay = Career.Load(GameData.Rules, checkpoint, "Halfway");
        replay.Pass(career.Day - replay.Day);
        Assert.Equal(career.Save(), replay.Save());
        if (Environment.GetEnvironmentVariable("VOYAGE_LOG") is { } path)
            File.WriteAllText($"{path}-{seed}.txt", $"Seed {seed}, {start:yyyy-MM-dd} to {career.Date:yyyy-MM-dd}, {career.Day:0} days, {markets.Count} ports. " +
                $"Monthly lows {fewest}/{fleet} ships and {low}/{markets.Count * Career.Goods.Length} stocks >= 1 ton. " +
                $"Annual minimum {leastVisited} ports receiving cargo. {journeys} port/good/year deliveries, {storms} storm-affected port months. " +
                $"Year 16 replay identical at year 32. Save {career.Save().Length} characters. " +
                $"Missed port years {missed.Count} ({string.Join(", ", missed)}).");
    }

    [Fact]
    public void Tides_of_trade_change_both_the_speed_and_the_course()
    {
        var chart = GameData.Chart;
        Assert.True(Passage.Current(chart, new Vec2(2400, 1750)).X < -1);
        Assert.True(Passage.Current(chart, new Vec2(-5200, -700)).Z < -1);
        Assert.True(Passage.Current(chart, new Vec2(-2550, 4850)).X > 1);
        Assert.True(Passage.Current(chart, new Vec2(-1900, -5450)).Z < -1);
        Assert.True(Passage.Current(chart, new Vec2(6000, -4800)).X < -1);
        var winter = new DateOnly(1691, 1, 1);
        var summer = new DateOnly(1691, 7, 1);
        Assert.True(Passage.TradeShift(winter) < 0 && Passage.TradeShift(summer) > 0);
        Assert.Equal(1, Enumerable.Range(0, 30).Max(i => Passage.Norther(winter.AddDays(i), new Vec2(-4100, 0))));
        Assert.Equal(0, Passage.Norther(summer, new Vec2(-4100, 0)));
        Assert.Equal(0, Passage.Norther(winter, new Vec2(5500, 0)));
        Assert.Equal([6, 7, 8, 9, 10, 11], Enumerable.Range(1, 12).Where(m => Passage.HurricaneSeason(new DateOnly(1690, m, 1))));
        var career = new Career(GameData.Rules, 3);
        career.Stand(chart.Places["barbados"], 270);
        career.Step(new Command.HoldWind(90, 1));
        var westbound = career.PassageDays("veracruz");
        career.Stand(chart.Places["veracruz"], 90);
        var eastbound = career.PassageDays("barbados");
        Assert.True(eastbound > westbound, $"East {eastbound}, west {westbound}");
    }

    [Fact]
    public void An_addressed_letter_and_its_settlers_require_a_successful_arrival()
    {
        foreach (var outcome in new[] { "arrive", "divert", "sink" })
        {
            var career = new Career(GameData.Rules, 11);
            var ship = career.State.Vessels.First();
            var origin = "santiago";
            var target = "tortuga";
            var letter = new Report(origin, ship.Name, 0, 4500, 50, 25, 5000, "Acting governor", "Food needed",
                Career.Goods.ToDictionary(g => g, _ => 44));
            var population = career.State.Ports[target].Population;
            ship.Dispatch = new Dispatch(target, Consignment.Settlers, letter);
            ship.From = origin;
            ship.To = outcome == "divert" ? "portRoyal" : target;
            ship.Lying = false;
            ship.Way = [GameData.Chart.Places[ship.To]];
            if (outcome == "sink") career.Lose(ship);
            career.Pass(.5);
            var port = career.State.Ports[target];
            Assert.Equal(outcome == "arrive" ? 110 : 0, port.Population - population);
            Assert.Equal(outcome == "arrive", port.Post.ContainsKey(origin));
            Assert.Empty(career.State.Ports["portRoyal"].Post);
            if (outcome != "arrive") continue;
            Assert.Null(career.Knows(origin));
            career.LeavePort();
            Assert.True(career.EnterPort().Done);
            var heard = career.Knows(origin)!;
            Assert.Equal(44, heard.Prices[Good.Cocoa]);
            Assert.Equal(ship.Name, heard.Source);
            career.State.Ports[origin].Stores[Good.Cocoa] = 0;
            Assert.Equal(44, career.Knows(origin)!.Prices[Good.Cocoa]);
            career.Pass(91);
            Assert.True(career.Stale(heard));
        }
    }

    [Theory, InlineData("barbados", "veracruz", 420), InlineData("veracruz", "barbados", 600),
        InlineData("augustine", "portobelo", 600), InlineData("portobelo", "augustine", 600)]
    public void A_sloop_can_cross_on_passage_in_fair_weather(string from, string to, int seconds)
    {
        var chart = GameData.Chart;
        var world = new World(GameData.Tuning with { Wind = GameData.Tuning.Wind with { Gusts = 0 } }, GameData.Rules.Sea, 3, null, 1690);
        var ship = world.AddShip(GameData.Ships["sloop"], chart.Places[from], chart.Map.Harbours[from].Seaward, "sloop");
        var career = new Career(GameData.Rules, 3);
        career.Stand(chart.Places[from], ship.Heading);
        career.Step(new Command.HoldWind(90, 1));
        var pilot = new PassagePilot(to, career.Plot(to).Via);
        world.Step(new Command.HoldWind(90, 1));
        var elapsed = 0.0;
        while (pilot.Stop(world) is null && elapsed < seconds)
        {
            elapsed += World.TickSeconds / pilot.Pace(world);
            var (helm, sail) = pilot.Orders(world);
            world.Step(helm, sail);
        }
        if (Environment.GetEnvironmentVariable("VOYAGE_LOG") is { } path)
            File.WriteAllText($"{path}-{from}.txt", $"Sloop from {from} to {to}, steady easterly, {elapsed:0.0} seconds of scheduled ticks, {world.Day:0} days. {pilot.Stop(world)}");
        Assert.True((ship.Position - chart.Places[to]).Length < 64, $"{from} to {to} stopped at {ship.Position}. {pilot.Stop(world)}");
        Assert.True(elapsed < seconds);
    }
}
