namespace OnTheAccount.Sim;

/// <summary>Seasonal pilot information. Bearings are wind FROM, current TOWARDS. Distances are chart metres.</summary>
public static class Passage
{
    private const int TackStep = 10;
    private static readonly double[] TackProjection = Enumerable.Range(0, 7)
        .Select(step => Math.Cos(step * TackStep * Math.PI / 180))
        .ToArray();

    public static bool HurricaneSeason(DateOnly date) => date.Month is >= 6 and <= 11;

    // A front every few weeks, taking a day at either end to build and fall away.
    public static double Norther(DateOnly date, Vec2 at)
    {
        if (date.Month is > 2 and < 12) return 0;
        var west = Math.Clamp((-at.X - 1100) / 1700, 0, 1);
        var north = Math.Clamp((3400 - at.Z) / 1800, 0, 1);
        return west * north * Math.Clamp(3 - Math.Abs(date.DayNumber % 19 - 9), 0, 1);
    }

    public static double TradeShift(DateOnly date) => -16 * Math.Cos(Math.Tau * (date.DayOfYear - 15) / 365.25);

    public static Vec2 Current(Chart chart, Vec2 at)
    {
        // Weaker in sheltered bays and over banks. The two turning belts overlap off western Cuba.
        var strength = Math.Clamp((chart.FromShoal(at) - 18) / 180, 0, 1);
        if (strength <= 0) return default;
        static double Blend(double value) => Math.Clamp(value, 0, 1);
        var returnFlow = Blend((at.Z - 3900) / 780) * Blend((at.X + 5400) / 900) * Blend((1600 - at.X) / 1100);
        var stream = new Vec2(-2.4 + returnFlow * 5.6, -0.35 + returnFlow * 0.65);
        var channel = Blend((-at.X - 2400) / 1600) * Blend((at.X + 8100) / 1900) * Blend((2300 - at.Z) / 2300);
        stream = stream * (1 - channel) + new Vec2(0.3, -3.6) * channel;
        var gulf = Blend((-at.Z - 1550) / 850) * Blend((at.X + 6500) / 1600) * Blend((-at.X - 260) / 950);
        var turn = Blend((at.X + 3050) / 1000);
        var florida = new Vec2(3.6 - 2.3 * turn, -0.55 - 3.7 * turn);
        return (stream * (1 - gulf) + florida * gulf) * strength;
    }

    /// <summary>Best sustained speed along a leg, allowing for tacks, sail damage and the set of the current.</summary>
    public static double MetresPerDay(Chart chart, Tuning tuning, ShipClass kind, Vec2 at, double bearing,
        double sails, DateOnly date, double from, double strength, bool held)
    {
        var north = held ? 0 : Norther(date, at);
        var off = Angles.Between(bearing, from + Angles.Wrap180(0 - from) * north);
        return Speed(chart, tuning, kind, at, sails, strength, north, TackShare(kind, off), Vec2.FromBearing(bearing));
    }

    private static double TackShare(ShipClass kind, double off)
    {
        var best = 0.0;
        for (var step = 0; step < TackProjection.Length; step++)
        {
            var angle = off + step * TackStep;
            var share = kind.WindShare(Math.Min(180, angle)) * TackProjection[step];
            best = Math.Max(best, share);
            // Beyond this angle the wind share is fixed and the projection only shrinks.
            if (angle >= 180) break;
        }
        return Math.Max(0.15, best);
    }

    private static double Speed(Chart chart, Tuning tuning, ShipClass kind, Vec2 at, double sails,
        double strength, double north, double share, Vec2 direction)
    {
        var drive = kind.Speed * share * 0.85 * (0.25 + 0.75 * sails) * (1 + (strength + 0.45 * north - 1) * kind.WindResponse);
        var flow = Current(chart, at);
        var set = flow.X * direction.X + flow.Z * direction.Z;
        return Math.Max(1.5, drive + set) * tuning.Sailing.TravelSpeed * tuning.Clock.TravelSecondsPerDay;
    }

    /// <summary>Reuses the last leg's direction and tack without caching the changing current or sail condition.</summary>
    internal struct LegSailing
    {
        private Vec2? leg;
        private double bearing;
        private Vec2 direction;
        private ShipClass? previousClass;
        private double previousAngle, share;

        internal double MetresPerDay(Chart chart, Tuning tuning, ShipClass kind, Vec2 at, Vec2? along,
            double sails, DateOnly date, double from, double strength, bool held)
        {
            if (previousClass is null || !SameVector(leg, along))
            {
                leg = along;
                bearing = along?.Bearing ?? 0;
                direction = Vec2.FromBearing(bearing);
            }
            var north = held ? 0 : Norther(date, at);
            var off = Angles.Between(bearing, from + Angles.Wrap180(0 - from) * north);
            if (!ReferenceEquals(previousClass, kind) || previousAngle != off)
            {
                previousClass = kind;
                previousAngle = off;
                share = TackShare(kind, off);
            }
            return Speed(chart, tuning, kind, at, sails, strength, north, share, direction);
        }

        // Atan2 distinguishes signed zeros, even when the vectors compare equal.
        private static bool SameVector(Vec2? a, Vec2? b) => a is { } first && b is { } second
            ? BitConverter.DoubleToInt64Bits(first.X) == BitConverter.DoubleToInt64Bits(second.X)
              && BitConverter.DoubleToInt64Bits(first.Z) == BitConverter.DoubleToInt64Bits(second.Z)
            : a is null && b is null;
    }
}
