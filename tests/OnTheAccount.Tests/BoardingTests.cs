using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class BoardingTests
{
    private static readonly BoardingData Data = GameData.Load<BoardingData>("boardings.json");

    private sealed record Record(Boarder Way, double Worth, double Won, double ShipLost);

    /// <summary>Every fixed way of playing, tried many times in every preset.</summary>
    private static readonly Lazy<Dictionary<string, Record[]>> Tried = new(() => Data.Situations.ToDictionary(s => s.Name, s =>
        Boarder.All.Where(b => s.Hidden || b.Approach != "surprise").AsParallel().WithDegreeOfParallelism(Math.Max(1, Environment.ProcessorCount / 2)).Select(way =>
        {
            const int runs = 1500;
            var results = Enumerable.Range(1, runs).Select(i => way.Play(new Boarding(s, Data.Tuning, (ulong)i))).ToArray();
            return new Record(way, results.Average(Boarder.Worth), results.Count(r => r.Won) / (double)runs, results.Count(r => r.End == BoardingEnd.ShipLost) / (double)runs);
        }).ToArray()));

    private static double Best(IEnumerable<Record> records, Func<Record, double> of) => records.Select(of).DefaultIfEmpty(double.MinValue).Max();

    [Theory]
    [InlineData(0.5, 0.18), InlineData(1, 0.5), InlineData(1.5, 0.71), InlineData(2, 0.82), InlineData(3, 0.92)]
    public void Rounds_are_won_as_often_as_the_design_says(double strength, double expected)
    {
        var plain = new ApproachTuning { FirstRush = 1, Room = 500, UnderGuns = 0 };
        var tuning = Data.Tuning with { Broadside = plain };
        var side = new BoardingSide { Crew = 60, Morale = 1, Officers = 1, Condition = 1, Guns = 0 };
        var situation = Data.Situations[0] with { Yours = side with { Crew = (int)(60 * strength) }, Theirs = side };

        const int runs = 20000;
        var won = 0;
        for (ulong seed = 1; seed <= runs; seed++)
        {
            var scene = new Boarding(situation, tuning, seed);
            scene.Choose("broadside");
            Assert.Equal(expected, scene.Now!.Choices.Single(c => c.Key == "all").Chance!.Value, 0.006);
            scene.Choose("all");
            won += scene.RoundsWon;
        }

        Assert.Equal(expected, won / (double)runs, 0.015);
    }

    [Fact]
    public void Presets_run_from_hopeless_to_easy()
    {
        Assert.True(Data.Situations.Length >= 6);
        var chances = Tried.Value.Values.Select(r => Best(r, x => x.Won)).Order().ToArray();
        Assert.True(chances[0] < 0.1, $"the hardest can be won {chances[0]:P0} of the time");
        Assert.True(chances[^1] > 0.95, $"the easiest can be won {chances[^1]:P0} of the time");
    }

    [Fact]
    public void Every_approach_is_best_somewhere_and_none_everywhere()
    {
        var best = Tried.Value.Values.Select(records => records.MaxBy(r => r.Worth)!.Way.Approach).ToArray();
        Assert.Equal(Boarder.Approaches.Order(), best.Distinct().Order());
    }

    [Fact]
    public void Holding_men_back_is_sometimes_right_and_sometimes_costs_the_win()
    {
        var held = 0;
        var everyone = 0;
        foreach (var records in Tried.Value.Values)
        {
            var (all, some) = (records.Where(r => r.Way.Men == "all").ToArray(), records.Where(r => r.Way.Men != "all").ToArray());
            if (Best(some, r => r.Worth) > Best(all, r => r.Worth) + 5) held++;
            if (Best(all, r => r.Won) > Best(some, r => r.Won) + 0.03) everyone++;
        }

        Assert.True(held >= 2, $"holding back was clearly worth more in {held} presets");
        Assert.True(everyone >= 2, $"sending everyone won clearly more often in {everyone} presets");
    }

    [Fact]
    public void Men_held_back_always_save_the_ship() =>
        Assert.All(Tried.Value.Values.SelectMany(r => r).Where(r => r.Way.Men != "all" && r.Way.Then != "bold"), r => Assert.Equal(0, r.ShipLost));

    [Fact]
    public void Same_seed_and_choices_give_the_same_boarding()
    {
        var way = new Boarder("bow", "most", "bold");
        var (a, b) = (way.Play(new Boarding(Data.Situations[1], Data.Tuning, 9)), way.Play(new Boarding(Data.Situations[1], Data.Tuning, 9)));
        Assert.Equal((a.End, a.YourLosses, a.TheirLosses), (b.End, b.YourLosses, b.TheirLosses));
    }

    [Fact]
    public void A_closed_or_unknown_choice_is_refused()
    {
        var scene = new Boarding(Data.Situations.First(s => !s.Hidden), Data.Tuning, 1);
        Assert.Throws<ArgumentException>(() => scene.Choose("surprise"));
        Assert.Throws<ArgumentException>(() => scene.Choose("press"));
        Assert.NotNull(scene.Now);
    }

    /// <summary>Stands in for a future 3D version: it knows nothing about boarding, only about scenes.</summary>
    [Fact]
    public void Any_display_can_run_it_through_the_shared_interface()
    {
        for (ulong seed = 1; seed <= 200; seed++)
        {
            IScene<object> scene = new Boarding(Data.Situations[(int)(seed % (ulong)Data.Situations.Length)], Data.Tuning, seed);
            var random = new SimRandom(seed);
            var steps = 0;
            while (scene.Now is { } now)
            {
                Assert.NotEmpty(now.Heading);
                Assert.NotEmpty(now.Story);
                var open = now.Choices.Where(c => c.Closed is null).ToArray();
                Assert.InRange(open.Length, 2, 4);
                scene.Choose(open[(int)(random.NextULong() % (ulong)open.Length)].Key);
                steps++;
            }

            Assert.NotNull(scene.Result);
            Assert.InRange(steps, 1, 8);
        }
    }

    [Theory, InlineData(0.02, "hopeless"), InlineData(0.2, "long odds"), InlineData(0.5, "even"), InlineData(0.8, "good"), InlineData(0.95, "near certain")]
    public void Odds_have_words(double chance, string words) => Assert.Equal(words, Odds.InWords(chance));
}
