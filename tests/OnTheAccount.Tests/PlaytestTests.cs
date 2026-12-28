using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class PlaytestTests
{
    private static readonly PlaytestGuide Guide = GameData.Load<PlaytestGuide>("playtest.json");

    private static PlaytestPart Part(string key) => Guide.Parts.Single(p => p.Key == key);

    [Fact]
    public void Every_question_can_be_told_apart_and_has_a_choice()
    {
        Assert.Equal(["handling", "switch", "duel", "boarding"], Guide.Parts.Select(p => p.Key));
        Assert.All(Guide.Parts, part =>
        {
            Assert.Equal("verdict", part.Asks[0].Key);
            Assert.Equal(part.Asks.Length, part.Asks.Select(a => a.Key).Distinct().Count());
            Assert.All(part.Asks, a => Assert.True(a.Options.Distinct().Count() == a.Options.Length && a.Options.Length > 1));
            Assert.NotEmpty(part.Goals);
        });
    }

    [Fact]
    public void Goals_match_what_the_prototypes_offer()
    {
        Assert.All(Part("handling").Goals, g => Assert.Contains(g.Key, GameData.Ships.Keys));
        Assert.Equal(GameData.Load<BoardingData>("boardings.json").Situations.Length, Part("boarding").Goals[0].Target);
    }

    [Fact]
    public void A_part_is_enough_only_when_every_goal_is_met()
    {
        var log = new PlaytestLog();
        var part = Part("switch");
        for (var i = 0; i < 5; i++) log.Of(part).Count("easing");
        Assert.False(log.Enough(part));
        Assert.Equal("Easing camera 5/5, Fade 0/5", log.Progress(part));

        for (var i = 0; i < 6; i++) log.Of(part).Count("fade");
        Assert.True(log.Enough(part));
        Assert.Equal("Easing camera 5/5, Fade 5/5", log.Progress(part));
    }

    [Fact]
    public void A_playtest_can_be_stopped_and_picked_up_again()
    {
        var log = new PlaytestLog { Started = new DateTime(2026, 12, 28), Part = 2, Notes = "Line one\n\"two\"" };
        log.Of(Part("duel")).Count("fights", 4);
        log.Of(Part("duel")).Answers["verdict"] = "No";
        log.Of(Part("switch")).Changes["Escape range"] = "800 to 500";

        var back = DataFile.Parse<PlaytestLog>(DataFile.Write(log), "playtest log");

        Assert.Equal(2, back.Part);
        Assert.Equal(log.Report(Guide), back.Report(Guide));
        Assert.Equal(4, back.Of(Part("duel")).Counts["fights"]);
    }

    [Fact]
    public void The_report_holds_answers_play_and_notes()
    {
        var log = new PlaytestLog { Started = new DateTime(2026, 12, 28), Notes = "More sea shanties" };
        var duel = log.Of(Part("duel"));
        duel.Seconds = 1500;
        duel.Count("fights", 10);
        duel.Count("lost", 3);
        duel.Count("captured", 7);
        duel.Answers["dull"] = "6";
        duel.Notes = "Round shot wins\n\nevery time ";
        log.Of(Part("switch")).Changes["Escape range"] = "800 to 500";

        var report = log.Report(Guide);

        Assert.Contains("- Dull from fight number: **6**\n", report);
        Assert.Contains("- Does it hold up ten times: **not answered**\n", report);
        Assert.Contains("- Played for 25 min: fights 10, captured 7, lost 3\n", report);
        Assert.Contains("- Changed with the sliders: Escape range, 800 to 500\n", report);
        Assert.Contains("\n> Round shot wins\n>\n> every time\n", report);
        Assert.EndsWith("### Anything else\n\n> More sea shanties\n", report);
        Assert.Equal(Guide.Parts.Sum(p => p.Asks.Length) - 1, log.Unanswered(Guide));
    }
}
