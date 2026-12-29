using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class ShipNameTests
{
    [Fact]
    public void The_opening_fleet_draws_from_separate_national_and_service_pools()
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var career = new Career(GameData.Rules, seed);
            var ordinary = career.State.Vessels.Where(v => career.State.Rivals.All(r => r.Vessel != v.Id)).ToArray();
            var fixedNames = career.State.Rivals.Where(r => r.Vessel is not null).Select(r => career.Profile(r).Ship);

            Assert.Equal(career.State.Vessels.Count, career.State.Vessels.Select(v => v.Name).Distinct().Count());
            Assert.DoesNotContain(ordinary, v => fixedNames.Contains(v.Name));
            Assert.All(ordinary, v => Assert.Contains(v.Name, career.Rules.Data.ShipNames[v.Nation][v.Trade]));
            Assert.All(career.State.Rivals.Where(r => r.Vessel is not null), rival =>
                Assert.Equal(career.Profile(rival).Ship, career.RivalShip(rival)!.Name));
        }
    }

    [Fact]
    public void Exhausting_a_pool_preserves_unique_names_and_the_career_rolls()
    {
        var original = GameData.Rules;
        var scarce = original.Data.ShipNames.ToDictionary(
            group => group.Key,
            group => group.Value.ToDictionary(pool => pool.Key, pool => pool.Value.TakeLast(1).ToArray()));
        var rules = new CareerRules(original.Data with { ShipNames = scarce }, original.Tuning, original.Weather,
            original.Ships, original.Temperaments, original.Boarding, original.Chart);
        var full = new Career(original, 7);
        var shortOfNames = new Career(rules, 7);
        full.Save();
        shortOfNames.Save();

        Assert.Equal(full.State.Luck, shortOfNames.State.Luck);
        Assert.Equal(full.State.Vessels.Select(Route), shortOfNames.State.Vessels.Select(Route));
        var merchants = shortOfNames.State.Vessels.Where(v => v is { Nation: Nation.England, Trade: Trade.Merchant }).ToArray();
        var name = Assert.Single(scarce[Nation.England][Trade.Merchant]);
        Assert.Equal(name, merchants[0].Name);
        Assert.All(merchants.Skip(1), v => Assert.StartsWith(name + " ", v.Name));
        Assert.Equal(merchants.Length, merchants.Select(v => v.Name).Distinct().Count());

        static object Route(Vessel vessel) =>
            (vessel.Id, vessel.Kind, vessel.Nation, vessel.Trade, vessel.Temper, vessel.From, vessel.To, vessel.SailsOn, vessel.Gold, vessel.Wits);
    }

    [Fact]
    public void Existing_ships_keep_their_names_and_replacement_ships_take_names_from_their_own_service()
    {
        var career = new Career(GameData.Rules, 7);
        var warship = career.State.Vessels.First(v => v is { Nation: Nation.England, Trade: Trade.Warship });
        warship.Name = "An Earlier Name";
        var replaced = career.State.Vessels.First(v => v is { Nation: Nation.France, Trade: Trade.Warship });
        Assert.True(career.State.Vessels.Remove(replaced));
        career.State.Replacements.Add(new Replacement(1, Nation.France, Trade.Warship));
        var firstNewId = career.State.NextVessel;
        var loaded = Career.Load(career.Rules, career.Save(), "Names already in use");
        Assert.Equal(warship.Name, Assert.Single(loaded.State.Vessels, v => v.Id == warship.Id).Name);
        loaded.Pass(1);

        var replacement = Assert.Single(loaded.State.Vessels, v => v.Id == firstNewId);
        Assert.Equal((Nation.France, Trade.Warship), (replacement.Nation, replacement.Trade));
        Assert.Contains(replacement.Name, loaded.Rules.Data.ShipNames[Nation.France][Trade.Warship]);
        Assert.DoesNotContain(replacement.Name, loaded.Rules.Data.ShipNames[Nation.France][Trade.Merchant]);
    }
}
