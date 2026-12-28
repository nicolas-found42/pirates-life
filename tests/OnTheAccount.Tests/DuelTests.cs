using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class DuelTests
{
    private const int Fights = 80;

    private static Duel New(string captain, ulong seed) =>
        new(GameData.Tuning, GameData.Ships["sloop"], GameData.Ships[captain == "hunter" ? "brigantine" : "merchantman"], GameData.Temperaments[captain], GameData.Boardings.Tuning, seed);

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

    /// <summary>This is how 2004 plays, and it is the starting point on purpose.</summary>
    [Theory, InlineData("proud"), InlineData("cautious")]
    public void Chain_then_grape_then_boarding_reliably_takes_a_merchantman(string captain)
    {
        Assert.InRange(Wins(captain, Bot.Classic), 0.75, 1);
        Assert.True(Wins(captain, Bot.Classic) > Wins(captain, Bot.Ram) + 0.05, "boarding at once should be riskier");
    }

    [Fact]
    public void Pounding_a_proud_ship_wins_but_costs_the_prize() =>
        Assert.True(Prize("proud", Bot.Batter) < Prize("proud", Bot.Classic) * 0.6);

    [Fact]
    public void A_warship_is_no_ship_to_board()
    {
        Assert.InRange(Wins("hunter", Bot.Ram), 0, 0.2);
        Assert.InRange(Wins("hunter", Bot.Classic), 0, 0.5);
    }

    [Fact]
    public void Temperaments_fight_differently()
    {
        // Ten seconds in, before anyone is hurt, one is running and the other is not.
        int Running(string captain) => Enumerable.Range(1, 20).Count(seed =>
        {
            var duel = New(captain, (ulong)seed);
            Bot.Ram.Fight(duel, 10);
            return duel.World.Captains[0].Goal == Goal.Flee;
        });

        var (cautious, proud) = (Running("cautious"), Running("proud"));
        Assert.True(cautious >= 15 && proud <= 3, $"cautious captains ran {cautious} times of 20 and proud ones {proud}");
    }

    [Fact]
    public void Touching_hulls_start_a_boarding_that_decides_the_fight()
    {
        var boarded = All.Value.Values.SelectMany(r => r).Where(r => r.Duel.Boarding is not null).ToArray();
        Assert.NotEmpty(boarded);
        Assert.All(boarded, r => Assert.True(r.Report.End is DuelEnd.Boarded or DuelEnd.ThrownBack or DuelEnd.Overrun, $"{r.Report.End}"));
    }

    /// <summary>A fight that has just come to a boarding.</summary>
    private static Duel Alongside(ulong seed)
    {
        var duel = New("proud", seed);
        for (var limit = 5; duel.Boarding is null && duel.Report is null && limit <= 120; limit += 5)
            Bot.Ram.Fight(duel, limit, stopAtBoarding: true);
        return duel;
    }

    [Fact]
    public void Thinking_during_a_boarding_does_not_lengthen_the_fight()
    {
        var duel = Enumerable.Range(1, 20).Select(s => Alongside((ulong)s)).First(d => d.Boarding is not null);
        var (seconds, where) = (duel.Seconds, duel.Hers.Position);
        for (var i = 0; i < 60 * 30; i++) duel.Step();
        Assert.Equal(seconds, duel.Seconds);
        Assert.Equal(where, duel.Hers.Position);

        while (duel.Report is null) duel.Choose(duel.Boarding!.Now!.Choices.First(c => c.Closed is null).Key);
        Assert.Equal(seconds, duel.Report.Seconds);
    }

    [Fact]
    public void Offering_terms_costs_part_of_the_prize()
    {
        var settled = 0;
        for (ulong seed = 1; seed <= 60; seed++)
        {
            var duel = Alongside(seed);
            while (duel.Boarding is not null && duel.Report is null)
            {
                var open = duel.Boarding.Now!.Choices.Where(c => c.Closed is null).ToArray();
                duel.Choose((open.FirstOrDefault(c => c.Key == "terms") ?? open.FirstOrDefault(c => c.Key == "all") ?? open[0]).Key);
            }

            if (duel.Boarding?.Result is not { End: BoardingEnd.CapturedOnTerms }) continue;
            settled++;
            var whole = 100 * (0.35 + 0.5 * duel.Hers.Hull + 0.15 * duel.Hers.Sails);
            Assert.InRange(duel.Report!.Prize - whole * GameData.Boardings.Tuning.PrizeOnTerms, -1, 1);
        }

        Assert.True(settled > 0, "nobody accepted terms");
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
        Assert.Contains(last, e => e is WorldEvent.EngagementEnded);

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
