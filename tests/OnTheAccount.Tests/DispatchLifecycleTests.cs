using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class DispatchLifecycleTests
{
    private static Career Home(Nation nation, ulong seed) => new(GameData.Rules, seed, homePort: true,
        profile: new CaptainProfile(Gender.Woman, 2, nation, Specialty.Gunnery));

    [Fact]
    public void A_diplomatic_offer_lapses_on_the_next_port_call_while_an_independent_order_can_sail()
    {
        var career = Home(Nation.England, 1);
        var offer = Assert.Single(career.Offers, m => m is { Kind: Errand.Escort, Decree: not null });
        var ship = career.ShipOf(offer)!;
        // The quoted voyage duration starts on acceptance. Waiting in port does not count against it.
        var quoted = career.Deadline(offer);
        career.Pass(offer.Days + 1);
        Assert.True(career.Day > quoted);
        Assert.Contains(offer, career.Offers);
        Assert.Null(career.CannotTake(offer));
        Assert.Equal(career.Day + offer.Days, career.Deadline(offer));
        Assert.Null(ship.Dispatch);
        Assert.True(ship.Lying);

        var accepted = Career.Load(career.Rules, career.Save(), "Accept after waiting");
        var contract = Assert.Single(accepted.Offers, m => m.Id == offer.Id);
        Assert.True(accepted.Accept(contract).Done);
        Assert.Equal(accepted.Day + offer.Days, contract.Until);
        Assert.Null(accepted.ShipOf(contract)!.Dispatch);
        Assert.True(accepted.LeavePort().Done);
        Assert.Equal(offer.Decree, accepted.ShipOf(contract)!.Dispatch?.Decree);

        var independent = new Decree(Nation.Spain, Nation.England, War: true, Local: 230);
        career.State.Decrees.Add(new Unsent(career.Day, independent));
        Assert.True(career.LeavePort().Done);
        Assert.False(career.Accept(offer).Done);
        Assert.True(career.EnterPort().Done);
        Assert.DoesNotContain(career.State.Missions, m => m.Id == offer.Id);
        Assert.False(career.Accept(offer).Done);
        Assert.DoesNotContain(career.State.Vessels, v => v.Dispatch?.Decree == offer.Decree);
        var other = Assert.Single(career.State.Vessels, v => v.Dispatch?.Decree == independent);
        Assert.False(other.Lying);
        Assert.NotEqual(ship.Id, other.Id);
        Assert.NotEqual(offer.To, other.To);
    }

    [Fact]
    public void Recalled_raiders_make_port_then_sail_on_fresh_orders()
    {
        var career = Home(Nation.Spain, 2);
        var offer = Assert.Single(career.Offers, m => m is { Kind: Errand.Escort, Decree: not null });
        Assert.True(career.Accept(offer).Done);
        Assert.True(career.LeavePort().Done);
        var courier = career.ShipOf(offer)!;
        var raiders = career.State.Vessels.Where(v => v.Prey == courier.Id).ToArray();
        Assert.Equal(2, raiders.Length);
        Assert.All(raiders, r => Assert.Equal(offer.To, r.To));
        courier.Along = 100_000; // Stage the arrivals. Recall, departure and the new routes use ordinary traffic updates.
        career.Pass(.2);
        Assert.Equal(Progress.Done, career.State.Missions.Single(m => m.Id == offer.Id).State);
        foreach (var ship in raiders)
        {
            Assert.Null(ship.Prey);
            Assert.Equal(ship.Nation, career.RulerOf(ship.To));
        }
        var homes = raiders.ToDictionary(v => v.Id, v => v.To);
        foreach (var ship in raiders) ship.Along = 100_000;
        career.Pass(.2);
        Assert.All(raiders, r => Assert.True(r.Lying));
        career.Pass(Math.Ceiling(raiders.Max(r => r.SailsOn)) - career.Day);
        career.Pass(.5); // The daily update gives orders after movement. Allow the ships to get under way.
        foreach (var raider in raiders)
        {
            Assert.Contains(raider, career.State.Vessels);
            Assert.Null(raider.Prey);
            Assert.False(raider.Lying);
            Assert.Equal(homes[raider.Id], raider.From);
            Assert.NotEqual(raider.From, raider.To);
            Assert.True(raider.Way.Length >= 2);
            Assert.True(raider.Along > 0);
        }
    }

    [Theory]
    [InlineData("barbados", 3, true)]
    [InlineData("martinique", 3, true)]
    [InlineData("havana", 44, false)]
    [InlineData("havana", 45, true)]
    public void Only_the_two_principals_hear_the_news_before_day_45(string port, int day, bool informed)
    {
        var career = NationTests.Start();
        Assert.True(career.LeavePort().Done);
        var pact = career.PactOf(Nation.England, Nation.France)!;
        Assert.True(pact.War);
        career.Proclaim(new Decree(Nation.England, Nation.France, War: false, Local: 210));
        Assert.True(pact.Heard);
        if (port == "havana")
        {
            Assert.True(NationTests.Call(career, port).Done);
            Assert.True(pact.Heard);
            Assert.True(career.LeavePort().Done);
            career.Pass(day - career.Day - career.Rules.Data.Trade.VisitDays);
        }
        Assert.True(NationTests.Call(career, port).Done);
        Assert.Equal(day, career.Day - pact.Since);
        Assert.False(pact.War);
        Assert.Equal(!informed, pact.Heard);
        var governor = career.RulerOf(port);
        bool ReportsPeace() => career.ReadGovernorRelations(governor, acknowledge: true).NewlyReported
            .Any(line => line.Contains("England") && line.Contains("France") && line.Contains("at peace"));
        Assert.Equal(informed, ReportsPeace());
        Assert.False(ReportsPeace());
    }
}
