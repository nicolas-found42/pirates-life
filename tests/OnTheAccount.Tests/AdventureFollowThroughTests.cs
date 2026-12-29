using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class AdventureFollowThroughTests
{
    [Fact]
    public void Both_optional_Good_Intent_witness_outcomes_persist_in_an_unfinished_retirement()
    {
        var career = NationTests.Start(23);
        Assert.True(career.OpenAccount().Done);
        foreach (var subscriber in new[] { Subscriber.Insurer, Subscriber.Banker })
        {
            Assert.True(NationTests.Call(career, career.AccountDestination(subscriber)!).Done);
            Assert.True(career.Pursue(subscriber, "witness").Done);
            Assert.False(career.State.Account.Hunts[subscriber].WitnessSafeguarded);
            var safeguarded = career.Pursue(subscriber, "safeguard");
            Assert.True(safeguarded.Done, safeguarded.Text);
            Assert.Contains(career.Log, line => line.Text == safeguarded.Text);
            Assert.False(career.Pursue(subscriber, "safeguard").Done);
            career = Career.Load(career.Rules, career.Save(), "The good witnesses");
        }
        var outcomes = career.AccountWitnessOutcomes.ToArray();
        Assert.Equal(2, outcomes.Length);
        Assert.NotEqual(outcomes[0], outcomes[1]);
        Assert.Equal(0, career.AccountPages);
        career.Company.Chest += 500;
        Assert.True(career.Retire().Done);
        var retirement = Career.Load(career.Rules, career.Save(), "The incomplete account");
        Assert.Equal(AccountEnding.Unfinished, retirement.State.Account.Ending);
        foreach (var outcome in outcomes) Assert.Contains(outcome, retirement.Epilogue!.Lines);
    }

    [Fact]
    public void A_missed_insurer_face_off_has_two_moveable_leads_and_an_optional_itinerary()
    {
        for (ulong seed = 1; seed < 40; seed++)
        {
            var career = NationTests.Start(seed);
            Assert.True(career.OpenAccount().Done);
            Assert.True(career.Pursue(Subscriber.Insurer, "witness").Done);
            Assert.True(NationTests.Call(career, "portRoyal").Done);
            Assert.True(career.Pursue(Subscriber.Insurer, "receipt").Done);
            Assert.True(career.Pursue(Subscriber.Insurer, "confront").Done);
            var fight = Assert.IsType<FaceOff>(career.Scene);
            while (fight.Won < 2 && fight.Lost < 2) career.Choose("bluff");
            if (fight.Won == 2) continue;

            career = Career.Load(career.Rules, career.Save(), "Lost Pellow once");
            var where = career.AccountDestination(Subscriber.Insurer)!;
            Assert.Contains(career.PlaceName(where), career.AccountLead(Subscriber.Insurer));
            Assert.Contains(career.AccountChoices(Subscriber.Insurer), choice => choice.Key == "whereabouts" && choice.Closed is null);
            var purse = career.Purse;
            var purchase = career.Pursue(Subscriber.Insurer, "whereabouts");
            Assert.True(purchase.Done);
            Assert.Equal(purse - 120, career.Purse);
            Assert.Contains(career.PlaceName(where), purchase.Text);
            Assert.False(career.Pursue(Subscriber.Insurer, "whereabouts").Done);
            var stops = new HashSet<string> { where };
            for (int move = 0; move < 2; move++)
            {
                career.Pass(15);
                var next = career.AccountDestination(Subscriber.Insurer)!;
                Assert.True(stops.Add(next));
                Assert.Contains(career.PlaceName(next), career.AccountLead(Subscriber.Insurer));
            }
            return;
        }
        Assert.Fail("The deterministic seeds produced no missed encounter.");
    }

    [Fact]
    public void Cache_owners_and_seeds_offer_different_net_haul_without_hiding_the_signal()
    {
        var first = NationTests.Start(7);
        var later = Enumerable.Range(8, 12).Select(seed => NationTests.Start((ulong)seed)).First(c =>
            c.CacheLandmarkName(c.RivalCaches[0], c.RivalCaches[0].Hunt.Reference) !=
            first.CacheLandmarkName(first.RivalCaches[0], first.RivalCaches[0].Hunt.Reference));
        foreach (var career in new[] { first, later })
        {
            var low = career.RivalCaches.MinBy(career.CacheStakes)!;
            var high = career.RivalCaches.MaxBy(career.CacheStakes)!;
            Assert.True(career.CacheStakes(high) > career.CacheStakes(low));
            foreach (var cache in new[] { low, high })
            {
                cache.Fragments.Add(1);
                Assert.Contains(career.Rules.Chart.Marks[cache.Hunt.Reference].Name, career.CachePieces(cache)[1].Clue);
                Assert.True(career.OtherCacheSearchSites(cache).Count() > 9);
                var cost = career.CachePieces(cache)[3].Price;
                cache.Fragments.Add(0);
                Assert.Equal(cost - 10, career.CachePieces(cache)[3].Price);
                var projected = career.TreasureValue(cache.Hunt);
                Assert.Equal(cache.Hunt.Reward + career.CacheStakes(cache), projected);
                career.Stand(career.Rules.Chart.Aim(cache.Hunt.Mark), 0);
                var provisions = career.Company.Cargo[Good.Provisions];
                Assert.True(career.InvestigateCacheShore(cache, cache.Hunt.Mark).Done);
                Assert.True(career.Company.Cargo[Good.Provisions] <= provisions - 1);
                var previousChest = career.Company.Chest;
                Assert.True(career.RecoverTreasure(cache.Hunt).Done);
                Assert.Equal(projected, career.Company.Chest - previousChest, 6);
            }
            Assert.True(career.CachePieces(high)[3].Price > career.CachePieces(low)[3].Price);
        }
    }
}
