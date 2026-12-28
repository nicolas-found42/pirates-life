using Godot;

namespace OnTheAccount.Game;

/// <summary>Small helpers for building placeholder interface in code.</summary>
public static class Ui
{
    public static readonly Color Paper = new("f3e7c9");
    public static readonly Color Ink = new("2b2620");
    public static readonly Color Red = new("b5402c");
    public static readonly Color Green = new("3f7a55");
    public static readonly Color Faded = new("7d715c");

    /// <summary>Multiplies the size of all text and of whatever holds it.</summary>
    public static float Scale { get; set; } = 1;

    /// <summary>A bookish face for headings and names, and a plain one for everything else.</summary>
    public static Font Heading { get; } = new SystemFont { FontNames = ["Hoefler Text", "Baskerville", "Georgia"], FontWeight = 700 };
    public static Font Body { get; } = new SystemFont { FontNames = ["Avenir Next", "Avenir", "Helvetica Neue"], FontWeight = 500 };

    public static int Points(int size) => Mathf.RoundToInt(size * Scale);

    public static StyleBoxFlat Sheet(int padding = 16) => new()
    {
        BgColor = Paper with { A = 0.94f },
        BorderColor = Ink,
        BorderWidthBottom = 2, BorderWidthTop = 2, BorderWidthLeft = 2, BorderWidthRight = 2,
        CornerRadiusBottomLeft = 4, CornerRadiusBottomRight = 4, CornerRadiusTopLeft = 4, CornerRadiusTopRight = 4,
        ContentMarginBottom = padding, ContentMarginTop = padding, ContentMarginLeft = padding + 4, ContentMarginRight = padding + 4,
    };

    /// <summary>Drawn over whatever has focus, so it must be easy to find from across a room.</summary>
    public static StyleBoxFlat FocusRing() => new()
    {
        DrawCenter = false,
        BorderColor = Red,
        BorderWidthBottom = 4, BorderWidthTop = 4, BorderWidthLeft = 4, BorderWidthRight = 4,
        CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6, CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6,
        ExpandMarginBottom = 2, ExpandMarginTop = 2, ExpandMarginLeft = 2, ExpandMarginRight = 2,
    };

    public static PanelContainer Panel(this Node parent, Control.LayoutPreset corner, int margin = 20)
    {
        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", Sheet());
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
        var sea = new ColorRect { Color = new Color("173a45") };
        screen.AddChild(sea);
        sea.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    /// <summary>A plain coloured screen with one sheet on it. Returns the column to fill.</summary>
    public static VBoxContainer Page(this Control screen, Control.LayoutPreset place)
    {
        screen.Backdrop();
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 12);
        screen.Panel(place).AddChild(column);
        return column;
    }

    public static Label Text(this Node parent, string text = "", int size = 18, Color? colour = null)
    {
        var label = new Label { Text = text };
        if (size >= 24) label.AddThemeFontOverride("font", Heading);
        label.AddThemeFontSizeOverride("font_size", Points(size));
        label.AddThemeColorOverride("font_color", colour ?? Ink);
        parent.AddChild(label);
        return label;
    }

    /// <summary>Text that names keys or controller buttons, whichever the player used last.</summary>
    public static HintLabel Hint(this Node parent, string keys, string pad, int size = 16, Color? colour = null)
    {
        var label = new HintLabel(keys, pad);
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
        var button = new Button { Text = text, Alignment = HorizontalAlignment.Left };
        button.AddThemeFontSizeOverride("font_size", Points(size));
        foreach (var (state, colour) in new[] { ("normal", "e6d5ab"), ("hover", "f7e3a8"), ("pressed", "d4bd86"), ("disabled", "d9d0ba") })
        {
            var box = Sheet(8);
            box.BgColor = new Color(colour);
            button.AddThemeStyleboxOverride(state, box);
        }

        button.AddThemeStyleboxOverride("focus", FocusRing());
        foreach (var state in (string[])["font_color", "font_hover_color", "font_focus_color", "font_pressed_color"])
            button.AddThemeColorOverride(state, Ink);
        button.AddThemeColorOverride("font_disabled_color", Faded);
        button.FocusEntered += () => Sound.Play("ui_move", 0.5f);
        button.Pressed += () =>
        {
            Sound.Play("ui_choose", 0.7f);
            pressed();
        };
        parent.AddChild(button);
        return button;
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
