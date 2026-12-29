namespace OnTheAccount.Sim;

/// <summary>Coasts, shallows and harbours. Written to game/data/map.json by tools/map/build.py.</summary>
public sealed record MapData
{
    /// <summary>Edges of the sea. Land may run on past them.</summary>
    [Limits(-20000, 20000)] public required double West { get; init; }
    [Limits(-20000, 20000)] public required double East { get; init; }
    [Limits(-20000, 20000)] public required double North { get; init; }
    [Limits(-20000, 20000)] public required double South { get; init; }

    /// <summary>How far shallow water reaches from every shore.</summary>
    [Limits(0, 500)] public required double Shoal { get; init; }

    /// <summary>Outlines of the land, each a list of x and z in turn.</summary>
    [Limits(-20000, 20000)] public required double[][] Coasts { get; init; }
    /// <summary>Number of source outlines in each chart region, before the seams are joined.</summary>
    public required Dictionary<string, int> Regions { get; init; }
    public required LandmarkData[] Landmarks { get; init; }
    public required BankData[] Banks { get; init; }
    public required PeakData[] Peaks { get; init; }
    public required Dictionary<string, HarbourData> Harbours { get; init; }

    /// <summary>Where ships come from and leave for places off the map.</summary>
    public required Dictionary<string, Vec2> Waypoints { get; init; }
    public required Dictionary<string, PassageData> Passages { get; init; }
}

/// <summary>Shallows away from the shore.</summary>
public sealed record BankData
{
    public required string Name { get; init; }
    [Limits(-20000, 20000)] public required double X { get; init; }
    [Limits(-20000, 20000)] public required double Z { get; init; }
    [Limits(5, 1000)] public required double Radius { get; init; }
}

/// <summary>A hill, for looks.</summary>
public sealed record PeakData
{
    [Limits(-20000, 20000)] public required double X { get; init; }
    [Limits(-20000, 20000)] public required double Z { get; init; }
    [Limits(5, 2000)] public required double Radius { get; init; }
    [Limits(1, 1000)] public required double Height { get; init; }
}

public sealed record HarbourData
{
    /// <summary>The name on the earlier chart, and an inland market served by a coastal landing.</summary>
    public string? ChartName { get; init; }
    public Vec2? Inland { get; init; }
    public required string Name { get; init; }

    /// <summary>Where ships anchor.</summary>
    [Limits(-20000, 20000)] public required double X { get; init; }
    [Limits(-20000, 20000)] public required double Z { get; init; }

    /// <summary>Where the town meets the water, and the bearing from there out to sea.</summary>
    [Limits(-20000, 20000)] public required double TownX { get; init; }
    [Limits(-20000, 20000)] public required double TownZ { get; init; }
    [Limits(0, 360)] public required double Seaward { get; init; }

    public Vec2 Anchorage() => new(X, Z);
    public Vec2 Town() => new(TownX, TownZ);
}

public sealed record PassageData
{
    public required string Name { get; init; }
    [Limits(-20000, 20000)] public required double X { get; init; }
    [Limits(-20000, 20000)] public required double Z { get; init; }
}

/// <summary>A visible feature, distinct from a trading harbour.</summary>
public sealed record LandmarkData
{
    public required string Name { get; init; }
    public required string Model { get; init; }
    public required string Kind { get; init; }
    [Limits(-20000, 20000)] public required double X { get; init; }
    [Limits(-20000, 20000)] public required double Z { get; init; }
    public Vec2 Spot() => new(X, Z);
    public bool Offshore() => Kind is "Shipwreck" or "Reef";
}
