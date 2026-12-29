using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class ExpeditionSearchTests
{
    [Fact]
    public void Two_city_fragments_support_early_discovery_and_a_saved_dead_end()
    {
        var career = NationTests.Start(19);
        var city = career.LostCities.First();
        var informants = career.Settlements.Where(s => s.Kind == SettlementKind.Village).Take(2).ToArray();
        foreach (var village in informants)
        {
            career.Stand(career.Rules.Chart.Aim(village.Mark), 0);
            Assert.True(career.VisitSettlement(village).Done);
            Assert.True(career.AskSettlementForLostCity(village).Done);
            Assert.True(career.LeaveSettlement().Done);
        }
        Assert.False(city.Complete);
        var options = career.CitySearchSites(city).ToArray();
        Assert.Contains(city.Mark, options);
        var wrong = options.First(key => key != city.Mark);
        career.Stand(career.Rules.Chart.Aim(wrong), 0);
        var supplies = career.Company.Cargo[Good.Provisions];
        Assert.True(career.SearchCityApproach(city, wrong, followRidge: false).Done);
        Assert.True(career.Company.Cargo[Good.Provisions] <= supplies - 1);
        var reloaded = Career.Load(career.Rules, career.Save(), "Searched approach");
        var restored = reloaded.LostCities.First();
        Assert.Contains(wrong, restored.SearchedApproaches);
        Assert.False(reloaded.SearchCityApproach(restored, wrong, followRidge: false).Done);
        reloaded.Stand(reloaded.Rules.Chart.Aim(restored.Mark), 0);
        var chest = reloaded.Company.Chest;
        Assert.True(reloaded.SearchCityApproach(restored, restored.Mark, followRidge: true).Done);
        Assert.Equal(chest + restored.Reward, reloaded.Company.Chest);
        Assert.False(restored.Complete);
        Assert.True(restored.Discovered);
        Assert.False(reloaded.SearchCityApproach(restored, restored.Mark, followRidge: true).Done);
        Assert.Contains(reloaded.Ceremonies.Single().Lines, line => line.Contains("followed the ridge", StringComparison.Ordinal));
        Assert.True(Career.Load(career.Rules, reloaded.Save(), "Early discovery").LostCities.First().Discovered);
    }

    [Fact]
    public void Cache_search_records_a_dig_outside_the_printed_candidates()
    {
        var career = NationTests.Start();
        var cache = career.RivalCaches.First();
        cache.Fragments.Add(0);
        var mark = career.OtherCacheSearchSites(cache).First();
        Assert.DoesNotContain(mark, cache.Hunt.Options);
        career.Stand(career.Rules.Chart.Aim(mark), 0);
        var supplies = career.Company.Cargo[Good.Provisions];
        Assert.True(career.InvestigateCacheShore(cache, mark).Done);
        Assert.True(career.Company.Cargo[Good.Provisions] <= supplies - 1);
        var restored = Career.Load(career.Rules, career.Save(), "Cache shore dig");
        var current = restored.RivalCaches.First();
        Assert.Contains(mark, current.Dug);
        Assert.Equal(new[] { 0 }, current.Fragments);
        Assert.False(restored.InvestigateCacheShore(current, mark).Done);
        Assert.False(current.Hunt.Solved);
    }
}
