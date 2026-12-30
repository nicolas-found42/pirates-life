using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class RivalCachesSheet(CareerStage stage) : CareerSheet(stage)
{
    protected override string Title => "Rival caches";
    protected override string Subtitle => "Scattered charts and buried fortunes";
    protected override string Picture => "scenes/tavern.jpg";
    protected override (float Left, float Right) Place => (.36f, .975f);

    protected override void Fill()
    {
        Write("Buy pieces from chart sellers or take one from the cache’s owner after a reckoning. A single piece may be enough to recognize the coast.");
        foreach (var cache in Career.RivalCaches.Where(Career.CacheKnown))
        {
            var progress = cache.Hunt.Solved ? "Recovered" : cache.Hunt.Matched ? "Anchorage found"
                : $"{cache.Fragments.Count} of 4 fragments";
            Choice($"{cache.Hunt.Title} · {progress}", () => Pile.Open(new RivalCacheSheet(Stage, cache)));
        }
        Choice("Back", Back);
    }
}

public partial class RivalCacheSheet(CareerStage stage, RivalCache cache) : CareerSheet(stage)
{
    private TreasureSketch? sketch;
    private TreasureHunt Hunt => cache.Hunt;
    protected override string Title => Hunt.Title;
    protected override string Subtitle => $"{cache.Fragments.Count} of 4 fragments · Shore expedition";
    protected override string Picture => "scenes/chart_paper.jpg";
    protected override (float Left, float Right) Place => (.435f, .975f);
    protected override bool Widens => false;

    protected override void Decorate()
    {
        sketch = new TreasureSketch(Career, Hunt, cache)
            { AnchorLeft = .019f, AnchorTop = .095f, AnchorRight = .427f, AnchorBottom = .905f };
        AddChild(sketch);
    }

    protected override void Fill()
    {
        sketch!.RefreshFragments();
        Write($"The owner’s signed reserve adds {Career.CacheStakes(cache):N0} pesos to the expected haul. Buying another fragment can lower later sellers’ prices.", 16, Ui.Faded);
        if (Hunt.Solved)
        {
            Write($"Recovered at {Career.PlaceName(Hunt.Mark)}. The crew put {Career.TreasureValue(Hunt):N0} pesos in the chest.", 20, Ui.Green);
            Choice("Back to the journal", Back);
            return;
        }

        if (Hunt.Matched)
        {
            Write($"You found the anchorage at {Career.PlaceName(Hunt.Mark)}.", 20, Ui.Green);
            if (Career.AtTreasure(Hunt))
                Choice("Land a shore party", () => Pile.Open(FieldChartSheet.Activity(Stage, Hunt)));
            else
                Choice($"Plot a course · {ChartSheet.TravelTime(Career, Hunt.Mark)}",
                    () => Pile.Open(new ChartSheet(Stage, destination: Hunt.Mark)));
        }
        else if (cache.Fragments.Count > 0)
        {
            Write("Use the pieces you have to narrow the search. You can plot any candidate and check a likely match before the chart is complete.");
            foreach (var (mark, index) in Hunt.Options.Select((mark, index) => (mark, index)))
                Choice($"{(char)('A' + index)}  ·  {Career.PlaceName(mark)}",
                    () => Pile.Open(new CacheLandmarkSheet(Stage, cache, mark)),
                    cache.Rejected.Contains(mark) || cache.Dug.Contains(mark) ? "Already ruled out." : null);
            Choice("Choose another charted landing", () => Pile.Open(new CacheCoastSheet(Stage, cache)));

        }
        else
        {
            Write("Find a fragment to begin comparing possible anchorages.", 20);
        }

        Rule();
        Write("Chart fragments", 21);
        foreach (var piece in Career.CachePieces(cache))
        {
            var label = $"{piece.Index + 1}. {piece.Title}";
            if (piece.Clue is { } clue)
            {
                Write($"{label}\n{clue}");
                continue;
            }

            var blocked = Career.CannotReadCacheFragment(cache, piece.Index);
            var atHideout = piece.Index == 3 && Career.VisitingHideout && Career.HideoutLevel(HideoutBuilding.Tavern) > 0;
            var sourceLine = atHideout
                ? $"Seller at {Career.PlaceName(piece.Source)} · available here at your hideout tavern"
                : $"Seller at {Career.PlaceName(piece.Source)}";
            var paid = piece.Price > 0;
            Choice($"{label} · {piece.Price:N0} pesos\n{sourceLine}",
                () => KeepFragment(Career.ReadCacheFragment(cache, piece.Index), paid), blocked);
        }
        if (!cache.Fragments.Contains(3) && !Hunt.Solved)
        {
            Write("For the bearing, you can also bring the rival to terms or ask at a staffed hideout tavern.", 16, Ui.Faded);
            Choice("Ask the rival for the bearing", () => KeepFragment(Career.ObtainCacheFromRival(cache), paid: false),
                Career.CannotObtainCacheFromRival(cache));
        }
        Choice("Back to the journal", Back);
    }

