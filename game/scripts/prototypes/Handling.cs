using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Prototype for issue #6: is steering with the wind fun with no enemies around?</summary>
public partial class Handling : SeaStage
{
    public const string Keys = "A / D  steer      W / S  full or reduced sail\nQ / E  turn camera      wheel or Z / X  zoom\nTab  next ship      P  travel or battle pace\nT  tuning      Esc  menu";
    public const string Pad = "Left stick  steer      D-pad up / down  full or reduced sail\nRight stick  turn camera and zoom\n{Y}  next ship      {X}  travel or battle pace\n{View}  tuning      {Menu}  menu";

    private static readonly (string Class, string Colour)[] Choices = [("sloop", "a8552f"), ("brigantine", "3f6b57"), ("merchantman", "6d4a7a")];

    private readonly WindDial dial = new();
    private Label title = null!, state = null!;
    private int choice;

    public override void _Ready()
    {
        base._Ready();
        choice = Math.Max(0, Array.FindIndex(Choices, c => c.Class == DevCapture.Argument("ship")));
        Launch(new Vec2(520, -60), 345, ClockSpeed.Travel);

        var panel = Hud.Panel(Control.LayoutPreset.BottomLeft);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 18);
        panel.AddChild(row);
        row.AddChild(dial);
        var column = new VBoxContainer { CustomMinimumSize = new Vector2(250, 0), Alignment = BoxContainer.AlignmentMode.Center };
        row.AddChild(column);
        title = column.Text(size: 26);
        state = column.Text();

        var help = Hud.Panel(Control.LayoutPreset.TopLeft);
        help.Hint(Keys, Pad);

        var tuning = Dials = new TuningPanel();
        Hud.AddChild(tuning);
        tuning.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight, Control.LayoutPresetMode.Minsize, 20);
        tuning.GrowHorizontal = Control.GrowDirection.Begin;
        tuning.Row("Wind from", 0, 360, () => World.Wind.From, v => Send(new Command.HoldWind(v, World.Wind.Strength)), "0°");
        tuning.Row("Wind strength", 0.4, 1.8, () => World.Wind.Strength, v => Send(new Command.HoldWind(World.Wind.From, v)));
        foreach (var (name, _) in Choices) tuning.Add(Feel.ShipDials(name)[..3], Retune);
        tuning.Add([.. Feel.Rules.Where(d => d.Key is "setSailWork" or "turnThatStops" or "reducedSailSpeed")], Retune);
        tuning.Swapping(Retune);
    }

    private void Retune()
    {
        Send(new Command.SetTuning(Data));
        Send(new Command.Refit(0, Classes[Choices[choice].Class]));
    }

    private void Launch(Vec2 at, double heading, ClockSpeed pace)
    {
        // Keep a wind that was fixed by hand, so ships can be compared in the same conditions.
        var held = World is { Wind.Held: true } ? new Command.HoldWind(World.Wind.From, World.Wind.Strength) : null;
        var next = new Sim.World(Data, LoadSea("openWater"), seed: 1690);
        next.AddShip(Classes[Choices[choice].Class], at, heading);
        Open(next, (Choices[choice].Class, Choices[choice].Colour));
        Send(new Command.SetClock(pace));
        if (held is not null) Send(held);
    }

    protected override void ReadInput(float delta)
    {
        base.ReadInput(delta);
        if (Input.IsActionJustPressed("pace"))
            Send(new Command.SetClock(World.Clock == ClockSpeed.Travel ? ClockSpeed.Engagement : ClockSpeed.Travel));
        if (!Input.IsActionJustPressed("next_ship")) return;
        choice = (choice + 1) % Choices.Length;
        Launch(Player.Position, Player.Heading, World.Clock);
    }

    protected override void ShowHud(float delta)
    {
        Playtest.Count(Choices[choice].Class, delta / 60);
        dial.Show(Player, World.Wind.From, World.Wind.Strength, Rig.Yaw);
        title.Text = Player.Class.Name;
        var share = Player.Speed / Player.Class.Speed;
        state.Text = $"{(Player.Sail == Sail.Full ? "Full sail" : "Reduced sail")}, {(World.Clock == ClockSpeed.Travel ? "travel" : "battle")} pace\n"
            + (Player.InIrons ? "Too close to the wind, and drifting back"
                : Player.InShoals && Player.Class.Draught != Draught.Shallow ? "Dragging through shallows"
                : share > 0.95 ? "Flying" : share > 0.7 ? "Making good speed" : share > 0.35 ? "Making way" : "Barely moving");
    }
}
