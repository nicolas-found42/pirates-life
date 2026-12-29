using System.Text.Json.Nodes;
using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class EquipmentTests
{
    [Fact]
    public void A_season_and_its_next_market_cycle_cover_both_tiers_of_all_families()
    {
        var c = NationTests.Start();
        c.Company.Fortune = 100_000;
        var bill = 0;
        for (var month = 0; month < 6; month++)
        {
            foreach (var offer in c.GearOffers().ToArray())
            {
                Assert.Equal(1, offer.Tier);
                Assert.True(c.BuyGear(offer).Done);
                Assert.False(c.BuyGear(offer).Done);
                var upgrade = c.GearOffers().Single(o => o.Kind == offer.Kind);
                Assert.Equal(2, upgrade.Tier);
                Assert.True(c.BuyGear(upgrade).Done);
                bill += offer.Price + upgrade.Price;
                Assert.DoesNotContain(c.GearOffers(), o => o.Kind == offer.Kind);
            }
            c.Pass(31);
        }
        Assert.Equal(100_000 - bill, c.Purse);
        var restored = Career.Load(c.Rules, c.Save(), "Full chest");
        Assert.Equal(Enum.GetValues<Gear>().Length, restored.State.Equipment.Count);
        Assert.All(Enum.GetValues<Gear>(), kind => Assert.Equal(2, restored.Tier(kind)));
        Assert.Empty(restored.GearOffers());
    }

    [Fact]
    public void The_traveller_honours_only_an_affordable_current_offer()
    {
        var c = NationTests.Start();
        var offer = c.GearOffers().First();
        c.Company.Fortune = offer.Price - 1;
        Assert.False(c.BuyGear(offer).Done);
        Assert.False(c.BuyGear(offer with { Price = -1 }).Done);
        Assert.Empty(c.State.Equipment);
        c.Company.Chest = 1;
        Assert.True(c.BuyGear(offer).Done);
        Assert.Equal(0, c.Purse);

        c.Company.Fortune = 1000;
        var next = c.GearOffers().First();
        c.Pass(31);
        Assert.False(c.BuyGear(next).Done);
        var held = c.GearOffers().First();
        Assert.True(c.LeavePort().Done);
        Assert.Empty(c.GearOffers());
        Assert.False(c.BuyGear(held).Done);
        Assert.Equal(1000, c.Purse);
    }

    [Theory]
    [InlineData("kalinago", Gear.Artifact)]
    [InlineData("miskitu", Gear.Artifact)]
    [InlineData("portDePaix", Gear.Relic)]
    public void An_introduction_only_improves_terms_where_recognised(string port, Gear item)
    {
        var c = NationTests.Start();
        Assert.True(NationTests.Call(c, port).Done);
        var plain = c.Ask(Good.Cloth);
        var elsewhere = c.Ask("tortuga", Good.Cloth);
        c.State.Equipment[item] = 1;
        var first = c.Ask(Good.Cloth);
        c.State.Equipment[item] = 2;
        var second = c.Ask(Good.Cloth);
        Assert.NotNull(c.WelcomeHere);
        Assert.True(plain.Sell < first.Sell && first.Sell < second.Sell && second.Sell < second.Buy);
        Assert.Equal(elsewhere, c.Ask("tortuga", Good.Cloth));
        c.Company.Cargo[Good.Cloth] = 1;
        var before = c.Purse;
        Assert.True(c.Sell(Good.Cloth, 1).Done);
        Assert.Equal(second.Sell, c.Purse - before, 6);
    }

    [Fact]
    public void The_chest_follows_a_change_of_flag_and_a_rescue_by_the_old_flagship()
    {
        var c = new Career(GameData.Rules, 17, difficulty: Difficulty.Terror);
        foreach (var kind in Enum.GetValues<Gear>()) c.State.Equipment[kind] = 2;
        var original = c.State.Flagship;
        var prize = new Prize { Name = "Rosa", Kind = "brigantine", Hull = 1, Sails = 1, Guns = 14, Ship = -1 };
        c.State.Prizes.Add(prize);
        Assert.True(c.ShiftFlag(prize).Done);
        Assert.Equal("Rosa", c.State.Flagship);
        Assert.All(Enum.GetValues<Gear>(), kind => Assert.Equal(2, c.Tier(kind)));
        Assert.True(c.LeavePort().Done);
        c.Defeated(null, sunk: true);
        Assert.Equal(original, c.State.Flagship);
        Assert.All(Enum.GetValues<Gear>(), kind => Assert.Equal(2, c.Tier(kind)));
    }

    [Fact]
    public void Division_rolls_for_each_item_in_stable_order_and_reports_losses()
    {
        var c = new Career(GameData.Rules, 17, difficulty: Difficulty.Terror);
        c.Company.Chest = 1200;
        foreach (var kind in Enum.GetValues<Gear>()) c.State.Equipment[kind] = 2;
        var copy = Career.Load(c.Rules, c.Save(), "Before division");
        copy.State.Equipment.Clear();
        foreach (var kind in Enum.GetValues<Gear>().Reverse()) copy.State.Equipment[kind] = 2;
        var reply = c.Divide();
        Assert.True(reply.Done);
        Assert.Equal(reply, copy.Divide());
        Assert.True(c.State.Equipment.Count < Enum.GetValues<Gear>().Length);
        foreach (var kind in Enum.GetValues<Gear>())
        {
            Assert.Equal(c.Tier(kind), copy.Tier(kind));
            if (c.Tier(kind) == 0) Assert.Contains(Career.GearName(kind, 2), reply.Text);
        }
    }

    [Theory]
    [InlineData(true, Difficulty.Landsman)]
    [InlineData(false, Difficulty.Landsman)]
    [InlineData(true, Difficulty.Terror)]
    [InlineData(false, Difficulty.Terror)]
    public void Marooning_and_capture_report_exactly_what_was_lost(bool sunk, Difficulty difficulty)
    {
        var c = new Career(GameData.Rules, 17, difficulty: difficulty);
        Assert.True(c.LeavePort().Done);
        foreach (var kind in Enum.GetValues<Gear>()) c.State.Equipment[kind] = 2;
        var vessel = c.State.Vessels.First(v => v is { Trade: Trade.Warship, Nation: Nation.Spain });
        TrafficTests.Lay(c, vessel, new Vec2(300, -300), new Vec2(80, 0));
        c.Defeated(c.World.Find(vessel.Ship), sunk);
        c.Choose("wait");

        Assert.Equal(sunk, c.Loss!.Title == "Marooned");
        Assert.Equal(difficulty == Difficulty.Landsman, c.State.Equipment.Count == Enum.GetValues<Gear>().Length);
        foreach (var kind in Enum.GetValues<Gear>())
            Assert.Equal(c.Tier(kind) == 0, c.Loss.Lost.Contains(Career.GearName(kind, 2)));
    }

    [Theory]
    [InlineData("spyglass", 0)]
    [InlineData("rutter", 3)]
    [InlineData("42", 1)]
    public void Old_saves_load_empty_and_invalid_equipment_is_rejected(string name, int tier)
    {
        var c = NationTests.Start();
        var file = JsonNode.Parse(c.Save())!;
        var state = file["career"]!.AsObject();
        Assert.True(state.Remove("equipment"));
        Assert.Empty(Career.Load(c.Rules, file.ToJsonString(), "Earlier captain").State.Equipment);
        state["equipment"] = new JsonObject { [name] = tier };
        Assert.Throws<DataFileException>(() => Career.Load(c.Rules, file.ToJsonString(), "Damaged chest"));
    }
}
