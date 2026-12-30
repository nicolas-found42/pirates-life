using System.Buffers;

namespace OnTheAccount.Sim;

/// <summary>A named sea gap or strait drawn on the chart. Distinct from navigable exits and plotting waypoints.</summary>
public sealed record WaterwayLabel(string Key, string Name, Vec2 Position);

/// <summary>
/// The map turned into something quick to ask: how far a point is from land and from shallow water, and how to sail
/// from one place to another. Ships, the display and the sea's colours all read the same grid.
/// </summary>
public sealed partial class Chart
{
    /// <summary>Eleven named Caribbean sea passages and channels for chart orientation, distinct from passages and waypoints.</summary>
    public static readonly WaterwayLabel[] NamedWaterways =
    [
        new("mona_passage", "Mona Passage", new Vec2(4360, 460)),
        new("windward_passage", "Windward Passage", new Vec2(1380, -640)),
        new("yucatan_channel", "Yucatán Channel", new Vec2(-5100, -1400)),
        new("straits_of_florida", "Straits of Florida", new Vec2(-2350, -2750)),
        new("jamaica_channel", "Jamaica Channel", new Vec2(560, 560)),
        new("old_bahama_channel", "Old Bahama Channel", new Vec2(-950, -2250)),
        new("anegada_passage", "Anegada Passage", new Vec2(6060, 180)),
        new("dominica_passage", "Dominica Passage", new Vec2(7380, 1740)),
        new("martinique_passage", "Martinique Passage", new Vec2(7620, 2240)),
        new("gulf_of_honduras", "Gulf of Honduras", new Vec2(-5620, 1080)),
        new("gulf_of_venezuela", "Gulf of Venezuela", new Vec2(2720, 3540)),
    ];

    public IReadOnlyList<WaterwayLabel> Waterways => NamedWaterways;

    /// <summary>Metres between grid points, and how far the grid runs past the edge of the sea.</summary>
    public const double Cell = 8;
    private const double Margin = 160;

    /// <summary>Metres between the points a route is planned on.</summary>
    private const double Step = 32;

    /// <summary>A route keeps every ship this far from shore, and this far outside shallows where it can.</summary>
    private const double Offing = 31, Sounding = 10;

    private readonly float[] shore, shoal;
    private readonly byte[] weights;
    private readonly Dictionary<string, Vec2> lookouts = [];
    private sealed record Approach(string Key, float[] Cost);
    private readonly Dictionary<string, Lazy<Dictionary<string, double>>> landmarkRuns = [];
    private volatile Approach? latest;
    private readonly Dictionary<string, Vec2[]> routes = [];
    private readonly Dictionary<string, float[]> tolls;

    public Chart(MapData map)
    {
        Map = map;
        (Left, Top) = (map.West - Margin, map.North - Margin);
        Columns = (int)Math.Ceiling((map.East - map.West + 2 * Margin) / Cell) + 1;
        Rows = (int)Math.Ceiling((map.South - map.North + 2 * Margin) / Cell) + 1;
        Across = (int)((map.East - map.West) / Step) + 1;
        Down = (int)((map.South - map.North) / Step) + 1;
        (shore, shoal) = (new float[Columns * Rows], new float[Columns * Rows]);
        Survey();
        ChartRocks();
        Marks = map.Landmarks.Select((mark, i) => (mark, i)).ToDictionary(m => $"mark{m.i}", m => m.mark);
        Places = map.Harbours.ToDictionary(h => h.Key, h => h.Value.Anchorage());
        foreach (var (key, passage) in map.Passages) Places.Add(key, new Vec2(passage.X, passage.Z));
        weights = new byte[Across * Down];
        for (var i = 0; i < weights.Length; i++)
        {
            var at = At(i);
            weights[i] = (byte)(FromShoal(at) switch { < 7 => 0, < 45 => 16, _ => 10 });
        }
        // A pilot may stand out into a favourable current before turning for port.
        // These are waypoints, never destinations for cargo or a ship's home.
        var stations = Places.Concat(map.Waypoints).ToDictionary();
        tolls = stations.AsParallel().ToDictionary(p => p.Key, p => Spread(p.Value, weights));
        PlanRoutes(stations);
        foreach (var (key, mark) in Marks)
        {
            lookouts[key] = Lookout(mark.Spot());
            landmarkRuns[key] = new(() => MeasureFromPorts(key));
        }
    }

