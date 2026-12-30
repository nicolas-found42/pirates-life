using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>The chart and choices for an attack on one harbour.</summary>
public partial class FortSheet(CareerStage stage, string port) : CareerSheet(stage)
{
    protected override string Title => $"Defences of {Career.PlaceName(port)}";
    protected override string Subtitle => $"{Career.Of(Career.AssaultAt(port)!.Nation)} · Harbour survey";
    protected override (float Left, float Right) Place => (0.48f, 0.975f);

    internal static IEnumerable<string> PlansNear(CareerStage stage)
    {
        var career = stage.Career;
        return career.Rules.Chart.Map.Harbours.Keys
            .Where(key => !career.State.Ports[key].AssaultPlans && career.AssaultAt(key) is { PlansBlocked: null })
            .OrderBy(key => (career.Rules.Chart.Places[key] - career.Player.Position).Length);
    }

    protected override void Fill()
    {
        var brief = Career.AssaultAt(port)!;
        var battery = Career.BatteryAt(port);
        Body.AddChild(new FortSurvey(Career.Rules.Chart, battery, Career.Player.Position, Career.Rules.Chart.Places[port], brief.Fort > 0));
        Write("■ Battery   ○ Anchorage   ● Your ship", 16, Ui.Ink);
        Write(brief.Fort > 0 ? "The dashed edge marks the battery's reach. Stippled water is shallow." :
            "The battery is silent. Steer to the anchorage before sending the landing party.", 16, Ui.Faded);
        Rule();
        Write($"{brief.Garrison} in the garrison   ·   {brief.LandableCrew} ready to land", 21);
        Write($"Fixed landing floor: {OnTheAccount.Sim.Career.MinimumLandingHands} spare hands beyond sailing crews (nearby active prizes contribute spare hands only).", 16, Ui.Faded);
        Write(brief.Fort <= 0 ? "Battery silenced." : $"Battery {brief.Fort}/100. {brief.Weakness}", 18, brief.Fort <= 0 ? Ui.Green : Ui.Ink);
        if (brief.TruceActive) Write("Blocked by an active truce (separate from the 90-day raid guard).", 17, Ui.Red);
        if (brief.DaysUntilSafeToRaid > 0) Write($"Town guard active after your last assault · {brief.DaysUntilSafeToRaid} days left of the {OnTheAccount.Sim.Career.AssaultRecoveryDays}-day lock.", 17, Ui.Red);
        else if (brief.Readiness < 0.99) Write("No player raid lock active (recent autonomous raids or supply losses do not bar your attack).", 16, Ui.Faded);
        if (brief.Plans) Write("Harbour plans in hand (+16% wall assault strength).", 17, Ui.Green);
        if (Figures)
        {
            Write($"Readiness {brief.Readiness:P0}   ·   Treasury {brief.TownFunds:N0} pesos", 16, Ui.Faded);
            var distance = (battery.Position - Career.Player.Position).Length;
            Write($"Bearing {CareerStage.Compass(battery.Heading)} · {battery.HalfArc * 2:0}° field · {battery.Range:0} m reach · {distance:0} m off", 16, Ui.Faded);
        }

        if (!brief.Plans)
            Choice($"Buy harbour plans · {brief.PlansPrice:N0} pesos\nAdds +16% wall assault strength on landing (quote scales 150–1,200 pesos with fort and garrison).", () => Say(Career.BuyAssaultPlans(port), "stamp"), brief.PlansBlocked);

        if (Career.State.InPort is null)
        {
            Rule();
            var title = brief.Fort > 0 ? "Engage the harbour battery" : "Send the landing party";
            var note = brief.Fort > 0 ? $"Open fire on {Career.Of(brief.Nation)}. Visible firing arc; you can break off at sea." : "Preview wall, treasury and retreat shares before committing.";
            Choice($"{title}\n{note}", () => Pile.Open(new FortCommitSheet(Stage, port)), brief.EntryBlocked);
        }

        if (Career.AtSea && Career.ShoreNearby)
        {
            var landNote = brief.Fort > 0
                ? "Overland march bypasses sea bombardment for +6 hours and +18% resistance while the battery stands."
                : "Overland march adds 6 hours; garrisons of 12 or fewer can be demanded at the gate.";
            Choice($"Sound the shore for a landward route\n{landNote}", () => Pile.Open(new ShoreWalkSheet(Stage)));
        }
        if (brief.Fort == 0)
            Choice("Rehearse the landing on the chart\nTabletop practice only — compares formations without spending hands, time or settling the town.", () => Pile.Open(new TownDrillSheet(Stage, port, brief)),
                brief.LandableCrew < OnTheAccount.Sim.Career.MinimumLandingHands ? $"Spare at least {OnTheAccount.Sim.Career.MinimumLandingHands} hands to plan a landing." : null);
        Choice("Close the survey", Back);
        Foot.Say("Enter  choose      [detail]  figures      Esc  close", "D-pad  move      {A}  choose      [detail]  figures      {B}  close");
    }
}

