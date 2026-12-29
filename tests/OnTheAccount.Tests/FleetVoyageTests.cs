using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

/// <summary>Whole voyages where a command, a berth or a share changes hands.</summary>
public class FleetVoyageTests
{
    private static Prize PrizeFor(Career career, string name = "Mistral")
    {
        var prize = new Prize { Name = name, Kind = career.Player.Kind, Hull = 1, Sails = 1, Guns = career.Flagship.Guns, Ship = -1 };
        career.State.Prizes.Add(prize);
        return prize;
    }

    private static Career Begin()
    {
        var career = NationTests.Start(3);
        career.Company.Fortune = 3000;
        return career;
    }

    [Fact]
    public void An_officer_can_only_serve_one_ship_and_crew_transfers_conserve_hands()
    {
        var career = Begin();
        var captain = OfficerTests.Hire(career, Job.Navigator);
        var first = PrizeFor(career);
        var second = PrizeFor(career, "Ibis");
        var count = career.Men;
        var before = career.PassageDays("portRoyal");
        Assert.True(career.Assign(first, captain).Done);
        Assert.False(career.Has(Job.Navigator));
        Assert.False(career.SellPrize(first).Done);
        Assert.False(career.Assign(second, captain).Done);
        Assert.False(career.DismissOfficer(captain).Done);
        Assert.True(career.PassageDays("portRoyal") > before);
        var min = career.Flagship.MinCrew;
        Assert.False(career.SetPrizeCrew(first, min - 1).Done);
        Assert.False(career.SetPrizeCrew(first, career.BerthLimit + 1).Done);
        Assert.True(career.SetPrizeCrew(first, min + 2).Done);
        Assert.Equal(count, career.Men);
        Assert.True(career.ShiftFlag(first).Done);
        Assert.Equal(count, career.Men);
        var command = Assert.IsType<Prize>(career.CommandOf(captain));
        Assert.NotSame(first, command);
        Assert.Equal(min, career.PrizeCrew(command));
        Assert.True(career.Assign(command, null).Done);
        Assert.True(career.Has(Job.Navigator));
        Assert.Equal(before, career.PassageDays("portRoyal"));
        Assert.True(career.LeavePort().Done);
        Assert.False(career.Assign(second, captain).Done);
        career.Step(new Command.Brew(career.Player.Position + new Vec2(550, 0), 420, 600));
        Assert.Contains(captain.Name, career.NavigatorWarning);
    }

    [Fact]
    public void A_quartermaster_gets_more_for_the_cargo_without_changing_the_captains_quarter()
    {
        var career = Begin();
        var quartermaster = OfficerTests.Hire(career, Job.Quartermaster);
        var navigator = OfficerTests.Hire(career, Job.Navigator);
        var keep = PrizeFor(career);
        var sell = PrizeFor(career, "Drake");
        career.Company.Cargo[Good.Sugar] = 4;
        career.Company.Chest = 2000;
        Assert.True(career.Assign(keep, quartermaster).Done);
        var without = career.Forecast();
        Assert.True(career.Assign(keep, navigator).Done);
        var forecast = career.Forecast();
        Assert.True(forecast.Extra > without.Extra);
        Assert.True(forecast.Each > without.Each);
        Assert.Equal((forecast.Chest + forecast.Extra) / 4, forecast.Yours);
        var purse = career.Company.Fortune;
        Assert.True(career.Divide().Done);
        Assert.Equal(purse + forecast.Yours, career.Company.Fortune);
        Assert.Equal(forecast.Staying, career.Men);
        Assert.Same(keep, Assert.Single(career.State.Prizes));
        Assert.DoesNotContain(sell, career.State.Prizes);
        Assert.Same(navigator, career.Skipper(keep));
        Assert.Same(quartermaster, career.Aboard(Job.Quartermaster));
        Assert.Equal(career.Men, career.Company.Shares);
    }

    [Fact]
    public void Every_port_can_launch_all_six_ships_without_stacking_the_hulls()
    {
        var career = Begin();
        for (var i = 1; i <= 5; i++) PrizeFor(career, $"Sister {i}");
        foreach (var port in career.Rules.Data.Towns.Keys)
        {
            Assert.True(NationTests.Call(career, port).Done, port);
            Assert.True(career.LeavePort().Done);
            career.Step();
            List<Vec2> others = [career.Player.Position];
            foreach (var prize in career.State.Prizes)
            {
                var at = career.World.Find(prize.Ship)!.Position;
                Assert.True(others.All(p => (p - at).Length >= 40), $"{port}, {prize.Name}");
                Assert.True(career.Rules.Chart.FromShore(at) > 0 && career.Rules.Chart.FromShoal(at) > 0, port);
                others.Add(at);
            }
        }
    }

