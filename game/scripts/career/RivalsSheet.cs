using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class RivalsSheet(CareerStage stage, Rival? opened = null, int initialTab = 0) : CareerSheet(stage)
{
    private static readonly string[] Tabs = ["Top Ten Pirates", "Nine Rivals", "Dossiers"];
    private Rival? rival = opened;
    private int tab = opened is not null ? 2 : Math.Clamp(initialTab, 0, Tabs.Length - 1);
    private bool skipIndex = opened is not null;

    protected override string Title => rival is { } captain ? Career.Profile(captain).Name : Tabs[tab];
    protected override string Subtitle => rival is { } captain
        ? $"{Career.Profile(captain).Ship}{(Career.RivalNotorietyRank(captain) is { } r ? $"  ·  #{r} in Top Ten" : "")}"
        : tab switch
        {
            0 => $"Live pirate standings  ·  You are #{Career.PlayerPirateRank} of 10",
            1 => $"Pirates Defeated: {Career.PiratesDefeatedCount} / 9  ·  Classic nine rivals",
            _ => "Captains and intelligence gathered on this voyage",
        };
    protected override (float Left, float Right) Place => (0.16f, 0.84f);

    public override void Turn(int by)
    {
        if (rival is not null) return;
        tab = (tab + by + Tabs.Length) % Tabs.Length;
        Sound.Play("page", 0.6f);
        Hush();
        Refresh();
    }

    protected override void Fill()
    {
        if (rival is { } captain)
        {
            Dossier(captain);
            Choice("Back to Rivals", Index);
        }
        else
        {
            var bar = Row();
            for (var i = 0; i < Tabs.Length; i++)
            {
                var idx = i;
                var label = i == 1 ? $"{Tabs[i]} ({Career.PiratesDefeatedCount}/9)" : Tabs[i];
                bar.Button(i == tab ? $"▶ {label}" : label, () => SelectTab(idx), 17).SizeFlagsHorizontal = SizeFlags.ExpandFill;
            }
            Rule();
            if (tab == 0) ShowTopTen();
            else if (tab == 1) ShowNineRivals();
            else ShowDossiers();
        }

        Choice("Close", () => base.Back());
        Foot.Say("Arrows and Enter  choose      Esc  back", "D-pad and {A}  choose      {B}  back");
    }

    private void SelectTab(int next)
    {
        if (next == tab) return;
        tab = next;
        Sound.Play("page", 0.6f);
        Hush();
        Refresh();
    }

    private void ShowTopTen()
    {
        var standings = Career.TopTenPirates();
        var opponents = standings.Where(entry => !entry.IsPlayer).ToArray();
        var activeCount = opponents.Count(entry => entry.Status == RivalStatus.Active);
        var inactiveCount = opponents.Count(entry => entry.Status is { } st && st != RivalStatus.Active);
        var projectedCount = opponents.Count(entry => entry.Status is null);
        Write($"Active captains fill the table first, with historical names given preference ({activeCount} active · {inactiveCount} inactive · {projectedCount} projected alongside you). Nine Rivals keeps the full named list.", 16, Ui.Faded);
        Write("Score · present fortune ÷ 120, +18 per captured ship, +45 per sacked town, +15 per held rank, +35 per chart find, +20 per romance and +4 per showmanship point. Ties sort by higher present fortune, then name.", 16, Ui.Faded);
        Write("Your treasure count covers recovered personal and rival caches. Lost Cities and equipment have their own records. Opponent rank, cache and romance values are estimates based on patronage, known caches and reputed showmanship.", 16, Ui.Faded);
        Rule();
        foreach (var entry in standings)
        {
            var estimate = entry.IsPlayer ? "" : "≈";
            var stats = entry.Status is null && !entry.IsPlayer
                ? $"Projected score {entry.Notoriety:0.##} · Est. fortune {entry.Gold:N0} · Est. ships {entry.Prizes} · Towns {entry.CitiesSacked} · Ranks ≈{entry.RanksHeld} · Chart finds ≈{entry.TreasuresFound} · Romances ≈{entry.Romances} · Awaiting a verified encounter"
                : $"Score {entry.Notoriety:0.##} · Present fortune {entry.Gold:N0} · Ships taken {entry.Prizes} · Towns sacked {entry.CitiesSacked} · Ranks {estimate}{entry.RanksHeld} · Chart finds {estimate}{entry.TreasuresFound} · Romances {estimate}{entry.Romances} · Showmanship {entry.Showmanship}";
            if (entry.IsPlayer)
            {
                Write($"#{entry.Rank}  {entry.Name} (You)  ·  {entry.Ship}", 19, Ui.Green);
                Write(stats, 15, Ui.Ink);
                Write($"Plunder earned over the career · {entry.CareerPlunder:N0} pesos", 15, Ui.Faded);
                continue;
            }

            var live = entry.RivalId is { } id ? Career.State.Rivals.FirstOrDefault(r => r.Id == id) : null;
            var statusTag = entry.Defeated ? " · Settled" : entry.Status is { } st && st != RivalStatus.Active ? $" · {st}" : "";
            var label = $"#{entry.Rank}  {entry.Name}  ·  {entry.Ship}{statusTag}\n{stats}";
            if (live is not null)
                Choice(label, () => Show(live));
            else
                Write(label, 16, Ui.Faded);
        }
        Rule();
    }

    private void ShowNineRivals()
    {
        Write($"Pirates Defeated: {Career.PiratesDefeatedCount} / 9", 22, Career.PiratesDefeatedCount >= 9 ? Ui.Green : Ui.Ink);
        var slots = Career.NineRivalsProgress();
        var closed = slots.Count(s => !s.Defeated && !s.StillReachable);
        Write(Career.Retired
            ? $"At retirement, {slots.Count(s => s.Defeated)} of 9 were settled."
            : $"A total of {slots.Count - closed} of 9 is still possible. {closed} closed without your credit.", 16, Ui.Faded);
        Write($"Battles, terms, alliances and recruitment can settle a captain. A joint cruise with an ally adds no second credit. Historical-rival fame · {Career.State.Fame.SettledCaptains.Count} historical {(Career.State.Fame.SettledCaptains.Count == 1 ? "captain" : "captains")} settled (base fame caps at 5, including nonclassic historical captains).", 16, Ui.Faded);
        Rule();
        foreach (var slot in slots)
        {
            var mark = slot.Defeated ? "✓" : "○";
            var rankTag = slot.TopTenRank is { } r ? $" · Top Ten #{r}" : "";
            var eraTag = slot.HistoricalEra.Length > 0 ? $" · Era {slot.HistoricalEra}" : "";
            var live = Career.State.Rivals.FirstOrDefault(r => r.Id == slot.Id);
            var text = $"{mark}  {slot.Slot}. {slot.Name}  ·  {slot.Ship}\n{slot.StatusText}{rankTag}{eraTag}{(slot.EarnedFameCredit ? " · Historical fame recorded" : slot.StillReachable || slot.Defeated ? "" : " · Closed")}";
            if (live is not null)
                Choice(text, () => Show(live));
            else
                Write(text, 16, slot.Defeated ? Ui.Green : Ui.Faded);
        }
        Rule();
    }

    private void ShowDossiers()
    {
        var known = RivalsLedger.Known(Career).ToArray();
        if (known.Length == 0)
            Write("No captains entered yet. Ask at a tavern or get close enough to read a ship's colours.", 18, Ui.Faded);
        foreach (var other in known)
        {
            var profile = Career.Profile(other);
            var rankTag = Career.RivalNotorietyRank(other) is { } r ? $" (#{r})" : "";
            Choice($"{profile.Name}{rankTag} · {profile.Ship}\n{RivalsLedger.Summary(Career, other)}", () => Show(other));
        }
        Rule();
    }

    private void Dossier(Rival captain)
    {
        var profile = Career.Profile(captain);
        Write($"{profile.Ship} · {Career.RivalFlagshipClass(captain)}", 19);
        if (Career.RivalNotorietyRank(captain) is { } rank)
            Write($"Top Ten Standing · #{rank} most notorious pirate", 18, Ui.Green);
        if (Career.RivalParleyRemark(captain) is { } remark)
            Write(remark, 16, Ui.Faded);
        Write(Career.RivalCredit(captain), 16, Ui.Faded);
        Choice($"Home haven · {Career.PlaceName(captain.Home)}", () => Pile.Open(new ChartSheet(Stage, destination: captain.Home)));
        if (Career.State.InPort == captain.Home)
            Write(Career.RivalShip(captain) is { Lying: true } moored && moored.From == captain.Home
                ? "The flagship is in this harbour." : "This captain is away from the haven.", 17, Ui.Faded);
        if (profile.HistoricalEra.Length > 0)
            Write($"Historical era · {profile.HistoricalEra}", 15, Ui.Faded);
        if (Career.RivalIntel(captain) is { } intel)
        {
            Write(RivalsLedger.SightingLine(Career, captain), 20);
            if (RivalsLedger.DestinationLine(Career, captain) is { } destLine)
                Write(destLine, 18, Ui.Green);
            if (intel.EstimatedGold is { } gold && intel.ReportedStatus == RivalStatus.Active)
                Write(gold > 0 ? $"Estimated gold aboard (cargo intelligence, excluding shore wealth) · ~{gold:N0} pesos" : "Estimated gold aboard (excluding shore wealth) · Sailing light", 18, Ui.Ink);
            var label = intel.ReportedStatus == RivalStatus.Active ? "Location report" : "Fate report";
            Write($"{label} · {intel.Source}", 16, Ui.Faded);
            if (intel.Hint.Length > 0) Write(intel.Hint, 18);
            if (intel.Temperament is { } temperament)
            {
                Write($"Temperament · {temperament}", 17, Ui.Green);
                Write(OnTheAccount.Sim.Career.TemperamentBrief(temperament), 16, Ui.Ink);
            }
            else Write($"Temperament uncertain ({captain.Encounters.Clues.Count} of 2 independent accounts gathered). Ask people who have dealt with this captain.", 16, Ui.Faded);
            if (RivalsLedger.OnChart(Career, captain) is { } chartLead)
            {
                Choice("Find last sighting on the chart", () => Pile.Open(new ChartSheet(Stage, captain)));
                if (chartLead.Destination is { } dest && dest != chartLead.Harbour)
                    Choice($"Plot for reported destination ({Career.PlaceName(dest)})", () => Pile.Open(new ChartSheet(Stage, destination: dest)));
            }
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

        if (!Career.Retired && captain.Encounters.Allied)
            Write(captain.Vessel is { } vessel && Career.State.Consort?.Vessel == vessel
                ? "Their ship is sailing with you under your agreement."
                : "You have their word to leave your ship in peace.", 17, Ui.Green);
        if (!Career.Retired && captain.Encounters.Captive)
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

/// <summary>A report as entered on the chart, with separate travelling, last-seen and home-only states (WLD-078).</summary>
public sealed record RivalChartReport(Rival Captain, string Name, string Line, string Harbour, Vec2 Position, string? Destination = null, int? EstimatedGold = null, RivalChartState State = RivalChartState.LastSeen);

internal static class RivalsLedger
{
    // Keep long-ago rumours in papers. The ordinary chart prioritises recent reports and falls back to home haven.
    private const double ChartDays = Career.RivalChartSightingDays;

    public static IEnumerable<Rival> Known(Career career) => career.State.Rivals.Where(r => career.RivalIntel(r) is not null)
        .OrderByDescending(r => career.RivalIntel(r)!.Day).ThenBy(r => career.Profile(r).Name, StringComparer.OrdinalIgnoreCase);

    public static string SightingLine(Career career, Rival rival)
    {
        if (career.RivalIntel(rival) is not { } report) return "No report yet";
        var date = Date(career, report.Day);
        var near = career.Nearest(report.At);
        var old = career.Day - report.Day > ChartDays ? " · Old news" : "";
        return report.ReportedStatus == RivalStatus.Active
            ? report.HasSighting ? $"Last sighted off {near} · {date:d MMM yyyy}{old}" : $"No position confirmed · {date:d MMM yyyy}{old}"
            : $"{Outcome(report.ReportedStatus)} · {date:d MMM yyyy}";
    }

    public static string? DestinationLine(Career career, Rival rival) =>
        career.RivalReportedDestination(rival) is { } dest
            ? career.RivalReportedOrigin(rival) is { } origin && origin != dest
                ? $"Reported leg · Out of {career.PlaceName(origin)}, bound for {career.PlaceName(dest)}"
                : $"Reported destination · Bound for {career.PlaceName(dest)}"
            : null;

    public static string Summary(Career career, Rival rival)
    {
        var sighting = SightingLine(career, rival);
        if (career.RivalIntel(rival) is not { ReportedStatus: RivalStatus.Active } report) return sighting;
        var dest = career.RivalReportedDestination(rival) is { } d ? $" · Bound for {career.PlaceName(d)}" : "";
        var gold = report.EstimatedGold is > 0 ? $" · ~{report.EstimatedGold.Value:N0} pesos aboard" : "";
        return $"{sighting}{dest}{gold}";
    }

    public static IEnumerable<RivalChartReport> ChartReports(Career career, Rival? requested = null) =>
        career.RivalChartPins(requested).Select(pin => new RivalChartReport(
            pin.Captain, pin.Name, pin.Line, pin.Harbour, pin.Position, pin.Destination, pin.EstimatedGold, pin.State));

    public static RivalChartReport? OnChart(Career career, Rival rival) =>
        career.RivalChartPins(rival).FirstOrDefault(pin => pin.Captain == rival) is { } pin
            ? new RivalChartReport(pin.Captain, pin.Name, pin.Line, pin.Harbour, pin.Position, pin.Destination, pin.EstimatedGold, pin.State)
            : null;

    public static DateOnly Date(Career career, double day) => career.ReportDay(day);

    private static string Outcome(RivalStatus status) => status switch
    {
        RivalStatus.Captured => "Taken prisoner",
        RivalStatus.Lost => "Reported lost",
        RivalStatus.Retired => "Retired from the sea",
        RivalStatus.Recruited => "Gave up command to join your company",
        _ => status.ToString(),
    };
}
