using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class FeelTests
{
    private static Feel New() => new(GameData.Tuning, GameData.Ships);
    private static IEnumerable<Dial> Dials => Feel.Rules.Concat(GameData.Ships.Keys.SelectMany(Feel.ShipDials));

    [Fact]
    public void Every_dial_starts_inside_its_range_and_changes_what_it_reads()
    {
        Assert.Equal(Dials.Count(), Dials.Select(d => d.Key).Distinct().Count());
        foreach (var dial in Dials)
        {
            var feel = New();
            Assert.True(feel.Read(dial) >= dial.Min && feel.Read(dial) <= dial.Max, dial.Key);
            foreach (var value in (double[])[dial.Min, dial.Max])
            {
                feel.Set(dial, value);
                Assert.Equal(value, feel.Read(dial));

                // Anything a slider can reach must also be allowed in the data files.
                DataFile.Parse<Tuning>(DataFile.Write(feel.Tuning), dial.Key);
                DataFile.Parse<Dictionary<string, ShipClass>>(DataFile.Write(feel.Ships.ToDictionary()), dial.Key);
            }
        }
    }

    [Fact]
    public void Swapping_compares_with_the_starting_values_and_loses_nothing()
    {
        var (feel, speed) = (New(), Feel.ShipDials("sloop")[0]);
        var start = feel.Read(speed);
        feel.Set(speed, 14);
        feel.Swap();
        Assert.Equal(start, feel.Read(speed));
        feel.Swap();
        Assert.Equal(14, feel.Read(speed));
    }

    [Fact]
    public void Changes_survive_being_saved_and_unknown_ones_are_dropped()
    {
        var (feel, again) = (New(), New());
        feel.Set(Feel.Rules[0], 1.25);
        var file = DataFile.Parse<FeelFile>(DataFile.Write(feel.File), "feel.json");
        file.Values["galleon.speed"] = 3;
        again.Restore(file);
        Assert.Equal(1.25, again.Tuning.Gunnery.SecondsToLoad);
        Assert.Equal(1, again.Changed);
    }
}
