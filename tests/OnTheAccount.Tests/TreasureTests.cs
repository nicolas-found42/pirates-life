using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class TreasureTests
{
    [Fact]
    public void The_pilot_can_sail_to_a_cache_and_fund_the_first_storehouse()
    {
        // Use the starting ship, wind, purse and supplies. Both passages run the real helm and sails.
        var career = new Career(GameData.Rules, 7);
        var chart = career.State.Treasures[0];
        var start = career.Company.Fortune;
        Assert.True(career.MatchTreasure(chart, ClosestInk(career, chart)).Done);
        Assert.True(career.LeavePort().Done);
        Sail(career, chart.Mark);
        Assert.True(career.AtTreasure(chart));
        foreach (var step in new[] { "Sailors' cairn", "Reed ford", "Twin stones" })
        {
            var route = Assert.Single(career.ExpeditionRoutes(chart), r => r.Name == step);
            Assert.True(career.FollowExpedition(chart, route.Index).Done);
        }
        Assert.Equal(1800, career.Company.Chest);
        Assert.Equal(start, career.Company.Fortune);

        var cove = Assert.Single(Career.Coves, c => c.Name == "Pilot's Cut");
        Sail(career, cove.Mark);
        Assert.Equal(cove, career.NearbyCove);
        Assert.True(career.FoundHideout(cove).Done);
        Assert.False(career.UpgradeHideout(HideoutBuilding.Storehouse).Done);
        Assert.True(career.Divide().Done);
        Assert.Equal(start - Career.HideoutFoundingCost + 450, career.Company.Fortune);
        Assert.True(career.UpgradeHideout(HideoutBuilding.Storehouse).Done);
        Assert.True(career.LeaveHideout().Done);
        var loaded = Career.Load(career.Rules, career.Save(), "A storehouse at the Cut");
        Assert.Equal(1, loaded.State.Hideout.Storehouse);
        Assert.Equal(170, loaded.Company.Fortune);
        Assert.True(loaded.State.Treasures[0].Solved);
        Assert.True(loaded.AtSea);
    }

    private static void Sail(Career career, string mark)
    {
        var pilot = new PassagePilot(mark, career.Plot(mark).Via);
        for (int tick = 0; tick < 10_000 && pilot.Stop(career.World) is null && career.AtSea; tick++)
        {
            var (helm, sail) = pilot.Orders(career.World);
            career.Step(helm, sail);
        }
        Assert.True(pilot.Arrived(career.World), pilot.Stop(career.World));
    }

    private static string ClosestInk(Career career, TreasureHunt chart)
    {
        var marks = career.Rules.Chart.Marks;
        var start = marks[chart.Reference].Spot();
        return chart.Options.MinBy(k => Angles.Between(chart.ShownBearing, (marks[k].Spot() - start).Bearing))!;
    }

    [Fact]
    public void A_paid_copy_and_the_pilots_correction_survive_reloading()
    {
        var career = new Career(GameData.Rules, 7);
        var chart = career.State.Treasures[2];
        var purse = career.Purse;
        Assert.False(career.MatchTreasure(chart, chart.Mark).Done);
        Assert.False(career.CheckBearing(chart).Done);
        Assert.True(career.BuyChart(chart).Done);
        Assert.False(career.BuyChart(chart).Done);
        Assert.Equal(purse - chart.Price, career.Purse);
        Assert.False(career.MatchTreasure(chart, ClosestInk(career, chart)).Done);
        Assert.True(career.LeavePort().Done);
        Assert.False(career.CheckBearing(chart).Done);
        Assert.True(NationTests.Call(career, "tortuga").Done);
        Assert.True(career.CheckBearing(chart).Done);
        var restored = Career.Load(career.Rules, career.Save(), "The ink ran");
        Assert.False(restored.MatchTreasure(chart, chart.Mark).Done);
        var corrected = restored.State.Treasures[chart.Id];
        Assert.True(corrected.Corrected && corrected.Bought);
        Assert.NotEqual(corrected.InkBearing, corrected.ShownBearing);
        Assert.True(restored.MatchTreasure(corrected, ClosestInk(restored, corrected)).Done);
        Assert.False(restored.MatchTreasure(corrected, corrected.Mark).Done);
        Assert.False(restored.AtTreasure(corrected));
    }

    [Fact]
    public void Every_career_has_distinct_sites_with_readable_choices_and_navigable_approaches()
    {
        HashSet<string> starters = [];
        for (ulong seed = 1; seed <= 24; seed++)
        {
            var c = new Career(GameData.Rules, seed);
            var charts = c.State.Treasures;
            starters.Add(charts[0].Mark);
            Assert.Equal(26, charts.Select(h => h.Mark).Distinct().Count());
            foreach (var h in charts)
            {
                Assert.Equal(h.AtSea, c.Rules.Chart.Marks[h.Mark].Offshore());
                Assert.True(c.Rules.Chart.FromShoal(c.Rules.Chart.Aim(h.Mark)) >= 48);
                Assert.Equal(h.Misprint, h.Mark != ClosestInk(c, h));
                var rays = h.Options.Select(k => (c.Rules.Chart.Marks[k].Spot() - c.Rules.Chart.Marks[h.Reference].Spot()).Bearing).ToArray();
                for (var i = 0; i < rays.Length; i++)
                    Assert.True(Angles.Between(rays[i], rays[(i + 1) % rays.Length]) >= 34);
            }
        }
        Assert.True(starters.Count > 1);
    }

    [Theory]
    [InlineData("duplicate")]
    [InlineData("unpaid")]
    [InlineData("closed")]
    [InlineData("answer")]
    [InlineData("route")]
    public void A_damaged_notebook_cannot_invent_progress(string damage)
    {
        var career = new Career(GameData.Rules, 19);
        var charts = career.State.Treasures;
        switch (damage)
        {
            case "duplicate": charts[0].Options[1] = charts[0].Options[0]; break;
            case "unpaid": charts[2].Matched = true; break;
            case "closed": charts[7].Matched = true; break;
            case "answer": career.State.LegendsSolved.Add(2); break;
            case "route": charts[0].Expedition.Leg = 1; break;
        }
        Assert.Throws<DataFileException>(() => Career.Load(career.Rules, career.Save(), "Torn chart"));
    }
}
