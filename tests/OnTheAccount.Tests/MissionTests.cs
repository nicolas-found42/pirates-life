using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

/// <summary>Work is about ships, shortages and losses that are really there, and it ends the way they do.</summary>
public class MissionTests
{
    /// <summary>Calls at one port after another until somebody has this kind of work.</summary>
    private static (Career Career, Mission Mission) Find(Errand kind, Func<Mission, bool>? like = null, int rank = 2)
    {
        for (ulong seed = 1; seed < 9; seed++)
        {
            var career = NationTests.Start(seed);
            if (kind == Errand.Rescue) career.Pass(200); // long enough for somebody to be lost
            foreach (var (port, town) in GameData.Rules.Data.Towns)
            {
                foreach (var crown in Career.Crowns)
                {
                    career.With(crown).Rank = crown == town.Nation ? rank : 0;
                    career.State.Standing[crown] = crown == town.Nation ? 30 : 0;
                }

                if (!NationTests.Call(career, port).Done) continue;
                if (career.Offers.FirstOrDefault(o => o.Kind == kind && career.CannotTake(o) is null && like?.Invoke(o) != false) is { } offer) return (career, offer);
            }
        }

        throw new InvalidOperationException($"nobody offers {kind}");
    }

    private static (Career Career, Mission Mission) Take(Errand kind, Func<Mission, bool>? like = null)
    {
        var (career, mission) = Find(kind, like);
        Assert.True(career.Accept(mission).Done);
        Assert.Contains(mission, career.Orders);
        return (career, mission);
    }

    /// <summary>Checks that keeping a promise is paid for in every way it should be.</summary>
    private static void Paid(Career career, Mission mission, Action collect)
    {
        var (chest, word, standing) = (career.Company.Chest, career.State.Renown.Word, mission.For == Nation.Pirates ? 0 : career.State.Standing[mission.For]);
        collect();
        Assert.DoesNotContain(career.State.Missions, m => m.Id == mission.Id);
        Assert.Equal(1, career.State.Deeds.Missions);
        Assert.InRange(career.Company.Chest - chest, mission.Pay * 0.35, mission.Pay * 1.01);
        Assert.True(career.State.Renown.Word > word);
        if (mission.For != Nation.Pirates) Assert.True(career.State.Standing[mission.For] > standing);
    }

    [Fact]
    public void Every_offer_is_about_something_that_is_really_there()
    {
        HashSet<Errand> kinds = [];
        Parallel.For(1, 4, seed =>
        {
            var career = NationTests.Start((ulong)seed);
            career.Pass(300);
            foreach (var (port, town) in GameData.Rules.Data.Towns)
            {
                if (Career.Crowns.Contains(town.Nation)) (career.With(town.Nation).Rank, career.State.Standing[town.Nation]) = (2, 30);
                if (!NationTests.Call(career, port).Done) continue;
                foreach (var offer in career.Offers)
                {
                    lock (kinds) kinds.Add(offer.Kind);
                    Assert.True(offer.Pay > 0 && offer.Days >= 20, offer.Title);
                    Assert.True(GameData.Chart.Places.ContainsKey(offer.To) || GameData.Chart.Marks.ContainsKey(offer.To), offer.To);
                    var ship = career.ShipOf(offer);
                    switch (offer.Kind)
                    {
                        case Errand.Escort: Assert.True(ship is { Lying: true } && ship.From == port && ship.Nation == town.Nation); break;
                        case Errand.Hunt: Assert.True(ship is { Lying: false } && ship.Trade != Trade.Merchant); break;
                        case Errand.Intercept: Assert.True(ship is { Lying: false } && ship.To == offer.To && career.AtWar(ship.Nation, offer.For)); break;
                        case Errand.Blockade: Assert.True(career.AtWar(offer.Against!.Value, offer.For)); break;
                        case Errand.Supply: Assert.True(career.State.Ports[offer.To].Stores[offer.Cargo!.Value] < GameData.Rules.Data.Towns[offer.To].Stores[offer.Cargo.Value].Usual * 0.56); break;
                        case Errand.Rescue: Assert.Contains(career.State.Castaways, c => c.Ship == offer.Ship && c.Place == offer.To); break;
                        case Errand.Freight: Assert.True(career.State.Ports[port].Stores[offer.Cargo!.Value] >= offer.Tons); break;
                        case Errand.Envoy: Assert.Equal(offer.To, career.Capital(GameData.Rules.Data.Towns[offer.To].Nation)); break;
                    }
                }
            }
        });
        Assert.Equal(Enum.GetValues<Errand>(), kinds.Order());
    }