    [Fact]
    public void Losing_both_ships_in_one_volley_cannot_revive_the_prize_or_its_captain()
    {
        var career = Begin();
        var navigator = OfficerTests.Hire(career, Job.Navigator);
        var prize = PrizeFor(career);
        Assert.True(career.Assign(prize, navigator).Done);
        Assert.True(career.LeavePort().Done);
        career.Step();
        career.Player.Fit(hull: 0);
        career.World.Find(prize.Ship)!.Fit(hull: 0);
        career.Step(new Command.CutClock(true), new Command.SetClock(ClockSpeed.Engagement));
        Assert.NotNull(career.Scene);
        Assert.Empty(career.State.Prizes);
        Assert.Empty(career.State.Officers);
        Assert.Contains(navigator.Id, career.State.DepartedOfficers);
        Assert.Contains(career.Log, line => line.Text.Contains(navigator.Name) && line.Text.Contains(prize.Name) && line.Text.Contains("lost"));
        Assert.Single(career.State.Wrecks, wreck => wreck.Ship == prize.Ship);
    }

    [Fact]
    public void A_loyal_shipmate_cuts_the_wait_on_a_beach_and_the_choice_shows_the_shorter_time()
    {
        var career = Begin();
        var officer = OfficerTests.Hire(career, Job.Navigator);
        officer.Loyalty = 90;
        Assert.True(career.LeavePort().Done);
        var before = career.Day;
        career.Defeated(null, sunk: true);
        var step = career.Scene!.Now!;
        Assert.Contains(officer.Name, step.Story);
        var days = career.Rules.Data.Loss.MostDays;
        var wait = days - Math.Floor(days / 3.0);
        Assert.Contains($"{wait:0} days", step.Choices.Single(c => c.Key == "wait").Detail);
        career.Choose("wait");
        Assert.Equal(wait, career.Day - before, 6);
        Assert.Contains(officer.Name, career.Loss!.Next);
    }

    [Fact]
    public void An_officers_lead_needs_a_sponsor_and_carries_real_cargo_and_consequences()
    {
        var career = Begin();
        var officer = OfficerTests.Hire(career, Job.Quartermaster);
        Mission? lead = null;
        foreach (var port in career.Rules.Data.Towns.Keys)
        {
            if (!NationTests.Call(career, port).Done) continue;
            lead = career.Offers.SingleOrDefault(o => o.Giver == Giver.Officer && o.Kind == Errand.Freight && career.CannotTake(o) is null);
            if (lead is not null) break;
        }
        Assert.NotNull(lead);
        Assert.Equal(officer.Id, lead.Sponsor);
        Assert.Contains(officer.Name, career.MissionBrief(lead));
        Assert.Single(career.Offers, o => o.Kind == lead.Kind && o.To == lead.To);
        var prize = PrizeFor(career);
        Assert.True(career.Assign(prize, officer).Done);
        Assert.False(career.Accept(lead).Done);
        Assert.True(career.Assign(prize, null).Done);
        var cargo = lead.Cargo!.Value;
        var tons = career.Company.Cargo[cargo];
        Assert.True(career.Accept(lead).Done);
        Assert.Equal(tons + lead.Tons, career.Company.Cargo[cargo]);
        var loaded = Career.Load(GameData.Rules, career.Save(), "Promise");
        var loyalty = officer.Loyalty;
        Assert.True(career.Abandon(lead).Done);
        Assert.True(officer.Loyalty < loyalty);
        Assert.Equal(tons, career.Company.Cargo[cargo]);
        Assert.False(career.Abandon(lead).Done);
        var gold = loaded.Company.Chest;
        Assert.True(NationTests.Call(loaded, lead.To).Done);
        Assert.Equal(gold + lead.Pay, loaded.Company.Chest);
        Assert.True(loaded.Aboard(Job.Quartermaster)!.Loyalty > loyalty);
        Assert.Empty(loaded.Orders);
    }

    [Fact]
    public void A_save_cannot_put_the_same_captain_on_two_ships_or_invent_an_officer()
    {
        var career = Begin();
        var officer = OfficerTests.Hire(career, Job.Quartermaster);
        PrizeFor(career).Captain = officer.Id;
        var other = PrizeFor(career, "Cormorant");
        other.Captain = officer.Id;
        Assert.Throws<DataFileException>(() => Career.Load(GameData.Rules, career.Save(), "Twice"));
        other.Captain = "no-such-captain";
        Assert.Throws<DataFileException>(() => Career.Load(GameData.Rules, career.Save(), "Missing"));
    }
}
