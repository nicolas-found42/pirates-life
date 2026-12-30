using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>The torn field chart. It uses the same north and coast as the sailing chart.</summary>
public partial class TreasureSketch(Career career, TreasureHunt hunt, RivalCache? cache = null) : Control
{
    private static readonly Color Paper = new("efdbab");
    private static readonly Color Edge = new("94754e");
    private static readonly Color Water = new("8daeb0");
    private static readonly Color Wash = new("8e9c65");
    private static readonly Color LandInk = new("514936");
    private static readonly Color BearingInk = new("345d68");
    private static readonly Color Red = new("8f402e");

    private static readonly Vector2 Page = new(420, 500);
    private static readonly Rect2 Field = new(25, 108, 370, 334);
    private static readonly Vector2[] Torn =
    [
        new(16, 12), new(177, 7), new(240, 11), new(309, 8), new(405, 13),
        new(411, 99), new(406, 185), new(413, 269), new(405, 384), new(410, 446),
        new(400, 465), new(408, 481), new(357, 487), new(319, 481), new(312, 461),
        new(298, 490), new(244, 487), new(191, 491), new(116, 486), new(62, 493),
        new(11, 484), new(15, 424), new(8, 368), new(13, 300), new(8, 219),
        new(14, 157), new(9, 88), new(14, 69), new(21, 62), new(12, 48)
    ];
    private static readonly Vector2[] BadgeDirections =
    [
        new(1, -1), new(-1, -1), new(1, 1), new(-1, 1),
        Vector2.Up, Vector2.Right, Vector2.Down, Vector2.Left
    ];
    private ImageTexture? inkMap;
    private Vec2 reference;
    private Vec2[] sites = [];
    private Vec2 origin;
    private double scale;
    private float screenScale = 1;
    private int drawnFragments = -1;

    private static int FragmentAt(float x, float y)
    {
        var along = Mathf.Abs((y / 31f + .42f) % 2f - 1f);
        var across = Mathf.Abs((x / 34f + .7f) % 2f - 1f);
        return (x > 181 + along * 14 ? 1 : 0) + (y > 160 + across * 14 ? 2 : 0);
    }

    private bool InkAt(float x, float y) =>
        cache is null || (drawnFragments & (1 << FragmentAt(x, y))) != 0;

    public void RefreshFragments()
    {
        if (cache is not null)
        {
            var mask = cache.Fragments.Aggregate(0, (found, index) => found | (1 << index));
            if (drawnFragments != mask)
            {
                drawnFragments = mask;
                if (scale > 0) inkMap = Survey(career.Rules.Chart);
            }
        }
        QueueRedraw();
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ClipContents = true;
        Resized += QueueRedraw;
        PrepareMap();
        QueueRedraw();
    }

    private void PrepareMap()
    {
        var chart = career.Rules.Chart;
        reference = chart.Marks[hunt.Reference].Spot();
        sites = hunt.Options.Select(key => chart.Marks[key].Spot()).ToArray();

        var points = sites.Append(reference).ToArray();
        var (west, east) = (points.Min(p => p.X), points.Max(p => p.X));
        var (north, south) = (points.Min(p => p.Z), points.Max(p => p.Z));
        scale = Math.Min((Field.Size.X - 78) / Math.Max(220, east - west),
            (Field.Size.Y - 78) / Math.Max(220, south - north));
        origin = new Vec2((west + east) / 2 - Field.Size.X / (2 * scale),
            (north + south) / 2 - Field.Size.Y / (2 * scale));
        RefreshFragments();
        inkMap ??= Survey(chart);
    }

    private Vector2 ToPage(Vec2 point) => Field.Position + new Vector2(
        (float)((point.X - origin.X) * scale), (float)((point.Z - origin.Z) * scale));

