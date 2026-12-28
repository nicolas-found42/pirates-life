namespace OnTheAccount.Sim;

/// <summary>Small seeded generator (SplitMix64). Its whole state is one number, so it can be saved.</summary>
public sealed class SimRandom(ulong seed)
{
    public ulong State { get; private set; } = seed;

    public ulong NextULong()
    {
        var z = State += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    /// <summary>At least 0 and below 1.</summary>
    public double NextDouble() => (NextULong() >> 11) * (1.0 / (1UL << 53));

    public double Range(double min, double max) => min + (max - min) * NextDouble();

    public bool Chance(double probability) => NextDouble() < probability;
}