    public MapData Map { get; }
    public int Columns { get; }
    public int Rows { get; }

    /// <summary>Position of the first grid point.</summary>
    public double Left { get; }
    public double Top { get; }

    /// <summary>Every harbour and passage by its key.</summary>
    public Dictionary<string, Vec2> Places { get; }
    public IReadOnlyDictionary<string, LandmarkData> Marks { get; }

    // Put the end of a landmark course in navigable water with room to round up,
    // even when the feature is a wreck in the middle of a large bank.
    private Vec2 Lookout(Vec2 feature)
    {
        for (var ring = 64; ring <= 400; ring += 8)
            for (var bearing = 0; bearing < 360; bearing += 10)
            {
                var at = At(Nearest(feature + Vec2.FromBearing(bearing, ring)));
                if (FromShoal(at) >= 48 && float.IsFinite(tolls.Values.First()[Nearest(at)])) return at;
            }
        throw new InvalidDataException($"No safe approach to {feature}");
    }

    // Castaway offers only need distances from fixed ports. Retain those numbers
    // per landmark, rather than one full navigation grid per landmark per career.
    private Dictionary<string, double> MeasureFromPorts(string key)
    {
        var field = Costs(key);
        return Places.ToDictionary(p => p.Key, p => StillToSail(field, p.Value));
    }

    internal double StillFromPort(string from, string to) => landmarkRuns.TryGetValue(to, out var distances)
        ? distances.Value[from] : StillToSail(to, Places[from]);

    internal ReadOnlySpan<float> DistancesTo(string key) => Costs(key);

    // Only the selected landmark needs a distance field. Keeping one for every
    // outlying village would add over 200 MB to a chart.
    private float[] Costs(string key)
    {
        if (tolls.TryGetValue(key, out var fixedCosts)) return fixedCosts;
        var field = latest;
        if (field is null || field.Key != key)
            latest = field = new Approach(key, Spread(lookouts[key], weights));
        return field.Cost;
    }

    /// <summary>Signed shore distance in the coastal band, row by row. Negative on land, saturated beyond 400 metres.</summary>
    public ReadOnlySpan<float> Shore => shore;

    /// <summary>Metres to the nearest shallow water at every grid point. Negative in it.</summary>
    public ReadOnlySpan<float> Shoal => shoal;

    /// <summary>Metres from the nearest shore. Negative on land.</summary>
    public double FromShore(Vec2 at) => Read(shore, at);

    /// <summary>Metres outside the nearest shallows. Negative inside them.</summary>
    public double FromShoal(Vec2 at) => Read(shoal, at);

    /// <summary>The way out to sea from a point near the shore.</summary>
    public Vec2 Seaward(Vec2 at)
    {
        const double d = 6;
        var slope = new Vec2(FromShore(at + new Vec2(d, 0)) - FromShore(at - new Vec2(d, 0)), FromShore(at + new Vec2(0, d)) - FromShore(at - new Vec2(0, d)));
        return slope.Length < 1e-6 ? new Vec2(0, 1) : slope * (1 / slope.Length);
    }

    public Vec2 Inside(Vec2 at) => new(Math.Clamp(at.X, Map.West, Map.East), Math.Clamp(at.Z, Map.North, Map.South));

    /// <summary>The way from one harbour or passage to another, both ends included.</summary>
    public IReadOnlyList<Vec2> Route(string from, string to) =>
        lookouts.ContainsKey(to) ? RouteFrom(Aim(from), to) : routes[$"{from}>{to}"];

