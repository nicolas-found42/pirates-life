using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class SalvageSheet(CareerStage stage, TreasureHunt hunt) : CareerSheet(stage)
{
    private SoundingSketch sketch = null!;
    private DiveSite? chosen;

    protected override string Title => hunt.Title;
    protected override string Subtitle => $"Sounding book · {Career.Date:d MMMM yyyy}";
    protected override (float Left, float Right) Place => (0.56f, 0.975f);
    protected override bool Widens => false;

    protected override void Decorate()
    {
        sketch = new SoundingSketch { AnchorLeft = .025f, AnchorRight = .54f, AnchorTop = .04f, AnchorBottom = .96f };
        AddChild(sketch);
    }

    protected override void Fill()
    {
        var stations = Career.SalvageSites(hunt).ToArray();
        sketch.Show(stations, chosen);
        if (hunt.Solved)
        {
            Write("The wreck has been cleared. The boat is back alongside.", 20, Ui.Green);
            if (hunt.Legend >= 0) Write(SeaLegends.All[hunt.Legend].Chapters[hunt.Chapter].Find);
            Choice("Open the journal", () => Pile.Open(hunt.Legend >= 0
                ? new LegendSheet(Stage, hunt.Legend) : new TreasureSheet(Stage)));
            Choice("Return to the ship", base.Back);
        }
        else
        {
            var clue = Career.WreckClue(hunt);
            Write("Account of the sinking", 20);
            Write($"The two headlands put her between {clue.First:000}° and {clue.Last:000}°. When the line went slack it was in {clue.Fathoms} fathoms, with {clue.Trace.ToString().ToLowerInvariant()} caught in the tallow.", 19);
            Rule();

            var closed = Career.WreckWindow(hunt);
            if (closed is not null) Write(closed, 18, Ui.Red);
            else if (Career.World.Weather?.Storm is { } storm)
            {
                var relative = storm.Position - Career.Player.Position;
                if (relative.Length - storm.Radius < Stage.Sight)
                    Write($"Squall {CareerStage.Compass(relative.Bearing)} · {relative.Length:0} m to its centre.", 18, Ui.Red);
            }
            if (chosen is { } site)
            {
                var station = stations.Single(s => s.Site == site);
                Write(StationLabel(station), 20);
                if (station.Fathoms is null)
                    Choice("Cast the lead · 6 hours", () => Say(Career.SoundWreck(hunt, site), "page"), Career.CannotSoundWreck(hunt, site));
                else
                    Choice("Send four divers · 12 hours\nFour spare hands man the boat while the sailing crew holds station.", () => Say(Career.DiveWreck(hunt, site)), Career.CannotDiveWreck(hunt, site));
                Choice("All stations", Back);
            }
            else if (stations.Length == 0)
            {
                Choice("Take bearings · 6 hours", () => Say(Career.TakeWreckBearings(hunt), "page"), closed);
            }
            else
            {
                foreach (var station in stations)
                {
                    var button = Choice(StationLabel(station), () => Open(station.Site));
                    button.FocusEntered += () => sketch.Show(stations, station.Site);
                    button.MouseEntered += () => sketch.Show(stations, station.Site);
                }
            }

            Choice("Return to the ship", base.Back);
        }
        Foot.Say("Arrows and Enter  choose      Esc  back", "D-pad and {A}  choose      {B}  back");
    }

    public override void Back()
    {
        if (chosen is null || hunt.Solved)
        {
            base.Back();
            return;
        }
        chosen = null;
        Hush();
        RefreshPage();
    }

    private void Open(DiveSite site)
    {
        chosen = site;
        Hush();
        RefreshPage();
    }

    private static string StationLabel(WreckSounding s) => s.Fathoms is { } depth
        ? $"Station {(int)s.Site + 1}  ·  {s.Bearing:000}°\n{depth} fathoms · {s.Bottom}"
        : $"Station {(int)s.Site + 1}  ·  {s.Bearing:000}°\nNo sounding";
}

internal partial class SoundingSketch : Control
{
    private static readonly Color Sea = new("456b67");
    private static readonly Color Shoals = new(Sea, .23f);
    private static readonly Color Grid = new(Ui.Faded, .27f);
    private WreckSounding[] stations = [];
    private DiveSite? chosen;

    public void Show(WreckSounding[] sightings, DiveSite? focus)
    {
        stations = sightings;
        chosen = focus;
        QueueRedraw();
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Resized += QueueRedraw;
    }

