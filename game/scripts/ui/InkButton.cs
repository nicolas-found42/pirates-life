using Godot;

namespace OnTheAccount.Game;

/// <summary>
/// A ledger-entry button: a wash of colour and a red ribbon when chosen, a hand-ruled line
/// at rest. Its first line is set in Garamond semibold and any further lines in italic,
/// so a menu reads like a written page rather than a stack of boxes.
/// </summary>
public partial class InkButton : Button
{
    /// <summary>A painted vermilion call to action, with a pale italic caption at the right.</summary>
    public bool Prominent { get; set; }

    /// <summary>Shown at the far right on a prominent button, such as "Put to sea  →".</summary>
    public string Caption { get; set; } = "";

    /// <summary>For toggled answers: the chosen one is marked with a green-ink tick.</summary>
    public bool ShowSelection { get; set; }

    private bool hovering;
    private static readonly Color Clear = new(0, 0, 0, 0);

    public InkButton()
    {
        MouseDefaultCursorShape = CursorShape.PointingHand;
        foreach (var state in (string[])["normal", "hover", "pressed", "disabled", "focus", "hover_pressed"])
            AddThemeStyleboxOverride(state, Padding());
        foreach (var state in (string[])["font_color", "font_hover_color", "font_focus_color", "font_pressed_color", "font_hover_pressed_color", "font_disabled_color"])
            AddThemeColorOverride(state, Clear);
        MouseEntered += () => { hovering = true; QueueRedraw(); };
        MouseExited += () => { hovering = false; QueueRedraw(); };
        FocusEntered += QueueRedraw;
        FocusExited += QueueRedraw;
        ButtonDown += QueueRedraw;
        ButtonUp += QueueRedraw;
        Toggled += _ => QueueRedraw();
        Resized += QueueRedraw;
    }

    private static StyleBoxEmpty Padding(float left = 38, float right = 18)
    {
        var box = new StyleBoxEmpty();
        box.ContentMarginLeft = left;
        box.ContentMarginRight = right;
        box.ContentMarginTop = 5;
        box.ContentMarginBottom = 7;
        return box;
    }

    /// <summary>A small centred button (a +1, a delete, a stepper) with less side padding.</summary>
    public void SetCompact(float minWidth)
    {
        Alignment = HorizontalAlignment.Center;
        foreach (var state in (string[])["normal", "hover", "pressed", "disabled", "focus", "hover_pressed"])
            AddThemeStyleboxOverride(state, Padding(7, 7));
        CustomMinimumSize = new Vector2(minWidth, CustomMinimumSize.Y);
        QueueRedraw();
    }

    public override void _Notification(int what)
    {
        base._Notification(what);
        if (what == NotificationThemeChanged) QueueRedraw();
    }

    private static readonly Color Primary = new("f7ecd2");
    private static readonly Color PrimarySoft = new("f2ddb6");

