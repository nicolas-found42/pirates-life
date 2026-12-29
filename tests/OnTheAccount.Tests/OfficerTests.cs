using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class OfficerTests
{
    internal static Officer Hire(Career career, Job job)
    {
        var (id, profile) = career.Rules.Data.Officers.Roster.Single(pair => pair.Value.Job == job && !pair.Value.Passenger);
        if (career.State.InPort != profile.HireAt) Assert.True(NationTests.Call(career, profile.HireAt).Done);
        var candidate = Assert.Single(career.Candidates, o => o.Id == id);
        Assert.Null(career.CannotRecruit(candidate));
        var purse = career.Purse;
        Assert.True(career.RecruitOfficer(candidate).Done);
        Assert.Equal(purse - profile.Fee, career.Purse);
        Assert.False(career.RecruitOfficer(candidate).Done);
        var hired = Assert.IsType<Officer>(career.Aboard(job));
        Assert.Equal(profile.Name, hired.Name);
        return hired;
    }

    [Theory]
    [InlineData(Job.Quartermaster)]
    [InlineData(Job.Navigator)]
    [InlineData(Job.MasterGunner)]
    [InlineData(Job.Boatswain)]
    [InlineData(Job.Carpenter)]
    [InlineData(Job.Surgeon)]
    [InlineData(Job.Cooper)]
    [InlineData(Job.Cook)]
    [InlineData(Job.Sailmaker)]
    public void A_named_officer_has_a_personal_goal_you_can_finish_once(Job job)
    {
        var career = NationTests.Start();
        var officer = Hire(career, job);
        var profile = career.Rules.Data.Officers.Roster[officer.Id];
        Assert.True(career.ChooseOfficer(officer, "promise").Done);
        Assert.Equal(profile.AskAt, career.OfficerDestination(officer));
        Assert.False(career.ChooseOfficer(officer, "settle").Done);
        Assert.True(NationTests.Call(career, profile.AskAt).Done);
        Assert.True(career.ChooseOfficer(officer, "ask").Done);
        Assert.Equal(OfficerQuest.Ready, officer.Quest);

        var save = career.Save();
        career = Career.Load(career.Rules, save, "A promise in the log");
        Assert.Equal(save, career.Save());
        officer = Assert.IsType<Officer>(career.Aboard(job));
        var loyalty = officer.Loyalty;
        var skill = officer.Skill;
        if (profile.SettleAt is { } port)
        {
            Assert.Equal(port, career.OfficerDestination(officer));
            Assert.True(NationTests.Call(career, port).Done);
            if (profile.Good is { } good)
            {
                career.Company.Cargo[good] = 0;
                Assert.False(career.ChooseOfficer(officer, "settle").Done);
                career.Company.Cargo[good] = profile.Tons;
            }
            var cash = career.Company.Fortune;
            Assert.True(career.ChooseOfficer(officer, "settle").Done);
            Assert.Equal(cash - profile.Cost, career.Company.Fortune);
            if (profile.Good is { } spent) Assert.Equal(0, career.Company.Cargo[spent]);
        }
        else
        {
            var prize = new Prize { Name = "The Far Shore", Kind = career.Player.Kind, Hull = 1, Sails = 1, Guns = 8, Ship = -1 };
            career.State.Prizes.Add(prize);
            Assert.False(career.ChooseOfficer(officer, "settle").Done);
            Assert.True(career.Assign(prize, officer).Done);
            Assert.Same(officer, career.Skipper(prize));
            Assert.Null(career.Aboard(job));
        }

        Assert.Equal(OfficerQuest.Fulfilled, officer.Quest);
        Assert.Equal(loyalty + 25, officer.Loyalty);
        Assert.Equal(Math.Min(3, skill + 1), officer.Skill);
        Assert.False(career.ChooseOfficer(officer, "settle").Done);
        Assert.Contains(profile.Done, career.OfficerGoal(officer));
    }

    [Theory]
    [InlineData(Job.Quartermaster)]
    [InlineData(Job.MasterGunner)]
    [InlineData(Job.Surgeon)]
    public void Warned_officers_keep_their_word_about_leaving_in_port(Job job)
    {
        var career = NationTests.Start();
        var officer = Hire(career, job);
        officer.Loyalty = 10;
        career.Company.Chest = 1000;
        if (job == Job.Quartermaster)
        {
            career.State.Standing[Nation.Spain] = -70;
            Assert.Contains(career.MoraleCauses, cause => cause.Points > 0 && cause.Why.Contains(officer.Name));
        }

        career.LeavePort();
        career.Pass(2);
        Assert.True(career.HasOfficerWarning(officer));
        var warn = officer.WarnedUntil;
        Assert.Contains(career.Log, line => line.Text.Contains(officer.Name) && line.Text.Contains("thinking of leaving"));
        var save = career.Save();
        career = Career.Load(career.Rules, save, "The warning");
        officer = Assert.IsType<Officer>(career.Aboard(job));
        Assert.Equal(warn, officer.WarnedUntil);
        career.Pass(warn - career.Day + 2);
        Assert.Contains(officer, career.State.Officers);
        Assert.True(NationTests.Call(career, "tortuga").Done);
        Assert.DoesNotContain(officer, career.State.Officers);
        Assert.Contains(officer.Id, career.State.DepartedOfficers);
        if (job == Job.MasterGunner) Assert.Equal(820, career.Company.Chest);
        if (job == Job.Quartermaster)
        {
            Assert.NotNull(career.With(Nation.Spain).Seen);
            Assert.DoesNotContain(career.MoraleCauses, cause => cause.Why.Contains(officer.Name));
        }
        var home = career.Rules.Data.Officers.Roster[officer.Id].HireAt;
        if (career.State.InPort != home) Assert.True(NationTests.Call(career, home).Done);
        Assert.DoesNotContain(career.Candidates, o => o.Id == officer.Id);
    }

    [Fact]
    public void An_officer_accepts_a_private_bonus_and_withdraws_their_warning()
    {
        var career = NationTests.Start();
        var officer = Hire(career, Job.Quartermaster);
        officer.Loyalty = 29;
        career.Pass(2);
        Assert.True(career.HasOfficerWarning(officer));
        var fortune = career.Company.Fortune;
        var chest = career.Company.Chest;
        Assert.True(career.ChooseOfficer(officer, "bonus").Done);
        Assert.Equal(fortune - career.Rules.Data.Officers.Bonus, career.Company.Fortune);
        Assert.Equal(chest, career.Company.Chest);
        Assert.False(career.HasOfficerWarning(officer));
        Assert.False(career.ChooseOfficer(officer, "bonus").Done);
    }

    [Fact]
    public void Resolving_a_quarrel_changes_both_officers_and_cannot_be_repeated()
    {
        var career = NationTests.Start();
        var cautious = Hire(career, Job.Surgeon);
        var reckless = Hire(career, Job.Boatswain);
        career.LeavePort();
        career.Pass(career.Rules.Data.Officers.FirstDisputeDays + 2);
        Assert.NotNull(career.OfficerDispute);
        var save = career.Save();
        career = Career.Load(career.Rules, save, "Two opinions");
        Assert.Equal(save, career.Save());
        cautious = Assert.IsType<Officer>(career.Aboard(Job.Surgeon));
        reckless = Assert.IsType<Officer>(career.Aboard(Job.Boatswain));
        var (first, second) = (cautious.Loyalty, reckless.Loyalty);
        Assert.Contains(cautious.Name, career.OfficerConflict());
        Assert.Contains(reckless.Name, career.OfficerConflict());
        Assert.True(career.ResolveOfficerDispute("pair").Done);
        Assert.Equal(first + 8, cautious.Loyalty);
        Assert.Equal(second - 12, reckless.Loyalty);
        Assert.Null(career.OfficerDispute);
        Assert.False(career.ResolveOfficerDispute("rest").Done);
    }

    [Fact]
    public void Dividing_rich_plunder_keeps_the_officer_you_are_about_to_lose()
    {
        var career = NationTests.Start();
        var officer = Hire(career, Job.Quartermaster);
        officer.Loyalty = 29;
        career.Company.Chest = 20_000;
        career.Pass(2);
        Assert.True(career.HasOfficerWarning(officer));
        Assert.True(career.Divide().Done);
        Assert.False(career.HasOfficerWarning(officer));
        Assert.Same(officer, career.Aboard(Job.Quartermaster));
        Assert.Contains(career.MoraleCauses, cause => cause.Points > 0 && cause.Why.Contains(officer.Name));
    }
}
