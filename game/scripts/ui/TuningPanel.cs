using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Sliders for changing numbers while a prototype runs. Moved with the mouse or the D-pad.</summary>
public partial class TuningPanel : PanelContainer
{
    private readonly GridContainer grid = new() { Columns = 3 };
    private readonly List<(Label Name, HSlider Slider, Label Shown, Func<double> Read, string Format)> rows = [];
    private readonly VBoxContainer column = new();
    private Label? kept;
    private Action? swapped;
    private bool refreshing, unsaved;
    private int chosen;
    private double untilRepeat;

    public TuningPanel()
    {
        Visible = false;
        AddThemeStyleboxOverride("panel", Ui.Sheet());
        AddChild(column);
        column.Text("Tuning", 20);
        column.Hint("Drag to change      T  close", "D-pad  choose and change      {View}  close", colour: Ui.Faded);
        grid.AddThemeConstantOverride("h_separation", 14);
        grid.AddThemeConstantOverride("v_separation", 0);
        column.AddChild(grid);
    }

    /// <summary>Adds sliders for numbers in <see cref="Feeling"/>, which are kept between sessions.</summary>
    public void Add(IEnumerable<Dial> dials, Action changed)
    {
        foreach (var dial in dials) Add(dial.Name, () => dial, changed);
    }

    /// <summary>Adds a slider for whichever dial is wanted at the time, such as one of the ship being fought.</summary>
    public void Add(string name, Func<Dial> dial, Action changed) =>
        Row(name, dial().Min, dial().Max, () => Feeling.Now.Read(dial()), value =>
        {
            Feeling.Now.Set(dial(), value);
            unsaved = true;
            changed();
        }, dial().Format);

    /// <summary>Adds the switch between the player's own values and the starting ones.</summary>
    public void Swapping(Action changed)
    {
        swapped = changed;
        kept = column.Text(size: 16, colour: Ui.Faded);
        column.Hint("Backspace  swap your values and the starting ones", "{L3}  swap your values and the starting ones", colour: Ui.Faded);
    }

    public override void _ExitTree() => Save();

    private void Save()
    {
        if (unsaved) Feeling.Save();
        unsaved = false;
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
        if (Input.IsActionJustPressed("tuning"))
        {
            Visible = !Visible;
            Save();
        }

        if (!Visible) return;
        if (swapped is not null && Input.IsActionJustPressed("tuning_swap") && (Feeling.Now.Changed > 0 || Feeling.Now.HasSetAside))
        {
            Feeling.Now.Swap();
            unsaved = true;
            swapped();
        }

        if (kept is not null)
            kept.Text = Feeling.Now.Changed > 0 ? $"Playing with {Feeling.Now.Changed} of your own values. They are kept."
                : Feeling.Now.HasSetAside ? "Playing with the starting values. Yours are set aside." : "Playing with the starting values.";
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