    public override void _Draw()
    {
        var rect = new Rect2(Vector2.Zero, Size);
        var pt = GetThemeFontSize("font_size");
        if (pt <= 0) pt = 20;
        var disabled = Disabled;
        var focused = HasFocus();
        var hovered = hovering && !disabled;
        var pressed = ButtonPressed || (ButtonPressed && ToggleMode);
        var selected = ShowSelection && ButtonPressed;
        var captionAlign = Alignment;
        var centred = captionAlign == HorizontalAlignment.Center;
        var lines = (Text ?? "").Split('\n');
        var first = lines[0];
        var rest = string.Join("\n", lines.Skip(1));

        // Ground
        if (Prominent)
        {
            if (!disabled) DrawStyleBox(Ui.PrimaryWash(focused || hovered || pressed), rect);
        }
        else if (centred)
        {
            // Small centred buttons (steppers, order counts) keep to a wash and a ruled foot.
            if (!disabled && (focused || selected) && !pressed)
            {
                DrawRect(new Rect2(2, 3, Size.X - 4, Size.Y - 8), new Color("f4d992", 0.72f));
                DrawLine(new Vector2(10, Size.Y - 5), new Vector2(Size.X - 10, Size.Y - 5), Ui.Red, 2.0f, true);
            }
            else if (!disabled && (hovered || selected || pressed))
            {
                DrawRect(new Rect2(2, 3, Size.X - 4, Size.Y - 8), new Color("f8e6b8", 0.55f));
                DrawLine(new Vector2(10, Size.Y - 5), new Vector2(Size.X - 10, Size.Y - 5), new Color(Ui.Ink, 0.35f), 1.2f, true);
            }
            else if (!disabled)
            {
                DrawLine(new Vector2(10, Size.Y - 5), new Vector2(Size.X - 10, Size.Y - 5), new Color(Ui.Ink, 0.14f), 1.0f, true);
            }
        }
        else if (selected)
        {
            DrawStyleBox(Ui.FocusWash(), rect);
            DrawStyleBox(Ui.HoverWash(), rect);
        }
        else if (focused)
        {
            DrawStyleBox(Ui.FocusWash(), rect);
        }
        else if (hovered && !disabled)
        {
            DrawStyleBox(Ui.HoverWash(), rect);
        }
        else if (!disabled)
        {
            DrawLine(new Vector2(38, Size.Y - 1.5f), new Vector2(Size.X - 10, Size.Y - 1.5f), new Color(Ui.Ink, 0.16f), 1.0f, true);
        }

        // Ink colours
        Color ink, soft;
        if (Prominent)
        {
            ink = disabled ? new Color(Primary, 0.45f) : Primary;
            soft = new Color(PrimarySoft, disabled ? 0.4f : 0.86f);
        }
        else if (disabled)
        {
            ink = new Color(Ui.Faded, 0.62f);
            soft = new Color(Ui.Faded, 0.5f);
        }
        else
        {
            ink = Ui.Ink;
            soft = focused || hovered ? Ui.Soft : Ui.Faded;
        }

        var padL = centred ? 10f : 38f;
        var padR = centred ? 10f : 16f;
        var width = Math.Max(12f, Size.X - padL - padR);
        var align = captionAlign == HorizontalAlignment.Right ? HorizontalAlignment.Right : captionAlign;
        var primaryFont = Ui.BodySemi;
        var firstSize = pt;
        var secondSize = Math.Max(12, Mathf.RoundToInt(pt * 0.80f));
        var firstBlock = primaryFont.GetMultilineStringSize(first, align, width, firstSize);
        var restBlock = rest.Length > 0 ? Ui.Italic.GetMultilineStringSize(rest, align, width, secondSize) : Vector2.Zero;
        var gap = rest.Length > 0 ? Math.Max(1f, pt * 0.04f) : 0f;
        var total = firstBlock.Y + gap + restBlock.Y;
        var top = Math.Max(3f, (Size.Y - total) * 0.5f) + (pressed && !ToggleMode ? 1.0f : 0f);

        // Marker at the left of an ordinary row
        if (!Prominent && !centred)
        {
            var marker = new Vector2(17, Size.Y * 0.5f);
            if (focused || selected)
                Diamond(marker, 4.3f, Ui.Red);
            else if (hovered)
                Diamond(marker, 4.3f, Ui.Gold);
            else if (!disabled)
                Diamond(marker, 3.2f, new Color(Ui.Gold, 0.62f));
            else
                Diamond(marker, 2.6f, new Color(Ui.Faded, 0.35f));
        }

        DrawMultilineString(primaryFont, new Vector2(padL, top + primaryFont.GetAscent(firstSize)), first, align, width, firstSize, -1, ink);
        if (rest.Length > 0)
        {
            var secondTop = top + firstBlock.Y + gap;
            DrawMultilineString(Ui.Italic, new Vector2(padL, secondTop + Ui.Italic.GetAscent(secondSize)), rest, align, width, secondSize, -1, soft);
        }

        if (selected)
        {
            // A check drawn in the margin so chosen answers read without colour.
            var at = new Vector2(Size.X - 26, Size.Y * 0.5f);
            DrawLine(at + new Vector2(-7, 0), at + new Vector2(-2, 5), Ui.Green, 2.4f, true);
            DrawLine(at + new Vector2(-2, 5), at + new Vector2(8, -7), Ui.Green, 2.4f, true);
        }

        if (Prominent && Caption.Length > 0)
        {
            var capSize = Math.Max(14, Mathf.RoundToInt(pt * 0.68f));
            var capWidth = Ui.Italic.GetStringSize(Caption, HorizontalAlignment.Right, -1, capSize).X;
            var capPos = new Vector2(Size.X - 34 - capWidth, Size.Y * 0.5f + capSize * 0.34f + (pressed ? 1 : 0));
            DrawString(Ui.Italic, capPos, Caption, HorizontalAlignment.Right, -1, capSize, soft);
        }
    }

    private void Diamond(Vector2 at, float r, Color colour) =>
        DrawColoredPolygon([at + new Vector2(0, -r), at + new Vector2(r * 0.82f, 0), at + new Vector2(0, r), at + new Vector2(-r * 0.82f, 0)], colour);
}
