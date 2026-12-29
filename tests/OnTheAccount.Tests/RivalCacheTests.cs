using System.Text.Json.Nodes;
using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class RivalCacheTests
{
    [Theory]
    [InlineData(7UL)]
    [InlineData(18UL)]
    [InlineData(42UL)]
    public void Historical_captains_have_distinct_land_sites_and_reachable_sources(ulong seed)
    {
        var career = NationTests.Start(seed);
        var chart = career.Rules.Chart;
        var expected = career.Rules.Data.Rivals.Cast.Where(pair => pair.Value.History).Select(pair => pair.Key).Order();
        Assert.Equal(expected, career.RivalCaches.Select(cache => cache.Rival).Order());
        Assert.Equal(career.State.InPort, career.RivalCaches[0].Sources[0]);
        var sites = career.State.Treasures.Select(hunt => hunt.Mark).ToHashSet();

        foreach (var cache in career.RivalCaches)
        {
            Assert.True(sites.Add(cache.Hunt.Mark));
            Assert.False(cache.Hunt.AtSea);
            Assert.False(chart.Marks[cache.Hunt.Mark].Offshore());
            Assert.Equal(4, cache.Sources.Distinct().Count());
            Assert.All(cache.Sources, port => Assert.True(chart.Map.Harbours.ContainsKey(port)));
            Assert.All(career.CachePieces(cache), fragment => Assert.Null(fragment.Clue));
        }

        var another = NationTests.Start(seed);
        Assert.Equal(career.RivalCaches.Select(cache => cache.Hunt.Mark), another.RivalCaches.Select(cache => cache.Hunt.Mark));
    }

    [Fact]
    public void A_future_captains_cache_waits_for_their_arrival_unless_the_chart_is_already_under_way()
    {
        var career = NationTests.Start();
        var cache = career.RivalCaches.Last();
        var owner = career.Rules.Data.Rivals.Cast[cache.Rival];
        Assert.True(owner.Year > career.Date.Year);
        career.State.InPort = cache.Sources[0];
        Assert.False(career.CacheKnown(cache));
        Assert.False(career.ReadCacheFragment(cache, 0).Done);
        cache.Fragments.Add(1);
        var restored = Career.Load(career.Rules, career.Save(), "Chart in progress");
        var inProgress = restored.RivalCaches.Last();
        Assert.True(restored.CacheKnown(inProgress));
        Assert.True(restored.ReadCacheFragment(inProgress, 0).Done);
    }

    [Fact]
    public void One_fragment_is_enough_to_find_a_cache_and_only_one_recovery_is_paid()
    {
        var career = NationTests.Start();
        var cache = career.RivalCaches[0];
        var hunt = cache.Hunt;
        var rival = career.State.Rivals.Single(r => r.Id == cache.Rival);
        var funds = career.Purse;
        Assert.False(career.LegendsAvailable);
        var price = career.CachePieces(cache)[0].Price;
        Assert.False(career.HasChart(hunt));
        Assert.False(career.MatchTreasure(hunt, hunt.Mark).Done);
        Assert.False(career.ReadCacheFragment(cache, 1).Done);

        Assert.True(career.ReadCacheFragment(cache, 0).Done);
        Assert.Equal(funds - price, career.Purse);
        Assert.False(career.ReadCacheFragment(cache, 0).Done);
        Assert.Equal(funds - price, career.Purse);
        Assert.True(career.HasChart(hunt));
        Assert.Single(career.CachePieces(cache), piece => piece.Clue is not null);

        var other = hunt.Options.First(mark => mark != hunt.Mark);
        Assert.False(career.MatchTreasure(hunt, other).Done);
        Assert.Contains(other, cache.Rejected);
        var day = career.Day;
        Assert.False(career.MatchTreasure(hunt, other).Done);
        Assert.Equal(day, career.Day);
        Assert.True(career.MatchTreasure(hunt, hunt.Mark).Done);
        Assert.Contains(hunt, career.TreasureCourses);
        Assert.True(career.LeavePort().Done);
        career.Player.MoveTo(career.Rules.Chart.Aim(hunt.Mark), 0, 0);
        Assert.True(career.AtTreasure(hunt));

        for (var leg = 0; leg < Career.ExpeditionLegs; leg++)
        {
            foreach (var route in career.ExpeditionRoutes(hunt))
            {
                Assert.True(career.FollowExpedition(hunt, route.Index).Done);
                if (hunt.Expedition.Leg > leg) break;
            }
            Assert.Equal(leg + 1, hunt.Expedition.Leg);
        }
        Assert.True(hunt.Solved);
        Assert.Equal(hunt.Reward + career.CacheStakes(cache), career.Company.Chest);
        Assert.InRange(rival.ToPlayer.Grudge, 30, 100);
        Assert.DoesNotContain(hunt, career.TreasureCourses);

        var restored = Career.Load(career.Rules, career.Save(), "Recovered rival cache");
        var recovered = Assert.Single(restored.RivalCaches, h => h.Rival == cache.Rival);
        Assert.Equal(new[] { 0 }, recovered.Fragments);
        Assert.Contains(other, recovered.Rejected);
        Assert.True(recovered.Hunt.Solved);
        Assert.True(restored.LegendsAvailable);
        Assert.Equal(4, restored.State.Treasures.Count(h => h.Legend >= 0 && restored.HasChart(h)));
        var legend = restored.State.Treasures.First(h => h.Legend >= 0);
        Assert.True(restored.MatchTreasure(legend, legend.Mark).Done);
        Assert.True(Career.Load(restored.Rules, restored.Save(), "First legend").State.Treasures[legend.Id].Matched);
        Assert.False(restored.RecoverTreasure(recovered.Hunt).Done);
        Assert.Equal(hunt.Reward + career.CacheStakes(cache), restored.Company.Chest);
        Assert.Equal(career.Company.Chest, restored.TreasureValue(recovered.Hunt));
    }

    [Fact]
    public void Four_vendors_or_a_rival_can_complete_the_chart_and_plot_the_same_bearing()
    {
        var career = NationTests.Start();
        var cache = career.RivalCaches[0];
        var rival = career.State.Rivals.Single(r => r.Id == cache.Rival);
        Assert.False(career.ObtainCacheFromRival(cache).Done);

        for (var index = 0; index < 3; index++)
        {
            career.State.InPort = cache.Sources[index];
            Assert.True(career.ReadCacheFragment(cache, index).Done);
        }
        rival.Encounters.Dealt = true;
        Assert.True(career.ObtainCacheFromRival(cache).Done);
        Assert.False(career.ObtainCacheFromRival(cache).Done);
        var clues = career.CachePieces(cache);
        Assert.All(clues, piece => Assert.NotNull(piece.Clue));
        Assert.Contains($"{cache.Hunt.Bearing:000}°", clues[3].Clue!);

        var fourthVendor = NationTests.Start();
        var offered = fourthVendor.RivalCaches[0];
        fourthVendor.State.InPort = offered.Sources[3];
        Assert.True(fourthVendor.ReadCacheFragment(offered, 3).Done);
        Assert.Equal(clues[3].Clue, fourthVendor.CachePieces(offered)[3].Clue);
    }

    [Fact]
    public void A_save_without_cache_data_receives_the_same_new_charts()
    {
        var career = NationTests.Start();
        var document = JsonNode.Parse(career.Save())!.AsObject();
        document["career"]!.AsObject().Remove("rivalCaches");
        var restored = Career.Load(career.Rules, document.ToJsonString(), "Before rival caches");
        Assert.Equal(career.RivalCaches.Select(cache => cache.Hunt.Mark), restored.RivalCaches.Select(cache => cache.Hunt.Mark));
        Assert.Equal(career.RivalCaches.SelectMany(cache => cache.Sources), restored.RivalCaches.SelectMany(cache => cache.Sources));
        Assert.All(restored.RivalCaches, cache => Assert.Empty(cache.Fragments));
    }
}
