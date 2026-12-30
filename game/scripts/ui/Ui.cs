using Godot;

namespace OnTheAccount.Game;

/// <summary>Shared palette, type, laid-rag surfaces, engraved ornaments and icon helpers.</summary>
public static class Ui
{
    public static readonly Color Paper = new("f4ead5");
    public static readonly Color PaperLight = new("faf3e4");
    public static readonly Color PaperShade = new("e6d6b8");
    public static readonly Color Ink = new("231a12");
    public static readonly Color Soft = new("4d3a2a");
    public static readonly Color Faded = new("634e3a");
    public static readonly Color Red = new("9e2e1e");
    public static readonly Color Green = new("3b6644");
    public static readonly Color Gold = new("b38534");
    public static readonly Color Sea = new("275e63");

    /// <summary>Multiplies the size of all text and of whatever holds it.</summary>
    public static float Scale { get; set; } = 1;

    private static readonly Dictionary<string, Font> Loaded = [];

    // Type: IM Fell English carries hand-cut historic warmth for titles and small capitals;
    // EB Garamond carries clean editorial reading prose.
    public static Font Heading { get; } = Load("res://ui/fonts/IMFeENrm28P.ttf", "IM Fell English");
    public static Font HeadingItalic { get; } = Load("res://ui/fonts/IMFeENit28P.ttf", "IM Fell English Italic");
    public static Font SmallCaps { get; } = Load("res://ui/fonts/IMFeENsc28P.ttf", "IM Fell English SC");
    public static Font Body { get; } = Load("res://ui/fonts/EBGaramond-Medium.ttf", "EB Garamond");
    public static Font BodyRegular { get; } = Load("res://ui/fonts/EBGaramond-Regular.ttf", "EB Garamond");
    public static Font BodySemi { get; } = Load("res://ui/fonts/EBGaramond-SemiBold.ttf", "EB Garamond SemiBold");
    public static Font BodyBold { get; } = Load("res://ui/fonts/EBGaramond-Bold.ttf", "EB Garamond Bold");
    public static Font Italic { get; } = Load("res://ui/fonts/EBGaramond-Italic.ttf", "EB Garamond Italic");
    public static Font MediumItalic { get; } = Load("res://ui/fonts/EBGaramond-MediumItalic.ttf", "EB Garamond Medium Italic");
    public static Font Symbols { get; } = Load("res://ui/fonts/NotoSansSymbols2-Regular.ttf", "Noto Sans Symbols 2", false);

    static Ui()
    {
        Body.Fallbacks = new Godot.Collections.Array<Font> { Symbols };
        BodyRegular.Fallbacks = new Godot.Collections.Array<Font> { Symbols };
        BodySemi.Fallbacks = new Godot.Collections.Array<Font> { Symbols };
        BodyBold.Fallbacks = new Godot.Collections.Array<Font> { Symbols };
        Italic.Fallbacks = new Godot.Collections.Array<Font> { Symbols };
        MediumItalic.Fallbacks = new Godot.Collections.Array<Font> { Symbols };
        Heading.Fallbacks = new Godot.Collections.Array<Font> { Body };
        HeadingItalic.Fallbacks = new Godot.Collections.Array<Font> { Italic, Body };
        SmallCaps.Fallbacks = new Godot.Collections.Array<Font> { Body };
    }

    private static Font Load(string path, string fallbackNames, bool handmade = true)
    {
        if (Loaded.TryGetValue(path, out var ready)) return ready;
        var file = new FontFile();
        if (Godot.FileAccess.FileExists(path) && file.LoadDynamicFont(path) == Error.Ok) return Loaded[path] = file;
        GD.PushWarning($"Could not load {path}; falling back to {fallbackNames}.");
        var names = handmade && fallbackNames.Contains("Garamond")
            ? new[] { "EB Garamond", fallbackNames, "Hoefler Text", "Baskerville", "Georgia" }
            : new[] { fallbackNames, "Hoefler Text", "Baskerville", "Georgia" };
        return Loaded[path] = new SystemFont { FontNames = names, FontWeight = 500 };
    }

    public static int Points(int size) => Mathf.RoundToInt(size * Scale);

    // Fallback StyleBoxTextures (Stretch mode on high-res seamless laid paper so even raw PanelContainers never show tile seams)

