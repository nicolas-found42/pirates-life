using Godot;

namespace OnTheAccount.Game;

/// <summary>
/// A hand-ruled copperplate tally meter: recessed parchment trough, watercolor-washed pigment bar,
/// engraved quarter graduation ticks and inked end brackets. Replaces flat default ProgressBars.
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

    public EngravedGauge(float width = 176f, float height = 13f, Color? fillColor = null)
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
        if (w < 8 || h < 4) return;

        var trough = new Rect2(1f, 1f, w - 2f, h - 2f);
        // Subtle recessed ink trough on laid paper
        DrawRect(trough, new Color(Ui.Ink, 0.095f));
        // Soft top inner shadow line inside trough
        DrawLine(new Vector2(2f, 2f), new Vector2(w - 2f, 2f), new Color(Ui.Ink, 0.14f), 1.0f);

        // Filled watercolor pigment band with slight top highlight & bottom pigment settling
        var fillW = (float)((w - 4.0) * value);
        if (fillW > 0.5f)
        {
            var fRect = new Rect2(2f, 2f, fillW, h - 4f);
            DrawRect(fRect, fill);
            // Warm sunlit highlight glaze along upper third
            DrawRect(new Rect2(2f, 2f, fillW, Math.Max(1.5f, (h - 4f) * 0.34f)), new Color(Ui.PaperLight, 0.24f));
            // Pigment settling along bottom edge
            DrawLine(new Vector2(2f, h - 2.5f), new Vector2(2f + fillW, h - 2.5f), new Color(Ui.Ink, 0.28f), 1.2f);
            // Crisp hand-inked right edge cap
            if (value < 0.995)
                DrawLine(new Vector2(2f + fillW, 1.5f), new Vector2(2f + fillW, h - 1.5f), new Color(Ui.Ink, 0.62f), 1.3f);
        }

        // Quarter graduation ticks (25%, 50%, 75%)
        foreach (var frac in new[] { 0.25f, 0.50f, 0.75f })
        {
            var tx = 2f + (w - 4f) * frac;
            var major = Math.Abs(frac - 0.5f) < 0.01f;
            var tickH = major ? h * 0.36f : h * 0.24f;
            var col = new Color(Ui.Ink, major ? 0.44f : 0.28f);
            DrawLine(new Vector2(tx, 1.5f), new Vector2(tx, 1.5f + tickH), col, 1.0f);
            DrawLine(new Vector2(tx, h - 1.5f - tickH), new Vector2(tx, h - 1.5f), col, 1.0f);
        }

        // Crisp double-inked outer hairline border + subtle brass corner brackets
        DrawRect(trough, new Color(Ui.Ink, 0.56f), false, 1.15f);
        DrawLine(new Vector2(0.5f, 0.5f), new Vector2(0.5f, h - 0.5f), new Color(Ui.Ink, 0.78f), 1.4f);
        DrawLine(new Vector2(w - 0.5f, 0.5f), new Vector2(w - 0.5f, h - 0.5f), new Color(Ui.Ink, 0.78f), 1.4f);
    }
}
