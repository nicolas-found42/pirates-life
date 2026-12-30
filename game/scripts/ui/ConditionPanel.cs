using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Hull, sails, guns and crew of one ship as four engraved copperplate tally gauges.</summary>
public partial class ConditionPanel : VBoxContainer
{
    private readonly Label title;
    private readonly List<(EngravedGauge Bar, Label Figure)> bars = [];
    private string? lastName;

    private static readonly (string Label, string Icon)[] Parts =
    [
        ("Hull", "hull"),
        ("Sails", "sails"),
        ("Guns", "guns"),
        ("Crew", "hands"),
    ];

    public ConditionPanel()
    {
        AddThemeConstantOverride("separation", 4);
        var headBand = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        headBand.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color("e5d3ae", 0.44f),
            BorderColor = new Color(Ui.Ink, 0.28f),
            BorderWidthBottom = 1,
            ContentMarginLeft = 6, ContentMarginRight = 6, ContentMarginTop = 2, ContentMarginBottom = 3,
        });
        AddChild(headBand);
        title = headBand.Text(size: 21);
        title.AddThemeFontOverride("font", Ui.Heading);
        title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        AddChild(new ColorRect { Color = new Color(Ui.Gold, 0.42f), CustomMinimumSize = new Vector2(0, 1), MouseFilter = MouseFilterEnum.Ignore });

        foreach (var (part, icon) in Parts)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 7);
            AddChild(row);
            row.Glyph(icon, 18f);
            var label = row.Text(part, 13, Ui.Faded);
            label.AddThemeFontOverride("font", Ui.SmallCaps);
            label.CustomMinimumSize = new Vector2(46, 0) * Ui.Scale;
            label.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            var bar = new EngravedGauge(Ui.Scale > 1.25f ? 127f : 164f, 14f, Ui.Green);
            row.AddChild(bar);
            var figure = row.Text(size: 15);
            figure.HorizontalAlignment = HorizontalAlignment.Right;
            figure.CustomMinimumSize = new Vector2(58, 0) * Ui.Scale;
            figure.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            bars.Add((bar, figure));
        }
    }

    public void Show(string name, Ship ship, int? berths = null)
    {
        var snap = lastName != name;
        lastName = name;
        title.Text = name;
        var shares = new[] { ship.Hull, ship.Sails, ship.Class.Guns == 0 ? 0 : (double)ship.Guns / ship.Class.Guns, ship.CrewShare };
        for (var i = 0; i < shares.Length; i++)
        {
            var (bar, figure) = bars[i];
            var band = NavalHud.BandFor(shares[i]);
            bar.Value = snap ? shares[i] : Mathf.Lerp(bar.Value, shares[i], 0.24);
            bar.FillColor = band switch { ConditionBand.Healthy => Ui.Green, ConditionBand.Worn => Ui.Gold, _ => Ui.Red };
            figure.Text = (i switch
            {
                2 => $"{ship.Guns}/{ship.Class.Guns}",
                3 => $"{ship.FightingCrew:0}/{berths ?? ship.Class.Crew}",
                _ => $"{shares[i]:P0}",
            }) + (band == ConditionBand.Critical ? "!" : "");
            figure.AddThemeColorOverride("font_color", band == ConditionBand.Critical ? Ui.Red : Ui.Soft);
        }
    }
}
