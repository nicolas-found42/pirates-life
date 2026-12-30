using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class ShoreWalkSheet(CareerStage stage) : CareerSheet(stage)
{
    private static readonly string[] Directions = ["North", "North-east", "East", "South-east", "South", "South-west", "West", "North-west"];
    private ShoreWalk? walk;
    private bool chart;

    protected override string Title => walk is null ? "Sound the beach" : "The shore party";
    protected override string Subtitle => chart ? "Local chart · north up" : "A short reconnaissance from the ship";
    protected override (float Left, float Right) Place => (.31f, .94f);

    protected override void Fill()
    {
        if (walk is not { } party)
        {
            foreach (var (offset, direction) in new[] { (0, "Straight in"), (-42, "Bear to port"), (42, "Bear to starboard") })
            {
                var landing = Career.ShoreBeach(offset);
                Choice(landing is { } at ? $"{direction} · Beach {(at - Career.Player.Position).Length:0} m away" : direction, () =>
                {
                    walk = Career.SendScouts(offset);
                    RefreshPage();
                }, Career.CannotSendScouts(offset));
            }
            Choice("Stay with the ship", Back);
            Foot.Say("Arrows and Enter  choose a landing      [back]  return", "D-pad and {A}  choose a landing      {B}  return");
            return;
        }

        var map = Career.Rules.Chart;
        var toShip = party.Ship - party.Party;
        Write($"Flagship anchored {toShip.Length:0} m {CareerStage.Compass(toShip.Bearing)} · {(party.Party - party.Beach).Length:0} m from the landing · {party.TimeAshore * 24:0.##} hours ashore", 18);
        foreach (var mark in map.Map.Landmarks.Where(m => !m.Offshore()).OrderBy(m => (m.Spot() - party.Party).Length).Take(2))
        {
            var offset = mark.Spot() - party.Party;
            if (offset.Length <= 450)
                Write(offset.Length < 24 ? $"You have reached {mark.Name}." : $"{mark.Name} · {CareerStage.Compass(offset.Bearing)} · {offset.Length:0} m", 17);
        }
        if (chart) Body.AddChild(new ShoreSketch(map, party));
        Choice(chart ? "Fold the local chart" : "Consult the local chart", () => { chart = !chart; Refresh(); });
        if (Career.ShoreTownTarget(party) is { } port)
        {
            var brief = Career.AssaultAt(port)!;
            var obstacle = brief.Fort > 0 ? "The fort remains active and raises resistance inland." : "The fort is silent.";
            Choice($"March on {Career.PlaceName(port)}\n{brief.LandableCrew} hands available, {brief.Garrison} in the garrison. Six additional hours. {obstacle}", () =>
            {
                var result = Career.MarchOnTown(party, port);
                if (result.Done)
                {
                    Stage.ProceedFromFort();
                    Pile.CloseAll();
                }
                else Say(result);
            }, Career.CannotMarchOnTown(party, port));
        }
        for (var i = 0; i < Directions.Length; i++)
        {
            var at = Career.ShoreStep(party, i * 45);
            Choice($"Walk {Directions[i].ToLowerInvariant()}", () => { Career.WalkAshore(party, at); Refresh(); }, Career.CannotWalkAshore(party, at));
        }
        var totalHours = Career.ReturnDays(party) * 24;
        var backtrackHours = (party.Trail.Count - 1) / 96.0 * 24;
        Choice(party.AtBeach
            ? $"Board the boat\nReturns with {totalHours:0.#} hours charged"
            : $"Follow the trail back to the boat\nAdds {backtrackHours:0.#} hours backtracking ({totalHours:0.#} hours total)", Back);
        Foot.Say("Arrows and Enter  choose a bearing      Esc  return", "D-pad, {A}  choose a bearing      {B}  return");
    }

    public override void Back()
    {
        if (walk is { } party) Career.ReturnScouts(party);
        base.Back();
    }
}

public partial class ShoreSketch(Chart map, ShoreWalk party) : Control
{
    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(0, 220);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        var centre = Size * .5f;
        const float metresPerPixel = 4;
        Vector2 Plot(Vec2 at) => centre + new Vector2((float)(at.X - party.Beach.X), (float)(at.Z - party.Beach.Z)) / metresPerPixel;
        DrawRect(new Rect2(Vector2.Zero, Size), new Color("b5ced0"));
        for (var y = 0f; y < Size.Y; y += 5)
        for (var x = 0f; x < Size.X; x += 5)
        {
            var point = party.Beach + new Vec2((x - centre.X) * metresPerPixel, (y - centre.Y) * metresPerPixel);
            if (map.FromShore(point) < 0) DrawRect(new Rect2(x, y, Math.Min(5, Size.X - x), Math.Min(5, Size.Y - y)), new Color("d9cc9d"));
        }
        foreach (var mark in map.Map.Landmarks.Where(m => !m.Offshore()))
        {
            var at = Plot(mark.Spot());
            if (new Rect2(Vector2.Zero, Size).Grow(-14).HasPoint(at)) DrawCircle(at, 3, Ui.Ink);
        }
        for (var i = 1; i < party.Trail.Count; i++) DrawLine(Plot(party.Trail[i - 1]), Plot(party.Trail[i]), Ui.Ink, 2);
        DrawCircle(Plot(party.Beach), 4, Ui.Paper);
        DrawCircle(Plot(party.Ship), 5, new Color("265d73"));
        DrawCircle(Plot(party.Party), 5, new Color("a55539"));
        DrawString(Ui.Heading, new Vector2(12, 20), "↑ N   Blue · flagship     White · boat landing     Red · party", fontSize: 15, modulate: Ui.Ink);
    }
}