    public Vec2 Aim(string key) => Places.TryGetValue(key, out var place) ? place :
        lookouts.TryGetValue(key, out var at) ? at : Map.Waypoints[key];

    /// <summary>True when a deep ship can sail straight from one point to another.</summary>
    public bool Open(Vec2 from, Vec2 to)
    {
        var gap = to - from;
        var steps = Math.Max(1, (int)(gap.Length / Cell));
        for (var i = 0; i <= steps; i++)
            if (FromShoal(from + gap * ((double)i / steps)) < Sounding || FromShore(from + gap * ((double)i / steps)) < Offing) return false;
        return true;
    }

    /// <summary>The nearest point to this one where any ship floats well clear.</summary>
    public Vec2 Clear(Vec2 at)
    {
        at = Inside(at);
        // Tiny lagoons and the Pacific are disconnected from the shipping lanes.
        var connected = tolls.Values.First();
        for (var ring = 0.0; ring < 1500; ring += Step)
            for (var bearing = 0; bearing < 360; bearing += 30)
            {
                var spot = Inside(at + Vec2.FromBearing(bearing, ring));
                if (FromShoal(spot) >= Sounding && FromShore(spot) >= Offing && float.IsFinite(connected[Nearest(spot)])) return spot;
            }

        return Places.Values.MinBy(p => (p - at).Length);
    }

    public bool Outside(Vec2 at) => at.X < Map.West || at.X > Map.East || at.Z < Map.North || at.Z > Map.South;

    /// <summary>
    /// Metres still to sail from a point to a place, going round the land. Shallows count for far more than they
    /// measure. A ship that keeps making this smaller always gets there, however the wind sends her.
    /// </summary>
    public double StillToSail(string to, Vec2 at) => StillToSail(Costs(to), at);

    internal double StillToSail(ReadOnlySpan<float> cost, Vec2 at)
    {
        var x = Math.Clamp((at.X - Map.West) / Step, 0, Across - 1.001);
        var z = Math.Clamp((at.Z - Map.North) / Step, 0, Down - 1.001);
        var (c, r) = ((int)x, (int)z);
        var first = r * Across + c;
        var (west, east) = (1 - x + c, x - c);
        var (north, south) = (1 - z + r, z - r);
        var (sum, weight) = (0.0, 0.0);
        void Include(float toll, double area)
        {
            if (float.IsInfinity(toll)) return; // land
            var w = area + 1e-6;
            (sum, weight) = (sum + toll * w, weight + w);
        }

        Include(cost[first], west * north);
        Include(cost[first + 1], east * north);
        Include(cost[first + Across], west * south);
        Include(cost[first + Across + 1], east * south);
        return weight == 0 ? 1e6 : sum / weight;
    }

    /// <summary>A way from any point on the water to a place, for a ship that has left her route.</summary>
    public Vec2[] RouteFrom(Vec2 at, string to)
    {
        var start = Clear(at);
        var end = Aim(to);
        return [start, .. Trace(Costs(to), start, end), end];
    }

    private double Read(float[] grid, Vec2 at)
    {
        var x = Math.Clamp((at.X - Left) / Cell, 0, Columns - 1.001);
        var z = Math.Clamp((at.Z - Top) / Cell, 0, Rows - 1.001);
        var (c, r) = ((int)x, (int)z);
        var (u, v) = (x - c, z - r);
        var i = r * Columns + c;
        return (grid[i] * (1 - u) + grid[i + 1] * u) * (1 - v) + (grid[i + Columns] * (1 - u) + grid[i + Columns + 1] * u) * v;
    }