    public static StyleBoxTexture Sheet(int padding = 16) => new()
    {
        Texture = Art.Picture("ui/panel.png"),
        TextureMarginLeft = 48, TextureMarginTop = 48, TextureMarginRight = 48, TextureMarginBottom = 48,
        AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.Stretch,
        AxisStretchVertical = StyleBoxTexture.AxisStretchMode.Stretch,
        ContentMarginLeft = padding + 28, ContentMarginRight = padding + 24,
        ContentMarginTop = padding + 10, ContentMarginBottom = padding + 10,
    };

    public static StyleBoxTexture Card(int padding = 8) => new()
    {
        Texture = Art.Picture("ui/card.png"),
        TextureMarginLeft = 32, TextureMarginTop = 32, TextureMarginRight = 32, TextureMarginBottom = 32,
        AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.Stretch,
        AxisStretchVertical = StyleBoxTexture.AxisStretchMode.Stretch,
        ContentMarginLeft = padding + 14, ContentMarginRight = padding + 14,
        ContentMarginTop = padding + 11, ContentMarginBottom = padding + 11,
    };

    public static StyleBoxFlat FocusRing() => new()
    {
        DrawCenter = false,
        BorderColor = Red,
        BorderWidthBottom = 2, BorderWidthTop = 2, BorderWidthLeft = 2, BorderWidthRight = 2,
        CornerRadiusBottomLeft = 2, CornerRadiusBottomRight = 2, CornerRadiusTopLeft = 2, CornerRadiusTopRight = 2,
        ExpandMarginBottom = 2, ExpandMarginTop = 2, ExpandMarginLeft = 2, ExpandMarginRight = 2,
    };

    public static StyleBoxFlat BarBackground() => new()
    {
        BgColor = new Color(Ink, 0.10f),
        BorderColor = new Color(Ink, 0.42f),
        BorderWidthBottom = 1, BorderWidthTop = 1, BorderWidthLeft = 1, BorderWidthRight = 1,
        CornerRadiusBottomLeft = 1, CornerRadiusBottomRight = 1, CornerRadiusTopLeft = 1, CornerRadiusTopRight = 1,
    };

    public static StyleBoxFlat BarFill(Color colour) => new()
    {
        BgColor = colour,
        CornerRadiusBottomLeft = 1, CornerRadiusBottomRight = 1, CornerRadiusTopLeft = 1, CornerRadiusTopRight = 1,
    };

    public static void StyleBar(ProgressBar bar, Color fill, int height = 13)
    {
        bar.AddThemeStyleboxOverride("background", BarBackground());
        bar.AddThemeStyleboxOverride("fill", BarFill(fill));
        bar.CustomMinimumSize = new Vector2(bar.CustomMinimumSize.X, height);
    }

    public static void StyleScroll(ScrollContainer scroll)
    {
        var bar = scroll.GetVScrollBar();
        var track = new StyleBoxFlat
        {
            BgColor = new Color(Ink, 0.08f),
            BorderColor = new Color(Ink, 0.24f),
            BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1, BorderWidthBottom = 1,
            CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3, CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3,
            ContentMarginLeft = 2, ContentMarginRight = 2,
        };
        bar.AddThemeStyleboxOverride("scroll", track);
        bar.AddThemeStyleboxOverride("scroll_focus", track);
        StyleGrabber(bar, "grabber", new Color("b38534", 0.78f), new Color(Ink, 0.55f));
        StyleGrabber(bar, "grabber_highlight", new Color("d4a74e", 0.94f), new Color(Ink, 0.72f));
        StyleGrabber(bar, "grabber_pressed", Red, Ink);
        bar.CustomMinimumSize = new Vector2(9, 0);
    }

    private static void StyleGrabber(VScrollBar bar, string state, Color colour, Color border)
    {
        var grab = new StyleBoxFlat
        {
            BgColor = colour,
            BorderColor = border,
            BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1, BorderWidthBottom = 1,
            CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3, CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3,
            ContentMarginLeft = 2, ContentMarginRight = 2,
        };
        bar.AddThemeStyleboxOverride(state, grab);
    }

