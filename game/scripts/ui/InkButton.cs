using Godot;

namespace OnTheAccount.Game;

/// <summary>
/// A ledger-entry button: unstretched PhotoCraft watercolor wash and AniCraft vermilion
/// ribbon when chosen, a hand-ruled line at rest. Supports standard ledger entries,
/// prominent Venetian-crimson admiralty actions, compact steppers, and book-index tabs.
/// </summary>
public partial class InkButton : Button
{
    /// <summary>A painted Venetian-crimson call to action, with a pale italic caption at the right.</summary>
    public bool Prominent { get; set; }

    /// <summary>Shown at the far right on a prominent button, such as "Put to sea".</summary>
    public string Caption { get; set; } = "";

    /// <summary>For toggled answers: the chosen one is marked with a green-ink tick.</summary>
    public bool ShowSelection { get; set; }

    /// <summary>Renders as a clean book-index tab instead of a ledger row (no margin diamond).</summary>
    public bool IsTab { get; set; }

    /// <summary>Marks the currently selected tab when <see cref="IsTab"/> is true.</summary>
    public bool ActiveTab { get; set; }

    private bool hovering;
    private static readonly Color Clear = new(0, 0, 0, 0);
    private static readonly Color Primary = new("faf3e4");
    private static readonly Color PrimarySoft = new("f2dfbc");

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

    private static StyleBoxEmpty Padding(float left = 36, float right = 18, float top = 6, float bottom = 8)
    {
        var box = new StyleBoxEmpty();
        box.ContentMarginLeft = left;
        box.ContentMarginRight = right;
        box.ContentMarginTop = top;
        box.ContentMarginBottom = bottom;
        return box;
    }

    /// <summary>A small centred button (a +1, a delete, a stepper) with compact padding.</summary>
    public void SetCompact(float minWidth)
    {
        Alignment = HorizontalAlignment.Center;
        AddThemeFontOverride("font", Ui.BodySemi);
        foreach (var state in (string[])["normal", "hover", "pressed", "disabled", "focus", "hover_pressed"])
            AddThemeStyleboxOverride(state, Padding(10, 10, 5, 7));
        CustomMinimumSize = new Vector2(minWidth, CustomMinimumSize.Y);
        QueueRedraw();
    }

    /// <summary>Book-index tab styling (used in Fleet, Papers, and Pirate-o-pedia).</summary>
    public void SetTab(bool active)
    {
        IsTab = true;
        ActiveTab = active;
        Alignment = HorizontalAlignment.Center;
        AddThemeFontOverride("font", active ? Ui.BodySemi : Ui.Body);
        foreach (var state in (string[])["normal", "hover", "pressed", "disabled", "focus", "hover_pressed"])
            AddThemeStyleboxOverride(state, Padding(10, 10, 6, 9));
        QueueRedraw();
    }

    public override void _Notification(int what)
    {
        base._Notification(what);
        if (what == NotificationThemeChanged) QueueRedraw();
    }

    /// <summary>
    /// Draws a wide 1024px PhotoCraft painted strip WITHOUT horizontal stretching:
    /// preserves the left and right painted brush tips and crops exact 1:1 middle pixels.
    /// </summary>
    private void DrawUnstretchedStrip(Texture2D tex, Rect2 dst, float capPx)
    {
        var tw = tex.GetWidth();
        var th = tex.GetHeight();
        if (dst.Size.X <= 4 || dst.Size.Y <= 2) return;
        var cap = Math.Min(capPx, dst.Size.X * 0.35f);
        var srcCap = Math.Min(capPx * (th / Math.Max(1f, dst.Size.Y)), tw * 0.25f);
        var midDstW = Math.Max(0f, dst.Size.X - cap * 2f);
        // Sample proportional width from the center of the 1024px brush painting (zero smearing!)
        var idealSrcMid = Math.Min(tw - srcCap * 2f, midDstW * (th / Math.Max(1f, dst.Size.Y)));
        var midStart = (tw - idealSrcMid) * 0.5f;

        // Left painted cap
        DrawTextureRectRegion(tex, new Rect2(dst.Position.X, dst.Position.Y, cap, dst.Size.Y), new Rect2(0, 0, srcCap, th));
        // Unstretched middle crop
        if (midDstW > 0.5f)
            DrawTextureRectRegion(tex, new Rect2(dst.Position.X + cap, dst.Position.Y, midDstW, dst.Size.Y), new Rect2(midStart, 0, Math.Max(1f, idealSrcMid), th));
        // Right painted cap
        DrawTextureRectRegion(tex, new Rect2(dst.Position.X + dst.Size.X - cap, dst.Position.Y, cap, dst.Size.Y), new Rect2(tw - srcCap, 0, srcCap, th));
    }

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
        var centred = Alignment == HorizontalAlignment.Center;

