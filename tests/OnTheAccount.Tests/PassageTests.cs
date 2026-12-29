using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class PassageTests
{
    [Fact]
    public void Background_leg_cache_matches_direct_sailing_as_conditions_change()
    {
        var sailing = new Passage.LegSailing();
        var chart = GameData.Chart;
        var tuning = GameData.Tuning;
        var sloop = GameData.Ships["sloop"];
        var brigantine = GameData.Ships["brigantine"];
        var leg = new Vec2(700, -100);
        var at = new Vec2(-3000, 2400);
        // This date puts a norther in the western Caribbean.
        var winter = new DateOnly(1691, 1, 1);
        winter = winter.AddDays((9 - winter.DayNumber % 19 + 19) % 19);
        var summer = winter.AddMonths(6);

        Check(leg, at, summer, sloop, 84, 1, 1, false);
        Check(leg, at + new Vec2(-800, 500), summer, sloop, 84, .6, 1.3, false);
        Check(leg, at, winter, sloop, 84, .8, 1, false);
        Check(leg, at + new Vec2(-800, 500), winter, sloop, 84, .8, 1, false);
        Check(leg, at, winter, sloop, 84, .8, 1, true);
        Check(leg, at, winter, sloop, 118, .8, 1, true);
        Check(leg, at, winter, brigantine, 118, .8, 1, true);
        Check(new Vec2(-300, 600), at, winter, brigantine, 118, .8, 1, true);
        Check(null, at, winter, brigantine, 118, .8, 1, true);
        Check(new Vec2(0, +0.0), at, winter, brigantine, 118, .8, 1, true);
        Check(new Vec2(0, -0.0), at, winter, brigantine, 118, .8, 1, true);

        void Check(Vec2? routeLeg, Vec2 position, DateOnly date, ShipClass kind, double from,
            double sails, double strength, bool held)
        {
            var direct = Passage.MetresPerDay(chart, tuning, kind, position, routeLeg?.Bearing ?? 0,
                sails, date, from, strength, held);
            var cached = sailing.MetresPerDay(chart, tuning, kind, position, routeLeg, sails, date, from, strength, held);
            Assert.Equal(BitConverter.DoubleToInt64Bits(direct), BitConverter.DoubleToInt64Bits(cached));
        }
    }
}
