using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Hull, sails, guns and crew of one ship as four bars.</summary>
public partial class ConditionPanel : VBoxContainer
{
    private readonly Label title;
    private readonly List<(ProgressBar Bar, StyleBoxFlat Fill, Label Figure)> bars = [];

    public ConditionPanel()
    {
        title = this.Text(size: 20);
        title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        foreach (var part in (string[])["Hull", "Sails", "Guns", "Crew"])
        {
            var row = new HBoxContainer();
            AddChild(row);
            row.Text(part, 16).CustomMinimumSize = new Vector2(52, 0) * Ui.Scale;
            var fill = new StyleBoxFlat { BgColor = Ui.Green };
            var bar = new ProgressBar { MaxValue = 1, Step = 0, ShowPercentage = false, CustomMinimumSize = new Vector2(170, 14), SizeFlagsVertical = SizeFlags.ShrinkCenter };
            bar.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = new Color(Ui.Ink, 0.18f) });
            bar.AddThemeStyleboxOverride("fill", fill);
            row.AddChild(bar);
            var figure = row.Text(size: 15);
            figure.CustomMinimumSize = new Vector2(64, 0) * Ui.Scale;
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
        }
    }
}
