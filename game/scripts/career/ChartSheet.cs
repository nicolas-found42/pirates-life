using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>The chart: coasts, shallows, towns, where you are and what you can see. Choosing a place sets a course for it.</summary>
public partial class ChartSheet(CareerStage stage) : CareerSheet(stage)
{
    private ChartView view = null!;

    protected override string Title => "Chart";
    protected override string Subtitle => $"{Career.Date:d MMMM yyyy}. Wind from the {CareerStage.Compass(Career.World.Wind.From)}.";
    protected override (float Left, float Right) Place => (0.71f, 0.99f);
    protected override bool Widens => false;

    /// <summary>A rough guess of the days it takes to sail somewhere, allowing for the wind on the way.</summary>
    public static double Days(Career career, string place)
    {
        var (world, chart) = (career.World, career.Rules.Chart);
        var bearing = (chart.Places[place] - career.Player.Position).Bearing;
        // Ships that can't point straight there tack, which makes about half their speed good.
        var share = Math.Max(0.45, career.Flagship.WindShare(Angles.Between(bearing, world.Wind.From)) * 0.85);
        return chart.StillToSail(place, career.Player.Position) / (career.Flagship.Speed * share * world.Tuning.Sailing.TravelSpeed) / world.Tuning.Clock.TravelSecondsPerDay;
    }

    public static string TravelTime(Career career, string place)
    {
        var days = Math.Round(Days(career, place));
        return days switch { < 1 => "under a day", 1 => "1 day", _ => $"{days:0} days" };
    }

    protected override void Decorate()
    {
        view = new ChartView(Stage) { AnchorRight = 0.7f, AnchorBottom = 1 };
        AddChild(view);
        Stage.Learn("chart");
    }

    protected override void Fill()
    {
        var chart = Career.Rules.Chart;
        foreach (var (key, harbour) in chart.Map.Harbours.OrderBy(h => chart.StillToSail(h.Key, Career.Player.Position)))
        {
            var town = Career.Rules.Data.Towns[key];
            var here = Career.State.InPort == key;
            var state = Career.Refusal(key) is not null ? "shut to you" : town.Haven ? "takes anyone" : "open to you";
            var button = Choice($"{(Stage.Course == key ? "◆ " : "")}{harbour.Name}\n{(town.Nation == Nation.Pirates ? "Pirates" : Career.Of(town.Nation))}, {state}{(here ? "" : $", {TravelTime(Career, key)}")}", () => Steer(key), here ? "You are here." : null);
            button.FocusEntered += () => view.Point(key);
        }

        if (Stage.Course is not null) Choice("No course", () => Steer(null));
        Choice("Close", Back);
        Foot.Say("Enter  steer for it      Esc  close", "{A}  steer for it      {B}  close");
    }

    private void Steer(string? key)
    {
        Stage.Course = key;
        Sound.Play("stamp", 0.7f);
        Pile.Close(this);
    }
}

public partial class ChartView(CareerStage stage) : Control
{
    private static ImageTexture? drawn;
    private string? pointed;

    private Career Career => stage.Career;
    private Chart Chart => stage.Career.Rules.Chart;

    public override void _Ready()
    {
        drawn ??= Survey(Chart);
        MouseFilter = MouseFilterEnum.Ignore;
        ClipContents = true;
    }

    public void Point(string key)
    {
        pointed = key;
        QueueRedraw();
    }

