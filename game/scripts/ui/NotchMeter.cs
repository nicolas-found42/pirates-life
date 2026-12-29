using Godot;

namespace OnTheAccount.Game;

/// <summary>
/// Hand-engraved graduated lozenge meter for Options audio & brightness levels.
/// Replaces raw Unicode diamond strings (♦♦♦◊◊◊).
/// </summary>
public partial class NotchMeter : Control
{
    private int filled, total;

    public NotchMeter(int filled, int total)
    {
        this.filled = Math.Clamp(filled, 0, total);
        this.total = Math.Max(1, total);
        MouseFilter = MouseFilterEnum.Ignore;
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        CustomMinimumSize = new Vector2(Math.Max(156f, total * 14f) * Ui.Scale, 20f * Ui.Scale);
    }

    public override void _Draw()
    {
        var cy = Size.Y * 0.5f;
        var r = Math.Clamp(Size.Y * 0.26f, 3.6f, 6.0f);
        var pad = r + 4f;
        var span = Math.Max(1f, Size.X - pad * 2f);
        var step = total > 1 ? span / (total - 1) : 0f;

        // Faint ruled engraving guideline connecting all notches
        DrawLine(new Vector2(pad, cy), new Vector2(Size.X - pad, cy), new Color(Ui.Ink, 0.20f), 1.0f, true);

        for (var i = 0; i < total; i++)
        {
            var cx = pad + i * step;
            var at = new Vector2(cx, cy);
            var rx = r * 0.85f;
            var ry = r * 1.10f;
            Vector2[] pts = [at + new Vector2(0, -ry), at + new Vector2(rx, 0), at + new Vector2(0, ry), at + new Vector2(-rx, 0)];
            if (i < filled)
            {
                DrawColoredPolygon(pts, Ui.Gold);
                DrawPolyline([.. pts, pts[0]], new Color(Ui.Ink, 0.78f), 1.15f, true);
                DrawCircle(at + new Vector2(-rx * 0.15f, -ry * 0.15f), Math.Max(1.0f, r * 0.22f), new Color(Ui.PaperLight, 0.72f));
            }
            else
            {
                DrawColoredPolygon(pts, Ui.PaperLight);
                DrawPolyline([.. pts, pts[0]], new Color(Ui.Ink, 0.36f), 1.0f, true);
            }
        }
    }
}
