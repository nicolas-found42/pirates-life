using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class SettlementTests
{
    private static Career NewAtSea(ulong seed = 7)
    {
        var c = new Career(GameData.Rules, seed);
        Assert.True(c.LeavePort().Done);
        return c;
    }

    private static void SailToSettlement(Career c, Settlement s)
    {
        c.Player.MoveTo(c.Rules.Chart.Aim(s.Mark), 0, 0);
        Assert.Equal(s, c.NearbySettlement);
        Assert.True(c.VisitSettlement(s).Done);
    }

    [Fact]
    public void Minor_settlement_locations_vary_by_career_seed_and_persist_across_save_and_load()
    {
        var a = new Career(GameData.Rules, 7);
        var b = new Career(GameData.Rules, 99);

        Assert.Equal(34, a.Settlements.Count);
        Assert.Equal(34, b.Settlements.Count);
        Assert.Equal(16, a.Settlements.Count(s => s.Kind == SettlementKind.European));
        Assert.Equal(6, a.Settlements.Count(s => s.Kind == SettlementKind.Mission));
        Assert.Equal(6, a.Settlements.Count(s => s.Kind == SettlementKind.Village));
        Assert.Equal(6, a.Settlements.Count(s => s.Kind == SettlementKind.Haven));

        var marksA = a.Settlements.Select(s => s.Mark).Order().ToArray();
        var marksB = b.Settlements.Select(s => s.Mark).Order().ToArray();
        Assert.NotEqual(marksA, marksB);

        // Hideout coves stay unobstructed.
        var coveMarks = Career.Coves.Select(c => c.Mark).ToHashSet();
        Assert.DoesNotContain(a.Settlements, s => coveMarks.Contains(s.Mark));

        var restored = Career.Load(GameData.Rules, a.Save(), "settlements-seed-7");
        Assert.Equal(marksA, restored.Settlements.Select(s => s.Mark).Order().ToArray());
    }

    [Fact]
    public void Visiting_a_jesuit_mission_lets_the_abbot_trade_heal_and_intercede_with_an_angry_crown()
    {
        var c = NewAtSea(7);
        var mission = c.Settlements.First(s => s.Kind == SettlementKind.Mission);
        c.State.Standing[Nation.Spain] = c.Rules.Data.Standing.Hostile - 5; // closed to captain
        var spainPort = c.NearestCrownHarbourTo(mission.Mark, Nation.Spain);
        c.State.Ports[spainPort].Heat = 22;
        c.State.Wound = 16;

        SailToSettlement(c, mission);
        Assert.True(mission.Discovered);
        Assert.False(c.AtSea);

        // Relic improves mission trade bids and discounts Abbot intercession.
        var baseBid = c.QuoteSettlement(mission, mission.Staple).Sell;
        var baseIntercedeCost = c.AbbotIntercedeCost;
        c.State.Equipment[Gear.Relic] = 2; // Silver reliquary
        Assert.NotNull(c.WelcomeAtSettlement(mission));
        Assert.True(c.QuoteSettlement(mission, mission.Staple).Sell > baseBid);
        Assert.Equal(0, c.AbbotIntercedeCost);
        Assert.True(baseIntercedeCost > 0);

        // Abbot heals wounds and lifts crew morale.
        Assert.True(c.TendAtSettlement().Done);
        Assert.Equal(8, c.State.Wound);

        // Abbot intercedes with Spain, lifting hostility and clearing local harbour heat.
        var reply = c.AbbotIntercede(Nation.Spain);
        Assert.True(reply.Done, reply.Text);
        Assert.True(c.State.Standing[Nation.Spain] > c.Rules.Data.Standing.Hostile);
        Assert.Equal(0, c.State.Ports[spainPort].Heat);
        Assert.NotNull(c.CannotAbbotIntercede(Nation.Spain)); // cooldown enforced

        // Abbot personally trades provisions.
        var beforeFood = c.Company.Cargo[Good.Provisions];
        Assert.True(c.BuyAtSettlement(Good.Provisions, 2).Done);
        Assert.Equal(beforeFood + 2, c.Company.Cargo[Good.Provisions]);

        Assert.True(c.LeaveSettlement().Done);
        Assert.True(c.AtSea);
    }

    [Fact]
    public void Small_european_settlements_offer_distinct_mayor_jobs_that_grow_prosperity_and_standing()
    {
        var c = NewAtSea(7);
        var settlement = c.Settlements.First(s => s.Kind == SettlementKind.European);
        var nation = settlement.Nation;
        var startStanding = c.State.Standing[nation];
        var startMissions = c.State.Deeds.Missions;
        var startProsperity = settlement.Prosperity;

        SailToSettlement(c, settlement);
        Assert.NotNull(settlement.Job);
        var job = settlement.Job!;
        if (job.Kind == SettlementJobKind.MayorDispatch)
        {
            Assert.True(c.ActOnMayorJob().Done);
            Assert.True(job.Accepted);
            Assert.False(job.Completed);
            Assert.True(c.LeaveSettlement().Done);

            // Sailing into the target crown harbour delivers the mayor's dispatches automatically.
            var harbour = c.Rules.Chart.Map.Harbours[job.TargetPort];
            c.Player.MoveTo(harbour.Anchorage(), harbour.Seaward, 0);
            c.State.Standing[c.RulerOf(job.TargetPort)] = 10;
            Assert.True(c.EnterPort().Done);
            Assert.True(job.Completed);
        }
        else
        {
            c.Company.Cargo[job.Cargo!.Value] += job.Tons;
            var chestBefore = c.Company.Chest;
            Assert.True(c.ActOnMayorJob().Done);
            Assert.True(job.Completed);
            Assert.Equal(chestBefore + job.Pay, c.Company.Chest);
        }

        Assert.Equal(startMissions + 1, c.State.Deeds.Missions);
        Assert.True(c.State.Standing[nation] > startStanding);
        Assert.True(settlement.Prosperity > startProsperity || startProsperity == SettlementProsperity.Prosperous);
    }

    [Fact]
    public void Indigenous_villages_and_minor_pirate_havens_support_visits_gear_welcome_recruiting_and_division()
    {
        var c = NewAtSea(7);
        var village = c.Settlements.First(s => s.Kind == SettlementKind.Village);
        SailToSettlement(c, village);
        var baseBid = c.QuoteSettlement(village, village.Staple).Sell;
        c.State.Equipment[Gear.Artifact] = 1;
        Assert.NotNull(c.WelcomeAtSettlement(village));
        Assert.True(c.QuoteSettlement(village, village.Staple).Sell > baseBid);
        Assert.True(c.AskSettlementNews().Done);
        Assert.True(c.LeaveSettlement().Done);

        var haven = c.Settlements.First(s => s.Kind == SettlementKind.Haven);
        c.Company.Chest = 2500;
        SailToSettlement(c, haven);
        var beforeCrew = c.Player.Crew;
        Assert.True(c.RecruitAtSettlement(3).Done);
        Assert.Equal(beforeCrew + 3, c.Player.Crew);
        Assert.True(c.Divide().Done);
        Assert.True(c.LeaveSettlement().Done);
    }

    [Fact]
    public void Merchant_refusal_is_distinct_from_harbour_closure_and_disguise_or_lenient_settlement_opens_trade()
    {
        var c = new Career(GameData.Rules, 7);
        Assert.True(c.LeavePort().Done);
        var portKey = c.Rules.Data.Towns.Keys.First(k => !c.Town(k).Haven && !c.Town(k).Independent && c.Town(k).Nation == Nation.Spain);
        var harbour = c.Rules.Chart.Map.Harbours[portKey];

        // Strained standing (-20): above Hostile (-40) so harbour stays OPEN, but merchant refuses!
        c.State.Standing[Nation.Spain] = -20;
        Assert.Null(c.Refusal(portKey));
        Assert.NotNull(c.MerchantRefusal(portKey));

        c.Player.MoveTo(harbour.Anchorage(), harbour.Seaward, 0);
        Assert.True(c.EnterPort().Done); // Harbour admits ship!
        Assert.False(c.Buy(Good.Sugar, 1).Done); // Merchant refuses!
        Assert.NotNull(c.QuoteCannon().CannotSell); // Cannon counter also refuses!

        // Wearing a disguise opens the counter immediately.
        c.State.Equipment[Gear.Disguise] = 1;
        Assert.Null(c.MerchantRefusal(portKey));
        Assert.Null(c.QuoteCannon().CannotSell);
        Assert.True(c.LeavePort().Done);

        // Small European settlements enforce merchant refusal unevenly (strict vs lenient).
        c.State.Equipment.Remove(Gear.Disguise);
        var strict = c.Settlements.FirstOrDefault(s => s.Kind == SettlementKind.European && s.StrictTrade);
        var lenient = c.Settlements.FirstOrDefault(s => s.Kind == SettlementKind.European && !s.StrictTrade);
        if (strict is not null)
        {
            c.State.Standing[strict.Nation] = -20;
            Assert.NotNull(c.SettlementTradeRefusal(strict));
        }
        if (lenient is not null)
        {
            c.State.Standing[lenient.Nation] = -20;
            Assert.Null(c.SettlementTradeRefusal(lenient));
        }
    }

    [Fact]
    public void Imprisonment_saves_a_crew_stash_that_survives_save_reload_and_restores_gold_fittings_cargo_and_prize()
    {
        var c = new Career(GameData.Rules, 7);
        c.Company.Fortune = 2000;
        var candidate = c.Candidates.First();
        Assert.True(c.RecruitOfficer(candidate).Done);
        c.State.Officers.Single().Loyalty = 85;
        Assert.True(c.LeavePort().Done);
        c.Company.Chest = 2000;
        c.Company.Cargo[Good.Luxuries] = 10;
        c.State.Fittings.Add(Fitting.ChainShot);
        c.State.Fittings.Add(Fitting.CopperPlating);

        // Force capture by a Spanish warship -> Captivity scene.
        var enemy = c.State.Vessels.First(v => v.Nation == Nation.Spain && v.Trade == Trade.Warship);
        TrafficTests.Lay(c, enemy, new Vec2(300, -300), new Vec2(80, 0));
        c.Defeated(c.World.Find(enemy.Ship), sunk: false);
        Assert.NotNull(c.Scene);

        // Wait out prison term to be released at an open port.
        c.Choose("wait");
        Assert.Null(c.Scene);
        Assert.NotNull(c.State.InPort);
        Assert.NotNull(c.State.CrewStash);
        Assert.True(c.HasCrewStashHere);
        Assert.Equal(0, c.Company.Chest); // Stash waits to be claimed in port

        // Verify stash persists across save & reload!
        var restored = Career.Load(GameData.Rules, c.Save(), "post-prison-stash");
        Assert.True(restored.HasCrewStashHere);
        Assert.True(restored.State.CrewStash!.Gold > 0);
        Assert.NotEmpty(restored.State.CrewStash.Fittings);
        Assert.NotNull(restored.State.CrewStash.Prize);

        var reply = restored.RecoverCrewStash();
        Assert.True(reply.Done, reply.Text);
        Assert.False(restored.HasCrewStashHere);
        Assert.True(restored.Company.Chest > 0);
        Assert.Contains(Fitting.ChainShot, restored.State.Fittings);
        Assert.Contains(Fitting.CopperPlating, restored.State.Fittings);
        Assert.NotEmpty(restored.State.Prizes);
        Assert.True(restored.Company.Cargo[Good.Luxuries] >= 1);
    }

    [Fact]
    public void Marooning_does_not_create_a_prison_crew_stash()
    {
        var c = NewAtSea(7);
        c.Company.Chest = 2000;
        c.State.Fittings.Add(Fitting.ChainShot);
        var enemy = c.State.Vessels.First(v => v.Nation == Nation.Spain && v.Trade == Trade.Warship);
        TrafficTests.Lay(c, enemy, new Vec2(300, -300), new Vec2(80, 0));
        c.Defeated(c.World.Find(enemy.Ship), sunk: true);
        c.Choose("wait");
        Assert.Null(c.State.CrewStash);
        Assert.False(c.HasCrewStashHere);
    }
}
