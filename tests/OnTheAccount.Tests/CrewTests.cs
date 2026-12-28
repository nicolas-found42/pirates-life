using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class CrewTests
{
    private static readonly CrewTuning Tuning = GameData.Rules.Data.Crew;

    /// <summary>A crew at sea with nobody about, so only what the test does can change its mood.</summary>
    private static Career Voyage(double men, double chest, double food)
    {
        var career = new Career(GameData.Rules, 5);
        career.Player.Fit(crew: men);
        career.LeavePort();
        career.State.Vessels.Clear();
        career.State.Peace = double.MaxValue;
        career.Company.Chest = chest;
        career.Company.Cargo[Good.Provisions] = food;
        return career;
    }

    [Fact]
    public void Losing_men_on_purpose_never_improves_morale()
    {
        foreach (var chest in (double[])[0, 2000, 8000, 30000])
            foreach (var month in (int[])[1, 8, 20, 34])
                foreach (var lost in (double[])[5, 20, 40, 60])
                {
                    var (kept, spent) = (Voyage(75, chest, 900), Voyage(75, chest, 900));
                    foreach (var career in (Career[])[kept, spent]) career.Pass(month * 30.4);
                    spent.LoseMen(Math.Min(lost, spent.Player.Crew - 1), "in a test");
                    for (var later = 0; later < 24; later++)
                    {
                        Assert.True(spent.Company.Morale <= kept.Company.Morale + 1e-9 && spent.MoraleTarget <= kept.MoraleTarget + 1e-9,
                            $"{chest} pesos, month {month}, {lost} men lost, {later} months later: {spent.Company.Morale:0.0} against {kept.Company.Morale:0.0}");
                        Assert.True(spent.EachHas <= kept.EachHas + 1e-9);
                        if (kept.Scene is not null || spent.Scene is not null) break;
                        foreach (var career in (Career[])[kept, spent]) career.Pass(30.4);
                    }
                }
    }

    [Fact]
    public void Starving_the_crew_never_pays()
    {
        foreach (var months in (int[])[2, 4, 8])
            foreach (var chest in (double[])[500, 4000, 15000])
            {
                // The money saved on food against the crew it costs.
                var (fed, starved) = (Voyage(60, chest, 80), Voyage(60, chest, 0));
                var saved = 60.0 / Tuning.MenPerTon * months * GameData.Rules.Data.Goods[Good.Provisions].Price * GameData.Rules.Data.Trade.Highest;
                starved.Company.Chest += saved;
                fed.Pass(months * 30.4);
                starved.Pass(months * 30.4);
                Assert.True(starved.Company.Morale < fed.Company.Morale - 10, $"{months} months, {chest} pesos: {starved.Company.Morale:0} against {fed.Company.Morale:0}");
                Assert.True(starved.Player.Crew <= fed.Player.Crew);
            }
    }

    [Fact]
    public void Expectations_keep_rising_and_never_level_off()
    {
        var career = Voyage(50, 0, 10);
        double[] pesos = [.. new[] { 6.0, 12, 24, 36, 60 }.Select(career.ExpectedAfter)];
        Assert.Equal([49, 130, 342, 604, 1234], pesos.Select(p => Math.Round(p)));
        for (var month = 1; month < 200; month++)
            Assert.True(career.ExpectedAfter(month + 1) - career.ExpectedAfter(month) > career.ExpectedAfter(month) - career.ExpectedAfter(month - 1) - 1e-9);
    }

    [Fact]
    public void Dividing_the_plunder_starts_to_tempt_in_the_second_or_third_year()
    {
        // A steady raider's income, for a crew of 60. The mood holds at first and then can't keep up.
        var career = Voyage(60, 0, 40);
        Dictionary<int, double> mood = [];
        for (var month = 1; month <= 40 && career.Scene is null; month++)
        {
            career.Company.Chest += 850;
            career.Company.Cargo[Good.Provisions] = 40;
            career.Pass(30.4);
            mood[month] = career.Company.Morale;
        }

        Assert.True(mood[12] > 55, $"{mood[12]:0} after a year");
        Assert.True(mood[36] < mood[12] - 15 && mood[36] < 50, $"{mood[36]:0} after three years");
    }

    [Fact]
    public void A_generous_division_makes_recruiting_easier_next_time()
    {
        (int Willing, double Stayed) After(double chest)
        {
            var career = new Career(GameData.Rules, 5);
            career.Player.Fit(crew: 60);
            career.Company.Shares = 60;
            career.Company.Cargo[Good.Provisions] = 45;
            career.Pass(700);
            if (career.Scene is not null) career.Choose("face");
            career.Player.Fit(crew: 60);
            career.Company.Chest = chest;
            var stayed = career.Forecast().Staying;
            Assert.True(career.Divide().Done);
            Assert.Equal(0, career.Company.Chest);
            return (career.Willing, stayed);
        }

        var (mean, fair, rich) = (After(1500), After(26000), After(60000));
        Assert.True(mean.Willing < fair.Willing && fair.Willing < rich.Willing, $"{mean} {fair} {rich}");
        Assert.True(mean.Stayed < fair.Stayed && fair.Stayed <= rich.Stayed, $"{mean} {fair} {rich}");
    }

    [Fact]
    public void You_keep_a_quarter_and_your_flagship()
    {
        var career = new Career(GameData.Rules, 5);
        career.Company.Fortune = 100;
        career.Company.Chest = 8000;
        career.State.Prizes.Add(new Prize { Name = "Prize", Kind = "brigantine", Hull = 1, Sails = 1, Guns = 20, Ship = -1 });
        var share = career.Forecast();
        Assert.Equal((8000 + share.Extra) * 0.25, share.Yours, 6);
        var day = career.Day;
        career.Divide();
        Assert.Equal(100 + share.Yours, career.Company.Fortune, 6);
        Assert.Empty(career.State.Prizes);
        Assert.Equal("sloop", career.Player.Kind);
        Assert.Equal(GameData.Rules.Data.Crew.DivideDays, career.Day - day, 6);
        Assert.True(career.MonthsOut < 0.01 && career.Company.Morale > 60);
    }

    [Fact]
    public void Unhappy_men_desert_and_a_mutinous_crew_rises()
    {
        var career = Voyage(60, 0, 40);
        career.Company.Morale = 20;
        career.Company.Began = career.Day - 1500;
        career.Player.MoveTo(career.Rules.Chart.Places["tortuga"], 0, 0);
        Assert.True(career.EnterPort().Done);
        Assert.InRange(career.Player.Crew, 40, 57);
        Assert.Contains(career.Log, l => l.Text.Contains("didn't come back"));

        Assert.True(career.LeavePort().Done);
        career.Company.Morale = 9;
        career.Company.Grief = 40;
        var before = career.Player.Crew;
        for (var i = 0; i < 60 * World.TicksPerSecond && career.Scene is null; i++) career.Step();
        Assert.Equal("The crew comes aft", career.Scene?.Title);
        career.Choose("go");
        Assert.True(career.Scene is null && career.Player.Crew < before && career.Player.Crew >= career.Flagship.MinCrew);
        Assert.True(career.Company.Morale > Tuning.MutinyBelow);
    }

    [Fact]
    public void Every_change_of_mood_is_told_with_its_cause()
    {
        var career = Voyage(60, 0, 2);
        for (var month = 0; month < 10 && career.Scene is null; month++) career.Pass(30.4);
        var told = career.Log.Where(l => l.Text.StartsWith("Crew: worse")).ToArray();
        Assert.True(told.Length >= 2);
        Assert.All(told, l => Assert.True(l.Text.Split(". ").Length >= 2 && l.Change is not null, l.Text));
    }
}