    [Fact]
    public void Freight_is_paid_for_when_it_lands_and_missed_when_it_does_not()
    {
        foreach (var honest in (bool[])[true, false])
        {
            var (career, mission) = Take(Errand.Freight);
            Assert.True(career.Company.Cargo[mission.Cargo!.Value] >= mission.Tons);
            var word = career.State.Renown.Word;
            if (honest) Paid(career, mission, () => Assert.True(NationTests.Call(career, mission.To).Done));
            else
            {
                career.Company.Cargo[mission.Cargo.Value] = 0;
                NationTests.Call(career, mission.To);
                Assert.Equal(Progress.Failed, mission.State);
                Assert.True(career.State.Renown.Word < word - 5);
            }
        }
    }

    [Fact]
    public void A_town_that_is_short_gets_what_it_asked_for()
    {
        var (career, mission) = Take(Errand.Supply);
        NationTests.Call(career, mission.To);
        career.Company.Cargo[mission.Cargo!.Value] = mission.Tons - 1;
        Assert.False(career.Land(mission).Done);
        career.Company.Cargo[mission.Cargo.Value] = mission.Tons;
        var stock = career.Here!.Nation is var _ ? career.State.Ports[mission.To].Stores[mission.Cargo.Value] : 0;
        Paid(career, mission, () => Assert.True(career.Land(mission).Done));
        Assert.Equal(stock + mission.Tons, career.State.Ports[mission.To].Stores[mission.Cargo.Value], 3);
    }

    [Fact]
    public void A_white_flag_opens_a_port_that_would_not_have_you_and_brings_peace()
    {
        var (career, mission) = Take(Errand.Envoy, m => m.Decree is { War: false });
        var with = mission.Decree!.With;
        career.State.Standing[with] = -60;
        Assert.True(career.AtWar(mission.For, with));
        Assert.Null(career.Refusal(mission.To));
        Paid(career, mission, () => Assert.True(NationTests.Call(career, mission.To).Done));
        Assert.False(career.AtWar(mission.For, with));
        Assert.True(career.State.Standing[with] > -60);
    }

    [Theory, InlineData(Errand.Hunt), InlineData(Errand.Intercept)]
    public void Taking_the_ship_you_were_sent_for_is_lawful_and_paid(Errand kind)
    {
        var (career, mission) = Take(kind, m => m.For != Nation.Pirates);
        NationTests.Take(career, career.ShipOf(mission)!);
        Assert.Equal(Progress.Done, mission.State);
        Paid(career, mission, () => Assert.True(NationTests.Call(career, mission.From).Done));
    }

