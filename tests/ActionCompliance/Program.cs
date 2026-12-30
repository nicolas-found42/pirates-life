using System.Text.Json;
using System.Text.Json.Serialization;
using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

internal static partial class Program
{
    private const string Target = "baracoa";
    private static readonly List<Observation> Results = [];

    private sealed record Observation(
        string Id, object? Expected, object Actual, string Source,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] object? Design,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] double Tolerance,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Complete);

    private static void Main(string[] args)
    {
        if (args.Length != 1) throw new ArgumentException("Supply a JSON results path.");
        PracticeField();
        CampaignLandings();
        ShoreApproaches();
        ActionAudit242To248();
        BoardingOrders();
        FaceOffs();
        Fugitives();
        CareerActionEncounters();
        BoardingAndInfiltration();
        ActionAudit249To253();
        Geography();
        Amnesty();
        WorldAudit219To224();
        ActionAudit254To257();
        if (Results.Count == 0 || Results.Select(row => row.Id).Distinct().Count() != Results.Count)
            throw new InvalidOperationException("Empty or duplicate action observations.");
        File.WriteAllText(args[0], JsonSerializer.Serialize(Results, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true,
        }));
    }

    private static void Measure(int id, string key, object actual, object? expected, object? design, string source,
        double tolerance = 0, bool complete = false) =>
        Results.Add(new($"ACN-{id:000}.action.{key}", expected, actual, source, design, tolerance, complete));

    private static void Control(int id, string key, object actual, object design, string source, double tolerance = 0) =>
        Measure(id, key, actual, null, design, source, tolerance);

    private static SceneChoice Choice(IScene scene, string key) =>
        scene.Now?.Choices.Single(choice => choice.Key == key)
        ?? throw new InvalidOperationException($"Choice {key} has no active scene.");

    private static double Chance(IScene scene, string key) =>
        Choice(scene, key).Chance ?? throw new InvalidOperationException($"No probability is shown for {key}.");

    private static void Require(Reply reply)
    {
        if (!reply.Done) throw new InvalidOperationException(reply.Text);
    }

    private static Career AtTown(int garrison = 0, int fort = 0, ulong seed = 7, bool hostile = false)
    {
        var career = new Career(GameData.Rules, seed);
        career.State.Peace = double.MaxValue;
        AtHarbour(career, Target);
        var town = career.State.Ports[Target];
        town.Garrison = garrison;
        town.Fort = fort;
        if (hostile) career.State.Standing[Nation.Spain] = -100;
        return career;
    }

    private static void AtHarbour(Career career, string port)
    {
        if (career.State.InPort is not null) Require(career.LeavePort());
        var harbour = GameData.Chart.Map.Harbours[port];
        career.Player.MoveTo(harbour.Anchorage(), harbour.Seaward, 0);
    }
}
