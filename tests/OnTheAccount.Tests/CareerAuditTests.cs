using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class CareerAuditTests
{
    [Fact]
    public void Opening_papers_match_career_for_every_era_flag_difficulty_and_berth()
    {
        var rules = GameData.Rules;
        Nation[] nations = [Nation.England, Nation.France, Nation.Spain, Nation.Netherlands];
        foreach (var era in Career.HistoricalEras)
        foreach (var nation in nations)
        foreach (var difficulty in Enum.GetValues<Difficulty>())
        foreach (var home in new[] { false, true })
        {
            var profile = new CaptainProfile(Gender.Woman, 2, nation, Specialty.Navigation);
            var port = Career.EmbarkationPort(rules, nation, era.Year, home);
            var kit = Career.StartingKitFor(rules, nation, era.Year, difficulty);
            var career = new Career(rules, 7, profile: profile, startYear: era.Year, homePort: home, difficulty: difficulty);
            Assert.Equal((port, kit.Ship, (double)kit.Crew, kit.Guns, kit.Fortune, kit.Provisions),
                (career.State.InPort, career.Player.Kind, career.Men, career.Player.Guns, career.Purse, career.Company.Cargo[Good.Provisions]));
            Assert.Equal(Career.EmbarkationStanding, career.State.Standing[nation]);
            Assert.Equal(profile, career.State.Profile);
            Assert.Equal(Career.OpeningDate(era.Year), career.Date);
        }
    }

    [Theory]
    [InlineData(Difficulty.Landsman, 60)]
    [InlineData(Difficulty.AbleSeaman, 12000)]
    [InlineData(Difficulty.SeaDog, 12000)]
    [InlineData(Difficulty.Terror, 12000)]
    public void Division_manifest_predicts_sales_savings_and_refit(Difficulty difficulty, int chest)
    {
        var career = new Career(GameData.Rules, 7, difficulty: difficulty);
        career.Company.Fortune = 100;
        career.Company.Chest = chest;
        career.Company.Cargo[Good.Sugar] = 2.25;
        career.Company.Cargo[Good.Tobacco] = .75;
        career.State.Prizes.Add(new Prize { Name = "Rosa", Kind = "sloop", Hull = .8, Sails = .8, Guns = 5, Ship = -1 });
        career.Player.Fit(.5, .5);
        var division = career.Forecast();
        var lines = career.DivisionAssets();
        Assert.Equal(division.Extra, lines.Sum(line => line.Proceeds));
        Assert.Contains(lines, line => line is { Name: "Rosa", Disposition: "sold", Proceeds: > 0 });
        Assert.Contains(lines, line => line is { Disposition: "retained aboard", Proceeds: 0 });
        var addedSavings = career.ProtectedDivisionGain(division.Yours);
        var total = career.Company.Fortune + division.Yours;
        var date = career.NextVoyageDate;
        Assert.Null(career.CannotDivide(division));
        Assert.True(career.Divide().Done);
        Assert.Equal(total, career.Company.Fortune, 7);
        Assert.Equal(addedSavings, career.ProtectedSavings, 7);
        Assert.Equal(date, career.Date);
        Assert.Empty(career.State.Prizes);
        Assert.Equal(0, career.Company.Cargo[Good.Sugar]);
        Assert.True(career.Company.Cargo[Good.Provisions] >= 3);
        Assert.Equal(1, career.Player.Hull);
        Assert.True(career.Retire().Done);
        Assert.Equal(total, career.Company.Fortune, 7);
        Assert.Equal(date, career.Date);
        Assert.Equal(1, career.State.Deeds.Voyages);
    }

    [Fact]
    public void Fame_keeps_each_difficulty_mix_after_spending_and_loading()
    {
        var career = new Career(GameData.Rules, 7, difficulty: Difficulty.Landsman);
        career.Company.Fortune = career.StartingFortune + 3000;
        Assert.True(career.ChangeDifficulty(Difficulty.Terror).Done);
        Assert.Equal(new FameGain(Difficulty.Landsman, 2, .75), Assert.Single(career.ExplainFame()[0].Gains));
        career.Company.Fortune += 3000;
        var earned = career.ExplainFame()[0];
        Assert.Equal(4.5, earned.Line.Earned, 8);
        Assert.Equal(new FameGain(Difficulty.Terror, 2, 1.5), earned.Gains[1]);
        career.Company.Fortune = career.StartingFortune;
        var copy = Career.Load(career.Rules, career.Save(), "after spending the earlier peak");
        Assert.Equal(earned.Gains.ToArray(), copy.ExplainFame()[0].Gains.ToArray());
        Assert.Equal(4.5, copy.EarnedFame, 8);
    }

    [Fact]
    public void Clearing_the_roll_suppresses_later_reopens_and_keeps_saved_careers()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(path);
            var career = new Career(GameData.Rules, 7, difficulty: Difficulty.SeaDog);
            career.AssignCareerRecord();
            career.Company.Chest = 4000;
            Assert.True(career.Retire().Done);
            var save = career.Save();
            var file = Path.Combine(path, "captain.career");
            File.WriteAllText(file, save);
            var roll = new CareerRoll(path);
            roll.Record(career);
            Assert.Equal(Difficulty.SeaDog, Assert.Single(roll.Top()).FinalDifficulty);
            roll.Clear();
            var reopened = Career.Load(career.Rules, File.ReadAllText(file), file);
            Assert.Equal(save, reopened.Save());
            roll.Record(reopened);
            Assert.Empty(roll.Top());
        }
        finally { Directory.Delete(path, recursive: true); }
    }
}