    private void Survey()
    {
        List<(float X, float Z, float Dx, float Dz, float Length)> edges = [];
        foreach (var coast in Map.Coasts)
            for (var i = 0; i < coast.Length; i += 2)
            {
                var next = (i + 2) % coast.Length;
                var (dx, dz) = ((float)(coast[next] - coast[i]), (float)(coast[next + 1] - coast[i + 1]));
                edges.Add(((float)coast[i], (float)coast[i + 1], dx, dz, Math.Max(1e-6f, dx * dx + dz * dz)));
            }

        // Scan crossings for the sign, then only measure the part of a row within reach of each edge.
        // No sailing, terrain or depth cue distinguishes distances beyond the coastal band.
        const int reach = 400;
        var lines = edges.ToArray();
        Parallel.For(0, Rows, row =>
        {
            var z = (float)(Top + row * Cell);
            var crossings = lines.Where(l => l.Z > z != l.Z + l.Dz > z).Select(l => l.X + (z - l.Z) / l.Dz * l.Dx).Order().ToArray();
            var start = row * Columns;
            Array.Fill(shore, reach * reach, start, Columns);
            foreach (var l in lines)
            {
                if (z < Math.Min(l.Z, l.Z + l.Dz) - reach || z > Math.Max(l.Z, l.Z + l.Dz) + reach) continue;
                var first = Math.Max(0, (int)((Math.Min(l.X, l.X + l.Dx) - reach - Left) / Cell));
                var last = Math.Min(Columns - 1, (int)((Math.Max(l.X, l.X + l.Dx) + reach - Left) / Cell));
                for (var col = first; col <= last; col++)
                {
                    var (px, pz) = ((float)(Left + col * Cell) - l.X, z - l.Z);
                    var t = Math.Clamp((px * l.Dx + pz * l.Dz) / l.Length, 0, 1);
                    var (ox, oz) = (px - t * l.Dx, pz - t * l.Dz);
                    shore[start + col] = Math.Min(shore[start + col], ox * ox + oz * oz);
                }
            }

            var passed = 0;
            for (var col = 0; col < Columns; col++)
            {
                while (passed < crossings.Length && crossings[passed] < Left + col * Cell) passed++;
                shore[start + col] = MathF.Sqrt(shore[start + col]) * (passed % 2 == 1 ? -1 : 1);
                shoal[start + col] = shore[start + col] - (float)Map.Shoal;
            }
            foreach (var bank in Map.Banks)
            {
                if (Math.Abs(z - bank.Z) > bank.Radius + reach) continue;
                var first = Math.Max(0, (int)((bank.X - bank.Radius - reach - Left) / Cell));
                var last = Math.Min(Columns - 1, (int)((bank.X + bank.Radius + reach - Left) / Cell));
                for (var col = first; col <= last; col++)
                    shoal[start + col] = Math.Min(shoal[start + col], (float)(new Vec2(Left + col * Cell - bank.X, z - bank.Z).Length - bank.Radius));
            }
        });
    }

    // Routes

    private int Across { get; }
    private int Down { get; }
    private Vec2 At(int cell) => new(Map.West + cell % Across * Step, Map.North + cell / Across * Step);
    private int Nearest(Vec2 at) => Math.Clamp((int)Math.Round((at.Z - Map.North) / Step), 0, Down - 1) * Across + Math.Clamp((int)Math.Round((at.X - Map.West) / Step), 0, Across - 1);

