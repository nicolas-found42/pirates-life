namespace OnTheAccount.Sim;

/// <summary>One recorded or live stern sample along a ship's wake ribbon.</summary>
public readonly record struct WakeSample(Vec2 Position, Vec2 Across, double Strength);

/// <summary>
/// Deterministic stern wake sampling and fade geometry shared between the simulation rules and ShipView.
/// Retains up to 60 history samples spaced by 18% of hull length while anchoring the ribbon to the live stern.
/// </summary>
public sealed class WakeTrail
{
    public const int MaxSamples = 60;
    public const double SpacingFraction = 0.18;
    public const double SternOffsetFraction = 0.45;
    private const double TeleportFactor = 4.0;

    private readonly List<WakeSample> recorded = [];
    private WakeSample? liveStern;

    public IReadOnlyList<WakeSample> Recorded => recorded;
    public WakeSample? LiveStern => liveStern;

    public void Clear()
    {
        recorded.Clear();
        liveStern = null;
    }

    public void Record(Ship ship) => Record(ship.Position, ship.Heading, ship.Speed, ship.Class);

    public void Record(Vec2 shipPosition, double heading, double speed, ShipClass shipClass)
    {
        var length = shipClass.Length;
        var stern = SternPosition(shipPosition, heading, length);
        var across = Vec2.FromBearing(heading + 90);
        var strength = Math.Clamp(speed / shipClass.Speed, 0, 1);

        if (recorded.Count > 0 && (stern - recorded[^1].Position).Length > length * TeleportFactor)
            recorded.Clear();

        if (recorded.Count == 0 || (stern - recorded[^1].Position).Length > length * SpacingFraction)
        {
            recorded.Add(new WakeSample(stern, across, strength));
            if (recorded.Count > MaxSamples) recorded.RemoveAt(0);
        }

        liveStern = new WakeSample(stern, across, strength);
    }

    /// <summary>
    /// Samples to render from oldest tail to the live stern. Appending the live stern keeps the trail
    /// attached at zero gap across both short and long hulls during straight runs and hard turns.
    /// </summary>
    public IReadOnlyList<WakeSample> RenderSamples()
    {
        if (recorded.Count == 0) return [];
        if (liveStern is not { } stern || (stern.Position - recorded[^1].Position).Length <= 1e-4)
            return recorded;

        var combined = new List<WakeSample>(recorded.Count + 1);
        combined.AddRange(recorded);
        combined.Add(stern);
        return combined;
    }

    public static Vec2 SternPosition(Vec2 shipPosition, double heading, double hullLength) =>
        shipPosition + Vec2.FromBearing(heading + 180, hullLength * SternOffsetFraction);

    /// <summary>Half-width of the wake ribbon at normalized age (0 at stern, 1 at oldest sample).</summary>
    public static double HalfWidth(double hullLength, double age) => hullLength * (0.08 + 0.24 * age);

    /// <summary>Centerline alpha at normalized age and speed strength, fading quadratically toward the tail.</summary>
    public static double Alpha(double age, double strength) => (1 - age) * (1 - age) * 0.7 * strength;
}