    [Fact]
    public void A_ship_you_were_to_stop_can_get_in_first()
    {
        var (career, mission) = Take(Errand.Intercept);
        for (var i = 0; i < 400 && mission.State == Progress.Taken; i++) career.Pass(1);
        Assert.Equal(Progress.Failed, mission.State);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void An_interception_offer_expires_when_the_ship_puts_in(bool shelter)
    {
        var (career, offer) = Find(Errand.Intercept);
        var ship = career.ShipOf(offer)!;
        var word = career.State.Renown.Word;
        if (shelter)
        {
            ship.Dispatch = new Dispatch(offer.To, Consignment.Governor, null);
            ship.To = offer.From;
            Assert.False(career.Accept(offer).Done);
        }
        ship.Way = [GameData.Chart.Places[ship.To]];
        career.Pass(.5);
        Assert.True(ship.Lying);
        Assert.DoesNotContain(offer, career.Offers);
        Assert.DoesNotContain(offer, career.State.Missions);
        Assert.False(career.Accept(offer).Done);
        Assert.Equal(word, career.State.Renown.Word);

        // The same courier can sail for the same port again.
        if (shelter)
        {
            career.Pass(3);
            Assert.False(ship.Lying);
            Assert.Equal(offer.To, ship.To);
            Assert.False(career.Accept(offer).Done);
        }
        var loaded = Career.Load(GameData.Rules, career.Save(), "In port");
        Assert.DoesNotContain(loaded.Offers, m => m.Id == offer.Id);
        Assert.Empty(loaded.Orders);
    }

    [Fact]
    public void Nobody_offers_an_interception_after_the_ship_is_lost()
    {
        var (career, offer) = Find(Errand.Intercept);
        career.Lose(career.ShipOf(offer)!);
        Assert.DoesNotContain(offer, career.Offers);
        Assert.DoesNotContain(offer, career.State.Missions);
        Assert.False(career.Accept(offer).Done);
    }

    [Theory, InlineData(Errand.Hunt), InlineData(Errand.Intercept)]
    public void Surrender_finishes_a_hunt_but_an_interception_needs_the_ship_stopped(Errand kind)
    {
        var (career, mission) = Take(kind, m => m.For != Nation.Pirates);
        var ship = career.ShipOf(mission)!;
        NationTests.Take(career, ship, PrizeFate.LetGo);
        if (kind == Errand.Intercept)
        {
            Assert.Equal(Progress.Taken, mission.State);
            NationTests.Take(career, ship, PrizeFate.Sink);
        }
        Assert.Equal(Progress.Done, mission.State);
        Paid(career, mission, () => Assert.True(NationTests.Call(career, mission.From).Done));
    }

    [Theory, InlineData(Consignment.Governor), InlineData(Consignment.Peace)]
    public void A_courier_you_let_go_can_still_deliver_and_cost_you_the_interception(Consignment purpose)
    {
        var (career, mission) = Take(Errand.Intercept, m => m.For != Nation.Pirates);
        var ship = career.ShipOf(mission)!;
        career.State.Vessels.RemoveAll(v => v != ship);
        var port = career.State.Ports[mission.To];
        var governor = port.Governor;
        var sovereign = career.RulerOf(mission.To);
        var peace = new Decree(sovereign, Career.Crowns.First(c => career.AtWar(sovereign, c)), War: false);
        ship.Dispatch = new Dispatch(mission.To, purpose, null, purpose == Consignment.Peace ? peace : null);
        Assert.True(career.AtWar(peace.By, peace.With));
        career.LeavePort();
        TrafficTests.Lay(career, ship, new Vec2(-900, 0), new Vec2(120, 0), mission.To);
        var hull = career.World.Find(ship.Ship)!;
        career.Take(hull);
        Assert.True(career.DecidePrize(PrizeFate.LetGo).Done);
        Assert.Equal(Progress.Taken, mission.State);
        Assert.Equal(purpose, ship.Dispatch!.Purpose);

        hull.MoveTo(GameData.Chart.Places[mission.To], 90, 0);
        Assert.True(NationTests.Call(career, mission.From).Done);
        if (purpose == Consignment.Governor) Assert.NotEqual(governor, port.Governor);
        else Assert.False(career.AtWar(peace.By, peace.With));
        Assert.Equal(Progress.Failed, mission.State);
        Assert.Equal(0, career.State.Deeds.Missions);
    }

    [Fact]
    public void A_blockade_shuts_a_port_and_takes_time()
    {
        var (career, mission) = Take(Errand.Blockade);
        var enemy = mission.Against!.Value;
        career.State.Standing[enemy] = 0;
        career.LeavePort();
        var off = GameData.Chart.Map.Harbours[mission.To].Anchorage();
        var landed = career.State.Ports[mission.To].Landings.Values.Select(l => l.Day).DefaultIfEmpty(0).Max();
        for (var i = 0; i < 30 * 150 && mission.State == Progress.Taken; i++)
        {
            if (i % 30 == 0) career.Player.MoveTo(off, 0, 0);
            career.Step();
        }

        Assert.Equal(Progress.Done, mission.State);
        Assert.True(career.State.Standing[enemy] < -4);
        Assert.True(career.State.Ports[mission.To].Heat > 0);
        Assert.InRange(career.State.Ports[mission.To].Landings.Values.Select(l => l.Day).DefaultIfEmpty(0).Max(), 0, Math.Max(landed, mission.Until - mission.Days + 2));
        Paid(career, mission, () => Assert.True(NationTests.Call(career, mission.From).Done));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void An_escort_must_guard_the_crossing_and_see_the_convoy_in(bool guards, bool meets)
    {
        var (career, mission) = Take(Errand.Escort, m => m.Decree is null && m.For != Nation.Kalinago);
        var ship = career.ShipOf(mission)!;
        career.Pass(5);
        Assert.True(ship.Lying, "she waits while you are in port");
        career.LeavePort();
        Assert.False(ship.Lying);
        Assert.Equal(mission.To, ship.To);
        Assert.True((ship.Position - career.Player.Position).Length > 40, "the hulls must not overlap");
        var raiders = career.State.Vessels.Where(v => v.Prey == ship.Id).ToArray();
        Assert.All(raiders, r => Assert.True(career.AtWar(r.Nation, ship.Nation) && r.To == mission.To));

        // Isolate the escort's pay from the outcome of an ambush.
        GameData.RemoveTraffic(career, v => v.Prey == ship.Id);
        var goal = GameData.Chart.Map.Harbours[mission.To].Anchorage();
        var away = GameData.Chart.Places.MaxBy(place => (place.Value - goal).Length).Value;
        var reloaded = false;
        for (var i = 0; i < 160 * 150 && mission.State == Progress.Taken && career.State.Missions.Contains(mission); i++)
        {
            if (i % 15 == 0)
            {
                var position = ship.Ship < 0 ? ship.Position : career.World.Find(ship.Ship)!.Position;
                var follow = guards && (meets || (position - goal).Length > 150);
                career.Player.MoveTo(follow ? position + new Vec2(0, 80) : meets ? goal : away, 0, 0);
            }
            if (i == 120)
            {
                Assert.True(mission.Sailed > 0);
                Assert.Equal(guards ? mission.Sailed : 0, mission.Guarded);
                var save = career.Save();
                career = Career.Load(GameData.Rules, save, "In convoy");
                Assert.Equal(save, career.Save());
                mission = career.Orders.Single();
                ship = career.ShipOf(mission)!;
                Assert.Contains(guards ? "in range" : "out of range", career.Standing(mission));
                reloaded = true;
            }
            career.Step();
        }

        Assert.True(reloaded);
        var settled = career.State.Missions.Single(m => m.Id == mission.Id);
        Assert.Equal(Progress.Done, settled.State);
        var share = guards && meets ? 1 : GameData.Rules.Data.Missions.WithoutYou;
        Assert.Equal(Math.Round(mission.Pay * share), settled.Pay);
        Assert.Equal(mission.Standing * share, settled.Standing);
        Assert.True(settled.Sailed > 0);
        Assert.Equal(mission.Guarded, settled.Guarded);
        Assert.Contains($"{settled.Pay:0} pesos", settled.EscortOutcome);
        if (share < 1) Assert.Contains($"{share:P0} credit", settled.EscortOutcome);
        Assert.Contains(career.Log, l => l.Text.EndsWith($"will pay you {settled.Pay:0} pesos."));
        Paid(career, settled, () => Assert.True(NationTests.Call(career, mission.From).Done));
    }

    [Fact]
    public void Ambushers_take_a_convoy_nobody_defends_and_let_her_go_when_they_are_beaten()
    {
        var lost = 0;
        for (ulong seed = 1; seed <= 3; seed++)
        {
            var (career, mission) = Take(Errand.Escort, m => m.Decree is null);
            for (var i = 0ul; i < seed; i++) career.Roll();
            var ship = career.ShipOf(mission)!;
            career.LeavePort();
            var raiders = career.State.Vessels.Where(v => v.Prey == ship.Id).ToArray();
            if (raiders.Length == 0) continue;
            career.Lose(ship);
            Assert.Equal(Progress.Failed, mission.State);
            Assert.DoesNotContain(career.State.Vessels, v => v.Prey == ship.Id);
            lost++;
        }

        Assert.True(lost > 0, "nobody lay in wait");
    }

    // Names can be reused by later ships. A rescue is for a particular group, at one beach.
    private static bool PromisedCrew(Castaways crew, Mission mission) =>
        crew.Ship == mission.Ship && crew.Day == mission.SpotDay && crew.Place == mission.To &&
        crew.Nation == mission.For && crew.People == mission.Tons;

    [Fact]
    public void Castaways_come_off_the_beach_and_home()
    {
        var (career, mission) = Take(Errand.Rescue);
        career.LeavePort();
        for (var i = 0; i < 200 && mission.Along == 0; i++)
        {
            career.Player.MoveTo(mission.Spot!.Value, 0, 0);
            career.Step();
        }

        Assert.Equal(1, mission.Along);
        Assert.DoesNotContain(career.State.Castaways, c => PromisedCrew(c, mission));
        Paid(career, mission, () => Assert.True(NationTests.Call(career, mission.From).Done));
    }

    [Theory, InlineData(true), InlineData(false)]
    public void Rescue_offers_need_the_original_survivors_to_still_be_ashore(bool expired)
    {
        var (career, offer) = Find(Errand.Rescue);
        if (expired) career.Pass(offer.SpotDay + career.Rules.Data.Missions.CastawayDays - career.Day);
        else career.State.Castaways.RemoveAll(c => PromisedCrew(c, offer));

        Assert.DoesNotContain(offer, career.Offers);
        Assert.False(career.Accept(offer).Done);
        var loaded = Career.Load(GameData.Rules, career.Save(), "Waiting in port");
        Assert.DoesNotContain(loaded.Offers, m => m.Id == offer.Id);
        Assert.Empty(loaded.Orders);
    }

    [Theory, InlineData(true), InlineData(false)]
    public void A_late_promise_cannot_extend_survival_but_those_aboard_can_still_get_home(bool inTime)
    {
        var (career, offer) = Find(Errand.Rescue);
        var expiry = offer.SpotDay + career.Rules.Data.Missions.CastawayDays;
        career.Pass(expiry - career.Day - 6);
        Assert.True(career.Accept(offer).Done);
        career = Career.Load(GameData.Rules, career.Save(), "Six days left");
        var mission = Assert.Single(career.Orders);
        career.Pass(inTime ? 5 : 7);
        career.LeavePort();
        career.Player.MoveTo(mission.Spot!.Value, 0, 0);
        career.State.UntilLooked = 0;
        career.Step();
        if (inTime)
        {
            Assert.Equal(1, mission.Along);
            Paid(career, mission, () => Assert.True(NationTests.Call(career, mission.From).Done));
            Assert.True(career.Day > expiry);
        }
        else
        {
            Assert.Equal(0, mission.Along);
            Assert.Equal(Progress.Failed, mission.State);
            Assert.True(NationTests.Call(career, mission.From).Done);
            Assert.Equal(0, career.State.Deeds.Missions);
        }
    }

    [Theory, InlineData(true), InlineData(false)]
    public void The_boat_checks_the_wreck_and_the_time_even_between_daily_updates(bool expired)
    {
        var (career, mission) = Take(Errand.Rescue);
        var groups = career.State.Castaways;
        var lost = groups.Single(c => PromisedCrew(c, mission));
        // Another wreck with the same name cannot supply the people we promised to find.
        groups.Remove(lost);
        groups.Add(lost with { Day = career.Day });
        if (expired)
        {
            mission.SpotDay = career.Day + .25 - career.Rules.Data.Missions.CastawayDays;
            groups.Add(lost with { Day = mission.SpotDay });
            career.Pass(.5);
        }
        career.LeavePort();
        career.Player.MoveTo(mission.Spot!.Value, 0, 0);
        career.State.UntilLooked = 0;
        career.Step();
        Assert.Equal(0, mission.Along);
        Assert.Equal(Progress.Failed, mission.State);
        Assert.Contains(groups, c => c.Ship == mission.Ship && c.Day != mission.SpotDay);
    }

    [Fact]
    public void Another_wreck_cannot_push_an_accepted_rescue_off_the_list()
    {
        var (career, mission) = Take(Errand.Rescue);
        var groups = career.State.Castaways;
        groups.RemoveAll(c => !PromisedCrew(c, mission));
        var promised = Assert.Single(groups);
        while (groups.Count < 30) groups.Add(promised with { Ship = $"Other {groups.Count}", Day = career.Day });

        var ship = career.State.Vessels.First(v => v.Nation == Nation.Spain && v.Trade == Trade.Merchant);
        career.LeavePort();
        TrafficTests.Lay(career, ship, new Vec2(-900, 0), new Vec2(120, 0));
        career.World.Find(ship.Ship)!.Fit(hull: 0);
        career.Step(new Command.CutClock(true), new Command.Engage(ship.Ship, false));

        Assert.Equal(30, groups.Count);
        Assert.Contains(groups, c => c.Ship == ship.Name);
        Assert.Contains(promised, groups);
    }

    [Fact]
    public void Promises_run_out_can_be_given_up_and_have_a_limit()
    {
        var (career, mission) = Take(Errand.Supply);
        var standing = mission.For == Nation.Pirates ? 0 : career.State.Standing[mission.For];
        career.Pass(mission.Days + 2);
        Assert.Equal(Progress.Failed, mission.State);
        var (other, given) = Take(Errand.Freight);
        var word = other.State.Renown.Word;
        Assert.True(other.Abandon(given).Done);
        Assert.False(other.Abandon(given).Done);
        Assert.True(other.State.Renown.Word < word);

        // Three promises are as many as anybody can keep.
        for (var i = 0; i < 3; i++)
            other.State.Missions.Add(new Mission { Id = 9000 + i, Kind = Errand.Envoy, Giver = Giver.Governor, For = Nation.England, From = "portRoyal", To = "havana", Title = "Carry a letter", Story = "", Pay = 1, Standing = 1, Days = 20, Until = 99999, State = Progress.Taken });
        var (_, spare) = Find(Errand.Supply);
        other.State.Missions.Add(spare);
        NationTests.Call(other, given.From);
        Assert.All(other.Offers, o => Assert.Contains("promises to keep", other.CannotTake(o)));
        Assert.NotEmpty(other.Offers);
    }

    /// <summary>An enemy of a ship who could wait for her.</summary>
    private static Vessel Enemy(Career career, Vessel of) =>
        career.State.Vessels.First(v => v.Trade != Trade.Merchant && v.Ship < 0 && v.Id != of.Id && career.AtWar(v.Nation, of.Nation));

    [Fact]
    public void An_ambusher_who_was_there_first_can_take_the_convoy_in_plain_sight()
    {
        var (career, mission) = Take(Errand.Escort, m => m.Decree is null);
        var ship = career.ShipOf(mission)!;
        career.LeavePort();
        var raider = Enemy(career, ship);
        career.State.Vessels.RemoveAll(v => v != ship && v != raider);
        raider.Prey = ship.Id;
        // The convoy may already be within sight of the ambush site on its new route.
        // Hold her in harbour until the raider is actually on the water.
        ship.Lying = true;
        var at = new Vec2(-900, 0);
        TrafficTests.Lay(career, raider, at, new Vec2(200, 0), mission.To);
        TrafficTests.Lay(career, ship, at, new Vec2(200, 30), mission.To);
        Assert.True(raider.Ship < ship.Ship);
        for (var i = 0; i < 60 * World.TicksPerSecond && mission.State == Progress.Taken; i++)
        {
            career.World.Find(ship.Ship)!.MoveTo(career.World.Find(raider.Ship)!.Position + new Vec2(0, 30), 90, 2);
            career.Step();
        }

        Assert.Equal(Progress.Failed, mission.State);
        Assert.DoesNotContain(ship, career.State.Vessels);
    }

    [Fact]
    public void An_enemy_lying_in_the_port_she_is_bound_for_is_left_there()
    {
        var (career, mission) = Take(Errand.Escort);
        var enemy = Enemy(career, career.ShipOf(mission)!);
        career.State.Vessels.RemoveAll(v => v.Trade != Trade.Merchant && v != enemy && v.Id != mission.Vessel);
        (enemy.Lying, enemy.From, enemy.To, enemy.Dispatch, enemy.Hunting) = (true, mission.To, mission.To, null, false);
        enemy.Position = GameData.Chart.Places[mission.To];
        career.LeavePort();
        Assert.Null(enemy.Prey);
        Assert.True(enemy.Lying);
    }

    [Fact]
    public void A_mostly_guarded_escort_pays_the_same_from_a_reload_at_the_harbour_approach()
    {
        var (career, mission) = Take(Errand.Escort, offer => offer.Decree is null && offer.For != Nation.Kalinago);
        career.LeavePort();
        var ship = career.ShipOf(mission)!;
        GameData.RemoveTraffic(career, vessel => vessel.Prey == ship.Id);
        var remaining = 0.0;
        for (var i = 1; i < ship.Way.Length; i++) remaining += (ship.Way[i] - ship.Way[i - 1]).Length;
        ship.Along = remaining - 1;
        ship.Position = career.Rules.Chart.Aim(ship.To);
        career.Player.MoveTo(ship.Position, 0, 0);
        mission.Sailed = 1000;
        mission.Guarded = 850;

        var resumed = Career.Load(career.Rules, career.Save(), "Before arrival");
        var late = Career.Load(career.Rules, career.Save(), "Too late");
        var overdue = Assert.Single(late.Orders);
        overdue.Until = late.Day + .01;
        career.Pass(.2);
        resumed.Pass(.2);
        late.Pass(.2);
        var originalResult = Assert.Single(career.State.Missions, order => order.Id == mission.Id);
        var resumedResult = Assert.Single(resumed.State.Missions, order => order.Id == mission.Id);
        var lateResult = Assert.Single(late.State.Missions, order => order.Id == mission.Id);
        Assert.Equal(Progress.Done, originalResult.State);
        Assert.Equal((mission.Pay, mission.Standing, originalResult.EscortOutcome),
            (resumedResult.Pay, resumedResult.Standing, resumedResult.EscortOutcome));
        Assert.Equal(Progress.Failed, lateResult.State);
        Assert.Contains(late.Log, entry => entry.Text.Contains("arrived after the deadline"));
    }

    [Fact]
    public void An_accepted_diplomatic_escort_loads_its_named_dispatch_only_at_departure()
    {
        var (career, order) = Find(Errand.Escort, offer => offer.Decree is not null);
        var terms = Assert.IsType<Decree>(order.Decree);
        var saved = career.Save();
        var skipped = Career.Load(career.Rules, saved, "Let the offer go");
        var lost = Career.Load(career.Rules, saved, "Dispatch lost");
        Assert.True(skipped.LeavePort().Done);
        Assert.DoesNotContain(skipped.Orders, offer => offer.Id == order.Id);
        Assert.DoesNotContain(skipped.State.Vessels, vessel => vessel.Dispatch?.Decree == terms);

        foreach (var attempt in new[] { career, lost })
        {
            var offer = Assert.Single(attempt.Offers, candidate => candidate.Id == order.Id);
            Assert.True(attempt.Accept(offer).Done);
            Assert.Null(attempt.ShipOf(offer)!.Dispatch);
            Assert.True(attempt.LeavePort().Done);
            var courier = attempt.ShipOf(offer)!;
            Assert.Equal((order.Ship, order.To, terms), (courier.Name, courier.To, courier.Dispatch!.Decree));
            Assert.Contains(attempt.Log, line => line.Text.Contains(order.Ship) && line.Text.Contains("accepted escort"));
            Assert.NotEqual(terms.War, attempt.AtWar(terms.By, terms.With));
            if (attempt == lost) attempt.Lose(courier);
            else
            {
                var end = 0.0;
                for (var i = 1; i < courier.Way.Length; i++) end += (courier.Way[i] - courier.Way[i - 1]).Length;
                courier.Along = end + 100;
                attempt.Pass(.2);
            }
        }
        Assert.Equal(terms.War, career.AtWar(terms.By, terms.With));
        Assert.NotEqual(terms.War, lost.AtWar(terms.By, terms.With));
        Assert.Equal(Progress.Failed, lost.State.Missions.Single(offer => offer.Id == order.Id).State);
    }

    [Fact]
    public void A_convoy_loads_the_same_cargo_after_the_career_is_loaded()
    {
        var sailed = 0;
        Parallel.For(1, 5, seed =>
        {
            var career = NationTests.Start((ulong)seed);
            career.Pass(60);
            foreach (var port in GameData.Rules.Data.Towns.Keys)
            {
                if (!NationTests.Call(career, port).Done) continue;
                career.State.Missions.RemoveAll(m => m.State == Progress.Taken);
                if (career.Offers.FirstOrDefault(o => o.Kind == Errand.Escort && career.CannotTake(o) is null) is not { } offer) continue;
                Assert.True(career.Accept(offer).Done);
                var loaded = Career.Load(GameData.Rules, career.Save(), "In port");
                career.LeavePort();
                loaded.LeavePort();
                Assert.Equal(career.Save(), loaded.Save());
                Interlocked.Increment(ref sailed);
            }
        });
        Assert.True(sailed > 5, $"only {sailed} convoys");
    }

    [Fact]
    public void Nobody_thanks_you_for_bringing_a_town_its_own_goods()
    {
        var (career, mission) = Take(Errand.Supply, m => m.To == m.From && m.Tons < 20);
        var good = mission.Cargo!.Value;
        career.Company.Chest = 100_000;
        career.Company.Cargo[good] = mission.Tons - 3;
        Assert.True(career.Buy(good, 3).Done);
        Assert.True(career.Company.Cargo[good] >= mission.Tons);
        Assert.Contains("own store", career.CannotLand(mission));

        // Some from anywhere else makes up for it, and so does putting it back.
        Assert.True(career.Sell(good, 3).Done);
        career.Company.Cargo[good] = mission.Tons;
        Assert.Null(career.CannotLand(mission));

        // And a shortage you caused isn't advertised.
        career.Abandon(mission);
        for (var i = 0; i < 4; i++)
        {
            Assert.True(NationTests.Call(career, mission.To).Done);
            Assert.DoesNotContain(career.Offers, o => o.Kind == Errand.Supply && o.To == mission.To && o.Cargo == good);
        }
    }

    [Fact]
    public void Robbing_the_ship_in_your_care_breaks_the_promise_even_if_you_let_her_go()
    {
        var (career, mission) = Take(Errand.Escort, m => m.Decree is null);
        var word = career.State.Renown.Word;
        NationTests.Take(career, career.ShipOf(mission)!, PrizeFate.LetGo);
        Assert.Equal(Progress.Failed, mission.State);
        Assert.True(career.State.Renown.Word < word - 5);
    }

    [Theory, InlineData(Errand.Hunt), InlineData(Errand.Intercept)]
    public void A_pardon_binds_you_even_against_a_ship_another_crown_sent_you_for(Errand kind)
    {
        var (career, mission) = Take(kind, m => m.For != Nation.Pirates && m.Against is { } target && Career.Crowns.Contains(target));
        var ship = career.ShipOf(mission)!;
        var nation = ship.Nation;
        career.State.Standing[nation] = -70;
        Assert.True(NationTests.Call(career, "tortuga").Done);
        Assert.True(career.AcceptPardon(nation).Done);
        Assert.Same(mission, career.Concerning(ship));
        var warning = career.Licence(ship);
        var service = career.With(nation);
        var (next, word, standing) = (service.NextPardon, career.State.Renown.Word, career.State.Standing[nation]);

        NationTests.Take(career, ship);

        Assert.Equal(0, service.PardonUntil);
        Assert.Equal(next, service.NextPardon);
        Assert.Equal(word - career.Rules.Data.Renown.PardonBroken, career.State.Renown.Word);
        var raid = career.Rules.Data.Standing.Attack + career.Rules.Data.Standing.Capture;
        Assert.Equal(standing - raid - career.Rules.Data.Amends.Broken, career.State.Standing[nation]);
        Assert.Equal(raid, service.Lawful);
        Assert.Contains("promised", warning);
        Assert.Equal(Progress.Done, mission.State);
    }

    [Fact]
    public void Pirates_cannot_release_you_from_a_pardon()
    {
        var (career, mission) = Take(Errand.Intercept, m => m.For == Nation.Pirates);
        var victim = mission.Against!.Value;
        career.With(victim).PardonUntil = career.Day + 300;
        var (word, standing) = (career.State.Renown.Word, career.State.Standing[victim]);
        NationTests.Take(career, career.ShipOf(mission)!);
        Assert.Equal(0, career.With(victim).PardonUntil);
        Assert.True(career.State.Renown.Word < word - 10);
        Assert.True(career.State.Standing[victim] < standing - 30);

        // Nor does anybody ask you to break one.
        career.With(victim).PardonUntil = double.MaxValue;
        foreach (var port in GameData.Rules.Data.Towns.Keys)
            if (NationTests.Call(career, port).Done) Assert.DoesNotContain(career.Offers, o => o.Against == victim && o.Kind is Errand.Hunt or Errand.Intercept or Errand.Blockade);
    }

    [Fact]
    public void A_port_under_blockade_sends_for_help_and_nothing_leaves_it()
    {
        var (career, mission) = Take(Errand.Blockade);
        var enemy = mission.Against!.Value;
        career.State.Standing[enemy] = 10;
        career.State.Peace = 0;
        career.LeavePort();
        var off = GameData.Chart.Map.Harbours[mission.To].Anchorage();
        Vessel[] inside = [];
        var helped = false;
        for (var i = 0; i < 30 * 150 && mission.State == Progress.Taken && career.World.Engagement is null; i++)
        {
            if (i % 30 == 0) career.Player.MoveTo(off, 0, 0);
            career.Step();
            if (mission.Along == 1 && inside.Length == 0) inside = [.. career.State.Vessels.Where(v => v.Lying && v.From == mission.To)];
            if (mission.Along > 0) Assert.All(inside, v => Assert.True(v.Lying || mission.State != Progress.Taken, $"the {v.Name} got out"));
            if (mission.Along >= 3) helped |= career.State.Vessels.Any(v => v.Nation == enemy && v.Hunting && v.To == mission.To);
        }

        Assert.True(mission.Along >= 3);
        Assert.True(helped, "nobody is on the way");
        career.Player.MoveTo(GameData.Chart.Places["curacao"], 0, 0);
        career.World.EndEngagement();
        career.Abandon(mission);
        for (var i = 0; i < 2 * 150; i++) career.Step();
        Assert.DoesNotContain(career.State.Vessels, v => v.Nation == enemy && v.Hunting);
    }

    [Fact]
    public void Selling_a_towns_own_goods_elsewhere_clears_the_way_for_an_honest_cargo()
    {
        var (career, mission) = Take(Errand.Supply, m => m.To == m.From && m.Tons < 20 && m.Cargo != Good.Provisions);
        var good = mission.Cargo!.Value;
        career.Company.Chest = 100_000;
        Assert.True(career.Buy(good, 4).Done);
        var bought = mission.Drawn;
        Assert.True(bought > 0);
        var other = GameData.Rules.Data.Towns.Keys.First(t => t != mission.To && NationTests.Call(career, t).Done);
        career.State.Ports[other].Purse = 100_000;
        Assert.True(career.Sell(good, bought).Done);
        Assert.Equal(0, mission.Drawn);
        career.Company.Cargo[good] = mission.Tons;
        Assert.True(NationTests.Call(career, mission.To).Done);
        Assert.True(career.Land(mission).Done);
    }

    [Fact]
    public void Freight_that_you_have_bought_up_cannot_be_sent()
    {
        var (career, mission) = Find(Errand.Freight);
        var (good, port) = (mission.Cargo!.Value, career.State.Ports[mission.From]);
        var stock = port.Stores[good];
        port.Stores[good] = mission.Tons - 1;
        Assert.Contains("hasn't that much", career.CannotTake(mission));
        Assert.False(career.Accept(mission).Done);
        Assert.Equal(mission.Tons - 1, port.Stores[good]);
        port.Stores[good] = stock;
        Assert.True(career.Accept(mission).Done);
    }
}
