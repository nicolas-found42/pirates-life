using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>A harbour town put together from parts, looking out over its anchorage.</summary>
public partial class Town(HarbourData harbour, Nation nation, Chart chart, Land land) : Node3D
{
    private readonly List<Node3D> flags = [];
    private Sprite3D banner = null!;
    private Node3D? arms;

    /// <summary>What stands where: metres to the right along the shore, metres inland, and degrees turned.</summary>
    private (string Part, float Right, float Inland, float Turn)[] Plan()
    {
        if (nation is Nation.Kalinago or Nation.Miskitu)
            return [("hut_market", 0, 6, 0), ("shack", 18, 18, 8), ("shack", -14, 20, -7), ("palm_clump", 30, 9, 0),
                ("garden", 4, 32, 0), ("banana", -22, 11, 0), ("shack", -35, 25, 15), ("palm", 8, 15, 0)];
        var house = nation switch { Nation.Netherlands or Nation.England => "house_english", Nation.Spain => "house_spanish", Nation.France => "house_french", _ => "shack" };
        var church = nation switch { Nation.England => "church_english", Nation.Spain => "church_spanish", Nation.France or Nation.Netherlands => "chapel_french", _ => "hut_market" };
        List<(string, float, float, float)> plan =
        [
            (church, 2, 23, 0), ("governor_house", -4, 60, 0),
            ("warehouse", -18, -3, 0), ("tavern", 11, -4, 0), ("crane", -32, -22, 0),
            (house, -46, -4, 6), (house, -31, -6, 0), (house, 22, -5, -4), (house, 37, -2, -8),
            (house, -36, 14, 4), (house, -20, 13, 0), (house, 24, 14, -5),
            ("palm", 15, 4, 40),
        ];
        plan.AddRange(nation switch
        {
            Nation.Netherlands => [("windmill", 64, 20, 0), ("windmill", -68, 15, 0), ("warehouse", 45, -4, 0), ("fort_round", -55, 33, 0)],
            Nation.England => [("fort_star", 84, 29, 0), ("windmill", -45, 43, 0)],
            Nation.Spain => [("fort_star", -84, 29, 0), (house, 38, 30, 0), (house, -34, 32, 0)],
            Nation.France => [("fort_round", 70, -6, 0), ("lighthouse", -72, -14, 0), ("hut_market", -8, 4, 0)],
            _ => [("fort_round", 62, 22, 0), ("beached_hulk", -48, -24, 70), (house, -8, 32, 10), ("palm_clump", -26, 4, 20)],
        });
        var cottage = nation switch { Nation.England => "cottage_english", Nation.Spain => "cottage_spanish", Nation.France or Nation.Netherlands => "cottage_french", _ => "cottage_pirate" };
        plan.AddRange([("palm_clump", 51, 11, 0), ("palm_clump", -58, 11, 90), ("cart", 15, -14, 58), ("well", -9, 5, 12), ("garden", -27, 31, -6),
                       ("banana", 33, 11, 66), ("hut_market", -44, -18, 8), ("sea_grape", 44, 7, 0)]);
        var random = new SimRandom((ulong)(harbour.TownX + 16000));
        for (var row = 0; row < 6; row++)
            for (var column = -6; column <= 6; column++)
            {
                var x = column * 16 + (row % 2) * 6;
                var y = 15 + 16 * row;
                if (x * x + y * y > 104 * 104) continue;
                var kind = random.NextDouble() switch
                {
                    < 0.13 => "palm_clump", < 0.23 => "garden", < 0.29 => "tree_clump", < 0.59 => house, _ => cottage,
                };
                plan.Add((kind, x, y, (float)random.Range(-10, 10) + (row == 2 ? 180 : 0)));
            }
        for (var i = 0; i < 28; i++)
            plan.Add((i % 3 == 0 ? "palm" : i % 2 == 0 ? "banana" : "bush", (float)random.Range(-86, 86),
                      (float)random.Range(-14, 76), (float)random.Range(0, 360)));
        return [.. plan];
    }