    public override void _Draw()
    {
        if (Size.X < 60 || Size.Y < 80) return;
        DrawStyleBox(Ui.Sheet(), new Rect2(Vector2.Zero, Size));
        var margin = Math.Min(Size.X * .06f, 35);
        var edge = new Rect2(new Vector2(margin, margin), Size - new Vector2(margin * 2, margin * 2));
        DrawRect(edge, Grid, false, 1);
        var rose = Size * new Vector2(.50f, .41f);
        var radius = Math.Min(Size.X * .34f, Size.Y * .28f);
        WriteAt(new Vector2(edge.Position.X + 15, edge.Position.Y + 34), "The wreck bank", 28);
        DrawCircle(rose, radius, new Color("d2dfcd"), true, -1, true);

        DrawContours(rose, radius);
        DrawArc(rose, radius, 0, Mathf.Tau, 90, Sea, 1.4f, true);
        DrawArc(rose, radius * .89f, 0, Mathf.Tau, 64, Grid, 1, true);
        DrawArc(rose, radius * .56f, 0, Mathf.Tau, 64, Grid, 1, true);
        DrawLine(rose + new Vector2(-radius, 0), rose + new Vector2(radius, 0), Grid);
        DrawLine(rose + new Vector2(0, -radius), rose + new Vector2(0, radius), Grid);
        for (var bearing = 0; bearing < 360; bearing += 10)
        {
            var inner = bearing % 90 == 0 ? .91f : .96f;
            DrawLine(Point(rose, radius * inner, bearing), Point(rose, radius, bearing), Sea, 1, true);
        }
        WriteAt(rose + new Vector2(-7, -radius - 10), "N", 18);
        WriteAt(rose + new Vector2(radius + 10, 7), "E", 18);
        WriteAt(rose + new Vector2(-5, radius + 24), "S", 18);
        WriteAt(rose + new Vector2(-radius - 28, 7), "W", 18);

        foreach (var s in stations)
        {
            var marked = s.Site == chosen;
            var ink = marked ? Ui.Red : Sea;
            var end = Point(rose, radius * .78f, s.Bearing);
            DrawDashedLine(rose, end, ink, marked ? 2.5f : 1.2f, 6, antialiased: true);
            DrawCircle(end, 12, s.Fathoms is not null ? ink : Ui.Paper, true, -1, true);
            DrawCircle(end, 12, ink, false, 1.5f, true);
            WriteAt(end + new Vector2(-4, 5), $"{(int)s.Site + 1}", 14, s.Fathoms is not null ? Ui.Paper : ink);
        }

        var y = Size.Y * .76f;
        DrawLine(new Vector2(margin + 15, y - 20), new Vector2(Size.X - margin - 15, y - 20), Grid, 1);
        if (stations.Length == 0) WriteAt(new Vector2(margin + 15, y + 4), "Bearings awaiting entry", 18, Ui.Faded);
        for (var i = 0; i < stations.Length; i++)
        {
            var s = stations[i];
            var left = margin + 15 + (i % 2) * ((Size.X - 2 * margin - 30) / 2);
            var row = y + (i / 2) * Math.Min(Size.Y * .09f, 64);
            var ink = s.Site == chosen ? Ui.Red : Ui.Ink;
            WriteAt(new Vector2(left, row + 3), $"Station {i + 1}  ·  {s.Bearing:000}°", 18, ink);
            WriteAt(new Vector2(left, row + 26), s.Fathoms is { } depth ? $"{depth} fathoms · {s.Bottom}" : "No sounding", 16, Ui.Faded);
        }
    }

    private void DrawContours(Vector2 rose, float radius)
    {
        // Each line of the sketch follows the same swells with a different offset.
        for (var band = 0; band < 8; band++)
        {
            var progress = band / 8f;
            var paths = new Vector2[39];
            for (var i = 0; i < paths.Length; i++)
            {
                var angle = i * Mathf.Tau / (paths.Length - 1);
                var distance = radius * (.17f + .53f * progress);
                var swell = 1 + .13f * MathF.Sin(angle * 3 + progress) + .07f * MathF.Cos(angle * 5 - progress);
                paths[i] = rose + Vector2.Right.Rotated(angle) * distance * swell + new Vector2(-.11f, .04f) * radius;
            }
            DrawPolyline(paths, Shoals, 1.3f, true);
        }
    }

    private void WriteAt(Vector2 position, string text, int size, Color? ink = null)
    {
        var points = Math.Min(Ui.Points(size), Mathf.RoundToInt(Size.X / (size > 20 ? 10 : 21)));
        DrawString(size > 20 ? Ui.Heading : Ui.Body, position, text, fontSize: points, modulate: ink ?? Ui.Ink);
    }

    private static Vector2 Point(Vector2 centre, float radius, int bearing) =>
        centre + Vector2.Up.Rotated(Mathf.DegToRad(bearing)) * radius;
}
