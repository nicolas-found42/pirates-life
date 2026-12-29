using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class ShoreGearTests
{
    [Fact]
    public void Disguise_improves_merchant_cover_and_reduces_what_you_pay()
    {
        for (ulong seed = 1; seed <= 32; seed++)
        {
            var career = OffBaracoa(seed);
            var risk = MerchantRisk(career);
            career.State.Equipment[Gear.Disguise] = 1;
            Assert.True(MerchantRisk(career) < risk);
            risk = MerchantRisk(career);
            career.State.Equipment[Gear.Disguise] = 2;
            Assert.True(MerchantRisk(career) < risk);
            if (!career.EnterUnderCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None).Done) continue;

            var cost = career.QuoteCoverProvisions()!.Cost;
            career.State.Equipment.Remove(Gear.Disguise);
            Assert.True(cost < career.QuoteCoverProvisions()!.Cost);
            career.State.Equipment[Gear.Disguise] = 2;
            var (before, provisions) = (career.Purse, career.Company.Cargo[Good.Provisions]);
            Assert.True(career.BuyCoverProvisions().Done);
            Assert.Equal(cost, before - career.Purse, precision: 6);
            Assert.Equal(provisions + 1, career.Company.Cargo[Good.Provisions]);
            return;
        }

        throw new InvalidOperationException("Expected to reach a merchant under cover.");
    }

    [Fact]
    public void Medicine_shortens_the_actual_time_for_a_wound_to_heal()
    {
        var expected = new[] { 30, 24, 20 };
        for (var tier = 0; tier <= 2; tier++)
        {
            var career = new Career(GameData.Rules, 7);
            career.State.Wound = 30;
            if (tier > 0) career.State.Equipment[Gear.Medicine] = tier;
            Assert.Equal(expected[tier], career.WoundDays);
            career.Pass(expected[tier] - 1);
            Assert.Equal(1, career.WoundDays);
            career.Pass(1);
            Assert.Equal(0, career.WoundDays);
        }
    }

    [Fact]
    public void A_key_gets_you_out_of_the_town_jail_without_ransom()
    {
        for (ulong seed = 1; seed <= 32; seed++)
        {
            var career = OffBaracoa(seed);
            if (career.EnterUnderCover(ShoreCover.Envoy, ShoreWatch.Night, ShoreBribe.None).Done) continue;

            Assert.False(career.ResolveArrest(ArrestChoice.PickLock).Done);
            career.State.Equipment[Gear.Lockpicks] = 1;
            var basic = career.LockpickDays!.Value;
            career.State.Equipment[Gear.Lockpicks] = 2;
            var improved = career.LockpickDays!.Value;
            Assert.True(improved < basic && basic < career.ArrestAshore!.JailDays);
            var (day, purse) = (career.Day, career.Purse);
            Assert.True(career.ResolveArrest(ArrestChoice.PickLock).Done);
            Assert.Equal(improved, career.Day - day, precision: 6);
            Assert.Equal(purse, career.Purse, precision: 6);
            Assert.True(career.AtSea);
            return;
        }

        throw new InvalidOperationException("Expected the watch to make an arrest.");
    }

    [Theory]
    [InlineData(false, Gear.Lockpicks, "escape", "Open the cell lock")]
    [InlineData(true, Gear.Signal, "fire", "Raise your signal flare")]
    public void Captivity_uses_the_gear_that_survived_the_loss(bool sunk, Gear item, string action, string label)
    {
        var plain = AfterLoss(0).Scene!.Now!.Choices.Single(c => c.Key == action);
        var working = false;
        for (ulong seed = 1; seed <= 16; seed++)
        {
            var career = AfterLoss(2, seed);
            Assert.Equal(2, career.Tier(item));
            var offer = career.Scene!.Now!.Choices.Single(c => c.Key == action);
            Assert.Equal(label, offer.Label);
            Assert.Contains("36 days", offer.Detail);
            Assert.True(offer.Chance > plain.Chance);
            career.Choose(action);
            if (career.Scene is not null) continue;
            Assert.Equal(36, career.Loss!.Days);
            working = true;
            break;
        }
        Assert.True(working);

        Career AfterLoss(int tier, ulong seed = 7)
        {
            var career = new Career(GameData.Rules, seed, difficulty: Difficulty.Landsman);
            career.LeavePort();
            if (tier > 0) career.State.Equipment[item] = tier;
            var vessel = career.State.Vessels.First(v => v is { Trade: Trade.Warship, Nation: Nation.Spain });
            TrafficTests.Lay(career, vessel, new Vec2(300, -300), new Vec2(80, 0));
            career.Defeated(career.World.Find(vessel.Ship), sunk);
            return career;
        }
    }

    private static double MerchantRisk(Career career) =>
        career.PlanCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None)!.Exposure;

    private static Career OffBaracoa(ulong seed)
    {
        var career = NationTests.Start(seed);
        career.State.Standing[Nation.Spain] = -100;
        Assert.False(NationTests.Call(career, "baracoa").Done);
        Assert.Equal("baracoa", career.ClosedHarbour);
        return career;
    }
}
