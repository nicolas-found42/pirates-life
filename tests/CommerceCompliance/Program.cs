using System.Text.Json;
using OnTheAccount.Sim;
using OnTheAccount.Tests;

internal static partial class Probe
{
    private static readonly List<Dictionary<string, object?>> Observations = [];

    private static void Main(string[] args)
    {
        if (args.Length != 2) throw new ArgumentException("Supply the equipment fixture and result paths.");
        var fixture = JsonSerializer.Deserialize<EquipmentFixture>(File.ReadAllText(args[0]),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("Missing equipment fixture.");
        Equipment(fixture);
        Market();
        Story();
        RefugeChase();
        OfficerFollowThrough();
        TavernSightings();
        FleetAndTown();
        More();
        FinalCommerce();
        CommerceAudit188To193();
        Audit194To199();
        if (Observations.Count == 0 || Observations.Select(check => check["id"]).Distinct().Count() != Observations.Count)
            throw new InvalidDataException("Missing observations or duplicate IDs.");
        File.WriteAllText(args[1], JsonSerializer.Serialize(Observations));
    }

    private static void Check(string id, object actual, object? expected, string source,
        object? design = null, double? tolerance = null, string? unit = null)
    {
        var row = new Dictionary<string, object?> { ["id"] = id, ["expected"] = expected, ["actual"] = actual, ["source"] = source };
        if (design is not null) row["design"] = design;
        if (tolerance is not null) row["tolerance"] = tolerance;
        if (unit is not null) row["unit"] = unit;
        Observations.Add(row);
    }

    private static void Invariant(string id, object actual, object design, string source, double? tolerance = null)
        => Check(id, actual, null, source, design, tolerance);

    private static Career Start(ulong seed = 7)
    {
        var career = new Career(GameData.Rules, seed);
        career.State.Peace = double.MaxValue;
        return career;
    }

    private static Career Reload(Career career) => Career.Load(career.Rules, career.Save(), "Commerce compliance");

    private static Reply Call(Career career, string port)
    {
        if (career.State.InPort == port) return Reply.Yes("Already at the fixture port.");
        if (!career.AtSea) Require(career.LeavePort());
        career.Player.MoveTo(GameData.Chart.Places[port], 0, 0);
        return career.EnterPort();
    }

    private static void Require(Reply reply)
    {
        if (!reply.Done) throw new InvalidOperationException(reply.Text);
    }

    private static Ship Lay(Career career, Vessel vessel, Vec2 at, Vec2 apart)
    {
        career.Player.MoveTo(at, 90, 5);
        if (vessel.Ship >= 0) career.World.Find(vessel.Ship)!.MoveTo(at + apart, 90, 5);
        else
        {
            vessel.Lying = false;
            vessel.Position = at + apart;
            vessel.Way = career.Rules.Chart.RouteFrom(vessel.Position, vessel.To);
            vessel.Along = 0;
        }
        career.State.UntilLooked = 0;
        career.Step();
        var hull = career.World.Find(vessel.Ship) ?? throw new InvalidOperationException("The fixture ship did not appear.");
        hull.MoveTo(at + apart, 90, 5);
        return hull;
    }

    private static Settlement Visit(Career career, SettlementKind kind)
    {
        Require(career.LeavePort());
        var site = career.Settlements.First(s => s.Kind == kind);
        career.Stand(career.Rules.Chart.Aim(site.Mark), 0);
        Require(career.VisitSettlement(site));
        return site;
    }
}
