using System.Text.Json.Nodes;
using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class PassengerTests
{
    private static (Career, BarmaidLead) FindPassage()
    {
        var c = NationTests.Start();
        for (var day = 0; day < 30; day++)
        {
            Assert.True(c.WaitForTavernNews().Done);
            var lead = c.BarmaidLeads().SingleOrDefault(l => l.Kind == BarmaidLeadKind.Specialist);
            if (lead is not null) return (c, lead);
        }
        throw new InvalidOperationException("A month in Tortuga yielded no passenger reports.");
    }

    private static void Capture(Career c, Vessel ship)
    {
        if (c.State.InPort is not null) Assert.True(c.LeavePort().Done);
        TrafficTests.Lay(c, ship, new Vec2(-900, 0), new Vec2(100, 0), ship.To);
        c.Take(c.World.Find(ship.Ship)!);
        Assert.Equal(ship.Name, c.Spoils?.Name);
    }

    [Fact]
    public void A_ship_behind_the_headland_is_passed_over_for_a_voyage_we_can_actually_intercept()
    {
        var c = new Career(GameData.Rules, 7);
        Assert.True(c.WaitForTavernNews().Done);
        var behind = c.State.Vessels.Single(v => v.Passenger == "eliaReed");
        Assert.True((behind.Position - c.Player.Position).Length < c.Sight);
        Assert.DoesNotContain(c.BarmaidLeads(), report => report.VesselId == behind.Id);
        Assert.True(c.WaitForTavernNews().Done);
        var lead = Assert.Single(c.BarmaidLeads(), report => report.Kind == BarmaidLeadKind.Specialist);
        Assert.Equal(c.State.InPort, lead.To);
        Assert.True(c.Recruit(35).Done);
        Assert.True(c.RecordTavernLead(lead).Done);
        Assert.True(c.LeavePort().Done);
        var target = c.State.Vessels.Single(v => v.Id == lead.VesselId);

        // Use ordinary helm and engagement commands from the anchorage to the prize.
        var me = c.Player;
        for (var tick = 0; tick < 3600 && c.Spoils is null; tick++)
        {
            if (c.Scene?.Now is { } step)
            {
                var open = step.Choices.Where(t => t.Closed is null).ToArray();
                var best = open.FirstOrDefault(t => t.Key is "most" or "capture")
                    ?? open.Where(t => t.Key is not ("terms" or "withdraw" or "reserve" or "sheer")).MaxBy(t => t.Chance)
                    ?? open[0];
                c.Choose(best.Key);
                continue;
            }
            if (c.World.Find(target.Ship) is not { } ship)
            {
                c.Step();
                continue;
            }
            var gap = (ship.Position - me.Position).Length;
            var meet = ship.Position + Vec2.FromBearing(ship.Heading, ship.Speed * Math.Min(6, gap / 28));
            var heading = Seamanship.BestHeading(c.World, me, (meet - me.Position).Bearing);
            var turn = new Command.SetHelm(me.Id, Angles.Wrap180(heading - me.Heading) / 20);
            if (c.World.Engagement is null && gap < c.Rules.Tuning.Engagement.CommitRange * c.World.Clearness * .7)
                c.Step(turn, new Command.Engage(ship.Id, false));
            else c.Step(turn);
        }

        Assert.Equal(lead.Ship, c.Spoils?.Name);
        Assert.Equal(lead.Passenger, c.PrizeSpecialist?.Id);
        Assert.True(c.SignSpecialist().Done);
        Assert.Equal(lead.Passenger, Assert.Single(c.State.Officers).Id);
    }

    [Fact]
    public void A_sighting_saved_in_port_identifies_the_specialist_on_that_prize_alone()
    {
        var (c, lead) = FindPassage();
        var vessel = c.State.Vessels.Single(v => v.Id == lead.VesselId);
        var officer = Assert.IsType<Officer>(c.SpecialistAboard(vessel));
        Assert.Contains(officer.Name, lead.Detail);
        Assert.False(c.SignSpecialist().Done);
        Assert.False(c.RecordTavernLead(lead with { Ship = "Fabricated" }).Done);
        Assert.True(c.RecordTavernLead(lead).Done);
        Assert.False(c.RecordTavernLead(lead).Done);
        Assert.Contains(c.Log, line => line.Text.Contains(lead.Ship) && line.Text.Contains(officer.Name));
        var save = c.Save();
        c = Career.Load(c.Rules, save, "A report");
        Assert.Equal(save, c.Save());
        Assert.Equal(lead, Assert.Single(c.CurrentTavernReports));

        var wrong = c.State.Vessels.First(v => v.Trade == Trade.Merchant && v.Passenger is null && v.Lying);
        Capture(c, wrong);
        Assert.Null(c.PrizeSpecialist);
        Assert.False(c.SignSpecialist().Done);
        Assert.True(c.DecidePrize(PrizeFate.LetGo).Done);
        Assert.False(c.WaitForTavernNews().Done);
        Assert.False(c.RecordTavernLead(lead).Done);
        var target = c.State.Vessels.Single(v => v.Id == lead.VesselId);
        Capture(c, target);
        Assert.Equal(officer.Id, c.PrizeSpecialist?.Id);
        var purse = c.Purse;
        Assert.True(c.SignSpecialist().Done);
        Assert.Null(target.Passenger);
        Assert.False(c.SignSpecialist().Done);
        Assert.True(c.DecidePrize(PrizeFate.LetGo).Done);
        Assert.Equal(purse, c.Purse);
        Assert.Empty(c.CurrentTavernReports);
        var after = Career.Load(c.Rules, c.Save(), "Free aboard");
        var hired = Assert.Single(after.State.Officers);
        Assert.Equal(officer.Id, hired.Id);
        Assert.Same(hired, after.Aboard(officer.Job));
        Assert.True(after.ChooseOfficer(hired, "promise").Done);
        Assert.NotNull(after.OfficerDestination(hired));
    }

    [Fact]
    public void Giving_Rose_a_command_cannot_replace_the_loan_in_Petit_Goave()
    {
        var c = NationTests.Start();
        var vessel = c.State.Vessels.First(v => v.Trade == Trade.Merchant && v.Nation != Nation.France &&
            c.Rules.Ships[v.Kind].MinCrew <= c.Player.Crew - c.Flagship.MinCrew);
        vessel.Passenger = "roseLaurent";
        Capture(c, vessel);
        Assert.True(c.SignSpecialist().Done);
        Assert.True(c.DecidePrize(PrizeFate.Keep).Done);
        var rose = Assert.Single(c.State.Officers);
        Assert.True(NationTests.Call(c, "leogane").Done);
        Assert.True(c.ChooseOfficer(rose, "promise").Done);
        Assert.True(c.ChooseOfficer(rose, "ask").Done);

        var before = (rose.Loyalty, rose.Skill, c.Company.Fortune);
        Assert.True(c.Assign(Assert.Single(c.State.Prizes), rose).Done);
        Assert.Equal(OfficerQuest.Ready, rose.Quest);
        Assert.Equal(before, (rose.Loyalty, rose.Skill, c.Company.Fortune));
        Assert.Equal("petitGoave", c.OfficerDestination(rose));
        Assert.False(c.ChooseOfficer(rose, "settle").Done);

        c = Career.Load(c.Rules, c.Save(), "Rose under orders");
        rose = Assert.Single(c.State.Officers);
        Assert.True(NationTests.Call(c, "petitGoave").Done);
        c.Company.Fortune = 149;
        Assert.False(c.ChooseOfficer(rose, "settle").Done);
        c.Company.Fortune = 150;
        Assert.True(c.ChooseOfficer(rose, "settle").Done);
        Assert.Equal(0, c.Company.Fortune);
        Assert.Equal(OfficerQuest.Fulfilled, rose.Quest);
        Assert.False(c.ChooseOfficer(rose, "settle").Done);
    }

    [Fact]
    public void A_specialist_with_a_free_trade_needs_an_open_officer_place()
    {
        var c = NationTests.Start();
        c.Company.Fortune = 2500;
        foreach (var job in Enum.GetValues<Job>().Take(6)) OfficerTests.Hire(c, job);
        var target = c.State.Vessels.First(v => v.Trade == Trade.Merchant && v.Lying);
        target.Passenger = "eliaReed";
        Capture(c, target);
        Assert.Equal(Job.Cook, c.PrizeSpecialist?.Job);
        Assert.Contains("six", c.CannotSignSpecialist);
        Assert.False(c.SignSpecialist().Done);
        Assert.Equal(6, c.State.Officers.Count);
    }

    [Theory]
    [InlineData(Job.Cooper)]
    [InlineData(Job.Cook)]
    [InlineData(Job.Sailmaker)]
    [InlineData(Job.Surgeon)]
    [InlineData(Job.Quartermaster)]
    [InlineData(Job.Navigator)]
    [InlineData(Job.MasterGunner)]
    [InlineData(Job.Boatswain)]
    [InlineData(Job.Carpenter)]
    public void All_passenger_trades_are_blocked_if_already_filled_even_on_a_prize(Job job)
    {
        var c = NationTests.Start();
        var officer = OfficerTests.Hire(c, job);
        var prize = new Prize { Name = "Tern", Kind = c.Player.Kind, Hull = 1, Sails = 1, Guns = 8, Ship = -1 };
        c.State.Prizes.Add(prize);
        Assert.True(c.Assign(prize, officer).Done);
        Assert.Null(c.Aboard(job));
        var id = c.Rules.Data.Officers.Roster.Single(row => row.Value.Passenger && row.Value.Job == job).Key;
        var target = c.State.Vessels.First(v => v.Trade == Trade.Merchant && v.Lying);
        target.Passenger = id;
        Capture(c, target);
        Assert.Equal(id, c.PrizeSpecialist?.Id);
        Assert.Contains("already", c.CannotSignSpecialist);
        Assert.False(c.SignSpecialist().Done);
        Assert.Same(officer, Assert.Single(c.State.Officers));
        Assert.True(c.DecidePrize(PrizeFate.LetGo).Done);
        Assert.Equal(id, target.Passenger);
    }

    [Fact]
    public void A_landed_passenger_leaves_the_manifest_and_the_live_chart_but_stays_in_the_log()
    {
        var (c, lead) = FindPassage();
        Assert.True(c.RecordTavernLead(lead).Done);
        var vessel = c.State.Vessels.Single(v => v.Id == lead.VesselId);
        vessel.Along = double.MaxValue;
        c.Pass(.5);
        Assert.True(vessel.Lying);
        Assert.Null(vessel.Passenger);
        Assert.Empty(c.CurrentTavernReports);
        Assert.False(c.RecordTavernLead(lead).Done);
        var after = Career.Load(c.Rules, c.Save(), "Arrival");
        Assert.Empty(after.CurrentTavernReports);
        Assert.Contains(after.Log, line => line.Text.Contains(lead.Detail));
    }

    [Fact]
    public void Passengers_cannot_be_cloned_and_saves_predating_passages_load_without_them()
    {
        var (c, lead) = FindPassage();
        var file = JsonNode.Parse(c.Save())!;
        var state = file["career"]!.AsObject();
        state.Remove("tavernReports");
        foreach (var v in state["vessels"]!.AsArray()) v!.AsObject().Remove("passenger");
        var old = Career.Load(c.Rules, file.ToJsonString(), "Before tavern reports");
        Assert.Empty(old.State.TavernReports);
        Assert.All(old.State.Vessels, v => Assert.Null(v.Passenger));

        var second = c.State.Vessels.First(v => v.Trade == Trade.Merchant && !v.Lying && v.Id != lead.VesselId);
        second.Passenger = lead.Passenger;
        Assert.Throws<DataFileException>(() => Career.Load(c.Rules, c.Save(), "Cloned passenger"));
        second.Passenger = "imaginary";
        Assert.Throws<DataFileException>(() => Career.Load(c.Rules, c.Save(), "Unknown passenger"));
        second.Passenger = null;
        c.State.TavernReports.Add(lead with { Day = c.Day + 1 });
        Assert.Throws<DataFileException>(() => Career.Load(c.Rules, c.Save(), "Tomorrow's report"));
    }
}