public partial class FortCommitSheet(CareerStage stage, string port) : CareerSheet(stage)
{
    protected override string Title => Career.AssaultAt(port) is { Fort: > 0 } ? "Open fire?" : "Send the men ashore?";
    protected override (float Left, float Right) Place => (0.48f, 0.975f);

    protected override void Fill()
    {
        var brief = Career.AssaultAt(port)!;
        var fighting = brief.Fort > 0;
        Write($"{Career.PlaceName(port)} answers to {Career.Of(brief.Nation)}. The nation will hear of the attack.", 22);
        Write(fighting
            ? "Use round shot to break the works. Chain and grape do no harm to stone. The battery can fire inside its marked arc, and shoals remain a danger outside it."
            : $"There are {brief.LandableCrew} men ready to land. Men left on the retreat protect their way back to the boats.", 18);
        Rule();
        Choice(fighting ? "Engage the battery" : "Send the landing party", () =>
        {
            var entered = Career.BeginAssault(port);
            if (!entered.Done)
            {
                Say(entered, "stamp");
                return;
            }
            Stage.ProceedFromFort();
            Pile.CloseAll();
            if (fighting) Sound.Play("stamp", .65f);
        }, brief.EntryBlocked);
        Choice("Back to the survey", Back);
        Foot.Say("Enter  choose      Esc  back", "D-pad  move      {A}  choose      {B}  back");
    }

    protected override Control First(List<Control> all) => all[^1];
}

/// <summary>A north-up sounding of the battery, anchorage and shallow water.</summary>
public partial class FortSurvey(Chart chart, BatteryPlan battery, Vec2 ship, Vec2 landing, bool live) : Control
{
    private static readonly Color Water = new("b5ced0");
    private static readonly Color Grounds = new("d9cc9d");
    private static readonly Color Border = new("6f654e");
    private static readonly Color Arc = new("a55539");
    private static readonly Color Shallows = new("6b9295");
    private static readonly Color Flagship = new("265d73");

    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(0, 230);
        MouseFilter = MouseFilterEnum.Ignore;
        ClipContents = true;
        Resized += QueueRedraw;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var area = new Rect2(0, 0, Size.X, Size.Y);
        if (Size.X <= 0 || Size.Y <= 0) return;
        var scale = Math.Min(Size.X, Size.Y) / (float)Math.Max(480, 2.35 * battery.Range);
        var centre = Size / 2;
        Vector2 On(Vec2 point) => centre + new Vector2((float)(point.X - battery.Position.X), (float)(point.Z - battery.Position.Z)) * scale;
        Vec2 At(Vector2 point) => battery.Position + new Vec2((point.X - centre.X) / scale, (point.Y - centre.Y) / scale);
        DrawRect(area, Water);
        const int step = 4;
        for (var y = 0; y < Size.Y; y += step)
        for (var x = 0; x < Size.X; x += step)
        {
            var point = At(new Vector2(x + step / 2f, y + step / 2f));
            if (chart.FromShore(point) <= 0)
                DrawRect(new Rect2(x, y, step, step).Intersection(area), Grounds);
            else if (chart.FromShoal(point) <= 0 && ((x + y) / step) % 3 == 0)
                DrawCircle(new Vector2(x + step / 2f, y + step / 2f), 1.05f, Shallows);
        }

        if (live)
        {
            const int segments = 28;
            Vector2 Edge(double t) => On(battery.Position + Vec2.FromBearing(battery.Heading + battery.HalfArc * (2 * t - 1), battery.Range));
            var reach = Enumerable.Range(0, segments + 1).Select(i => Edge((double)i / segments)).ToArray();
            DrawColoredPolygon([centre, .. reach], new Color(Arc, .18f));
            DrawLine(centre, reach[0], Arc, 1.5f, true);
            DrawLine(centre, reach[^1], Arc, 1.5f, true);
            for (var i = 0; i < segments; i++)
                DrawLine(reach[i], Edge((i + .6) / segments), Arc, 1.8f, true);
        }

        var dock = On(landing);
        DrawArc(dock, 5, 0, Mathf.Tau, 24, Ui.Ink, 1.5f, true);
        DrawLine(dock + new Vector2(-4, 0), dock + new Vector2(4, 0), Ui.Ink, 1.5f, true);
        DrawRect(new Rect2(centre - new Vector2(4, 4), new Vector2(8, 8)), Ui.Ink);
        DrawRect(new Rect2(centre - new Vector2(2, 2), new Vector2(4, 4)), Ui.Paper);
        var you = On(ship);
        if (!area.Grow(-10).HasPoint(you))
        {
            var offset = you - centre;
            var vertical = (Size.Y / 2 - 10) / Math.Max(1, Math.Abs(offset.Y));
            var horizontal = (Size.X / 2 - 10) / Math.Max(1, Math.Abs(offset.X));
            you = centre + offset * Math.Min(vertical, horizontal);
        }
        DrawCircle(you, 6, Ui.Paper, antialiased: true);
        DrawCircle(you, 4, Flagship, antialiased: true);
        DrawString(Ui.Heading, new Vector2(9, Ui.Points(17) + 4), "↑ N", fontSize: Ui.Points(17), modulate: Ui.Ink);
        DrawRect(area, Border, filled: false, width: 1);
    }
}
