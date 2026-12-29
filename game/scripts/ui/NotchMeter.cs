using Godot;

namespace OnTheAccount.Game;

/// <summary>
/// Hand-engraved faceted antique-gold diamond notch meter mounted on a double brass rail,
/// used for Options audio &amp; display calibration.
/// </summary>
public partial class NotchMeter : Control
{
    private readonly int filled, total;

    public NotchMeter(int filled, int total)
    {
        this.filled = Math.Clamp(filled, 0, total);
        this.total = Math.Max(1, total);
        MouseFilter = MouseFilterEnum.Ignore;
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        CustomMinimumSize = new Vector2(Math.Max(164f, total * 15f) * Ui.Scale, 22f * Ui.Scale);
    }

    public override void _Draw()
    {
        var cy = Size.Y * 0.5f;
        var r = Math.Clamp(Size.Y * 0.30f, 4.2f, 6.8f);
        var pad = r + 5f;
        var span = Math.Max(1f, Size.X - pad * 2f);
        var step = total > 1 ? span / (total - 1) : 0f;

        // Engraved double brass mounting rail with subtle vertical end stops
        DrawLine(new Vector2(pad - 3f, cy - 1.0f), new Vector2(Size.X - pad + 3f, cy - 1.0f), new Color(Ui.Ink, 0.24f), 1.0f, true);
        DrawLine(new Vector2(pad - 3f, cy + 1.0f), new Vector2(Size.X - pad + 3f, cy + 1.0f), new Color(Ui.Gold, 0.36f), 0.9f, true);
        DrawLine(new Vector2(pad - 3f, cy - 3.5f), new Vector2(pad - 3f, cy + 3.5f), new Color(Ui.Ink, 0.42f), 1.2f, true);
        DrawLine(new Vector2(Size.X - pad + 3f, cy - 3.5f), new Vector2(Size.X - pad + 3f, cy + 3.5f), new Color(Ui.Ink, 0.42f), 1.2f, true);

        for (var i = 0; i < total; i++)
        {
            var cx = pad + i * step;
            var at = new Vector2(cx, cy);
            var rx = r * 0.84f;
            var ry = r * 1.12f;
            var top = at + new Vector2(0, -ry);
            var right = at + new Vector2(rx, 0);
            var bot = at + new Vector2(0, ry);
            var left = at + new Vector2(-rx, 0);

            if (i < filled)
            {
                // 4-facet chiseled antique-gold pyramid stud
                DrawColoredPolygon([top, left, at], new Color("f4dfa2")); // bright top-left sunlit facet
                DrawColoredPolygon([top, right, at], new Color("cf9e42")); // warm gold top-right
                DrawColoredPolygon([left, bot, at], new Color("a77624")); // antique brass lower-left
                DrawColoredPolygon([right, bot, at], new Color("6e4a14")); // deep bronze shadow facet
                DrawPolyline([top, right, bot, left, top], new Color(Ui.Ink, 0.86f), 1.15f, true);
                DrawCircle(at + new Vector2(-rx * 0.14f, -ry * 0.18f), Math.Max(0.9f, r * 0.18f), new Color(Ui.PaperLight, 0.85f));
            }
            else
            {
                // Recessed engraved socket on ivory stock
                DrawColoredPolygon([top, right, bot, left], new Color("e7d6b2"));
                DrawColoredPolygon([top, left, at], new Color(Ui.Ink, 0.11f));
                DrawPolyline([top, right, bot, left, top], new Color(Ui.Ink, 0.44f), 1.0f, true);
            }
        }
    }
}
