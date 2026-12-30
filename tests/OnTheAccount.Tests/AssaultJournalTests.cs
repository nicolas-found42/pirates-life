using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class AssaultJournalTests
{
    [Theory]
    [InlineData("press", "The garrison repulsed your assault on Baracoa", 3)]
    [InlineData("withdraw", "You withdrew from Baracoa without taking it", 2)]
    public void The_journal_distinguishes_a_failed_attack_from_an_order_to_retreat(string order, string outcome, int losses)
    {
        var career = new Career(GameData.Rules, 8);
        Assert.True(career.LeavePort().Done);
        var harbour = GameData.Chart.Map.Harbours["baracoa"];
        career.Player.MoveTo(harbour.Anchorage(), harbour.Seaward, 0);
        var town = career.State.Ports["baracoa"];
        town.Fort = 0;
        town.Garrison = 10;
        var men = career.Men;
        Assert.True(career.BeginAssault("baracoa").Done);
        foreach (var prefix in new[] { "walls-", "treasury-" })
            career.Choose(career.Scene!.Now!.Choices.Last(c => c.Key.StartsWith(prefix, StringComparison.Ordinal)).Key);
        career.Choose("land");
        Assert.Equal("A white cloth at the gate", career.Scene!.Now!.Heading);
        Assert.InRange(career.Scene.Now.Choices.Single(c => c.Key == "press").Chance!.Value, .87, .88);
        career.Choose(order);
        Assert.Equal("Back to the ships", career.Scene.Now!.Heading);
        career.Choose("return");

        Assert.Null(career.LastTownVictory);
        Assert.Equal(men - losses, career.Men);
        Assert.Equal(-7.5 + career.Rules.Data.Standing.FadePerMonth / 30, career.State.Standing[Nation.Spain], 8);
        var entry = Assert.Single(career.Log, e => e.Kind == LogKind.Battle && e.Text.Contains("casualties ashore"));
        Assert.StartsWith($"{outcome}. {losses} casualties ashore", entry.Text);
        Assert.DoesNotContain(order == "press" ? "withdrew" : "repulsed", entry.Text);
    }
}
