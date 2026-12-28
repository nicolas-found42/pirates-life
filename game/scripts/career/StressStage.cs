using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Sets up careers for development, from the command line.</summary>
public static class Rehearsal
{
    /// <summary>
    /// `--seed=3` picks the career, `--open=name` opens a save, `--at=x,z,heading` puts the flagship at sea, `--storm=300` brings
    /// a storm that far east of her, `--hour=0.8` sets the time of day `--ships=8` gathers others round, `--near=60`
    /// says how close, and `--morale=1` and `--rich` do what they say.
    /// </summary>
    public static Career Career()
    {
        var career = DevCapture.Argument("open") is { } name ? Session.Open(name) : new Career(Session.Rules, ulong.Parse(DevCapture.Argument("seed") ?? "3"));
        if (DevCapture.Argument("at") is { } at)
        {
            var parts = at.Split(',').Select(p => (double)p.ToFloat()).ToArray();
            career.Stand(new Vec2(parts[0], parts[1]), parts.Length > 2 ? parts[2] : 90);
        }

        if (DevCapture.Argument("ships") is { } ships) career.Muster(ships.ToInt() + 1, DevCapture.Argument("near")?.ToFloat() ?? 260);
        if (DevCapture.Argument("hour") is { } hour) career.Step(new Command.SetHour(hour.ToFloat()));
        if (DevCapture.Argument("storm") is { } storm) career.Step(new Command.Brew(career.Player.Position + new Vec2(storm.ToFloat(), 0), 420, 600));
        if (DevCapture.Argument("morale") is { } morale) career.Company.Morale = morale.ToFloat();
        if (DevCapture.Argument("rich") is not null) (career.Company.Chest, career.Company.Fortune) = (12000, 3000);
        return career;
    }
}

/// <summary>
/// Twelve ships in a storm at dusk off Tortuga, always the same, with the frame times measured. It prints them and
/// quits: `-- --scene=stress`. Sixty frames a second is 16.7 ms.
/// </summary>
public partial class StressStage() : CareerStage(Gather())
{
    private const double Settling = 3, Seconds = 15;
    private readonly List<double> frames = [];
    private double clock;

    private static Career Gather()
    {
        var career = new Career(Session.Rules, 12);
        career.Stand(new Vec2(900, -760), 270);
        career.Muster(12);
        career.Step(new Command.SetHour(0.66), new Command.Brew(career.Player.Position, 600, 3600));
        return career;
    }

    public override void _Ready()
    {
        base._Ready();
        // Measure what the machine can do, and not how fast the screen asks for it.
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        clock += delta;
        if (clock > Settling) frames.Add(delta * 1000);
        if (clock < Settling + Seconds || DevCapture.Argument("capture") is not null) return;
        frames.Sort();
        double At(double share) => frames[(int)((frames.Count - 1) * share)];
        GD.Print($"stress: {Career.World.Ships.Count} ships, {frames.Count / (frames.Sum() / 1000):0} frames a second. Milliseconds: middle {At(0.5):0.0}, 95 in 100 under {At(0.95):0.0}, 99 in 100 under {At(0.99):0.0}, worst {At(1):0.0}. "
            + (At(0.99) < 1000.0 / 60 ? "Holds 60." : "Does not hold 60."));
        GetTree().Quit(At(0.99) < 1000.0 / 60 ? 0 : 1);
    }
}
