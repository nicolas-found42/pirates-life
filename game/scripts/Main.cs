using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Start screen. For now it only shows that the rules library runs inside Godot.</summary>
public partial class Main : Control
{
    private readonly Label status = new();
    private World world = null!;

    public override void _Ready()
    {
        world = new World(GameData.Load<Tuning>("tuning.json"), seed: 1690);
        AddChild(new ColorRect { Color = new Color("173a45"), AnchorRight = 1, AnchorBottom = 1 });
        status.SetAnchorsPreset(LayoutPreset.FullRect);
        status.HorizontalAlignment = HorizontalAlignment.Center;
        status.VerticalAlignment = VerticalAlignment.Center;
        status.AddThemeFontSizeOverride("font_size", 28);
        AddChild(status);
        DevCapture.AttachIfRequested(this);
    }

    public override void _PhysicsProcess(double delta)
    {
        world.Step();
        status.Text = $"On the Account\n\nDay {world.Day:0} · wind from {world.Wind.From:0}°, strength {world.Wind.Strength:0.00}";
    }
}
