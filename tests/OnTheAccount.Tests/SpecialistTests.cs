using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class SpecialistTests
{
    [Fact]
    public void Six_officers_from_nine_trades_can_serve_at_once_and_survive_a_save()
    {
        var career = NationTests.Start();
        career.Company.Fortune = 2500;
        Job[] jobs = [Job.Carpenter, Job.Surgeon, Job.Navigator, Job.Sailmaker, Job.Cooper, Job.Cook];
        foreach (var job in jobs) OfficerTests.Hire(career, job);
        Assert.True(NationTests.Call(career, "tortuga").Done);
        var seventh = Assert.Single(career.Candidates, o => o.Job == Job.Quartermaster);
        Assert.Contains("six", career.CannotRecruit(seventh));
        Assert.False(career.RecruitOfficer(seventh).Done);
        Assert.Equal(6, career.State.Officers.Count);
        var save = career.Save();
        var loaded = Career.Load(career.Rules, save, "A full company");
        Assert.Equal(save, loaded.Save());
        Assert.Equal(jobs, loaded.State.Officers.Select(o => o.Job));
    }

    [Fact]
    public void A_cooper_stretches_provisions_and_the_forecast_matches_stores_used()
    {
        var career = NationTests.Start();
        var baseline = career.EatenAMonth;
        var cooper = OfficerTests.Hire(career, Job.Cooper);
        var savedShare = career.Rules.Data.Officers.CooperSavingPerSkill * cooper.Skill;
        var start = career.Company.Cargo[Good.Provisions];

        Assert.Equal(baseline * (1 - savedShare), career.EatenAMonth, 6);
        Assert.True(career.MonthsOfFood > start / baseline);
        Assert.True(career.LeavePort().Done);
        career.Pass(5);
        Assert.Equal(5 * career.EatenAMonth / 30.4, start - career.Company.Cargo[Good.Provisions], 6);

        Assert.True(NationTests.Call(career, "tortuga").Done);
        Assert.True(career.DismissOfficer(cooper).Done);
        Assert.Equal(baseline, career.EatenAMonth);
    }

    [Fact]
    public void A_cook_improves_morale_at_sea_while_the_crew_has_food()
    {
        var career = NationTests.Start();
        var cook = OfficerTests.Hire(career, Job.Cook);
        Assert.DoesNotContain(career.MoraleCauses, cause => cause.Why.Contains(cook.Name));

        var withoutCook = NationTests.Start();
        Assert.True(NationTests.Call(withoutCook, "portDePaix").Done);
        Assert.True(withoutCook.LeavePort().Done);
        Assert.True(career.LeavePort().Done);

        var benefit = cook.Skill * career.Rules.Data.Officers.CookMoralePerSkill;
        Assert.Contains(career.MoraleCauses, cause => cause.Points == benefit && cause.Why.Contains(cook.Name));
        var morale = career.Company.Morale;
        withoutCook.Company.Morale = morale;
        career.Pass(3);
        withoutCook.Pass(3);
        Assert.True(career.Company.Morale > withoutCook.Company.Morale);

        career.Company.Cargo[Good.Provisions] = 0;
        career.Pass(1);
        Assert.DoesNotContain(career.MoraleCauses, cause => cause.Why.Contains(cook.Name));
        Assert.Contains(career.MoraleCauses, cause => cause.Why == "They are hungry");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_sailmaker_repairs_rigging_independently_of_the_carpenter(bool withCarpenter)
    {
        var career = NationTests.Start();
        var sailmaker = OfficerTests.Hire(career, Job.Sailmaker);
        var carpenter = withCarpenter ? OfficerTests.Hire(career, Job.Carpenter) : null;
        career.Player.Fit(hull: .87, sails: .87);
        career.Pass(1);
        Assert.Equal(.87, career.Player.Sails);
        Assert.Equal(.87, career.Player.Hull);

        Assert.True(career.LeavePort().Done);
        career.Pass(1);
        var tuning = career.Rules.Data.Officers;
        Assert.Equal(.87 + tuning.SailPatchPerSkill * sailmaker.Skill, career.Player.Sails, 6);
        Assert.Equal(.87 + tuning.HullPatchPerSkill * (carpenter?.Skill ?? 0), career.Player.Hull, 6);
        career.Pass(10);
        Assert.Equal(.9, career.Player.Sails);
        Assert.Equal(withCarpenter ? .9 : .87, career.Player.Hull);
    }

    [Fact]
    public void A_specialist_currently_at_sea_is_missing_from_the_tavern_roster()
    {
        var career = NationTests.Start();
        Assert.True(NationTests.Call(career, "portRoyal").Done);
        Assert.True(career.Rules.Data.Officers.Roster["eliaReed"].Passenger);
        Assert.DoesNotContain(career.Candidates, officer => officer.Id == "eliaReed");
    }
}
