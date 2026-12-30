using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class TreasureSheet(CareerStage stage) : CareerSheet(stage)
{
    protected override string Title => "Treasure and legends";
    protected override string Subtitle => $"{Career.State.Treasures.Count(h => h.Solved) + Career.RivalCaches.Count(c => c.Hunt.Solved)} sites searched   ·   {Career.LostCities.Count(c => c.Discovered)} of {Career.LostCities.Count} lost cities   ·   {Career.State.LegendsSolved.Count} of four mysteries answered";
    protected override string Picture => "scenes/tavern.jpg";
    protected override (float Left, float Right) Place => (.40f, .975f);

    protected override void Fill()
    {
        var activeCharts = Career.State.Treasures.Where(h => !h.Solved && Career.HasChart(h)).ToArray();
        if (activeCharts.Length == 0)
            Write("Active treasure: none yet. Buy a pilot’s copy in port to start a treasure chart.", 18, Ui.Faded);
        else
        {
            var matched = activeCharts.Where(h => h.Matched).ToArray();
            var summary = matched.Length > 0
                ? string.Join(", ", matched.Select(h => $"{h.Title} ({Career.PlaceName(h.Mark)})"))
                : $"{activeCharts.Length} torn {(activeCharts.Length == 1 ? "chart" : "charts")} waiting to be matched to the coast";
            Write($"Active treasure: {summary}.", 18, Ui.Green);
        }
        Write("Match each torn chart to the coast. Follow the course to its anchorage, then send a party ashore or lower the diving boat.", 18);
        Rule();
        foreach (var hunt in Career.State.Treasures.Where(h => h.Legend < 0))
        {
            var line = hunt.Solved ? $"Recovered {hunt.Reward:N0} pesos" :
                hunt.Matched ? Career.PlaceName(hunt.Mark) : Career.HasChart(hunt) ? "Read the torn chart" : $"Buy a pilot’s copy · {hunt.Price} pesos";
            Choice($"{hunt.Title}   ·   {(hunt.AtSea ? "Wreck" : "Ashore")}\n{line}", () => Pile.Open(new FieldChartSheet(Stage, hunt)));
        }
        Rule();
        var locked = !Career.LegendsAvailable;
        Write("Sea legends", 22);
        if (locked) Write("Recover your first treasure to hear the four stories.", 17, Ui.Faded);
        foreach (var first in Career.State.Treasures.Where(h => h.Legend >= 0 && h.Chapter == 0))
        {
            var found = Career.State.Treasures.Count(h => h.Legend == first.Legend && h.Solved);
            var progress = Career.State.LegendsSolved.Contains(first.Legend) ? "Answered" :
                found == 5 ? "Weigh the evidence" : $"{found} of 5 clues";
            Choice($"{first.Title}   ·   {progress}", () => Pile.Open(new LegendSheet(Stage, first.Legend)),
                locked ? "Recover a treasure first." : null);
        }
        Rule();
        var discoveredCities = Career.LostCities.Count(c => c.Discovered);
        Write($"Lost cities   ·   {discoveredCities} of {Career.LostCities.Count} discovered", 22);
        Write("Ask indigenous village chiefs, Jesuit mission abbots, or independent native leaders for map pieces.", 17, Ui.Faded);
        foreach (var city in Career.LostCities)
        {
            var progress = city.Discovered ? $"Discovered · {city.Reward:N0} pesos"
                : city.Complete ? $"Map complete · {Career.PlaceName(city.Mark)}"
                : $"{city.Pieces.Count} of {OnTheAccount.Sim.Career.LostCityPieceCount} map pieces";
            Choice($"{city.Name}   ·   {progress}\n{city.Subtitle}", () => Pile.Open(new LostCitySheet(Stage, city)));
        }
        Rule();
        var recovered = Career.RivalCaches.Count(cache => cache.Hunt.Solved);
        Choice($"Rival caches   ·   {recovered} recovered", () => Pile.Open(new RivalCachesSheet(Stage)));
        Choice("Back", Back);
    }
}

public partial class FieldChartSheet(CareerStage stage, TreasureHunt hunt) : CareerSheet(stage)
{
    private TreasureSketch? sketch;
    protected override string Title => hunt.Title;
    protected override string Subtitle => $"{(hunt.AtSea ? "Wreck" : "Shore expedition")}   ·   {Career.TreasureValue(hunt):N0} pesos for the chest";
    protected override (float Left, float Right) Place => (.435f, .975f);
    protected override bool Widens => false;
    protected override string Picture => "scenes/chart_paper.jpg";

    protected override void Decorate()
    {
        sketch = new TreasureSketch(Career, hunt) { AnchorLeft = .019f, AnchorTop = .095f, AnchorRight = .427f, AnchorBottom = .905f };
        AddChild(sketch);
    }

