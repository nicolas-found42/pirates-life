using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>The player's best completed careers, with a page for each captain's record.</summary>
public partial class CareerRollSheet : Sheet
{
    protected override string Title => "Retirement roll";
    protected override string Subtitle => "Your twelve best completed careers, ranked by fame.";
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

    protected override void Fill()
    {
        Write(career.Title, 24);
        if (!string.IsNullOrWhiteSpace(career.Occupation)) Write(career.Occupation, 19, Ui.Faded);
        Write($"{career.Score:0.#} fame   ·   {career.Fortune:N0} pesos   ·   {career.Voyages} {(career.Voyages == 1 ? "voyage" : "voyages")}", 19);
        if (!string.IsNullOrWhiteSpace(career.Residence))
            Write($"Residence: {career.Residence}{(career.Companions is { Length: > 0 } comp ? $"  ·  Companions: {string.Join(", ", comp)}" : "")}", 17, Ui.Ink);
        if (career.LandAcres > 0 || career.ProtectedSavings > 0)
            Write($"Protected savings: {career.ProtectedSavings:N0} pesos  ·  Owned land: {career.LandAcres:N0} acres", 17, Ui.Green);
        Rule();
        foreach (var line in career.Fame) LegacySheet.AddSource(Body, line);
        if (career.Achievements is { Length: > 0 } achievements)
        {
            Section($"Individual achievements ({achievements.Length})");
            foreach (var recap in achievements)
            {
                var dated = recap.Date is { } d ? $"  ·  {d:d MMM yyyy}" : "";
                Choice($"{recap.Category} · {recap.Title}{dated}", () => Pile.Open(new AchievementRecapSheet(recap)));
            }
        }
        Choice("Back to the roll", Back);
        Foot.Say("Esc  back", "{B}  back");
    }
}
