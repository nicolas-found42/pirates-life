using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class AssaultTests
{
    private const string Target = "baracoa";

    private static Career AtTown(int garrison = 5, int fort = 0, ulong seed = 7)
    {
        var career = new Career(GameData.Rules, seed);
        Assert.True(career.LeavePort().Done);
        var harbour = GameData.Chart.Map.Harbours[Target];
        career.Player.MoveTo(harbour.Anchorage(), harbour.Seaward, 0);
        var town = career.State.Ports[Target];
        town.Fort = fort;
        town.Garrison = garrison;
        return career;
    }

    [Fact]
    public void Plans_cost_money_once_and_stay_with_the_save()
    {
        var career = AtTown(60, 36);
        var brief = career.AssaultAt(Target)!;
        var purse = career.Purse;
        Assert.True(career.BuyAssaultPlans(Target).Done);
        Assert.Equal(purse - brief.PlansPrice, career.Purse);
        Assert.False(career.BuyAssaultPlans(Target).Done);
        Assert.False(career.BuyAssaultPlans("tortuga").Done);

        var restored = Career.Load(GameData.Rules, career.Save(), "After buying plans");
        Assert.True(restored.AssaultAt(Target)!.Plans);
        Assert.False(restored.BuyAssaultPlans(Target).Done);
        Assert.Equal(career.Purse, restored.Purse);
    }

    [Fact]
    public void Plans_and_weakened_defences_improve_the_shown_odds()
    {
        var campaign = AtTown(45);
        static double Inspect(Career career)
        {
            Assert.True(career.BeginAssault(Target).Done);
            var choices = career.Scene!.Now!.Choices;
            var odds = choices.Where(c => c.Chance.HasValue).Max(c => c.Chance!.Value);
            career.Choose("leave");
            return odds;
        }

        var unprepared = Inspect(campaign);
        Assert.True(campaign.BuyAssaultPlans(Target).Done);
        var planned = Inspect(campaign);
        campaign.State.Ports[Target].DefenceLoss = 0.4;
        var weakened = Inspect(campaign);
        Assert.True(unprepared < planned && planned < weakened);
        Assert.Equal(0.6, campaign.AssaultAt(Target)!.Readiness, 8);
        Assert.Equal(0, campaign.State.Standing[Nation.Spain]);
    }

    [Fact]
    public void Landing_requires_the_anchorage_and_enough_hands_beyond_sailing_crews()
    {
        var career = AtTown();
        var harbour = GameData.Chart.Map.Harbours[Target];
        var home = GameData.Chart.Map.Harbours["tortuga"];
        career.Player.MoveTo(home.Anchorage(), home.Seaward, 0);
        Assert.Contains("anchorage", career.BeginAssault(Target).Text);
        career.Player.MoveTo(harbour.Anchorage(), harbour.Seaward, 0);
        career.Player.Fit(crew: career.Flagship.MinCrew + 2);
        Assert.Contains("18 hands", career.BeginAssault(Target).Text);
        Assert.Null(career.Scene);
        Assert.True(career.CanSave);
    }

    [Fact]
    public void Nearby_prizes_send_only_spare_hands_and_can_keep_them_on_board()
    {
        var career = AtTown();
        var ownHands = career.AssaultAt(Target)!.LandableCrew;
        var ship = career.World.AddShip(career.Flagship, career.Player.Position + new Vec2(40, 0), career.Player.Heading, career.Player.Kind);
        ship.Fit(crew: career.Flagship.MinCrew + 12);
        var prize = new Prize { Name = "Bonne Heure", Kind = ship.Kind, Hull = 1, Sails = 1, Guns = ship.Guns, Ship = ship.Id, Crew = ship.Crew };
        career.State.Prizes.Add(prize);
        Assert.Equal(ownHands + 12, career.AssaultAt(Target)!.LandableCrew);

        prize.Order = FleetOrder.Withdraw;
        Assert.Equal(ownHands, career.AssaultAt(Target)!.LandableCrew);
        prize.Order = FleetOrder.Screen;
        ship.MoveTo(career.Player.Position + new Vec2(career.Rules.Data.Meeting.HelpRange + 1, 0), ship.Heading, 0);
        Assert.Equal(ownHands, career.AssaultAt(Target)!.LandableCrew);
    }

    [Fact]
    public void Taking_boats_ashore_pauses_saves_and_withdrawal_costs_real_hands()
    {
        var career = AtTown(garrison: 70);
        var before = career.Men;
        var chest = career.Company.Chest;
        var day = career.Day;
        var decision = SendBoats(career, guardRetreat: false);
        Assert.Contains(decision.Heading, new[] { "A relief column", "The street is blocked", "A white cloth at the gate" });
        Assert.False(career.CanSave);
        Assert.Throws<InvalidOperationException>(() => career.Save());
        career.Choose("withdraw");
        Assert.Single(career.Scene!.Now!.Choices);
        career.Choose("return");
        Assert.Null(career.Scene);
        Assert.True(career.Men < before);
        Assert.Equal(chest, career.Company.Chest);
        Assert.True(career.Day > day);
        Assert.True(career.State.Standing[Nation.Spain] < 0);
        Assert.Contains("on its guard", career.BeginAssault(Target).Text);
        var restored = Career.Load(GameData.Rules, career.Save(), "After pulling back");
        Assert.Contains("on its guard", restored.BeginAssault(Target).Text);
    }

    [Theory]
    [InlineData("press", 3)]
    [InlineData("withdraw", 2)]
    public void A_repulse_and_a_voluntary_retreat_charge_only_the_opening_offence(string action, int casualties)
    {
        var career = AtTown(garrison: 10, seed: 8);
        var men = career.Men;
        var chest = career.Company.Chest;
        var day = career.Day;
        var choice = SendBoats(career, guardRetreat: false);
        // At this gate, demanding the treasury keys risks an actual fight.
        Assert.NotNull(choice.Choices.Single(c => c.Key == "press").Chance);
        Assert.Equal(-7.5, career.State.Standing[Nation.Spain]);
        career.Choose(action);
        Assert.Equal("Back to the ships", career.Scene!.Now!.Heading);
        career.Choose("return");

        Assert.Null(career.LastTownVictory);
        Assert.Equal(men - casualties, career.Men);
        Assert.Equal(chest, career.Company.Chest);
        Assert.Equal(Nation.Spain, career.RulerOf(Target));
        Assert.Equal(day + 1, career.Day);
        Assert.Equal(-7.5 + career.Rules.Data.Standing.FadePerMonth / 30, career.State.Standing[Nation.Spain], 8);
        Assert.Equal(day + 21, career.State.Ports[Target].AssaultAlarmUntil);
        Assert.Equal(day + 90, career.State.Ports[Target].AssaultUntil);
    }

    [Theory]
    [InlineData(20, false, 0)]
    [InlineData(21, false, 7.5)]
    [InlineData(20, true, 37.5)]
    [InlineData(21, true, 37.5)]
    public void A_repeat_landing_checks_the_exact_alarm_deadline_and_breaks_an_active_pardon(int days, bool pardon, double loss)
    {
        // An earlier bombardment raised the alarm without starting the 90-day landing recovery.
        var career = AtTown();
        var town = career.State.Ports[Target];
        var alarm = career.Day + 21;
        town.AssaultAlarmUntil = alarm;
        career.State.Standing[Nation.Spain] = -7.5;
        career.Pass(days);
        if (pardon) career.With(Nation.Spain).PardonUntil = career.Day + 100;
        var before = career.State.Standing[Nation.Spain];
        var word = career.State.Renown.Word;

        SendBoats(career, guardRetreat: false);

        Assert.Equal(loss, before - career.State.Standing[Nation.Spain], 8);
        Assert.Equal(pardon ? 20 : 0, word - career.State.Renown.Word, 8);
        Assert.False(career.HasPardon(Nation.Spain));
        Assert.Equal(loss == 0 ? alarm : career.Day + 21, town.AssaultAlarmUntil);
    }

    [Fact]
    public void An_existing_assault_alarm_does_not_hide_a_new_breach_of_pardon()
    {
        var career = AtTown();
        career.State.Ports[Target].AssaultAlarmUntil = career.Day + 21;
        career.With(Nation.Spain).PardonUntil = career.Day + 100;
        var word = career.State.Renown.Word;
        SendBoats(career, guardRetreat: true);
        Assert.False(career.HasPardon(Nation.Spain));
        Assert.True(career.State.Renown.Word < word);
    }

    [Fact]
    public void More_retreat_guards_save_hands_on_the_way_back_to_the_ships()
    {
        static double AfterWithdrawal(bool wellGuarded)
        {
            var career = AtTown(garrison: 75);
            SendBoats(career, guardRetreat: wellGuarded);
            career.Choose("withdraw");
            career.Choose("return");
            return career.Men;
        }

        Assert.True(AfterWithdrawal(true) > AfterWithdrawal(false));
    }

    [Theory]
    [InlineData("plunder", true)]
    [InlineData("ransom", false)]
    public void Payment_comes_from_the_town_and_only_plunder_takes_its_cargo(string term, bool cargo)
    {
        var career = AtTown();
        var town = career.State.Ports[Target];
        town.Stores[Good.Sugar] = 120;
        var chest = career.Company.Chest;
        var sugar = career.Company.Cargo[Good.Sugar];
        var purse = town.Purse;
        var ruler = career.RulerOf(Target);
        WinTheLanding(career);
        career.Choose(term);
        Assert.Equal(ruler, career.RulerOf(Target));
        Assert.True(career.Company.Chest > chest);
        Assert.True(town.Purse < purse);
        Assert.Equal(cargo, career.Company.Cargo[Good.Sugar] > sugar);
        if (cargo) Assert.True(town.RaidUntil[Good.Sugar] > career.Day);
        Assert.True(career.State.Standing[Nation.Spain] < 0);
    }

    [Fact]
    public void Handing_over_the_town_changes_its_actual_ruler_and_rewards_you()
    {
        var career = AtTown();
        var chest = career.Company.Chest;
        WinTheLanding(career);
        var choice = Assert.Single(career.Scene!.Now!.Choices, c => c.Key == "ruler-France");
        Assert.Null(choice.Closed);
        Assert.Contains("No payment or goods", choice.Detail);
        Assert.Contains("standing improves", choice.Detail);
        career.Choose(choice.Key);
        Assert.Equal(Nation.France, career.RulerOf(Target));
        Assert.Equal(chest, career.Company.Chest);
        Assert.True(career.State.Standing[Nation.Spain] < 0);
        Assert.True(career.State.Standing[Nation.France] > 0);
        Assert.Contains(career.Log, line => line.Text.Contains("handed it to France", StringComparison.Ordinal));
        var restored = Career.Load(GameData.Rules, career.Save(), "After handing over the town");
        Assert.Equal(Nation.France, restored.RulerOf(Target));
        Assert.NotNull(career.LastTownVictory);
        Assert.Null(restored.Refusal(Target));
        Assert.True(restored.EnterPort().Done);
        Assert.Equal(Target, restored.State.InPort);
    }

    [Fact]
    public void A_ransom_pays_the_exact_quote_and_gives_word_even_when_the_harbour_stays_closed()
    {
        var career = AtTown(garrison: 0);
        var town = career.State.Ports[Target];
        career.State.Standing[Nation.Spain] = -100;
        WinTheLanding(career);
        var quote = Assert.Single(career.Scene!.Now!.Choices, c => c.Key == "ransom");
        var chest = career.Company.Chest;
        var word = career.State.Renown.Word;
        var cargo = career.Company.Cargo.ToArray();
        var disruption = town.RaidUntil.ToArray();

        career.Choose("ransom");

        var paid = career.Company.Chest - chest;
        Assert.True(paid > 0);
        Assert.EndsWith($"{paid:N0} pesos", quote.Label);
        Assert.Contains($"{paid:N0} pesos in ransom", career.LastTownVictory!.Outcome);
        var bonus = career.Rules.Data.Renown.TermsKept * (1.3 - word / 100);
        Assert.Equal(Math.Min(100, word + bonus), career.State.Renown.Word, 8);
        Assert.Contains($"Word +{career.State.Renown.Word - word:0.#}", quote.Detail);
        foreach (var (good, before) in cargo.Where(item => item.Key != Good.Provisions))
            Assert.Equal(before, career.Company.Cargo[good]);
        Assert.True(career.Company.Cargo[Good.Provisions] <= cargo.Single(item => item.Key == Good.Provisions).Value);
        Assert.Equal(disruption, town.RaidUntil);
        Assert.Equal(Nation.Spain, career.RulerOf(Target));
        Assert.Contains("wants you hanged", career.Refusal(Target));
        Assert.False(career.EnterPort().Done);
        Assert.Equal(Target, career.PlanCover(ShoreCover.Fisherman, ShoreWatch.Night, ShoreBribe.None)!.Harbour);
    }

    [Fact]
    public void A_town_with_no_garrison_does_not_spring_an_armed_relief_force()
    {
        var career = AtTown(garrison: 0, seed: 3);
        var men = career.Men;
        var decision = SendBoats(career, guardRetreat: true);
        Assert.Equal("A white cloth at the gate", decision.Heading);
        Assert.All(decision.Choices.Where(c => c.Chance.HasValue), c => Assert.Equal(1, c.Chance));
        career.Choose("accept");
        career.Choose("ransom");
        Assert.Equal(men, career.Men);
    }

    [Fact]
    public void A_small_party_can_win_against_a_weakened_garrison_but_cannot_install_a_ruler()
    {
        var career = AtTown(garrison: 30);
        career.State.Ports[Target].DefenceLoss = 0.5;
        career.State.Ports[Target].AssaultPlans = true;
        career.Company.Morale = 100;
        WinTheLanding(career);
        var choice = Assert.Single(career.Scene!.Now!.Choices, c => c.Key == "ruler-France");
        Assert.Contains("at least 45", choice.Closed);
        Assert.Throws<ArgumentException>(() => career.Choose(choice.Key));
    }

    [Theory]
    [InlineData(17, 12, 0, false)]
    [InlineData(18, 12, 0, true)]
    [InlineData(20, 12, 3, false)]
    [InlineData(21, 12, 3, true)]
    [InlineData(18, 13, 0, false)]
    [InlineData(19, 0, 0, true)]
    public void Changing_rulers_requires_one_and_a_half_times_the_full_garrison_in_survivors(int hands, int garrison, int casualties, bool admitted)
    {
        var result = new LandingResult(new(hands - 3, 1, 2), casualties, 0, Won: true);
        Assert.Equal(admitted, result.Decisive(garrison));
        Assert.False((result with { Won = false }).Decisive(garrison));
    }

    private static SceneStep SendBoats(Career career, bool guardRetreat)
    {
        Assert.True(career.BeginAssault(Target).Done);
        var wallChoices = career.Scene!.Now!.Choices.Where(c => c.Key.StartsWith("walls-", StringComparison.Ordinal));
        career.Choose((guardRetreat ? wallChoices.First() : wallChoices.Last()).Key);
        var treasuryChoices = career.Scene!.Now!.Choices.Where(c => c.Key.StartsWith("treasury-", StringComparison.Ordinal));
        career.Choose((guardRetreat ? treasuryChoices.First() : treasuryChoices.Last()).Key);
        career.Choose("land");
        return career.Scene!.Now!;
    }

    private static void WinTheLanding(Career career)
    {
        var decision = SendBoats(career, guardRetreat: false);
        var response = decision.Choices.Where(c => c.Chance.HasValue).MaxBy(c => c.Chance)!;
        career.Choose(response.Key);
        Assert.True(career.Scene!.Now!.Heading == "Set terms", $"Expected terms after {response.Label} with {response.Chance:P2} odds. Got {career.Scene!.Now!.Heading}.");
    }
}
