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
            Write($"Flagship {Career.State.Flagship} ({Career.Flagship.Called}): {(int)Career.Player.Crew} hands aboard · {Career.Flagship.MinCrew} needed to sail · {Career.SpareShoreHands} spare ({OnTheAccount.Sim.Career.ShoreScouts} spare / {Career.MinimumShoreCrew} total hands required).", 17, Ui.Faded);
            var inward = (Career.Rules.Chart.Seaward(Career.Player.Position) * -1).Bearing;
            foreach (var (offset, direction) in new[] { (0, "Straight in"), (-42, "Bear to port"), (42, "Bear to starboard") })
            {
                var landing = Career.ShoreBeach(offset);
                var bearing = Angles.Wrap360(inward + offset);
                var headingText = $"{CareerStage.Compass(bearing)} ({bearing:000}°)";
                Choice(landing is { } at ? $"{direction} · {headingText} · Beach {(at - Career.Player.Position).Length:0} m away" : $"{direction} · {headingText}", () =>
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
        Write($"{(party.Party - party.Beach).Length:0}/{OnTheAccount.Sim.Career.ShoreWalkRange:0} m from landing · {party.Trail.Count}/{OnTheAccount.Sim.Career.ShoreWalkMaxTrail} trail points · {party.TimeAshore * 24:0.##} hours ashore", 18);
        Write($"Ship {Career.State.Flagship}: {CareerStage.Compass(toShip.Bearing)} {toShip.Length:0} m · {(int)Career.Player.Crew} hands, {Career.Company.Cargo[Good.Provisions]:0.#} t provisions{(Career.State.Prizes.Count > 0 ? $", {Career.State.Prizes.Count} prize(s)" : "")}. Return aboard for fleet orders.", 16, Ui.Faded);
        var marks = Career.NearbyShoreMarks(party, 2);
        if (marks.Count == 0)
            Write("No inland landmark within 450 m (scouting uses compass bearings and the local chart rather than a spyglass).", 16, Ui.Faded);
        else
            foreach (var mark in marks)
                Write(mark.Reached
                    ? $"You have reached {mark.Name}."
                    : $"{mark.Name} · {CareerStage.Compass(mark.Bearing)} ({mark.Bearing:000}°) · {mark.Distance:0} m", 17);
        foreach (var lead in Career.ShoreTreasureLeads(party))
        {
            if (lead.Reached && lead.ShipInRange)
            {
                Write($"Matched chart: {lead.Hunt.Title} at {lead.MarkName}. Your ship is within the 90 m search anchorage ({lead.ShipToAnchorageDistance:0} m).", 17, Ui.Green);
                Choice($"Return to ship and begin {lead.Hunt.Title} expedition\nConsumes this chart via the shore expedition from anchor.", () =>
                {
                    var returned = Career.ReturnScouts(party);
                    walk = null;
                    Pile.Close(this);
                    if (returned.Done && Career.AtTreasure(lead.Hunt))
                        Pile.Open(FieldChartSheet.Activity(Stage, lead.Hunt));
                });
            }
            else if (lead.Reached)
            {
                Write($"Matched chart: {lead.Hunt.Title} at {lead.MarkName}. Recovery launches from anchor within 90 m — return to the ship and sail {CareerStage.Compass(lead.ShipToAnchorageBearing)} ({lead.ShipToAnchorageBearing:000}°) {lead.ShipToAnchorageDistance:0} m to the approach.", 17, Ui.Green);
            }
            else
            {
                Write($"Chart lead nearby: {lead.Hunt.Title} ({lead.MarkName}, {lead.PartyDistance:0} m from party; ship {lead.ShipToAnchorageDistance:0} m from 90 m approach).", 16, Ui.Faded);
            }
        }
        if (chart) Body.AddChild(new ShoreSketch(map, party));
        Choice(chart ? "Fold the local chart" : "Consult the local chart", () => { chart = !chart; Refresh(); });
        if (Career.ShoreTownTarget(party) is { } port)
        {
            var brief = Career.AssaultAt(port)!;
            if (Career.Refusal(port) is null)
                Write($"{Career.PlaceName(port)} is open to your flag, but walking to the gate does not open port services. Return to the boat and anchor among the buoys for ordinary entry — marching attacks the town.", 16, Ui.Faded);
            var obstacle = brief.Fort > 0
                ? "Bypasses sea bombardment, but adds +6 hours and +18% defender resistance while the fort stands."
                : "Battery silent (no overland resistance penalty). Adds +6 hours.";
            var shortcut = brief.Garrison <= 12 ? " Small garrison (≤12): can demand keys at the gate." : "";
            Choice($"March on {Career.PlaceName(port)}\n{brief.LandableCrew} hands available (18 needed), {brief.Garrison} in the garrison. {obstacle}{shortcut}", () =>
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
        Write($"Compass orders move {OnTheAccount.Sim.Career.ShoreWalkStep:0} m per step. Blocked steps keep your party in place.", 15, Ui.Faded);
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
        Foot.Say("Arrows and Enter  choose a bearing      [back]  return", "D-pad, {A}  choose a bearing      {B}  return");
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
