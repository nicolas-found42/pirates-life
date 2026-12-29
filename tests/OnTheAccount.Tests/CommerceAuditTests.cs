using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class CommerceAuditTests
{
    private static Career Start() => new(GameData.Rules, 7);

    private static Prize PrizeFor(Career career)
    {
        var prize = new Prize { Name = "Dryad", Kind = "brigantine", Hull = .5, Sails = .6, Guns = 8, Ship = -1, Crew = 12 };
        career.State.Prizes.Add(prize);
        return prize;
    }

    [Fact]
    public void Bulk_quote_is_pure_and_applies_only_the_displayed_trade_lots()
    {
        var career = Start();
        career.Company.Cargo[Good.Sugar] = 6;
        career.Company.Cargo[Good.Tobacco] = 4;
        var port = career.State.Ports["tortuga"];
        port.Purse = career.QuoteCargo(Good.Sugar, 2, buying: false).Pesos + .05;
        var before = career.Save();
        var food = career.Company.Cargo[Good.Provisions];
        Good[] choices = [Good.Sugar, Good.Tobacco, Good.Provisions];
        var plan = career.QuoteCargoSale(choices);
        Assert.Equal(before, career.Save());
        Assert.Equal(2, plan.Count);
        Assert.Equal(2, plan[0].Lot.Tons);
        Assert.Equal(0, plan[1].Lot.Tons);
        var chest = career.Company.Chest;
        Assert.True(career.SellCargo(choices).Done);
        Assert.Equal(chest + plan.Sum(x => x.Lot.Pesos), career.Company.Chest, 8);
        Assert.Equal(4, career.Company.Cargo[Good.Sugar]);
        Assert.Equal(4, career.Company.Cargo[Good.Tobacco]);
        Assert.Equal(food, career.Company.Cargo[Good.Provisions]);
    }

    [Fact]
    public void Buy_preview_charges_each_ton_at_its_marginal_price()
    {
        var career = Start();
        career.Company.Chest = 600;
        var port = career.State.Ports["tortuga"];
        port.Stores[Good.Sugar] = 12;
        var before = career.Purse;
        var next = career.Ask(Good.Sugar).Buy;
        var quote = career.QuoteCargo(Good.Sugar, 5, buying: true);
        Assert.True(quote.Tons > 1);
        Assert.True(quote.Pesos > next * quote.Tons);
        Assert.True(career.Buy(Good.Sugar, 5).Done);
        Assert.Equal(before - quote.Pesos, career.Purse, 8);
        Assert.Equal(12 - quote.Tons, port.Stores[Good.Sugar], 8);
    }

    [Fact]
    public void Partial_yard_work_targets_the_named_prize_and_preserves_its_guns()
    {
        var career = Start();
        var prize = PrizeFor(career);
        var full = career.QuoteYardWork(prize, replaceGuns: false, affordable: false);
        career.Company.Fortune = full.Labour / 2;
        career.Company.Chest = 0;
        var before = career.Save();
        var quote = career.QuoteYardWork(prize, replaceGuns: false);
        Assert.Equal(before, career.Save());
        Assert.Equal(.75, quote.Hull, 8);
        Assert.True(career.RepairVessel(prize, replaceGuns: false).Done);
        Assert.Equal(quote.Hull, prize.Hull, 8);
        Assert.Equal(8, prize.Guns);
        Assert.Equal("Good Intent", career.State.Flagship);
        Assert.Equal(1, career.Player.Hull);
        Assert.Equal(0, career.Purse, 8);
        Assert.Equal(quote.Days, career.Day, 8);
    }

    [Fact]
    public void Flag_transfer_and_scuttle_are_reachable_underway_and_preserve_save_integrity()
    {
        var career = Start();
        var prize = PrizeFor(career);
        Assert.True(career.RenameFleetVessel(null, "Western Star").Done);
        Assert.True(career.RenameFleetVessel(prize, "Eastern Star").Done);
        Assert.True(career.LeavePort().Done);
        career.Step();
        var hull = career.World.Find(prize.Ship)!;
        hull.MoveTo(career.Player.Position + new Vec2(30, 0), career.Player.Heading, 0);
        var men = career.Men;
        Assert.Null(career.CannotShiftFlag(prize));
        Assert.True(career.ShiftFlag(prize).Done);
        Assert.Same(hull, career.Player);
        Assert.Equal(men, career.Men);
        Assert.Equal("Eastern Star", career.State.Flagship);
        var old = Assert.Single(career.State.Prizes);
        Assert.Equal("Western Star", old.Name);
        career.Step();
        career.World.Find(old.Ship)!.MoveTo(career.Player.Position + new Vec2(30, 0), career.Player.Heading, 0);
        career.Company.Cargo[Good.Sugar] = career.Hold - career.Company.Cargo[Good.Provisions] - 1;
        var before = career.Save();
        var quote = career.QuotePrizeDisposal(old, sale: false);
        Assert.True(quote.Excess > 0);
        Assert.Equal(before, career.Save());
        Assert.True(career.ScuttlePrize(old).Done);
        Assert.Equal(1, career.FleetCount);
        Assert.Equal(quote.HoldAfter, career.Hold, 8);
        Assert.Equal(career.Hold, career.Laden, 8);
        Assert.Equal(career.State.Flagship, Career.Load(career.Rules, career.Save(), "fleet transfer").State.Flagship);
    }

    [Fact]
    public void A_full_hold_allows_deck_recruitment_without_reserves()
    {
        var career = Start();
        career.Company.Cargo[Good.Provisions] = career.Hold;
        var available = career.PlanRecruitment(int.MaxValue);
        Assert.True(available.Deck > 0);
        Assert.Equal(0, available.Reserves);
        Assert.True(career.Recruit(available.Total).Done);
        Assert.Equal(0, career.Room);
        Assert.Equal(0, career.ReserveCrew);
    }
    [Fact]
    public void Wealth_and_output_do_not_buy_recruits_with_a_fixed_pool()
    {
        var roles = new List<int>();
        foreach (var purse in new[] { 0, 20000 })
            foreach (var population in new[] { 300, 8000 })
            {
                var c = Start();
                var port = c.State.Ports["tortuga"];
                port.Population = population;
                port.Wealth = population;
                port.Men = 40;
                c.Company.Fortune = purse;
                roles.Add(c.Willing);
                Assert.True(c.Willing > 0);
            }
        Assert.Single(roles.Distinct());
    }

    [Theory]
    [InlineData("testimony", 65, true)]
    [InlineData("papers", 50, false)]
    [InlineData("leave", 65, true)]
    public void Watch_at_the_tavern_resolves_once_with_specific_outcomes(string action, double word, bool done)
    {
        var career = Start();
        career.State.InPort = "antigua";
        var port = career.State.Ports["antigua"];
        port.Heat = 6;
        career.State.Renown.Word = word;
        var willing = career.Willing;
        Assert.True(career.GuardInterceptsTavern);
        Assert.Equal(done, career.SettleTavernGuard(action).Done);
        Assert.False(career.GuardInterceptsTavern);
        if (action == "testimony") Assert.True(career.Willing > willing);
        else Assert.Equal(willing, career.Willing);
        Assert.Equal(action == "papers" ? 8 : 6, port.Heat);
        Assert.False(career.SettleTavernGuard("testimony").Done);
    }

    [Fact]
    public void Bartender_recommends_only_held_goods_from_a_current_reachable_report()
    {
        var career = Start();
        var to = "antigua";
        career.Company.Cargo[Good.Tobacco] = 4;
        career.State.Notebook[to] = new Report(to, "Arriving sloop", (int)career.Day, 1000, 0, 0, 250,
            "Council", "", new Dictionary<Good, int> { [Good.Tobacco] = 500, [Good.Cloth] = 1000 });
        var advice = career.CargoBuyer();
        Assert.NotNull(advice);
        Assert.Equal(to, advice.Port);
        Assert.Contains("tobacco", advice.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("cloth", advice.Text, StringComparison.Ordinal);
        career.State.Notebook[to] = career.State.Notebook[to] with { Day = (int)career.Day - 91 };
        Assert.Null(career.CargoBuyer());
    }

    [Fact]
    public void Harbour_can_admit_you_while_the_merchant_explains_refusal()
    {
        var career = Start();
        var to = "antigua";
        var town = career.State.Ports[to];
        town.Heat = 12;
        Assert.Null(career.Refusal(to));
        Assert.NotNull(career.MerchantRefusal(to));
        Assert.Contains("counter is closed", career.MerchantTerms(to), StringComparison.Ordinal);
        town.TreatyUntil = career.Day + 30;
        Assert.Null(career.MerchantRefusal(to));
        Assert.Contains("treaty", career.MerchantTerms(to), StringComparison.Ordinal);
    }

    [Fact]
    public void Specialist_patch_rate_requires_an_embarked_officer_and_tends_only_the_flagship()
    {
        double Voyage(bool carpenter, bool sailmaker, bool commandPrize, out double sails, out double prizeHull)
        {
            var c = Start();
            var prize = PrizeFor(c);
            c.Player.Fit(hull: .5, sails: .5);
            var yard = c.Rules.Data.Officers.Roster;
            foreach (var (job, hired) in new[] { (Job.Carpenter, carpenter), (Job.Sailmaker, sailmaker) })
            {
                if (!hired) continue;
                var (id, profile) = yard.First(kv => kv.Value.Job == job);
                var officer = new Officer { Id = id, Name = profile.Name, Job = job, Temperament = profile.Temperament };
                c.State.Officers.Add(officer);
                if (commandPrize && job == Job.Carpenter) Assert.True(c.Assign(prize, officer).Done);
            }
            Assert.True(c.LeavePort().Done);
            c.Pass(30);
            sails = c.Player.Sails;
            prizeHull = prize.Hull;
            return c.Player.Hull;
        }

        Assert.Equal(.5, Voyage(false, false, false, out var sailsWithout, out var prizeWithout), 8);
        Assert.Equal(.5, sailsWithout, 8);
        Assert.Equal(.56, Voyage(true, true, false, out var sailsWith, out var prizeWith), 8);
        Assert.Equal(.59, sailsWith, 8);
        Assert.Equal(.5, Voyage(true, true, true, out var sailsAway, out var prizeAway), 8);
        Assert.Equal(.59, sailsAway, 8);
        Assert.Equal(prizeWithout, prizeWith, 8);
        Assert.Equal(prizeWithout, prizeAway, 8);
    }

}
