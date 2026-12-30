using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class AutonomousWorldTests
{
    private static Career NewAtSea(ulong seed = 7)
    {
        var c = new Career(GameData.Rules, seed);
        c.State.Peace = double.MaxValue;
        Assert.True(c.LeavePort().Done);
        return c;
    }

    private static void SailToSettlement(Career c, Settlement s)
    {
        c.Player.MoveTo(c.Rules.Chart.Aim(s.Mark), 0, 0);
        Assert.True(c.VisitSettlement(s).Done);
    }

    private static void AwaitDeparture(Career c, Vessel ship)
    {
        if (ship.Lying) c.Pass(ship.SailsOn - c.Day + .4);
        Assert.False(ship.Lying);
    }

    private static void ForceArrival(Career c, Vessel ship)
    {
        AwaitDeparture(c, ship);
        Assert.NotEmpty(ship.Way);
        var total = 0.0;
        for (var i = 1; i < ship.Way.Length; i++) total += (ship.Way[i] - ship.Way[i - 1]).Length;
        ship.SailsOn = c.Day - 1;
        ship.Along = total + 100;
        c.Pass(0.2);
    }

    [Fact]
    public void WORLD_01_Mayor_and_abbot_offer_named_civic_escorts_with_delivery_and_loss_consequences()
    {
        var c = NewAtSea(7);
        var settlement = c.Settlements.First(s => s.Kind == SettlementKind.European);
        c.State.Standing[settlement.Nation] = 10;
        SailToSettlement(c, settlement);

        var offer = c.GetCivicEscortOffer(settlement);
        Assert.NotNull(offer);
        Assert.True(offer!.Kind is Consignment.Settlers or Consignment.Governor);

        var reply = c.AcceptCivicEscort(settlement);
        Assert.True(reply.Done, reply.Text);
        var mission = c.Orders.Last(m => m.Kind == Errand.Escort);
        var ship = c.ShipOf(mission)!;
        Assert.NotNull(ship);
        Assert.Equal(offer.Kind, ship.Dispatch?.Purpose);

        var targetPort = c.State.Ports[offer.ToPort];
        var popBefore = targetPort.Population;
        var wealthBefore = targetPort.Wealth;
        var govBefore = targetPort.Governor;

        // Reload mid-voyage and confirm civic dispatch persists.
        Assert.True(c.LeaveSettlement().Done);
        var reloaded = Career.Load(GameData.Rules, c.Save(), "civic-escort");
        var reloadedShip = reloaded.State.Vessels.Single(v => v.Id == ship.Id);
        reloaded.Pass(Math.Max(0, reloadedShip.SailsOn - reloaded.Day) + 1);
        ForceArrival(reloaded, reloadedShip);

        var destAfter = reloaded.State.Ports[offer.ToPort];
        if (offer.Kind == Consignment.Settlers)
            Assert.True(destAfter.Population > popBefore);
        else
            Assert.True(destAfter.Wealth > wealthBefore || destAfter.Governor != govBefore);
    }

    [Theory]
    [InlineData(Consignment.Settlers)]
    [InlineData(Consignment.Governor)]
    public void Civic_escort_arrival_and_loss_resolve_the_same_order_at_its_named_recipient(Consignment kind)
    {
        var c = NewAtSea();
        var patron = c.Settlements.FirstOrDefault(s => s.Kind == SettlementKind.European &&
            c.CivicEscortOffers(s).Any(offer => offer.Kind == kind));
        if (patron is null)
        {
            c.Pass(30);
            patron = c.Settlements.First(s => s.Kind == SettlementKind.European &&
                c.CivicEscortOffers(s).Any(offer => offer.Kind == kind));
        }
        SailToSettlement(c, patron);
        var offers = c.CivicEscortOffers(patron);
        if (kind == Consignment.Settlers)
            Assert.True(offers.Select(offer => c.RulerOf(offer.ToPort)).Distinct().Count() > 1);
        var offer = offers.Last();
        var destination = offer.ToPort;
        var port = c.State.Ports[destination];
        var incumbent = port.Governor;
        var population = port.Population;
        Assert.True(c.AcceptCivicEscort(patron, destination).Done);
        var dispatch = Assert.Single(c.State.Vessels, v => v.Id == offer.Vessel);
        Assert.Equal(c.RulerOf(destination), dispatch.Dispatch!.Recipient);
        var order = Assert.Single(c.Orders, m => m.Vessel == dispatch.Id);
        Assert.True(c.LeaveSettlement().Done);
        AwaitDeparture(c, dispatch);

        var lost = Career.Load(c.Rules, c.Save(), "unfulfilled named civic order");
        lost.Lose(lost.State.Vessels.Single(v => v.Id == dispatch.Id), byPlayer: true);
        Assert.Equal(Progress.Failed, lost.State.Missions.Single(m => m.Id == order.Id).State);
        var affected = lost.State.Ports[destination];
        var overdue = Assert.Single(affected.Expected, e => e.Ship == dispatch.Name);
        lost.Pass(overdue.Day - lost.Day + 1.1);
        Assert.Equal(incumbent, affected.Governor);
        Assert.Contains(dispatch.Name, affected.Tidings);

        ForceArrival(c, dispatch);
        Assert.Equal(Progress.Done, c.State.Missions.Single(m => m.Id == order.Id).State);
        if (kind == Consignment.Governor) Assert.Equal(offer.Nominee, port.Governor);
        else Assert.True(port.Population > population);
    }

    [Fact]
    public void WORLD_02_Sugar_seedlings_expand_production_on_delivery_and_stall_when_intercepted()
    {
        var c = NewAtSea(7);
        var settlement = c.Settlements.First(s => s.Kind == SettlementKind.European);
        c.Company.Chest = 1000;
        SailToSettlement(c, settlement);

        var target = c.SeedlingTargets(settlement).First();
        var bonusBefore = c.State.Ports[target].SugarBonus;
        var stockBefore = c.State.Ports[target].Stores[Good.Sugar];
        Assert.True(c.DispatchSeedlings(settlement, target).Done);

        var ship = c.State.Vessels.Single(v => v.Dispatch?.Purpose == Consignment.Seedlings && v.To == target);
        Assert.Equal("sugar seedlings", c.Purpose(ship));
        Assert.True(c.LeaveSettlement().Done);

        AwaitDeparture(c, ship);

        // Interception branch: losing the seedling vessel prevents production expansion.
        var branch = Career.Load(GameData.Rules, c.Save(), "seedlings-branch");
        var branchShip = branch.State.Vessels.Single(v => v.Id == ship.Id);
        branch.Lose(branchShip, byPlayer: true);
        Assert.Equal(bonusBefore, branch.State.Ports[target].SugarBonus);

        // Delivery branch: arrival boosts SugarBonus and sugar stores.
        ForceArrival(c, ship);
        Assert.True(c.State.Ports[target].SugarBonus > bonusBefore);
        Assert.True(c.State.Ports[target].Stores[Good.Sugar] > stockBefore);
    }

    [Fact]
    public void WORLD_03_Malaria_outbreak_is_cured_by_vital_medicines_and_worsens_if_ship_is_lost()
    {
        var c = NewAtSea(7);
        c.Company.Chest = 1000;
        var healer = c.Settlements.First(s => s.Kind == SettlementKind.Village);
        var sickPort = c.NearestCrownHarbourTo(healer.Mark, Nation.Spain);
        c.TriggerMalariaOutbreak(sickPort);
        Assert.Contains(sickPort, c.MalariaPorts);

        SailToSettlement(c, healer);
        Assert.True(c.DispatchMedicine(sickPort).Done);
        var ship = c.State.Vessels.Single(v => v.Dispatch?.Purpose == Consignment.Medicine && v.To == sickPort);
        Assert.Equal("vital medicines", c.Purpose(ship));
        Assert.True(c.LeaveSettlement().Done);

        AwaitDeparture(c, ship);

        // Loss branch: losing the medicine vessel generates overdue malaria worsening news.
        var lossBranch = Career.Load(GameData.Rules, c.Save(), "malaria-loss");
        lossBranch.TriggerMalariaOutbreak(sickPort);
        var lostShip = lossBranch.State.Vessels.Single(v => v.Id == ship.Id);
        var popBeforeLoss = lossBranch.State.Ports[sickPort].Population;
        lossBranch.Lose(lostShip, byPlayer: true);
        var dueDay = lossBranch.State.Ports[sickPort].Expected.Single(e => e.LostKind == Consignment.Medicine).Day;
        lossBranch.Pass(Math.Ceiling(dueDay - lossBranch.Day) + 1);
        Assert.Contains("malaria", lossBranch.State.Ports[sickPort].Tidings, StringComparison.OrdinalIgnoreCase);
        Assert.True(lossBranch.State.Ports[sickPort].Population < popBeforeLoss);

        // Delivery branch: arriving medicines cure the outbreak and clear any pending overdue medicine loss.
        c.State.Ports[sickPort].Expected.Add(new Overdue(c.Day + 5, "Lost Apothecary", "vital medicines", [], Consignment.None, c.RulerOf(sickPort), Consignment.Medicine));
        ForceArrival(c, ship);
        Assert.DoesNotContain(sickPort, c.MalariaPorts);
        Assert.DoesNotContain(c.State.Ports[sickPort].Expected, e => e.LostKind == Consignment.Medicine);
        Assert.Contains("vital medicines", c.State.Ports[sickPort].Tidings, StringComparison.OrdinalIgnoreCase);

        // Even if an overdue medicine entry arrives after an outbreak naturally expires, it must not restart malaria.
        var popAfterCure = c.State.Ports[sickPort].Population;
        c.State.Ports[sickPort].Expected.Add(new Overdue(c.Day + 1, "Late Schooner", "vital medicines", [], Consignment.None, c.RulerOf(sickPort), Consignment.Medicine));
        c.Pass(2);
        Assert.DoesNotContain(sickPort, c.MalariaPorts);
        Assert.True(c.State.Ports[sickPort].Population >= popAfterCure - 1);
    }

    [Fact]
    public void WORLD_04_Abbot_amnesty_priest_voyage_restores_standing_only_on_arrival()
    {
        var c = NewAtSea(7);
        c.Company.Chest = 1000;
        c.State.Standing[Nation.Spain] = c.Rules.Data.Standing.Hostile - 45;
        var mission = c.Settlements.First(s => s.Kind == SettlementKind.Mission);
        var spainPort = c.NearestCrownHarbourTo(mission.Mark, Nation.Spain);
        c.State.Ports[spainPort].Heat = 25;

        SailToSettlement(c, mission);
        var reply = c.DispatchAmnestyPriest(Nation.Spain);
        Assert.True(reply.Done, reply.Text);
        // Standing does NOT jump immediately — it waits for the priest's vessel to arrive!
        Assert.True(c.Hostile(Nation.Spain));

        var ship = c.State.Vessels.Single(v => v.Dispatch?.Purpose == Consignment.Amnesty);
        Assert.Equal("priest on an amnesty voyage", c.Purpose(ship));
        Assert.True(c.LeaveSettlement().Done);

        AwaitDeparture(c, ship);

        // Loss branch: losing the priest leaves standing hostile.
        var lost = Career.Load(GameData.Rules, c.Save(), "amnesty-lost");
        lost.Lose(lost.State.Vessels.Single(v => v.Id == ship.Id), byPlayer: true);
        Assert.True(lost.Hostile(Nation.Spain));

        // Arrival branch: priest arrives, restoring standing and clearing harbour heat.
        ForceArrival(c, ship);
        Assert.False(c.Hostile(Nation.Spain));
        Assert.True(c.State.Standing[Nation.Spain] >= 0);
        Assert.Equal(0, c.State.Ports[spainPort].Heat);
    }

    [Fact]
    public void WLD_101_The_offering_is_never_charged_for_a_rejected_or_duplicate_voyage()
    {
        var c = NewAtSea(7);
        c.Company.Chest = 219;
        c.Company.Fortune = 0;
        c.State.Standing[Nation.Spain] = 0;
        c.State.Ports["santiago"].Heat = 25;
        var mission = c.Settlements.First(s => s.Kind == SettlementKind.Mission);
        SailToSettlement(c, mission);
        Assert.False(c.DispatchAmnestyPriest(Nation.Spain).Done);
        Assert.Equal(219d, c.Purse);
        Assert.DoesNotContain(c.State.Vessels, v => v.Dispatch?.Purpose == Consignment.Amnesty);

        c.Company.Chest = 1000;
        Assert.True(c.DispatchAmnestyPriest(Nation.Spain).Done);
        Assert.True(c.LeaveSettlement().Done);
        var restored = Career.Load(GameData.Rules, c.Save(), "amnesty-in-flight");
        SailToSettlement(restored, restored.Settlements.Single(s => s.Mark == mission.Mark));
        Assert.False(restored.DispatchAmnestyPriest(Nation.Spain).Done);
        Assert.Equal(780d, restored.Purse);
        Assert.Single(restored.State.Vessels, v => v.Dispatch?.Purpose == Consignment.Amnesty);
    }

    [Theory]
    [InlineData(0, 25, 0, true, true)]
    [InlineData(0, 0, 25, false, true)]
    [InlineData(0, 0, 0, false, false)]
    [InlineData(-1, 0, 0, true, true)]
    public void WLD_101_The_local_letter_and_crown_amnesty_use_different_heat(int standing, int nearestHeat,
        int fartherHeat, bool letter, bool voyage)
    {
        var c = NewAtSea(7);
        c.Company.Chest = 1000;
        c.Company.Fortune = 0;
        c.State.Standing[Nation.Spain] = standing;
        var mission = c.Settlements.First(s => s.Kind == SettlementKind.Mission);
        Assert.Equal("veracruz", c.NearestCrownHarbourTo(mission.Mark, Nation.Spain));
        foreach (var port in c.ActivePorts.Where(port => c.RulerOf(port) == Nation.Spain))
            c.State.Ports[port].Heat = 0;
        c.State.Ports["veracruz"].Heat = nearestHeat;
        c.State.Ports["santiago"].Heat = fartherHeat;

        SailToSettlement(c, mission);
        Assert.Equal(letter, c.CannotAbbotIntercede(Nation.Spain) is null);
        Assert.Equal(voyage, c.NeedsChurchAmnesty(Nation.Spain));
        Assert.Equal(voyage, c.CannotDispatchAmnestyPriest(Nation.Spain) is null);
        Assert.Equal(voyage, c.DispatchAmnestyPriest(Nation.Spain).Done);
        Assert.Equal(voyage ? 780d : 1000d, c.Purse);
        Assert.Equal(standing, c.State.Standing[Nation.Spain]);
        Assert.Equal(fartherHeat, c.State.Ports["santiago"].Heat);
        var dispatched = c.State.Vessels.Where(v => v.Dispatch is { Purpose: Consignment.Amnesty, Recipient: Nation.Spain });
        if (voyage)
        {
            var ship = Assert.Single(dispatched);
            Assert.Equal("veracruz", ship.To);
            Assert.True(c.LeaveSettlement().Done);
            AwaitDeparture(c, ship);
            ForceArrival(c, ship);
            Assert.Equal(0, c.State.Ports["santiago"].Heat);
            Assert.True(c.State.Standing[Nation.Spain] >= 0);
        }
        else Assert.Empty(dispatched);
    }

    [Fact]
    public void WORLD_05_Holy_relic_transport_updates_source_and_destination_flags_on_delivery_and_loss()
    {
        var c = NewAtSea(7);
        var source = c.Settlements.First(s => s.Kind == SettlementKind.Mission && s.HasHolyRelic);
        var dest = c.HolyRelicDestinations(source).First();
        Assert.True(source.HasHolyRelic);
        Assert.False(dest.HasHolyRelic);

        SailToSettlement(c, source);
        Assert.True(c.DispatchHolyRelic(source, dest).Done);
        Assert.True(source.RelicInTransit);
        var ship = c.State.Vessels.Single(v => v.Dispatch?.Purpose == Consignment.Relic);
        Assert.Equal("holy relic", c.Purpose(ship));
        Assert.True(c.LeaveSettlement().Done);

        // A second donor mission cannot target the same destination while the first relic is in transit.
        var secondDonor = c.Settlements.First(s => s.Kind == SettlementKind.Mission && s.HasHolyRelic && s != source);
        Assert.DoesNotContain(dest, c.HolyRelicDestinations(secondDonor));
        SailToSettlement(c, secondDonor);
        Assert.False(c.DispatchHolyRelic(secondDonor, dest).Done);
        Assert.True(c.LeaveSettlement().Done);

        AwaitDeparture(c, ship);

        // Failure branch: losing the relic ship clears source flag and leaves destination without relic.
        var failed = Career.Load(GameData.Rules, c.Save(), "relic-loss");
        failed.Lose(failed.State.Vessels.Single(v => v.Id == ship.Id), byPlayer: true);
        Assert.False(failed.ActiveSettlement(source.Mark)!.HasHolyRelic);
        Assert.False(failed.ActiveSettlement(source.Mark)!.RelicInTransit);
        Assert.False(failed.ActiveSettlement(dest.Mark)!.HasHolyRelic);

        // Legitimately lost relics stay lost after save/reload (RelicsSeeded == true), while pre-Stage-13 saves (RelicsSeeded == false) get migrated once.
        foreach (var s in failed.Settlements) s.HasHolyRelic = false;
        var afterLossReload = Career.Load(GameData.Rules, failed.Save(), "relic-stays-lost");
        Assert.DoesNotContain(afterLossReload.Settlements, s => s.HasHolyRelic);

        failed.State.RelicsSeeded = false;
        var upgradedOldSave = Career.Load(GameData.Rules, failed.Save(), "pre-stage13-upgrade");
        Assert.Equal(2, upgradedOldSave.Settlements.Count(s => s.HasHolyRelic));
        Assert.True(upgradedOldSave.State.RelicsSeeded);

        // Delivery branch: transfers holy relic flag from source to destination settlement and harbour.
        ForceArrival(c, ship);
        Assert.False(source.HasHolyRelic);
        Assert.False(source.RelicInTransit);
        Assert.True(dest.HasHolyRelic);
        Assert.True(c.State.Ports[ship.From].HasHolyRelic);
    }

    [Fact]
    public void Relic_charter_can_leave_a_shared_port_for_the_receiving_missions_own_landing()
    {
        var c = NewAtSea();
        var sites = c.Settlements.GroupBy(s => c.NearestHarbourTo(s.Mark))
            .Where(group => group.Count() >= 2 && Career.Crowns.Contains(c.RulerOf(group.Key))).First();
        var source = sites.First();
        var destination = sites.Last();
        source.Kind = destination.Kind = SettlementKind.Mission;
        source.Nation = c.RulerOf(sites.Key);
        source.HasHolyRelic = true;
        destination.HasHolyRelic = false;
        var ship = c.State.Vessels.First(v => v.Nation == source.Nation && v.Trade == Trade.Merchant &&
            c.Concerning(v) is null && v.Dispatch is null);
        ship.From = ship.To = sites.Key;
        ship.Position = c.Rules.Chart.Aim(sites.Key);
        ship.Lying = true;
        ship.Way = [];
        SailToSettlement(c, source);
        var reply = c.DispatchHolyRelic(source, destination);
        Assert.True(reply.Done, reply.Text);
        Assert.Equal((sites.Key, sites.Key), (ship.From, ship.To));
        Assert.Contains(c.PlaceName(sites.Key), reply.Text);
        Assert.Contains(destination.Name, reply.Text);
        Assert.True(c.LeaveSettlement().Done);
        AwaitDeparture(c, ship);
        Assert.Equal(c.Rules.Chart.Aim(destination.Mark), ship.Way[^1]);
        ForceArrival(c, ship);
        Assert.True(destination.HasHolyRelic);
        Assert.False(source.HasHolyRelic);
    }

    [Fact]
    public void Refusing_a_relic_charter_without_an_idle_hull_does_not_move_custody_or_money()
    {
        var c = NewAtSea();
        var source = c.Settlements.First(s => s.Kind == SettlementKind.Mission && s.HasHolyRelic);
        var destination = c.HolyRelicDestinations(source).First();
        SailToSettlement(c, source);
        foreach (var ship in c.State.Vessels) ship.Lying = false;
        var before = (c.Purse, c.State.Vessels.Count, c.State.Missions.Count);
        Assert.False(c.DispatchHolyRelic(source, destination).Done);
        Assert.Equal(before, (c.Purse, c.State.Vessels.Count, c.State.Missions.Count));
        Assert.True(source.HasHolyRelic);
        Assert.False(source.RelicInTransit);
        Assert.False(destination.HasHolyRelic);
    }

    [Fact]
    public void WORLD_06_Haven_captain_can_dispatch_an_independent_pirate_raid_that_damages_a_city()
    {
        var c = NewAtSea(7);
        c.Company.Chest = 2000;
        var haven = c.Settlements.First(s => s.Kind == SettlementKind.Haven);
        SailToSettlement(c, haven);

        var target = c.HavenRaidTargets(c.Rules.Chart.Marks[haven.Mark].Spot()).First();
        var port = c.State.Ports[target];
        port.Garrison = 30;
        port.Fort = 10;
        var wealthBefore = port.Wealth;
        var garrisonBefore = port.Garrison;

        var reply = c.CommissionHavenRaid(target);
        Assert.True(reply.Done, reply.Text);
        var raider = c.State.Vessels.Single(v => v.Dispatch?.Purpose == Consignment.PirateRaid && v.To == target);
        Assert.Equal("pirate raiders", c.Purpose(raider));
        Assert.True(c.LeaveSettlement().Done);

        ForceArrival(c, raider);
        Assert.True(port.Wealth < wealthBefore);
        Assert.True(port.Garrison < garrisonBefore);
        Assert.Contains("raiders", port.Tidings, StringComparison.OrdinalIgnoreCase);
        // Raider does not stay lying peacefully inside the raided crown port.
        Assert.False(raider.Lying && raider.From == target);
    }

    [Fact]
    public void WORLD_08_Autonomous_crown_invasion_captures_a_weak_enemy_city_and_changes_its_flag()
    {
        var c = NewAtSea(7);
        // France and Spain start at war in 1690.
        Assert.True(c.AtWar(Nation.France, Nation.Spain));
        var weakSpanishPort = c.Rules.Data.Towns.Keys.First(k => c.RulerOf(k) == Nation.Spain && c.CanChangeRuler(k));
        c.State.Notebook.Remove(weakSpanishPort);
        c.State.Ports[weakSpanishPort].Garrison = 12;
        c.State.Ports[weakSpanishPort].Fort = 4;

        var invader = c.LaunchAutonomousInvasion(Nation.France, weakSpanishPort);
        Assert.NotNull(invader);
        Assert.Equal("invasion force", c.Purpose(invader!));

        ForceArrival(c, invader!);
        Assert.Equal(Nation.France, c.RulerOf(weakSpanishPort));
        Assert.Contains("invasion", c.State.Ports[weakSpanishPort].Tidings, StringComparison.OrdinalIgnoreCase);
        // Remote autonomous invasion must NOT fabricate a "Your own landing" notebook report.
        Assert.Null(c.Knows(weakSpanishPort));

        // Ownership change survives save and reload.
        var reloaded = Career.Load(GameData.Rules, c.Save(), "post-invasion");
        Assert.Equal(Nation.France, reloaded.RulerOf(weakSpanishPort));
    }

    [Fact]
    public void WORLD_09_Colonial_expedition_converts_an_indigenous_village_into_a_crown_settlement()
    {
        var c = NewAtSea(7);
        var village = c.Settlements.First(s => s.Kind == SettlementKind.Village);
        Assert.Equal(SettlementKind.Village, village.Kind);

        var ship = c.LaunchColonialExpedition(Nation.Spain, village);
        Assert.NotNull(ship);
        Assert.Equal("colonial expedition", c.Purpose(ship!));

        ForceArrival(c, ship!);
        Assert.Equal(SettlementKind.European, village.Kind);
        Assert.Equal(Nation.Spain, village.Nation);
        Assert.StartsWith("Mayor of ", village.Leader);

        // Converted settlement persists cleanly through save/load validation.
        var reloaded = Career.Load(GameData.Rules, c.Save(), "post-colonial");
        var saved = reloaded.ActiveSettlement(village.Mark)!;
        Assert.Equal(SettlementKind.European, saved.Kind);
        Assert.Equal(Nation.Spain, saved.Nation);
    }

    [Fact]
    public void Pirate_raid_can_be_repelled_or_intercepted_on_the_same_named_route()
    {
        var c = NewAtSea();
        var haven = c.Settlements.First(s => s.Kind == SettlementKind.Haven);
        c.Company.Chest = 5000;
        SailToSettlement(c, haven);
        var target = c.HavenRaidTargets(c.Rules.Chart.Aim(haven.Mark)).First();
        var price = c.HavenRaidCost(target);
        var purse = c.Purse;
        Assert.False(c.CommissionHavenRaid("atlantic").Done);
        var reply = c.CommissionHavenRaid(target);
        Assert.True(reply.Done, reply.Text);
        Assert.Equal(purse - price, c.Purse);
        Assert.Contains("Meet", reply.Text);
        var ship = Assert.Single(c.State.Vessels, v => v.Dispatch?.Purpose == Consignment.PirateRaid);
        Assert.Contains(c.PlaceName(ship.From), reply.Text);
        Assert.False(c.CommissionHavenRaid(target).Done);
        Assert.True(c.LeaveSettlement().Done);
        AwaitDeparture(c, ship);

        var stopped = Career.Load(c.Rules, c.Save(), "raiders stopped");
        stopped.Lose(stopped.State.Vessels.Single(v => v.Id == ship.Id), byPlayer: true);
        var port = stopped.State.Ports[target];
        var due = Assert.Single(port.Expected, e => e.LostKind == Consignment.PirateRaid);
        stopped.Pass(due.Day - stopped.Day + 1.1);
        Assert.Contains("intercepted", port.Tidings);

        var strengthened = c.State.Ports[target];
        strengthened.Garrison = 5000;
        strengthened.Fort = 100;
        ForceArrival(c, ship);
        Assert.Equal(5000, strengthened.Garrison);
        Assert.Contains("repelled", strengthened.Tidings);
    }

    [Fact]
    public void Invasion_rechecks_reinforced_defenders_and_protects_the_players_or_last_crown_port()
    {
        var c = NewAtSea();
        var target = c.ActivePorts.First(port => c.RulerOf(port) == Nation.Spain && c.CanChangeRuler(port));
        c.State.Ports[target].Garrison = 12;
        c.State.Ports[target].Fort = 4;
        var invader = Assert.IsType<Vessel>(c.LaunchAutonomousInvasion(Nation.France, target));
        Assert.Equal(Nation.France, c.RulerOf(invader.From));
        Assert.Equal(Trade.Warship, invader.Trade);
        Assert.Equal(c.Rules.Chart.Aim(invader.From), invader.Way[0]);
        var fortified = Career.Load(c.Rules, c.Save(), "reinforced after dispatch");
        var reinforcements = fortified.State.Ports[target];
        reinforcements.Garrison = 5000;
        reinforcements.Fort = 100;
        ForceArrival(fortified, fortified.State.Vessels.Single(v => v.Id == invader.Id));
        Assert.Equal(Nation.Spain, fortified.RulerOf(target));
        Assert.Contains("repelled", reinforcements.Tidings);
        ForceArrival(c, invader);
        Assert.Equal(Nation.France, c.RulerOf(target));

        Assert.True(NationTests.Call(fortified, target).Done);
        Assert.Null(fortified.LaunchAutonomousInvasion(Nation.France, target));
        Assert.True(fortified.LeavePort().Done);
        foreach (var port in fortified.ActivePorts.Where(p => p != target && fortified.RulerOf(p) == Nation.Spain).ToArray())
            fortified.State.Ports[port].Ruler = Nation.France;
        Assert.Null(fortified.LaunchAutonomousInvasion(Nation.France, target));
    }

    [Fact]
    public void Colonial_expedition_at_the_village_can_be_resisted_or_lost_without_removing_the_village()
    {
        var c = NewAtSea();
        var village = c.Settlements.First(s => s.Kind == SettlementKind.Village);
        var ship = Assert.IsType<Vessel>(c.LaunchColonialExpedition(Nation.Spain, village));
        Assert.Equal(c.Rules.Chart.Aim(village.Mark), ship.Way[^1]);
        var destination = ship.To;
        var lost = Career.Load(c.Rules, c.Save(), "colonial expedition intercepted");
        lost.Lose(lost.State.Vessels.Single(v => v.Id == ship.Id), byPlayer: true);
        var pending = Assert.Single(lost.State.Ports[destination].Expected, entry => entry.LostKind == Consignment.ColonialExpedition);
        lost.Pass(pending.Day - lost.Day + 1.1);
        Assert.Equal(SettlementKind.Village, lost.ActiveSettlement(village.Mark)!.Kind);
        Assert.Contains(village.Name, lost.State.Ports[destination].Tidings);

        ship.Hull = .2;
        ship.Crew = 2;
        ForceArrival(c, ship);
        Assert.Equal(SettlementKind.Village, village.Kind);
        Assert.Contains("resisted", c.State.Ports[destination].Tidings);
    }

    [Fact]
    public void WORLD_11_Treasure_fleet_runs_annually_with_multi_stop_route_3_to_4_ships_and_staggered_departures()
    {
        var c = NationTests.Start(7);
        // Make Spanish ships ready across multiple ports so normal multi-stop Treasure Fleet spawns.
        var spanishMerchants = c.State.Vessels.Where(v => v.Nation == Nation.Spain && v.Trade == Trade.Merchant).Take(3).ToArray();
        var spanishEscort = c.State.Vessels.First(v => v.Nation == Nation.Spain && v.Trade == Trade.Warship);
        c.State.Vessels.ForEach(v => v.SailsOn = v.Nation == Nation.Spain ? double.MaxValue : v.SailsOn);
        string[] startPorts = ["cumana", "cartagena", "veracruz", "santiago"];
        var fleet = spanishMerchants.Append(spanishEscort).ToArray();
        for (var i = 0; i < fleet.Length; i++)
        {
            fleet[i].Lying = true;
            fleet[i].From = startPorts[i % startPorts.Length];
            fleet[i].To = fleet[i].From;
            fleet[i].SailsOn = 0;
            fleet[i].Position = c.Rules.Chart.Places[fleet[i].From];
            fleet[i].Way = [];
        }

        // Jump to even year 1692 (previously skipped by odd-year-only gate!) -> annual Treasure Fleet MUST spawn!
        var day1692 = new DateOnly(1692, 3, 31).DayNumber - new DateOnly(c.Rules.Data.Start.Year, 3, 1).DayNumber;
        c.World.Skip(day1692 - c.Day);
        c.State.Calendar = day1692;
        c.State.Moved = day1692;
        c.Pass(1);

        var convoy1692 = Assert.IsType<SilverConvoy>(c.State.SilverConvoy);
        Assert.Equal(1692, convoy1692.Year);
        Assert.Equal(3, convoy1692.Transports.Count); // 3 transports + 1 escort = 4 ships!
        Assert.NotNull(convoy1692.Escort);
        Assert.True(convoy1692.Stops.Count >= 3, $"Expected multi-stop Spanish Main route, got {string.Join(" -> ", convoy1692.Stops)}");
        Assert.Equal("havana", convoy1692.Stops[^1]);
        // Distinct staggered departure offsets across the 4 ships.
        Assert.Equal(4, convoy1692.StaggerDays.Values.Distinct().Count());

        // Nearby simulation respects staggered DepartAt (even across save/reload): a ship waiting to depart must not spawn until its time arrives.
        var nearBranch = Career.Load(GameData.Rules, c.Save(), "stagger-near");
        Assert.True(nearBranch.LeavePort().Done);
        var nearConvoy = nearBranch.State.SilverConvoy!;
        var delayed = nearBranch.State.Vessels.First(v => nearConvoy.Includes(v.Id) && nearConvoy.DepartAt.TryGetValue(v.Id, out var t) && t > nearBranch.Day);
        nearBranch.Player.MoveTo(delayed.Position + new Vec2(80, 0), 0, 0);
        nearBranch.State.UntilLooked = 0;
        nearBranch.Step();
        Assert.True(nearBranch.ConvoyWaitingToDepart(delayed));
        Assert.Equal(-1, delayed.Ship); // still waiting in port, not spawned nearby!
        var waitUntil = nearConvoy.DepartAt[delayed.Id];
        nearBranch.World.Skip(waitUntil - nearBranch.Day + 0.05);
        nearBranch.State.Calendar = (long)nearBranch.Day;
        nearBranch.State.Moved = nearBranch.Day;
        nearBranch.Player.MoveTo(delayed.Position + new Vec2(80, 0), 0, 0);
        nearBranch.State.UntilLooked = 0;
        nearBranch.Step();
        Assert.False(nearBranch.ConvoyWaitingToDepart(delayed));
        Assert.True(delayed.Ship >= 0, $"Expected delayed ship {delayed.Name} to spawn after DepartAt ({waitUntil:0.##})");

        // While the 1692 convoy is still active in April 1693, a second convoy MUST NOT spawn.
        var day1693 = new DateOnly(1693, 4, 1).DayNumber - new DateOnly(c.Rules.Data.Start.Year, 3, 1).DayNumber;
        c.World.Skip(day1693 - c.Day);
        c.State.Calendar = day1693;
        c.State.Moved = day1693;
        c.Pass(1);
        Assert.Equal(1692, c.State.SilverConvoy!.Year);

        // Legacy pre-Stage-13 save with Coasting convoy, empty Stops, and StopIndex=0 preserves DeparturePort destination on load.
        var legacyBranch = Career.Load(GameData.Rules, c.Save(), "legacy-convoy-src");
        var legConvoy = legacyBranch.State.SilverConvoy!;
        legConvoy.Leg = SilverConvoyLeg.Coasting;
        legConvoy.Stops.Clear();
        legConvoy.StopIndex = 0;
        var migrated = Career.Load(GameData.Rules, legacyBranch.Save(), "legacy-convoy-migrated");
        Assert.Equal([legConvoy.GatheringPort, legConvoy.DeparturePort], migrated.State.SilverConvoy!.Stops);
        Assert.Equal(1, migrated.State.SilverConvoy.StopIndex);

        // Once the prior convoy clears in April 1693, the consecutive 1693 Treasure Fleet spawns cleanly!
        c.State.SilverConvoy = null;
        for (var i = 0; i < fleet.Length; i++)
        {
            fleet[i].Lying = true;
            fleet[i].Dispatch = null;
            fleet[i].From = startPorts[i % startPorts.Length];
            fleet[i].To = fleet[i].From;
            fleet[i].Position = c.Rules.Chart.Places[fleet[i].From];
            fleet[i].Way = [];
            fleet[i].SailsOn = 0;
        }
        c.Pass(1);
        Assert.NotNull(c.State.SilverConvoy);
        Assert.Equal(1693, c.State.SilverConvoy!.Year);
    }
}
