using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class PoliticsVoyageTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Only_the_named_quarry_pays_even_when_both_English_ships_are_lawful_prizes(bool pursueHunt)
    {
        var career = new Career(GameData.Rules, 22, difficulty: Difficulty.Landsman, homePort: true, startYear: 1690,
            profile: new CaptainProfile(Gender.Woman, 2, Nation.France, Specialty.Gunnery));
        career.State.Standing[Nation.France] = 10;
        Assert.True(career.AcceptHonour().Done);
        career.Pass(16); // Let the opening fleet sail, then refresh the audience.
        Assert.True(career.LeavePort().Done);
        Assert.True(career.EnterPort().Done);

        var merchant = Assert.IsType<Vessel>(career.CommissionMerchantLead(Nation.France));
        var hunt = Assert.Single(career.Offers, m => m is { Kind: Errand.Hunt, Giver: Giver.Governor });
        var quarry = Assert.IsType<Vessel>(career.ShipOf(hunt));
        Assert.Equal(quarry.Name, hunt.Ship);
        Assert.Equal(quarry.To, hunt.To);
        Assert.NotEqual(merchant.Id, quarry.Id);
        Assert.Equal(Nation.England, quarry.Nation);
        Assert.Equal(quarry.Nation, merchant.Nation);
        var quote = hunt.Pay;
        Assert.True(quote > 0);
        Assert.True(career.Accept(hunt).Done);
        Assert.True(career.Recruit(100).Done);
        Assert.True(career.LeavePort().Done);

        var expected = pursueHunt ? quarry : merchant;
        var course = pursueHunt ? hunt.To : merchant.To;
        var target = Intercept(career, course, pursueHunt ? hunt.Ship! : merchant.Name);
        Assert.Same(expected, career.VesselOf(target));
        Assert.Equal(course, expected.To);
        Assert.True(career.Lawful(expected.Nation));
        Assert.Equal(pursueHunt ? "The one you were sent for" : "Your commission covers her", career.Licence(expected));
        career.Step(new Command.Engage(target.Id, WithGunfire: false));
        Assert.Contains(target, career.World.Engagement!.Opponents);
        var bot = new CareerBot(career, raids: true);
        for (var tick = 0; tick < 8000 && career.Spoils is null && (career.World.Engagement is not null || career.Scene is not null); tick++)
            bot.Turn();
        Assert.Same(expected, Assert.IsType<Spoils>(career.Spoils).Vessel);
        Assert.True(career.DecidePrize(PrizeFate.Sink).Done);
        Assert.Equal(pursueHunt ? Progress.Done : Progress.Taken, hunt.State);

        var home = new PassagePilot(hunt.From);
        for (var tick = 0; tick < 12000 && career.Offing != hunt.From; tick++) Sail(career, home);
        Assert.Equal(hunt.From, career.Offing);
        var chest = career.Company.Chest;
        Assert.True(career.EnterPort().Done);
        Assert.Equal(pursueHunt ? quote : 0, career.Company.Chest - chest, 6);
        Assert.Equal(!pursueHunt, career.Orders.Contains(hunt));
    }

    private static Ship Intercept(Career career, string destination, string name)
    {
        // Follow the reported course until the lookout can pick out the named ship nearby.
        var course = new PassagePilot(destination);
        var me = career.Player;
        for (var tick = 0; tick < 9000 && career.World.Engagement is null; tick++)
        {
            var ship = career.World.Ships.FirstOrDefault(s => career.VisibleToLookout(s) && career.VesselOf(s)?.Name == name);
            if (ship is null || (ship.Position - me.Position).Length >= 500)
            {
                Sail(career, course);
                continue;
            }
            var gap = ship.Position - me.Position;
            if (gap.Length < career.World.Clearness * career.World.Tuning.Engagement.CommitRange * .85) return ship;
            var heading = Seamanship.BestHeading(career.World, me, gap.Bearing, reach: gap.Length);
            career.Step(new Command.SetHelm(me.Id, Angles.Wrap180(heading - me.Heading) / 20), new Command.SetSail(me.Id, Sim.Sail.Full));
        }
        throw new InvalidOperationException($"Could not catch {name} on the way to {destination}.");
    }

    private static void Sail(Career career, PassagePilot pilot)
    {
        var (helm, sail) = pilot.Orders(career.World);
        career.Step(helm, sail);
    }

    [Fact]
    public void Retirement_preserves_five_historical_settlements_but_only_four_classic_credits()
    {
        var career = new Career(GameData.Rules, 2);
        // Open historical berths at Tortuga just before Teach is due. Let the ordinary daily update fill them.
        career.World.Skip(new DateOnly(1704, 1, 1).DayNumber - career.Date.DayNumber - 1);
        career.State.Calendar = (long)career.Day;
        career.State.Moved = career.Day;
        foreach (var rival in career.State.Rivals.Where(r => !career.Profile(r).History))
            career.EndRival(rival, RivalStatus.Retired);
        foreach (var vessel in career.State.Vessels.Where(v => v.Trade == Trade.Pirate))
        {
            vessel.From = vessel.To = "tortuga";
            vessel.Position = career.Rules.Chart.Aim("tortuga");
            vessel.SailsOn = career.Day + 30;
        }
        career.Pass(1);
        career.Company.Fortune = 2000;
        foreach (var id in new[] { "kidd", "lolonnais", "teach", "morgan", "de-graaf" })
        {
            var rival = career.State.Rivals.Single(r => r.Id == id);
            Assert.True(career.ChooseRival(rival, "befriend").Done);
            Assert.False(career.ChooseRival(rival, "befriend").Done);
        }
        career.Company.Chest = 420; // Plunder left to divide after paying the five gifts.
        Assert.True(career.Retire().Done);
        var retired = Career.Load(career.Rules, career.Save(), "After retirement");
        Assert.True(retired.Retired);
        var fame = Assert.Single(retired.ExplainFame(), f => f.Line.Source == "Rivals");
        Assert.Equal(15, fame.Line.Earned, 8);
        Assert.Contains("5 historical captains settled", fame.Current);
        Assert.Equal(4, retired.PiratesDefeatedCount);
        Assert.Equal(5, retired.AchievementRecaps().Count(a => a.Category == "Rivals" && a.Date is not null));
        Assert.All(retired.NineRivalsProgress(), slot => Assert.False(slot.StillReachable));
    }
}
