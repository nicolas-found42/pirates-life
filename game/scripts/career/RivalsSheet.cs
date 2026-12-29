using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class RivalsSheet(CareerStage stage, Rival? opened = null) : CareerSheet(stage)
{
    private Rival? rival = opened;
    private bool skipIndex = opened is not null;

    protected override string Title => rival is { } captain ? Career.Profile(captain).Name : "Rivals";
    protected override string Subtitle => rival is { } captain ? Career.Profile(captain).Ship : "Captains and reports gathered on this voyage";
    protected override (float Left, float Right) Place => (0.18f, 0.82f);

    protected override void Fill()
    {
        if (rival is { } captain)
        {
            Dossier(captain);
            Choice("Other captains", Index);
        }
        else
        {
            var known = RivalsLedger.Known(Career).ToArray();
            if (known.Length == 0)
                Write("No captains entered yet. Ask at a tavern or get close enough to read a ship's colours.", 18, Ui.Faded);
            foreach (var other in known)
            {
                var profile = Career.Profile(other);
                Choice($"{profile.Name} · {profile.Ship}\n{RivalsLedger.Summary(Career, other)}", () => Show(other));
            }
        }

        Choice("Close", () => base.Back());
        Foot.Say("Arrows and Enter  choose      Esc  back", "D-pad and {A}  choose      {B}  back");
    }

    private void Dossier(Rival captain)
    {
        var profile = Career.Profile(captain);
        if (Career.RivalIntel(captain) is { } intel)
        {
            Write(RivalsLedger.Summary(Career, captain), 20);
            var label = intel.ReportedStatus == RivalStatus.Active ? "Location report" : "Fate report";
            Write($"{label} · {intel.Source}", 16, Ui.Faded);
            if (intel.Hint.Length > 0) Write(intel.Hint, 18);
            if (intel.Temperament is { } temperament) Write($"Temperament · {temperament}", 17, Ui.Green);
            else Write("Temperament uncertain. Ask people who have dealt with this captain.", 16, Ui.Faded);
            if (RivalsLedger.OnChart(Career, captain) is not null)
                Choice("Find the last report on the chart", () => Pile.Open(new ChartSheet(Stage, captain)));
        }
        else
        {
            Write("You have heard the name. Whereabouts and temperament are still unconfirmed.", 18, Ui.Faded);
        }

        if (profile.Description.Length > 0)
        {
            Rule();
            Write(profile.Description, 18);
        }

        if (captain.Encounters.Allied)
            Write(captain.Vessel is { } vessel && Career.State.Consort?.Vessel == vessel
                ? "Their ship is sailing with you under your agreement."
                : "You have their word to leave your ship in peace.", 17, Ui.Green);
        if (captain.Encounters.Captive)
            Write("You have this captain under guard.", 17, Ui.Red);
        var actions = Career.RivalChoices(captain);
        if (actions.Count > 0)
        {
            Rule();
            foreach (var action in actions) Choice(action.Title, () => Act(captain, action.Key), action.Closed);
        }
        if (Career.RivalCaches.FirstOrDefault(cache => cache.Rival == captain.Id) is { } cache)
            Choice(cache.Hunt.Solved ? "Read the account of the recovered cache" : $"Buried cache · {cache.Fragments.Count} of 4 map fragments",
                () => Pile.Open(new RivalCacheSheet(Stage, cache)));
        var stories = Career.RivalStories(captain).OrderByDescending(e => e.Day).Take(6).ToArray();
        if (stories.Length > 0)
        {
            Rule();
            Write("What people have heard", 21);
            foreach (var story in stories)
            {
                Write($"{RivalsLedger.Date(Career, story.Day):d MMM yyyy}", 15, Ui.Faded);
                Write(story.Text, 17);
            }
        }
        Rule();
    }

    private void Act(Rival captain, string key)
    {
        var reply = Career.ChooseRival(captain, key);
        if (reply.Done && Career.Scene is not null) Pile.CloseAll();
        else Say(reply, "stamp");
    }

    private void Show(Rival captain)
    {
        rival = captain;
        Hush();
        Sound.Play("page", 0.6f);
        Refresh();
    }

    private void Index()
    {
        rival = null;
        skipIndex = false;
        Hush();
        Refresh();
    }

    public override void Back()
    {
        if (rival is null || skipIndex) base.Back();
        else Index();
    }
}

/// <summary>A report as entered on the chart, with a course towards its closest harbour.</summary>
public sealed record RivalChartReport(Rival Captain, string Name, string Line, string Harbour, Vec2 Position);

internal static class RivalsLedger
{
    // Keep long-ago rumours in papers. The ordinary chart prioritises recent reports.
    private const double ChartDays = 90;

    public static IEnumerable<Rival> Known(Career career) => career.State.Rivals.Where(r => career.RivalIntel(r) is not null)
        .OrderByDescending(r => career.RivalIntel(r)!.Day).ThenBy(r => career.Profile(r).Name, StringComparer.CurrentCulture);

    public static string Summary(Career career, Rival rival)
    {
        if (career.RivalIntel(rival) is not { } report) return "No report yet";
        var date = Date(career, report.Day);
        var near = career.Nearest(report.At);
        var old = career.Day - report.Day > ChartDays ? " · Old news" : "";
        return report.ReportedStatus == RivalStatus.Active
            ? $"Reported off {near} · {date:d MMM yyyy}{old}"
            : $"{Outcome(report.ReportedStatus)} · {date:d MMM yyyy}";
    }

    public static IEnumerable<RivalChartReport> ChartReports(Career career, Rival? requested = null)
    {
        foreach (var rival in Known(career))
        {
            var report = career.RivalIntel(rival)!;
            if (career.Day - report.Day > ChartDays && rival != requested) continue;
            if (OnChart(career, rival) is { } lead) yield return lead;
        }
    }

    public static RivalChartReport? OnChart(Career career, Rival rival)
    {
        if (career.RivalIntel(rival) is not { ReportedStatus: RivalStatus.Active } report) return null;
        var chart = career.Rules.Chart;
        var harbour = chart.Map.Harbours.MinBy(h => (h.Value.Anchorage() - report.At).Length).Key;
        return new RivalChartReport(rival, career.Profile(rival).Name, Summary(career, rival), harbour, report.At);
    }

    public static DateOnly Date(Career career, double day) => new DateOnly(career.Rules.Data.Start.Year, 3, 1).AddDays((int)day);

    private static string Outcome(RivalStatus status) => status switch
    {
        RivalStatus.Captured => "Taken prisoner",
        RivalStatus.Lost => "Reported lost",
        RivalStatus.Retired => "Retired from the sea",
        RivalStatus.Recruited => "Sailing in your service",
        _ => status.ToString(),
    };
}