    private ImageTexture Survey(Chart chart)
    {
        const int width = 370, height = 334;
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            if (!InkAt(x, y)) continue;
            var world = origin + new Vec2(x / scale, y / scale);
            var shore = chart.FromShore(world) * scale;
            var shoal = chart.FromShoal(world) * scale;
            var grain = (float)((x * 19 + y * 71 + x * y * 47) % 101) / 101;
            var tide = .04f * Mathf.Sin(x * .033f + y * .081f) + .05f * Mathf.Sin(y * .089f - x * .048f);
            var crosshatch = (x + y * 2) % 13 == 1 && (x * 2 - y + 338) % 21 > 2;
            var colour = Math.Abs(shore) < 1
                ? LandInk.Lerp(Paper, grain * .25f)
                : shore < 0
                    ? Paper.Lerp(Wash, .5f + tide + grain * .1f + (crosshatch ? .18f : 0))
                    : Paper.Lerp(Water, .12f + tide + grain * .07f + (shoal < 0 ? .18f : 0));
            if (shore is > 3 and < 6 or > 10 and < 12) colour = colour.Lerp(BearingInk, .15f);
            if (shoal < 0 && x % 8 == 2 && y % 9 == 4) colour = colour.Lerp(BearingInk, grain * .55f);
            if (cache is not null && (!InkAt(x + 2, y) || !InkAt(x - 2, y) || !InkAt(x, y + 2) || !InkAt(x, y - 2)))
                colour = colour.Lerp(Edge, .7f);
            var index = (y * width + x) * 4;
            (pixels[index], pixels[index + 1], pixels[index + 2], pixels[index + 3]) =
                ((byte)colour.R8, (byte)colour.G8, (byte)colour.B8, 255);
        }
        return ImageTexture.CreateFromImage(Image.CreateFromData(width, height, false, Image.Format.Rgba8, pixels));
    }

    public override void _Draw()
    {
        if (inkMap is null || Size.X < 80 || Size.Y < 80) return;

        screenScale = Math.Min(Size.X / Page.X, Size.Y / Page.Y);
        SetPageTransform();
        DrawPaper();
        if (cache is not null) DrawRect(Field, new Color("c5ad83"));
        DrawTextureRect(inkMap, Field, false);
        DrawRect(Field, new Color(Edge, .78f), false, 1.2f);
        DrawLinesOfLatitude();
        DrawCompass(new Vector2(360, 58));

        if (cache is { } stitched)
        {
            DrawFragments(stitched);
            return;
        }

        var start = ToPage(reference);
        var theta = Mathf.DegToRad((float)hunt.ShownBearing);
        var ray = new Vector2(Mathf.Sin(theta), -Mathf.Cos(theta));
        if (hunt.Corrected && hunt.Misprint)
        {
            var original = Mathf.DegToRad((float)hunt.InkBearing);
            DrawBearing(start, new Vector2(Mathf.Sin(original), -Mathf.Cos(original)), Edge, cancelled: true);
        }
        DrawBearing(start, ray, hunt.Corrected ? Red : BearingInk);
        DrawSites(start);

        var readout = $"{hunt.ShownBearing:000}°";
        Text(readout, new Vector2(28, 70), 36, Ui.Ink, Ui.Heading);
        Text(hunt.Corrected ? "Bearing corrected" : "Bearing from the reference",
            new Vector2(30, 91), 16, hunt.Corrected ? Red : BearingInk, Ui.Body);
        DrawReference(new Vector2(34, 462), 4.5f);
        Text("Reference", new Vector2(47, 467), 14, BearingInk, Ui.Body);
        Text(hunt.AtSea ? "Soundings omitted" : "Inland trails omitted", new Vector2(150, 467), 14, Edge, Ui.Body);
    }

    private void DrawFragments(RivalCache stitched)
    {
        var assembled = stitched.Fragments.Count == 4;
        var hasBearing = stitched.Fragments.Contains(3);
        var start = ToPage(reference);
        if (hasBearing)
        {
            var angle = Mathf.DegToRad((float)hunt.ShownBearing);
            DrawBearing(start, new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle)), BearingInk);
        }
        DrawSites(start);
        Text("A torn chart", new Vector2(27, 68), 34, Ui.Ink, Ui.Heading);
        Text($"{stitched.Fragments.Count} of 4 fragments", new Vector2(30, 91), 16, BearingInk, Ui.Body);
        for (var fragment = 0; fragment < 4; fragment++)
        {
            if (stitched.Fragments.Contains(fragment)) continue;
            var center = Field.Position + new Vector2(
                Field.Size.X * (fragment % 2 == 0 ? .25f : .75f),
                Field.Size.Y * (fragment / 2 == 0 ? .25f : .75f));
            DrawCircle(center + Vector2.Up * 11, 15, new Color(Paper, .28f), true, -1, true);
            CenteredText((fragment + 1).ToString(), center + Vector2.Up * 11, 19, LandInk, Ui.Heading);
            CenteredText("Missing fragment", center + Vector2.Down * 17, 15, LandInk, Ui.Body);
        }
        Text(assembled ? "Look for the end of the ink line" : "Blank patches show where paper is missing.",
            new Vector2(28, 468), 15, LandInk, Ui.Body);
    }

    private void SetPageTransform()
    {
        var margin = (Size - Page * screenScale) / 2;
        DrawSetTransform(margin, 0, Vector2.One * screenScale);
    }

    private void DrawPaper()
    {
        DrawColoredPolygon(Torn.Select(p => p + new Vector2(4, 5)).ToArray(), new Color(0, 0, 0, .28f));
        DrawColoredPolygon(Torn, Paper);
        DrawPolyline([.. Torn, Torn[0]], Edge, 1.5f, true);
        DrawLine(new Vector2(24, 102), new Vector2(397, 101), new Color(Edge, .42f), 1, true);
        DrawLine(new Vector2(22, 449), new Vector2(392, 448), new Color(Edge, .42f), 1, true);
    }

    private void DrawLinesOfLatitude()
    {
        var ruled = new Color(BearingInk, .17f);
        for (int j = 1; j <= 4; j++)
        {
            var offset = Vector2.Right * (Field.Size.X * j / 5);
            DrawDashedLine(Field.Position + offset, Field.Position + offset + Vector2.Down * Field.Size.Y, ruled, 1, 3);
        }
        for (int j = 1; j <= 3; j++)
        {
            var offset = Vector2.Down * (Field.Size.Y * j / 4);
            DrawDashedLine(Field.Position + offset, Field.Position + offset + Vector2.Right * Field.Size.X, ruled, 1, 3);
        }
    }

    private void DrawCompass(Vector2 center)
    {
        DrawArc(center, 24, 0, Mathf.Tau, 42, new Color(Edge, .7f), 1, true);
        for (int j = 0; j < 4; j++)
        {
            var point = Vector2.Up.Rotated(j * Mathf.Pi / 2);
            var transverse = point.Orthogonal();
            var tip = center + point * 24;
            var half = point * 6;
            DrawColoredPolygon([tip, center + half + transverse * 5, center], j == 0 ? Red : LandInk);
            DrawColoredPolygon([tip, center, center + half - transverse * 5], Paper.Lightened(.30f));
            DrawPolyline([tip, center + half + transverse * 5, center, center + half - transverse * 5, tip],
                LandInk, 1, true);
        }
        CenteredText("N", center + Vector2.Up * 33, 16, Red, Ui.Heading);
    }

    private void DrawBearing(Vector2 start, Vector2 ray, Color colour, bool cancelled = false)
    {
        var frame = Field.Grow(-12);
        var right = (ray.X > 0 ? frame.End.X - start.X : frame.Position.X - start.X);
        var bottom = (ray.Y > 0 ? frame.End.Y - start.Y : frame.Position.Y - start.Y);
        var distance = Math.Min(Math.Abs(ray.X) > .001 ? right / ray.X : float.PositiveInfinity,
            Math.Abs(ray.Y) > .001 ? bottom / ray.Y : float.PositiveInfinity);
        var tip = start + ray * distance;
        if (cancelled)
        {
            var cross = start.Lerp(tip, .78f);
            DrawLine(start + ray * 10, cross, new Color(Paper, .72f), 4, true);
            DrawDashedLine(start + ray * 10, cross, colour, 2, 6);
            var strike = ray.Orthogonal();
            DrawCircle(cross, 9, Paper, true, -1, true);
            DrawLine(cross - (strike + ray) * 4.5f, cross + (strike + ray) * 4.5f, Red, 2, true);
            DrawLine(cross - (strike - ray) * 4.5f, cross + (strike - ray) * 4.5f, Red, 2, true);
            return;
        }
        DrawLine(start, tip, new Color(Paper, .72f), 5, true);
        DrawDashedLine(start + ray * 10, tip, colour, 2, 8);
        var end = tip - ray * 10;
        var across = ray.Orthogonal() * 4;
        DrawPolyline([end + across, tip, end - across], colour, 2, true);
    }

    private void DrawSites(Vector2 start)
    {
        var marks = sites.Select(ToPage).ToArray();
        var badges = new List<Vector2>();
        for (int i = 0; i < marks.Length; i++)
        {
            var spot = marks[i];
            var fieldPoint = spot - Field.Position;
            if (!InkAt(fieldPoint.X, fieldPoint.Y)) continue;
            bool found = (hunt.Matched || hunt.Solved) && hunt.Options[i] == hunt.Mark;
            var colour = found ? Red : Ui.Ink;
            var badge = ChooseBadge(spot, marks, start, badges);
            badges.Add(badge);
            DrawLine(spot, badge, new Color(colour, .74f), 1.2f, true);
            DrawCircle(spot, 4.5f, Paper, true, -1, true);
            DrawCircle(spot, 2.8f, colour, true, -1, true);
            DrawCircle(badge, 10.5f, Paper.Lightened(.22f), true, -1, true);
            DrawCircle(badge, 10.5f, colour, false, 1.4f, true);
            CenteredText(((char)('A' + i)).ToString(), badge - new Vector2(0, 1), 15, colour, Ui.Heading);
        }

        if (cache is null || cache.Fragments.Contains(3)) DrawReference(start, 6);
    }

    private void DrawReference(Vector2 spot, float radius)
    {
        Vector2[] diamond = [spot + Vector2.Up * radius, spot + Vector2.Right * radius,
            spot + Vector2.Down * radius, spot + Vector2.Left * radius];
        DrawColoredPolygon(diamond, Paper.Lightened(.22f));
        DrawPolyline([.. diamond, diamond[0]], BearingInk, 2.3f, true);
    }

    private static Vector2 ChooseBadge(Vector2 spot, Vector2[] marks, Vector2 start, List<Vector2> badges)
    {
        var inset = Field.Grow(-13);
        Vector2 best = spot + new Vector2(18, -18);
        float bestClearance = float.NegativeInfinity;
        foreach (var ring in new[] { 20f, 35f })
        foreach (var direction in BadgeDirections)
        {
            var candidate = spot + direction.Normalized() * ring;
            if (!inset.HasPoint(candidate)) continue;
            var clearance = Math.Min(start.DistanceTo(candidate), marks.Min(m => m.DistanceTo(candidate)));
            if (badges.Count > 0) clearance = Math.Min(clearance, badges.Min(b => b.DistanceTo(candidate) - 7));
            if (clearance >= 20) return candidate;
            if (clearance <= bestClearance) continue;
            best = candidate;
            bestClearance = clearance;
        }
        return best;
    }

    // Use the actual viewport font size so small type stays sharp when the page is scaled down.
    private void Text(string text, Vector2 at, int size, Color colour, Font font, bool center = false)
    {
        var fontSize = Math.Max(10, (int)(size * screenScale));
        var offset = center ? new Vector2(-font.GetStringSize(text, fontSize: fontSize).X / 2,
            (font.GetAscent(fontSize) - font.GetDescent(fontSize)) / 2) : Vector2.Zero;
        DrawSetTransform((Size - Page * screenScale) / 2);
        DrawString(font, at * screenScale + offset, text, fontSize: fontSize, modulate: colour);
        SetPageTransform();
    }

    private void CenteredText(string text, Vector2 at, int size, Color colour, Font font) =>
        Text(text, at, size, colour, font, true);
}
