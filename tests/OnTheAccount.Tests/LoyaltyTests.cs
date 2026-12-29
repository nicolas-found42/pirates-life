using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

/// <summary>The same world, seen from different sides.</summary>
public class LoyaltyTests(ITestOutputHelper output)
{
    private static readonly Nation[] Crowns = Career.Crowns;

    /// <summary>What a career came to, for comparing with another.</summary>
    private sealed record Life(string Name, Career Career, CareerBot Bot, HashSet<Nation> Robbed, int Hunted, HashSet<string> Shut)
    {
        public string[] Open => [.. Career.Rules.Data.Towns.Keys.Where(k => Career.Refusal(k) is null)];
    }

    private static Life Live(string name, Nation serves, ulong seed, double years, Ensign flag, params Nation[] spares)
    {
        var career = new Career(GameData.Rules, seed);
        var home = serves == Nation.Pirates ? "tortuga" : career.Capital(serves);
        career.LeavePort();
        career.Player.MoveTo(GameData.Chart.Places[home], 0, 0);
        Assert.True(career.EnterPort().Done);
        if (serves != Nation.Pirates)
        {
            career.State.Standing[serves] = 15;
            Assert.True(career.AcceptHonour().Done);
        }

        var bot = new CareerBot(career, raids: true) { Serves = serves, Flag = flag, Spares = [.. spares] };
        HashSet<string> shut = [];
        var hunted = 0;
        for (var month = 0; month < years * 12; month++)
        {
            bot.Play(30.4);
            shut.UnionWith(career.Rules.Data.Towns.Keys.Where(k => career.Refusal(k) is not null));
            hunted += career.State.Vessels.Count(v => v.Hunting);
        }

        // A failed mission can lower standing in the same month as an unrelated capture.
        Assert.Equal(career.State.Deeds.Prizes, bot.Captures.Count + (career.Spoils is null ? 0 : 1));
        HashSet<Nation> robbed = [.. bot.Captures.Where(Crowns.Contains)];
        if (career.Spoils is { } last && Crowns.Contains(last.Nation)) robbed.Add(last.Nation);
        return new Life(name, career, bot, robbed, hunted, shut);
    }

    [Theory, InlineData(5), InlineData(8)]
    public void Careers_with_different_loyalties_play_differently_in_the_same_world(int seed)
    {
        (string, Nation, Ensign, Nation[])[] sides =
        [
            ("England", Nation.England, new(Colours.Own), [Nation.England]),
            ("France", Nation.France, new(Colours.Own), [Nation.France]),
            ("Pirate", Nation.Pirates, new(Colours.Black), []),
        ];
        var lives = sides.AsParallel().AsOrdered().Select(s => Live(s.Item1, s.Item2, (ulong)seed, 6, s.Item3, s.Item4)).ToArray();
        foreach (var life in lives)
        {
            var state = life.Career.State;
            output.WriteLine($"{life.Name}: {string.Join(", ", Crowns.Select(c => $"{c} {state.Standing[c]:0} rank {life.Career.With(c).Rank}"))}. Fear {state.Renown.Fear:0}, word {state.Renown.Word:0}. "
                + $"{state.Deeds.Prizes} prizes, {state.Deeds.Losses} losses, {state.Deeds.Missions} missions ({string.Join(", ", life.Bot.Took.GroupBy(m => m.Kind).Select(g => $"{g.Key} {g.Count()}"))}). "
                + $"{life.Open.Length} ports open, {life.Shut.Count} shut at some time, {life.Hunted} hunter months. Robbed {string.Join(", ", life.Robbed)}. Plunder {state.Deeds.Plunder:0}");
        }

        var (england, france, pirate) = (lives[0], lives[1], lives[2]);

        // Each rises with its own side, and nobody makes an officer of a pirate.
        Assert.True(england.Career.With(Nation.England).Rank >= 1 && england.Career.With(Nation.France).Rank == 0);
        Assert.True(france.Career.With(Nation.France).Rank >= 1 && france.Career.With(Nation.England).Rank == 0);
        Assert.All(Crowns, c => Assert.Equal(0, pirate.Career.With(c).Rank));
        Assert.True(england.Career.State.Standing[Nation.England] > france.Career.State.Standing[Nation.England]);
        Assert.True(france.Career.State.Standing[Nation.France] > england.Career.State.Standing[Nation.France]);

        // Different prey, different people to work for, and different harbours that turn them away.
        Assert.Contains(Nation.France, england.Robbed);
        Assert.DoesNotContain(Nation.France, france.Robbed);
        Assert.True(pirate.Robbed.Count >= 3);
        Assert.All(england.Bot.Took, m => Assert.Equal(Nation.England, m.For));
        Assert.All(france.Bot.Took, m => Assert.Equal(Nation.France, m.For));
        Assert.NotEmpty(pirate.Bot.Took);
        Assert.DoesNotContain(pirate.Bot.Took, m => m.Kind is Errand.Blockade or Errand.Envoy);
        Assert.False(england.Shut.SetEquals(france.Shut));

        // And all three are still able to earn a living.
        Assert.All(lives, life => Assert.True(life.Career.State.Deeds.Prizes >= 6 && life.Open.Length > 10, life.Name));
    }
}
