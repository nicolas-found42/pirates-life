using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Something worth pointing at from the dial.</summary>
public enum DialMark { Ship, Hunter, Course, Storm }

/// <summary>
/// A navigator's brass binnacle compass: CADCraft precision bezel, MaterialCraft antique brass,
/// EffectCraft domed watch glass, ivory mariner's card, speed polar envelope, no-go wedge,
/// and collision-free wind arrows and horizon markers. Up on the dial is the way the camera looks.
/// </summary>
public partial class WindDial : Control
{
    private Ship? ship;
    private double windFrom, windStrength;
    private float cameraYaw;
    private double? threat;

    /// <summary>What else lies around: a letter or shape for each, so none depends on its colour.</summary>
    public IReadOnlyList<(DialMark Mark, double Bearing)> Marks { get; set; } = [];

    public WindDial()
    {
        CustomMinimumSize = new Vector2(204, 204);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <param name="threatBearing">Bearing of the nearest opponent, marked on the rim.</param>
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
        // Bezel fills 86% of control, leaving crisp outer margin for inward wind arrows & outer bearings.
        var bezelR = half * 0.84f;
        // Inside CADCraft bezel (inner crystal opening R=82 out of 122mm window -> 0.672 * bezelR)
        var cardR = bezelR * (82.0f / 122.0f);
        var chapterR = bezelR * (92.0f / 122.0f);

        Vector2 At(double bearing, double distance) =>
            middle + Vector2.Up.Rotated(Mathf.DegToRad((float)bearing - cameraYaw)) * (float)distance;

        // 1. Aged ivory compass card ground
        DrawCircle(middle, cardR + 2f, new Color("efe2c2"));
        DrawCircle(middle, cardR * 0.94f, new Color("f7edd7"));
        // Subtle recessed inner ring under the glass rim
        DrawArc(middle, cardR * 0.72f, 0, Mathf.Tau, 56, new Color(Ui.Ink, 0.14f), 0.9f, true);
        DrawArc(middle, cardR * 0.44f, 0, Mathf.Tau, 48, new Color(Ui.Ink, 0.10f), 0.8f, true);

        // Faint Blaeu-style rhumb compass star printed on the ivory card (rotates with world North!)
        for (var a = 0; a < 360; a += 45)
        {
            var major = a % 90 == 0;
            var tip = At(a, cardR * (major ? 0.88 : 0.68));
            var l = At(a - (major ? 7.5 : 5.5), cardR * 0.20);
            var r = At(a + (major ? 7.5 : 5.5), cardR * 0.20);
            var dark = a == 0 ? new Color(Ui.Red, 0.24f) : new Color(Ui.Ink, major ? 0.14f : 0.085f);
            var lit = a == 0 ? new Color(Ui.Red, 0.12f) : new Color(Ui.Gold, major ? 0.13f : 0.06f);
            DrawColoredPolygon([tip, l, middle], dark);
            DrawColoredPolygon([tip, r, middle], lit);
        }

        // 2. No-go zone (in irons): delicate vermilion wash & hatched boundary
        var stalls = Enumerable.Range(0, 90).FirstOrDefault(a => ship.Class.WindShare(a) > 0);
        if (stalls > 0)
        {
            var wedge = new List<Vector2> { middle };
            for (var i = -4; i <= 4; i++) wedge.Add(At(windFrom + stalls * i / 4.0, cardR * 0.86));
            DrawColoredPolygon([.. wedge], new Color(Ui.Red, 0.15f));
            var a0 = Mathf.DegToRad((float)(windFrom - stalls - cameraYaw) - 90);
            var a1 = Mathf.DegToRad((float)(windFrom + stalls - cameraYaw) - 90);
            DrawArc(middle, cardR * 0.86f, a0, a1, 20, new Color(Ui.Red, 0.68f), 1.8f, true);
        }

        // 3. Speed polar envelope on every heading (deep sea-teal watercolor wash + crisp ink/teal line)
        var reach = cardR * 0.68f;
        var lobe = new Vector2[72];
        for (var i = 0; i < lobe.Length; i++)
            lobe[i] = At(i * 5, cardR * 0.18f + reach * Math.Max(0, ship.Class.WindShare(Angles.Between(i * 5, windFrom))));
        DrawColoredPolygon(lobe, new Color(Ui.Sea, 0.22f));
        DrawPolyline([.. lobe, lobe[0]], new Color(Ui.Sea, 0.92f), 1.8f, true);

        // 4. Ship silhouette at the centre, pointing along her heading
        var h = ship.Heading - cameraYaw;
        Vector2 OnShip(float forward, float side)
        {
            var f = Vector2.Up.Rotated(Mathf.DegToRad((float)h));
            var s = f.Orthogonal();
            return middle + f * forward + s * side;
        }
        DrawLine(middle, OnShip(cardR * 0.88f, 0), new Color(Ui.Ink, 0.45f), 1.4f, true);
        // Cream billowed sail + dark iron-gall hull
        DrawColoredPolygon([OnShip(2, 0), OnShip(-2, 9.5f), OnShip(-15, 0)], new Color("fbf3e2"));
        DrawPolyline([OnShip(2, 0), OnShip(-2, 9.5f), OnShip(-15, 0), OnShip(2, 0)], Ui.Ink, 1.3f, true);
        DrawColoredPolygon([OnShip(18, 0), OnShip(3, 6.5f), OnShip(-15, 4.2f), OnShip(-11, 0), OnShip(-15, -4.2f), OnShip(3, -6.5f)], Ui.Ink);
        DrawCircle(middle, 2.5f, new Color("dfae45"));
        DrawArc(middle, 2.5f, 0, Mathf.Tau, 16, Ui.Ink, 1.0f, true);

        // 5. CADCraft + MaterialCraft + PhotoCraft brass binnacle bezel & EffectCraft domed glass sheen
        var bezelRect = new Rect2(middle - new Vector2(bezelR, bezelR), new Vector2(bezelR * 2f, bezelR * 2f));
        DrawTextureRect(Art.Picture("ui/binnacle_glass.png"), bezelRect, false);
        DrawTextureRect(Art.Picture("ui/binnacle_bezel.png"), bezelRect, false);

        // 6. Inward wind arrows from outside the brass rim (cleanly clear of the inner compass face)
        var arrows = windStrength < 0.85 ? 1 : windStrength < 1.15 ? 2 : 3;
        for (var i = 0; i < arrows; i++)
        {
            var spread = (i - (arrows - 1) / 2f) * 14.0;
            var start = At(windFrom + spread, bezelR * 1.14);
            var tip = At(windFrom + spread, chapterR * 1.02);
            var dir = (tip - start).Normalized();
            var side = dir.Orthogonal();
            DrawLine(start, tip, Ui.Red, 2.8f, true);
            DrawColoredPolygon([tip + dir * 2.5f, tip - dir * 8.5f + side * 5.0f, tip - dir * 8.5f - side * 5.0f, tip - dir * 3.5f], Ui.Red);
            DrawLine(start + dir * 3.5f - side * 2.2f, start + dir * 3.5f + side * 2.2f, new Color("f7ecd4"), 1.0f, true);
        }

        // 7. Horizon markers around the rim (collision-separated from wind arrows so storms never overlap arrows!)
        foreach (var (mark, bearing) in Marks)
        {
            var nearWind = Angles.Between(bearing, windFrom) < 22.0;
            var radius = mark switch
            {
                DialMark.Course => chapterR * 0.94,
                DialMark.Storm => nearWind ? bezelR * 0.64 : bezelR * 1.04,
                DialMark.Hunter => nearWind ? chapterR * 0.88 : bezelR * 1.03,
                _ => nearWind ? chapterR * 0.90 : bezelR * 1.01,
            };
            var at = At(bearing, radius);
            switch (mark)
            {
                case DialMark.Course:
                    DrawColoredPolygon([at + new Vector2(0, -8.5f), at + new Vector2(7f, 0), at + new Vector2(0, 8.5f), at + new Vector2(-7f, 0)], new Color("dfae45"));
                    DrawPolyline([at + new Vector2(0, -8.5f), at + new Vector2(7f, 0), at + new Vector2(0, 8.5f), at + new Vector2(-7f, 0), at + new Vector2(0, -8.5f)], Ui.Ink, 1.4f, true);
                    break;
                case DialMark.Storm:
                    foreach (var puff in (Vector2[])[new(-5.5f, 1), new(0, -3.5f), new(5.5f, 1), new(0, 2.5f)]) DrawCircle(at + puff, 5.8f, new Color(Ui.PaperLight, 0.90f));
                    foreach (var puff in (Vector2[])[new(-5.5f, 1), new(0, -3.5f), new(5.5f, 1), new(0, 2.5f)]) DrawCircle(at + puff, 4.5f, new Color("3f4d57"));
                    DrawPolyline([at + new Vector2(1.5f, 4), at + new Vector2(-2.5f, 9), at + new Vector2(1.5f, 9), at + new Vector2(-1.5f, 14.5f)], Ui.PaperLight, 3.6f, true);
                    DrawPolyline([at + new Vector2(1.5f, 4), at + new Vector2(-2.5f, 9), at + new Vector2(1.5f, 9), at + new Vector2(-1.5f, 14.5f)], new Color("c98b1e"), 2.0f, true);
                    break;
                case DialMark.Hunter:
                    DrawColoredPolygon([at + new Vector2(0, -7.5f), at + new Vector2(6.5f, 5), at + new Vector2(-6.5f, 5)], Ui.Red);
                    DrawPolyline([at + new Vector2(0, -7.5f), at + new Vector2(6.5f, 5), at + new Vector2(-6.5f, 5), at + new Vector2(0, -7.5f)], Ui.Ink, 1.1f, true);
                    break;
                default:
                    DrawCircle(at, 3.6f, Ui.PaperLight);
                    DrawArc(at, 3.6f, 0, Mathf.Tau, 16, Ui.Ink, 1.5f, true);
                    break;
            }
        }
        if (threat is { } t) DrawArc(At(t, chapterR * 0.93), 7.5f, 0, Mathf.Tau, 24, Ui.Red, 2.0f, true);
    }
}