    /// <summary>Cost of sailing to a place from every point on the planning grid.</summary>
    private float[] Spread(Vec2 to, byte[] weights)
    {
        var (across, down) = (Across, Down);
        var cost = new float[across * down];
        Array.Fill(cost, float.PositiveInfinity);
        var queue = new PriorityQueue<int, float>();
        var start = Nearest(to);
        // A berth can be deep even when the closest grid point clips the beach.
        if (weights[start] == 0)
        {
            var best = double.MaxValue;
            for (var z = -1; z <= 1; z++)
                for (var x = -1; x <= 1; x++)
                {
                    var spot = Nearest(to + new Vec2(x, z) * Step);
                    var distance = (At(spot) - to).Length;
                    if (distance >= best || weights[spot] == 0 || !Open(to, At(spot))) continue;
                    (start, best) = (spot, distance);
                }
        }
        cost[start] = 0;
        queue.Enqueue(start, 0);
        while (queue.TryDequeue(out var cell, out var sofar))
        {
            if (sofar > cost[cell]) continue;
            var (c, r) = (cell % across, cell / across);
            for (var dr = -1; dr <= 1; dr++)
                for (var dc = -1; dc <= 1; dc++)
                {
                    if (dr == 0 && dc == 0 || c + dc < 0 || c + dc >= across || r + dr < 0 || r + dr >= down) continue;
                    var next = cell + dr * across + dc;
                    if (weights[next] == 0) continue;

                    // Prefer the open sea to hugging the shallows.
                    var toll = sofar + (dr != 0 && dc != 0 ? 1.4142f : 1) * (float)(Step / 10) * weights[next];
                    if (toll >= cost[next]) continue;
                    cost[next] = toll;
                    queue.Enqueue(next, toll);
                }
        }

        // A ship that has drifted too close in still has to know which way is out.
        var before = ArrayPool<float>.Shared.Rent(cost.Length);
        try
        {
            for (var round = 0; round < 4; round++)
            {
                cost.CopyTo(before, 0);
                for (var row = 1; row < down - 1; row++)
                {
                    var offset = row * across;
                    for (var cell = offset + 1; cell < offset + across - 1; cell++)
                        if (float.IsInfinity(before[cell]))
                            cost[cell] = Math.Min(Math.Min(before[cell - 1], before[cell + 1]), Math.Min(before[cell - across], before[cell + across])) + 4 * (float)Step;
                }
            }
        }
        finally
        {
            ArrayPool<float>.Shared.Return(before);
        }

        return cost;
    }

    /// <summary>Follows falling cost from a point to where it was spread from, then pulls the line straight.</summary>
    private List<Vec2> Trace(float[] cost, Vec2 from, Vec2 to)
    {
        var across = Across;
        List<Vec2> steps = [from];
        if (!Open(from, At(Nearest(from))))
        {
            // Leave the berth on the deep side, including when the nearest node is behind the ship.
            var outward = double.MaxValue;
            for (var z = -1; z <= 1; z++)
                for (var x = -1; x <= 1; x++)
                {
                    var cell = Nearest(from + new Vec2(x, z) * Step);
                    if (cost[cell] >= outward || !Open(from, At(cell))) continue;
                    outward = cost[cell];
                    if (steps.Count == 1) steps.Add(At(cell));
                    else steps[1] = At(cell);
                }
        }
        for (var cell = Nearest(steps[^1]); cost[cell] > 0;)
        {
            var best = cell;
            for (var dr = -1; dr <= 1; dr++)
                for (var dc = -1; dc <= 1; dc++)
                {
                    var (c, r) = (cell % across + dc, cell / across + dr);
                    if (c < 0 || c >= across || r < 0 || r >= Down) continue;
                    if (cost[r * across + c] < cost[best]) best = r * across + c;
                }

            if (best == cell) throw new InvalidOperationException($"no way by water from {from} to {to}");
            steps.Add(At(cell = best));
        }

        if (steps.Count == 1) return [];
        steps[^1] = to;
        List<Vec2> line = [];
        for (var i = 0; i < steps.Count - 1;)
        {
            var far = i + 1;
            var end = steps.Count;
            while (end - far > 1)
            {
                var j = (far + end) / 2;
                if (Open(steps[i], steps[j])) far = j;
                else end = j;
            }
            if (far < steps.Count - 1) line.Add(steps[far]);
            i = far;
        }

        return line;
    }

    private void PlanRoutes(Dictionary<string, Vec2> stations)
    {
        foreach (var from in stations)
            foreach (var to in stations)
            {
                if (from.Key == to.Key || routes.ContainsKey($"{from.Key}>{to.Key}")) continue;
                Vec2[] line = [from.Value, .. Trace(tolls[to.Key], from.Value, to.Value), to.Value];
                routes[$"{from.Key}>{to.Key}"] = line;
                routes[$"{to.Key}>{from.Key}"] = [.. line.Reverse()];
            }
    }
}
