using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Hull, sails, guns and crew of one ship as four ruled bars.</summary>
public partial class ConditionPanel : VBoxContainer
{
    private readonly Label title;
    private readonly List<(ProgressBar Bar, StyleBoxFlat Fill, Label Figure)> bars = [];

    public ConditionPanel()
    {
        AddThemeConstantOverride("separation", 3);
        title = this.Text(size: 22);
        title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        foreach (var part in (string[])["Hull", "Sails", "Guns", "Crew"])
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 9);
            AddChild(row);
            var label = row.Text(part, 13, Ui.Faded);
            label.AddThemeFontOverride("font", Ui.SmallCaps);
            label.CustomMinimumSize = new Vector2(54, 0) * Ui.Scale;
            label.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            var fill = Ui.BarFill(Ui.Green);
            var bar = new ProgressBar { MaxValue = 1, Step = 0, ShowPercentage = false, CustomMinimumSize = new Vector2(168, 13), SizeFlagsVertical = SizeFlags.ShrinkCenter };
            bar.AddThemeStyleboxOverride("background", Ui.BarBackground());
            bar.AddThemeStyleboxOverride("fill", fill);
            row.AddChild(bar);
            var figure = row.Text(size: 16);
            figure.CustomMinimumSize = new Vector2(64, 0) * Ui.Scale;
            figure.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            bars.Add((bar, fill, figure));
        }
    }

    public void Show(string name, Ship ship, int? berths = null)
    {
        title.Text = name;
        var shares = new[] { ship.Hull, ship.Sails, ship.Class.Guns == 0 ? 0 : (double)ship.Guns / ship.Class.Guns, ship.CrewShare };
        for (var i = 0; i < shares.Length; i++)
        {
            var (bar, fill, figure) = bars[i];
            bar.Value = Mathf.Lerp(bar.Value, shares[i], 0.2);
            fill.BgColor = shares[i] > 0.4 ? Ui.Green : Ui.Red;
            figure.Text = (i switch { 2 => $"{ship.Guns}/{ship.Class.Guns}", 3 => $"{ship.FightingCrew:0}/{berths ?? ship.Class.Crew}", _ => $"{shares[i]:P0}" }) + (shares[i] > 0.4 ? "" : " !");
            figure.AddThemeColorOverride("font_color", shares[i] > 0.4 ? Ui.Soft : Ui.Red);
        }
    }
}
