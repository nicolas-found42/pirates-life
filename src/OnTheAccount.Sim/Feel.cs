namespace OnTheAccount.Sim;

/// <summary>One number that can be changed while playing.</summary>
public sealed record Dial(string Key, string Name, double Min, double Max, string Format, Func<Feel, double> Read, Action<Feel, double> Write);

/// <summary>What <see cref="Feel"/> keeps between sessions: only the numbers that were changed.</summary>
public sealed record FeelFile
{
    public required Dictionary<string, double> Values { get; init; }

    /// <summary>Changed numbers that are switched off for now, while the starting values are being tried.</summary>
    public required Dictionary<string, double> SetAside { get; init; }
}

/// <summary>
/// The tuning in use: the starting values from the data files, with the player's own changes on top.
/// </summary>
public sealed class Feel
{
    private readonly Tuning startTuning;
    private readonly IReadOnlyDictionary<string, ShipClass> startShips;
    private Dictionary<string, ShipClass> ships = [];
    private Dictionary<string, double> values = [], setAside = [];

    public Feel(Tuning tuning, IReadOnlyDictionary<string, ShipClass> ships)
    {
        (startTuning, startShips, Tuning) = (tuning, ships, tuning);
        Rebuild();
    }

    public Tuning Tuning { get; private set; }
    public IReadOnlyDictionary<string, ShipClass> Ships => ships;
    public FeelFile File => new() { Values = new(values), SetAside = new(setAside) };

    /// <summary>How many numbers differ from the starting values.</summary>
    public int Changed => values.Count;
    public bool HasSetAside => setAside.Count > 0;

    /// <summary>Loading, aiming, ranges, damage and sail handling, for every ship.</summary>
    public static IReadOnlyList<Dial> Rules { get; } =
    [
        Gun("secondsToLoad", "Seconds to load", 1, 20, g => g.SecondsToLoad, (g, v) => g with { SecondsToLoad = v }, "0.#"),
        Gun("aimHelp", "Guns swing to aim (°)", 0, 45, g => g.AimHelp, (g, v) => g with { AimHelp = v }, "0"),
        Gun("spread", "Spread of shot (°)", 0, 20, g => g.Spread, (g, v) => g with { Spread = v }, "0.#"),
        Range(Shot.Round), Range(Shot.Chain), Range(Shot.Grape),
        Gun("menPerHit", "Men lost to a hit", 0, 12, g => g.MenPerHit, (g, v) => g with { MenPerHit = v }, "0.#"),
        Gun("enemyLuck", "Her chance to hit ×", 0.05, 1, g => g.EnemyLuck, (g, v) => g with { EnemyLuck = v }),
        Gun("rakeBonus", "Raking damage ×", 1, 4, g => g.RakeBonus, (g, v) => g with { RakeBonus = v }),
        Gun("closeBonus", "Close range damage ×", 1, 4, g => g.CloseBonus, (g, v) => g with { CloseBonus = v }),
        Gun("speedLostWithSails", "Speed lost with all sails", 0, 1, g => g.SpeedLostWithSails, (g, v) => g with { SpeedLostWithSails = v }),
        Sailing("setSailWork", "Work to set sail", 0, 60, s => s.SetSailWork, (s, v) => s with { SetSailWork = v }, "0.#"),
        Sailing("turnThatStops", "Turn that stops a ship (°/s)", 20, 200, s => s.TurnThatStops, (s, v) => s with { TurnThatStops = v }, "0"),
        Sailing("reducedSailSpeed", "Speed on reduced sail ×", 0.2, 1, s => s.ReducedSailSpeed, (s, v) => s with { ReducedSailSpeed = v }),
    ];

    /// <summary>The numbers of one ship.</summary>
    public static Dial[] ShipDials(string ship) =>
    [
        OfShip(ship, "speed", "speed", 3, 40, s => s.Speed, (s, v) => s with { Speed = v }, "0.#"),
        OfShip(ship, "turning", "turning (° a second)", 3, 100, s => s.Turning, (s, v) => s with { Turning = v }, "0"),
        OfShip(ship, "reducedTurning", "turning, reduced sail ×", 1, 3, s => s.ReducedTurning, (s, v) => s with { ReducedTurning = v }),
        OfShip(ship, "hull", "hits to sink", 2, 60, s => s.Hull, (s, v) => s with { Hull = v }, "0"),
        OfShip(ship, "rigging", "hits to dismast", 2, 60, s => s.Rigging, (s, v) => s with { Rigging = v }, "0"),
    ];

    public double Read(Dial dial) => dial.Read(this);

    public void Set(Dial dial, double value)
    {
        values[dial.Key] = Math.Clamp(value, dial.Min, dial.Max);
        dial.Write(this, values[dial.Key]);
    }

    /// <summary>Swaps between the player's own values and the starting ones, so the two can be compared.</summary>
    public void Swap()
    {
        (values, setAside) = (setAside, values);
        Rebuild();
    }

    /// <summary>Restores what an earlier session saved. Numbers this version doesn't know are dropped.</summary>
    public void Restore(FeelFile file)
    {
        Dictionary<string, double> Known(Dictionary<string, double> saved) => saved.Where(s => AllDials().Any(d => d.Key == s.Key)).ToDictionary();
        (values, setAside) = (Known(file.Values), Known(file.SetAside));
        Rebuild();
    }

    private IEnumerable<Dial> AllDials() => Rules.Concat(startShips.Keys.SelectMany(ShipDials));

    private void Rebuild()
    {
        (Tuning, ships) = (startTuning, startShips.ToDictionary());
        foreach (var dial in AllDials())
            if (values.TryGetValue(dial.Key, out var value)) Set(dial, value);
    }

    private static Dial Gun(string key, string name, double min, double max, Func<GunneryTuning, double> read, Func<GunneryTuning, double, GunneryTuning> write, string format = "0.##") =>
        new(key, name, min, max, format, f => read(f.Tuning.Gunnery), (f, v) => f.Tuning = f.Tuning with { Gunnery = write(f.Tuning.Gunnery, v) });

    private static Dial Sailing(string key, string name, double min, double max, Func<SailingTuning, double> read, Func<SailingTuning, double, SailingTuning> write, string format = "0.##") =>
        new(key, name, min, max, format, f => read(f.Tuning.Sailing), (f, v) => f.Tuning = f.Tuning with { Sailing = write(f.Tuning.Sailing, v) });

    private static Dial Range(Shot shot) => Gun($"{shot.ToString().ToLowerInvariant()}Range", $"{shot} shot range (m)", 30, 600,
        g => g.Shots[shot].Range, (g, v) => WithShot(g, shot, s => s with { Range = v }), "0");

    private static GunneryTuning WithShot(GunneryTuning guns, Shot shot, Func<ShotData, ShotData> change) =>
        guns with { Shots = new(guns.Shots) { [shot] = change(guns.Shots[shot]) } };

    private static Dial OfShip(string ship, string key, string name, double min, double max, Func<ShipClass, double> read, Func<ShipClass, double, ShipClass> write, string format = "0.##") =>
        new($"{ship}.{key}", $"{char.ToUpperInvariant(ship[0])}{ship[1..]} {name}", min, max, format, f => read(f.ships[ship]), (f, v) => f.ships[ship] = write(f.ships[ship], v));
}
