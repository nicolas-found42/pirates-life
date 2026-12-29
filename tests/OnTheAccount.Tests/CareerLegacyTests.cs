using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class CareerLegacyTests
{
    [Fact]
    public void Raising_difficulty_only_changes_the_rate_for_future_personal_wealth()
    {
        var career = NationTests.Start();
        Assert.True(career.ChangeDifficulty(Difficulty.Landsman).Done);
        career.Company.Fortune += 15000;
        Assert.True(career.ChangeDifficulty(Difficulty.Terror).Done);
        Assert.Equal(7.5, Wealth(career));

        career.Company.Fortune -= 9000;
        Assert.Equal(7.5, Wealth(career));
        career.Company.Fortune += 24000;
        Assert.Equal(22.5, Wealth(career));

        var restored = Career.Load(career.Rules, career.Save(), "Fortune earned on two difficulties");
        Assert.Equal(22.5, Wealth(restored));
        Assert.True(restored.ChangeDifficulty(Difficulty.AbleSeaman).Done);
        Assert.Equal(22.5, Wealth(restored));

        static double Wealth(Career career) => career.Fame.Single(line => line.Source == "Wealth").Earned;
    }

    [Fact]
    public void Retirement_pays_the_company_and_restores_the_epilogue_on_reload()
    {
        var career = NationTests.Start();
        Assert.False(career.Retire().Done);
        career.Company.Chest = 1800;
        var before = career.Company.Fortune;
        var pay = career.Forecast();
        var retirementDate = career.Date;

        Assert.True(career.Retire().Done);
        Assert.Equal(retirementDate, career.Date);
        Assert.Equal(0, career.Company.Chest);
        Assert.Equal(before + pay.Yours, career.Company.Fortune);
        Assert.Equal(1, career.State.Deeds.Voyages);
        var ending = Assert.IsType<CareerEnding>(career.Epilogue);
        Assert.False(ending.Automatic);
        Assert.Equal(20, ending.Age);
        Assert.Contains(ending.Lines, line => line.Contains("left the Good Intent’s account unfinished"));
        Assert.False(career.Retire().Done);

        var restored = Career.Load(career.Rules, career.Save(), "Retired captain");
        var saved = Assert.IsType<CareerEnding>(restored.Epilogue);
        Assert.Equal(ending.Title, saved.Title);
        Assert.Equal(ending.Date, saved.Date);
        Assert.Equal(ending.Score, saved.Score);
        Assert.Equal(ending.Lines, saved.Lines);
    }

    [Fact]
    public void The_last_watch_divides_cash_without_selling_cargo_at_sea()
    {
        var career = NationTests.Start();
        Assert.True(career.LeavePort().Done);
        career.Company.Chest = 12000;
        career.Company.Cargo[Good.Sugar] = 8;
        var before = career.Company.Fortune;
        career.World.Skip(career.World.DayLimit);
        career.State.Calendar = (long)career.Day;
        career.State.Moved = career.Day;
        Assert.True(career.FinishIfDue());
        Assert.Equal(before + 3000, career.Company.Fortune);
        Assert.Equal(0, career.Company.Chest);
        Assert.Equal(8, career.Company.Cargo[Good.Sugar]);
        Assert.Equal(1, career.State.Deeds.Voyages);
        Assert.Contains(career.Epilogue!.Lines, line => line.Contains("went unsold"));
        var saved = career.Save();
        Assert.Equal(saved, Career.Load(career.Rules, saved, "Last watch").Save());
    }

    [Fact]
    public void Separate_rival_settlements_keep_their_original_credit_even_when_an_alliance_ends()
    {
        var career = NationTests.Start();
        var captains = career.State.Rivals.Where(r => career.Profile(r).History).Take(2).ToArray();
        captains[0].Encounters.Allied = true;
        Assert.True(career.ChangeDifficulty(Difficulty.Terror).Done);
        captains[0].Encounters.Allied = false;
        var copy = Career.Load(career.Rules, career.Save(), "First pact");
        var next = copy.State.Rivals.Single(r => r.Id == captains[1].Id);
        next.Encounters.Allied = true;
        Assert.Equal(3 + 4.5, copy.Fame.Single(f => f.Source == "Rivals").Earned, 8);
        copy.State.Rivals.Single(r => r.Id == captains[0].Id).Encounters.Allied = true;
        Assert.Equal(3 + 4.5, copy.Fame.Single(f => f.Source == "Rivals").Earned, 8);
    }

    [Fact]
    public void The_end_of_1722_seals_the_career_without_starting_another_voyage()
    {
        var career = NationTests.Start();
        career.World.Skip(career.World.DayLimit);
        Assert.True(career.FinishIfDue());

        var ending = Assert.IsType<CareerEnding>(career.Epilogue);
        Assert.True(ending.Automatic);
        Assert.Equal(new DateOnly(1722, 12, 31), ending.Date);
        Assert.Equal(52, ending.Age);
        Assert.False(career.LeavePort().Done);
        Assert.False(career.ChangeDifficulty(Difficulty.Terror).Done);
        Assert.Same(ending, career.Epilogue);
    }

    [Fact]
    public void Full_progress_counts_all_seven_sources_and_ignores_losses()
    {
        var career = NationTests.Start();
        Assert.True(career.ChangeDifficulty(Difficulty.Terror).Done);
        var state = career.State;
        career.Company.Fortune += 30000;
        foreach (var subscriber in Enum.GetValues<Subscriber>())
            state.Account.Hunts[subscriber] = new SubscriberHunt { Verdict = SubscriberVerdict.Expose };
        state.Account.Ending = AccountEnding.Pardon;
        state.Service[Nation.England].Rank = career.Rules.Data.Service.Ranks.Length;
        foreach (var (key, _) in career.Rules.Data.Rivals.Cast.Where(pair => pair.Value.History).Take(5))
        {
            var rival = state.Rivals.FirstOrDefault(rival => rival.Id == key);
            if (rival is null)
            {
                rival = new Rival { Id = key, Home = "tortuga" };
                state.Rivals.Add(rival);
            }
            rival.Encounters.Dealt = true;
        }
        foreach (var chart in state.Treasures) chart.Solved = true;
        foreach (var profile in career.Rules.Data.Partners.Take(1))
            state.Partners.Add(new Partner { Id = profile.Id, Relationship = Relationship.Married });
        for (var i = 1; i <= 3; i++)
            state.Officers.Add(new Officer { Id = $"test{i}", Name = $"Officer {i}", Job = default, Temperament = default, Quest = OfficerQuest.Fulfilled });
        state.Hideout.Mark = Career.Coves[0].Mark;
        (state.Hideout.Dock, state.Hideout.Storehouse, state.Hideout.Tavern, state.Hideout.Lookout, state.Hideout.Battery) = (3, 3, 3, 3, 3);

        Assert.Equal(150, career.Fame.Sum(line => line.Earned));
        Assert.Equal(new double[] { 20, 20, 15, 15, 10, 10, 10 }, career.Fame.Select(line => line.Weight));
        state.Hideout.Dock = 0;
        state.Service[Nation.England].Rank = 0;
        state.Officers.Clear();
        Assert.Equal(150, career.Fame.Sum(line => line.Earned));
    }
}