    /// <summary>Calligraphic ledger-entry input: warm cream ink slip with ruled baseline instead of an HTML box.</summary>
    public static StyleBoxFlat InputStyle(bool focused = false) => new()
    {
        BgColor = focused ? new Color("fbf4e4", 0.78f) : new Color("f7ecd4", 0.42f),
        BorderColor = focused ? Red : new Color(Ink, 0.46f),
        BorderWidthTop = 0, BorderWidthLeft = 0, BorderWidthRight = 0,
        BorderWidthBottom = focused ? 2 : 1,
        CornerRadiusBottomLeft = 0, CornerRadiusBottomRight = 0, CornerRadiusTopLeft = 2, CornerRadiusTopRight = 2,
        ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 6, ContentMarginBottom = 6,
    };

    public static void StyleInput(LineEdit box)
    {
        box.AddThemeStyleboxOverride("normal", InputStyle());
        box.AddThemeStyleboxOverride("focus", InputStyle(true));
        box.AddThemeStyleboxOverride("read_only", InputStyle());
        box.AddThemeColorOverride("font_color", Ink);
        box.AddThemeColorOverride("font_selected_color", PaperLight);
        box.AddThemeColorOverride("font_placeholder_color", Faded);
        box.AddThemeColorOverride("selection_color", new Color(Red, 0.82f));
        box.AddThemeColorOverride("caret_color", Red);
        box.AddThemeFontOverride("font", Heading);
    }

