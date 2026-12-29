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
    public void Correct_preparation_turns_a_round_that_the_other_order_would_lose()
    {
        var example = GameData.Boardings.Situations[0];
        var deckhands = new BoardingSide { Crew = 40, Morale = 1, Officers = 1, Condition = 1, Guns = 0 };
        var setup = example with { Yours = deckhands, Theirs = deckhands with { Crew = 32 } };
        var tuning = GameData.Boardings.Tuning with { RoundsToWin = 5 };
        var guardedTurned = false;
        var quickTurned = false;
        for (ulong seed = 1; seed <= 250 && !(guardedTurned && quickTurned); seed++)
        {
            var quick = new Boarding(setup with { Preparation = BoardingPreparation.Quick }, tuning, seed);
            var guarded = new Boarding(setup with { Preparation = BoardingPreparation.Guarded }, tuning, seed);
            foreach (var scene in new[] { quick, guarded })
            {
                scene.Choose("bow");
                scene.Choose("most");
                scene.Choose("exchange");
            }
            Assert.Equal(quick.Now!.Story, guarded.Now!.Story);
            var rush = quick.Now.Story.Contains("drives toward the rail");
            var response = rush ? "brace" : "rush-gap";
            quick.Choose(response);
            guarded.Choose(response);
            if (rush) guardedTurned |= guarded.RoundsWon > quick.RoundsWon;
            else quickTurned |= quick.RoundsWon > guarded.RoundsWon;
        }
        Assert.True(guardedTurned);
        Assert.True(quickTurned);
    }

    [Fact]
    public void The_same_boarders_can_be_repelled_cut_free_or_left_the_ship()
    {
        var setup = GameData.Boardings.Situations[0];
        var tuning = GameData.Boardings.Tuning with { RoundsToWin = 1 };
        var outcomes = new HashSet<RepelEnd>();
        for (ulong seed = 1; seed <= 32; seed++)
        {
            foreach (var order in new[] { "hold", "cut", "yield" })
            {
                var defence = new Repel(setup.Name, setup.Yours, setup.Theirs, tuning, seed);
                Assert.Equal(new[] { "hold", "counter", "cut", "yield" }, defence.Now!.Choices.Select(x => x.Key));
                defence.Choose(order);
                if (defence.Result is { } result) outcomes.Add(result.End);
                if (order == "yield") Assert.Equal(0, defence.Result!.YourLosses);
            }
        }
        Assert.Contains(RepelEnd.ThrownBack, outcomes);
        Assert.Contains(RepelEnd.CutFree, outcomes);
        Assert.Contains(RepelEnd.GaveUp, outcomes);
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
    public void The_harbour_survey_discloses_a_truce_and_cannot_bypass_it()
    {
        var c = OffBaracoa();
        c.State.Standing[Nation.Spain] = -100;
        Assert.False(c.EnterPort().Done);
        c.State.Missions.Add(new Mission
        {
            Id = 9000, Kind = Errand.Envoy, Giver = Giver.Governor, For = Nation.England,
            From = "portRoyal", To = "baracoa", Title = "Carry a letter", Story = "",
            Pay = 1, Standing = 1, Days = 20, Until = c.Day + 20, State = Progress.Taken,
        });
        var survey = c.AssaultAt("baracoa")!;
        Assert.Contains("under a truce", survey.EntryBlocked);
        Assert.Equal(survey.EntryBlocked, c.BeginAssault("baracoa").Text);
        Assert.Null(c.Scene);
        Assert.Null(c.Bombarding);
    }

    [Fact]
    public void A_landward_attack_can_reach_a_weak_gate_without_firing_on_the_battery()
    {
        var c = OffBaracoa();
        var target = c.State.Ports["baracoa"];
        target.Garrison = 4;
        target.Fort = 35;
        var seaward = OffBaracoa();
        seaward.State.Ports["baracoa"].Fort = 35;
        Assert.True(seaward.BeginAssault("baracoa").Done);
        Assert.Equal("baracoa", seaward.Bombarding);
        var walk = Enumerable.Range(-4, 9).Select(i => c.SendScouts(i * 13))
            .FirstOrDefault(w => w is not null && c.ShoreTownTarget(w) == "baracoa");
        Assert.NotNull(walk);
        var day = c.Day;
        Assert.True(c.MarchOnTown(walk, "baracoa").Done);
        Assert.Equal(walk.TimeAshore + .25, c.Day - day, 8);
        Assert.Equal("The keeper at the gate", c.Scene!.Now!.Heading);
        Assert.Equal(35, target.Fort);
        Assert.Null(c.Bombarding);
        c.Choose("leave");
        Assert.True(c.CanSave);
    }

    [Fact]
    public void Baracoa_scouts_can_reach_Marianna_without_naming_a_destination_before_landing()
    {
        var c = OffBaracoa();
        var mark = c.Rules.Chart.Map.Landmarks.Single(m => m.Name == "Marianna").Spot();
        var walk = c.SendScouts(0);
        Assert.NotNull(walk);
        Assert.True((walk.Beach - mark).Length > 200);
        var queue = new Queue<(ShoreWalk Walk, int Depth)>();
        var visited = new HashSet<(int X, int Z)>();
        queue.Enqueue((walk, 0));
        while (queue.TryDequeue(out var entry))
        {
            var party = entry.Walk;
            if ((party.Party - mark).Length < 40)
            {
                Assert.True(c.ReturnScouts(party).Done);
                Assert.Equal(party.Ship, c.Player.Position);
                return;
            }
            if (entry.Depth >= 17) continue;
            for (var heading = 0; heading < 360; heading += 45)
            {
                var step = c.ShoreStep(party, heading);
                if (c.CannotWalkAshore(party, step) is not null ||
                    !visited.Add(((int)Math.Round(step.X), (int)Math.Round(step.Z)))) continue;
                var branch = new ShoreWalk(party.Ship, party.Beach);
                foreach (var point in party.Trail.Skip(1)) branch.Walk(point);
                Assert.True(c.WalkAshore(branch, step).Done);
                queue.Enqueue((branch, entry.Depth + 1));
            }
        }
        Assert.Fail("The valid Baracoa beach has no scout route to Marianna.");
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
    public void Drill_preview_accounts_for_screen_cover_facing_and_scouting()
    {
        var drill = new TownDrill(90, 75, 1, true);
        var muskets = drill.Units.Single(u => u.Role == DrillRole.Muskets);
        var guides = drill.Units.Single(u => u.Role == DrillRole.Guides);
        var veterans = drill.Units.Single(u => u.Role == DrillRole.Veterans);
        var watch = drill.Units.Single(u => u.Role == DrillRole.Watch);
        var horse = drill.Units.Single(u => u.Role == DrillRole.Horse);
        var militia = drill.Units.Single(u => u.Role == DrillRole.Militia);
        (muskets.At, veterans.At, guides.At) = (new(2, 1), new(4, 1), new(5, 0));
        Assert.True(drill.CanAttack(muskets, watch));
        Assert.True(drill.CanAttack(guides, watch));
        var front = drill.AttackPreview(veterans, watch);
        Assert.Contains("Front", front.Detail);
        veterans.At = new(5, 0);
        var flank = drill.AttackPreview(veterans, watch);
        Assert.Contains("Flank", flank.Detail);
        Assert.True(flank.Shock > front.Shock);
        Assert.True(front.Loss > drill.AttackPreview(muskets, watch).Loss);

        (horse.At, veterans.At) = (new(3, 3), new(3, 4));
        var open = drill.AttackPreview(horse, veterans);
        veterans.At = new(4, 3);
        var covered = drill.AttackPreview(horse, veterans);
        Assert.Contains("Mounted charge", open.Detail);
        Assert.Contains("Grove cover", covered.Detail);
        Assert.True(open.Loss > covered.Loss);
        horse.At = new(4, 0);
        veterans.At = new(1, 3);
        Assert.Null(drill.MoveBlocked(veterans, new(2, 3)));
        Assert.Equal("Beyond one move.", drill.MoveBlocked(veterans, new(3, 3)));
        Assert.Contains("impassable", drill.MoveBlocked(veterans, new(2, 2)));
        Assert.False(drill.Visible(militia));
        drill.Scout(veterans);
        Assert.True(drill.Visible(militia));
        Assert.Contains("identify militia", drill.Message);
        Assert.Equal(1, drill.Orders);
        veterans.Morale = 0;
        drill.Withdraw();
        Assert.Equal("You withdraw to the boats.", drill.Result);
        Assert.Equal(veterans.Hands, drill.Rejoined);
        Assert.True(drill.Casualties < drill.Rejoined);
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
        c.Pass(87 - .01);
        Assert.Equal(1, c.AssaultAt("baracoa")!.DaysUntilSafeToRaid);
        Assert.Contains("Wait 1 days", c.BeginAssault("baracoa").Text);
        c.Pass(town.AssaultUntil - c.Day);
        Assert.Equal(0, c.AssaultAt("baracoa")!.DaysUntilSafeToRaid);
        Assert.Null(c.AssaultAt("baracoa")!.EntryBlocked);
        c.DismissTownVictory();
        Assert.Null(c.LastTownVictory);
    }

    [Fact]
    public void Autonomous_raid_does_not_set_the_player_cooldown()
    {
        var c = NationTests.Start(7);
        c.Company.Chest = 2000;
        Assert.True(c.LeavePort().Done);
        var haven = c.Settlements.First(s => s.Kind == SettlementKind.Haven);
        c.Player.MoveTo(c.Rules.Chart.Aim(haven.Mark), 0, 0);
        Assert.True(c.VisitSettlement(haven).Done);
        var target = c.HavenRaidTargets(c.Rules.Chart.Marks[haven.Mark].Spot()).First();
        var port = c.State.Ports[target];
        port.Fort = 10;
        port.Garrison = 30;
        var wealth = port.Wealth;
        Assert.Equal(0, c.AssaultAt(target)!.DaysUntilSafeToRaid);
        Assert.True(c.CommissionHavenRaid(target).Done);
        var raider = c.State.Vessels.Single(v => v.Dispatch?.Purpose == Consignment.PirateRaid && v.To == target);
        Assert.True(c.LeaveSettlement().Done);
        if (raider.Lying) c.Pass(raider.SailsOn - c.Day + .4);
        Assert.False(raider.Lying);
        Assert.NotEmpty(raider.Way);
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