        // Clean split into title, optional rubricated work badge ("   ★ ..."), and subtitle lines
        var raw = Text ?? "";
        var lines = raw.Split('\n');
        var first = lines[0];
        var rest = string.Join("\n", lines.Skip(1));
        string? badge = null;

        // Strip legacy Unicode arrow on tabs so book tabs stay crisp and un-duplicated
        if (IsTab && first.StartsWith("▶ ")) first = first[2..];

        // Extract trailing work/honour star marker into a clean right-aligned vermilion badge
        if (!Prominent && !centred && !IsTab)
        {
            var starAt = first.IndexOf("★", StringComparison.Ordinal);
            if (starAt > 0)
            {
                badge = first[(starAt + 1)..].Trim();
                first = first[..starAt].TrimEnd();
            }
        }

        // --- GROUND ---
        if (Prominent)
        {
            if (!disabled)
            {
                var strip = Art.Picture(focused || hovered || pressed ? "ui/btn_primary_focus_strip.png" : "ui/btn_primary_strip.png");
                DrawUnstretchedStrip(strip, rect.GrowIndividual(4, 2, 4, 2), 42f);
                // Dynamic antique-gold vertical end borders & corner diamond rosettes matching the continuous gilded strip rails
                var gold = new Color("e8c066", focused || hovered ? 0.92f : 0.72f);
                var goldSoft = new Color("cfa04a", focused || hovered ? 0.62f : 0.42f);
                var lx = 12f;
                var rx = Size.X - 12f;
                var ty = 9.5f;
                var by = Size.Y - 9.5f;
                DrawLine(new Vector2(lx, ty), new Vector2(lx, by), gold, 1.5f, true);
                DrawLine(new Vector2(rx, ty), new Vector2(rx, by), gold, 1.5f, true);
                DrawLine(new Vector2(lx + 4f, ty + 3.5f), new Vector2(lx + 4f, by - 3.5f), goldSoft, 1.0f, true);
                DrawLine(new Vector2(rx - 4f, ty + 3.5f), new Vector2(rx - 4f, by - 3.5f), goldSoft, 1.0f, true);
                foreach (var cx in new[] { lx + 2f, rx - 2f })
                    foreach (var cy in new[] { ty + 2f, by - 2f })
                        Diamond(new Vector2(cx, cy), 3.2f, gold);
            }
        }
        else if (IsTab)
        {
            var tabRect = new Rect2(2, 2, Size.X - 4, Size.Y - 5);
            if (ActiveTab || focused)
            {
                var wash = Art.Picture(ActiveTab ? "ui/brush_focus.png" : "ui/brush_hover.png");
                DrawUnstretchedStrip(wash, tabRect, 22f);
            }
            else if (hovered && !disabled)
            {
                DrawUnstretchedStrip(Art.Picture("ui/brush_hover.png"), tabRect, 22f);
            }
            else
            {
                DrawRect(tabRect, new Color("eadcc0", 0.34f));
            }
            DrawRect(tabRect, new Color(Ui.Ink, ActiveTab ? 0.36f : 0.16f), false, 1.0f);

            if (ActiveTab)
            {
                DrawLine(new Vector2(5, Size.Y - 4.5f), new Vector2(Size.X - 5, Size.Y - 4.5f), Ui.Red, 2.3f, true);
                DrawLine(new Vector2(9, Size.Y - 1.5f), new Vector2(Size.X - 9, Size.Y - 1.5f), Ui.Gold, 1.2f, true);
                Diamond(new Vector2(Size.X * 0.5f, Size.Y - 4.5f), 3.4f, Ui.Red);
            }
            else if (focused)
            {
                DrawLine(new Vector2(7, Size.Y - 3.5f), new Vector2(Size.X - 7, Size.Y - 3.5f), new Color(Ui.Gold, 0.90f), 1.9f, true);
            }
            else
            {
                DrawLine(new Vector2(4, Size.Y - 2.5f), new Vector2(Size.X - 4, Size.Y - 2.5f), new Color(Ui.Ink, 0.22f), 1.0f, true);
            }
        }
        else if (centred)
        {
            // Compact beveled ivory/bone engraved chip (steppers, merchant quantities, command keypad, zoom)
            var chip = new Rect2(1.5f, 1.5f, Size.X - 3f, Size.Y - 4.5f);
            if (!disabled && (focused || selected) && !pressed)
            {
                DrawRect(chip, new Color("f7ecd4", 0.92f));
                DrawUnstretchedStrip(Art.Picture("ui/brush_focus.png"), chip, 16f);
                DrawRect(chip, new Color(Ui.Red, 0.65f), false, 1.3f);
                DrawLine(new Vector2(6, Size.Y - 4.0f), new Vector2(Size.X - 6, Size.Y - 4.0f), Ui.Red, 2.0f, true);
            }
            else if (!disabled && (hovered || selected || pressed))
            {
                DrawRect(chip, new Color("f4e6c8", 0.85f));
                DrawUnstretchedStrip(Art.Picture("ui/brush_hover.png"), chip, 16f);
                DrawRect(chip, new Color(Ui.Ink, 0.44f), false, 1.1f);
                DrawLine(new Vector2(6, Size.Y - 4.0f), new Vector2(Size.X - 6, Size.Y - 4.0f), new Color(Ui.Gold, 0.72f), 1.4f, true);
            }
            else if (!disabled)
            {
                DrawRect(chip, new Color("efe1c1", 0.56f));
                DrawLine(new Vector2(chip.Position.X + 1, chip.Position.Y + 1), new Vector2(chip.End.X - 1, chip.Position.Y + 1), new Color(Ui.PaperLight, 0.85f), 1.0f);
                DrawRect(chip, new Color(Ui.Ink, 0.28f), false, 1.0f);
                DrawLine(new Vector2(6, Size.Y - 3.5f), new Vector2(Size.X - 6, Size.Y - 3.5f), new Color(Ui.Ink, 0.22f), 1.0f, true);
            }
            else
            {
                DrawRect(chip, new Color("e9dab7", 0.28f));
                DrawRect(chip, new Color(Ui.Ink, 0.14f), false, 1.0f);
            }
        }
        else
        {
            // Standard ledger entry: unstretched watercolor brush wash + gold-stitched AniCraft vermilion bookmark ribbon
            var washRect = new Rect2(10, 0, Math.Max(20f, Size.X - 12), Size.Y);
            if (selected || focused)
            {
                DrawUnstretchedStrip(Art.Picture("ui/brush_focus.png"), washRect, 34f);
                var ribbon = Art.Picture("ui/ribbon_mark.png");
                var rh = Math.Clamp(Size.Y - 10f, 24f, 56f);
                var rw = rh * (ribbon.GetWidth() / (float)ribbon.GetHeight());
                DrawTextureRect(ribbon, new Rect2(1f, (Size.Y - rh) * 0.5f, rw, rh), false);
                DrawLine(new Vector2(36, Size.Y - 2.0f), new Vector2(Size.X - 16, Size.Y - 2.0f), new Color(Ui.Ink, 0.36f), 1.2f, true);
                DrawLine(new Vector2(36, Size.Y - 0.5f), new Vector2(Size.X - 16, Size.Y - 0.5f), new Color(Ui.Gold, 0.32f), 0.9f, true);
            }
            else if (hovered && !disabled)
            {
                DrawUnstretchedStrip(Art.Picture("ui/brush_hover.png"), washRect, 34f);
                DrawLine(new Vector2(36, Size.Y - 1.5f), new Vector2(Size.X - 16, Size.Y - 1.5f), new Color(Ui.Ink, 0.24f), 1.0f, true);
            }
            else if (!disabled)
            {
                DrawLine(new Vector2(36, Size.Y - 1.5f), new Vector2(Size.X - 14, Size.Y - 1.5f), new Color(Ui.Ink, 0.16f), 0.95f, true);
            }
        }

