using System.Globalization;
using System.Text.Json;

namespace CareerCompliance;

internal static partial class Probe
{
    private static int Main(string[] args)
    {
        if (args.Length != 2 || args[0] is not ("fast" or "nightly"))
        {
            Console.Error.WriteLine("Usage: CareerCompliance <fast|nightly> <observations.json>");
            return 2;
        }
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        var output = Path.GetFullPath(args[1]);
        var observations = args[0] == "nightly" ? Nightly() : Fast(Path.GetDirectoryName(output)!);
        var checks = observations.ToArray();
        if (checks.Length == 0 || checks.Select(check => check.Id).Distinct().Count() != checks.Length)
            throw new InvalidOperationException("Career observations must be nonempty and unique.");
        using var file = File.Open(output, FileMode.CreateNew);
        JsonSerializer.Serialize(file, checks, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true,
        });
        return 0;
    }

    private sealed record Observation(string Id, object? Expected, object Actual, string Source, object Design);
}
