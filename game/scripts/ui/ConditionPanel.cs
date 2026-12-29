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
        title = this.Text(size: 21);
        title.AddThemeFontOverride("font", Ui.Heading);
        title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        AddChild(new ColorRect { Color = new Color(Ui.Ink, 0.18f), CustomMinimumSize = new Vector2(0, 1), MouseFilter = MouseFilterEnum.Ignore });

        foreach (var (part, icon) in Parts)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 7);
            AddChild(row);
            row.Glyph(icon, 14f, new Color(Ui.Soft, 0.85f));
            var label = row.Text(part, 13, Ui.Faded);
            label.AddThemeFontOverride("font", Ui.SmallCaps);
            label.CustomMinimumSize = new Vector2(46, 0) * Ui.Scale;
            label.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            var bar = new EngravedGauge(158f, 12f, Ui.Green);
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
            bar.Value = snap ? shares[i] : Mathf.Lerp(bar.Value, shares[i], 0.24);
            bar.FillColor = shares[i] > 0.55 ? Ui.Green : shares[i] > 0.35 ? Ui.Gold : Ui.Red;
            figure.Text = (i switch
            {
                2 => $"{ship.Guns}/{ship.Class.Guns}",
                3 => $"{ship.FightingCrew:0}/{berths ?? ship.Class.Crew}",
                _ => $"{shares[i]:P0}",
            }) + (shares[i] > 0.35 ? "" : "!");
            figure.AddThemeColorOverride("font_color", shares[i] > 0.35 ? Ui.Soft : Ui.Red);
        }
    }
}