        // --- INK COLOURS ---
        Color ink, soft;
        if (Prominent)
        {
            ink = disabled ? new Color(Primary, 0.45f) : Primary;
            soft = new Color(PrimarySoft, disabled ? 0.4f : 0.90f);
        }
        else if (disabled)
        {
            ink = new Color(Ui.Faded, 0.56f);
            soft = new Color(Ui.Faded, 0.48f);
        }
        else if (IsTab)
        {
            ink = ActiveTab ? Ui.Red : focused || hovered ? Ui.Ink : Ui.Soft;
            soft = Ui.Faded;
        }
        else
        {
            ink = Ui.Ink;
            soft = focused || hovered ? Ui.Soft : Ui.Faded;
        }

        var padL = Prominent ? 46f : (centred || IsTab) ? 10f : 40f;
        var padR = Prominent ? 28f : (centred || IsTab) ? 10f : 16f;
        var badgeReserve = 0f;
        var badgeSize = Math.Max(14, Mathf.RoundToInt(pt * 0.74f));
        if (badge is not null)
        {
            var bw = Ui.Italic.GetStringSize(badge, HorizontalAlignment.Right, -1, badgeSize).X;
            badgeReserve = bw + 28f;
        }

        var width = Math.Max(16f, Size.X - padL - padR - badgeReserve);
        var align = Alignment == HorizontalAlignment.Right ? HorizontalAlignment.Right : Alignment;
        var primaryFont = IsTab && !ActiveTab ? Ui.Body : Ui.BodySemi;
        var firstSize = pt;
        var secondSize = Math.Max(12, Mathf.RoundToInt(pt * 0.80f));
        var firstBlock = primaryFont.GetMultilineStringSize(first, align, width, firstSize);
        var restBlock = rest.Length > 0 ? Ui.Italic.GetMultilineStringSize(rest, align, Size.X - padL - padR, secondSize) : Vector2.Zero;
        var gap = rest.Length > 0 ? Math.Max(1f, pt * 0.04f) : 0f;
        var total = firstBlock.Y + gap + restBlock.Y;
        var top = Math.Max(3f, (Size.Y - total) * 0.5f - (Prominent ? 2.5f : 0f)) + (pressed && !ToggleMode ? 1.0f : 0f);

