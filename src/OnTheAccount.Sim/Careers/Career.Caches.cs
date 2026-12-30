namespace OnTheAccount.Sim;

/// <summary>A rival's buried stake, with four independent sources for its clues.</summary>
public sealed record RivalCache(string Rival, TreasureHunt Hunt, string[] Sources)
{
    public List<int> Fragments { get; init; } = [];
    public HashSet<string> Rejected { get; init; } = [];
    public HashSet<string> Dug { get; init; } = [];
    public int? Payout { get; set; }
}

public sealed record CacheFragment(int Index, string Title, string? Clue, string Source, int Price);

public sealed partial class CareerState
{
    public List<RivalCache> RivalCaches { get; init; } = [];
}

public sealed partial class Career
{
    private const int FirstCacheId = -100;
    private const int FragmentCount = 4;
    private static readonly string[] FragmentNames = ["The coastline", "The distance", "The landmark", "The bearing"];
    public IReadOnlyList<RivalCache> RivalCaches => State.RivalCaches;

    private IEnumerable<KeyValuePair<string, RivalProfile>> CacheOwners() => Rules.Data.Rivals.Cast
        .Where(pair => pair.Value.History).OrderBy(pair => pair.Value.Year).ThenBy(pair => pair.Key, StringComparer.Ordinal);

    private void DrawRivalCaches(string? departure = null)
    {
        var chart = Rules.Chart;
        var random = new SimRandom(State.Treasures[0].Seed ^ 0x3299a7ca4636d3aeUL);
        var used = State.Treasures.Select(h => h.Mark).Concat(State.RivalCaches.Select(c => c.Hunt.Mark)).ToHashSet();
        var unused = chart.Marks.Where(pair => !pair.Value.Offshore() && !used.Contains(pair.Key)).Select(pair => pair.Key).ToList();
        var start = departure ?? Rules.Data.Start.Port;
        var ports = chart.Map.Harbours.Keys.Where(IsActivePort).ToArray();
        if (ports.Length < FragmentCount) return;

        var existing = State.RivalCaches.Select(c => c.Rival).ToHashSet();
        var usedIds = State.RivalCaches.Select(c => c.Hunt.Id).ToHashSet();
        var nextId = FirstCacheId;
        foreach (var (key, owner) in CacheOwners())
        {
            if (existing.Contains(key)) continue;
            if (unused.Count == 0) return;
            while (usedIds.Contains(nextId)) nextId--;
            var index = State.RivalCaches.Count;
            var home = index == 0 ? start : IsActivePort(owner.Home) ? owner.Home : NearestHarbour(chart.Aim(owner.Home));
            var grounds = unused.OrderBy(mark => (chart.Aim(mark) - chart.Places[home]).Length).Take(5).ToArray();
            var target = grounds[(int)(random.NextULong() % (ulong)grounds.Length)];
            unused.Remove(target);
            var (reference, choices) = SketchPoints(target, ashoreOnly: true);
            var sources = ports.Where(p => p != home).OrderBy(p => (chart.Places[p] - chart.Places[home]).Length)
                .Take(8).OrderBy(_ => random.NextULong()).Take(FragmentCount - 1).Prepend(home).ToArray();
            var hunt = new TreasureHunt
            {
                Id = nextId, Seed = random.NextULong(), Mark = target, Reference = reference,
                Options = choices.OrderBy(_ => random.NextULong()).ToArray(), CacheTitle = CacheTitle(owner),
            };
            usedIds.Add(nextId);
            nextId--;
            SetBearings(hunt);
            State.RivalCaches.Add(new RivalCache(key, hunt, sources));
        }
    }

    private static string CacheTitle(RivalProfile owner) => $"{owner.Name}’s cache";

    private RivalCache? CacheFor(TreasureHunt hunt) =>
        hunt.Id > FirstCacheId ? null : State.RivalCaches.FirstOrDefault(c => ReferenceEquals(c.Hunt, hunt));

    private bool OwnsCache(RivalCache cache) => ReferenceEquals(CacheFor(cache.Hunt), cache);