    /// <summary>Coasts in ink over a wash, with shallows dotted, on a clear ground so the paper shows.</summary>
    private static ImageTexture Survey(Chart chart)
    {
        const int fine = 3;
        var map = chart.Map;
        var (wide, high) = ((int)((map.East - map.West) / Chart.Cell * fine), (int)((map.South - map.North) / Chart.Cell * fine));
        var pixels = new byte[wide * high * 4];
        Parallel.For(0, high, y =>
        {
            for (var x = 0; x < wide; x++)
            {
                var at = new Vec2(map.West + x * Chart.Cell / fine, map.North + y * Chart.Cell / fine);
                var (shore, shoal) = (chart.FromShore(at), chart.FromShoal(at));
                Color colour = Math.Abs(shore) < 3.2 ? new Color("4a3826")
                    : shore < 0 ? new Color("a9b87c") { A = shore > -26 ? 0.95f : 0.62f }
                    : shoal < 0 && (x % 7, y % 7) is (0 or 1, 0 or 1) ? new Color("3f7a86", 0.95f)
                    : shoal < 0 ? new Color("6fb0b2", 0.45f)
                    : shore < 60 && (int)(shore / 7) % 2 == 0 ? new Color("4a7a86", 0.3f * (1 - (float)shore / 60))
                    : new Color(0, 0, 0, 0);
                var i = (y * wide + x) * 4;
                (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) = ((byte)colour.R8, (byte)colour.G8, (byte)colour.B8, (byte)colour.A8);
            }
        });
        var image = Image.CreateFromData(wide, high, false, Image.Format.Rgba8, pixels);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    public override void _Draw()
    {
        var map = Chart.Map;
        DrawTextureRect(Art.Picture("scenes/chart_paper.jpg"), new Rect2(Vector2.Zero, Size), false);
        var (across, down) = ((float)(map.East - map.West), (float)(map.South - map.North));
        var scale = Mathf.Min((Size.X - 90) / across, (Size.Y - 90) / down);
        var corner = (Size - new Vector2(across, down) * scale) / 2;
        Vector2 On(Vec2 at) => corner + new Vector2((float)(at.X - map.West), (float)(at.Z - map.North)) * scale;
        var frame = new Rect2(corner, new Vector2(across, down) * scale);
        DrawTextureRect(drawn!, frame, false);
        DrawRect(frame, new Color(Ui.Ink, 0.7f), false, 2);
        DrawRect(frame.Grow(6), new Color(Ui.Ink, 0.4f), false, 1);

        var world = Career.World;
        if (world.Weather?.Storm is { } storm && (storm.Position - Career.Player.Position).Length - storm.Radius < Career.Rules.Weather.Sight)
        {
            DrawCircle(On(storm.Position), (float)storm.Radius * scale, new Color(0.2f, 0.27f, 0.32f, 0.3f));
            DrawArc(On(storm.Position), (float)storm.Radius * scale, 0, Mathf.Tau, 48, new Color("47545c"), 2, true);
            Letter("Storm", On(storm.Position), 17, middle: true);
        }

        foreach (var bank in map.Banks.Where(b => b.Radius >= 55)) Letter(bank.Name, On(new Vec2(bank.X, bank.Z)) + new Vector2(0, 4), 12, middle: true, faint: true);
        foreach (var passage in map.Passages.Values) Letter(passage.Name, On(new Vec2(passage.X, passage.Z)) + new Vector2(0, passage.Z < 0 ? 22 : -10), 14, middle: passage.X > map.West + 400, faint: true);

        if ((pointed ?? stage.Course) is { } going && going != Career.State.InPort)
        {
            Vec2[] way = [Career.Player.Position, .. Chart.RouteFrom(Career.Player.Position, going)];
            for (var i = 1; i < way.Length; i++) DrawDashedLine(On(way[i - 1]), On(way[i]), Ui.Red, 2.5f, 9);
        }

        foreach (var (key, harbour) in map.Harbours)
        {
            var town = Career.Rules.Data.Towns[key];
            var at = On(harbour.Town());
            var flag = new Rect2(at + new Vector2(-15, -26), new Vector2(30, 18));
            DrawLine(at, at + new Vector2(-15, -26), Ui.Ink, 2);
            DrawTextureRect(Flags.Of(town.Nation), flag, false);
            DrawCircle(at, key == pointed ? 7 : 4.5f, key == pointed ? Ui.Red : Ui.Ink);
            var above = harbour.Seaward is > 90 and < 270;
            Letter(harbour.Name + (Career.Refusal(key) is null ? "" : " (shut)"), at + new Vector2(0, above ? -34 : 24), 20, middle: true);
        }

        foreach (var ship in stage.InSight)
            if (Career.VesselOf(ship) is { } vessel)
            {
                var at = On(ship.Position);
                if (stage.Hunting(ship)) DrawColoredPolygon([at + new Vector2(0, -9), at + new Vector2(8, 6), at + new Vector2(-8, 6)], Ui.Red);
                else DrawRect(new Rect2(at - new Vector2(4, 4), new Vector2(8, 8)), Flags.Colour(vessel.Nation));
            }

        var me = On(Career.Player.Position);
        Vector2 Point(double bearing, float distance) => me + Vector2.Up.Rotated(Mathf.DegToRad((float)(Career.Player.Heading + bearing))) * distance;
        DrawColoredPolygon([Point(0, 17), Point(140, 11), Point(180, 5), Point(-140, 11)], Ui.Red);
        DrawPolyline([Point(0, 17), Point(140, 11), Point(180, 5), Point(-140, 11), Point(0, 17)], Ui.Ink, 1.5f, true);
        DrawArc(me, 23, 0, Mathf.Tau, 32, Ui.Red, 2, true);

        // The wind, blowing across the foot of the sheet, and what the marks mean.
        var rose = frame.Position + new Vector2(60, frame.Size.Y + 68);
        var blow = Vector2.Up.Rotated(Mathf.DegToRad((float)world.Wind.From + 180));
        DrawArc(rose, 38, 0, Mathf.Tau, 40, new Color(Ui.Ink, 0.6f), 1.5f, true);
        DrawLine(rose - blow * 32, rose + blow * 26, Ui.Ink, 3, true);
        DrawColoredPolygon([rose + blow * 36, rose + blow.Rotated(2.6f) * 14 + blow * 24, rose + blow.Rotated(-2.6f) * 14 + blow * 24], Ui.Ink);
        Letter($"Wind from the {CareerStage.Compass(world.Wind.From)}", rose + new Vector2(52, 5), 17);
        var legend = rose + new Vector2(310, 0);
        DrawArc(legend, 10, 0, Mathf.Tau, 24, Ui.Red, 2, true);
        Letter("You", legend + new Vector2(18, 5), 17);
        DrawRect(new Rect2(legend + new Vector2(80, -5), new Vector2(10, 10)), Ui.Ink);
        Letter("Ship in sight", legend + new Vector2(98, 5), 17);
        DrawColoredPolygon([legend + new Vector2(234, -8), legend + new Vector2(242, 7), legend + new Vector2(226, 7)], Ui.Red);
        Letter("Hunting you", legend + new Vector2(250, 5), 17);
        for (var i = 0; i < 9; i++) DrawCircle(legend + new Vector2(374 + i % 3 * 7, -7 + i / 3 * 7), 1.7f, new Color("3f7a86"));
        Letter("Shallows", legend + new Vector2(400, 5), 17);
    }

    private void Letter(string text, Vector2 at, int size, bool middle = false, bool faint = false)
    {
        size = Ui.Points(size);
        var width = Ui.Heading.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        var from = middle ? at - new Vector2(width / 2, 0) : at;
        DrawStringOutline(Ui.Heading, from, text, HorizontalAlignment.Left, -1, size, 6, new Color("f0dfb8", 0.85f));
        DrawString(Ui.Heading, from, text, HorizontalAlignment.Left, -1, size, faint ? new Color(Ui.Ink, 0.62f) : Ui.Ink);
    }
}
