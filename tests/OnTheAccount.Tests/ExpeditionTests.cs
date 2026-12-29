using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class ExpeditionTests
{
    [Theory]
    [InlineData(7UL)]
    [InlineData(26UL)]
    [InlineData(40UL)]
    public void Visible_clues_lead_to_one_recovery_across_a_save(ulong seed)
    {
        var (career, hunt) = AtLandfall(seed);
        var chest = career.Company.Chest;
        var day = career.Day;
        for (int leg = 0; leg < Career.ExpeditionLegs; leg++)
        {
            var clue = career.ExpeditionClue(hunt);
            var route = Assert.Single(career.ExpeditionRoutes(hunt), route => ClueNames(clue, route.Landmark));
            var provisions = career.Company.Cargo[Good.Provisions];
            var result = career.FollowExpedition(hunt, route.Index);
            Assert.True(result.Done, result.Text);
            Assert.Equal(leg + 1, hunt.Expedition.Leg);
            Assert.True(career.Company.Cargo[Good.Provisions] <= provisions - route.Provisions + 1e-9);
            if (leg == 0)
            {
                career = Career.Load(career.Rules, career.Save(), "Expedition in progress");
                hunt = career.State.Treasures.Single(h => h.Id == hunt.Id);
                Assert.Equal(1, hunt.Expedition.Leg);
            }
        }

        Assert.True(hunt.Solved);
        Assert.True(career.Day > day);
        Assert.Equal(chest + hunt.Reward, career.Company.Chest);
        Assert.Empty(career.ExpeditionRoutes(hunt));
        Assert.False(career.FollowExpedition(hunt, 0).Done);
        var loaded = Career.Load(career.Rules, career.Save(), "Recovered the cache");
        Assert.True(loaded.State.Treasures.Single(h => h.Id == hunt.Id).Solved);
        Assert.Equal(chest + hunt.Reward, loaded.Company.Chest);
    }

    [Fact]
    public void A_wrong_turn_costs_time_and_food_and_stays_crossed_out_after_return()
    {
        var (career, hunt) = AtLandfall(19);
        var route = career.ExpeditionRoutes(hunt).First(r => !ClueNames(career.ExpeditionClue(hunt), r.Landmark));
        var day = career.Day;
        var provisions = career.Company.Cargo[Good.Provisions];
        Assert.True(career.FollowExpedition(hunt, route.Index).Done);
        Assert.Equal(0, hunt.Expedition.Leg);
        Assert.True(career.Day > day);
        Assert.True(career.Company.Cargo[Good.Provisions] < provisions);
        Assert.True(career.ReturnFromExpedition(hunt).Done);

        var loaded = Career.Load(career.Rules, career.Save(), "Turned back");
        var remembered = loaded.State.Treasures.Single(h => h.Id == hunt.Id);
        Assert.True(loaded.ExpeditionRoutes(remembered).Single(r => r.Index == route.Index).Searched);
        var before = loaded.Save();
        Assert.False(loaded.FollowExpedition(remembered, route.Index).Done);
        Assert.Equal(before, loaded.Save());
    }

    [Fact]
    public void Too_few_hands_or_provisions_or_being_away_prevents_committing()
    {
        var (career, hunt) = AtLandfall(7);
        career.Player.Fit(crew: career.Flagship.MinCrew);
        Assert.Contains("hands", career.FollowExpedition(hunt, 0).Text);
        career.Player.Fit(crew: career.Flagship.MinCrew + Career.ExpeditionCrew);
        career.Company.Cargo[Good.Provisions] = 0;
        Assert.Contains("provisions", career.FollowExpedition(hunt, 0).Text);
        career.Player.MoveTo(career.Rules.Chart.Aim(hunt.Mark) + new Vec2(500, 500), 0, 0);
        Assert.Empty(career.ExpeditionRoutes(hunt));
        Assert.False(career.FollowExpedition(hunt, 0).Done);
        Assert.Equal(0, hunt.Expedition.Examined);
        Assert.Equal(0, hunt.Expedition.Leg);
    }

    private static (Career Career, TreasureHunt Hunt) AtLandfall(ulong seed)
    {
        var career = NationTests.Start(seed);
        var hunt = career.State.Treasures[0];
        var matched = career.MatchTreasure(hunt, hunt.Mark);
        Assert.True(matched.Done, matched.Text);
        Assert.True(career.LeavePort().Done);
        career.Player.MoveTo(career.Rules.Chart.Aim(hunt.Mark), 0, 0);
        Assert.True(career.AtTreasure(hunt));
        return (career, hunt);
    }

    // The driver compares the same clue and visible landmarks as the player.
    private static bool ClueNames(string clue, ExpeditionLandmark landmark) =>
        clue.Contains(landmark switch
        {
            ExpeditionLandmark.FigTree => "roots have swallowed",
            ExpeditionLandmark.DryCairn => "piled by hand",
            ExpeditionLandmark.SplitRock => "axe-cut",
            ExpeditionLandmark.ReedFord => "reeds hide your knees",
            ExpeditionLandmark.StoneBridge => "stones bear your weight",
            ExpeditionLandmark.FallenPalm => "cross on the trunk",
            ExpeditionLandmark.LimeKiln => "burned shells",
            ExpeditionLandmark.TwinStones => "two standing stones",
            _ => "lost its bucket",
        }, StringComparison.OrdinalIgnoreCase);
}
