using Godot;

namespace OnTheAccount.Game;

/// <summary>
/// A hand-engraved copperplate sight-glass tally meter: chased brass end-caps,
/// recessed parchment trough, hand-tinted watercolor/gouache bar with diagonal
/// copperplate crosshatching, fine 10% + bold 25%/50%/75% graduation ticks, and
/// a gilded brass midpoint diamond.
/// </summary>
public partial class EngravedGauge : Control
{
    private double value;
    private Color fill = Ui.Green;

    public double Value
    {
        get => value;
        set
        {
            var clamped = Math.Clamp(value, 0.0, 1.0);
            if (Math.Abs(clamped - this.value) < 0.0005) return;
            this.value = clamped;
            QueueRedraw();
        }
    }

    public Color FillColor
    {
        get => fill;
        set
        {
            if (fill == value) return;
            fill = value;
            QueueRedraw();
        }
    }

    public EngravedGauge(float width = 176f, float height = 14f, Color? fillColor = null)
    {
        fill = fillColor ?? Ui.Green;
        MouseFilter = MouseFilterEnum.Ignore;
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        CustomMinimumSize = new Vector2(width, height);
    }

    public override void _Draw()
    {
        var w = Size.X;
        var h = Size.Y;
        if (w < 14 || h < 5) return;

        var capW = 3.5f;
        var x0 = capW;
        var innerW = w - capW * 2f;
        var trough = new Rect2(x0, 1f, innerW, h - 2f);

        // Warm sunken ivory sight-glass trough with realistic top inset shadow & bottom rim gleam
        DrawRect(trough, new Color("e9dab7", 0.72f));
        DrawRect(new Rect2(x0, 1f, innerW, Math.Max(2f, h * 0.24f)), new Color(Ui.Ink, 0.13f));
        DrawLine(new Vector2(x0 + 1f, h - 1.5f), new Vector2(x0 + innerW - 1f, h - 1.5f), new Color(Ui.PaperLight, 0.75f), 1.0f);

        // Hand-tinted watercolor pigment fill with copperplate crosshatching & specular upper glaze
        var fillW = (float)((innerW - 2.0) * value);
        if (fillW > 0.5f)
        {
            var fx = x0 + 1f;
            var fy = 2f;
            var fh = h - 4f;
            DrawRect(new Rect2(fx, fy, fillW, fh), fill);
            // Warm sunlit glass-tube highlight strip along upper 32%
            DrawRect(new Rect2(fx, fy, fillW, Math.Max(1.5f, fh * 0.32f)), new Color(Ui.PaperLight, 0.28f));
            // Subtle deeper pigment settling along bottom 26%
            DrawRect(new Rect2(fx, fy + fh * 0.74f, fillW, fh * 0.26f), new Color(Ui.Ink, 0.22f));
            // Fine diagonal copperplate engraving hatch lines inside the filled wash
            var hatchCol = new Color(Ui.Ink, 0.13f);
            for (var hx = -fh; hx < fillW + fh; hx += 6.5f)
            {
                var p0x = Math.Clamp(fx + hx, fx, fx + fillW);
                var p1x = Math.Clamp(fx + hx + fh * 0.65f, fx, fx + fillW);
                if (p1x - p0x < 0.8f) continue;
                var t0 = (p0x - (fx + hx)) / Math.Max(0.1f, fh * 0.65f);
                var t1 = (p1x - (fx + hx)) / Math.Max(0.1f, fh * 0.65f);
                DrawLine(new Vector2(p0x, fy + fh * (1f - t0)), new Vector2(p1x, fy + fh * (1f - t1)), hatchCol, 0.9f, true);
            }
            // Gilded brass meniscus cap at live edge
            if (value < 0.995)
            {
                DrawLine(new Vector2(fx + fillW, 1.5f), new Vector2(fx + fillW, h - 1.5f), new Color("f3dca0"), 1.6f);
                DrawLine(new Vector2(fx + fillW + 1.0f, 1.5f), new Vector2(fx + fillW + 1.0f, h - 1.5f), new Color(Ui.Ink, 0.70f), 1.1f);
            }
        }

        // Fine 10% micro-ticks + bold 25%, 50%, 75% engraved brass/ink graduations
        for (var i = 1; i < 10; i++)
        {
            var frac = i * 0.1f;
            var tx = x0 + 1f + (innerW - 2f) * frac;
            var isHalf = i == 5;
            var tickH = isHalf ? h * 0.34f : h * 0.18f;
            var col = new Color(Ui.Ink, isHalf ? 0.48f : 0.20f);
            DrawLine(new Vector2(tx, 1.5f), new Vector2(tx, 1.5f + tickH), col, 0.95f);
            DrawLine(new Vector2(tx, h - 1.5f - tickH), new Vector2(tx, h - 1.5f), col, 0.95f);
        }
        foreach (var frac in new[] { 0.25f, 0.75f })
        {
            var tx = x0 + 1f + (innerW - 2f) * frac;
            var tickH = h * 0.28f;
            DrawLine(new Vector2(tx, 1.5f), new Vector2(tx, 1.5f + tickH), new Color(Ui.Ink, 0.40f), 1.05f);
            DrawLine(new Vector2(tx, h - 1.5f - tickH), new Vector2(tx, h - 1.5f), new Color(Ui.Ink, 0.40f), 1.05f);
        }

        // Crisp double-inked sight-glass bezel frame
        DrawRect(trough, new Color(Ui.Ink, 0.68f), false, 1.2f);
        DrawLine(new Vector2(x0, 0.5f), new Vector2(x0 + innerW, 0.5f), new Color(Ui.Gold, 0.55f), 0.9f);

        // Chased antique-brass end-caps on left & right ends
        DrawEndCap(0f, h);
        DrawEndCap(w - capW, h);

        // Tiny gilded antique-brass diamond marker at the 50% midpoint top edge
        var midX = x0 + innerW * 0.5f;
        DrawColoredPolygon([new(midX, -0.5f), new(midX + 2.4f, 2.0f), new(midX, 4.5f), new(midX - 2.4f, 2.0f)], new Color("dfb864"));
        DrawPolyline([new(midX, -0.5f), new(midX + 2.4f, 2.0f), new(midX, 4.5f), new(midX - 2.4f, 2.0f), new(midX, -0.5f)], new Color(Ui.Ink, 0.72f), 0.85f, true);
    }

    private void DrawEndCap(float x, float h)
    {
        var cap = new Rect2(x, 0f, 3.5f, h);
        DrawRect(cap, new Color("b38534"));
        DrawRect(new Rect2(x + 0.5f, 0.5f, 1.3f, h * 0.45f), new Color("f3dca0", 0.75f));
        DrawRect(cap, new Color(Ui.Ink, 0.82f), false, 1.0f);
    }
}