    // Bespoke VectorCraft engraved icon helper
    public static TextureRect Glyph(this Node parent, string name, float size = 18f, Color? tint = null)
    {
        var rect = new TextureRect
        {
            Texture = Art.Picture($"ui/icons/{name}.png"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(size, size) * Scale,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Modulate = tint ?? Colors.White,
        };
        parent.AddChild(rect);
        return rect;
    }

    // Containers and controls

    public static PaperPanel Panel(this Node parent, Control.LayoutPreset corner, int margin = 20, PaperStyle style = PaperStyle.Slip, int padding = 8)
    {
        var panel = new PaperPanel(style, padding) { MouseFilter = Control.MouseFilterEnum.Ignore };
        parent.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(corner, Control.LayoutPresetMode.Minsize, margin);
        panel.GrowHorizontal = corner is Control.LayoutPreset.TopRight or Control.LayoutPreset.BottomRight ? Control.GrowDirection.Begin
            : corner is Control.LayoutPreset.CenterTop or Control.LayoutPreset.CenterBottom or Control.LayoutPreset.Center ? Control.GrowDirection.Both
            : Control.GrowDirection.End;
        panel.GrowVertical = corner is Control.LayoutPreset.BottomLeft or Control.LayoutPreset.BottomRight or Control.LayoutPreset.CenterBottom ? Control.GrowDirection.Begin
            : corner is Control.LayoutPreset.Center or Control.LayoutPreset.CenterLeft or Control.LayoutPreset.CenterRight ? Control.GrowDirection.Both
            : Control.GrowDirection.End;
        return panel;
    }

    public static void Backdrop(this Control screen)
    {
        screen.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var sea = new ColorRect { Color = new Color("193337") };
        screen.AddChild(sea);
        sea.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    /// <summary>A plain coloured screen with one laid-paper folio page on it. Returns the column to fill.</summary>
    public static VBoxContainer Page(this Control screen, Control.LayoutPreset place)
    {
        screen.Backdrop();
        var panel = new PaperPanel(PaperStyle.Ledger, 20) { MouseFilter = Control.MouseFilterEnum.Ignore };
        screen.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(place, Control.LayoutPresetMode.Minsize, 28);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 12);
        panel.AddChild(column);
        return column;
    }

    public static Label Text(this Node parent, string text = "", int size = 18, Color? colour = null)
    {
        var label = new Label { Text = text };
        label.AddThemeFontOverride("font", size >= 24 ? Heading : Body);
        label.AddThemeFontSizeOverride("font_size", Points(size));
        label.AddThemeColorOverride("font_color", colour ?? Ink);
        parent.AddChild(label);
        return label;
    }

    public static Label Small(this Node parent, string text, int size = 14, Color? colour = null)
    {
        var label = parent.Text(text, size, colour ?? Red);
        label.AddThemeFontOverride("font", SmallCaps);
        return label;
    }

    public static Label Aside(this Node parent, string text, int size = 17, Color? colour = null)
    {
        var label = parent.Text(text, size, colour ?? Soft);
        label.AddThemeFontOverride("font", Italic);
        return label;
    }

    public static HintLabel Hint(this Node parent, string keys, string pad, int size = 16, Color? colour = null)
    {
        var label = new HintLabel(keys, pad);
        label.AddThemeFontOverride("font", Body);
        label.AddThemeFontSizeOverride("font_size", Points(size));
        label.AddThemeColorOverride("font_color", colour ?? Ink);
        parent.AddChild(label);
        return label;
    }

    public static void Loop(params Button[] menu)
    {
        for (var i = 0; i < menu.Length; i++)
        {
            menu[i].FocusNeighborTop = menu[i].GetPathTo(menu[(i + menu.Length - 1) % menu.Length]);
            menu[i].FocusNeighborBottom = menu[i].GetPathTo(menu[(i + 1) % menu.Length]);
            menu[i].FocusNeighborLeft = menu[i].FocusNeighborRight = new NodePath(".");
        }
    }

    public static Button Button(this Node parent, string text, Action pressed, int size = 20)
    {
        var button = new InkButton { Text = text, Alignment = HorizontalAlignment.Left };
        button.AddThemeFontSizeOverride("font_size", Points(size));
        // Rebuilding a sheet restores focus programmatically. Only a later
        // navigation step should sound like a new selection.
        var built = Engine.GetProcessFrames();
        button.FocusEntered += () =>
        {
            if (Engine.GetProcessFrames() > built + 1) Sound.Play("ui_move", 0.5f);
        };
        button.Pressed += () =>
        {
            if (text is "−" or "-" or "−1" or "−5")
            {
                Sound.Play("ui_adjust", 0.7f, 0.92f);
                pressed();
                return;
            }
            if (text is "+" or "+1" or "+5")
            {
                Sound.Play("ui_adjust", 0.7f, 1.08f);
                pressed();
                return;
            }
            var before = Sound.Dispatched;
            pressed();
            if (Sound.Dispatched == before && !IsSilentButtonLabel(text))
                Sound.Play("ui_choose", 0.7f);
        };
        parent.AddChild(button);
        return button;
    }

    // Back/Cancel/Done/Previous/Next controls play their own ui_back or directional ui_adjust cues.
    private static bool IsSilentButtonLabel(string text) => text is
        "Back" or "Cancel" or "Done" or "Close" or "Not yet" or "Keep sailing" or "Stay at sea"
        or "Previous good" or "Next good" or "Previous hull" or "Next hull"
        or "Leave the offer on the table" or "Leave the rehearsal" or "Close the survey"
        or "Choose another disguise" or "Go back to the offer"
        || text.StartsWith("Back to ", StringComparison.Ordinal)
        || text.StartsWith("Return to ", StringComparison.Ordinal);

    public static OrnamentRule Rule(this Node parent, float alpha = 1f)
    {
        var rule = new OrnamentRule { Modulate = new Color(1, 1, 1, alpha) };
        parent.AddChild(rule);
        return rule;
    }

    /// <summary>Wraps a character portrait or silhouette inside the engraved copperplate bookplate frame.</summary>
    public static Control PortraitMedallion(out TextureRect portraitImg, float width = 108f, float height = 114f)
    {
        var box = new Control
        {
            CustomMinimumSize = new Vector2(width, height),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = false,
        };
        var mat = new ColorRect
        {
            Color = new Color("e9dab6", 0.80f),
            AnchorLeft = 0.09f, AnchorRight = 0.91f, AnchorTop = 0.11f, AnchorBottom = 0.92f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        box.AddChild(mat);
        portraitImg = new TextureRect
        {
            AnchorLeft = 0.12f, AnchorRight = 0.88f, AnchorTop = 0.13f, AnchorBottom = 0.90f,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        box.AddChild(portraitImg);
        var frame = new TextureRect
        {
            Texture = Art.Picture("ui/portrait_frame.png"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        frame.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        box.AddChild(frame);
        return box;
    }
}

/// <summary>A hand-ruled hairline with a small gilded diamond at its centre.</summary>
public partial class OrnamentRule : Control
{
    public Color Tint { get; set; } = new(Ui.Ink, 0.30f);
    public Color Jewel { get; set; } = Ui.Gold;

    public OrnamentRule()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(0, 12);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }

    public override Vector2 _GetMinimumSize() => new(0, 12);

    public override void _Draw()
    {
        var mid = Size.X * 0.5f;
        var y = Size.Y * 0.5f;
        if (Size.X < 40) return;
        DrawLine(new Vector2(2, y), new Vector2(mid - 20, y), Tint, 1.1f, true);
        DrawLine(new Vector2(mid + 20, y), new Vector2(Size.X - 2, y), Tint, 1.1f, true);
        DrawLine(new Vector2(22, y + 2.0f), new Vector2(mid - 26, y + 2.0f), new Color(Ui.Gold, 0.34f), 0.8f, true);
        DrawLine(new Vector2(mid + 26, y + 2.0f), new Vector2(Size.X - 22, y + 2.0f), new Color(Ui.Gold, 0.34f), 0.8f, true);
        FillDiamond(new Vector2(mid, y), 4.6f, Jewel);
        OutlineDiamond(new Vector2(mid, y), 4.6f, new Color(Ui.Ink, 0.78f), 1.05f);
        FillDiamond(new Vector2(mid, y), 2.1f, Ui.Red);
        FillDiamond(new Vector2(mid - 12, y), 2.1f, Ui.Gold);
        FillDiamond(new Vector2(mid + 12, y), 2.1f, Ui.Gold);
    }

    private void FillDiamond(Vector2 at, float r, Color colour) =>
        DrawColoredPolygon([at + new Vector2(0, -r), at + new Vector2(r * 0.78f, 0), at + new Vector2(0, r), at + new Vector2(-r * 0.78f, 0)], colour);

    private void OutlineDiamond(Vector2 at, float r, Color colour, float width)
    {
        Vector2[] points = [at + new Vector2(0, -r), at + new Vector2(r * 0.78f, 0), at + new Vector2(0, r), at + new Vector2(-r * 0.78f, 0)];
        DrawPolyline([.. points, points[0]], colour, width, true);
    }
}

/// <summary>Soft laid-paper fade curtains at the top and bottom of a <see cref="ScrollContainer"/> so rows never slice harshly.</summary>
public partial class ScrollFadeOverlay(ScrollContainer scroll) : Control
{
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        if (!IsInstanceValid(scroll)) return;
        var bar = scroll.GetVScrollBar();
        if (!bar.Visible || bar.MaxValue <= bar.Page + 1.0) return;
        var showTop = scroll.ScrollVertical > 2;
        var showBot = scroll.ScrollVertical < bar.MaxValue - bar.Page - 2;
        var fadeH = Math.Min(26f, Size.Y * 0.14f);
        var w = Math.Max(0f, Size.X - 10f);
        if (showTop) DrawFade(0f, fadeH, topDown: true, w);
        if (showBot) DrawFade(Size.Y - fadeH, fadeH, topDown: false, w);
    }

    private void DrawFade(float y0, float h, bool topDown, float w)
    {
        var solid = new Color(Ui.Paper, 0.92f);
        var clear = new Color(Ui.Paper, 0.0f);
        var topCol = topDown ? solid : clear;
        var botCol = topDown ? clear : solid;
        DrawPolygon(
            [new Vector2(0, y0), new Vector2(w, y0), new Vector2(w, y0 + h), new Vector2(0, y0 + h)],
            [topCol, topCol, botCol, botCol]
        );
    }
}

/// <summary>See <see cref="Ui.Hint"/>.</summary>
public partial class HintLabel(string keys, string pad) : Label
{
    private string keys = keys, pad = pad;
    private bool? shown;
    private int version;

    /// <summary>Text for each device. [action] becomes whatever key or button does it now.</summary>
    public void Say(string withKeys, string withPad)
    {
        if ((withKeys, withPad) == (keys, pad)) return;
        (keys, pad, shown) = (withKeys, withPad, null);
        _Process(0);
    }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        _Process(0);
    }

    public override void _Process(double delta)
    {
        if (shown == Controls.Pad && version == Controls.Version) return;
        (shown, version) = (Controls.Pad, Controls.Version);
        Text = Controls.Fill(Controls.Pad ? pad : keys);
    }
}
