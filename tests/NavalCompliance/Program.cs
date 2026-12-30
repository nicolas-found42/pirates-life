using System.Text.Json;
using OnTheAccount.Sim;

internal sealed partial class Probe(string dataDirectory)
{
    private static readonly SeaData OpenWater = new() { Radius = 20_000, Islands = [] };
    private readonly List<Dictionary<string, object?>> observations = [];

    private readonly Tuning tuning = Load<Tuning>(dataDirectory, "tuning.json");
    private readonly Dictionary<string, ShipClass> ships = Load<Dictionary<string, ShipClass>>(dataDirectory, "ships.json");
    private readonly WeatherTuning weather = Load<WeatherTuning>(dataDirectory, "weather.json");
    private readonly CareerData careerData = Load<CareerData>(dataDirectory, "career.json");

    private static T Load<T>(string directory, string name) => DataFile.Load<T>(Path.Combine(directory, name));

    public static int Main(string[] args)
    {
        if (args.Length != 2)
        {
            Console.Error.WriteLine("Usage: NavalCompliance DATA_DIR RESULTS_JSON");
            return 2;
        }

        var probe = new Probe(args[0]);
        probe.GunneryChecks();
        probe.SailingChecks();
        probe.CareerChecks();
        probe.MoreChecks();
        probe.PursuitChecks();
        probe.FleetScenarios();
        probe.Audit200To206Checks();
        probe.Audit207To212Checks();
        if (probe.observations.Count == 0) throw new InvalidOperationException("No naval findings");
        if (probe.observations.Select(observation => observation["id"]).Distinct().Count() != probe.observations.Count)
            throw new InvalidOperationException("Duplicate naval check IDs");
        File.WriteAllText(args[1], JsonSerializer.Serialize(probe.observations));
        return 0;
    }

    private void Observe(string id, string check, object? expected, object actual, string source,
        object? design = null, double? tolerance = null, string? unit = null)
    {
        var observation = new Dictionary<string, object?>
        {
            ["id"] = $"{id}.sim.{check}",
            ["expected"] = expected,
            ["actual"] = actual,
            ["source"] = source,
        };
        if (design is not null) observation.Add("design", design);
        if (tolerance.HasValue) observation.Add("tolerance", tolerance.Value);
        if (unit is not null) observation.Add("unit", unit);
        observations.Add(observation);
    }

    private World Ocean(ulong seed, GunneryTuning? guns = null) =>
        new(tuning with { Wind = tuning.Wind with { Gusts = 0 }, Gunnery = guns ?? tuning.Gunnery }, OpenWater, seed);

    private static void Step(World world, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++) world.Step();
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
