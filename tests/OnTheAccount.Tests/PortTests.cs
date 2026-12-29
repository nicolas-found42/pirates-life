using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class PortTests
{
    private static Career Start(ulong seed = 7) => new(GameData.Rules, seed);

    [Fact]
    public void Prices_follow_the_store_by_the_formula()
    {
        var career = Start();
        var usual = GameData.Rules.Data.Towns["portRoyal"].Stores[Good.Sugar].Usual;
        Assert.Equal(30, career.PriceAt("portRoyal", Good.Sugar, usual), 6);
        Assert.Equal(30 * Math.Pow(2, 0.6), career.PriceAt("portRoyal", Good.Sugar, usual / 2), 6);
        Assert.Equal(30 * 3, career.PriceAt("portRoyal", Good.Sugar, 0), 6);
        Assert.Equal(30 * 0.4, career.PriceAt("portRoyal", Good.Sugar, usual * 50), 6);
    }

    [Fact]
    public void Leaving_and_coming_straight_back_refreshes_nothing()
    {
        var career = Start();
        career.Company.Cargo[Good.Luxuries] = 40;
        career.Company.Cargo[Good.Provisions] = 5;
        career.Sell(Good.Luxuries, 40);
        var (price, purse) = (career.Ask(Good.Luxuries).Sell, career.State.Ports["tortuga"].Purse);
        career.LeavePort();
        Assert.True(career.EnterPort().Done);
        // Three days have passed, and only three days' worth has changed.
        Assert.InRange(career.State.Ports["tortuga"].Purse, purse, purse + (GameData.Rules.Data.Towns["tortuga"].Purse - purse) * 0.05);
        Assert.InRange(career.Ask(Good.Luxuries).Sell, price * 0.95, price * 1.05);
    }

    [Fact]
    public void Buying_and_selling_back_always_loses()
    {
        foreach (var good in Career.Goods)
        {
            var career = Start();
            career.Company.Chest = 5000;
            var before = career.Purse;
            var held = career.Company.Cargo[good];
            career.Buy(good, 25);
            Assert.True(career.Company.Cargo[good] > held);
            career.Sell(good, career.Company.Cargo[good] - held);
            Assert.True(career.Purse < before, $"{good}");
        }
    }

    [Fact]
    public void A_price_comes_with_its_reason()
    {
        var career = Start();
        career.Pass(200);
        foreach (var port in GameData.Rules.Data.Towns.Keys)
            foreach (var good in Career.Goods)
            {
                var quote = career.Ask(port, good);
                Assert.Matches("^(Almost none left|Running short|About the usual store|Plenty in store|More than they can use)\\. .+\\.$", quote.Why);
                if (quote.Buy > quote.Usual * 1.3) Assert.Matches("^(Almost none|Running short)|Wartime demand|Storm damage|Raided shipping", quote.Why);
            }
    }

    [Fact]
    public void Honest_trading_earns_a_living_and_raiding_earns_more()
    {
        const int years = 4;
        double Average(bool raids) => Enumerable.Range(1, 8).AsParallel().Select(seed =>
        {
            var career = Start((ulong)seed);
            career.State.Peace = raids ? 0 : double.MaxValue; // an honest trader who is left alone
            var bot = new CareerBot(career, raids);
            bot.Play(365 * years);
            return (bot.Earned + (raids ? career.State.Deeds.Plunder : 0)) / years;
        }).Average();

        var (trading, raiding) = (Average(false), Average(true));
        var food = 16.0 / GameData.Rules.Data.Crew.MenPerTon * 12 * 12;
        Assert.True(trading > food * 5, $"trading earned {trading:0} a year, and feeding a small crew costs {food:0}");
        Assert.True(raiding > trading * 1.5, $"raiding earned {raiding:0} a year against {trading:0}");
    }

    [Fact]
    public void Hostile_ports_refuse_you_and_tortuga_never_does()
    {
        var career = Start();
        foreach (var nation in career.State.Standing.Keys.ToArray()) career.State.Standing[nation] = -100;
        career.LeavePort();
        foreach (var (key, town) in GameData.Rules.Data.Towns)
        {
            career.Player.MoveTo(career.Rules.Chart.Places[key], 0, 0);
            Assert.Equal(key, career.Offing);
            var reply = career.EnterPort();
            Assert.Equal(town.Haven || town.Independent, reply.Done);
            if (reply.Done) career.LeavePort();
        }
    }

    [Fact]
    public void Repairs_cost_money_and_days()
    {
        var career = Start();
        career.Company.Fortune = 5000;
        career.Player.Fit(hull: 0.4, sails: 0.5, guns: 6);
        var (day, cost) = (career.Day, career.RepairCost);
        Assert.True(cost > 200);
        Assert.True(career.Repair().Done);
        Assert.Equal((1.0, 1.0, 12), (career.Player.Hull, career.Player.Sails, career.Player.Guns));
        Assert.Equal(5000 - cost, career.Purse, 6);
        Assert.True(career.Day - day >= 10);

        // Half the money mends half the damage.
        career.Player.Fit(hull: 0.4);
        career.Company.Fortune = career.RepairCost / 2;
        career.Repair();
        Assert.Equal(0.7, career.Player.Hull, 3);
    }

    [Fact]
    public void A_captured_ship_follows_you_to_port_and_can_be_sold_there()
    {
        var career = Start();
        career.LeavePort();
        career.State.Peace = double.MaxValue;
        career.State.Vessels.RemoveAll(v => v.Trade != Trade.Merchant);
        var prey = career.State.Vessels.First(v => v.Kind == "merchantman");
        prey.Cargo[Good.Sugar] = 100;
        TrafficTests.Lay(career, prey, new Vec2(700, -900), new Vec2(60, 0));
        career.Player.Fit(crew: 60);
        career.World.Find(prey.Ship)!.Fate = Fate.Struck;
        career.Take(career.World.Find(prey.Ship)!);
        Assert.NotNull(career.Spoils);
        Assert.False(career.AtSea);

        // Her cargo doesn't fit, so some has to be left unless she is kept.
        career.TakeCargo(Good.Sugar, 1000);
        Assert.Equal(0, career.Room, 6);
        Assert.True(career.Spoils.Cargo[Good.Sugar] > 50);
        Assert.False(career.TakeCargo(Good.Sugar, 1).Done);
        Assert.True(career.TakeCargo(Good.Provisions, -4).Done); // swap some
        Assert.True(career.TakeCargo(Good.Sugar, 4).Done);
        Assert.True(career.DecidePrize(PrizeFate.Keep).Done);
        var men = career.Men;
        Assert.Equal(60, men);

        for (var i = 0; i < 300 * World.TicksPerSecond && career.Offing != "portRoyal"; i++)
            career.Step(new Command.SetHelm(career.Player.Id, Angles.Wrap180(Seamanship.Pilot(career.World, career.Rules.Chart, career.Player, "portRoyal") - career.Player.Heading) / 20));
        var prize = Assert.Single(career.State.Prizes);
        Assert.InRange((career.World.Find(prize.Ship)!.Position - career.Player.Position).Length, 5, 260);
        Assert.True(career.EnterPort().Done);
        Assert.False(career.SellPrize(prize).Done); // the sugar needs her hold
        while (career.Sell(Good.Sugar, 100).Done) career.Pass(20);
        var before = career.Company.Chest;
        Assert.True(career.SellPrize(prize).Done);
        Assert.True(career.Company.Chest > before + 500);
        Assert.Empty(career.State.Prizes);
        Assert.True(career.LeavePort().Done);
    }

    [Fact]
    public void Moving_to_another_ship_keeps_everyone_and_the_old_one()
    {
        var career = Start();
        career.Player.Fit(hull: 0.8, crew: 50);
        career.State.Prizes.Add(new Prize { Name = "Rosa", Kind = "brigantine", Hull = 0.6, Sails = 0.9, Guns = 14, Ship = -1 });
        var men = career.Men;
        Assert.True(career.ShiftFlag(career.State.Prizes[0]).Done);
        Assert.Equal(("brigantine", 0.6, 14, "Rosa"), (career.Player.Kind, career.Player.Hull, career.Player.Guns, career.State.Flagship));
        Assert.Equal(("Good Intent", 0.8), (career.State.Prizes[0].Name, career.State.Prizes[0].Hull));
        Assert.Equal(men, career.Men);
    }

    [Fact]
    public void A_smaller_flagship_must_have_room_for_everyone_after_manning_the_prizes()
    {
        var career = Start();
        career.State.Prizes.Add(new Prize { Name = "Rosa", Kind = "ship_of_the_line", Hull = 1, Sails = 1, Guns = 48, Ship = -1 });
        Assert.True(career.ShiftFlag(career.State.Prizes[0]).Done);
        var old = career.Player;
        var sloop = Assert.Single(career.State.Prizes);
        old.Fit(crew: career.Flagship.Crew);
        var men = career.Men;

        Assert.False(career.ShiftFlag(sloop).Done);
        Assert.Same(old, career.Player);
        Assert.Same(sloop, Assert.Single(career.State.Prizes));
        Assert.Equal(men, career.Men);

        var next = career.Rules.Ships[sloop.Kind];
        old.Fit(crew: next.Crew - next.MinCrew + career.Flagship.MinCrew);
        men = career.Men;
        Assert.True(career.ShiftFlag(sloop).Done);
        Assert.Equal(next.Crew, career.Player.Crew);
        Assert.Equal(men, career.Men);
    }
}
