using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>A harbour town put together from parts, looking out over its anchorage.</summary>
public partial class Town(HarbourData harbour, Nation nation, Chart chart, Land land) : Node3D
{
    private readonly List<Node3D> flags = [];

    /// <summary>What stands where: metres to the right along the shore, metres inland, and degrees turned.</summary>
    private (string Part, float Right, float Inland, float Turn)[] Plan()
    {
        var house = nation switch { Nation.England => "house_english", Nation.Spain => "house_spanish", Nation.France => "house_french", _ => "shack" };
        var church = nation switch { Nation.England => "church_english", Nation.Spain => "church_spanish", Nation.France => "chapel_french", _ => "hut_market" };
        List<(string, float, float, float)> plan =
        [
            (house, -44, -4, 6), (house, -29, -6, 0), ("warehouse", -12, -8, 0), ("tavern", 6, -6, 0), (house, 22, -5, -4), (house, 37, -2, -8),
            (house, -36, 14, 4), (house, -20, 13, 0), (church, 2, 17, 0), (house, 24, 14, -5), ("governor_house", -4, 46, 0),
            ("crane", -22, -21, 0), ("palm_clump", 50, 10, 0), ("palm_clump", -56, 8, 90), ("palm", 15, 4, 40),
        ];
        plan.AddRange(nation switch
        {
            Nation.England => [("fort_star", 78, 0, 0), ("windmill", 34, 38, 0)],
            Nation.Spain => [("fort_star", -84, -4, 0), (house, 38, 30, 0), (house, -34, 32, 0)],
            Nation.France => [("fort_round", 70, -6, 0), ("lighthouse", -72, -14, 0), ("hut_market", -8, 4, 0)],
            _ => [("fort_round", 62, 22, 0), ("beached_hulk", -48, -24, 70), (house, -8, 32, 10), ("palm_clump", -26, 4, 20)],
        });
        return [.. plan];
    }

    public override void _Ready()
    {
        var facing = harbour.Seaward;
        var (ahead, right) = (Vec2.FromBearing(facing), Vec2.FromBearing(facing + 90));
        foreach (var (part, along, inland, turn) in Plan())
        {
            var needs = part is "fort_star" ? 30 : part is "governor_house" or "fort_round" ? 14 : part is "crane" or "beached_hulk" or "lighthouse" ? 2 : 8;
            var spot = harbour.Town() + right * along - ahead * inland;
            // Push it inland until it stands on dry ground, and leave it out if there is none.
            for (var i = 0; i < 14 && chart.FromShore(spot) > -needs; i++) spot -= ahead * 5;
            if (chart.FromShore(spot) > -needs) continue;
            Put(part, spot.ToScene(land.HeightAt(spot) - 0.15f), facing + turn);
        }

        // The dock runs out from the beach, to one side of the anchorage.
        var pier = harbour.Town() + right * 27;
        while (chart.FromShore(pier) < -3) pier += ahead * 2;
        Put("dock", pier.ToScene(), facing);
        Put("small_boat", (pier + ahead * 26 + right * 9).ToScene(), facing + 12);
        Put("small_boat", (pier + ahead * 12 - right * 9).ToScene(), facing + 170);
        Put("buoy", (harbour.Anchorage() + right * 46 + ahead * 22).ToScene(), 0);
        Put("buoy", (harbour.Anchorage() - right * 46 + ahead * 22).ToScene(), 0);

        AddChild(new Label3D
        {
            Text = harbour.Name, Position = harbour.Town().ToScene(58), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FixedSize = true, NoDepthTest = true,
            PixelSize = 0.0008f, FontSize = 46, OutlineSize = 16, Modulate = Ui.Paper, OutlineModulate = Ui.Ink, Font = Ui.Heading, VisibilityRangeEnd = 1300,
        });
        AddChild(new Sprite3D
        {
            Texture = Flags.Of(nation), Position = harbour.Town().ToScene(58), Offset = new Vector2(0, 84), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FixedSize = true,
            NoDepthTest = true, PixelSize = 0.00034f, VisibilityRangeEnd = 1300,
        });
    }

    private void Put(string part, Vector3 at, double facing)
    {
        var model = Art.Model($"towns/{part}");
        AddChild(model);
        (model.Position, model.RotationDegrees) = (at, new Vector3(0, (float)-facing, 0));
        if (model.FindChild("Flag", owned: false) is not Node3D flag) return;
        flags.Add(flag);
        Art.Repaint(flag, "flag", m => (m.AlbedoTexture, m.AlbedoColor, m.VertexColorUseAsAlbedo) = (Flags.Of(nation), Colors.White, false));
    }

    public void Fly(double windFrom, float clock)
    {
        foreach (var flag in flags) flag.GlobalRotation = new Vector3(0, Mathf.DegToRad((float)-(windFrom + 180)) + Mathf.Sin(clock * 5 + flag.GlobalPosition.X) * 0.1f, 0);
    }
}
