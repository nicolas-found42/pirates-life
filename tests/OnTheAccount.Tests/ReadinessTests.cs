using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class ReadinessTests
{
    private const string Target = "havana";

    private static (Career Career, Vessel Ship) EnRoute(Consignment purpose)
    {
        var career = NationTests.Start(15);
        var trade = purpose is Consignment.Supplies or Consignment.Treasure ? Trade.Merchant : Trade.Warship;
        var ship = career.State.Vessels.First(v => v.Nation == Nation.Spain && v.Trade == trade);
        career.State.Vessels.RemoveAll(v => v != ship);
        (ship.From, ship.To, ship.Position) = ("santiago", Target, GameData.Chart.Places[Target]);
        (ship.Way, ship.Along, ship.Lying) = ([ship.Position], 0, false);
        var allotment = purpose switch { Consignment.Payroll => 500, Consignment.Treasure => 1500, _ => 0 };
        ship.Dispatch = new Dispatch(Target, purpose, null, Recipient: Nation.Spain, Payroll: allotment);
        ship.Gold = purpose == Consignment.Treasure ? 1650 : 650;
        ship.Cargo[Good.Munitions] = 8;
        return (career, ship);
    }

    [Theory, InlineData(Consignment.Soldiers, .18), InlineData(Consignment.Supplies, .16), InlineData(Consignment.Payroll, .16)]
    public void Intercepted_military_shipments_weaken_the_port_only_after_they_are_due(Consignment purpose, double loss)
    {
        var (career, ship) = EnRoute(purpose);
        var port = career.State.Ports[Target];
        var garrison = port.Garrison;
        career.Lose(ship, byPlayer: true);
        var overdue = Assert.Single(port.Expected);
        Assert.Equal(purpose, overdue.Defence);
        Assert.Equal(0, port.DefenceLoss);
        career.Pass(1);
        career = Career.Load(GameData.Rules, career.Save(), "Military shortage");
        port = career.State.Ports[Target];
        Assert.Equal(0, port.DefenceLoss);
        career.Pass(1);
        Assert.Equal(loss, port.DefenceLoss);
        Assert.Equal(garrison, port.Garrison);
        Assert.Equal(0, port.Deliveries);
        Assert.Contains(ship.Name, port.Tidings);
        Assert.Equal(25 + career.Day, port.RaidUntil[Good.Munitions]);
    }

    [Theory, InlineData(Consignment.Soldiers, .18), InlineData(Consignment.Supplies, .16), InlineData(Consignment.Payroll, .16)]
    public void Military_shipments_restore_readiness_on_arrival(Consignment purpose, double restored)
    {
        var (career, ship) = EnRoute(purpose);
        var port = career.State.Ports[Target];
        port.DefenceLoss = .40;
        var purse = port.Purse;
        career.Pass(.5);
        Assert.True(ship.Lying);
        Assert.Equal(1, port.Deliveries);
        Assert.Equal(.40 - restored, port.DefenceLoss, 8);
        if (purpose == Consignment.Payroll) Assert.Equal(purse + 500, port.Purse);
    }

    [Fact]
    public void Delays_stack_up_to_half_strength_and_the_garrison_recovers()
    {
        var (career, ship) = EnRoute(Consignment.Soldiers);
        var port = career.State.Ports[Target];
        career.Lose(ship);
        var overdue = Assert.Single(port.Expected);
        port.Expected.AddRange(Enumerable.Repeat(overdue, 5));
        career.State.Replacements.Clear();
        career.Pass(2);
        Assert.Equal(.5, port.DefenceLoss);
        career.Pass(30);
        Assert.Equal(.41, port.DefenceLoss, 8);
        career.Pass(150);
        Assert.Equal(0, port.DefenceLoss);
    }

    [Fact]
    public void Payrolls_leave_port_with_a_real_allotment_for_the_garrison()
    {
        var career = NationTests.Start(7);
        Vessel? PayrollShip() => career.State.Vessels.Find(v => v.Dispatch?.Purpose == Consignment.Payroll);
        for (var i = 0; i < 240 && PayrollShip() is null; i++) career.Pass(1);
        var ship = Assert.IsType<Vessel>(PayrollShip());
        var dispatch = Assert.IsType<Dispatch>(ship.Dispatch);
        Assert.False(ship.Lying);
        Assert.Equal(Trade.Warship, ship.Trade);
        Assert.Equal(ship.To, dispatch.Destination);
        Assert.Equal(GameData.Rules.Data.Towns[ship.To].Nation, dispatch.Recipient);
        Assert.InRange(dispatch.Payroll, 240, 1200);
        Assert.True(ship.Gold > dispatch.Payroll);
        Assert.Contains("payroll", career.Purpose(ship));
    }

    [Theory, InlineData(Consignment.Payroll), InlineData(Consignment.Supplies), InlineData(Consignment.Soldiers)]
    public void Released_ships_can_carry_what_the_captain_actually_leaves_them(Consignment purpose)
    {
        var (career, ship) = EnRoute(purpose);
        Assert.True(career.LeavePort().Done);
        TrafficTests.Lay(career, ship, new Vec2(-900, 0), new Vec2(120, 0), Target);
        var hull = career.World.Find(ship.Ship)!;
        var purse = career.State.Ports[Target].Purse;
        var chest = career.Company.Chest;
        career.Take(hull);
        if (purpose == Consignment.Supplies) Assert.True(career.TakeCargo(Good.Munitions, 8).Done);
        Assert.True(career.DecidePrize(PrizeFate.LetGo).Done);
        if (purpose == Consignment.Payroll) Assert.Equal(chest + 650, career.Company.Chest);

        hull.MoveTo(GameData.Chart.Places[Target], 90, 0);
        Assert.True(NationTests.Call(career, "portRoyal").Done);
        Assert.True(ship.Lying);
        var port = career.State.Ports[Target];
        if (purpose == Consignment.Soldiers)
        {
            Assert.Equal(1, port.Deliveries);
            Assert.Equal(0, port.DefenceLoss);
        }
        else
        {
            Assert.Equal(0, port.Deliveries);
            Assert.True(port.DefenceLoss > .14);
            if (purpose == Consignment.Payroll) Assert.Equal(purse, port.Purse, 8);
        }
    }

    [Theory, InlineData(Consignment.Payroll, false), InlineData(Consignment.Payroll, true),
        InlineData(Consignment.Supplies, false), InlineData(Consignment.Supplies, true)]
    public void Refuge_preserves_the_actual_payload_and_intended_destination(Consignment purpose, bool robbed)
    {
        const string refuge = "santiago";
        var (career, ship) = EnRoute(purpose);
        var defense = career.State.Ports[Target];
        var shelter = career.State.Ports[refuge];
        defense.DefenceLoss = .4;
        ship.Cargo[Good.Tobacco] = 5;
        if (robbed)
        {
            ship.Gold = 0;
            ship.Cargo[Good.Munitions] = 0;
        }
        var (gold, stores) = (ship.Gold, ship.Cargo[Good.Munitions]);
        ship.To = refuge;
        ship.Position = GameData.Chart.Places[refuge];
        ship.Way = [ship.Position];

        career.Pass(.5);
        Assert.True(ship.Lying);
        Assert.Equal(refuge, ship.From);
        Assert.Equal(0, shelter.Deliveries);
        Assert.False(shelter.Landings.ContainsKey(Good.Munitions) && purpose == Consignment.Supplies);
        Assert.Equal(5, shelter.Landings[Good.Tobacco].Tons);
        Assert.Equal(Target, ship.Dispatch?.Destination);
        Assert.Equal(0, defense.Deliveries);

        career.Pass(2.5);
        Assert.False(ship.Lying);
        Assert.Equal(Target, ship.To);
        if (purpose == Consignment.Payroll) Assert.Equal(gold, ship.Gold);
        if (purpose == Consignment.Supplies)
        {
            Assert.Equal(stores, ship.Cargo.GetValueOrDefault(Good.Munitions));
            Assert.Equal(0, ship.Cargo.GetValueOrDefault(Good.Tobacco));
        }

        ship.Position = GameData.Chart.Places[Target];
        ship.Way = [ship.Position];
        var loss = defense.DefenceLoss;
        career.Pass(.5);
        Assert.True(ship.Lying);
        Assert.Equal(Target, ship.From);
        Assert.Equal(robbed ? 0 : 1, defense.Deliveries);
        Assert.Equal(robbed ? Math.Min(.5, loss + .16) : loss - .16, defense.DefenceLoss, 8);
    }

    [Theory, InlineData(1650, 1500), InlineData(825, 825), InlineData(0, 0)]
    public void Treasure_keeps_only_the_remaining_gold_through_shelter_and_delivers_it_once(int remaining, int delivered)
    {
        var (career, ship) = EnRoute(Consignment.Treasure);
        ship.Gold = remaining;
        ship.To = "santiago";
        ship.Position = GameData.Chart.Places[ship.To];
        ship.Way = [ship.Position];
        career.Pass(.5);
        Assert.True(ship.Lying);
        Assert.Equal(Target, ship.Dispatch?.Destination);
        Assert.Equal(0, career.State.Ports["santiago"].Deliveries);
        Assert.Equal(remaining, ship.Gold);

        career.Pass(2.5);
        Assert.False(ship.Lying);
        Assert.Equal(Target, ship.To);
        Assert.Equal(remaining, ship.Gold);
        ship.Position = GameData.Chart.Places[Target];
        ship.Way = [ship.Position];
        var port = career.State.Ports[Target];
        var purse = port.Purse;
        career.Pass(.5);
        Assert.True(ship.Lying);
        Assert.Null(ship.Dispatch);
        Assert.Equal(purse + delivered * .25, port.Purse, 8);
        Assert.Equal(delivered > 0 ? 1 : 0, port.Deliveries);
    }

    [Fact]
    public void Releasing_a_treasure_ship_restores_the_gold_left_under_terms()
    {
        var (career, ship) = EnRoute(Consignment.Treasure);
        Assert.True(career.LeavePort().Done);
        TrafficTests.Lay(career, ship, new Vec2(-900, 0), new Vec2(120, 0), Target);
        var chest = career.Company.Chest;
        career.Take(career.World.Find(ship.Ship)!, share: .5);
        Assert.True(career.DecidePrize(PrizeFate.LetGo).Done);
        Assert.Equal(chest + 825, career.Company.Chest);
        Assert.Equal(825, ship.Gold);
    }

    [Fact]
    public void Honored_terms_leave_part_of_a_payroll_on_the_ship()
    {
        var (career, ship) = EnRoute(Consignment.Payroll);
        Assert.True(career.LeavePort().Done);
        TrafficTests.Lay(career, ship, new Vec2(-900, 0), new Vec2(120, 0), Target);
        var hull = career.World.Find(ship.Ship)!;
        var port = career.State.Ports[Target];
        var purse = port.Purse;
        career.Take(hull, share: .5);
        Assert.True(career.DecidePrize(PrizeFate.LetGo).Done);
        Assert.Equal(325, ship.Gold);
        hull.MoveTo(GameData.Chart.Places[Target], 90, 0);
        Assert.True(NationTests.Call(career, "portRoyal").Done);
        Assert.True(ship.Lying);
        Assert.InRange(port.Purse, purse + 310, purse + 325);
        Assert.InRange(port.DefenceLoss, .04, .056);
    }

    [Theory, InlineData(Consignment.Governor), InlineData(Consignment.Soldiers), InlineData(Consignment.Treaty), InlineData(Consignment.Payroll)]
    public void Orders_for_the_wrong_crown_have_no_effect_when_they_arrive(Consignment purpose)
    {
        var (career, ship) = EnRoute(purpose);
        var port = career.State.Ports[Target];
        port.DefenceLoss = .25;
        port.Ruler = Nation.England;
        var before = (port.Governor, port.Garrison, port.Fort, port.TreatyUntil, port.Purse, port.DefenceLoss, port.Deliveries);
        career.Pass(.5);
        Assert.True(ship.Lying);
        Assert.Equal(before, (port.Governor, port.Garrison, port.Fort, port.TreatyUntil, port.Purse, port.DefenceLoss, port.Deliveries));
    }

    [Fact]
    public void Late_reinforcements_for_the_wrong_crown_do_not_weaken_the_garrison()
    {
        var (career, ship) = EnRoute(Consignment.Soldiers);
        career.Lose(ship);
        var port = career.State.Ports[Target];
        port.Ruler = Nation.England;
        Assert.Single(port.Expected);
        career.Pass(2);
        Assert.Empty(port.Expected);
        Assert.Empty(port.RaidUntil);
        Assert.Equal(0, port.DefenceLoss);
    }
}
