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

    [Fact]
    public void A_proud_merchantman_can_be_taken_several_ways()
    {
        foreach (var bot in Bot.All.Except([Bot.Ram])) Assert.InRange(Wins("proud", bot), 0.75, 1);
        Assert.True(Wins("proud", Bot.Classic) > Wins("proud", Bot.Ram), "boarding at once should be riskier");
    }

    [Fact]
    public void A_cautious_captain_has_to_be_caught() =>
        Assert.True(Wins("cautious", Bot.Ram) > Wins("cautious", Bot.Dismast), "chasing should beat standing off");

    [Fact]
    public void Pounding_a_ship_makes_her_a_poorer_prize_than_cutting_her_sails()
    {
        double Worth(Bot bot) => All.Value[("proud", bot.Name)].Where(r => r.Report.Won).Average(r => r.Report.Prize);
        Assert.True(Worth(Bot.Batter) < Worth(Bot.Dismast) * 0.92, $"{Worth(Bot.Batter)} against {Worth(Bot.Dismast)}");
    }

    [Fact]
    public void A_warship_must_be_worn_down_before_boarding()
    {
        Assert.InRange(Wins("hunter", Bot.Ram), 0, 0.3);
        Assert.True(Wins("hunter", Bot.Classic) > Wins("hunter", Bot.Ram) + 0.3);
    }

    /// <summary>The 2004 captain's choices, as strikes, fights, boards or runs. Rows are sails, then crew, then guns.</summary>
    [Theory]
    [InlineData(1, 1, 1, Goal.Outgun), InlineData(0.5, 0.3, 0.5, Goal.Surrender), InlineData(1, 0.3, 0.5, Goal.Flee)]
    [InlineData(1, 1, 0.5, Goal.Board), InlineData(0.5, 1, 1, Goal.Outgun), InlineData(0, 1, 1, Goal.Surrender)]
    public void Captains_weigh_the_odds_as_in_2004(double sails, double crew, double guns, Goal expected)
    {
        // Two like ships, the second cut down to the shares given.
        var like = GameData.Ships["brigantine"];
        var world = new World(GameData.Tuning, GameData.EmptySea, 1);
        var you = world.AddShip(like, default, 0);
        var she = world.AddShip(like with { Crew = (int)(like.Crew * crew), Guns = (int)(like.Guns * guns) }, new Vec2(70, 0), 0);
        world.Step(new Command.HoldWind(0, 0), new Command.CutClock(true), new Command.Engage(1, false));
        var chain = GameData.Tuning with { Gunnery = GameData.Tuning.Gunnery with { Shots = new(GameData.Tuning.Gunnery.Shots) { [Shot.Chain] = GameData.Tuning.Gunnery.Shots[Shot.Chain] with { Crew = 0 } } } };
        world.Step(new Command.SetTuning(chain), new Command.LoadShot(0, Shot.Chain));
        for (var i = 0; i < 60 * 300 && she.Sails > sails; i++) world.Step(new Command.Fire());
        Assert.InRange(she.Sails, 0, sails);
        Assert.Equal(expected, Captain.Weigh(she, you, GameData.Temperaments["hunter"]));
    }

    /// <summary>Lots are 0 to 9 on an undamaged ship, and a tie goes to chain, so 55 of 100 are chain.</summary>
    [Fact]
    public void Captains_pick_their_shot_as_in_2004()
    {
        var world = new World(GameData.Tuning, GameData.EmptySea, 1);
        var you = world.AddShip(GameData.Ships["sloop"], default, 0);
        var she = world.AddShip(GameData.Ships["brigantine"], new Vec2(70, 0), 0);
        var random = new SimRandom(1);
        Captain With(bool chain, bool grape) => new(she, Behaviour.Trader) { HasChain = chain, HasGrape = grape };
        double Chain() => Enumerable.Range(0, 4000).Count(_ => With(true, true).PickShot(random, Goal.Outgun, you) == Shot.Chain) / 4000.0;

        Assert.Equal(Shot.Grape, With(true, true).PickShot(random, Goal.Board, you));
        Assert.Equal(Shot.Chain, With(true, false).PickShot(random, Goal.Board, you));
        Assert.Equal(Shot.Chain, With(true, true).PickShot(random, Goal.Flee, you));
        Assert.Equal(Shot.Round, With(false, true).PickShot(random, Goal.Flee, you));
        Assert.InRange(Chain(), 0.52, 0.58);

        // With her sails nearly half gone, she is almost sure to get more chain, and with none left she gets grape.
        world.Step(new Command.HoldWind(0, 0), new Command.CutClock(true), new Command.Engage(1, false));
        (you, she) = (she, you);
        world.Step(new Command.LoadShot(0, Shot.Chain));
        for (var i = 0; i < 60 * 300 && you.Sails > 0.6; i++) world.Step(new Command.Fire());
        Assert.InRange(Chain(), 0.88, 0.95);
        for (var i = 0; i < 60 * 300 && !you.Dismasted; i++) world.Step(new Command.Fire());
        Assert.Equal(Shot.Grape, With(true, true).PickShot(random, Goal.Flee, you));
    }

    [Fact]
    public void Only_warships_carry_chain_and_grape()
    {
        int Fired(string captain, Shot shot) => Bot.All.SelectMany(b => All.Value[(captain, b.Name)]).Sum(r => r.Duel.Hers.Tally.Fired[shot]);
        Assert.All(new[] { "proud", "cautious" }, c => Assert.Equal(0, Fired(c, Shot.Chain) + Fired(c, Shot.Grape)));
        Assert.True(Fired("proud", Shot.Round) > 0 && Fired("hunter", Shot.Chain) > 0 && Fired("hunter", Shot.Grape) > 0);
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

        // The few cautious captains who stand and fight have all their guns.
        var (cautious, proud) = (Running("cautious"), Running("proud"));
        Assert.True(cautious >= 12 && proud <= 3, $"cautious captains ran {cautious} times of 20 and proud ones {proud}");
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
