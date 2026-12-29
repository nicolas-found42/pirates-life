namespace OnTheAccount.Sim;

public sealed partial class Career
{
    public IEnumerable<string> OtherCacheSearchSites(RivalCache cache)
    {
        if (!OwnsCache(cache) || !HasChart(cache.Hunt)) return [];
        var chart = Rules.Chart;
        var reference = chart.Marks[cache.Hunt.Reference].Spot();
        return chart.Marks.Where(point => !point.Value.Offshore() && point.Key != cache.Hunt.Reference && !cache.Hunt.Options.Contains(point.Key))
            .OrderBy(point => (point.Value.Spot() - reference).Length).Select(point => point.Key);
    }

    public bool NearCacheSearchSite(RivalCache cache, string mark) => AtSea && CanSave && !Retired && OwnsCache(cache) &&
        !cache.Hunt.Solved && !cache.Hunt.Matched && HasChart(cache.Hunt) &&
        mark != cache.Hunt.Reference && Rules.Chart.Marks.TryGetValue(mark, out var landmark) && !landmark.Offshore() &&
        (Rules.Chart.Aim(mark) - Player.Position).Length <= 90;

    public Reply InvestigateCacheShore(RivalCache cache, string key)
    {
        if (!NearCacheSearchSite(cache, key)) return Reply.No("Bring the ship within 90 metres of the site.");
        if (cache.Dug.Contains(key) || cache.Rejected.Contains(key)) return Reply.No("You already ruled out this shore.");
        if (Player.Crew < Flagship.MinCrew + 6 || Company.Cargo[Good.Provisions] < 1)
            return Reply.No("Keep six hands and a ton of provisions for the search.");
        Company.Cargo[Good.Provisions] -= 1;
        Gone(Good.Provisions, 1);
        if (key == cache.Hunt.Mark)
        {
            cache.Hunt.Matched = true;
            Note(LogKind.Name, $"The landing party found the first trail marker for {cache.Hunt.Title}.");
            Pass(.5);
            return Reply.Yes("The coastline and first trail marker match. Send the party inland to finish the search.");
        }
        cache.Dug.Add(key);
        Pass(.5);
        Note(LogKind.Name, $"The party dug at {PlaceName(key)} and found nothing for {cache.Hunt.Title}.");
        return Reply.Yes("The party found nothing. This shore is ruled out in the book.");
    }
}