    protected override void Fill()
    {
        Foot.Say("", "");
        sketch!.Visible = Career.HasChart(hunt);
        if (!sketch.Visible)
        {
            Write("A pilot unrolls the corner of a chart. The rest stays under his elbow until you pay.");
            Write(Standing(), 17, Ui.Faded);
            Choice($"Buy the chart · {hunt.Price} pesos", () => Act(Career.BuyChart(hunt)),
                Career.Here is null ? "Find a pilot in port." : Career.Purse < hunt.Price ? "Too little money." : null);
            Choice("Leave it", Back);
            return;
        }

        sketch.QueueRedraw();
        if (hunt.Legend >= 0)
            Write(SeaLegends.All[hunt.Legend].Chapters[hunt.Chapter].Lead, 18);
        if (hunt.Solved)
        {
            Write($"Recovered at {Career.PlaceName(hunt.Mark)}. The crew put {Career.TreasureValue(hunt):N0} pesos in the chest.", 20, Ui.Green);
            if (hunt.Legend >= 0) Write(SeaLegends.All[hunt.Legend].Chapters[hunt.Chapter].Find);
        }
        else if (hunt.Matched)
        {
            Write($"From {Career.PlaceName(hunt.Reference)}, the bearing leads to {Career.PlaceName(hunt.Mark)} near {Career.Nearest(Career.Rules.Chart.Aim(hunt.Mark))}.", 21);
            if (Career.AtTreasure(hunt))
                Choice(hunt.AtSea ? "Launch the diving boat" : "Land a shore party", () => Pile.Open(Activity(Stage, hunt)));
            else
            {
                Write("Make sail and follow your course until the landmark is abeam. Use the port command there.", 18, Ui.Faded);
                Choice($"Plot a course · {ChartSheet.TravelTime(Career, hunt.Mark)}", () =>
                    Pile.Open(new ChartSheet(Stage, destination: hunt.Mark)));
            }
        }
        else
        {
            Write($"From {Career.PlaceName(hunt.Reference)}, steer {hunt.ShownBearing:000}°.", 22);
            Write("North is at the top. Compare the ink line with the three marks on the torn sheet.", 17, Ui.Faded);
            if (hunt.Misprint && !hunt.Corrected)
            {
                Write("The ink has run across an old fold. This line may be false.", 18, Ui.Red);
                Choice("Check the bearing with a pilot", () => Act(Career.CheckBearing(hunt)), Career.Here is null ? "Ask in port." : null);
            }
            else if (hunt.Corrected) Write("The pilot crossed out the false bearing.", 17, Ui.Green);
            Rule();
            foreach (var key in hunt.Options)
            {
                var chart = Career.Rules.Chart;
                var bearing = (chart.Marks[key].Spot() - chart.Marks[hunt.Reference].Spot()).Bearing;
                var letter = (char)('A' + Array.IndexOf(hunt.Options, key));
                var heading = Figures ? $"{CareerStage.Compass(bearing)} · {bearing:000}°" : CareerStage.Compass(bearing);
                Choice($"{letter}  ·  {Career.PlaceName(key)}\n{heading} from the reference",
                    () => Act(Career.MatchTreasure(hunt, key)));
            }
            Foot.Say("[detail]  toggle exact bearings", "[detail]  toggle exact bearings");
        }
        Choice("Back to the journal", Back);
    }

    internal static Sheet Activity(CareerStage stage, TreasureHunt hunt) =>
        hunt.AtSea ? new SalvageSheet(stage, hunt) : new ExpeditionSheet(stage, hunt);

    private void Act(Reply reply)
    {
        Say(reply, "page");
        if (reply.Done) RefreshPage();
    }
}

public partial class LegendSheet(CareerStage stage, int legend) : CareerSheet(stage)
{
    private SeaLegend Story => SeaLegends.All[legend];
    protected override string Title => Story.Title;
    protected override string Subtitle => "Sea legends   ·   The captain’s journal";
    protected override string Picture => "scenes/governor.jpg";
    protected override (float Left, float Right) Place => (.31f, .975f);

    protected override void Fill()
    {
        var chapters = Career.State.Treasures.Where(h => h.Legend == legend).ToArray();
        if (Career.State.LegendsSolved.Contains(legend))
            Write(Story.Resolution, 20, Ui.Green);
        else if (chapters.FirstOrDefault(h => !h.Solved) is { } next)
        {
            Write(Story.Chapters[next.Chapter].Lead, 20);
            Choice($"Clue {next.Chapter + 1} of 5   ·   {(next.AtSea ? "At sea" : "Ashore")}\n{(next.Matched ? Career.PlaceName(next.Mark) : "Read the torn chart")}",
                () => Pile.Open(new FieldChartSheet(Stage, next)));
        }
        else
        {
            Write(Story.Question, 21);
            Write($"The pilots offer {Career.LegendReward:N0} pesos for an account that fits all five finds.", 17, Ui.Faded);
            for (var i = 0; i < Story.Answers.Length; i++)
            {
                var answer = i;
                Choice(Story.Answers[i], () => Say(Career.AnswerLegend(legend, answer)));
            }
        }
        foreach (var chapter in chapters.Where(h => h.Solved))
        {
            Choice($"Read find {chapter.Chapter + 1}   ·   {Career.PlaceName(chapter.Mark)}",
                () => Pile.Open(new FieldChartSheet(Stage, chapter)));
        }
        Choice("All stories and charts", Back);
    }
}
