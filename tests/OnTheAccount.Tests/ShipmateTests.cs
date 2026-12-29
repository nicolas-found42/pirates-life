using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class ShipmateTests
{
    private static Prize Tow(Career career, string name)
    {
        var prize = new Prize { Name = name, Kind = "sloop", Hull = 1, Sails = 1, Guns = 10, Ship = -1 };
        career.State.Prizes.Add(prize);
        return prize;
    }

    private static (Career Career, Officer Officer, Prize Prize) Mutiny(bool warned)
    {
        var career = NationTests.Start();
        var officer = OfficerTests.Hire(career, Job.Quartermaster);
        var prize = Tow(career, "Little Mercy");
        career.State.Vessels.Clear();
        if (warned)
        {
            officer.Loyalty = 15;
            career.Pass(2);
        }
        Assert.Equal(warned, career.HasOfficerWarning(officer));

        Assert.True(career.LeavePort().Done);
        career.Step(); // Put the prize on the water before any choice can remove it.
        Assert.NotNull(career.World.Find(prize.Ship));
        officer.Loyalty = 15;
        career.Company.Morale = 1;
        career.Company.Chest = 1000;
        career.Company.Grief = 45;
        career.Pass(1);
        Assert.Equal("The crew comes aft", career.Scene?.Title);
        Assert.Equal(warned, career.Scene!.Now!.Story.Contains(officer.Name));
        return (career, officer, prize);
    }

    [Fact]
    public void Paying_off_the_mutiny_clears_the_officers_warning_and_keeps_the_prize()
    {
        var (career, officer, prize) = Mutiny(warned: true);
        Assert.Null(career.Scene!.Now!.Choices.Single(c => c.Key == "pay").Closed);

        career.Choose("pay");

        Assert.Null(career.Scene);
        Assert.False(career.HasOfficerWarning(officer));
        Assert.Same(officer, career.Aboard(Job.Quartermaster));
        Assert.Equal(career.Rules.Data.Officers.ReassuredAt, officer.Loyalty);
        Assert.Contains(prize, career.State.Prizes);
        Assert.NotNull(career.World.Find(prize.Ship));
        Assert.Equal(400, career.Company.Chest);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Only_a_previously_warned_officer_leaves_with_the_mutineers_and_takes_a_prize(bool warned)
    {
        var (career, officer, prize) = Mutiny(warned);
        var (hull, men, hold) = (prize.Ship, career.Player.Crew, career.Hold);

        career.Choose("go");

        Assert.Null(career.Scene);
        Assert.True(career.Player.Crew < men);
        Assert.Equal(500, career.Company.Chest);
        if (warned)
        {
            Assert.DoesNotContain(officer, career.State.Officers);
            Assert.Contains(officer.Id, career.State.DepartedOfficers);
            Assert.DoesNotContain(prize, career.State.Prizes);
            Assert.Null(career.World.Find(hull));
            Assert.Equal(hold - career.Rules.Ships[prize.Kind].Hold, career.Hold);
        }
        else
        {
            Assert.Same(officer, career.Aboard(Job.Quartermaster));
            Assert.DoesNotContain(officer.Id, career.State.DepartedOfficers);
            Assert.Contains(prize, career.State.Prizes);
            Assert.NotNull(career.World.Find(hull));
            Assert.Equal(hold, career.Hold);
        }
    }

    [Fact]
    public void A_surgeon_aboard_saves_wounded_men_and_shortens_recovery()
    {
        var treated = NationTests.Start();
        var surgeon = OfficerTests.Hire(treated, Job.Surgeon);
        Tow(treated, "Good Passage");
        var detached = Career.Load(treated.Rules, treated.Save(), "Two posts for the surgeon");
        Assert.True(detached.Assign(Assert.Single(detached.State.Prizes), Assert.IsType<Officer>(detached.Aboard(Job.Surgeon))).Done);
        Assert.False(detached.Has(Job.Surgeon));
        Assert.Equal(treated.Player.Crew, detached.Player.Crew);
        var before = treated.Player.Crew;

        const int casualties = 12;
        treated.BoardingLosses(casualties, "in the boarding");
        detached.BoardingLosses(casualties, "in the boarding");

        Assert.Equal(before - casualties, detached.Player.Crew);
        Assert.InRange(treated.Player.Crew, detached.Player.Crew + 1, before - 1);
        Assert.Contains(treated.Log, line => line.Text.Contains(surgeon.Name) && line.Text.Contains("saved"));
        Assert.InRange(treated.WoundDays, 1, detached.WoundDays - 1);
        var expected = treated.WoundDays;
        treated.Pass(expected);
        detached.Pass(expected);
        Assert.Equal(0, treated.WoundDays);
        Assert.True(detached.WoundDays > 0);
    }

    [Fact]
    public void The_carpenter_patches_the_flagship_at_sea_and_refit_still_needs_a_yard()
    {
        var career = NationTests.Start();
        OfficerTests.Hire(career, Job.Carpenter);
        Tow(career, "A Good Tern");
        career.Player.Fit(hull: .895, sails: .88);
        var captain = Career.Load(career.Rules, career.Save(), "The carpenter commands a prize");
        Assert.True(captain.Assign(Assert.Single(captain.State.Prizes), Assert.IsType<Officer>(captain.Aboard(Job.Carpenter))).Done);
        var hull = career.Player.Hull;
        var sails = career.Player.Sails;
        career.Pass(2);
        Assert.Equal(hull, career.Player.Hull);
        Assert.Equal(sails, career.Player.Sails);

        Assert.True(career.LeavePort().Done);
        Assert.True(captain.LeavePort().Done);
        career.Pass(1);
        Assert.True(career.Player.Hull > hull);
        Assert.Equal(sails, career.Player.Sails);
        career.Pass(10);
        captain.Pass(11);

        Assert.Equal(.9, career.Player.Hull);
        Assert.Equal(sails, career.Player.Sails);
        Assert.Equal(hull, captain.Player.Hull);
        Assert.Equal(sails, captain.Player.Sails);
        Assert.False(career.Repair().Done);
        Assert.True(NationTests.Call(career, "portRoyal").Done);
        Assert.True(career.Repair().Done);
        Assert.Equal(1, career.Player.Hull);
        Assert.Equal(1, career.Player.Sails);
    }
}
