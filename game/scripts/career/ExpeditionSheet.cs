using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class ExpeditionSheet(CareerStage stage, TreasureHunt hunt) : CareerSheet(stage)
{
    private ExpeditionView view = null!;
    protected override string Title => hunt.Title;
    protected override string Subtitle => $"Shore expedition · {Career.Rules.Chart.Marks[hunt.Mark].Name}";
    protected override (float Left, float Right) Place => (.62f, .98f);
    protected override bool Widens => false;

    protected override void Decorate()
    {
        view = new ExpeditionView(hunt) { AnchorLeft = .035f, AnchorTop = .055f, AnchorRight = .60f, AnchorBottom = .945f };
        AddChild(view);
    }

    protected override void Fill()
    {
        var routes = Career.ExpeditionRoutes(hunt);
        view.ShowRoutes(routes);
        if (hunt.Solved)
        {
            Write("Your party brought the cache back aboard.", 24, Ui.Green);
            if (hunt.Legend >= 0) Write(SeaLegends.All[hunt.Legend].Chapters[hunt.Chapter].Find);
            Choice("Open the journal", () => Pile.Open(hunt.Legend >= 0
                ? new LegendSheet(Stage, hunt.Legend) : new TreasureSheet(Stage)));
            Choice("Return to the ship", Back);
            return;
        }

        var leg = hunt.Expedition.Leg;
        Write(leg switch { 0 => "Find the trail", 1 => "Cross the river", _ => "Open the cache" }, 25);
        Write(Career.ExpeditionClue(hunt), 22);
        Write($"{OnTheAccount.Sim.Career.ExpeditionCrew} ashore · {Career.Company.Cargo[Good.Provisions]:0.00} tons aboard", 17, Ui.Faded);
        Rule();
        foreach (var route in routes)
        {
            var option = Choice($"{route.Name}\n{route.Terrain} {route.Provisions:0.00} tons · {route.Hours} h",
                () =>
                {
                    var result = Career.FollowExpedition(hunt, route.Index);
                    if (result.Done && hunt.Solved) Stage.SaveNow();
                    Say(result, result.Done && hunt.Solved ? "encounter_gain" : "page");
                    if (result.Done && !hunt.Solved && hunt.Expedition.Leg != leg) RefreshPage();
                }, Career.CannotFollowExpedition(hunt, route));
            option.FocusEntered += () => view.Point(route.Index);
            option.MouseEntered += () => view.Point(route.Index);
        }

        Choice("Return to the ship", Back);
        Foot.Say("Arrows  choose route     Enter  set out     Esc  return", "D-pad  choose route    {A}  set out    {B}  return");
    }

    public override void Back()
    {
        if (!hunt.Solved) Career.ReturnFromExpedition(hunt);
        base.Back();
    }
}