    public override void _Ready()
    {
        var facing = harbour.Seaward;
        var (ahead, right) = (Vec2.FromBearing(facing), Vec2.FromBearing(facing + 90));
        List<(Vec2 At, float Radius)> sites = [];
        // Reserve space for the large silhouettes before filling the remaining lots.
        static int Order(string name) => name switch
        {
            "fort_star" or "fort_round" or "lighthouse" => 0,
            "church_english" or "church_spanish" or "chapel_french" or "governor_house" or "windmill" => 1,
            "crane" or "warehouse" or "tavern" or "hut_market" or "beached_hulk" => 2,
            _ => 3,
        };
        foreach (var (part, along, inland, turn) in Plan().OrderBy(p => Order(p.Part)))
        {
            var needs = part is "fort_star" ? 30 : part is "governor_house" or "fort_round" ? 14 : part is "crane" or "beached_hulk" or "lighthouse" or "cart" or "hut_market" ? 3 : 8;
            var radius = part switch
            {
                "fort_star" => 40, "fort_round" => 20, "governor_house" => 15, "lighthouse" => 11,
                "church_spanish" or "church_english" or "chapel_french" => 12,
                "bush" or "well" or "cart" or "banana" or "palm" or "sea_grape" => 2,
                "warehouse" => 11, "crane" => 3, "hut_market" or "tavern" => 9, "shack" => 6, _ => 7,
            };
            // Try a few sites along the quay for a public building if the first one is taken.
            for (var trial = 0; trial < (Order(part) < 3 ? 9 : 1); trial++)
            {
                var offset = (trial % 2 == 0 ? 1 : -1) * ((trial + 1) / 2) * 7;
                var spot = harbour.Town() + right * (along + offset) - ahead * inland;
                for (var i = 0; i < 14 && chart.FromShore(spot) > -needs; i++) spot -= ahead * 5;
                if (chart.FromShore(spot) > -needs || sites.Any(s => (spot - s.At).Length < s.Radius + radius)
                    || (spot - harbour.Town()).Length > 104) continue;
                sites.Add((spot, radius));
                Put(part, spot.ToScene(land.HeightAt(spot) - 0.15f), facing + turn);
                break;
            }
        }

        if (harbour.Inland is { } market)
        {
            Put("church_spanish", market.ToScene(land.HeightAt(market)), facing);
            foreach (var gap in new[] { -20, 20 })
            {
                var plot = market + right * gap;
                Put("house_spanish", plot.ToScene(land.HeightAt(plot)), facing);
            }
        }

        // The dock runs out from the beach, to one side of the anchorage.
        var pier = harbour.Town() + right * 27;
        for (var i = 0; i < 36 && chart.FromShore(pier) > -4; i++) pier -= ahead * 2;
        for (var i = 0; i < 36 && chart.FromShore(pier) < -6; i++) pier += ahead * 2;
        Put("dock", pier.ToScene(), facing);
        Put("small_boat", (pier + ahead * 26 + right * 9).ToScene(), facing + 12);
        Put("small_boat", (pier + ahead * 12 - right * 9).ToScene(), facing + 170);
        Put("buoy", (harbour.Anchorage() + right * 46 + ahead * 22).ToScene(), 0);
        Put("buoy", (harbour.Anchorage() - right * 46 + ahead * 22).ToScene(), 0);

        AddChild(new Label3D
        {
            Text = harbour.Inland is null ? harbour.Name : $"{harbour.Name} · landing", Position = harbour.Town().ToScene(58), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FixedSize = true, NoDepthTest = true,
            PixelSize = 0.00078f, FontSize = 44, OutlineSize = 9, Modulate = Ui.PaperLight, OutlineModulate = new Color("1f1710", 0.92f), Font = Ui.Heading, VisibilityRangeEnd = 1300,
        });
        AddChild(banner = new Sprite3D
        {
            Texture = Flags.Of(nation), Position = harbour.Town().ToScene(58), Offset = new Vector2(0, 84), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FixedSize = true,
            NoDepthTest = true, PixelSize = 0.00034f, VisibilityRangeEnd = 1300,
        });
    }

    private void Put(string part, Vector3 at, double facing)
    {
        var model = Land.Model(part);
        foreach (var mesh in Art.Meshes(model)) mesh.VisibilityRangeEnd = part is "cart" or "well" or "garden" ? 640 : 1500;
        if (part == "windmill") arms = model.FindChild("Arms", owned: false) as Node3D;
        AddChild(model);
        (model.Position, model.RotationDegrees) = (at, new Vector3(0, (float)-facing, 0));
        if (model.FindChild("Flag", owned: false) is not Node3D flag) return;
        flags.Add(flag);
        Art.Repaint(flag, "flag", m => (m.AlbedoTexture, m.AlbedoColor, m.VertexColorUseAsAlbedo) = (Flags.Of(nation), Colors.White, false));
    }

    public void Fly(double windFrom, float clock, Vec2 player, Nation ruler)
    {
        if ((player - harbour.Town()).Length > 1850) return;
        if (ruler != nation)
        {
            nation = ruler;
            banner.Texture = Flags.Of(ruler);
            foreach (var flag in flags) Art.Repaint(flag, "flag", m => m.AlbedoTexture = banner.Texture);
        }
        if (arms is not null && !Options.Now.CalmCamera) arms.Rotation = new Vector3(0, 0, clock * 0.36f);
        foreach (var flag in flags) flag.GlobalRotation = new Vector3(0, Mathf.DegToRad((float)-(windFrom + 180)) + Mathf.Sin(clock * 5 + flag.GlobalPosition.X) * 0.1f, 0);
    }
}
