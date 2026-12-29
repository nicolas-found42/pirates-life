using Godot;

namespace OnTheAccount.Game;

/// <summary>Shared palette, type, paper surfaces and the small helpers every screen is built from.</summary>
public static class Ui
{
    public static readonly Color Paper = new("f2e3c0");
    public static readonly Color PaperLight = new("f8ecd0");
    public static readonly Color PaperShade = new("e5cf9f");
    public static readonly Color Ink = new("2a1d13");
    public static readonly Color Soft = new("574231");
    public static readonly Color Faded = new("69553f");
    public static readonly Color Red = new("a23422");
    public static readonly Color Green = new("436a4a");
    public static readonly Color Gold = new("a97b2d");
    public static readonly Color Sea = new("2e676a");

    /// <summary>Multiplies the size of all text and of whatever holds it.</summary>
    public static float Scale { get; set; } = 1;

    private static readonly Dictionary<string, Font> Loaded = [];

    // Type: IM Fell English keeps the hand-cut warmth for headings and small capitals;
    // EB Garamond carries the reading text. Noto Sans Symbols 2 fills the few markers
    // (stars, stars in boxes and the like) neither old face contains.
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

    // Surfaces and textures

    /// <summary>A large sheet of hand-cut rag paper for a page, map or panel.</summary>
    public static StyleBoxTexture Sheet(int padding = 16) => new()
    {
        Texture = Art.Picture("ui/panel.png"),
        TextureMarginLeft = 64, TextureMarginTop = 64, TextureMarginRight = 64, TextureMarginBottom = 64,
        AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.Tile,
        AxisStretchVertical = StyleBoxTexture.AxisStretchMode.Tile,
        ContentMarginLeft = padding + 34, ContentMarginRight = padding + 34,
        ContentMarginTop = padding + 8, ContentMarginBottom = padding + 8,
    };

    /// <summary>A smaller card for instruments and notices over the sea.</summary>
    public static StyleBoxTexture Card(int padding = 8) => new()
    {
        Texture = Art.Picture("ui/card.png"),
        TextureMarginLeft = 40, TextureMarginTop = 40, TextureMarginRight = 40, TextureMarginBottom = 40,
        AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.Stretch,
        AxisStretchVertical = StyleBoxTexture.AxisStretchMode.Stretch,
        ContentMarginLeft = padding + 14, ContentMarginRight = padding + 14,
        ContentMarginTop = padding + 12, ContentMarginBottom = padding + 12,
    };

    public static StyleBoxTexture FocusWash() => ButtonTexture("btn_focus", 18);
    public static StyleBoxTexture HoverWash() => ButtonTexture("btn_hover", 18);
    public static StyleBoxTexture PrimaryWash(bool focused) => ButtonTexture(focused ? "btn_primary_focus" : "btn_primary", 32);

    private static StyleBoxTexture ButtonTexture(string name, int margin)
    {
        var box = new StyleBoxTexture
        {
            Texture = Art.Picture($"ui/{name}.png"),
            TextureMarginLeft = margin, TextureMarginTop = margin, TextureMarginRight = margin, TextureMarginBottom = margin,
            ContentMarginLeft = 0, ContentMarginRight = 0, ContentMarginTop = 0, ContentMarginBottom = 0,
            AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.Stretch,
            AxisStretchVertical = StyleBoxTexture.AxisStretchMode.Stretch,
        };
        return box;
    }

    /// <summary>Used by plain controls (text fields, the odd raw button) that keep Godot's own drawing.</summary>
    public static StyleBoxFlat FocusRing() => new()
    {
        DrawCenter = false,
        BorderColor = Red,
        BorderWidthBottom = 2, BorderWidthTop = 2, BorderWidthLeft = 2, BorderWidthRight = 2,
        CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3, CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3,
        ExpandMarginBottom = 2, ExpandMarginTop = 2, ExpandMarginLeft = 2, ExpandMarginRight = 2,
    };

    public static StyleBoxFlat BarBackground() => new()
    {
        BgColor = new Color(Ink, 0.12f),
        BorderColor = new Color(Ink, 0.32f),
        BorderWidthBottom = 1, BorderWidthTop = 1, BorderWidthLeft = 1, BorderWidthRight = 1,
        CornerRadiusBottomLeft = 2, CornerRadiusBottomRight = 2, CornerRadiusTopLeft = 2, CornerRadiusTopRight = 2,
    };

    public static StyleBoxFlat BarFill(Color colour) => new()
    {
        BgColor = colour,
        CornerRadiusBottomLeft = 1, CornerRadiusBottomRight = 1, CornerRadiusTopLeft = 1, CornerRadiusTopRight = 1,
    };

    public static void StyleBar(ProgressBar bar, Color fill, int height = 14)
    {
        bar.AddThemeStyleboxOverride("background", BarBackground());
        bar.AddThemeStyleboxOverride("fill", BarFill(fill));
        bar.CustomMinimumSize = new Vector2(bar.CustomMinimumSize.X, height);
    }

    public static void StyleScroll(ScrollContainer scroll)
    {
        var bar = scroll.GetVScrollBar();
        var clear = new StyleBoxEmpty();
        clear.ContentMarginLeft = 3; clear.ContentMarginRight = 3;
        bar.AddThemeStyleboxOverride("scroll", clear);
        bar.AddThemeStyleboxOverride("scroll_focus", clear);
        StyleGrabber(bar, "grabber", new Color(Ink, 0.24f));
        StyleGrabber(bar, "grabber_highlight", new Color(Ink, 0.44f));
        StyleGrabber(bar, "grabber_pressed", Red);
        bar.CustomMinimumSize = new Vector2(8, 0);
    }

