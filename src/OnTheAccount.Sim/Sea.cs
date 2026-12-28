namespace OnTheAccount.Sim;

/// <summary>A stretch of sea with its islands. Loaded from game/data/seas.json.</summary>
public sealed record SeaData
{
    /// <summary>Ships are turned back at this distance from the centre.</summary>
    [Limits(200, 20000)] public required double Radius { get; init; }
    public required IslandData[] Islands { get; init; }

    /// <summary>The real map. A sea has either this or islands.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public Chart? Chart { get; init; }

    public static SeaData Of(Chart chart) => new() { Radius = 20000, Islands = [], Chart = chart };
}

public sealed record IslandData
{
    public required string Name { get; init; }
    [Limits(-20000, 20000)] public required double X { get; init; }
    [Limits(-20000, 20000)] public required double Z { get; init; }
    [Limits(10, 5000)] public required double Radius { get; init; }

    /// <summary>0 is a circle. Higher values give deeper bays.</summary>
    [Limits(0, 0.4)] public required double Roughness { get; init; }
    [Limits(1, 500)] public required double Height { get; init; }

    /// <summary>How far shallow water reaches from the shore.</summary>
    [Limits(0, 1000)] public required double Shoal { get; init; }

    /// <summary>Distance from the island's centre to its shore along a bearing.</summary>
    public double ShoreAt(double bearing)
    {
        var a = bearing * Math.PI / 180;
        var phase = X * 0.013 + Z * 0.007;
        return Radius * (1 + Roughness * (0.5 * Math.Sin(2 * a + phase) + 0.3 * Math.Sin(3 * a - 2 * phase) + 0.2 * Math.Sin(5 * a + 3 * phase)));
    }

    /// <summary>Metres from the shore. Negative is on land.</summary>
    public double DistanceFromShore(Vec2 point)
    {
        var offset = point - new Vec2(X, Z);
        return offset.Length - ShoreAt(offset.Bearing);
    }
}
