using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Try every ship in the same breeze, without starting or changing a career.</summary>
public partial class SeaTrials : SeaStage
{
    private readonly string[] ships = [.. Classes.Keys];
    private readonly WindDial dial = new();
    private Label title = null!, figures = null!, progress = null!, sailing = null!;
    private int choice;

    public override void _Ready()
    {
        base._Ready();
        var card = new VBoxContainer();
        Hud.Panel(Control.LayoutPreset.TopLeft).AddChild(card);
        progress = card.Text(size: 16, colour: Ui.Faded);
        title = card.Text(size: 32);
        figures = card.Text(size: 18);
        var row = new HBoxContainer();
        card.AddChild(row);
        // The shoulder buttons and bracket keys turn the pages. Leave the sticks and arrows free to sail.
        foreach (var (label, act) in new (string, Action)[] {
            ("Previous", () => Select(choice - 1)), ("Next", () => Select(choice + 1)), ("Menu", () => GetTree().ChangeSceneToFile("res://main.tscn")) })
        {
            var button = row.Button(label, act, 16);
            button.FocusMode = Control.FocusModeEnum.None;
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            button.Alignment = HorizontalAlignment.Center;
        }
        var instruments = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        Hud.Panel(Control.LayoutPreset.BottomLeft).AddChild(instruments);
        instruments.AddChild(dial);
        sailing = instruments.Text(size: 17);
        sailing.VerticalAlignment = VerticalAlignment.Center;
        const string help = "[tab_left]  [tab_right]   Change ship\n[helm_port]  [helm_starboard]   Steer\n[sail_full]  [sail_reduced]   Set or reef sails\n[camera_left]  [camera_right]   Turn camera\n[camera_in]  [camera_out]   Zoom\n[back]   Menu";
        Hud.Panel(Control.LayoutPreset.BottomRight).Hint(help, "[tab_left]  [tab_right]   Change ship\nLeft stick   Steer\nD-pad up / down   Set or reef sails\nRight stick   Camera and zoom\n[back]   Menu", 16);
        Rig.Tilt = 26;
        Rig.Yaw = 55;
        Rig.DistanceLimits = new Vector2(45, 600);
        Select(Math.Max(0, Array.IndexOf(ships, DevCapture.Argument("ship") ?? "sloop")));
        Rig.Snap();
    }

    private void Select(int index)
    {
        choice = (index + ships.Length) % ships.Length;
        var key = ships[choice];
        var type = Classes[key];
        var sea = new SeaData { Radius = 20000, Islands = [] };
        var world = new Sim.World(Data, sea, seed: 1690);
        world.AddShip(type, default, 0, key);
        world.Step(new Command.HoldWind(90, 1), new Command.CutClock(true), new Command.SetClock(ClockSpeed.Engagement));
        Open(world, (key, "a8472c"));
        Rig.Distance = (float)type.Length * 2.6f + 22;
        Rig.FocusHeight = (float)type.Length * 0.26f;
        progress.Text = $"Sea trials     {choice + 1} of {ships.Length}";
        title.Text = type.Name;
        figures.Text = $"{type.Length:0} m long   •   {type.Draught} draught\n{type.Guns} guns   •   {type.Hold:0} tons   •   {type.MinCrew}–{type.Crew} crew";
    }

    protected override void ReadInput(float delta)
    {
        if (Input.IsActionJustPressed("tab_left")) Select(choice - 1);
        else if (Input.IsActionJustPressed("tab_right")) Select(choice + 1);
        base.ReadInput(delta);
    }

    protected override void ShowHud(float delta)
    {
        dial.Show(Player, World.Wind.From, World.Wind.Strength, Rig.Yaw);
        sailing.Text = $"{(Player.Sail == Sail.Full ? "Full sail" : "Reduced sail")}\n{Player.Speed:0.0} m/s\n{(Player.InIrons ? "In irons" : $"Heading {Player.Heading:000}°")}";
    }
}
