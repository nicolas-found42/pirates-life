using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Something worth pointing at from the dial.</summary>
public enum DialMark { Ship, Hunter, Course, Storm }

/// <summary>
/// A navigator's compass card: where the wind comes from and how well the ship sails on
/// each heading. Up on the dial is the way the camera looks. No numbers are needed.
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
        CustomMinimumSize = new Vector2(192, 192);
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
        var R = Math.Min(Size.X, Size.Y) * 0.375f;
        Vector2 At(double bearing, double distance) => middle + Vector2.Up.Rotated(Mathf.DegToRad((float)bearing - cameraYaw)) * (float)distance;

        // The card itself: aged face, ruled rings and points of the compass printed faintly beneath the ink.
        DrawCircle(middle, R, new Color("ecd7a9"));
        DrawCircle(middle, R * 0.955f, new Color("f5e7c6"));
        DrawArc(middle, R, 0, Mathf.Tau, 72, Ui.Ink, 2.4f, true);
        DrawArc(middle, R * 0.955f, 0, Mathf.Tau, 72, new Color(Ui.Ink, 0.55f), 1.0f, true);
        for (var a = 0; a < 360; a += 15)
        {
            var major = a % 90 == 0;
            DrawLine(At(a, R * (major ? 0.80 : 0.845)), At(a, R * 0.93), new Color(Ui.Ink, major ? 0.78f : 0.42f), major ? 1.8f : 1.1f, true);
        }
        for (var a = 0; a < 360; a += 45)
        {
            var tip = At(a, R * 0.72);
            var l = At(a - 5.5, R * 0.62);
            var r = At(a + 5.5, R * 0.62);
            DrawColoredPolygon([tip, l, middle], new Color(Ui.Ink, 0.09f));
            DrawColoredPolygon([tip, r, middle], new Color(Ui.Ink, 0.045f));
        }
        DrawArc(middle, R * 0.72f, 0, Mathf.Tau, 56, new Color(Ui.Ink, 0.16f), 1.0f, true);

        // Where she cannot sail: a pale red wash and hatched rim.
        var stalls = Enumerable.Range(0, 90).FirstOrDefault(a => ship.Class.WindShare(a) > 0);
        if (stalls > 0)
        {
            var wedge = new List<Vector2> { middle };
            for (var i = -2; i <= 2; i++) wedge.Add(At(windFrom + stalls * i / 2.0, R * 0.58));
            DrawColoredPolygon([.. wedge], new Color(Ui.Red, 0.16f));
            DrawArc(middle, R * 0.80f, Mathf.DegToRad((float)(windFrom - stalls - cameraYaw) - 90), Mathf.DegToRad((float)(windFrom + stalls - cameraYaw) - 90), 18, new Color(Ui.Red, 0.65f), 2.2f, true);
        }

        // Speed on every heading: a long lobe is a fast heading.
        var reach = R * 0.67f;
        var lobe = new Vector2[72];
        for (var i = 0; i < lobe.Length; i++)
            lobe[i] = At(i * 5, R * 0.22f + reach * Math.Max(0, ship.Class.WindShare(Angles.Between(i * 5, windFrom))));
        DrawColoredPolygon(lobe, new Color(Ui.Sea, 0.24f));
        DrawPolyline([.. lobe, lobe[0]], new Color(Ui.Sea, 0.92f), 1.9f, true);

        // Wind blows inwards from its quarter. More arrows mean more wind.
        var arrows = windStrength < 0.85 ? 1 : windStrength < 1.15 ? 2 : 3;
        for (var i = 0; i < arrows; i++)
        {
            var spread = (i - (arrows - 1) / 2f) * 16;
            var start = At(windFrom + spread, R * 1.24);
            var tip = At(windFrom + spread, R * 0.935);
            var dir = (tip - start).Normalized();
            var side = dir.Orthogonal();
            DrawLine(start, tip, Ui.Red, 3.4f, true);
            DrawColoredPolygon([tip + dir * 3, tip - dir * 10 + side * 6.2f, tip - dir * 10 - side * 6.2f, tip - dir * 4], Ui.Red);
            DrawLine(start + dir * 4 - side * 2.7f, start + dir * 4 + side * 2.7f, new Color("f3dfb5"), 1.1f, true);
        }

        // Marks around the rim: course, storm, hunters and nearby sail.
        foreach (var (mark, bearing) in Marks)
        {
            var at = At(bearing, R * (mark == DialMark.Course ? 0.985 : 1.10));
            switch (mark)
            {
                case DialMark.Course:
                    DrawColoredPolygon([at + new Vector2(0, -10), at + new Vector2(8.5f, 0), at + new Vector2(0, 10), at + new Vector2(-8.5f, 0)], new Color("dfae45"));
                    DrawPolyline([at + new Vector2(0, -10), at + new Vector2(8.5f, 0), at + new Vector2(0, 10), at + new Vector2(-8.5f, 0), at + new Vector2(0, -10)], Ui.Ink, 1.5f, true);
                    break;
                case DialMark.Storm:
                    foreach (var puff in (Vector2[])[new(-7, 1), new(0, -4), new(7, 1), new(0, 3)]) DrawCircle(at + puff, 5.5f, new Color("47545c"));
                    DrawPolyline([at + new Vector2(2, 5), at + new Vector2(-3, 11), at + new Vector2(2, 11), at + new Vector2(-2, 18)], new Color("c58a1f"), 2.4f, true);
                    break;
                case DialMark.Hunter:
                    DrawColoredPolygon([at + new Vector2(0, -9), at + new Vector2(8, 6), at + new Vector2(-8, 6)], Ui.Red);
                    DrawLine(at + new Vector2(0, -3), at + new Vector2(0, 1.5f), Ui.PaperLight, 1.8f);
                    DrawCircle(at + new Vector2(0, 4), 1.2f, Ui.PaperLight);
                    break;
                default:
                    DrawCircle(at, 4.2f, Ui.PaperLight);
                    DrawArc(at, 4.2f, 0, Mathf.Tau, 16, Ui.Ink, 1.8f, true);
                    break;
            }
        }
        if (threat is { } t) DrawArc(At(t, R * 0.93), 9, 0, Mathf.Tau, 24, Ui.Ink, 2.0f, true);

        // The ship at the centre, pointing along her heading.
        var h = ship.Heading - cameraYaw;
        Vector2 OnShip(float forward, float side)
        {
            var f = Vector2.Up.Rotated(Mathf.DegToRad((float)h));
            var s = f.Orthogonal();
            return middle + f * forward + s * side;
        }
        DrawLine(middle, OnShip(62, 0), new Color(Ui.Ink, 0.42f), 1.8f, true);
        // A small paper sail and dark hull read at a glance.
        DrawColoredPolygon([OnShip(1, 0), OnShip(-3, 10), OnShip(-17, 0)], new Color("f8edcf"));
        DrawPolyline([OnShip(1, 0), OnShip(-3, 10), OnShip(-17, 0), OnShip(1, 0)], Ui.Ink, 1.5f, true);
        DrawColoredPolygon([OnShip(22, 0), OnShip(4, 8), OnShip(-18, 5), OnShip(-14, 0), OnShip(-18, -5), OnShip(4, -8)], Ui.Ink);
        DrawArc(middle, 24, 0, Mathf.Tau, 28, new Color(Ui.Red, 0.72f), 1.5f, true);
        DrawCircle(middle, 2.4f, new Color("dfae45"));
    }
}
