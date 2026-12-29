using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class CommerceAcceptanceTests
{
    private static Career Start() => new(GameData.Rules, 7);

    private static Officer Hire(Career c, Job job)
    {
        var (id, profile) = c.Rules.Data.Officers.Roster.First(kv => kv.Value.Job == job);
        var officer = new Officer { Id = id, Name = profile.Name, Job = job, Temperament = profile.Temperament };
        c.State.Officers.Add(officer);
        return officer;
    }

    private static Prize Attach(Career c, Officer? skipper = null)
    {
        var prize = new Prize { Name = "Dryad", Kind = "brigantine", Hull = .5, Sails = .6, Guns = 8, Ship = -1, Crew = 12 };
        c.State.Prizes.Add(prize);
        if (skipper is not null) Assert.True(c.Assign(prize, skipper).Done);
        return prize;
    }

    [Fact]
    public void Quartermaster_lifts_the_morale_target_without_a_second_desertion_discount()
    {
        static (double Target, double Loss, double Morale) Arrival(bool quartermaster)
        {
            var c = Start();
            c.Player.Fit(crew: 60);
            if (quartermaster) Hire(c, Job.Quartermaster);
            Assert.True(c.LeavePort().Done);
            c.Company.Morale = 15;
            c.Company.Began = c.Day - 600;
            c.Company.Grief = 8;
            var target = c.MoraleTarget;
            Assert.True(c.DesertionWarning);
            // Compare the same random draw before any arrival event or officer conversation uses it.
            c.Desert();
            Assert.Equal(15, c.Company.Morale);
            var loss = 60 - c.Player.Crew;
            c.Pass(1);
            return (target, loss, c.Company.Morale);
        }

        var without = Arrival(false);
        var with = Arrival(true);
        Assert.Equal(6, with.Target - without.Target, 8);
        Assert.InRange(without.Loss, 4, 11);
        Assert.Equal(without.Loss, with.Loss);
        Assert.True(with.Morale > without.Morale);
    }

    [Theory]
    [InlineData("pay", true, 2000)]
    [InlineData("pay", true, 10)]
    [InlineData("face", true, 2000)]
    [InlineData("go", true, 2000)]
    [InlineData("go", false, 2000)]
    public void Mutiny_preview_and_outcome_preserve_the_right_shares_crew_and_commands(
        string action, bool prize, int chest)
    {
        var c = Start();
        var officer = Hire(c, Job.Quartermaster);
        officer.Loyalty = 7;
        officer.WarnedUntil = 90;
        if (prize) Attach(c);
        c.Player.Fit(crew: 50);
        c.Company.Chest = chest;
        Assert.True(c.LeavePort().Done);
        c.Company.Morale = 5;
        c.Company.Grief = 40;
        c.Company.Began = c.Day - 1500;
        c.Pass(2);
        var scene = Assert.IsAssignableFrom<IScene>(c.Scene);
        Assert.Equal("Mutiny", scene.Now?.Heading);
        Assert.Contains(prize ? "Dryad" : "boats", scene.Now!.Story, StringComparison.Ordinal);
        var amount = c.Company.Chest;
        var crew = c.Player.Crew;
        var shares = c.Company.Shares;
        if (chest == 10)
        {
            Assert.NotNull(scene.Now.Choices.Single(x => x.Key == "pay").Closed);
            Assert.Throws<ArgumentException>(() => c.Choose("pay"));
            Assert.Equal(amount, c.Company.Chest);
            c.Choose("go");
        }
        else c.Choose(action);

        var split = c.Player.Crew < crew;
        if (action == "go" || chest == 10) Assert.True(split);
        if (action == "pay" && chest > 10) Assert.False(split);
        var expected = split ? amount - Math.Round(amount * .5) : action == "pay" ? amount - Math.Round(amount * .6) : amount;
        Assert.Equal(expected, c.Company.Chest, 8);
        Assert.Equal(split ? crew - Math.Floor(crew / 2) : crew, c.Player.Crew, 8);
        Assert.Equal(prize && !split ? 1 : 0, c.State.Prizes.Count);
        Assert.Equal(!split, c.State.Officers.Contains(officer));
        Assert.Equal(shares, c.Company.Shares);
        var restored = Career.Load(c.Rules, c.Save(), "crew outcome");
        Assert.Equal(c.Save(), restored.Save());
    }

    [Theory]
    [InlineData(3)]
    [InlineData(30)]
    public void Cooper_changes_daily_draw_by_the_same_amount_at_both_stock_levels(int provisions)
    {
        foreach (var skill in new[] { 0, 3 })
        {
            var c = Start();
            c.Player.Fit(crew: 40);
            if (skill > 0) Hire(c, Job.Cooper).Skill = skill;
            c.Company.Cargo[Good.Provisions] = provisions;
            Assert.True(c.LeavePort().Done);
            var net = (1 - skill * .06) / 30.4;
            Assert.Equal(provisions / net, c.MonthsOfFood * 30.4, 8);
            c.Pass(1);
            Assert.Equal(provisions - net, c.Company.Cargo[Good.Provisions], 8);
        }
    }

    [Fact]
    public void Prize_sale_preview_explains_captain_recall_and_cargo_before_exact_settlement()
    {
        var c = Start();
        var officer = Hire(c, Job.Carpenter);
        var prize = Attach(c, officer);
        c.Company.Cargo[Good.Sugar] = 55;
        var before = c.Save();
        Assert.Contains(officer.Name, c.State.Officers.Select(x => x.Name));
        Assert.Contains("Recall", c.QuotePrizeDisposal(prize, sale: true).Closed!, StringComparison.Ordinal);
        Assert.Equal(before, c.Save());
        Assert.True(c.Assign(prize, null).Done);
        Assert.True(c.QuotePrizeDisposal(prize, sale: true).Excess > 0);
        c.Company.Cargo[Good.Sugar] = 10;
        var quote = c.QuotePrizeDisposal(prize, sale: true);
        Assert.Null(quote.Closed);
        var (chest, crew, hold) = (c.Company.Chest, c.Player.Crew, c.Laden);
        Assert.True(c.SellPrize(prize).Done);
        Assert.Equal(chest + quote.Payout, c.Company.Chest, 8);
        Assert.Equal(crew + quote.Returned, c.Player.Crew, 8);
        Assert.Equal(hold, c.Laden, 8);
        Assert.True(c.IsAboard(officer));
        Assert.Empty(c.State.Prizes);
    }
    [Theory]
    [InlineData("antigua")]
    [InlineData("baracoa")]
    [InlineData("havana")]
    public void Neutral_captains_trade_across_crowns_until_the_counter_has_a_local_reason(string port)
    {
        foreach (var origin in new[] { Nation.England, Nation.Spain })
        {
            var captain = CaptainProfile.Original with { Nation = origin };
            var c = new Career(GameData.Rules, 7, profile: captain);
            Assert.Null(c.Refusal(port));
            Assert.Null(c.MerchantRefusal(port));
            c.State.Ports[port].Heat = 12;
            Assert.Null(c.Refusal(port));
            Assert.Contains("counter is closed", c.MerchantTerms(port), StringComparison.Ordinal);
            c.State.Ports[port].TreatyUntil = c.Day + 20;
            Assert.Contains("trade treaty", c.MerchantTerms(port), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Returning_a_commanded_specialist_restores_the_single_flagship_benefit()
    {
        var c = Start();
        var cooper = Hire(c, Job.Cooper);
        var prize = Attach(c);
        var full = c.MonthlyRations;
        Assert.Equal(full * .06, c.MonthlySpoilageSaved, 8);
        Assert.True(c.Assign(prize, cooper).Done);
        Assert.Equal(0, c.MonthlySpoilageSaved);
        Assert.Null(c.Aboard(Job.Cooper));
        Assert.True(c.Assign(prize, null).Done);
        Assert.Same(cooper, c.Aboard(Job.Cooper));
        Assert.Equal(full * .06, c.MonthlySpoilageSaved, 8);
        Assert.False(c.Assign(prize, null).Done);
        Assert.Equal(full * .06, c.MonthlySpoilageSaved, 8);
    }

    [Fact]
    public void Previewing_a_hunt_does_not_commit_and_a_vanished_quarry_cannot_be_accepted()
    {
        var c = Start();
        var harbour = c.State.InPort!;
        var target = c.State.Vessels.First(v => v.Trade == Trade.Merchant);
        var offer = new Mission
        {
            Id = c.State.NextMission++, Kind = Errand.Hunt, Giver = Giver.Governor, For = Nation.Pirates,
            From = harbour, To = target.To, Vessel = target.Id, Ship = target.Name,
            Title = "Trial hunt", Story = "Locate the reported ship", Spot = c.Rules.Chart.Aim(target.To),
            Pay = 120, Standing = 2, Days = 30, State = Progress.Offered,
        };
        c.State.Missions.Add(offer);
        var before = c.Save();
        var place = c.Destination(offer);
        var until = c.Deadline(offer);
        Assert.True(c.Rules.Chart.Places.ContainsKey(place));
        Assert.Equal(before, c.Save());
        Assert.True(c.Accept(offer).Done);
        Assert.Equal(until, c.Deadline(offer));
        Assert.Equal(place, c.Destination(offer));
        Assert.False(c.Accept(offer).Done);
        Assert.Single(c.Orders, m => m.Id == offer.Id);

        var gone = Start();
        var next = new Mission
        {
            Id = gone.State.NextMission++, Kind = Errand.Hunt, Giver = Giver.Governor, For = Nation.Pirates,
            From = gone.State.InPort!, To = offer.To, Vessel = int.MaxValue, Ship = target.Name,
            Title = offer.Title, Story = offer.Story, Spot = offer.Spot, Pay = 120, Standing = 2, Days = 30, State = Progress.Offered,
        };
        gone.State.Missions.Add(next);
        var purse = gone.Purse;
        Assert.NotNull(gone.CannotTake(next));
        Assert.False(gone.Accept(next).Done);
        Assert.Equal(purse, gone.Purse);
        Assert.Empty(gone.Orders);
    }

}
