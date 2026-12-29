using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class AccountTests
{
    [Fact]
    public void A_real_surrender_gets_one_confrontation_and_the_escort_cannot_be_farmed_after_reload()
    {
        var career = NationTests.Start(23);
        Assert.True(career.OpenAccount().Done);
        Assert.True(NationTests.Call(career, "petitGoave").Done);
        Assert.True(career.Pursue(Subscriber.Paymaster, "witness").Done);
        Assert.True(career.Pursue(Subscriber.Paymaster, "proof").Done);
        var port = career.AccountDestination(Subscriber.Paymaster)!;
        Assert.True(NationTests.Call(career, port).Done);
        foreach (var local in career.State.Vessels.Where(v => v.From == port && v.Lying && v.Trade == Trade.Warship))
            local.Dispatch = new Dispatch(port, Consignment.Supplies, null);
        Assert.True(career.Pursue(Subscriber.Paymaster, "dispatch").Done);
        var pay = Assert.IsType<Vessel>(career.PayShip);
        Assert.Equal(career.State.SubscriberCharter, pay.Id);
        Assert.True(career.LeavePort().Done);
        TrafficTests.Lay(career, pay, new Vec2(-900, 0), new Vec2(120, 0), pay.To);
        var hull = career.World.Find(pay.Ship)!;
        hull.MoveTo(career.Player.Position + new Vec2(48, 0), 0, 0);
        hull.Fit(sails: 0);
        career.Step(new Command.CutClock(true), new Command.Engage(hull.Id, false));
        Assert.Contains(career.World.Events, e => e is WorldEvent.ShipStruck s && s.Ship == hull);
        Assert.Equal(Subscriber.Paymaster, career.FacingSubscriber);
        Assert.False(career.CanSave);
        var scene = Assert.IsType<FaceOff>(career.Scene);
        while (scene.Won < 2 && scene.Lost < 2) career.Choose(scene.Now!.Choices.MaxBy(c => c.Chance)!.Key);
        if (scene.Won == 2) career.Choose("expose");
        Assert.Null(career.PayShip);
        Assert.Null(career.Spoils);
        var replay = Career.Load(career.Rules, career.Save(), "under safe conduct");
        var returned = replay.World.Find(hull.Id)!;
        Assert.True(replay.World.Captains.Single(c => c.Ship == returned).SafeConduct);
        Assert.True(returned.Sails > 0);
        replay.Take(returned);
        Assert.Null(replay.Spoils);
        Assert.Equal(Fate.Afloat, returned.Fate);
        Assert.Equal(1, replay.State.Account.Hunts[Subscriber.Paymaster].Attempts);
        Assert.False(replay.DecidePrize(PrizeFate.Keep).Done);
        Assert.DoesNotContain(replay.State.Prizes, p => p.Name == pay.Name);
    }

    [Fact]
    public void A_failed_second_encounter_can_never_reopen_the_case_or_end_free_play()
    {
        for (ulong seed = 1; seed < 40; seed++)
        {
            var career = AtPellow(seed);
            for (var attempt = 1; attempt <= 2; attempt++)
            {
                if (attempt == 2)
                    Assert.True(NationTests.Call(career, career.AccountDestination(Subscriber.Insurer)!).Done);
                Assert.True(career.Pursue(Subscriber.Insurer, "receipt").Done);
                Assert.True(career.Pursue(Subscriber.Insurer, "confront").Done);
                var exchange = Assert.IsType<FaceOff>(career.Scene);
                while (exchange.Won < 2 && exchange.Lost < 2) career.Choose("bluff");
                if (exchange.Won == 2) break;
                career = Career.Load(career.Rules, career.Save(), "escaped");
                if (attempt == 1) continue;
                Assert.Empty(career.AccountChoices(Subscriber.Insurer));
                Assert.False(career.Pursue(Subscriber.Insurer, "confront").Done);
                Assert.Null(career.AccountDestination(Subscriber.Insurer));
                Assert.Contains("Pellow", career.AccountEpilogue);
                Assert.DoesNotContain("Marsh", career.AccountEpilogue);
                Assert.True(career.LeavePort().Done);
                Assert.True(career.AtSea);
                return;
            }
        }
        Assert.Fail("No double escape with a repeated weak bluff.");
    }

    [Fact]
    public void The_false_identity_needs_the_right_door_and_is_consumed_on_confrontation()
    {
        foreach (var disguise in new[] { ShoreCover.Fisherman, ShoreCover.Merchant })
        {
            var career = AtPellow(19);
            Assert.True(career.LeavePort().Done);
            career.State.Standing[Nation.England] = -90;
            for (var attempt = 0; attempt < 6; attempt++)
            {
                career.EnterUnderCover(disguise, ShoreWatch.Night, ShoreBribe.None);
                if (career.ArrestAshore is null) break;
                Assert.False(career.Pursue(Subscriber.Insurer, "receipt").Done);
                Assert.True(career.ResolveArrest(ArrestChoice.Wait).Done);
            }
            Assert.Equal("portRoyal", career.CoverPort);
            Assert.Null(career.State.InPort);
            Assert.False(career.Pursue(Subscriber.Insurer, "policy").Done);
            if (disguise == ShoreCover.Fisherman)
            {
                Assert.False(career.Pursue(Subscriber.Insurer, "receipt").Done);
                Assert.True(career.UnderCover);
                continue;
            }
            Assert.True(career.Pursue(Subscriber.Insurer, "receipt").Done);
            Assert.True(career.Pursue(Subscriber.Insurer, "confront").Done);
            Assert.False(career.UnderCover);
            Assert.IsType<FaceOff>(career.Scene);
        }
    }

    private static Career AtPellow(ulong seed)
    {
        var career = NationTests.Start(seed);
        Assert.True(career.OpenAccount().Done);
        Assert.True(career.Pursue(Subscriber.Insurer, "witness").Done);
        Assert.True(NationTests.Call(career, "portRoyal").Done);
        return career;
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("signature")]
    [InlineData("phantom-verdict")]
    [InlineData("unearned-dividend")]
    [InlineData("stolen-ending")]
    [InlineData("extra-encounter")]
    public void Tampered_hunts_do_not_become_valid_progress(string damage)
    {
        var career = AtPellow(2);
        var account = career.State.Account;
        switch (damage)
        {
            case "missing": account.Hunts.Remove(Subscriber.Silver); break;
            case "signature": account.Identified = true; break;
            case "phantom-verdict": account.Hunts[Subscriber.Paymaster].Verdict = SubscriberVerdict.Settle; break;
            case "unearned-dividend": account.NextDividend = 90; break;
            case "stolen-ending": account.Ending = AccountEnding.Pardon; break;
            case "extra-encounter": account.Hunts[Subscriber.Insurer].Attempts = 3; break;
        }
        Assert.Throws<DataFileException>(() => Career.Load(career.Rules, career.Save(), damage));
    }
}