        // --- LEFT MARGIN MARKER (17th-century printer's manicule on focused rows, faceted gold diamond at rest) ---
        if (Prominent && !disabled)
        {
            var emblem = Art.Picture("ui/icons/sec_ship.png");
            var es = Math.Clamp(pt * 0.95f, 18f, 26f);
            DrawTextureRect(emblem, new Rect2(20f, (Size.Y - es) * 0.5f - 1f, es, es), false, new Color("f7e4b2", 0.92f));
        }
        else if (!Prominent && !centred && !IsTab)
        {
            var markerY = top + firstBlock.Y * 0.52f;
            if (focused || selected)
            {
                var hand = Art.Picture("ui/icons/manicule.png");
                var ms = Math.Clamp(pt * 0.92f, 16f, 22f);
                DrawTextureRect(hand, new Rect2(14f, markerY - ms * 0.52f, ms, ms), false);
            }
            else if (hovered)
            {
                var marker = new Vector2(23f, markerY);
                Diamond(marker, 4.2f, Ui.Gold);
                OutlineDiamond(marker, 4.2f, new Color(Ui.Ink, 0.72f), 0.95f);
            }
            else if (!disabled)
            {
                var marker = new Vector2(23f, markerY);
                Diamond(marker, 3.2f, new Color("dfb864", 0.85f));
                OutlineDiamond(marker, 3.2f, new Color(Ui.Ink, 0.45f), 0.85f);
            }
            else
                Diamond(new Vector2(23f, markerY), 2.5f, new Color(Ui.Faded, 0.36f));
        }

