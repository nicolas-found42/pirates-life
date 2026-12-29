using System.Text.Json.Nodes;
using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class CannonTradeTests
{
    [Fact]
    public void Cannon_trades_one_gun_at_a_time_and_has_its_own_stock()
    {
        var career = NationTests.Start();
        var here = career.State.InPort!;
        var port = career.State.Ports[here];
        var hold = career.Laden;
        var munitions = port.Stores[Good.Munitions];
        var guns = career.Player.Guns;
        var cash = port.Purse;
        var purse = career.Purse;
        var first = career.QuoteCannon();

        Assert.False(career.BuyCannon().Done);
        Assert.True(career.SellCannon().Done);
        Assert.Equal(guns - 1, career.Player.Guns);
        Assert.Equal(first.Sell, career.Company.Chest);
        Assert.Equal(cash - first.Sell, port.Purse);
        var second = career.QuoteCannon();
        Assert.Equal(first.Stock + 1, second.Stock);
        Assert.True(second.Buy > first.Sell);
        Assert.True(career.BuyCannon().Done);
        Assert.Equal(guns, career.Player.Guns);
        Assert.Equal(first.Stock, career.QuoteCannon().Stock);
        Assert.Equal(purse + first.Sell - second.Buy, career.Purse);
        Assert.Equal(cash - first.Sell + second.Buy, port.Purse);
        Assert.Equal(hold, career.Laden);
        Assert.Equal(munitions, port.Stores[Good.Munitions]);
    }

    [Fact]
    public void Stock_persists_through_saving_and_recovers_with_the_calendar()
    {
        var career = NationTests.Start();
        var key = career.State.InPort!;
        var initial = career.QuoteCannon();
        var port = career.State.Ports[key];
        port.CannonStock = 1;
        career.Player.Fit(guns: 0);
        Assert.True(career.BuyCannon().Done);
        Assert.False(career.BuyCannon().Done);

        var loaded = Career.Load(career.Rules, career.Save(), "Last cannon");
        Assert.Equal(1, loaded.Player.Guns);
        Assert.Equal(0, loaded.QuoteCannon().Stock);
        Assert.Equal(MoneyAfterTrade(career, key), MoneyAfterTrade(loaded, key));
        loaded.Pass(3);
        Assert.Equal(1, loaded.QuoteCannon().Stock);
        Assert.True(loaded.QuoteCannon().Buy <= career.QuoteCannon().Buy);
        loaded.Pass(3 * initial.Stock);
        Assert.Equal(initial.Stock, loaded.QuoteCannon().Stock);
    }

    private static (double Purse, double Merchant) MoneyAfterTrade(Career career, string key) =>
        (career.Purse, career.State.Ports[key].Purse);

    [Fact]
    public void Trade_rechecks_money_ship_and_access_at_the_counter()
    {
        var career = NationTests.Start();
        var port = career.State.Ports[career.State.InPort!];
        var guns = career.Player.Guns;
        port.Purse = 0;
        Assert.False(career.SellCannon().Done);
        Assert.Equal(guns, career.Player.Guns);
        (career.Company.Fortune, career.Company.Chest) = (0, 0);
        career.Player.Fit(guns: 1);
        Assert.False(career.BuyCannon().Done);
        Assert.Equal(1, career.Player.Guns);
        port.Purse = 100;
        Assert.True(career.SellCannon().Done);
        Assert.False(career.SellCannon().Done);
        Assert.Equal(0, career.Player.Guns);
        Assert.True(career.LeavePort().Done);
        Assert.False(career.BuyCannon().Done);
        Assert.False(career.SellCannon().Done);
    }

    [Fact]
    public void Neither_a_crown_yard_nor_division_replaces_sold_guns_for_free()
    {
        var career = NationTests.Start();
        career.With(Nation.England).Rank = 5;
        career.State.Standing[Nation.England] = 90;
        Assert.True(NationTests.Call(career, "portRoyal").Done);
        var guns = career.Player.Guns;
        var bid = career.QuoteCannon().Sell;
        Assert.True(career.SellCannon().Done);
        Assert.True(career.RepairCost > bid);

        (career.Company.Fortune, career.Company.Chest) = (0, bid);
        Assert.False(career.Repair().Done);
        Assert.Equal(bid, career.Purse);
        career.Player.Fit(hull: .8);
        Assert.True(career.Repair().Done);
        Assert.Equal(1, career.Player.Hull);
        Assert.Equal(guns - 1, career.Player.Guns);
        Assert.Equal(bid, career.Purse);
        Assert.True(career.Divide().Done);
        Assert.Equal(guns - 1, career.Player.Guns);
    }

    [Fact]
    public void Earlier_saves_get_ordinary_stock_and_invalid_inventory_is_rejected()
    {
        var career = NationTests.Start();
        var key = career.State.InPort!;
        var file = JsonNode.Parse(career.Save())!;
        var ports = file["career"]!["ports"]!.AsObject();
        foreach (var entry in ports)
        {
            var p = entry.Value!.AsObject();
            p.Remove("cannonStock");
            p.Remove("cannonStockDay");
        }
        var restored = Career.Load(career.Rules, file.ToJsonString(), "Earlier captain");
        Assert.Equal(career.QuoteCannon(), restored.QuoteCannon());
        ports[key]!["cannonStock"] = -1;
        Assert.Throws<DataFileException>(() => Career.Load(career.Rules, file.ToJsonString(), "Bad stock"));
    }
}
