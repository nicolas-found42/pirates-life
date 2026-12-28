using Godot;

namespace OnTheAccount.Game;

/// <summary>
/// Sits over a prototype during the playtest. Shows how much has been played, counts the time, and
/// pauses the game for its menu.
/// </summary>
public partial class PlaytestStrip : CanvasLayer
{
    private Label progress = null!;
    private Control menu = null!;
    private Button first = null!, next = null!;
    private Control? before;
    private double untilSave = 5;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Layer = 10;
        var strip = this.Panel(Control.LayoutPreset.CenterTop, 6);
        strip.AddThemeStyleboxOverride("panel", Ui.Sheet(4));
        progress = strip.Text(size: 16);
        progress.HorizontalAlignment = HorizontalAlignment.Center;

        menu = new Control { Visible = false };
        AddChild(menu);
        menu.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var shade = new ColorRect { Color = new Color(0, 0, 0, 0.45f) };
        menu.AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var column = new VBoxContainer { CustomMinimumSize = new Vector2(700, 0) };
        column.AddThemeConstantOverride("separation", 12);
        menu.Panel(Control.LayoutPreset.Center).AddChild(column);
        var (part, prototype) = (Playtest.Now, Prototypes.All[Playtest.Now.Key]);
        column.Text(part.Title, 32);
        column.Text(part.Question, 20, Ui.Red);
        column.Text(part.Goal);
        column.Hint(prototype.Keys, prototype.Pad, 16);
        first = column.Button("Keep playing", () => Pause(false));
        next = column.Button(Playtest.NextName, () => Leave(() => Playtest.Next(GetTree())));
        var stop = column.Button("Save and stop for now", () => Leave(() => GetTree().ChangeSceneToFile("res://main.tscn")));
        Ui.Loop(first, next, stop);
        Input.JoyConnectionChanged += OnController;
    }

    public override void _ExitTree()
    {
        Input.JoyConnectionChanged -= OnController;
        GetTree().Paused = false;
        Playtest.Save();
    }

    public override void _Process(double delta)
    {
        var (log, part) = (Playtest.Log!, Playtest.Now);
        if (Input.IsActionJustPressed("back")) Pause(!menu.Visible);
        if (!menu.Visible) log.Of(part).Seconds += delta;

        var enough = log.Enough(part);
        progress.Text = enough
            ? Controls.Pad ? Controls.Named("That's enough to judge it\n{Menu}, then go on") : "That's enough to judge it\nEsc, then go on"
            : $"Part {log.Part + 1} of {Playtest.Guide.Parts.Length}\n{log.Progress(part)}";
        progress.AddThemeColorOverride("font_color", enough ? Ui.Red : Ui.Ink);

        untilSave -= delta;
        if (untilSave > 0) return;
        untilSave = 5;
        Playtest.Save();
    }

    private void Pause(bool pause)
    {
        if (pause == menu.Visible) return;
        if (pause) before = GetViewport().GuiGetFocusOwner();
        menu.Visible = pause;
        GetTree().Paused = pause;
        if (pause) (Playtest.Log!.Enough(Playtest.Now) ? next : first).GrabFocus();
        else if (before is not null && IsInstanceValid(before) && before.IsVisibleInTree()) before.GrabFocus();
        else GetViewport().GuiReleaseFocus();
    }

    private void Leave(Action go)
    {
        GetTree().Paused = false;
        go();
    }

    /// <summary>A controller that goes to sleep or runs flat shouldn't lose anyone a fight.</summary>
    private void OnController(long device, bool connected)
    {
        if (!connected) Pause(true);
    }
}
