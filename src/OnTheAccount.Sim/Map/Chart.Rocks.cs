namespace OnTheAccount.Sim;

public sealed partial class Chart
{
    private const double RockCell = 256;
    // ShipClass.Length is at most 100 metres. Cache the broad phase including the hull's radius.
    private const double LongestHullRadius = 50;
    private readonly Dictionary<(int X, int Z), List<LandmarkRock>> rocks = [];

    private readonly record struct LandmarkRock(LandmarkData Landmark, Vec2 Position, double Radius);

    internal readonly record struct RockContact(LandmarkData Landmark, Vec2 Position, double InwardMetres);

    private static int RockIndex(double metres) => (int)Math.Floor(metres / RockCell);

    private void ChartRocks()
    {
        foreach (var mark in Map.Landmarks)
        {
            var at = mark.Spot();
            var facing = Seaward(at).Bearing;
            switch (mark.Model)
            {
                case "reef" when mark.Kind == "Reef":
                    // These are the two groups of exposed boulders in the reef's landmark model.
                    Put(mark, at, 6);
                    Put(mark, at + Vec2.FromBearing(facing + 90, -6) - Vec2.FromBearing(facing, 3), 6);
                    break;
                case "rock_arch":
                    Put(mark, at + Vec2.FromBearing(facing + 90, 14), 7);
                    Put(mark, at + Vec2.FromBearing(facing + 90, -14), 7);
                    break;
                case "painted_rock":
                    Put(mark, at, 7);
                    break;
                case "skull_rock":
                    Put(mark, at, 12);
                    break;
            }
        }
    }

    private void Put(LandmarkData mark, Vec2 at, double radius)
    {
        var rock = new LandmarkRock(mark, at, radius);
        var span = radius + LongestHullRadius;
        for (var x = RockIndex(at.X - span); x <= RockIndex(at.X + span); x++)
        for (var z = RockIndex(at.Z - span); z <= RockIndex(at.Z + span); z++)
        {
            if (!rocks.TryGetValue((x, z), out var cell)) rocks.Add((x, z), cell = []);
            cell.Add(rock);
        }
    }

    /// <summary>First exposed reef or landmark rock lying along a ship's bow track within reach, if any.</summary>
    public LandmarkData? RockAhead(Vec2 origin, double heading, double reach, double hullRadius) =>
        StrikeRock(origin, origin + Vec2.FromBearing(heading, reach), hullRadius)?.Landmark;

    internal RockContact? StrikeRock(Vec2 from, Vec2 to, double hullRadius)
    {
        var move = to - from;
        var lengthSquared = Dot(move, move);
        if (lengthSquared < 1e-10) return null;

        RockContact? struck = null;
        var first = 1.0;
        for (var x = RockIndex(Math.Min(from.X, to.X)); x <= RockIndex(Math.Max(from.X, to.X)); x++)
        for (var z = RockIndex(Math.Min(from.Z, to.Z)); z <= RockIndex(Math.Max(from.Z, to.Z)); z++)
        {
            if (!rocks.TryGetValue((x, z), out var cell)) continue;
            foreach (var rock in cell)
            {
                var offset = from - rock.Position;
                var towards = Dot(offset, move);
                // An already overlapping ship can move away from the rock.
                if (towards >= 0) continue;
                var radius = rock.Radius + hullRadius;
                var outside = Dot(offset, offset) - radius * radius;
                var discriminant = towards * towards - lengthSquared * outside;
                if (discriminant <= 0) continue;

                var entry = outside <= 0 ? 0 : (-towards - Math.Sqrt(discriminant)) / lengthSquared;
                if (entry >= first) continue;
                first = entry;
                var normal = from + move * entry - rock.Position;
                normal *= 1 / normal.Length;
                var clear = rock.Position + normal * (radius + 0.002);
                struck = new RockContact(rock.Landmark, clear, Math.Max(0, -Dot(move, normal)));
            }
        }
        return struck;
    }

    private static double Dot(Vec2 a, Vec2 b) => a.X * b.X + a.Z * b.Z;
}
