using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class SalvageTests
{
    [Fact]
    public void Bearings_and_lead_line_both_matter_and_one_recovery_pays_once()
    {
        var (career, chart) = ReachTheBank();
        Assert.False(career.SoundWreck(chart, DiveSite.One).Done);
        Assert.False(career.DiveWreck(chart, DiveSite.One).Done);
        Assert.True(career.TakeWreckBearings(chart).Done);
        Assert.False(career.TakeWreckBearings(chart).Done);
        Assert.All(career.SalvageSites(chart), station => Assert.Null(station.Fathoms));

        foreach (var station in career.SalvageSites(chart).ToArray())
            Assert.True(career.SoundWreck(chart, station.Site).Done);
        var clue = career.WreckClue(chart);
        var sites = career.SalvageSites(chart).ToArray();
        var inCorridor = sites.Where(s => InCorridor(s, clue));
        var inDepth = sites.Where(s => MatchesBed(s, clue));
        Assert.Equal(2, inCorridor.Count());
        Assert.Equal(2, inDepth.Count());
        var match = Assert.Single(inCorridor.Intersect(inDepth));

        var purse = career.Purse;
        var day = career.Day;
        Assert.False(career.DiveWreck(chart, inDepth.Single(s => s != match).Site).Done);
        Assert.Equal(day + .5, career.Day);
        Assert.Equal(purse, career.Purse);
        Assert.True(career.DiveWreck(chart, match.Site).Done);
        Assert.True(chart.Solved);
        Assert.Equal(purse + chart.Reward, career.Purse);
        Assert.False(career.DiveWreck(chart, match.Site).Done);
        Assert.Equal(purse + chart.Reward, career.Purse);
    }

    [Fact]
    public void An_arriving_squall_interrupts_a_dive_and_the_soundings_survive_a_reload()
    {
        var (career, chart) = ReachTheBank();
        var site = FindTheWreck(career, chart);
        var weather = career.World.Weather!;
        var travel = weather.Tuning.StormSpeed * career.World.SpeedScale * career.Rules.Tuning.Clock.TravelSecondsPerDay * .5;
        weather.Brew(career.Player.Position + Vec2.FromBearing(career.World.Wind.From, travel), Math.Min(travel * .7, 260), 240);
        Assert.Null(career.WreckWindow(chart));
        var answer = career.DiveWreck(chart, site);
        Assert.False(answer.Done);
        Assert.Contains("squall", answer.Text);
        Assert.False(chart.Solved);
        var saved = career.Save();
        var loaded = Career.Load(career.Rules, saved, "The Sounding Book");
        var retried = loaded.State.Treasures.Single(t => t.Id == chart.Id);
        Assert.Equal(career.SalvageSites(chart).ToArray(), loaded.SalvageSites(retried).ToArray());
        Assert.Contains("squall", loaded.WreckWindow(retried));
        loaded.World.Weather!.Restore(new WeatherState(.32, 1000, null));
        Assert.True(loaded.DiveWreck(retried, site).Done);
    }

    [Fact]
    public void A_nearby_rival_interrupts_work_until_the_vessel_leaves_the_bank()
    {
        var (career, chart) = ReachTheBank();
        var rival = career.State.Rivals.Select(career.RivalShip).First(ship => ship is not null)!;
        rival.Position = career.Player.Position + new Vec2(35, 0);
        rival.Lying = false;
        rival.Way = career.Rules.Chart.RouteFrom(rival.Position, rival.To);
        rival.Along = 0;
        Assert.Contains(rival.Name, career.WreckWindow(chart));
        Assert.False(career.TakeWreckBearings(chart).Done);
        rival.Position += new Vec2(900, 0);
        rival.Way = career.Rules.Chart.RouteFrom(rival.Position, rival.To);
        Assert.True(career.TakeWreckBearings(chart).Done);
    }

    [Fact]
    public void The_dive_requires_spare_hands_on_the_flagship()
    {
        var (career, chart) = ReachTheBank();
        var site = FindTheWreck(career, chart);
        career.Player.Fit(crew: career.Flagship.MinCrew + 3);
        Assert.False(career.DiveWreck(chart, site).Done);
        Assert.Contains("four spare hands", career.CannotDiveWreck(chart, site));
        career.Player.Fit(crew: career.Flagship.MinCrew + 4);
        Assert.True(career.DiveWreck(chart, site).Done);
    }

    [Fact]
    public void A_save_cannot_admit_a_sounding_made_before_the_bearings_were_taken()
    {
        var (career, chart) = ReachTheBank();
        chart.Soundings.Casts.Add(DiveSite.One);
        var saved = career.Save();
        var error = Assert.Throws<DataFileException>(() => Career.Load(career.Rules, saved, "False sounding"));
        Assert.Contains("The wreck soundings are inconsistent", error.Message);
    }

    private static int Modulo(int bearing) => (bearing + 360) % 360;
    private static bool InCorridor(WreckSounding s, WreckBearing hint) =>
        Modulo(s.Bearing - hint.First) <= Modulo(hint.Last - hint.First);
    private static bool MatchesBed(WreckSounding s, WreckBearing hint) =>
        s.Fathoms == hint.Fathoms && s.Bottom == hint.Trace;

    private static DiveSite FindTheWreck(Career career, TreasureHunt chart)
    {
        Assert.True(career.TakeWreckBearings(chart).Done);
        var clue = career.WreckClue(chart);
        foreach (var station in career.SalvageSites(chart).Where(s => InCorridor(s, clue)).ToArray())
        {
            Assert.True(career.SoundWreck(chart, station.Site).Done);
            if (MatchesBed(career.SalvageSites(chart).Single(s => s.Site == station.Site), clue))
                return station.Site;
        }
        throw new InvalidOperationException("The sounded bed never matched the account of the wreck.");
    }

    private static (Career, TreasureHunt) ReachTheBank()
    {
        var career = new Career(GameData.Rules, 23);
        var chart = career.State.Treasures.Single(t => t.Id == 1);
        Assert.True(career.MatchTreasure(chart, chart.Mark).Done);
        Assert.True(career.LeavePort().Done);
        career.World.Weather!.Restore(new WeatherState(.32, 1000, null));
        career.Player.MoveTo(career.Rules.Chart.Aim(chart.Mark), 0, 0);
        Assert.True(career.AtTreasure(chart));
        return (career, chart);
    }
}