    private void KeepFragment(Reply reply, bool paid)
    {
        if (reply.Done) Stage.SaveNow();
        Say(reply, paid ? "coins" : "page", paid ? "tavern_decline" : "ui_refuse");
    }
}

public partial class CacheLandmarkSheet(CareerStage stage, RivalCache cache, string mark) : CareerSheet(stage)
{
    protected override string Title => Career.PlaceName(mark);
    protected override string Subtitle => cache.Hunt.Title;
    protected override (float Left, float Right) Place => (.31f, .69f);

    protected override void Fill()
    {
        foreach (var piece in Career.CachePieces(cache))
            if (piece.Clue is { } clue) Write(clue);
        Rule();
        var chart = Career.Rules.Chart;
        var point = chart.Marks[mark];
        if (cache.Fragments.Contains(0) || cache.Fragments.Contains(2))
            Write($"Nearest {Career.Nearest(point.Spot())} · Charted as {point.Kind.ToLowerInvariant()}", 17, Ui.Faded);
        if (cache.Fragments.Contains(1) || cache.Fragments.Contains(3))
        {
            var reference = cache.Hunt.Reference;
            var offset = point.Spot() - chart.Marks[reference].Spot();
            var bearingText = cache.Fragments.Contains(3)
                ? $"{CareerStage.Compass(offset.Bearing)} ({Angles.Wrap360(offset.Bearing):000}°)"
                : CareerStage.Compass(offset.Bearing);
            Write($"{offset.Length:N0} metres {bearingText} of {Career.CacheLandmarkName(cache, reference)}", 18, Ui.Faded);
        }
        Choice($"Plot a course · {ChartSheet.TravelTime(Career, mark)}",
            () => Pile.Open(new ChartSheet(Stage, destination: mark)));
        if (Career.NearCacheSearchSite(cache, mark))
            Choice("Search this shore · half a day and 1 ton of provisions", () =>
            {
                var result = Career.InvestigateCacheShore(cache, mark);
                if (result.Done)
                {
                    Stage.SaveNow();
                    if (cache.Hunt.Matched) { Back(); return; }
                }
                Say(result, "page");
            }, cache.Dug.Contains(mark) ? "Already searched." : null);
        if (cache.Hunt.Options.Contains(mark)) Choice("Match this landmark", () =>
        {
            var reply = Career.MatchTreasure(cache.Hunt, mark);
            if (reply.Done || cache.Rejected.Contains(mark)) Stage.SaveNow();
            if (reply.Done) Back();
            else Say(reply, "page");
        }, cache.Rejected.Contains(mark) ? "Already ruled out." : null);
        Choice("Back to the chart", Back);
    }
}

public partial class CacheCoastSheet(CareerStage stage, RivalCache cache) : CareerSheet(stage)
{
    protected override string Title => "Charted shore landings";
    protected override string Subtitle => cache.Hunt.Title;
    protected override string Picture => "scenes/chart_paper.jpg";

    protected override void Fill()
    {
        Write($"All charted landings, nearest to {Career.CacheLandmarkName(cache, cache.Hunt.Reference)} first.", 18);
        foreach (var mark in Career.OtherCacheSearchSites(cache))
        {
            var chart = Career.Rules.Chart;
            var offset = chart.Marks[mark].Spot() - chart.Marks[cache.Hunt.Reference].Spot();
            Choice($"{Career.PlaceName(mark)}\n{offset.Length:N0} metres on bearing {Angles.Wrap360(offset.Bearing):000}°",
                () => Pile.Open(new CacheLandmarkSheet(Stage, cache, mark)),
                cache.Dug.Contains(mark) ? "Search recorded." : null);
        }
        Choice("Back", Back);
    }
}
