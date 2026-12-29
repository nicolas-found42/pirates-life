using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class CareerClosureTests
{
    private static Career New(Specialty specialty = Specialty.Gunnery) =>
        new(GameData.Rules, 7, profile: new CaptainProfile(Gender.Woman, 2, Nation.France, specialty));

    [Fact]
    public void Navigator_and_surgeon_stack_with_the_corresponding_captain_specialties()
    {
        var trained = New(Specialty.Navigation);
        var ordinary = New();
        Assert.Equal(ordinary.SailingFactor * 1.12, trained.SailingFactor, 8);
        OfficerTests.Hire(trained, Job.Navigator);
        OfficerTests.Hire(ordinary, Job.Navigator);
        Assert.Equal(ordinary.SailingFactor * 1.12, trained.SailingFactor, 8);
        Assert.True(trained.SailingFactor > ordinary.SailingFactor);

        trained = New(Specialty.Medicine);
        ordinary = New();
        foreach (var career in new[] { trained, ordinary })
        {
            OfficerTests.Hire(career, Job.Surgeon);
            career.State.Equipment[Gear.Medicine] = 2;
            career.State.Wound = 45;
        }
        Assert.Equal(ordinary.WoundRecoveryRate * 1.33, trained.WoundRecoveryRate, 8);
        Assert.True(trained.WoundDays < ordinary.WoundDays);
        Assert.True(trained.SurgeonFactor > ordinary.SurgeonFactor);
    }

    [Fact]
    public void Charm_lowers_the_actual_gift_payment_and_passes_a_strained_counter()
    {
        var trained = New(Specialty.Charm);
        var ordinary = New();
        var contact = GameData.Rules.Data.Partners.First();
        foreach (var career in new[] { trained, ordinary })
        {
            Assert.True(NationTests.Call(career, "portRoyal").Done);
            career.State.Standing[Nation.England] = -20;
        }
        Assert.NotNull(ordinary.MerchantRefusal("portRoyal"));
        Assert.Null(trained.MerchantRefusal("portRoyal"));
        foreach (var career in new[] { trained, ordinary })
        {
            Assert.True(NationTests.Call(career, contact.Port).Done);
            career.Company.Fortune = 10000;
            career.State.Partners.Add(new Partner { Id = contact.Id, Relationship = Relationship.Confidant });
            var purse = career.Purse;
            var quote = Math.Ceiling(contact.GiftPrice * (career == trained ? .8 : 1));
            Assert.Contains(career.PartnerChoices(contact), option => option.Key == "gift" && option.Text.Contains($"{quote:0} pesos"));
            Assert.True(career.ChoosePartner(contact, "gift").Done);
            Assert.Equal(quote, purse - career.Purse, 8);
        }
    }

    [Fact]
    public void Age_rollover_and_accounting_keep_the_starting_profile_through_retirement()
    {
        var career = New();
        var eve = new DateOnly(career.StartYear, 12, 31).DayNumber - Career.OpeningDate(career.StartYear).DayNumber;
        career.Pass(eve);
        Assert.Equal(20, career.Age);
        Assert.Equal(12, career.Date.Month);
        career.Pass(1);
        Assert.Equal(21, career.Age);
        Assert.Equal(1, career.Date.Month);
        career.State.Wound = 15;
        career.Company.Chest = 900;
        var date = career.Date;
        Assert.True(career.Retire().Done);
        Assert.Equal(date, career.Epilogue!.Date);
        Assert.Contains(career.Epilogue.Lines, line => line.Contains("recovering"));
        var loaded = Career.Load(career.Rules, career.Save(), "retired captain");
        Assert.Equal(career.State.Profile, loaded.State.Profile);
        Assert.Equal(career.Epilogue.Occupation, loaded.Epilogue!.Occupation);
        Assert.Equal(career.Epilogue.Residence, loaded.Epilogue.Residence);
        Assert.Equal(career.Epilogue.Companions, loaded.Epilogue.Companions);
        Assert.Equal(career.Epilogue.Lines, loaded.Epilogue.Lines);
        Assert.Equal(career.AchievementRecaps().ToArray(), loaded.AchievementRecaps().ToArray());
    }

    [Fact]
    public void Current_cash_and_rank_drop_without_erasing_peak_estate_or_service_fame()
    {
        var first = New();
        var second = New();
        first.Company.Fortune += 7500;
        first.Company.ProtectedSavings = 2000;
        first.With(Nation.England).Rank = 3;
        first.With(Nation.England).LandAcres = 150;
        first.With(Nation.France).Rank = 2;
        first.With(Nation.France).LandAcres = 50;
        Assert.Equal(7.6666666667, first.ExplainFame()[0].Line.Earned, 8);
        Assert.Equal(7.5, first.ExplainFame()[2].Line.Earned, 8);
        second.Company.Fortune += 20000;
        second.With(Nation.England).LandAcres = 1000;
        Assert.Equal(20, second.ExplainFame()[0].Line.Earned, 8);
        first.Company.Fortune = first.StartingFortune + first.ProtectedSavings;
        first.With(Nation.England).Rank = 0;
        Assert.Equal(7.6666666667, first.ExplainFame()[0].Line.Earned, 8);
        Assert.Equal(7.5, first.ExplainFame()[2].Line.Earned, 8);
        Assert.Equal(200, first.TotalLandAcres);
    }

    [Fact]
    public void Peak_share_count_changes_pay_and_recruitment_at_the_same_company_size()
    {
        var thin = New();
        var profitable = New();
        thin.Pass(120);
        profitable.Pass(120);
        thin.Company.Chest = 2000;
        profitable.Company.Chest = 20000;
        thin.Company.Shares = 100;
        profitable.Company.Shares = 50;
        Assert.Equal(thin.Men, profitable.Men);
        var smaller = thin.Forecast();
        var larger = profitable.Forecast();
        Assert.True(smaller.Each < larger.Each);
        Assert.True(smaller.Staying < larger.Staying);
        Assert.True(smaller.Repute < larger.Repute);
        Assert.True(thin.Divide().Done);
        Assert.True(profitable.Divide().Done);
        var fade = Math.Pow(699.0 / 700, thin.Rules.Data.Crew.DivideDays);
        Assert.Equal(1 + (smaller.Repute - 1) * fade, thin.Company.Repute, 8);
        Assert.Equal(1 + (larger.Repute - 1) * fade, profitable.Company.Repute, 8);
    }

    [Fact]
    public void Roll_ties_show_twelve_in_lexical_order_but_clear_the_entire_file_set()
    {
        var dir = Directory.CreateTempSubdirectory("retirement-roll");
        try
        {
            var roll = new CareerRoll(dir.FullName);
            for (var index = 12; index >= 0; index--)
            {
                var career = new Career(GameData.Rules, 7, captain: $"Captain {index:00}");
                career.AssignCareerRecord();
                career.Company.Chest = 1500;
                Assert.True(career.Retire().Done);
                roll.Record(career);
            }
            Assert.Equal(Enumerable.Range(0, 12).Select(index => $"Captain {index:00}"), roll.Top().Select(row => row.Captain));
            Assert.Equal(13, roll.Top(20).Count);
            roll.Clear();
            Assert.Empty(roll.Top(20));
        }
        finally { dir.Delete(recursive: true); }
    }

    [Fact]
    public void Retirement_distinguishes_combat_residence_and_offshore_accounting()
    {
        var combat = New();
        foreach (var rival in GameData.Rules.Data.Rivals.Cast.Where(pair => pair.Value.History).Take(4))
            combat.State.Fame.SettledCaptains.Add(rival.Key);
        combat.Company.Chest = 1000;
        Assert.True(combat.Retire().Done);
        Assert.Equal("Convoy pilot", combat.Epilogue!.Occupation);
        Assert.Equal("Tortuga", combat.Epilogue.Residence);
        Assert.Contains("Rivals", combat.Epilogue.OccupationReason);

        var coveCareer = New();
        coveCareer.Company.Fortune = 100000;
        Assert.True(coveCareer.LeavePort().Done);
        var cove = Career.Coves[0];
        coveCareer.Player.MoveTo(GameData.Chart.Aim(cove.Mark), 0, 0);
        Assert.True(coveCareer.FoundHideout(cove).Done);
        coveCareer.Company.Chest = 1000;
        Assert.True(coveCareer.Retire().Done);
        Assert.Equal(cove.Name, coveCareer.Epilogue!.Residence);

        var offshore = New();
        Assert.True(offshore.LeavePort().Done);
        offshore.Company.Chest = 1000;
        offshore.World.Skip(offshore.World.DayLimit);
        Assert.True(offshore.FinishIfDue());
        Assert.NotEmpty(offshore.Epilogue!.Residence!);
        Assert.Contains(offshore.Epilogue.Lines, line => line.Contains("went unsold"));
    }
}
