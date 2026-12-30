using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Sets up careers for development, from the command line.</summary>
public static class Rehearsal
{
    /// <summary>
    /// `--seed=3` picks the career, `--open=name` opens a save, `--at=x,z,heading` puts the flagship at sea, `--storm=300` brings
    /// a storm that far east of her (`--squall` for a fair wind), `--hour=0.8` sets the time of day `--ships=8` gathers others round, `--near=60`
    /// says how close, and `--morale=1` and `--rich` do what they say. `--standing=spain:-60,england:30` and `--rank=england:2`
    /// set what nations think, `--renown=80,70` sets fear and word, `--flag=black` or `--flag=france` raises one, and
    /// `--call=portRoyal` puts into a port. `--take` accepts the first work on offer there, and `--sail` leaves again.
    /// </summary>
    public static Career Career()
    {
        var career = DevCapture.Argument("open") is { } name ? Session.Open(name) : new Career(Session.Rules, ulong.Parse(DevCapture.Argument("seed") ?? "3"));
        if (DevCapture.Argument("at") is { } at)
        {
            var parts = at.Split(',').Select(p => (double)p.ToFloat()).ToArray();
            career.Stand(new Vec2(parts[0], parts[1]), parts.Length > 2 ? parts[2] : 90);
        }

        foreach (var (nation, points) in Nations("standing")) career.State.Standing[nation] = points;
        foreach (var (nation, rank) in Nations("rank")) career.With(nation).Rank = (int)rank;
        if (DevCapture.Argument("renown")?.Split(',') is [var fear, var word]) (career.State.Renown.Fear, career.State.Renown.Word) = (fear.ToFloat(), word.ToFloat());
        if (DevCapture.Argument("call") is { } port)
        {
            if (career.State.InPort is not null) career.LeavePort();
            career.Stand(career.Rules.Chart.Places[port], 0);
            career.EnterPort();
            if (DevCapture.Argument("take") is { } kind && career.Offers.FirstOrDefault(o => o.Kind.ToString().Equals(kind, StringComparison.OrdinalIgnoreCase)) is { } work) career.Accept(work);
            if (DevCapture.Argument("sail") is not null) career.LeavePort();
        }

        if (DevCapture.Argument("flag") is { } flag)
            career.Hoist(Enum.TryParse<Colours>(flag, true, out var kind) ? new Ensign(kind) : new Ensign(Colours.Nation, Enum.Parse<Nation>(flag, true)));
        if (DevCapture.Argument("ships") is { } ships) career.Muster(ships.ToInt() + 1, DevCapture.Argument("near")?.ToFloat() ?? 260);
        if (DevCapture.Argument("hour") is { } hour) career.Step(new Command.SetHour(hour.ToFloat()));
        if (DevCapture.Argument("squall") is { } fair) career.Step(new Command.Brew(career.Player.Position + new Vec2(fair.ToFloat(), 0), 420, 600, Fair: true));
        if (DevCapture.Argument("storm") is { } storm) career.Step(new Command.Brew(career.Player.Position + new Vec2(storm.ToFloat(), 0), 420, 600));
        if (DevCapture.Argument("morale") is { } morale) career.Company.Morale = morale.ToFloat();
        if (DevCapture.Argument("rich") is not null) (career.Company.Chest, career.Company.Fortune) = (12000, 3000);
        if (DevCapture.Argument("gear") == "2")
        {
            career.State.Equipment[Gear.Sword] = 2;
            career.State.Equipment[Gear.Pistol] = 2;
            career.State.Equipment[Gear.Jacket] = 2;
            career.State.Equipment[Gear.Armor] = 2;
        }
        if (DevCapture.Argument("prep") is { } prep && Enum.TryParse<BoardingPreparation>(prep, true, out var order))
            career.PrepareBoarding(order);
        if (DevCapture.Argument("rehearse") is "boarding")
        {
            if (career.State.InPort is not null) career.LeavePort();
            career.State.Peace = double.MaxValue;
            career.Muster(80, 220);
            var foe = career.World.Ships
                .Where(s => s != career.Player && s.Guns >= 16 && career.VesselOf(s) is { Temper: "steady" or "proud" or "wily" })
                .OrderByDescending(s => s.Guns)
                .FirstOrDefault()
                ?? career.World.Ships.Where(s => s != career.Player).OrderByDescending(s => s.Guns).FirstOrDefault();
            if (foe is not null)
            {
                career.Stand(foe.Position + new Vec2(1, 0), foe.Heading);
                career.Step(new Command.CutClock(true), new Command.Engage(foe.Id, WithGunfire: false));
                career.Stand(foe.Position + new Vec2(1, 0), foe.Heading);
                career.Step();
            }
        }
        return career;
    }

    private static IEnumerable<(Nation, double)> Nations(string argument) => (DevCapture.Argument(argument) ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)
        .Select(p => p.Split(':')).Select(p => (Enum.Parse<Nation>(p[0], true), (double)p[1].ToFloat()));
}

/// <summary>
/// At least twelve other ships in a storm at dusk off Baracoa, with the frame times measured. It prints them and
/// quits: `-- --scene=stress`. Sixty frames a second is 16.7 ms.
/// </summary>
public partial class StressStage() : CareerStage(Gather())
{
    private const double Settling = 3, Seconds = 15;
    private readonly List<double> frames = [];
    private double clock;
    private int fewest = int.MaxValue;
    private double mildest = 1;
    private ulong previous;

    private static Career Gather()
    {
        var career = new Career(Session.Rules, 12);
        career.Stand(new Vec2(900, -760), 270);
        // Sail at battle pace so that the convoy stays together for the whole measurement.
        // Keep the original 15 neighbours for comparisons. --ships counts the other ships, as in Rehearsal.
        var others = DevCapture.Argument("ships")?.ToInt() ?? 15;
        career.Muster(others + 1, 135);
        career.Step(new Command.CutClock(true), new Command.SetClock(ClockSpeed.Engagement),
            new Command.SetHour(0.66), new Command.Brew(career.Player.Position, 900, 3600));
        career.Step([.. career.World.Ships.Select(s => new Command.SetSail(s.Id, Sail.Reduced))]);
        return career;
    }

    public override void _Ready()
    {
        base._Ready();
        // Measure what the machine can do, and not how fast the screen asks for it.
        Rig.Distance = 500;
        Rig.Snap();
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        var now = Time.GetTicksUsec();
        if (previous == 0) previous = now;
        var elapsed = (now - previous) / 1e6;
        previous = now;
        clock += elapsed;
        if (clock > Settling)
        {
            frames.Add(elapsed * 1000);
            fewest = Math.Min(fewest, InSight.Count());
            mildest = Math.Min(mildest, World.Weather!.Fury(Player.Position));
        }

        if (clock < Settling + Seconds || DevCapture.Argument("capture") is not null) return;
        frames.Sort();
        double At(double share) => frames[(int)Math.Ceiling(frames.Count * share) - 1];
        var tested = fewest >= 12 && mildest >= 0.8 && DisplayServer.GetName() != "headless";
        var holds = At(0.99) < 1000.0 / 60;
        GD.Print($"stress: at least {fewest} other ships in sight, storm strength ≥ {mildest:0.00}, {frames.Count} frames, {frames.Count * 1000 / frames.Sum():0} fps. "
            + $"Milliseconds: median {At(0.5):0.0}, p95 {At(0.95):0.0}, p99 {At(0.99):0.0}, worst {At(1):0.0}. "
            + (!tested ? "Invalid run." : holds ? "Holds 60." : "Does not hold 60."));
        Sound.Finish(GetTree(), tested && holds ? 0 : 1);
    }
}
