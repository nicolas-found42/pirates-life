using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class CruiseTests
{
    private static (Career Career, Prize Prize, Officer Officer) Prepare(Career? career = null)
    {
        career ??= NationTests.Start(3);
        Assert.True(NationTests.Call(career, "portRoyal").Done);
        var candidate = career.Rules.Data.Officers.Roster.OrderBy(row => row.Key).First();
        var profile = candidate.Value;
        var officer = new Officer
        {
            Id = candidate.Key, Name = profile.Name, Job = profile.Job, Skill = profile.Skill,
            Temperament = profile.Temperament, Loyalty = 100,
        };
        var kind = career.Player.Kind;
        var type = career.Rules.Ships[kind];
        var prize = new Prize { Name = "Sea Lark", Kind = kind, Hull = 1, Sails = 1, Guns = type.Guns, Crew = type.Crew, Ship = -1 };
        career.State.Officers.Add(officer);
        career.State.Prizes.Add(prize);
        Assert.True(career.Has(officer.Job));
        Assert.True(career.Assign(prize, officer).Done);
        Assert.False(career.Has(officer.Job));
        return (career, prize, officer);
    }

    private static Cruise Dispatch(Career career, Prize prize, CruiseTask task)
    {
        var go = career.CruiseDestinations(task).First();
        var sent = career.DispatchPrize(prize, task, go);
        Assert.True(sent.Done, sent.Text);
        return Assert.Single(career.State.Cruises);
    }

    private static void Until(Career career, Func<bool> condition, int days = 365)
    {
        for (var i = 0; i < days && !condition(); i++) career.Pass(1);
        Assert.True(condition());
    }

    [Fact]
    public void A_materialized_cruise_replays_exactly_after_loading()
    {
        var (career, prize, _) = Prepare();
        var cruise = Dispatch(career, prize, CruiseTask.Guard);
        Assert.True(career.LeavePort().Done);
        career.Stand(cruise.Position, 0);
        career.Step();
        Assert.NotNull(career.World.Find(prize.Ship));
        var save = career.Save();
        var loaded = Career.Load(career.Rules, save, "Under sail");
        Assert.Equal(save, loaded.Save());
        for (var i = 0; i < 500; i++)
        {
            career.Step();
            loaded.Step();
            if (i % 90 == 0)
            {
                Assert.True(career.CanSave && loaded.CanSave);
                Assert.True(career.Save() == loaded.Save(), $"Diverged on tick {i}");
            }
        }
        Assert.Equal(career.Save(), loaded.Save());
    }

    [Fact]
    public void A_trade_run_sails_its_manifest_pays_on_return_and_keeps_the_same_hull()
    {
        var (career, prize, officer) = Prepare();
        var hold = career.Hold;
        var starting = career.Company.Chest;
        var origin = career.State.InPort!;
        var stock = career.State.Ports[origin].Stores.ToDictionary();
        var cruise = Dispatch(career, prize, CruiseTask.Trade);
        var good = Assert.IsType<Good>(cruise.Freight);
        Assert.True(cruise.FreightTons > 0);
        Assert.Equal(stock[good] - cruise.FreightTons, career.State.Ports[origin].Stores[good]);
        Assert.Equal(hold - career.Rules.Ships[prize.Kind].Hold, career.Hold);
        Assert.DoesNotContain(prize, career.State.Prizes);
        Assert.Equal(2, career.FleetCount);
        Assert.Equal(prize, career.CommandOf(officer));
        Assert.False(career.RejoinCruise(cruise).Done);
        var departed = cruise.Position;
        career.Pass(2);
        Assert.NotEqual(departed, cruise.Position);

        var save = career.Save();
        var copy = Career.Load(career.Rules, save, "Sea Lark's account");
        var other = Assert.Single(copy.State.Cruises);
        Assert.Equal(save, copy.Save());
        for (var i = 0; i < 365 && cruise.Phase != CruisePhase.Waiting; i++)
        {
            career.Pass(1);
            copy.Pass(1);
        }
        Assert.Equal(CruisePhase.Waiting, cruise.Phase);
        Assert.Equal(origin, cruise.Port);
        Assert.True(cruise.Earnings > 0);
        Assert.Equal(starting, career.Company.Chest);
        Assert.Equal(career.Save(), copy.Save());
        Assert.True(career.RejoinCruise(cruise).Done);
        Assert.True(copy.RejoinCruise(other).Done);
        Assert.Equal(starting + cruise.Earnings, career.Company.Chest);
        Assert.False(career.RejoinCruise(cruise).Done);
        Assert.Same(prize, Assert.Single(career.State.Prizes));
        Assert.True(career.Assign(prize, null).Done);
        Assert.True(career.Has(officer.Job));
    }

    [Fact]
    public void A_recalled_cargo_shipment_returns_with_no_double_payment()
    {
        var (career, prize, _) = Prepare();
        var chest = career.Company.Chest;
        var cruise = Dispatch(career, prize, CruiseTask.Trade);
        var good = cruise.Freight!.Value;
        Assert.True(career.RecallCruise(cruise).Done);
        Until(career, () => cruise.Phase == CruisePhase.Waiting);
        var before = career.State.Ports[cruise.Port].Stores[good];
        Assert.True(career.RejoinCruise(cruise).Done);
        Assert.Equal(before + cruise.FreightTons, career.State.Ports[cruise.Port].Stores[good]);
        Assert.Equal(chest, career.Company.Chest);
    }

    [Fact]
    public void A_recall_requires_a_live_meeting()
    {
        var (career, prize, _) = Prepare();
        var cruise = Dispatch(career, prize, CruiseTask.Guard);
        Until(career, () => (cruise.Position - career.Player.Position).Length > 100);
        Assert.False(career.RecallCruise(cruise).Done);
        Assert.Equal(CruisePhase.Outbound, cruise.Phase);
        Assert.True(career.LeavePort().Done);
        career.Stand(cruise.Position, 0);
        Assert.True(career.RecallCruise(cruise).Done);
        Assert.Equal(CruisePhase.Homeward, cruise.Phase);
    }

    [Fact]
    public void A_scout_brings_back_fresh_intelligence_only_when_physically_met()
    {
        var (career, prize, _) = Prepare();
        var cruise = Dispatch(career, prize, CruiseTask.Scout);
        Until(career, () => cruise.Phase == CruisePhase.Waiting);
        var report = Assert.IsType<Report>(cruise.Letter);
        Assert.Equal(cruise.Destination, report.Origin);
        Assert.Equal($"The {prize.Name}", report.Source);
        Assert.True(career.Knows(cruise.Destination) is not { } heard || heard.Source != report.Source);
        Assert.True(career.RejoinCruise(cruise).Done);
        Assert.Same(report, career.Knows(cruise.Destination));
    }

    [Theory, InlineData(true), InlineData(false)]
    public void A_disabled_prize_has_a_real_rescue_or_loses_her_officer(bool rescue)
    {
        var (career, prize, officer) = Prepare();
        var cruise = Dispatch(career, prize, CruiseTask.Guard);
        Assert.True(career.LeavePort().Done);
        career.Stand(cruise.Position, 0);
        career.Step();
        var ship = Assert.IsType<Ship>(career.World.Find(prize.Ship));
        Assert.Same(prize, career.AwayPrize(ship));
        var replacements = career.State.Replacements.Count;
        var employed = career.State.Vessels.Count;
        ship.Fit(hull: .2, sails: .12, crew: career.Rules.Ships[prize.Kind].MinCrew - 1);
        career.State.UntilLooked = 0;
        career.Step();
        Assert.Equal(CruisePhase.Distress, cruise.Phase);
        Assert.Equal(replacements, career.State.Replacements.Count);
        Assert.Equal(employed, career.State.Vessels.Count);
        Assert.Contains(officer, career.State.Officers);
        Assert.False(career.RecallCruise(cruise).Done);
        Assert.False(career.RejoinCruise(cruise).Done);

        var loaded = Career.Load(career.Rules, career.Save(), "Off the bay");
        var survivor = Assert.Single(loaded.State.Cruises);
        loaded.Stand(GameData.Chart.Places["curacao"], 0);
        Assert.False(loaded.AidCruise(survivor).Done);
        if (rescue)
        {
            loaded.Stand(survivor.Position, 0);
            var hands = loaded.Player.Crew;
            Assert.True(loaded.AidCruise(survivor).Done);
            Assert.Equal(hands - 1, loaded.Player.Crew);
            Assert.Equal(CruisePhase.Homeward, survivor.Phase);
            Assert.True(loaded.RejoinCruise(survivor).Done);
            Assert.False(loaded.Has(officer.Job));
            Assert.Same(survivor.Prize, Assert.Single(loaded.State.Prizes));
        }
        else
        {
            var officers = loaded.State.Officers.Count;
            loaded.Pass(survivor.RescueBy - loaded.Day + 1);
            Assert.Empty(loaded.State.Cruises);
            Assert.Equal(officers - 1, loaded.State.Officers.Count);
            Assert.DoesNotContain(loaded.State.Vessels, v => v.Name == prize.Name);
        }
    }
    [Fact]
    public void An_independent_prize_sunk_in_the_flagships_last_volley_is_lost()
    {
        var (career, prize, officer) = Prepare();
        var cruise = Dispatch(career, prize, CruiseTask.Guard);
        Assert.True(career.LeavePort().Done);
        career.Stand(cruise.Position, 0);
        career.Step();
        var ship = Assert.IsType<Ship>(career.World.Find(prize.Ship));
        career.Player.Fit(hull: 0);
        ship.Fit(hull: 0);
        career.Step(new Command.CutClock(true), new Command.SetClock(ClockSpeed.Engagement));
        Assert.Equal("Marooned", career.Scene?.Title);
        Assert.Empty(career.State.Cruises);
        Assert.DoesNotContain(officer, career.State.Officers);
        Assert.Contains(officer.Id, career.State.DepartedOfficers);
        career.Choose("wait");
        Assert.Null(career.Scene);
        Assert.Empty(career.State.Cruises);
        var saved = Career.Load(career.Rules, career.Save(), "No ship returned");
        Assert.Empty(saved.State.Cruises);
        Assert.DoesNotContain(saved.State.Officers, candidate => candidate.Id == officer.Id);
    }

    [Theory, InlineData(true), InlineData(false)]
    public void An_independent_crew_mourns_encounter_losses_once_whether_rescued_or_lost(bool rescue)
    {
        var rules = GameData.Rules;
        var data = rules.Data with { Cruises = rules.Data.Cruises with { GuardRisk = 1 } };
        var (career, prize, _) = Prepare(new Career(new CareerRules(data, rules.Tuning, rules.Weather,
            rules.Ships, rules.Temperaments, rules.Boarding, rules.Chart), 3));
        var surgeon = OfficerTests.Hire(career, Job.Surgeon);
        prize.Crew = 8;
        career.Company.Shares = career.Men;
        var cruise = Dispatch(career, prize, CruiseTask.Guard);
        var attacker = career.State.Vessels.First(v => v.Trade == Trade.Pirate);
        career.State.Vessels.RemoveAll(v => v != attacker);
        if (rescue)
        {
            career.Stand(cruise.Position, 0);
            career.Step();
            Assert.Equal(8, career.World.Find(prize.Ship)!.Crew);
            prize.Crew = 12; // The live muster is authoritative, even when the chart is stale.
        }
        LayFar(attacker, cruise.Position, cruise.Port);
        (attacker.Hull, attacker.Crew, attacker.Guns) = (1, 300, 48);
        cruise.ThreatAfter = career.Day;
        var morale = career.Company.Morale;
        var loyalty = surgeon.Loyalty;
        var perHand = data.Crew.LostCrew / career.Company.Shares;

        // Resolve the encounter and its aftermath before the daily morale adjustment.
        career.Pass(.25);
        Assert.Equal(CruisePhase.Distress, cruise.Phase);
        Assert.Equal(6, career.PrizeCrew(prize));
        Assert.Equal(2 * perHand, career.Company.Grief, 6);
        Assert.Equal(morale - 2 * perHand * .25, career.Company.Morale, 6);
        Assert.True(surgeon.Loyalty < loyalty);
        if (rescue)
        {
            Assert.True(career.AidCruise(cruise).Done);
            Assert.True(career.RejoinCruise(cruise).Done);
            Assert.Equal(2, career.Company.Shares - career.Men);
            Assert.Equal(2 * perHand, career.Company.Grief, 6);
        }
        else
        {
            cruise.RescueBy = career.Day + .125;
            career.Pass(.25);
            Assert.Empty(career.State.Cruises);
            Assert.Equal(8 * perHand, career.Company.Grief, 6);
        }
    }

    [Fact]
    public void A_rescue_call_is_refused_after_the_deadline_between_sailing_updates()
    {
        var (career, prize, _) = Prepare();
        var cruise = Dispatch(career, prize, CruiseTask.Guard);
        career.Stand(cruise.Position, 0);
        career.Step();
        var ship = Assert.IsType<Ship>(career.World.Find(prize.Ship));
        ship.Fit(hull: .2);
        career.State.UntilLooked = 0;
        career.Step();
        Assert.Equal(CruisePhase.Distress, cruise.Phase);
        career.State.Moved = career.Day;
        cruise.RescueBy = career.Day + .016;
        for (var tick = 0; tick < 12 && career.Day < cruise.RescueBy; tick++) career.Step();
        Assert.True(career.Day >= cruise.RescueBy);
        Assert.Contains(cruise, career.State.Cruises);
        Assert.False(career.AidCruise(cruise).Done);
    }

    [Fact]
    public void A_raid_takes_a_real_merchant_and_angers_her_nation()
    {
        var (career, prize, _) = Prepare();
        var cruise = Dispatch(career, prize, CruiseTask.Raid);
        var nation = career.Town(cruise.Destination).Nation;
        var merchant = career.State.Vessels.First(v => v.Nation == nation && v.Trade == Trade.Merchant);
        // Keep other ships out of this fixture and hold the target in port until the raid starts.
        career.State.Vessels.RemoveAll(v => v != merchant);
        merchant.Lying = true;
        merchant.SailsOn = double.MaxValue;
        Until(career, () => cruise.Phase == CruisePhase.Working);
        (merchant.Gold, merchant.Crew, merchant.Guns, merchant.Hull) = (600, 1, 0, .1);
        var before = career.State.Standing[nation];
        var fear = career.State.Renown.Fear;
        var starting = career.Company.Chest;
        for (var day = 0; day < 17 && cruise.Phase == CruisePhase.Working; day++)
        {
            LayFar(merchant, cruise.Position, cruise.Port);
            career.Pass(1);
        }
        Assert.DoesNotContain(merchant, career.State.Vessels);
        Assert.Equal(CruisePhase.Homeward, cruise.Phase);
        Assert.Equal(360, cruise.Earnings);
        Assert.True(career.State.Standing[nation] < before);
        Assert.True(career.State.Renown.Fear > fear);
        Assert.Equal(starting, career.Company.Chest);
        Until(career, () => cruise.Phase == CruisePhase.Waiting);
        Assert.True(career.RejoinCruise(cruise).Done);
        Assert.Equal(starting + 360, career.Company.Chest);
    }

    [Fact]
    public void A_guard_saves_a_merchant_from_a_real_ambush_while_under_way()
    {
        var (career, prize, _) = Prepare();
        var cruise = Dispatch(career, prize, CruiseTask.Guard);
        var attacker = career.State.Vessels.First(v => v.Trade == Trade.Pirate);
        var trader = career.State.Vessels.First(v => v.Trade == Trade.Merchant && v.Nation == Nation.England);
        career.State.Vessels.RemoveAll(v => v != attacker && v != trader);
        (attacker.Hull, attacker.Crew, attacker.Guns) = (.3, 1, 0);
        for (var day = 0; day < 10 && cruise.Repelled == 0; day++)
        {
            LayFar(attacker, cruise.Position, cruise.Port);
            LayFar(trader, cruise.Position, cruise.Port);
            attacker.Prey = trader.Id;
            career.Pass(1);
        }
        Assert.Equal(1, cruise.Repelled);
        Assert.Contains(trader, career.State.Vessels);
        Assert.Null(attacker.Prey);
        Assert.True(attacker.Hull < .3);
        Assert.True(prize.Hull < 1);
        Assert.Equal(0, career.Company.Grief);
        Until(career, () => cruise.Phase == CruisePhase.Waiting);
        Assert.True(career.RejoinCruise(cruise).Done);
    }

    [Fact]
    public void A_guard_visible_from_the_flagship_breaks_up_an_ambush()
    {
        var (career, prize, _) = Prepare();
        var cruise = Dispatch(career, prize, CruiseTask.Guard);
        var attacker = career.State.Vessels.First(v => v.Trade == Trade.Pirate);
        var trader = career.State.Vessels.First(v => v.Trade == Trade.Merchant && v.Nation == Nation.England);
        career.State.Vessels.RemoveAll(v => v != attacker && v != trader);
        Assert.True(career.LeavePort().Done);
        var at = GameData.Chart.Clear(new Vec2(0, 0));
        cruise.Position = at + new Vec2(0, -110);
        cruise.Way = GameData.Chart.RouteFrom(cruise.Position, cruise.Port);
        TrafficTests.Lay(career, attacker, at, new Vec2(150, 0), cruise.Port);
        TrafficTests.Lay(career, trader, at, new Vec2(150, 40), cruise.Port);
        attacker.Prey = trader.Id;
        var hunter = career.World.Find(attacker.Ship)!;
        var quarry = career.World.Find(trader.Ship)!;
        var guard = career.World.Find(prize.Ship)!;
        hunter.Fit(hull: .3, crew: 1, guns: 0);
        var limit = (int)((career.Rules.Data.Missions.TakeSeconds + 5) * World.TicksPerSecond);
        for (var i = 0; i < limit && cruise.Repelled == 0; i++)
        {
            career.Player.MoveTo(at, 0, 0);
            hunter.MoveTo(at + new Vec2(150, 0), 0, 0);
            quarry.MoveTo(at + new Vec2(150, 40), 0, 0);
            guard.MoveTo(cruise.Position, 0, 0);
            career.Step();
        }
        Assert.Equal(1, cruise.Repelled);
        Assert.Contains(trader, career.State.Vessels);
        Assert.Null(attacker.Prey);
        var captain = Assert.Single(career.World.Captains, c => c.Ship == hunter);
        Assert.Null(captain.Quarry);
        Assert.True(hunter.Hull < .3);
        Assert.True(guard.Hull < 1);
    }

    [Fact]
    public void Dividing_the_plunder_preserves_a_returning_ship_its_captain_and_its_fee()
    {
        var (career, prize, officer) = Prepare();
        var cruise = Dispatch(career, prize, CruiseTask.Trade);
        Until(career, () => cruise.Phase == CruisePhase.Homeward);
        var fee = cruise.Earnings;
        Assert.True(fee > 0);
        career.Company.Chest = 5000;
        Assert.True(career.Divide().Done);
        Assert.Equal(0, career.Company.Chest);
        Assert.Equal(2, career.FleetCount);
        Assert.Same(cruise, Assert.Single(career.State.Cruises));
        Assert.Same(prize, career.CommandOf(officer));
        var saved = career.Save();
        var loaded = Career.Load(career.Rules, saved, "after division");
        Assert.Equal(saved, loaded.Save());
        var returning = Assert.Single(loaded.State.Cruises);
        Until(loaded, () => returning.Phase == CruisePhase.Waiting);
        Assert.True(loaded.RejoinCruise(returning).Done);
        Assert.Equal(fee, loaded.Company.Chest);
        Assert.Same(returning.Prize, Assert.Single(loaded.State.Prizes));
    }

    private static void LayFar(Vessel vessel, Vec2 position, string port)
    {
        (vessel.Lying, vessel.To, vessel.Position) = (false, port, position);
        (vessel.Way, vessel.Along) = ([position, position + new Vec2(150, 0)], 0);
    }
}
