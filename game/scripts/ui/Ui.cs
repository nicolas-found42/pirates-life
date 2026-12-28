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

    public static StyleBoxFlat Sheet(int padding = 16) => new()
    {
        BgColor = Paper with { A = 0.94f },
        BorderColor = Ink,
        BorderWidthBottom = 2, BorderWidthTop = 2, BorderWidthLeft = 2, BorderWidthRight = 2,
        CornerRadiusBottomLeft = 4, CornerRadiusBottomRight = 4, CornerRadiusTopLeft = 4, CornerRadiusTopRight = 4,
        ContentMarginBottom = padding, ContentMarginTop = padding, ContentMarginLeft = padding + 4, ContentMarginRight = padding + 4,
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
            : corner is Control.LayoutPreset.Center ? Control.GrowDirection.Both
            : Control.GrowDirection.End;
        return panel;
    }

    public static Label Text(this Node parent, string text = "", int size = 18, Color? colour = null)
    {
        var label = new Label { Text = text };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", colour ?? Ink);
        parent.AddChild(label);
        return label;
    }

    public static Button Button(this Node parent, string text, Action pressed, int size = 20)
    {
        var button = new Button { Text = text, Alignment = HorizontalAlignment.Left };
        button.AddThemeFontSizeOverride("font_size", size);
        foreach (var (state, colour) in new[] { ("normal", "e6d5ab"), ("hover", "f7e3a8"), ("pressed", "d4bd86"), ("focus", "f7e3a8"), ("disabled", "d9d0ba") })
        {
            var box = Sheet(8);
            box.BgColor = new Color(colour);
            button.AddThemeStyleboxOverride(state, box);
        }

        foreach (var state in (string[])["font_color", "font_hover_color", "font_focus_color", "font_pressed_color"])
            button.AddThemeColorOverride(state, Ink);
        button.AddThemeColorOverride("font_disabled_color", Faded);
        button.Pressed += pressed;
        parent.AddChild(button);
        return button;
    }
}
