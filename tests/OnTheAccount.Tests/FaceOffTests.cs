using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class FaceOffTests
{
    [Theory]
    [InlineData(FaceOffTemperament.Proud, FaceOffEdge.Even, FaceOffEdge.Strong, FaceOffEdge.Weak)]
    [InlineData(FaceOffTemperament.Cautious, FaceOffEdge.Weak, FaceOffEdge.Even, FaceOffEdge.Strong)]
    [InlineData(FaceOffTemperament.Desperate, FaceOffEdge.Even, FaceOffEdge.Weak, FaceOffEdge.Strong)]
    [InlineData(FaceOffTemperament.Calculating, FaceOffEdge.Strong, FaceOffEdge.Weak, FaceOffEdge.Even)]
    [InlineData(FaceOffTemperament.Vain, FaceOffEdge.Weak, FaceOffEdge.Strong, FaceOffEdge.Even)]
    public void Temperament_changes_the_strength_of_all_three_approaches(
        FaceOffTemperament temper, FaceOffEdge strike, FaceOffEdge bluff, FaceOffEdge bargain)
    {
        Assert.Equal(strike, FaceOff.Edge(temper, FaceOffApproach.Strike));
        Assert.Equal(bluff, FaceOff.Edge(temper, FaceOffApproach.Bluff));
        Assert.Equal(bargain, FaceOff.Edge(temper, FaceOffApproach.Bargain));
    }

    [Fact]
    public void A_rival_looks_for_the_previous_move_and_clues_reveal_why()
    {
        var unknown = new FaceOff(new("The captain", FaceOffTemperament.Proud, false, 0), 4);
        Assert.All(unknown.Now!.Choices, c => Assert.Null(c.Chance));
        var known = new FaceOff(new("The captain", FaceOffTemperament.Proud, true, 0), 4);
        Assert.Equal(.73, known.Now!.Choices.Single(c => c.Key == "bluff").Chance);

        known.Choose("bluff");
        Assert.Equal(.60, known.Now!.Choices.Single(c => c.Key == "bluff").Chance!.Value, 6);
        Assert.Equal(.52, known.Now.Choices.Single(c => c.Key == "strike").Chance);
        Assert.Contains("watching", known.Now.Choices.Single(c => c.Key == "bluff").Detail);

        var rematch = new FaceOff(new("The captain", FaceOffTemperament.Proud, true, 0, FaceOffApproach.Bluff, 2), 4);
        Assert.Equal(.47, rematch.Now!.Choices.Single(c => c.Key == "bluff").Chance!.Value, 6);
    }

    [Theory]
    [InlineData("capture", FaceOffEnd.Capture)]
    [InlineData("death", FaceOffEnd.Death)]
    [InlineData("deal", FaceOffEnd.Deal)]
    public void After_two_successes_the_player_chooses_the_ending(string key, FaceOffEnd end)
    {
        FaceOff? scene = null;
        for (ulong seed = 1; seed <= 30 && scene is null; seed++)
        {
            var attempt = Play(seed, .19, "bluff");
            if (attempt.Won == 2) scene = attempt;
        }
        Assert.NotNull(scene);
        Assert.InRange(scene.Won + scene.Lost, 2, 3);
        Assert.Null(scene.Result);
        scene.Choose(key);
        Assert.Equal(end, scene.Result!.End);
        Assert.Null(scene.Now);
    }

    [Fact]
    public void Two_losses_send_the_captain_back_with_a_wound_if_they_risked_a_strike()
    {
        var result = Enumerable.Range(1, 30).Select(seed => Play((ulong)seed, -.19, "strike").Result)
            .First(r => r is { End: FaceOffEnd.Escape });
        Assert.NotNull(result);
        Assert.Equal(2, result.Lost);
        Assert.True(result.Wounded);
        Assert.InRange(result.Won + result.Lost, 2, 3);
    }

    [Fact]
    public void A_closed_deal_cannot_be_selected()
    {
        FaceOff? scene = null;
        for (ulong seed = 1; seed <= 30 && scene is null; seed++)
        {
            var attempt = Play(seed, .19, "bluff", "They do not trust you.");
            if (attempt.Won == 2) scene = attempt;
        }
        Assert.NotNull(scene);
        Assert.NotNull(scene.Now!.Choices.Single(c => c.Key == "deal").Closed);
        Assert.Throws<ArgumentException>(() => scene.Choose("deal"));
        Assert.Null(scene.Result);
    }

    private static FaceOff Play(ulong seed, double advantage, string approach, string? noDeal = null)
    {
        var scene = new FaceOff(new("The captain", FaceOffTemperament.Proud, true, advantage, NoDeal: noDeal), seed);
        while (scene.Won < 2 && scene.Lost < 2) scene.Choose(approach);
        return scene;
    }
}
