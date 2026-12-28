using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

/// <summary>Every ship in the 2004 game sails here too.</summary>
public class FleetTests
{
    /// <summary>The nine classes of 2004, smallest ship first, with the most men, guns and tons of each.</summary>
    [Theory]
    [InlineData("war_canoe 50 8 20, pinnace 60 10 25, mail_runner 80 12 30", 3, 8)]
    [InlineData("sloop 75 12 40, sloop_of_war 100 16 50, royal_sloop 125 20 60", 4, 7)]
    [InlineData("brigantine 125 20 60, brig 150 24 70, brig_of_war 200 32 80", 6, 6)]
    [InlineData("coastal_barque 75 12 60, barque 100 16 70, ocean_barque 125 16 80", 5, 6)]
    [InlineData("fluyt 50 8 80, large_fluyt 75 12 100, west_indiaman 100 16 120", 6, 6)]
    [InlineData("merchantman 125 16 100, large_merchantman 125 20 120, east_indiaman 150 20 140", 8, 6)]
    [InlineData("frigate 200 32 80, large_frigate 250 40 90, ship_of_the_line 300 48 100", 8, 7)]
    [InlineData("fast_galleon 160 24 80, war_galleon 200 32 90, flag_galleon 250 40 100", 8, 6)]
    [InlineData("trade_galleon 100 20 120, royal_galleon 150 32 130, treasure_galleon 200 40 140", 8, 6)]
    public void Every_ship_of_2004_is_here_and_measures_up(string sizes, int size, int knots)
    {
        ShipClass? smaller = null;
        foreach (var row in sizes.Split(", ").Select(s => s.Split(' ')))
        {
            var ship = GameData.Ships[row[0]];
            Assert.Equal((row[1], row[2]), ($"{ship.Crew}", $"{ship.Guns}"));
            Assert.InRange(ship.Hold / double.Parse(row[3]), 1.1, 1.25);
            Assert.InRange(ship.Speed / (knots * 1.613 * 1.25 * 1.5), 0.99, 1.01);
            Assert.Equal(200 / (1 + 150.0 / size), ship.Hull, 0.1);
            Assert.Equal(2 * size, ship.MinCrew);

            // Within a class the bigger ship costs more, carries more and is never the handier one.
            if (smaller is not null) Assert.True(ship.Length > smaller.Length && ship.Price > smaller.Price && ship.Hold > smaller.Hold && ship.Turning <= smaller.Turning, row[0]);
            smaller = ship;
        }
    }

    [Fact]
    public void There_are_27_of_them_and_all_can_be_met_at_sea()
    {
        Assert.Equal(27, GameData.Ships.Count);
        var traffic = GameData.Rules.Data.Traffic;
        var met = traffic.Fleets.Values.SelectMany(f => f.Values).SelectMany(f => f.Keys).ToHashSet();
        Assert.Equal(GameData.Ships.Keys.Order(), met.Order());
        Assert.All(traffic.Treasure.Keys, k => Assert.True(GameData.Ships.ContainsKey(k)));

        // Whoever sends ships out has some to send.
        Assert.All(traffic.Merchants.Keys, n => Assert.NotEmpty(traffic.Fleets[Trade.Merchant][n]));
        Assert.All(traffic.Warships.Keys, n => Assert.NotEmpty(traffic.Fleets[n == Nation.Pirates ? Trade.Pirate : Trade.Warship][n]));
    }

    [Fact]
    public void Common_ships_are_common_and_great_ones_are_rare()
    {
        var seen = Enumerable.Range(1, 150).AsParallel().SelectMany(seed => new Career(GameData.Rules, (ulong)seed).State.Vessels.ToArray()).ToArray();
        double Share(params string[] kinds) => seen.Count(v => kinds.Contains(v.Kind)) / (double)seen.Length;
        Assert.True(seen.Select(v => v.Kind).Distinct().Count() >= 26);
        Assert.InRange(Share("sloop", "sloop_of_war", "royal_sloop"), 0.15, 0.4);
        Assert.InRange(Share("ship_of_the_line", "large_frigate", "flag_galleon", "treasure_galleon"), 0.005, 0.05);
        Assert.All(seen.Where(v => v.Kind.EndsWith("galleon")), v => Assert.Equal(Nation.Spain, v.Nation));

        // Silver goes home in the great galleons.
        double Gold(string kind) => seen.Where(v => v.Kind == kind).Average(v => v.Gold);
        Assert.True(Gold("treasure_galleon") > Gold("merchantman") * 5, $"{Gold("treasure_galleon"):0} against {Gold("merchantman"):0}");
    }

    [Theory, InlineData("sloop_of_war", "sloop of war"), InlineData("east_indiaman", "East Indiaman"), InlineData("ship_of_the_line", "ship of the line")]
    public void Ships_read_well_in_a_sentence(string kind, string words) => Assert.Equal(words, GameData.Ships[kind].Called);
}
