namespace OnTheAccount.Sim;

/// <summary>Optional passage steering. It works the same helm and sails as a player. The caller
/// runs more ordinary ticks per frame in clear water. There is no jump in position or time.</summary>
public sealed class PassagePilot(string destination, string? via = null)
{
    private string? leg = via;
    private long nextLook;
    private double aim;
    private double best = double.MaxValue;
    private long lastGain;

    public string Destination => destination;

    public bool Arrived(World world) => (world.Player.Position - world.Sea.Chart!.Aim(Destination)).Length < 64;

    public string? Stop(World world)
    {
        var chart = world.Sea.Chart!;
        var at = world.Player.Position;
        if (world.Engagement is not null || world.Clock != ClockSpeed.Travel) return "Action stations";
        if (Arrived(world)) return chart.Marks.ContainsKey(Destination) ? "Landmark abeam"
            : chart.Map.Passages.ContainsKey(Destination) ? "Passage reached" : "In the roadstead";
        if (world.Weather?.Storm is { } storm && (storm.Position - at).Length < storm.Radius + 130) return "Storm ahead";
        if (world.Player.Ashore || lastGain != 0 && world.Tick - lastGain > 90 * World.TicksPerSecond) return "Take the helm";
        return null;
    }

    public int Pace(World world)
    {
        var at = world.Player.Position;
        if (world.Sea.Chart!.FromShoal(at) < 38 || (at - world.Sea.Chart.Aim(Destination)).Length < 170) return 1;
        foreach (var captain in world.Captains)
            if (captain.Behaviour != Behaviour.Follower && !captain.InCompany && (captain.Ship.Position - at).Length < 280) return 1;
        return 5;
    }

    public (Command.SetHelm Helm, Command.SetSail Canvas) Orders(World world)
    {
        var ship = world.Player;
        var chart = world.Sea.Chart!;
        if (world.Tick >= nextLook)
        {
            if (leg is not null && (chart.Aim(leg) - ship.Position).Length < 165)
                (leg, best, lastGain) = (null, double.MaxValue, world.Tick);
            var target = leg ?? Destination;
            var left = chart.StillToSail(target, ship.Position);
            if (left < best - 15) (best, lastGain) = (left, world.Tick);
            var nerve = Math.Clamp(((world.Tick - lastGain) * World.TickSeconds - 10) / 15, 0, .7);
            aim = Seamanship.Pilot(world, chart, ship, target, nerve);
            nextLook = world.Tick + 9;
        }
        var sail = chart.FromShoal(ship.Position) < ship.Class.Length * 1.3 ? Sail.Reduced : Sail.Full;
        return (new(ship.Id, Math.Clamp(Angles.Wrap180(aim - ship.Heading) / 20, -1, 1)), new(ship.Id, sail));
    }
}
