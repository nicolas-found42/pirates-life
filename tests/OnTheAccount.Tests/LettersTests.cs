using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class LettersTests
{
    private const string Target = "havana";
    private static Career AtCustoms()
    {
        var career = new Career(GameData.Rules, 15);
        career.Stand(GameData.Chart.Places[Target], 0);
        career.State.Standing[Nation.Spain] = -75;
        career.Company.Cargo[Good.Sugar] = 25;
        return career;
    }

    [Fact]
    public void Small_runs_alert_the_watch_even_across_a_save_and_seizures_earn_no_favours()
    {
        var c = AtCustoms();
        Assert.Equal(Target, c.ClosedHarbour);
        var single = c.Boatload(Good.Sugar, 1)!;
        var full = c.Boatload(Good.Sugar, 15)!;
        Assert.True(full.Risk > single.Risk);
        Assert.True(single.Pesos > c.Ask(Target, Good.Sugar).Sell);
        c.Smuggle(Good.Sugar, 1);
        Assert.Equal(.25, c.Day);
        var risk = c.Boatload(Good.Sugar, 1)!.Risk;
        Assert.True(risk > single.Risk);
        c = Career.Load(GameData.Rules, c.Save(), "Boat");
        Assert.Equal(risk, c.Boatload(Good.Sugar, 1)!.Risk);
        var port = c.State.Ports[Target];
        port.Inspection = 2000; // Certain seizure even with one ton.
        var before = c.Company.Chest;
        var standing = c.State.Standing[Nation.Spain];
        Assert.False(c.Smuggle(Good.Sugar, 1).Done);
        Assert.Equal(23, c.Company.Cargo[Good.Sugar]);
        Assert.Equal(before, c.Company.Chest);
        Assert.True(c.State.Standing[Nation.Spain] < standing);
        Assert.All(c.State.Standing.Where(s => s.Key != Nation.Spain), s => Assert.Equal(0, s.Value));
        port.Inspection = 15;
        c.Pass(21);
        Assert.Equal(0, port.Inspection);
    }

    [Fact]
    public void Treaties_improve_both_prices_but_cannot_pay_for_trading_in_circles()
    {
        var c = new Career(GameData.Rules, 17);
        var port = c.State.Ports[c.State.InPort!];
        var old = c.Ask(Good.Sugar);
        port.TreatyUntil = 120;
        var current = c.Ask(Good.Sugar);
        Assert.True(current.Buy < old.Buy && current.Sell > old.Sell && current.Buy > current.Sell);
        var before = c.Purse;
        Assert.True(c.Buy(Good.Sugar, 4).Done);
        Assert.True(c.Sell(Good.Sugar, 4).Done);
        Assert.True(c.Purse < before);
        var left = c.Company.Cargo[Good.Provisions];
        Assert.True(c.Sell(Good.Provisions, .25).Done);
        Assert.Equal(left - .25, c.Company.Cargo[Good.Provisions]);
    }

    private static Vessel EnRoute(Career c, Consignment purpose)
    {
        var ship = c.State.Vessels[0];
        c.State.Vessels.RemoveAll(v => v != ship);
        ship.From = "santiago";
        ship.To = Target;
        ship.Position = GameData.Chart.Places[Target];
        ship.Way = [ship.Position];
        ship.Lying = false;
        ship.Dispatch = new Dispatch(Target, purpose, null);
        return ship;
    }

    [Theory, InlineData(Consignment.Governor), InlineData(Consignment.Soldiers), InlineData(Consignment.Supplies),
        InlineData(Consignment.Treaty), InlineData(Consignment.Settlers)]
    public void A_dispatch_changes_the_intended_port_when_its_carrier_arrives(Consignment purpose)
    {
        var c = new Career(GameData.Rules, 21);
        var ship = EnRoute(c, purpose);
        ship.Cargo[Good.Provisions] = 8;
        var port = c.State.Ports[Target];
        var (governor, men, fort, wealth, people) = (port.Governor, port.Garrison, port.Fort, port.Wealth, port.Population);
        (port.Tidings, port.TidingsUntil) = ("Storm damage", 8);
        c.Pass(.5);
        Assert.True(ship.Lying);
        Assert.Null(ship.Dispatch);
        Assert.Equal(1, port.Deliveries);
        switch (purpose)
        {
            case Consignment.Soldiers: Assert.Equal(men + 45, port.Garrison); Assert.True(port.Fort >= fort); break;
            case Consignment.Settlers: Assert.Equal(people + 110, port.Population); break;
            case Consignment.Treaty: Assert.True(port.TreatyUntil > 120); break;
            case Consignment.Governor: Assert.NotEqual(governor, port.Governor); break;
            case Consignment.Supplies: Assert.Equal(wealth + 8, port.Wealth); Assert.Equal("Storm damage", port.Tidings); break;
        }
    }

    [Fact]
    public void The_port_only_misses_a_lost_cargo_when_due_and_only_the_missing_goods_go_up()
    {
        var c = new Career(GameData.Rules, 7);
        var ship = EnRoute(c, Consignment.Soldiers);
        ship.Cargo[Good.Cocoa] = 7;
        var port = c.State.Ports[Target];
        port.Garrison = 10;
        c.Lose(ship);
        Assert.Single(port.Expected);
        var price = c.PriceAt(Target, Good.Cocoa, 100);
        var other = c.PriceAt(Target, Good.Tobacco, 100);
        c.Pass(1);
        Assert.Empty(port.RaidUntil);
        Assert.DoesNotContain(ship.Name, port.Tidings);
        c = Career.Load(GameData.Rules, c.Save(), "Lost");
        c.Pass(1);
        port = c.State.Ports[Target];
        Assert.Contains(ship.Name, port.Tidings);
        Assert.Contains("reinforcements", port.Tidings);
        Assert.True(price < c.PriceAt(Target, Good.Cocoa, 100));
        Assert.Equal(other, c.PriceAt(Target, Good.Tobacco, 100));
        c.State.Replacements.Clear();
        c.Pass(60);
        Assert.Equal(price, c.PriceAt(Target, Good.Cocoa, 100));
        Assert.Equal(10, port.Garrison);
    }

    [Fact]
    public void A_released_ship_keeps_her_orders()
    {
        var c = new Career(GameData.Rules, 7);
        var ship = EnRoute(c, Consignment.Governor);
        c.LeavePort();
        TrafficTests.Lay(c, ship, default, new Vec2(60, 0), Target);
        c.Take(c.World.Find(ship.Ship)!);
        Assert.True(c.DecidePrize(PrizeFate.LetGo).Done);
        Assert.Equal(Consignment.Governor, ship.Dispatch!.Purpose);
        Assert.Empty(c.State.Ports[Target].Expected);
    }

    [Fact]
    public void A_regular_contact_replaces_rounded_hearsay_with_a_copy_of_the_letter()
    {
        var c = new Career(GameData.Rules, 11);
        c.State.Vessels.Clear();
        var port = c.State.Ports[Target];
        port.Post["santiago"] = new Report("santiago", "Swift", 0, 1400, 60, 21, 3900, "Governor", "Relief",
            Career.Goods.ToDictionary(g => g, _ => 44));
        c.Stand(GameData.Chart.Places[Target], 0);
        Assert.True(c.EnterPort().Done);
        Assert.True(c.Knows("santiago")!.Approximate);
        Assert.Equal(45, c.Knows("santiago")!.Prices[Good.Cocoa]);
        Assert.DoesNotContain(c.Rumours(), r => r.Contains("Your own visit"));
        c.LeavePort();
        Assert.True(c.EnterPort().Done);
        Assert.False(c.Knows("santiago")!.Approximate);
        Assert.Equal(44, c.Knows("santiago")!.Prices[Good.Cocoa]);
    }
}
