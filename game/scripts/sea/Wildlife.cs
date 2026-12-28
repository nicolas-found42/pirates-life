using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Gulls wheel above the beach. Out at sea a pod sometimes rides the bow wave.</summary>
public partial class Wildlife(Chart chart) : Node3D
{
    private readonly List<Node3D> gulls = [], dolphins = [];
    private float clock;
    private ShipView? flagship;
    private Vector3 beach;
    private Sky sky = null!;

    public override void _Ready()
    {
        sky = GetParent().GetParent().GetChildren().OfType<Sky>().Single();
        for (var i = 0; i < 5; i++)
        {
            var bird = Art.Model("towns/gull");
            AddChild(bird);
            gulls.Add(bird);
            if (i >= 3) continue;
            var dolphin = Art.Model("towns/dolphin");
            AddChild(dolphin);
            dolphins.Add(dolphin);
        }
    }

    public override void _Process(double delta)
    {
        if (!IsInstanceValid(flagship)) flagship = GetParent().GetParent().GetChildren().OfType<ShipView>().FirstOrDefault(v => v.Ship.Id == 0);
        Visible = !Options.Now.CalmCamera && flagship is not null && Swell.Now < 1.35f && sky.Daylight;
        if (!Visible || flagship is null) return;
        clock += (float)delta;
        var ship = flagship.Ship;
        var shore = chart.FromShore(ship.Position);
        if (shore < 170 && (beach == Vector3.Zero || beach.DistanceTo(flagship.Position) > 195))
            beach = (ship.Position - chart.Seaward(ship.Position) * (shore - 19)).ToScene(22);
        for (var i = 0; i < gulls.Count; i++)
        {
            var a = clock * (0.41f + i * 0.03f) + i * 1.3f;
            var gull = gulls[i];
            gull.Visible = shore < 170;
            gull.Position = beach + new Vector3(19 * Mathf.Cos(a), i * 1.42f + 2 * Mathf.Sin(2 * a), 19 * Mathf.Sin(a));
            gull.Rotation = new Vector3(0, -a + Mathf.Pi, -0.25f + 0.14f * Mathf.Sin(a));
        }
        if (shore >= 170) beach = Vector3.Zero;
        for (var i = 0; i < dolphins.Count; i++)
        {
            var dolphin = dolphins[i];
            dolphin.Visible = shore > 205 && ship.Speed > 2 && (clock + 4) % 51 < 15;
            if (!dolphin.Visible) continue;
            var a = clock * 2.25f - 0.73f * i;
            var at = ship.Position + Vec2.FromBearing(ship.Heading, 13 + 4 * i + 3 * Mathf.Sin(a))
                + Vec2.FromBearing(ship.Heading + 90, (i == 1 ? -1 : 1) * (7 + i * 2));
            var y = Swell.HeightAt((float)at.X, (float)at.Z, clock, Swell.Now);
            dolphin.Position = at.ToScene(y + 2.3f * Mathf.Cos(a) - 1.3f);
            dolphin.Rotation = new Vector3(-0.51f * Mathf.Sin(a), Mathf.DegToRad((float)-ship.Heading), 0);
        }
    }
}
