namespace OnTheAccount.Sim;

/// <summary>Seasonal pilot information. Bearings are wind FROM, current TOWARDS. Distances are chart metres.</summary>
public static class Passage
{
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
        var best = 0.0;
        for (var tack = 0; tack <= 60; tack += 10)
        {
            var share = kind.WindShare(Math.Min(180, off + tack)) * Math.Cos(tack * Math.PI / 180);
            best = Math.Max(best, share);
        }
        var drive = kind.Speed * Math.Max(0.15, best) * 0.85 * (0.25 + 0.75 * sails) * (1 + (strength + 0.45 * north - 1) * kind.WindResponse);
        var flow = Current(chart, at);
        var direction = Vec2.FromBearing(bearing);
        var set = flow.X * direction.X + flow.Z * direction.Z;
        return Math.Max(1.5, drive + set) * tuning.Sailing.TravelSpeed * tuning.Clock.TravelSecondsPerDay;
    }
}