    public IReadOnlyList<CacheFragment> CachePieces(RivalCache cache)
    {
        if (!OwnsCache(cache)) return [];
        var chart = Rules.Chart;
        var target = chart.Marks[cache.Hunt.Mark];
        var span = (chart.Marks[cache.Hunt.Reference].Spot() - target.Spot()).Length;
        var distance = Math.Floor(span / 100) * 100;
        var clues = new[]
        {
            $"The shore is nearest {Nearest(target.Spot())}.",
            $"The shore is about {distance:N0}–{distance + 100:N0} metres from {CacheLandmarkName(cache, cache.Hunt.Reference)}.",
            $"Look for a landmark charted as {target.Kind.ToLowerInvariant()}.",
            $"From {CacheLandmarkName(cache, cache.Hunt.Reference)}, the line runs {cache.Hunt.ShownBearing:000}°.",
        };
        return Enumerable.Range(0, FragmentCount).Select(i => new CacheFragment(i, FragmentNames[i],
            cache.Fragments.Contains(i) ? clues[i] : null, cache.Sources[i], FragmentPrice(cache, i))).ToArray();
    }

    private int FragmentPrice(RivalCache cache, int index) =>
        Math.Max(50, 75 + 35 * index + CacheStakes(cache) / 30 - 10 * cache.Fragments.Count);

    public int CacheStakes(RivalCache cache) => (int)Math.Clamp(Math.Round(Rules.Data.Rivals.Cast[cache.Rival].Fortune / 200) * 100, 0, 900);

    public string CacheLandmarkName(RivalCache cache, string mark)
    {
        string[] names = ["Lantern bluff", "Nightjar rock", "Crown ledge", "Spar ridge", "Rope point", "Copperhead bank"];
        return mark != cache.Hunt.Reference
            ? PlaceName(mark)
            : $"{names[(int)(cache.Hunt.Seed % (ulong)names.Length)]} ({PlaceName(mark)} on the harbour chart)";
    }

    public bool CacheKnown(RivalCache cache) => OwnsCache(cache) &&
        (cache.Fragments.Count > 0 || Date.Year >= RivalArrivalYear(Rules.Data.Rivals.Cast[cache.Rival]));

    public string? CannotReadCacheFragment(RivalCache cache, int index)
    {
        if (!OwnsCache(cache) || index is < 0 or >= FragmentCount) return "There is no such piece.";
        if (!CacheKnown(cache)) return "Nobody has heard of that captain yet.";
        if (Retired || !CanSave) return "Finish the present business first.";
        if (cache.Hunt.Solved) return "The cache has already been recovered.";
        if (cache.Fragments.Contains(index)) return "That piece is already in your book.";
        if (State.InPort != cache.Sources[index] &&
            !(VisitingSettlement is { Kind: SettlementKind.European or SettlementKind.Haven } nearby &&
                cache.Sources[index] == NearestHarbourTo(nearby.Mark)) &&
            !(index == FragmentCount - 1 && VisitingHideout && HideoutLevel(HideoutBuilding.Tavern) > 0))
            return $"Ask in the tavern at {PlaceName(cache.Sources[index])}.";
        return Purse < FragmentPrice(cache, index) ? $"The informant asks for {FragmentPrice(cache, index)} pesos." : null;
    }

    public Reply ReadCacheFragment(RivalCache cache, int index)
    {
        if (CannotReadCacheFragment(cache, index) is { } why) return Reply.No(why);
        Spend(FragmentPrice(cache, index));
        cache.Fragments.Add(index);
        var text = $"{FragmentNames[index]} is now in your book for {cache.Hunt.Title}.";
        Note(LogKind.Name, text);
        return Reply.Yes(text);
    }

    public string? CannotObtainCacheFromRival(RivalCache cache)
    {
        if (!CacheKnown(cache) || cache.Hunt.Solved) return "There is no missing piece to ask for.";
        if (cache.Fragments.Contains(FragmentCount - 1)) return "You already have the bearing.";
        if (Retired || !CanSave) return "Finish the present business first.";
        var rival = State.Rivals.Find(r => r.Id == cache.Rival);
        return rival is not null && (rival.Encounters.Captive || rival.Encounters.Dealt ||
            rival.Status == RivalStatus.Recruited || (rival.Encounters.Allied && NoParley(rival) is null))
            ? null : "Ask after bringing this captain to terms.";
    }

