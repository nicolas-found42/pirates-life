using Godot;

namespace OnTheAccount.Game;

/// <summary>Sliders for changing numbers while a prototype runs. Toggled with T.</summary>
public partial class TuningPanel : PanelContainer
{
    private readonly GridContainer grid = new() { Columns = 3 };
    private readonly List<(HSlider Slider, Label Shown, Func<double> Read, string Format)> rows = [];
    private bool refreshing;

    public TuningPanel()
    {
        Visible = false;
        AddThemeStyleboxOverride("panel", Ui.Sheet());
        var column = new VBoxContainer();
        AddChild(column);
        column.Text("Tuning (T to close)", 20);
        grid.AddThemeConstantOverride("h_separation", 14);
        column.AddChild(grid);
    }

    public void Row(string name, double min, double max, Func<double> read, Action<double> write, string format = "0.##")
    {
        grid.Text(name, 16);
        var slider = new HSlider { MinValue = min, MaxValue = max, Step = (max - min) / 200, CustomMinimumSize = new Vector2(190, 24), FocusMode = FocusModeEnum.None };
        grid.AddChild(slider);
        var shown = grid.Text(size: 16);
        shown.CustomMinimumSize = new Vector2(56, 0);
        slider.ValueChanged += value => { if (!refreshing) write(value); };
        rows.Add((slider, shown, read, format));
    }

    public override void _Process(double delta)
    {
        if (Input.IsActionJustPressed("tuning")) Visible = !Visible;
        if (!Visible) return;
        refreshing = true;
        foreach (var (slider, shown, read, format) in rows)
        {
            slider.Value = read();
            shown.Text = read().ToString(format);
        }

        refreshing = false;
    }
}
