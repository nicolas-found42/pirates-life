using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class ActionAuditTests
{
    [Fact]
    public void Boarding_preparation_survives_a_save_and_allows_one_tactical_exchange()
    {
        var c = NationTests.Start();
        Assert.True(c.PrepareBoarding(BoardingPreparation.Guarded).Done);
        Assert.Equal(BoardingPreparation.Guarded, Career.Load(GameData.Rules, c.Save(), "Boarding orders").DeckPreparation);
        var setup = GameData.Boardings.Situations[0] with { Preparation = c.DeckPreparation };
        var b = new Boarding(setup, GameData.Boardings.Tuning with { RoundsToWin = 5 }, 6);
        b.Choose("bow");
        b.Choose("most");
        Assert.NotNull(b.Now);
        Assert.Contains(b.Now.Choices, x => x.Key == "withdraw");
        Assert.Contains(b.Now.Choices, x => x.Key == "terms");
        Assert.True(b.Reserve > 0);
        b.Choose("exchange");
        var earlyRush = b.Now!.Story.Contains("drives toward the rail");
        b.Choose(earlyRush ? "brace" : "rush-gap");
        Assert.NotNull(b.Now);
        Assert.DoesNotContain(b.Now.Choices, x => x.Key == "exchange");
        b.Choose("withdraw");
        Assert.NotNull(b.Result);
        Assert.Throws<ArgumentException>(() => b.Choose("withdraw"));
    }

    [Fact]
    public void Both_rehearsal_results_preserve_courtship_choices()
    {
        var c = NationTests.Start();
        var contact = c.Rules.Data.Partners.First();
        Assert.True(NationTests.Call(c, contact.Port).Done);
        c.State.Partners.Add(new Partner { Id = contact.Id, Relationship = Relationship.Confidant, Memory = contact.Preference });
        Assert.True(c.CanRehearseWith(contact));
        var original = c.PartnerChoices(contact).Select(x => x.Key).ToArray();
        Assert.True(c.FinishSocialRehearsal(contact, false).Done);
        Assert.Equal(original, c.PartnerChoices(contact).Select(x => x.Key));
        Assert.True(c.FinishSocialRehearsal(contact, true).Done);
        Assert.Equal(contact.Name, c.Knows(contact.Correspondent)?.Source);
        Assert.Equal(Relationship.Confidant, c.PartnerStatus(contact));
        Assert.Equal(contact.Preference, c.PartnerRecord(contact)?.Memory);
    }

    [Fact]
    public void Back_lane_exchanges_six_hours_for_less_exposure_and_arrest_keeps_ransom()
    {
        var c = NationTests.Start();
        c.State.Standing[Nation.Spain] = -100;
        Assert.False(NationTests.Call(c, "baracoa").Done);
        var quay = c.PlanCover(ShoreCover.Envoy, ShoreWatch.Night, ShoreBribe.None)!;
        var back = c.PlanCover(ShoreCover.Envoy, ShoreWatch.Night, ShoreBribe.None, ShorePassage.BackLane)!;
        Assert.Equal(.11, quay.Exposure - back.Exposure, 8);
        Assert.Equal(.25, back.Delay - quay.Delay, 8);

        foreach (var seed in Enumerable.Range(1, 32))
        {
            c = NationTests.Start((ulong)seed);
            c.State.Standing[Nation.Spain] = -100;
            NationTests.Call(c, "baracoa");
            if (c.EnterUnderCover(ShoreCover.Envoy, ShoreWatch.Night, ShoreBribe.None).Done) continue;
            Assert.NotNull(c.ArrestAshore);
            Assert.True(c.EscapeChance(EscapePassage.WaitForRelief) > c.EscapeChance(EscapePassage.Quay));
            var day = c.Day;
            var answer = c.ResolveArrest(ArrestChoice.Run, EscapePassage.WaitForRelief);
            Assert.Equal(.25, c.Day - day, 8);
            if (!answer.Done)
            {
                Assert.False(c.ResolveArrest(ArrestChoice.Run).Done);
                Assert.True(c.ResolveArrest(ArrestChoice.Ransom).Done);
            }
            Assert.False(c.UnderCover);
            return;
        }

        Assert.Fail("No deterministic arrest fixture found.");
    }

    [Fact]
    public void A_local_walk_respects_the_water_and_returns_to_the_original_ship_position()
    {
        var c = OffBaracoa();
        var walk = Enumerable.Range(-2, 5).Select(i => c.SendScouts(i * 22)).FirstOrDefault(w => w is not null);
        Assert.NotNull(walk);
        Assert.True(c.Rules.Chart.FromShore(walk.Beach) < 0);
        var allowed = Enumerable.Range(0, 8).Select(i => c.ShoreStep(walk, i * 45))
            .FirstOrDefault(at => c.CannotWalkAshore(walk, at) is null);
        Assert.True(c.WalkAshore(walk, allowed).Done);
        Assert.False(c.WalkAshore(walk, c.Player.Position).Done);
        Assert.True(c.ReturnScouts(walk).Done);
        Assert.Equal(walk.Ship, c.Player.Position);
        Assert.False(c.ReturnScouts(walk).Done);
    }

    [Fact]
    public void A_landward_attack_can_reach_a_weak_gate_without_firing_on_the_battery()
    {
        var c = OffBaracoa();
        var target = c.State.Ports["baracoa"];
        target.Garrison = 4;
        target.Fort = 35;
        var walk = Enumerable.Range(-4, 9).Select(i => c.SendScouts(i * 13))
            .FirstOrDefault(w => w is not null && c.ShoreTownTarget(w) == "baracoa");
        Assert.NotNull(walk);
        Assert.True(c.MarchOnTown(walk, "baracoa").Done);
        Assert.Equal("The keeper at the gate", c.Scene!.Now!.Heading);
        Assert.Equal(35, target.Fort);
        Assert.Null(c.Bombarding);
        c.Choose("leave");
        Assert.True(c.CanSave);
    }

    [Fact]
    public void Drill_exposes_cover_scouting_and_a_gate_victory_without_allied_hands()
    {
        var withAllies = new TownDrill(90, 20, 1, true);
        Assert.Contains(withAllies.Units, u => u.Role == DrillRole.Guides);
        var drill = new TownDrill(90, 20, 1, false);
        var veterans = drill.Units.Single(u => u.Role == DrillRole.Veterans);
        var militia = drill.Units.Single(u => u.Role == DrillRole.Militia);
        Assert.False(drill.Visible(militia));
        Assert.Contains("Wall", drill.MoveBlocked(veterans, new(2, 2)));
        drill.OrderMove(veterans, new(2, 1));
        drill.OrderMove(veterans, new(4, 1));
        var watch = drill.Units.Single(u => u.Role == DrillRole.Watch);
        Assert.True(drill.CanAttack(veterans, watch));
        Assert.Contains("Front", drill.AttackPreview(veterans, watch).Detail);
        drill.OrderAttack(veterans, watch);
        drill.OrderMove(veterans, TownDrill.Gate);
        Assert.Contains("secure the gate", drill.Result);
        Assert.True(militia.Steady);
        Assert.Equal(4, drill.Orders);
    }

    [Fact]
    public void Breaking_the_remaining_defender_can_end_the_drill_before_the_gate_is_taken()
    {
        var drill = new TownDrill(90, 6, 1, false);
        // Start from a late position with one defending formation protecting the road.
        foreach (var u in drill.Units.Where(u => u.Role is DrillRole.Militia or DrillRole.Horse)) u.Morale = 0;
        var veterans = drill.Units.Single(u => u.Role == DrillRole.Veterans);
        var watch = drill.Units.Single(u => u.Role == DrillRole.Watch);
        drill.OrderMove(veterans, new(2, 1));
        drill.OrderMove(veterans, new(4, 1));
        Assert.True(drill.CanAttack(veterans, watch));
        drill.OrderAttack(veterans, watch);
        Assert.Equal("The defending force has broken.", drill.Result);
        Assert.DoesNotContain(drill.Units, u => u.At == TownDrill.Gate);
    }

    [Fact]
    public void Matched_baracoa_landing_and_tabletop_trial_have_different_costs()
    {
        var career = OffBaracoa();
        var town = career.State.Ports["baracoa"];
        town.Garrison = 6;
        town.Fort = 0;
        var before = career.Day;
        var crew = career.Player.Crew;
        var brief = career.AssaultAt("baracoa")!;
        var drill = new TownDrill(brief.LandableCrew, brief.Garrison, brief.Readiness, false);
        var veterans = drill.Units.Single(u => u.Role == DrillRole.Veterans);
        drill.OrderMove(veterans, new(2, 1));
        drill.OrderMove(veterans, new(4, 1));
        drill.OrderAttack(veterans, drill.Units.Single(u => u.Role == DrillRole.Watch));
        drill.OrderMove(veterans, TownDrill.Gate);
        Assert.Contains("secure the gate", drill.Result);
        Assert.Equal(4, drill.Orders);
        Assert.Equal(3, drill.Casualties);
        Assert.Equal(before, career.Day);
        Assert.Equal(crew, career.Player.Crew);

        Assert.True(career.BeginAssault("baracoa").Done);
        career.Choose(career.Scene!.Now!.Choices.Where(c => c.Key.StartsWith("walls-")).Last().Key);
        career.Choose(career.Scene!.Now!.Choices.First().Key);
        career.Choose("land");
        career.Choose(career.Scene!.Now!.Choices.Where(c => c.Chance.HasValue).MaxBy(c => c.Chance)!.Key);
        Assert.Equal("Set terms", career.Scene!.Now!.Heading);
        career.Choose("ransom");
        Assert.Equal(3, career.Day - before, 8);
        Assert.Equal(1, career.LastTownVictory!.Casualties);
    }

    [Fact]
    public void Victory_receipt_keeps_the_ransom_terms_and_player_cooldown()
    {
        var c = OffBaracoa();
        var town = c.State.Ports["baracoa"];
        town.Garrison = town.Fort = 0;
        Assert.True(c.BeginAssault("baracoa").Done);
        var first = c.Day;
        c.Choose(c.Scene!.Now!.Choices.First().Key);
        c.Choose(c.Scene!.Now!.Choices.First().Key);
        c.Choose("land");
        c.Choose("accept");
        var ransom = c.Scene!.Now!.Choices.Single(x => x.Key == "ransom");
        Assert.Contains("Word", ransom.Detail);
        var before = c.Company.Chest;
        var cargo = c.Company.Cargo[Good.Sugar];
        c.Choose("ransom");
        Assert.NotNull(c.LastTownVictory);
        Assert.Contains("left its stores alone", c.LastTownVictory.Outcome);
        Assert.Equal(cargo, c.Company.Cargo[Good.Sugar]);
        Assert.True(c.Company.Chest > before);
        Assert.Equal(90, town.AssaultUntil - first, 8);
        Assert.Contains("on its guard", c.BeginAssault("baracoa").Text);
        c.DismissTownVictory();
        Assert.Null(c.LastTownVictory);
    }

    [Fact]
    public void Autonomous_raid_does_not_set_the_player_cooldown()
    {
        var c = NationTests.Start();
        c.Company.Chest = 2000;
        Assert.True(c.LeavePort().Done);
        var haven = c.Settlements.First(s => s.Kind == SettlementKind.Haven);
        c.Player.MoveTo(c.Rules.Chart.Aim(haven.Mark), 0, 0);
        Assert.True(c.VisitSettlement(haven).Done);
        var target = c.HavenRaidTargets(c.Rules.Chart.Marks[haven.Mark].Spot()).First();
        var port = c.State.Ports[target];
        port.Fort = 0;
        port.Garrison = 5;
        port.Wealth = 10000;
        var wealth = port.Wealth;
        Assert.Equal(0, c.AssaultAt(target)!.DaysUntilSafeToRaid);
        Assert.True(c.CommissionHavenRaid(target).Done);
        var raider = c.State.Vessels.Single(v => v.Dispatch?.Purpose == Consignment.PirateRaid && v.To == target);
        Assert.True(c.LeaveSettlement().Done);
        var distance = Enumerable.Range(1, raider.Way.Length - 1).Sum(i => (raider.Way[i] - raider.Way[i - 1]).Length);
        raider.SailsOn = c.Day - 1;
        raider.Along = distance + 100;
        c.Pass(.2);
        Assert.True(port.Wealth < wealth, $"Raid had no effect at {target}. {port.Tidings}");
        Assert.Equal(0, c.AssaultAt(target)!.DaysUntilSafeToRaid);
    }

    [Fact]
    public void Withdrawal_returns_survivors_and_no_prison_scene()
    {
        var c = OffBaracoa();
        var town = c.State.Ports["baracoa"];
        town.Garrison = 500;
        town.Fort = 0;
        var crew = c.Player.Crew;
        var ship = c.Player.Id;
        Assert.True(c.BeginAssault("baracoa").Done);
        c.Choose(c.Scene!.Now!.Choices.First().Key);
        c.Choose(c.Scene!.Now!.Choices.First().Key);
        c.Choose("land");
        c.Choose("withdraw");
        c.Choose("return");
        Assert.True(c.Player.Crew > 0 && c.Player.Crew < crew);
        Assert.Equal(ship, c.Player.Id);
        Assert.Null(c.ArrestAshore);
        Assert.Null(c.Scene);
        Assert.Null(c.LastTownVictory);
        Assert.Contains("on its guard", c.BeginAssault("baracoa").Text);
    }

    private static Career OffBaracoa()
    {
        var c = NationTests.Start();
        Assert.True(c.LeavePort().Done);
        var port = c.Rules.Chart.Map.Harbours["baracoa"];
        c.Player.MoveTo(port.Anchorage(), port.Seaward, 0);
        return c;
    }
}