    public Reply ObtainCacheFromRival(RivalCache cache)
    {
        if (CannotObtainCacheFromRival(cache) is { } why) return Reply.No(why);
        // The rival can replace the bearing piece from memory. Other clues come from tavern copies.
        cache.Fragments.Add(FragmentCount - 1);
        var text = $"From the captain’s account you enter the bearing for {cache.Hunt.Title}.";
        Note(LogKind.Name, text);
        return Reply.Yes(text);
    }

    private void CacheDiscovered(RivalCache cache)
    {
        if (State.Rivals.Find(r => r.Id == cache.Rival && r.Status == RivalStatus.Active && !r.Encounters.Allied) is not { } rival) return;
        rival.ToPlayer.Grudge = Math.Min(100, rival.ToPlayer.Grudge + 30);
        ReportRival(rival, $"{Profile(rival).Name} heard whose party dug up the cache and swore to find you.");
    }

    private void UpgradeRivalCaches()
    {
        var owners = CacheOwners().ToArray();
        var existing = State.RivalCaches.Select(c => c.Rival).ToHashSet();
        if (owners.Any(o => !existing.Contains(o.Key)))
            DrawRivalCaches();
    }

    private void ValidateRivalCaches()
    {
        var marks = Rules.Chart.Marks;
        var known = State.Treasures.Select(hunt => hunt.Mark).ToHashSet();
        var owners = CacheOwners().ToDictionary(o => o.Key, o => o.Value);
        var portCount = Rules.Chart.Map.Harbours.Keys.Count(Rules.Data.Towns.ContainsKey);
        var siteCount = marks.Count(pair => !pair.Value.Offshore() && !known.Contains(pair.Key));
        var expected = portCount < FragmentCount ? 0 : Math.Min(siteCount, owners.Count);
        if (State.RivalCaches.Count != expected) throw new InvalidDataException("The cache registry is incomplete.");

        var seenOwners = new HashSet<string>();
        var seenIds = new HashSet<int>();
        for (var i = 0; i < expected; i++)
        {
            var cache = State.RivalCaches[i];
            var hunt = cache.Hunt;
            if (!owners.TryGetValue(cache.Rival, out var owner) || !seenOwners.Add(cache.Rival) ||
                hunt.Id > FirstCacheId || hunt.Id <= FirstCacheId - expected || !seenIds.Add(hunt.Id) ||
                hunt.CacheTitle != CacheTitle(owner) ||
                !known.Add(hunt.Mark) || !marks.TryGetValue(hunt.Mark, out var site) || site.Offshore() ||
                !marks.ContainsKey(hunt.Reference) || hunt.Options.Length != 3 || hunt.Options.Distinct().Count() != 3 ||
                !hunt.Options.Contains(hunt.Mark) || hunt.Options.Any(k => k == hunt.Reference || !marks.TryGetValue(k, out var point) || point.Offshore()) ||
                cache.Sources.Length != FragmentCount || cache.Sources.Distinct().Count() != FragmentCount ||
                cache.Sources.Any(p => !Rules.Data.Towns.ContainsKey(p) || !Rules.Chart.Map.Harbours.ContainsKey(p)) ||
                hunt.Bought || hunt.Corrected || hunt.SalvagedPesos is not null || (hunt.Solved && !hunt.Matched) ||
                hunt.SolvedDay is { } solvedDay && (!hunt.Solved || !double.IsFinite(solvedDay) || solvedDay < 0 || solvedDay > Day) ||
                cache.Fragments.Distinct().Count() != cache.Fragments.Count || cache.Fragments.Any(p => p is < 0 or >= FragmentCount) ||
                (!cache.Fragments.Any() && (hunt.Matched || cache.Rejected.Count != 0)) ||
                cache.Dug.Any(k => k == hunt.Mark || k == hunt.Reference || !marks.TryGetValue(k, out var dug) || dug.Offshore()) ||
                cache.Payout is { } payout && (!hunt.Solved || payout is < 1 or > 10_000) ||
                cache.Rejected.Any(k => k == hunt.Mark || !hunt.Options.Contains(k)))
                throw new InvalidDataException("A rival's cache has invalid chart fragments or a missing shore.");

            SetBearings(hunt);
            ValidateExpedition(hunt);
            ValidateSalvage(hunt);
        }
    }
}
