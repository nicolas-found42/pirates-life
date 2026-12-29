using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class SubscriberShipTests
{
    private const string FrenchHarbour = "portDePaix";

    [Fact]
    public void The_paymaster_takes_a_local_unpromised_warship_on_a_real_voyage()
    {
        var career = NationTests.Start();
        Assert.True(NationTests.Call(career, FrenchHarbour).Done);
        var vessel = LocalWarship(career);
        var fleet = career.State.Vessels.Count;

        var reply = career.DispatchPayShip(FrenchHarbour);
        Assert.True(reply.Done, reply.Text);
        Assert.Same(vessel, career.PayShip);
        Assert.Equal(fleet, career.State.Vessels.Count);
        Assert.Equal(FrenchHarbour, vessel.From);
        Assert.NotEqual(vessel.From, vessel.To);
        Assert.False(vessel.Lying);
        Assert.True(vessel.Way.Length > 1);
        Assert.Contains(career.PlaceName(vessel.To), reply.Text);

        var replay = Career.Load(career.Rules, career.Save(), "outbound paymaster");
        Assert.Equal(vessel.Id, replay.PayShip?.Id);
        Assert.True(career.LeavePort().Done);
        career.Step();
        Assert.True(vessel.Ship >= 0);
        Assert.NotNull(career.World.Find(vessel.Ship));
    }

    [Fact]
    public void A_charter_preserves_other_orders_and_expires_on_loss_without_a_replacement()
    {
        var career = NationTests.Start();
        Assert.True(NationTests.Call(career, FrenchHarbour).Done);
        var vessel = LocalWarship(career);
        var dispatch = new Dispatch("petitGoave", Consignment.Supplies, null);
        foreach (var reserved in career.State.Vessels.Where(v => v.Nation == Nation.France && v.From == FrenchHarbour && v.Lying))
            reserved.Dispatch = dispatch;

        var fleet = career.State.Vessels.Count;
        var replacements = career.State.Replacements.Count;
        Assert.True(career.DispatchPayShip(FrenchHarbour).Done);
        var charter = Assert.IsType<Vessel>(career.PayShip);
        Assert.NotEqual(vessel.Id, charter.Id);
        Assert.Same(dispatch, vessel.Dispatch);
        Assert.Equal(fleet + 1, career.State.Vessels.Count);
        Assert.Equal(0, charter.Gold);
        Assert.False(career.DispatchPayShip(FrenchHarbour).Done);

        career.Lose(charter);
        Assert.Null(career.PayShip);
        Assert.Equal(fleet, career.State.Vessels.Count);
        Assert.Equal(replacements, career.State.Replacements.Count);
        Assert.False(career.DispatchPayShip(FrenchHarbour).Done);
        career.Pass(15);
        Assert.True(career.DispatchPayShip(FrenchHarbour).Done);
    }

    [Fact]
    public void A_paid_hunter_uses_an_existing_ship_and_does_not_make_its_crown_hostile()
    {
        var career = NationTests.Start();
        var fleet = career.State.Vessels.Count;
        var before = career.State.Standing.ToArray();
        career.HireAccountHunter();
        var hunter = Assert.IsType<Vessel>(career.AccountHunter);
        Assert.False(hunter.Hunting);
        Assert.False(hunter.Lying);
        Assert.Equal(fleet, career.State.Vessels.Count);
        Assert.All(before, row => Assert.Equal(row.Value, career.State.Standing[row.Key]));
        career.HireAccountHunter();
        Assert.Same(hunter, career.AccountHunter);
        Assert.Equal(hunter.Id, Career.Load(career.Rules, career.Save(), "paid hunter").AccountHunter?.Id);

        career.Lose(hunter);
        Assert.Null(career.AccountHunter);
        career.Pass(2);
        Assert.Null(career.AccountHunter);
    }

    [Fact]
    public void An_untouched_charter_finishes_its_route_and_its_slot_can_be_used_again()
    {
        var career = NationTests.Start();
        Assert.True(NationTests.Call(career, FrenchHarbour).Done);
        foreach (var ship in career.State.Vessels.Where(v => v.Nation == Nation.France && v.From == FrenchHarbour && v.Lying))
            ship.Dispatch = new Dispatch("petitGoave", Consignment.Supplies, null);
        Assert.True(career.DispatchPayShip(FrenchHarbour).Done);
        var charter = Assert.IsType<Vessel>(career.PayShip);
        Assert.Equal(charter.Id, career.State.SubscriberCharter);
        var loaded = Career.Load(career.Rules, career.Save(), "chartered pay ship");
        charter = Assert.IsType<Vessel>(loaded.PayShip);
        // The route has been sailed. Let the normal movement and arrival finish it.
        charter.Along = Enumerable.Range(1, charter.Way.Length - 1).Sum(i => (charter.Way[i] - charter.Way[i - 1]).Length);
        loaded.Pass(.5);
        Assert.Null(loaded.PayShip);
        Assert.Null(loaded.State.SubscriberCharter);
        Assert.DoesNotContain(charter, loaded.State.Vessels);
        Assert.Null(Career.Load(loaded.Rules, loaded.Save(), "the charter returned").PayShip);
    }

    [Fact]
    public void An_armed_paid_hunter_chases_even_with_its_crown_at_peace()
    {
        var career = NationTests.Start();
        career.State.Peace = 0;
        Assert.True(career.LeavePort().Done);
        career.HireAccountHunter();
        var hunter = Assert.IsType<Vessel>(career.AccountHunter);
        Assert.False(career.Hostile(hunter.Nation));
        Assert.False(career.Outlawed);
        career.Player.Fit(crew: career.Player.Class.MinCrew, guns: 0);
        hunter.Kind = "frigate";
        var kind = career.Rules.Ships[hunter.Kind];
        hunter.Crew = kind.Crew;
        hunter.Guns = kind.Guns;
        var at = career.Rules.Chart.Clear(new Vec2(0, 0));
        TrafficTests.Lay(career, hunter, at, new Vec2(350, 0));
        var captain = career.World.Captains.Single(c => c.Ship.Id == hunter.Ship);
        Assert.Equal(Behaviour.Raider, captain.Behaviour);
    }

    [Fact]
    public void A_hostile_anchorage_uses_the_current_ruler_to_offer_a_pay_ship()
    {
        var career = NationTests.Start();
        Assert.True(career.LeavePort().Done);
        const string port = "baracoa";
        career.Player.MoveTo(career.Rules.Chart.Places[port], 0, 0);
        Assert.False(career.DispatchPayShip(port).Done);

        career.State.Ports[port].Ruler = Nation.France;
        career.State.Standing[Nation.France] = -100;
        Assert.Equal(port, career.ClosedHarbour);
        var reply = career.DispatchPayShip(port);
        Assert.True(reply.Done, reply.Text);
        Assert.Equal(port, career.PayShip?.From);
        Assert.True(career.AtSea);
    }

    private static Vessel LocalWarship(Career career)
    {
        var at = career.Rules.Chart.Places[FrenchHarbour];
        var vessel = career.State.Vessels.First(v => v.Nation == Nation.France && v.Trade == Trade.Warship && v.Dispatch is null);
        vessel.From = vessel.To = FrenchHarbour;
        vessel.Lying = true;
        vessel.Way = [];
        vessel.Along = 0;
        vessel.Position = at;
        return career.State.Vessels.First(v => v.From == FrenchHarbour && v.Nation == Nation.France && v.Trade == Trade.Warship &&
            v.Lying && !v.Hunting && v.Dispatch is null && !career.State.Missions.Any(m => m.Vessel == v.Id));
    }
}
