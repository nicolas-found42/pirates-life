using Godot;
using OnTheAccount.Sim;
using Side = OnTheAccount.Sim.Side;

namespace OnTheAccount.Game;

/// <summary>Fans on the water showing where each side of the player's ship can shoot, and how loaded it is.</summary>
public partial class GunArcs : MeshInstance3D
{
    private const int Slices = 14;
    private const float Height = 1.6f; // just above the swell
    private readonly ImmediateMesh fan = new();

    public GunArcs()
    {
        Mesh = fan;
        CastShadow = ShadowCastingSetting.Off;
        MaterialOverride = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            VertexColorUseAsAlbedo = true,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
    }

    public void Show(ShipView view, GunneryTuning tuning, Func<Side, bool> onTarget)
    {
        fan.ClearSurfaces();
        if (view.Ship.Fate != Fate.Afloat) return;
        fan.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        foreach (var side in Enum.GetValues<Side>())
        {
            var battery = view.Ship.Battery(side);
            if (battery.Guns == 0) continue;
            var reach = (float)tuning.Shots[battery.Loaded].Range;
            var colour = !battery.Ready ? new Color(Ui.Ink, 0.10f) : onTarget(side) ? new Color("e0622f", 0.34f) : new Color("f3e7c9", 0.24f);
            Fan(view, side, tuning.Arc, reach * (float)battery.Load, colour);
            if (!battery.Ready) Fan(view, side, tuning.Arc, reach, new Color(Ui.Ink, 0.05f));
        }

        fan.SurfaceEnd();
    }

    private void Fan(ShipView view, Side side, double arc, float reach, Color colour)
    {
        var middle = view.Position with { Y = Height };
        var beam = -Mathf.RadToDeg(view.Rotation.Y) + (side == Side.Port ? -90 : 90);
        Vector3 Edge(int i) => middle + Vec2.FromBearing(beam - arc + 2 * arc * i / Slices, reach).ToScene();
        for (var i = 0; i < Slices; i++)
            foreach (var (point, fade) in new[] { (middle, 0.2f), (Edge(i), 1f), (Edge(i + 1), 1f) })
            {
                fan.SurfaceSetColor(colour with { A = colour.A * fade });
                fan.SurfaceAddVertex(point);
            }
    }
}
