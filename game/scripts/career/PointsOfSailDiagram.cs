using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class PointsOfSailDiagram(ShipClass ship) : Control
{
    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(0, 222 * Ui.Scale);
        MouseFilter = MouseFilterEnum.Ignore;
        Resized += QueueRedraw;
    }

    public override void _Draw()
    {
        var c = new Vector2(Size.X * .5f, Size.Y * .46f);
        var radius = Math.Min(Size.X * .25f, Size.Y * .31f);
        var font = ThemeDB.FallbackFont;
        var textSize = Ui.Points(15);
        DrawArc(c, radius, 0, Mathf.Tau, 64, Ui.Faded, 1, true);
        DrawArc(c, radius * .5f, 0, Mathf.Tau, 48, Ui.Faded, 1, true);
        var curve = new Vector2[73];
        for (var i = 0; i < curve.Length; i++)
        {
            var angle = i * 5f;
            var unit = new Vector2(Mathf.Sin(Mathf.DegToRad(angle)), -Mathf.Cos(Mathf.DegToRad(angle)));
            curve[i] = c + unit * (float)Math.Clamp(ship.WindShare(Math.Min(angle, 360 - angle)), 0, 1) * radius;
        }
        DrawPolyline(curve, Ui.Green, 2, true);
        Label(c + new Vector2(0, -radius - 11), "Wind comes from here");
        Label(c + new Vector2(0, radius + textSize + 5), "Running downwind");
        Label(new Vector2(Size.X / 2, Size.Y - 4), $"{ship.Name} · outer ring = 100% of catalogue speed");

        void Label(Vector2 point, string value)
        {
            var width = font.GetStringSize(value, fontSize: textSize).X;
            DrawString(font, point - new Vector2(width / 2, 0), value, fontSize: textSize, modulate: Ui.Ink);
        }
    }
}
