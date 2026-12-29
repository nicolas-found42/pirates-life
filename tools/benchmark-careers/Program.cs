using System.Diagnostics;
using System.Globalization;
using System.Runtime;
using System.Security.Cryptography;
using System.Text;
using OnTheAccount.Sim;
using OnTheAccount.Tests;

var endings = args.FirstOrDefault() == "endings";
var years = 32;
if (args.Length > 4 || (!endings && !Positive(0, 32, out years)) || !Positive(1, 18, out var careerCount) ||
    !Positive(2, Math.Min(18, careerCount), out var workerCount) || workerCount > careerCount)
{
    Console.Error.WriteLine("Usage: dotnet run -c Release --project tools/benchmark-careers -- [years|endings [careers [workers [snapshot-directory]]]]");
    return 2;
}

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
using var process = Process.GetCurrentProcess();
var boot = Stopwatch.StartNew();
var rules = GameData.Rules;
var start = new DateOnly(rules.Data.Start.Year, 3, 1);
if (years > Career.LastDay.Year - start.Year || start.AddYears(years) > Career.LastDay)
{
    Console.Error.WriteLine($"The requested run exceeds the final career date of {Career.LastDay:yyyy-MM-dd}.");
    return 2;
}

var end = endings ? Career.LastDay.AddDays(1) : start.AddYears(years);
var days = end.DayNumber - start.DayNumber;
Console.WriteLine($"CPUs={Environment.ProcessorCount} serverGC={GCSettings.IsServerGC} dataSeconds={boot.Elapsed.TotalSeconds:F3}");
boot.Restart();
Run(101, 150);
Run(102, 150);
Console.WriteLine($"warmupSeconds={boot.Elapsed.TotalSeconds:F3}");

var results = new Result[careerCount];
using var ready = new CountdownEvent(workerCount);
using var gate = new ManualResetEventSlim(false);
var next = workerCount;
var workers = Enumerable.Range(0, workerCount).Select(worker => Task.Factory.StartNew(() =>
{
    ready.Signal();
    gate.Wait();
    for (var i = worker; i < careerCount; i = Interlocked.Increment(ref next) - 1)
        results[i] = Run(i + 1, days, endings);
}, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();

ready.Wait();
var allocated = GC.GetTotalAllocatedBytes(precise: true);
var collections = GC.CollectionCount(0);
var cpu = process.TotalProcessorTime;
var timer = Stopwatch.StartNew();
gate.Set();
Task.WaitAll(workers);
timer.Stop();
var wallSeconds = timer.Elapsed.TotalSeconds;
var cores = (process.TotalProcessorTime - cpu).TotalSeconds / wallSeconds;
allocated = GC.GetTotalAllocatedBytes(precise: true) - allocated;
collections = GC.CollectionCount(0) - collections;
process.Refresh();
var span = endings ? $"through={Career.LastDay:yyyy-MM-dd}" : $"years={years}";
var simulatedYears = endings ? days / 365.2425 : years;
Console.WriteLine($"{span} careers={careerCount} workers={workerCount} wallSeconds={wallSeconds:F3} " +
    $"yearsPerSecond={simulatedYears * careerCount / wallSeconds:F3} careersPerMinute={careerCount * 60.0 / wallSeconds:F3}");
Console.WriteLine($"averageCores={cores:F2} rssMiB={process.WorkingSet64 / 1048576.0:F1} allocatedBytes={allocated} gen0Collections={collections} " +
    $"ticks={results.Sum(result => result.Career.World.Tick)} captures={results.Sum(result => result.Captures)}");

var directory = args.Length == 4 ? Directory.CreateDirectory(args[3]).FullName : null;
for (var i = 0; i < results.Length; i++)
{
    var seed = i + 1;
    var result = results[i];
    var career = result.Career;
    var canSave = career.CanSave;
    // A bot can cross the horizon during an engagement. Record the state there without playing extra turns.
    var snapshot = canSave ? career.Save() : DataFile.Write(career.State) + "\n" + DataFile.Write(career.World.Save());
    if (endings)
    {
        if (career.Epilogue is not { Automatic: true, Age: 52 } ending || ending.Date != Career.LastDay ||
            Career.Load(rules, snapshot, $"Seed {seed}").Save() != snapshot)
            throw new InvalidOperationException($"Seed {seed} did not produce a stable automatic ending.");
        Console.WriteLine($"seed={seed} difficulty={career.State.Difficulty} specialty={career.State.Profile.Specialty} " +
            $"pardon={career.State.RoyalPardon} fame={ending.Score:F2} ending=\"{ending.Title}\"");
    }
    var bytes = Encoding.UTF8.GetBytes(snapshot);
    var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
    Console.WriteLine($"seed={seed} date={career.Date:yyyy-MM-dd} day={career.Day:R} ticks={career.World.Tick} " +
        $"turns={result.Turns} captures={result.Captures} wealth={result.Wealth:R} earned={result.Earned:R} " +
        $"seconds={result.Seconds:F3} format={(canSave ? "career" : "state-and-world")} sha256={hash}");
    if (directory is not null)
    {
        var extension = canSave ? "career" : "jsonl";
        using var file = File.Open(Path.Combine(directory, $"{seed}.{extension}"), FileMode.CreateNew);
        file.Write(bytes);
    }
}
return 0;

bool Positive(int index, int fallback, out int value)
{
    value = fallback;
    return args.Length <= index || int.TryParse(args[index], NumberStyles.None, CultureInfo.InvariantCulture, out value) && value > 0;
}

Result Run(int seed, int stopDay, bool throughEnding = false)
{
    var careerTimer = Stopwatch.StartNew();
    var i = seed - 1;
    var career = throughEnding
        ? new Career(rules, (ulong)seed, true, $"Crew {seed}",
            new CaptainProfile((Gender)(seed % 2), i % 3, Career.Crowns[i % 4], (Specialty)(1 + i % 5)), (Difficulty)(i % 4))
        : new Career(rules, (ulong)seed);
    var bot = new CareerBot(career, raids: seed % 2 == 1);
    long turns = 0;
    var stuck = 0;
    while (throughEnding ? !career.Retired : career.Day < stopDay)
    {
        var before = career.Day;
        bot.Turn();
        stuck = career.Day == before ? stuck + 1 : 0;
        if (stuck > 5000 || ++turns > stopDay * 4000L)
            throw new InvalidOperationException($"Seed {seed} stalled on day {career.Day:R}.");
    }

    return new(career, careerTimer.Elapsed.TotalSeconds, turns, bot.Captures.Count, bot.Wealth, bot.Earned);
}

readonly record struct Result(Career Career, double Seconds, long Turns, int Captures, double Wealth, double Earned);
