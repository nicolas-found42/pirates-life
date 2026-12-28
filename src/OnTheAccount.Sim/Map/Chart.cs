namespace OnTheAccount.Sim;

/// <summary>
/// The map turned into something quick to ask: how far a point is from land and from shallow water, and how to sail
/// from one place to another. Ships, the display and the sea's colours all read the same grid.
/// </summary>
public sealed class Chart
{
    /// <summary>Metres between grid points, and how far the grid runs past the edge of the sea.</summary>
    public const double Cell = 8;
    private const double Margin = 160;

    /// <summary>Metres between the points a route is planned on.</summary>
    private const double Step = 16;

    /// <summary>A route keeps every ship this far from shore, and this far outside shallows where it can.</summary>
    private const double Offing = 31, Sounding = 10;

    private readonly float[] shore, shoal;
    private readonly Dictionary<string, Vec2[]> routes = [];
    private readonly Dictionary<string, double[]> tolls;

    public Chart(MapData map)
    {
        Map = map;
        (Left, Top) = (map.West - Margin, map.North - Margin);
        Columns = (int)Math.Ceiling((map.East - map.West + 2 * Margin) / Cell) + 1;
        Rows = (int)Math.Ceiling((map.South - map.North + 2 * Margin) / Cell) + 1;
        (shore, shoal) = (new float[Columns * Rows], new float[Columns * Rows]);
        Survey();
        Places = map.Harbours.ToDictionary(h => h.Key, h => h.Value.Anchorage());
        foreach (var (key, passage) in map.Passages) Places.Add(key, new Vec2(passage.X, passage.Z));
        tolls = Places.AsParallel().ToDictionary(p => p.Key, p => Spread(p.Value));
        PlanRoutes();
    }

    public MapData Map { get; }
    public int Columns { get; }
    public int Rows { get; }

    /// <summary>Position of the first grid point.</summary>
    public double Left { get; }
    public double Top { get; }

    /// <summary>Every harbour and passage by its key.</summary>
    public Dictionary<string, Vec2> Places { get; }

    /// <summary>Metres to the nearest shore at every grid point, row by row. Negative on land.</summary>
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
    public IReadOnlyList<Vec2> Route(string from, string to) => routes[$"{from}>{to}"];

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
        for (var ring = 0.0; ring < 1500; ring += Step)
            for (var bearing = 0; bearing < 360; bearing += 30)
            {
                var spot = Inside(at + Vec2.FromBearing(bearing, ring));
                if (FromShoal(spot) >= Sounding && FromShore(spot) >= Offing) return spot;
            }

