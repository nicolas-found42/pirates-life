namespace OnTheAccount.Sim;

public enum DiveSite { One, Two, Three, Four }
public enum Seabed { Chalk, Gravel, Sand, Clay }

/// <summary>Entries in the captain's sounding book. The fields remain legible after leaving the bank.</summary>
public sealed class SoundingBook
{
    public bool TookBearings { get; set; }
    public HashSet<DiveSite> Casts { get; init; } = [];
}

public sealed partial class TreasureHunt
{
    public SoundingBook Soundings { get; init; } = new();
}

public sealed record WreckBearing(int First, int Last, int Fathoms, Seabed Trace);
public sealed record WreckSounding(DiveSite Site, int Bearing, int? Fathoms, Seabed? Bottom);