        // --- TEXT ---
        DrawMultilineString(primaryFont, new Vector2(padL, top + primaryFont.GetAscent(firstSize)), first, align, width, firstSize, -1, ink);
        if (rest.Length > 0)
        {
            var secondTop = top + firstBlock.Y + gap;
            DrawMultilineString(Ui.Italic, new Vector2(padL, secondTop + Ui.Italic.GetAscent(secondSize)), rest, align, Size.X - padL - padR, secondSize, -1, soft);
        }

        // --- RUBRICATED RIGHT BADGE (replaces raw Unicode ★ inline) ---
        if (badge is not null)
        {
            var bw = Ui.Italic.GetStringSize(badge, HorizontalAlignment.Right, -1, badgeSize).X;
            var iconS = Math.Clamp(badgeSize * 0.95f, 13f, 20f);
            var textX = Size.X - padR - bw;
            var baselineY = top + primaryFont.GetAscent(firstSize) - 0.5f;
            var star = Art.Picture("ui/icons/star.png");
            DrawTextureRect(star, new Rect2(textX - iconS - 5f, baselineY - iconS * 0.78f, iconS, iconS), false);
            DrawString(Ui.Italic, new Vector2(textX, baselineY), badge, HorizontalAlignment.Left, -1, badgeSize, disabled ? new Color(Ui.Faded, 0.55f) : Ui.Red);
        }

        // --- SELECTED TICK (for toggled choices) ---
        if (selected)
        {
            var at = new Vector2(Size.X - 24, Size.Y * 0.5f);
            DrawLine(at + new Vector2(-6, 0), at + new Vector2(-1.5f, 5), Ui.Green, 2.4f, true);
            DrawLine(at + new Vector2(-1.5f, 5), at + new Vector2(8, -6.5f), Ui.Green, 2.4f, true);
        }

        // --- PROMINENT RIGHT CAPTION ---
        if (Prominent && Caption.Length > 0)
        {
            var capSize = Math.Max(14, Mathf.RoundToInt(pt * 0.68f));
            var capWidth = Ui.Italic.GetStringSize(Caption, HorizontalAlignment.Right, -1, capSize).X;
            var capPos = new Vector2(Size.X - 30 - capWidth, Size.Y * 0.5f + capSize * 0.30f - 1.0f + (pressed ? 1 : 0));
            DrawString(Ui.Italic, capPos, Caption, HorizontalAlignment.Right, -1, capSize, soft);
        }
    }

    private void Diamond(Vector2 at, float r, Color colour) =>
        DrawColoredPolygon([at + new Vector2(0, -r), at + new Vector2(r * 0.80f, 0), at + new Vector2(0, r), at + new Vector2(-r * 0.80f, 0)], colour);

    private void OutlineDiamond(Vector2 at, float r, Color colour, float width)
    {
        Vector2[] pts = [at + new Vector2(0, -r), at + new Vector2(r * 0.80f, 0), at + new Vector2(0, r), at + new Vector2(-r * 0.80f, 0)];
        DrawPolyline([.. pts, pts[0]], colour, width, true);
    }
}
