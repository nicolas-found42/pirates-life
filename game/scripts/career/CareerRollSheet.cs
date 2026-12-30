using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>The player's best completed careers, with a page for each captain's record.</summary>
public partial class CareerRollSheet : Sheet
{
    protected override string Title => "Retirement roll";
    protected override string Subtitle => "The twelve highest fame scores. Ties sort by captain name, retirement date and ending title.";
    protected override string Picture => "scenes/chart_paper.jpg";
    protected override (float Left, float Right) Place => (.22f, .78f);
    protected override bool Compact => true;

    protected override void Fill()
    {
        IReadOnlyList<CareerRollEntry> careers;
        try
        {
            careers = Session.Roll.Top();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning(e.Message);
            Write("The retirement roll couldn’t be read.", 19, Ui.Red);
            Choice("Back", Back);
            return;
        }

        if (careers.Count == 0)
            Write("Your first completed career will appear here.", 20, Ui.Faded);

        for (var i = 0; i < careers.Count; i++)
        {
            var career = careers[i];
            var score = $"{career.Score:0.#} fame";
            Choice($"{i + 1}. {career.Captain}   ·   {score}\n{career.Occupation ?? career.Title}   ·   {career.Date:d MMM yyyy}",
                () => Pile.Open(new RetiredCaptainSheet(career)));
        }

        if (careers.Count > 1)
            Choice("Compare fame sources and final difficulty", () => Pile.Open(new RollComparisonSheet(careers)));
        if (careers.Count > 0)
            Choice("Clear all retirement entries", () => Pile.Open(new ClearRollSheet()));
        Choice("Back", Back);
        Foot.Say("Arrows and Enter  choose      Esc  back", "D-pad  move      {A}  choose      {B}  back");
    }
}

public partial class RetiredCaptainSheet(CareerRollEntry career) : Sheet
{
    protected override string Title => career.Captain;
    protected override string Subtitle => $"{career.Date:d MMMM yyyy}   ·   Age {career.Age}";
    protected override string Portrait => CaptainPortrait.Key(career.Profile);
    protected override string Picture => "scenes/chart_paper.jpg";
    protected override (float Left, float Right) Place => (.22f, .78f);
    protected override bool Compact => true;

    internal static string FinalDifficultyOf(CareerRollEntry entry) => CareerRoll.DifficultyLabel(entry.FinalDifficulty);

    protected override void Fill()
    {
        Write(career.Title, 24);
        if (!string.IsNullOrWhiteSpace(career.Occupation)) Write(career.Occupation, 19, Ui.Faded);
        if (career.OccupationReason is { } reason) Write(reason, 17);
        Write($"Final difficulty · {FinalDifficultyOf(career)}", 17, Ui.Faded);
        Write($"{career.Score:0.#} fame   ·   {career.Fortune:N0} pesos   ·   {career.Voyages} {(career.Voyages == 1 ? "voyage" : "voyages")}", 19);
        if (!string.IsNullOrWhiteSpace(career.Residence))
            Write($"Residence: {career.Residence}{(career.Companions is { Length: > 0 } comp ? $"  ·  Companions: {string.Join(", ", comp)}" : "")}", 17, Ui.Ink);
        if (career.LandAcres > 0 || career.ProtectedSavings > 0)
            Write($"Protected savings: {career.ProtectedSavings:N0} pesos  ·  Owned land: {career.LandAcres:N0} acres", 17, Ui.Green);
        Rule();
        foreach (var line in CareerRoll.NormalizedFame(career)) LegacySheet.AddSource(Body, line);
        if (career.Achievements is { Length: > 0 } achievements)
        {
            Section($"Individual achievements ({achievements.Length})");
            foreach (var recap in achievements)
            {
                var dated = recap.Date is { } d ? $"  ·  {d:d MMM yyyy}" : "";
                Choice($"{recap.Category} · {recap.Title}{dated}", () => Pile.Open(new AchievementRecapSheet(recap, captain: career.Captain)));
            }
        }
        Choice("Back to the roll", Back);
        Foot.Say("Esc  back", "{B}  back");
    }
}

internal partial class RollComparisonSheet(IReadOnlyList<CareerRollEntry> entries) : Sheet
{
    private const int ColumnsPerPage = 3;
    private int page;

