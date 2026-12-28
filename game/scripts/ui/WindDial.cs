using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Something worth pointing at from the dial.</summary>
public enum DialMark { Ship, Hunter, Course, Storm }

/// <summary>
/// Shows, without numbers, where the wind comes from and how well the ship sails on each heading.
/// Up on the dial is always up on the screen.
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
        CustomMinimumSize = new Vector2(210, 210);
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
        var reach = Size.X * 0.36f;
        Vector2 At(double bearing, double distance) => middle + Vector2.Up.Rotated(Mathf.DegToRad((float)bearing - cameraYaw)) * (float)distance;

        DrawArc(middle, reach, 0, Mathf.Tau, 64, Ui.Faded, 1.5f, true);

        // Speed on every heading: a long lobe is a fast heading, and the notch is too close to the wind.
        var lobe = new Vector2[72];
        for (var i = 0; i < lobe.Length; i++)
            lobe[i] = At(i * 5, reach * Math.Max(0.02, ship.Class.WindShare(Angles.Between(i * 5, windFrom))));
        DrawColoredPolygon(lobe, new Color(Ui.Green, 0.35f));
        DrawPolyline([.. lobe, lobe[0]], Ui.Green, 2, true);
        var stalls = Enumerable.Range(0, 90).FirstOrDefault(a => ship.Class.WindShare(a) > 0);
        if (stalls > 0)
            DrawColoredPolygon([middle, .. Enumerable.Range(-2, 5).Select(i => At(windFrom + stalls * i / 2.0, reach * 1.02))], new Color(Ui.Red, 0.28f));

        // Wind arrows blow inwards. More arrows mean more wind.
        var arrows = windStrength < 0.85 ? 1 : windStrength < 1.15 ? 2 : 3;
        for (var i = 0; i < arrows; i++)
        {
            var spread = (i - (arrows - 1) / 2f) * 11;
            var tip = At(windFrom + spread, reach * 1.04);
            DrawLine(At(windFrom + spread, reach * 1.36), tip, Ui.Red, 4, true);
            DrawColoredPolygon([tip, At(windFrom + spread - 5, reach * 1.17), At(windFrom + spread + 5, reach * 1.17)], Ui.Red);
        }

        foreach (var (mark, bearing) in Marks)
        {
            var at = At(bearing, reach * (mark == DialMark.Course ? 1.0 : 1.22));
            switch (mark)
            {
                case DialMark.Course:
                    DrawColoredPolygon([at + new Vector2(0, -10), at + new Vector2(8, 0), at + new Vector2(0, 10), at + new Vector2(-8, 0)], new Color("c98a1b"));
                    DrawPolyline([at + new Vector2(0, -10), at + new Vector2(8, 0), at + new Vector2(0, 10), at + new Vector2(-8, 0), at + new Vector2(0, -10)], Ui.Ink, 1.5f, true);
                    break;
                case DialMark.Storm:
                    foreach (var puff in (Vector2[])[new(-7, 2), new(0, -4), new(7, 2), new(0, 3)]) DrawCircle(at + puff, 6, new Color("47545c"));
                    DrawPolyline([at + new Vector2(2, 5), at + new Vector2(-3, 11), at + new Vector2(2, 11), at + new Vector2(-2, 18)], new Color("c98a1b"), 2.5f, true);
                    break;
                case DialMark.Hunter:
                    DrawColoredPolygon([at + new Vector2(0, -10), at + new Vector2(9, 7), at + new Vector2(-9, 7)], Ui.Red);
                    DrawLine(at + new Vector2(0, -4), at + new Vector2(0, 2), Ui.Paper, 2);
                    DrawCircle(at + new Vector2(0, 5), 1.2f, Ui.Paper);
                    break;
                default: DrawArc(at, 4, 0, Mathf.Tau, 16, Ui.Ink, 2, true); break;
            }
        }

        if (threat is { } t) DrawCircle(At(t, reach), 7, Ui.Ink);
        var h = ship.Heading;
        DrawColoredPolygon([At(h, 26), At(h + 38, 13), At(h + 165, 17), At(h + 195, 17), At(h - 38, 13)], Ui.Ink);
        DrawLine(At(h, 26), At(h, reach), new Color(Ui.Ink, 0.6f), 2, true);
        DrawString(ThemeDB.FallbackFont, At(0, reach * 1.2) + new Vector2(-6, 6), "N", HorizontalAlignment.Center, -1, 16, Ui.Ink);
    }
}