    private static void StyleGrabber(VScrollBar bar, string state, Color colour)
    {
        var grab = new StyleBoxFlat { BgColor = colour, CornerRadiusBottomLeft = 2, CornerRadiusBottomRight = 2, CornerRadiusTopLeft = 2, CornerRadiusTopRight = 2 };
        grab.ContentMarginLeft = 2.5f; grab.ContentMarginRight = 2.5f;
        bar.AddThemeStyleboxOverride(state, grab);
    }

    public static StyleBoxFlat InputStyle(bool focused = false) => new()
    {
        BgColor = focused ? new Color("fbf3df") : new Color("f6ead0"),
        BorderColor = focused ? Red : new Color(Ink, 0.6f),
        BorderWidthBottom = focused ? 2 : 1, BorderWidthTop = focused ? 2 : 1, BorderWidthLeft = focused ? 2 : 1, BorderWidthRight = focused ? 2 : 1,
        CornerRadiusBottomLeft = 2, CornerRadiusBottomRight = 2, CornerRadiusTopLeft = 2, CornerRadiusTopRight = 2,
        ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 8, ContentMarginBottom = 8,
        ShadowColor = new Color(Ink, 0.16f), ShadowSize = 3, ShadowOffset = new Vector2(0, 1),
    };

    public static void StyleInput(LineEdit box)
    {
        box.AddThemeStyleboxOverride("normal", InputStyle());
        box.AddThemeStyleboxOverride("focus", InputStyle(true));
        box.AddThemeStyleboxOverride("read_only", InputStyle());
        box.AddThemeColorOverride("font_color", Ink);
        box.AddThemeColorOverride("font_selected_color", PaperLight);
        box.AddThemeColorOverride("font_placeholder_color", Faded);
        box.AddThemeColorOverride("selection_color", new Color(Red, 0.85f));
        box.AddThemeColorOverride("caret_color", Red);
        box.AddThemeFontOverride("font", Heading);
    }

    // Containers and controls

    public static PanelContainer Panel(this Node parent, Control.LayoutPreset corner, int margin = 20)
    {
        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", Card(8));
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

    /// <summary>A plain coloured screen with one paper page on it. Returns the column to fill.</summary>
    public static VBoxContainer Page(this Control screen, Control.LayoutPreset place)
    {
        screen.Backdrop();
        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", Sheet(20));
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

    /// <summary>A small hand-lettered heading or running label.</summary>
    public static Label Small(this Node parent, string text, int size = 14, Color? colour = null)
    {
        var label = parent.Text(text, size, colour ?? Red);
        label.AddThemeFontOverride("font", SmallCaps);
        return label;
    }

    /// <summary>Text in the italic hand, for a subtitle, aside or foot-of-page hint.</summary>
    public static Label Aside(this Node parent, string text, int size = 17, Color? colour = null)
    {
        var label = parent.Text(text, size, colour ?? Soft);
        label.AddThemeFontOverride("font", Italic);
        return label;
    }

    /// <summary>Text that names keys or controller buttons, whichever the player used last.</summary>
    public static HintLabel Hint(this Node parent, string keys, string pad, int size = 16, Color? colour = null)
    {
        var label = new HintLabel(keys, pad);
        label.AddThemeFontOverride("font", Body);
        label.AddThemeFontSizeOverride("font_size", Points(size));
        label.AddThemeColorOverride("font_color", colour ?? Ink);
        parent.AddChild(label);
        return label;
    }

    /// <summary>Keeps a menu's focus inside it: up and down go round, left and right stay.</summary>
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
        button.FocusEntered += () => Sound.Play("ui_move", 0.5f);
        button.Pressed += () =>
        {
            Sound.Play("ui_choose", 0.7f);
            pressed();
        };
        parent.AddChild(button);
        return button;
    }

    public static OrnamentRule Rule(this Node parent, float alpha = 1f)
    {
        var rule = new OrnamentRule { Modulate = new Color(1, 1, 1, alpha) };
        parent.AddChild(rule);
        return rule;
    }
}

/// <summary>A hand-ruled hairline with a small gilded diamond at its centre.</summary>
public partial class OrnamentRule : Control
{
    public Color Tint { get; set; } = new(Ui.Ink, 0.34f);
    public Color Jewel { get; set; } = Ui.Gold;

    public OrnamentRule()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(0, 13);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }

    public override Vector2 _GetMinimumSize() => new(0, 13);

    public override void _Draw()
    {
        var mid = Size.X * 0.5f;
        var y = Size.Y * 0.5f;
        if (Size.X < 40) return;
        DrawLine(new Vector2(0, y), new Vector2(mid - 15, y), Tint, 1.1f, true);
        DrawLine(new Vector2(mid + 15, y), new Vector2(Size.X, y), Tint, 1.1f, true);
        FillDiamond(new Vector2(mid, y), 4.0f, Jewel);
        OutlineDiamond(new Vector2(mid, y), 4.0f, new Color(Ui.Ink, 0.72f), 1.1f);
        FillDiamond(new Vector2(mid - 11, y), 1.5f, Tint);
        FillDiamond(new Vector2(mid + 11, y), 1.5f, Tint);
    }

    private void FillDiamond(Vector2 at, float r, Color colour) =>
        DrawColoredPolygon([at + new Vector2(0, -r), at + new Vector2(r * 0.78f, 0), at + new Vector2(0, r), at + new Vector2(-r * 0.78f, 0)], colour);

    private void OutlineDiamond(Vector2 at, float r, Color colour, float width)
    {
        Vector2[] points = [at + new Vector2(0, -r), at + new Vector2(r * 0.78f, 0), at + new Vector2(0, r), at + new Vector2(-r * 0.78f, 0)];
        DrawPolyline([.. points, points[0]], colour, width, true);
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
