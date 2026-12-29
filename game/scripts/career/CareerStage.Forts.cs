using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class CareerStage
{
    private const double FortSight = 700;
    private FortView? fortView;
    private string? fortDrawn, fortSeen;
    private ulong fortSearchFrame = ulong.MaxValue;

    /// <summary>The nearby battery available to inspect from the helm, or the one already in action.</summary>
    internal string? FortHere
    {
        get
        {
            if (Career.Bombarding is { } inAction) return inAction;
            if (!Career.AtSea) return null;
            var frame = Engine.GetProcessFrames();
            if (fortSearchFrame == frame) return fortSeen;
            fortSearchFrame = frame;
            var best = FortSight;
            fortSeen = null;
            foreach (var (key, harbour) in Career.Rules.Chart.Map.Harbours)
            {
                var gap = (harbour.Anchorage() - Player.Position).Length;
                if (gap >= best || Career.Rules.Data.Towns[key].Haven || !Career.Crowns.Contains(Career.RulerOf(key))) continue;
                best = gap;
                fortSeen = key;
            }

            return fortSeen;
        }
    }

    private bool OpenFortSheet()
    {
        if (World.Engagement is not null || FortHere is not { } port) return false;
        Sheets.Open(new FortSheet(this, port));
        return true;
    }

    internal void ProceedFromFort()
    {
        Halted = false;
        pilot = null;
        if (Career.BatteryShip is { } battery) Target = battery;
    }

    internal void TellShoreOutcome(string message) => hud?.Tell(message, 4);

    private void ShowFort()
    {
        var port = Career.Scene?.Title == "Taking the town" ? fortDrawn : FortHere;
        if (port != fortDrawn)
        {
            fortView?.QueueFree();
            fortView = null;
            fortDrawn = port;
        }

        if (port is null) return;
        if (fortView is null)
        {
            var battery = Career.BatteryAt(port);
            var ground = GetChildren().OfType<Land>().FirstOrDefault()?.HeightAt(battery.Position) ?? 0;
            var foundation = Math.Max(0, ground - 2);
            fortView = new FortView(battery.Position, battery.Heading, battery.HalfArc, battery.Range, foundation);
            AddChild(fortView);
        }

        var batteryShip = Career.Bombarding == port ? Career.BatteryShip : null;
        var works = Career.State.Ports[port].Fort;
        var share = batteryShip is { Class.Guns: > 0 } ? (double)batteryShip.Guns / batteryShip.Class.Guns : 1;
        fortView.Show("Harbour battery", Career.RulerOf(port), share, works <= 0, batteryShip is not null);
    }
}