        return at;
    }

    public bool Outside(Vec2 at) => at.X < Map.West || at.X > Map.East || at.Z < Map.North || at.Z > Map.South;

    /// <summary>
    /// Metres still to sail from a point to a place, going round the land. Shallows count for far more than they
    /// measure. A ship that keeps making this smaller always gets there, however the wind sends her.
    /// </summary>
    public double StillToSail(string to, Vec2 at)
    {
        var cost = tolls[to];
        var x = Math.Clamp((at.X - Map.West) / Step, 0, Across - 1.001);
        var z = Math.Clamp((at.Z - Map.North) / Step, 0, Down - 1.001);
        var (c, r) = ((int)x, (int)z);
        var (sum, weight) = (0.0, 0.0);
        for (var i = 0; i < 4; i++)
        {
            var (dc, dr) = (i & 1, i >> 1);
            var toll = cost[(r + dr) * Across + c + dc];
            if (double.IsInfinity(toll)) continue; // land
            var w = (dc == 1 ? x - c : 1 - x + c) * (dr == 1 ? z - r : 1 - z + r) + 1e-6;
            (sum, weight) = (sum + toll * w, weight + w);
        }

        return weight == 0 ? 1e6 : sum / weight;
    }

    /// <summary>A way from any point on the water to a place, for a ship that has left her route.</summary>
    public Vec2[] RouteFrom(Vec2 at, string to)
    {
        var start = Clear(at);
        return [start, .. Trace(tolls[to], start), Places[to]];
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

        var lines = edges.ToArray();
        Parallel.For(0, Rows, row =>
        {
            var z = (float)(Top + row * Cell);
            var crossings = lines.Where(l => l.Z > z != l.Z + l.Dz > z).Select(l => l.X + (z - l.Z) / l.Dz * l.Dx).Order().ToArray();
            var passed = 0;
            for (var column = 0; column < Columns; column++)
            {
                var x = (float)(Left + column * Cell);
                while (passed < crossings.Length && crossings[passed] < x) passed++;
                var nearest = float.MaxValue;
                foreach (var l in lines)
                {
                    var (px, pz) = (x - l.X, z - l.Z);
                    var t = Math.Clamp((px * l.Dx + pz * l.Dz) / l.Length, 0, 1);
                    var (ox, oz) = (px - t * l.Dx, pz - t * l.Dz);
                    nearest = Math.Min(nearest, ox * ox + oz * oz);
                }

                var distance = MathF.Sqrt(nearest) * (passed % 2 == 1 ? -1 : 1);
                shore[row * Columns + column] = distance;
                var shallow = distance - Map.Shoal;
                foreach (var bank in Map.Banks) shallow = Math.Min(shallow, new Vec2(x - bank.X, z - bank.Z).Length - bank.Radius);
                shoal[row * Columns + column] = (float)shallow;
            }
        });
    }

    // Routes

    private int Across => (int)((Map.East - Map.West) / Step) + 1;
    private int Down => (int)((Map.South - Map.North) / Step) + 1;
    private Vec2 At(int cell) => new(Map.West + cell % Across * Step, Map.North + cell / Across * Step);
    private int Nearest(Vec2 at) => Math.Clamp((int)Math.Round((at.Z - Map.North) / Step), 0, Down - 1) * Across + Math.Clamp((int)Math.Round((at.X - Map.West) / Step), 0, Across - 1);

    /// <summary>Cost of sailing to a place from every point on the planning grid.</summary>
    private double[] Spread(Vec2 to)
    {
        var (across, down) = (Across, Down);
        var cost = new double[across * down];
        Array.Fill(cost, double.PositiveInfinity);
        var queue = new PriorityQueue<int, double>();
        var start = Nearest(to);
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
                    var at = At(next);
                    if (FromShore(at) < Offing) continue;

                    // Shallows are for emergencies, and open water is better than hugging them.
                    var depth = FromShoal(at);
                    var toll = sofar + (dr != 0 && dc != 0 ? 1.4142 : 1) * Step * (depth < Sounding ? 12 : depth < 45 ? 1.6 : 1);
                    if (toll >= cost[next]) continue;
                    cost[next] = toll;
                    queue.Enqueue(next, toll);
                }
        }

        // A ship that has drifted too close in still has to know which way is out.
        for (var round = 0; round < 4; round++)
        {
            var before = (double[])cost.Clone();
            for (var cell = across; cell < cost.Length - across; cell++)
                if (double.IsInfinity(before[cell]))
                    cost[cell] = Math.Min(Math.Min(before[cell - 1], before[cell + 1]), Math.Min(before[cell - across], before[cell + across])) + 4 * Step;
        }

        return cost;
    }

    /// <summary>Follows falling cost from a point to where it was spread from, then pulls the line straight.</summary>
    private List<Vec2> Trace(double[] cost, Vec2 from)
    {
        var across = Across;
        List<Vec2> steps = [from];
        for (var cell = Nearest(from); cost[cell] > 0;)
        {
            var best = cell;
            for (var dr = -1; dr <= 1; dr++)
                for (var dc = -1; dc <= 1; dc++)
                {
                    var (c, r) = (cell % across + dc, cell / across + dr);
                    if (c < 0 || c >= across || r < 0 || r >= Down) continue;
                    if (cost[r * across + c] < cost[best]) best = r * across + c;
                }

            if (best == cell) throw new InvalidOperationException($"no way by water from {from}");
            steps.Add(At(cell = best));
        }

        List<Vec2> line = [];
        for (var i = 0; i < steps.Count - 1;)
        {
            var far = i + 1;
            for (var j = Math.Min(steps.Count - 1, i + 160); j > far; j -= 2)
                if (Open(steps[i], steps[j])) { far = j; break; }
            if (far < steps.Count - 1) line.Add(steps[far]);
            i = far;
        }

        return line;
    }

    private void PlanRoutes()
    {
        foreach (var from in Places)
            foreach (var to in Places)
            {
                if (from.Key == to.Key || routes.ContainsKey($"{from.Key}>{to.Key}")) continue;
                Vec2[] line = [from.Value, .. Trace(tolls[to.Key], from.Value), to.Value];
                routes[$"{from.Key}>{to.Key}"] = line;
                routes[$"{to.Key}>{from.Key}"] = [.. line.Reverse()];
            }
    }
}
