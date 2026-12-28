using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class DuelTests
{
    private const int Fights = 80;

    private static Duel New(string captain, ulong seed) =>
        new(GameData.Tuning, GameData.Ships["sloop"], GameData.Ships["merchantman"], GameData.Temperaments[captain], seed);

    private static readonly Lazy<Dictionary<(string Captain, string Bot), (DuelReport Report, Duel Duel)[]>> All = new(() =>
        GameData.Temperaments.Keys.SelectMany(c => Bot.All.Select(b => (c, b))).ToDictionary(x => (x.c, x.b.Name), x =>
        {
            var results = new (DuelReport, Duel)[Fights];
            Parallel.For(0, Fights, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, i =>
            {
                var duel = New(x.c, (ulong)i + 1);
                results[i] = (x.b.Fight(duel, limit: 300), duel);
            });
            return results;
        }));

    private static double Wins(string captain, Bot bot) => All.Value[(captain, bot.Name)].Count(r => r.Report.Won) / (double)Fights;
    private static double Prize(string captain, Bot bot) => All.Value[(captain, bot.Name)].Average(r => r.Report.Prize);

    [Fact]
    public void Same_seed_and_orders_give_the_same_fight()
    {
        var (a, b) = (Bot.Rake.Fight(New("proud", 7)), Bot.Rake.Fight(New("proud", 7)));
        Assert.Equal((a.End, a.Seconds, a.Prize), (b.End, b.Seconds, b.Prize));
        Assert.Equal(a.Reasons, b.Reasons);
    }

    [Theory, InlineData("proud"), InlineData("cautious")]
    public void More_than_one_way_to_win_works(string captain)
    {
        var working = Bot.All.Where(b => Wins(captain, b) >= 0.6).Select(b => b.Name).ToArray();
        Assert.True(working.Length >= 2, $"only {string.Join(", ", working)} worked");
    }

    [Theory, InlineData("proud"), InlineData("cautious")]
    public void Chain_then_grape_is_not_always_the_answer(string captain)
    {
        // Something else wins clearly more often without giving up much of the prize.
        var better = Bot.All.Where(b => Wins(captain, b) > Wins(captain, Bot.ChainThenGrape) + 0.08 && Prize(captain, b) > Prize(captain, Bot.ChainThenGrape) * 0.9);
        Assert.NotEmpty(better);
    }

    [Fact]
    public void Temperaments_fight_differently()
    {
        double Share(string captain, Func<Duel, double> of) => All.Value[(captain, Bot.Batter.Name)].Average(r => of(r.Duel));

        // The cautious captain runs and cuts at your sails. The proud one stands and batters your hull.
        Assert.True(Share("cautious", d => d.Hers.Tally.Fired[Shot.Chain]) > 3 * Share("proud", d => d.Hers.Tally.Fired[Shot.Chain]) + 1);
        Assert.True(Share("cautious", d => d.World.Captains[0].Goal == Goal.Outgun ? 1 : 0) < 0.5);

        // One gives up much sooner than the other.
        double HullAtSurrender(string captain) => All.Value[(captain, Bot.Batter.Name)].Where(r => r.Report.End == DuelEnd.Captured).Average(r => r.Duel.Hers.Hull);
        Assert.True(HullAtSurrender("cautious") > HullAtSurrender("proud") + 0.1);
    }

    [Fact]
    public void Every_result_comes_with_reasons()
    {
        var reports = All.Value.Values.SelectMany(r => r).Where(r => r.Duel.Report is not null).Select(r => r.Report).ToArray();
        Assert.All(reports, r => Assert.InRange(r.Reasons.Count, 1, 3));
        Assert.True(reports.Count(r => r.Reasons.Count >= 2) > reports.Length * 0.9);
        Assert.Contains(reports, r => !r.Won);
    }

    [Fact]
    public void The_moment_a_fight_ends_can_still_be_seen()
    {
        var duel = New("cautious", 2);
        List<WorldEvent> last = [];
        Assert.Equal(DuelEnd.Captured, Bot.Batter.Fight(duel, watch: d => last = [.. d.World.Events]).End);
        Assert.Contains(last, e => e is WorldEvent.ShipStruck);

        for (var i = 0; i < 120; i++) duel.Step();
        Assert.Equal(1, duel.World.BattlePace);
    }

    [Fact]
    public void Fights_are_short_enough_to_repeat()
    {
        var seconds = All.Value.Values.SelectMany(r => r).Select(r => r.Report.Seconds).Order().ToArray();
        Assert.InRange(seconds[seconds.Length / 2], 45, 180);
    }
}