    protected override string Title => "Compare completed careers";
    protected override string Subtitle => "All seven earned fame sources side by side in the same order. Each milestone keeps the difficulty at which it was earned.";
    protected override string Picture => "scenes/chart_paper.jpg";
    protected override (float Left, float Right) Place => (.08f, .92f);

    private int Pages => Math.Max(1, (entries.Count + ColumnsPerPage - 1) / ColumnsPerPage);

    protected override void Fill()
    {
        page = Math.Clamp(page, 0, Pages - 1);
        var shown = entries.Skip(page * ColumnsPerPage).Take(ColumnsPerPage).ToArray();
        var normalized = shown.Select(CareerRoll.NormalizedFame).ToArray();

        var grid = new GridContainer { Columns = 1 + shown.Length, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 18);
        grid.AddThemeConstantOverride("v_separation", 6);
        Body.AddChild(grid);

        void Cell(string text, int size, Color? color = null, HorizontalAlignment align = HorizontalAlignment.Left, bool header = false)
        {
            var label = grid.Text(text, size, color);
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            label.HorizontalAlignment = align;
            if (header) label.AddThemeFontOverride("font", Ui.BodySemi);
        }

        Cell("Source", 16, Ui.Red, header: true);
        foreach (var entry in shown) Cell(entry.Captain, 17, Ui.Ink, HorizontalAlignment.Right, header: true);

        Cell("Total fame", 16, Ui.Ink, header: true);
        foreach (var entry in shown) Cell($"{entry.Score:0.##}", 17, Ui.Green, HorizontalAlignment.Right, header: true);

        Cell("Final difficulty", 15, Ui.Faded);
        foreach (var entry in shown) Cell(RetiredCaptainSheet.FinalDifficultyOf(entry), 15, Ui.Faded, HorizontalAlignment.Right);

        Cell("Occupation", 15, Ui.Faded);
        foreach (var entry in shown) Cell(entry.Occupation ?? entry.Title, 15, Ui.Faded, HorizontalAlignment.Right);

        for (var row = 0; row < CareerRoll.CanonicalSources.Length; row++)
        {
            var (source, weight) = CareerRoll.CanonicalSources[row];
            Cell($"{source} ({weight:0} base)", 16, Ui.Ink);
            for (var col = 0; col < shown.Length; col++)
                Cell($"{normalized[col][row].Earned:0.##}", 16, Ui.Ink, HorizontalAlignment.Right);
        }

        if (Pages > 1)
        {
            Rule();
            var nav = Row(8);
            var prev = nav.Button("Previous captains", () => Turn(-1), 16);
            prev.Disabled = page == 0;
            prev.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var next = nav.Button("Next captains", () => Turn(1), 16);
            next.Disabled = page + 1 >= Pages;
            next.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }

        Rule();
        Section("Inspect individual captains");
        foreach (var entry in shown)
            Choice($"{entry.Captain} · {entry.Score:0.##} fame · {entry.Occupation ?? entry.Title}\n{entry.Date:d MMM yyyy} · Final difficulty {RetiredCaptainSheet.FinalDifficultyOf(entry)}",
                () => Pile.Open(new RetiredCaptainSheet(entry)));
        Choice("Back to the roll", Back);
        Foot.Say(Pages > 1 ? "[tab_left] [tab_right]  more captains     Esc  back" : "Esc  back",
            Pages > 1 ? "[tab_left] [tab_right]  more captains     {B}  back" : "{B}  back");
    }

    public override void Turn(int by)
    {
        var next = Math.Clamp(page + by, 0, Pages - 1);
        if (next == page) return;
        page = next;
        Hush();
        RefreshPage();
    }
}

internal partial class ClearRollSheet : Sheet
{
    protected override string Title => "Clear the retirement roll";
    protected override bool Compact => true;

    protected override void Fill()
    {
        Write("This removes every retirement entry from the roll, including entries below the twelve shown. Your saved careers are kept.", 19);
        Choice("Cancel", Back);
        Choice("Confirm clear retirement entries", () =>
        {
            try
            {
                Session.Roll.Clear();
                Back();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                GD.PushWarning(error.Message);
                Say(Reply.No("The roll could not be cleared completely. Return to see the remaining records."));
            }
        });
    }
}
