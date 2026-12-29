using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Something worth pointing at from the dial.</summary>
public enum DialMark { Ship, Hunter, Course, Storm }

/// <summary>
/// A museum-grade 18th-century gimbaled brass ship's binnacle: CADCraft 72-knurl 4-lug
/// bezel, MaterialCraft antique brass, PhotoCraft bevels &amp; screws, EffectCraft convex
/// watch glass, rotating 32-point Blaeu mariner's card, speed polar envelope, no-go wedge,
/// finely detailed ship miniature, and collision-free feathered wind arrows &amp; horizon marks.
/// </summary>
public partial class WindDial : Control
{
    private Ship? ship;
    private double windFrom, windStrength;
    private float cameraYaw;
    private double? threat;

    public IReadOnlyList<(DialMark Mark, double Bearing)> Marks { get; set; } = [];

    public WindDial()
    {
        CustomMinimumSize = new Vector2(214, 214);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void Show(Ship shown, double from, double strength, float yaw, double? threatBearing = null)
    {
        threat = threatBearing;
        (ship, windFrom, windStrength, cameraYaw) = (shown, from, strength, yaw);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (ship is null) return;
        var middle = Size / 2;
        var half = Math.Min(Size.X, Size.Y) * 0.5f;
        // Bezel fills 86% of control, leaving crisp breathing room for feathered inward wind arrows
        var bezelR = half * 0.86f;
        // Exact ratios matching CADCraft -128..128 mm window (crystal opening R=78, chapter R=93, outer ring R=112)
        var cardR = bezelR * (78.5f / 128.0f);
        var chapterR = bezelR * (93.0f / 128.0f);
        var outerR = bezelR * (112.0f / 128.0f);

        Vector2 At(double bearing, double distance) =>
            middle + Vector2.Up.Rotated(Mathf.DegToRad((float)bearing - cameraYaw)) * (float)distance;

        // 1. Rotating 32-point Blaeu aged-ivory mariner's compass card (tracks world North smoothly!)
        DrawSetTransform(middle, -Mathf.DegToRad(cameraYaw), Vector2.One);
        DrawTextureRect(Art.Picture("ui/compass_card.png"), new Rect2(-cardR - 1f, -cardR - 1f, (cardR + 1f) * 2f, (cardR + 1f) * 2f), false);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        // 2. No-go zone (in irons): vermilion watercolor wash + double hatched boundary
        var stalls = Enumerable.Range(0, 90).FirstOrDefault(a => ship.Class.WindShare(a) > 0);
        if (stalls > 0)
        {
            var wedge = new List<Vector2> { middle };
            for (var i = -5; i <= 5; i++) wedge.Add(At(windFrom + stalls * i / 5.0, cardR * 0.89));
            DrawColoredPolygon([.. wedge], new Color(Ui.Red, 0.16f));
            var a0 = Mathf.DegToRad((float)(windFrom - stalls - cameraYaw) - 90);
            var a1 = Mathf.DegToRad((float)(windFrom + stalls - cameraYaw) - 90);
            DrawArc(middle, cardR * 0.89f, a0, a1, 22, new Color(Ui.Red, 0.72f), 1.9f, true);
            DrawLine(middle, At(windFrom - stalls, cardR * 0.89), new Color(Ui.Red, 0.42f), 1.1f, true);
            DrawLine(middle, At(windFrom + stalls, cardR * 0.89), new Color(Ui.Red, 0.42f), 1.1f, true);
        }

        // 3. Speed polar envelope on every heading (chart-teal watercolor wash + crisp double ink/teal contour)
        var reach = cardR * 0.68f;
        var lobe = new Vector2[72];
        for (var i = 0; i < lobe.Length; i++)
            lobe[i] = At(i * 5, cardR * 0.17f + reach * Math.Max(0, ship.Class.WindShare(Angles.Between(i * 5, windFrom))));
        DrawColoredPolygon(lobe, new Color(Ui.Sea, 0.22f));
        DrawPolyline([.. lobe, lobe[0]], new Color(Ui.Ink, 0.35f), 2.8f, true);
        DrawPolyline([.. lobe, lobe[0]], new Color(Ui.Sea, 0.94f), 1.7f, true);

        // 4. Finely detailed miniature 17th-century sailing vessel at the centre
        var h = ship.Heading - cameraYaw;
        Vector2 OnShip(float forward, float side)
        {
            var f = Vector2.Up.Rotated(Mathf.DegToRad((float)h));
            var s = f.Orthogonal();
            return middle + f * forward + s * side;
        }
        // Subtle heading lubber line extending to compass rim
        DrawLine(middle, OnShip(cardR * 0.91f, 0), new Color(Ui.Ink, 0.52f), 1.35f, true);
        // Bowsprit spar
        DrawLine(OnShip(15, 0), OnShip(23.5f, 0), new Color("4a2c16"), 1.6f, true);
        // Dark oak hull with lighter inner deck & gilded stern transom
        DrawColoredPolygon([OnShip(17.5f, 0), OnShip(4, 6.8f), OnShip(-14, 4.6f), OnShip(-16, 0), OnShip(-14, -4.6f), OnShip(4, -6.8f)], Ui.Ink);
        DrawColoredPolygon([OnShip(14.5f, 0), OnShip(3.5f, 4.8f), OnShip(-12.5f, 3.2f), OnShip(-12.5f, -3.2f), OnShip(3.5f, -4.8f)], new Color("8c5d36"));
        // Billowing cream canvas foresail & mainsail with yardarms & shaded fold
        DrawColoredPolygon([OnShip(10, 0), OnShip(7, 9.0f), OnShip(-1, 5.5f), OnShip(-2, -6.5f), OnShip(7, -8.5f)], new Color("faf1dc"));
        DrawPolyline([OnShip(7, -8.5f), OnShip(10, 0), OnShip(7, 9.0f)], Ui.Ink, 1.25f, true);
        DrawLine(OnShip(6.5f, -9.2f), OnShip(6.5f, 9.2f), new Color("4a2c16"), 1.5f, true);
        DrawColoredPolygon([OnShip(-2, 0), OnShip(-5, 10.2f), OnShip(-13.5f, 2.5f), OnShip(-12.5f, -5.5f), OnShip(-5, -9.2f)], new Color("fbf4e4"));
        DrawPolyline([OnShip(-5, -9.2f), OnShip(-2, 0), OnShip(-5, 10.2f)], Ui.Ink, 1.25f, true);
        DrawLine(OnShip(-5.2f, -10.5f), OnShip(-5.2f, 10.5f), new Color("4a2c16"), 1.6f, true);
        // Gilded brass gimbal center boss
        DrawCircle(middle, 3.1f, new Color("dfb864"));
        DrawArc(middle, 3.1f, 0, Mathf.Tau, 16, Ui.Ink, 1.1f, true);
        DrawCircle(middle, 1.1f, Ui.Red);

        // 5. EffectCraft convex optical watch glass & CADCraft/PhotoCraft 72-knurl 4-lug brass binnacle bezel
        var bezelRect = new Rect2(middle - new Vector2(bezelR, bezelR), new Vector2(bezelR * 2f, bezelR * 2f));
        DrawTextureRect(Art.Picture("ui/binnacle_glass.png"), bezelRect, false);
        DrawTextureRect(Art.Picture("ui/binnacle_bezel.png"), bezelRect, false);

        // 6. Feathered cartographic red wind arrows from outside the brass bezel
        var arrows = windStrength < 0.85 ? 1 : windStrength < 1.15 ? 2 : 3;
        for (var i = 0; i < arrows; i++)
        {
            var spread = (i - (arrows - 1) / 2f) * 14.0;
            var start = At(windFrom + spread, bezelR * 1.14);
            var tip = At(windFrom + spread, chapterR * 1.00);
            var dir = (tip - start).Normalized();
            var side = dir.Orthogonal();
            // Dark shadow outline + crimson shaft + barbed head + twin gold fletching feathers
            DrawLine(start, tip, new Color(Ui.Ink, 0.72f), 4.2f, true);
            DrawLine(start, tip, Ui.Red, 2.5f, true);
            DrawColoredPolygon([tip + dir * 3.0f, tip - dir * 8.8f + side * 5.2f, tip - dir * 4.2f, tip - dir * 8.8f - side * 5.2f], Ui.Red);
            DrawPolyline([tip + dir * 3.0f, tip - dir * 8.8f + side * 5.2f, tip - dir * 4.2f, tip - dir * 8.8f - side * 5.2f, tip + dir * 3.0f], Ui.Ink, 0.9f, true);
            for (var f = 1; f <= 2; f++)
            {
                var fp = start + dir * (f * 3.8f);
                DrawLine(fp, fp - dir * 3.2f + side * 3.8f, new Color("f3dca0"), 1.3f, true);
                DrawLine(fp, fp - dir * 3.2f - side * 3.8f, new Color("f3dca0"), 1.3f, true);
            }
        }

        // 7. Horizon markers around the rim (collision-separated from wind arrows!)
        foreach (var (mark, bearing) in Marks)
        {
            var nearWind = Angles.Between(bearing, windFrom) < 22.0;
            var radius = mark switch
            {
                DialMark.Course => chapterR * 0.98,
                DialMark.Storm => nearWind ? cardR * 0.80 : outerR * 1.08,
                DialMark.Hunter => nearWind ? chapterR * 0.92 : outerR * 1.08,
                _ => nearWind ? chapterR * 0.94 : outerR * 1.06,
            };
            var at = At(bearing, radius);
            switch (mark)
            {
                case DialMark.Course:
                    // Faceted gilded antique-brass course diamond
                    DrawColoredPolygon([at + new Vector2(0, -9.2f), at + new Vector2(7.2f, 0), at + new Vector2(0, 9.2f), at + new Vector2(-7.2f, 0)], new Color("dfb864"));
                    DrawColoredPolygon([at + new Vector2(0, -9.2f), at + new Vector2(7.2f, 0), at], new Color("f6e4ad"));
                    DrawColoredPolygon([at + new Vector2(0, 9.2f), at + new Vector2(7.2f, 0), at], new Color("966820"));
                    DrawPolyline([at + new Vector2(0, -9.2f), at + new Vector2(7.2f, 0), at + new Vector2(0, 9.2f), at + new Vector2(-7.2f, 0), at + new Vector2(0, -9.2f)], Ui.Ink, 1.35f, true);
                    break;
                case DialMark.Storm:
                    foreach (var puff in (Vector2[])[new(-5.8f, 1), new(0, -3.8f), new(5.8f, 1), new(0, 2.5f)]) DrawCircle(at + puff, 6.2f, new Color(Ui.PaperLight, 0.92f));
                    foreach (var puff in (Vector2[])[new(-5.8f, 1), new(0, -3.8f), new(5.8f, 1), new(0, 2.5f)]) DrawCircle(at + puff, 4.7f, new Color("384650"));
                    DrawCircle(at + new Vector2(-1.5f, -4.5f), 2.5f, new Color("697984"));
                    DrawPolyline([at + new Vector2(1.5f, 4), at + new Vector2(-2.5f, 9.2f), at + new Vector2(1.5f, 9.2f), at + new Vector2(-1.5f, 15.0f)], Ui.PaperLight, 3.8f, true);
                    DrawPolyline([at + new Vector2(1.5f, 4), at + new Vector2(-2.5f, 9.2f), at + new Vector2(1.5f, 9.2f), at + new Vector2(-1.5f, 15.0f)], new Color("d69a28"), 2.1f, true);
                    break;
                case DialMark.Hunter:
                    DrawColoredPolygon([at + new Vector2(0, -8.2f), at + new Vector2(7.0f, 5.5f), at + new Vector2(-7.0f, 5.5f)], Ui.Red);
                    DrawPolyline([at + new Vector2(0, -8.2f), at + new Vector2(7.0f, 5.5f), at + new Vector2(-7.0f, 5.5f), at + new Vector2(0, -8.2f)], Ui.Ink, 1.25f, true);
                    DrawCircle(at + new Vector2(0, 0.5f), 1.6f, Ui.PaperLight);
                    break;
                default:
                    DrawCircle(at, 4.2f, Ui.PaperLight);
                    DrawArc(at, 4.2f, 0, Mathf.Tau, 16, Ui.Ink, 1.6f, true);
                    DrawCircle(at, 1.4f, Ui.Gold);
                    break;
            }
        }
        // Brass-and-crimson spyglass target reticle on the active opponent
        if (threat is { } t)
        {
            var tp = At(t, chapterR * 0.96);
            DrawArc(tp, 8.2f, 0, Mathf.Tau, 24, new Color(Ui.Ink, 0.65f), 3.0f, true);
            DrawArc(tp, 8.2f, 0, Mathf.Tau, 24, Ui.Red, 1.8f, true);
            for (var k = 0; k < 4; k++)
            {
                var d = Vector2.Right.Rotated(k * Mathf.Pi * 0.5f);
                DrawLine(tp + d * 5.2f, tp + d * 10.6f, Ui.Red, 1.4f, true);
            }
        }
    }
}
