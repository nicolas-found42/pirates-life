using Godot;

namespace OnTheAccount.Game;

/// <summary>Sliders for changing numbers while a prototype runs. Moved with the mouse or the D-pad.</summary>
public partial class TuningPanel : PanelContainer
{
    private readonly GridContainer grid = new() { Columns = 3 };
    private readonly List<(Label Name, HSlider Slider, Label Shown, Func<double> Read, string Format)> rows = [];
    private bool refreshing;
    private int chosen;
    private double untilRepeat;

    public TuningPanel()
    {
        Visible = false;
        AddThemeStyleboxOverride("panel", Ui.Sheet());
        var column = new VBoxContainer();
        AddChild(column);
        column.Text("Tuning", 20);
        column.Hint("Drag to change      T  close", "D-pad  choose and change      {View}  close", colour: Ui.Faded);
        grid.AddThemeConstantOverride("h_separation", 14);
        column.AddChild(grid);
    }

    public void Row(string name, double min, double max, Func<double> read, Action<double> write, string format = "0.##")
    {
        var label = grid.Text(name, 16);
        string? from = null;
        var slider = new HSlider { MinValue = min, MaxValue = max, Step = (max - min) / 200, CustomMinimumSize = new Vector2(190, 24), FocusMode = FocusModeEnum.None };
        grid.AddChild(slider);
        var shown = grid.Text(size: 16);
        shown.CustomMinimumSize = new Vector2(56, 0);
        slider.ValueChanged += value => 
        {
            if (refreshing) return;
            from ??= read().ToString(format);
            write(value);
            Playtest.Changed(name, from, value.ToString(format));
        };
        rows.Add((label, slider, shown, read, format));
    }

    public override void _Process(double delta)
    {
        if (Input.IsActionJustPressed("tuning")) Visible = !Visible;
        if (!Visible) return;
        TurnDials(delta);
        refreshing = true;
        foreach (var (_, slider, shown, read, format) in rows)
        {
            slider.Value = read();
            shown.Text = read().ToString(format);
        }

        refreshing = false;
    }

    private void TurnDials(double delta)
    {
        if (Input.IsActionJustPressed("row_down")) chosen = (chosen + 1) % rows.Count;
        if (Input.IsActionJustPressed("row_up")) chosen = (chosen + rows.Count - 1) % rows.Count;
        for (var i = 0; i < rows.Count; i++)
            rows[i].Name.AddThemeColorOverride("font_color", Controls.Pad && i == chosen ? Ui.Red : Ui.Ink);

        var way = Input.GetAxis("value_down", "value_up");
        if (way == 0) return;
        untilRepeat = Input.IsActionJustPressed("value_down") || Input.IsActionJustPressed("value_up") ? 0 : untilRepeat - delta;
        if (untilRepeat > 0) return;
        // One step on a tap, then a steady run after a short hold.
        untilRepeat = untilRepeat == 0 ? 0.35 : 0.04;
        rows[chosen].Slider.Value += way * rows[chosen].Slider.Step;
    }
}
