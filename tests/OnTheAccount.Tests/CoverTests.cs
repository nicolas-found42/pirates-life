using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class CoverTests
{
    private const string Port = "baracoa";

    [Fact]
    public void Risk_previews_reflect_cost_time_papers_and_an_alerted_watch()
    {
        var career = OffBaracoa();
        var day = career.PlanCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None)!;
        var night = career.PlanCover(ShoreCover.Merchant, ShoreWatch.Night, ShoreBribe.None)!;
        var bribe = career.PlanCover(ShoreCover.Merchant, ShoreWatch.Night, ShoreBribe.Generous)!;
        Assert.Equal(Port, day.Harbour);
        Assert.True(day.Exposure > night.Exposure);
        Assert.True(day.Delay < night.Delay);
        Assert.True(night.Exposure > bribe.Exposure);
        Assert.True(career.PlanCover(ShoreCover.Envoy, ShoreWatch.Daylight, ShoreBribe.None)!.Exposure
            < career.PlanCover(ShoreCover.Envoy, ShoreWatch.Night, ShoreBribe.None)!.Exposure);
        career.State.Ports[Port].Inspection += 8;
        Assert.True(career.PlanCover(ShoreCover.Merchant, ShoreWatch.Night, ShoreBribe.None)!.Exposure > night.Exposure);
        (career.Company.Chest, career.Company.Fortune) = (0, 0);
        var at = career.Day;
        Assert.False(career.EnterUnderCover(ShoreCover.Merchant, ShoreWatch.Night, ShoreBribe.Generous).Done);
        Assert.Equal(at, career.Day);
        Assert.False(career.UnderCover);
    }

    [Theory]
    [InlineData(ShoreCover.Merchant, true, true, false, false)]
    [InlineData(ShoreCover.Fisherman, false, true, false, true)]
    [InlineData(ShoreCover.Envoy, false, false, true, false)]
    public void A_successful_cover_only_opens_its_own_doors(ShoreCover guise, bool merchants, bool tavern, bool governor, bool contacts)
    {
        var career = Attempt(guise, caught: false);
        var ship = career.Player.Id;
        Assert.Equal(Port, career.CoverPort);
        Assert.Null(career.State.InPort);
        Assert.Equal(0, career.State.Ports[Port].Visits);
        Assert.False(career.CanSave);
        Assert.False(career.AtSea);
        Assert.False(career.EnterPort().Done);
        Assert.Throws<InvalidOperationException>(() => career.Save());
        Assert.Equal(merchants, career.CanVisitUnderCover(Giver.Merchant));
        Assert.Equal(tavern, career.CanVisitUnderCover(Giver.Tavern));
        Assert.Equal(governor, career.CanVisitUnderCover(Giver.Governor));
        Assert.Equal(contacts, career.CanVisitContactsUnderCover);
        Assert.False(career.CanVisitUnderCover(Giver.Officer));
        Assert.False(career.Buy(Good.Provisions, 1).Done);
        Assert.False(career.Repair().Done);
        Assert.True(career.AskCoverNews().Done);
        Assert.False(career.AskCoverNews().Done);
        if (contacts || governor) Assert.NotNull(career.Knows(Port));
        if (contacts) Assert.True(career.AskCoverTavernNews().Done);
        Assert.False(career.AskCoverTavernNews().Done);
        Assert.True(career.LeaveCover().Done);
        Assert.Equal(ship, career.Player.Id);
        Assert.Null(career.CoverPort);
        Assert.True(career.AtSea);
        Assert.True(career.CanSave);
    }

    [Fact]
    public void False_merchant_can_only_return_with_three_paid_tons()
    {
        var career = Attempt(ShoreCover.Merchant, caught: false);
        var stores = career.State.Ports[Port].Stores;
        var town = career.State.Ports[Port];
        var (packed, onHand, cash, townCash) = (career.Company.Cargo[Good.Provisions], stores[Good.Provisions], career.Purse, town.Purse);
        double paid = 0;
        for (var i = 0; i < 3; i++)
        {
            paid += career.QuoteCoverProvisions()!.Cost;
            Assert.True(career.BuyCoverProvisions().Done);
        }
        Assert.False(career.BuyCoverProvisions().Done);
        Assert.Equal(packed + 3, career.Company.Cargo[Good.Provisions], 6);
        Assert.Equal(onHand - 3, stores[Good.Provisions], 6);
        Assert.Equal(cash - paid, career.Purse, 6);
        Assert.Equal(townCash + paid, town.Purse, 6);
    }

    [Fact]
    public void A_discovered_envoy_can_pay_ransom_or_lose_time_in_jail()
    {
        var paying = Attempt(ShoreCover.Envoy, caught: true);
        var arrest = paying.ArrestAshore!;
        Assert.True(paying.UnderCover);
        Assert.False(paying.AtSea);
        Assert.False(paying.CanSave);
        Assert.Null(paying.CoverPort);
        Assert.False(paying.LeaveCover().Done);
        Assert.False(paying.AskCoverNews().Done);
        Assert.False(paying.EnterUnderCover(ShoreCover.Fisherman, ShoreWatch.Night, ShoreBribe.None).Done);
        var pesos = paying.Purse;
        Assert.True(paying.ResolveArrest(ArrestChoice.Ransom).Done);
        Assert.Equal(pesos - arrest.Ransom, paying.Purse, 6);
        Assert.True(paying.AtSea);
        Assert.Null(paying.ArrestAshore);

        var waiting = Attempt(ShoreCover.Envoy, caught: true);
        (waiting.Company.Chest, waiting.Company.Fortune, waiting.Company.Morale) = (25, 0, 8);
        var (day, ship) = (waiting.Day, waiting.Player.Id);
        Assert.False(waiting.ResolveArrest(ArrestChoice.Ransom).Done);
        Assert.True(waiting.UnderCover);
        Assert.True(waiting.ResolveArrest(ArrestChoice.Wait).Done);
        Assert.Equal(day + arrest.JailDays, waiting.Day, 6);
        Assert.Equal(ship, waiting.Player.Id);
        Assert.Equal(0, waiting.Purse);
        Assert.Null(waiting.Scene);
        Assert.True(waiting.CanSave);
    }

    [Fact]
    public void The_way_back_can_be_run_once_with_a_real_wound_if_caught()
    {
        var escaped = false;
        var wounded = false;
        for (ulong seed = 1; seed <= 32 && (!escaped || !wounded); seed++)
        {
            var career = OffBaracoa(seed);
            if (career.EnterUnderCover(ShoreCover.Envoy, ShoreWatch.Night, ShoreBribe.None).Done) continue;
            if (career.ResolveArrest(ArrestChoice.Run).Done)
            {
                Assert.True(career.AtSea);
                escaped = true;
            }
            else
            {
                Assert.True(career.ArrestAshore!.TriedToRun);
                Assert.True(career.WoundDays > 0);
                Assert.False(career.ResolveArrest(ArrestChoice.Run).Done);
                wounded = true;
            }
        }
        Assert.True(escaped && wounded);
    }

    private static Career OffBaracoa(ulong seed = 7)
    {
        var career = NationTests.Start(seed);
        career.State.Standing[Nation.Spain] = -100;
        Assert.False(NationTests.Call(career, Port).Done);
        Assert.Equal(Port, career.ClosedHarbour);
        return career;
    }

    private static Career Attempt(ShoreCover guise, bool caught)
    {
        for (ulong seed = 1; seed <= 32; seed++)
        {
            var career = OffBaracoa(seed);
            var watch = caught ? ShoreWatch.Night : ShoreWatch.Daylight;
            var bribe = caught ? ShoreBribe.None : ShoreBribe.Generous;
            var before = career.Purse;
            if (career.EnterUnderCover(guise, watch, bribe).Done == caught) continue;
            Assert.Equal(before - (int)bribe, career.Purse, 6);
            return career;
        }
        throw new InvalidOperationException("No example for the specified cover outcome.");
    }
}
