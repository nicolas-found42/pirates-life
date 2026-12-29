using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

/// <summary>Wars that arrive by ship, ranks and what they bring, and the ways back from being hunted.</summary>
public class NationTests
{
    private static ServiceTuning Service => GameData.Rules.Data.Service;

    internal static Career Start(ulong seed = 7)
    {
        var career = new Career(GameData.Rules, seed);
        career.State.Peace = double.MaxValue;
        return career;
    }

    /// <summary>Sails straight into a harbour, whatever the distance.</summary>
    internal static Reply Call(Career career, string port)
    {
        if (career.State.InPort is not null) career.LeavePort();
        career.Player.MoveTo(GameData.Chart.Places[port], 0, 0);
        return career.EnterPort();
    }

    private static Career Serving(Nation nation, int rank, ulong seed = 7)
    {
        var career = Start(seed);
        career.With(nation).Rank = rank;
        career.State.Standing[nation] = Service.Ranks[rank - 1].Standing;
        return career;
    }

    [Fact]
    public void The_first_war_sets_France_against_the_other_three()
    {
        var career = Start();
        foreach (var other in (Nation[])[Nation.England, Nation.Spain, Nation.Netherlands]) Assert.True(career.AtWar(Nation.France, other));
        Assert.True(career.Allied(Nation.England, Nation.Spain));
        Assert.False(career.AtWar(Nation.England, Nation.Netherlands));
        Assert.True(career.AtWar(Nation.Pirates, Nation.Spain));
        Assert.False(career.AtWar(Nation.Kalinago, Nation.Spain));
    }

    [Fact]
    public void A_peace_made_in_Europe_waits_for_the_ship_that_carries_it()
    {
        var order = GameData.Rules.Data.Diplomacy.History.Single(act =>
            act.Date == new DateOnly(1697, 9, 20) && act.By == Nation.England && act.With == Nation.France && !act.War);
        var career = WithHistory(order);
        career.Pass(order.Date.DayNumber - career.Date.DayNumber - 1);
        var couriers = ReadyRoyalCouriers(career, 2);

        Assert.True(career.AtWar(Nation.England, Nation.France));
        Assert.Null(RoyalPeaceCourier(career));
        career.Pass(1);
        Assert.Equal(order.Date, career.Date);
        Assert.True(career.AtWar(Nation.England, Nation.France), "nobody here can know yet");
        var courier = Assert.IsType<Vessel>(RoyalPeaceCourier(career));
        Assert.Same(couriers[0], courier);
        Assert.Equal(career.Capital(Nation.England), courier.To);
        Assert.Equal("peace terms", career.Purpose(courier));

        // Lose her, and the war goes on until they write again.
        career.Lose(courier);
        career.Pass(20);
        Assert.True(career.AtWar(Nation.England, Nation.France));
        Assert.Null(RoyalPeaceCourier(career));
        var replacement = AwaitRoyalPeaceCourier(career, 1);
        Assert.Same(couriers[1], replacement);
        FinishRoyalVoyage(career, replacement);
    }

    [Fact]
    public void Repeated_interceptions_keep_a_royal_peace_from_taking_effect()
    {
        var signed = new DateOnly(1690, 3, 2);
        var career = WithHistory(new CrownAct { Date = signed, By = Nation.England, With = Nation.France, War = false });
        ReadyRoyalCouriers(career, 5);

        for (var attempt = 0; attempt < 4; attempt++)
        {
            var intercepted = AwaitRoyalPeaceCourier(career, attempt);
            career.Lose(intercepted, byPlayer: true);
        }

        // The written order and retry survive a save between voyages.
        career = Career.Load(career.Rules, career.Save(), "waiting for peace");
        FinishRoyalVoyage(career, AwaitRoyalPeaceCourier(career, 4));
    }

    private static Vessel? RoyalPeaceCourier(Career career) => career.State.Vessels.Find(v => v is
        { Lying: false, Dispatch.Decree: { By: Nation.England, With: Nation.France, War: false, Local: 0 } });

    private static Vessel AwaitRoyalPeaceCourier(Career career, int losses)
    {
        var daysToRetry = Math.Ceiling(career.Rules.Data.Diplomacy.RetryDays * 1.4) + 2;
        for (var days = 0; days < daysToRetry && RoyalPeaceCourier(career) is null && career.AtWar(Nation.England, Nation.France); days++)
            career.Pass(1);
        Assert.True(career.AtWar(Nation.England, Nation.France), $"No courier arrived after {losses} interceptions.");
        var courier = Assert.IsType<Vessel>(RoyalPeaceCourier(career));
        Assert.Equal(losses, courier.Dispatch!.Decree!.Lost);
        Assert.Equal(career.Capital(Nation.England), courier.To);
        return courier;
    }

    private static Vessel[] ReadyRoyalCouriers(Career career, int count)
    {
        // Reserve real English warships at the passage so departures do not depend on traffic.
        var fleet = career.State.Vessels.Where(v => v.Trade == Trade.Warship && v.Nation == Nation.England).Take(count).ToArray();
        Assert.Equal(count, fleet.Length);
        career.State.Missions.Clear();
        career.State.Rivals.Clear();
        career.State.RivalChronicle.Clear();
        career.State.Replacements.Clear();
        career.State.Vessels.RemoveAll(v => !fleet.Contains(v));
        var passage = career.Rules.Chart.Map.Passages.Keys.First();
        foreach (var courier in fleet)
        {
            (courier.Lying, courier.Hunting, courier.Dispatch, courier.Prey) = (true, false, null, null);
            (courier.From, courier.To, courier.Position, courier.SailsOn) = (passage, passage, career.Rules.Chart.Places[passage], double.MaxValue);
            (courier.Way, courier.Along) = ([], 0);
        }
        return fleet;
    }

    private static void FinishRoyalVoyage(Career career, Vessel courier)
    {
        // Move to the end of the charted route and let normal traffic process the arrival.
        courier.Along = courier.Way.Zip(courier.Way.Skip(1), (a, b) => (b - a).Length).Sum();
        courier.Position = courier.Way[^1];
        Assert.True(career.AtWar(Nation.England, Nation.France));
        career.Pass(.5);
        Assert.True(courier.Lying);
        Assert.Equal(career.Capital(Nation.England), courier.From);
        Assert.False(career.AtWar(Nation.England, Nation.France));
    }

    [Theory, InlineData(false), InlineData(true)]
    public void New_royal_orders_retire_even_older_orders_already_at_sea(bool fromOldSave)
    {
        var signed = new DateOnly(1690, 3, 2);
        var career = WithHistory(
            new CrownAct { Date = signed, By = Nation.England, With = Nation.France, War = false },
            new CrownAct { Date = signed.AddDays(1), By = Nation.France, With = Nation.England, War = true });
        var former = StageCourier(career, Nation.England);
        var latter = StageCourier(career, Nation.France);
        career.Pass(1);
        var obsolete = Assert.IsType<Decree>(former.Dispatch?.Decree);
        var report = career.Knows("portRoyal");
        var retired = former.Dispatch! with { Letter = report };
        former.Dispatch = retired;
        var destination = former.To;
        var delayed = new Unsent(career.Day + 200, obsolete with { Lost = 1 });
        var local = new Unsent(career.Day + 200, obsolete with { Local = 180 });
        career.State.Decrees.AddRange([delayed, local]);

        career.Pass(1);
        if (fromOldSave)
        {
            // Before supersession, both copies of the older orders remained in this save.
            former.Dispatch = retired;
            if (!career.State.Decrees.Contains(delayed)) career.State.Decrees.Add(delayed);
            career = Career.Load(career.Rules, career.Save(), "old orders on an old chart");
            former = career.State.Vessels.Single(v => v.Id == former.Id);
            latter = career.State.Vessels.Single(v => v.Id == latter.Id);
        }

        Assert.DoesNotContain(delayed, career.State.Decrees);
        Assert.Contains(local, career.State.Decrees);
        Assert.False(former.Lying);
        Assert.Equal(destination, former.To);
        Assert.Null(former.Dispatch?.Decree);
        Assert.Equal(report?.Source, former.Dispatch?.Letter?.Source);
        Assert.Equal(report?.Day, former.Dispatch?.Letter?.Day);
        Assert.True(latter.Dispatch?.Decree?.War);

        for (var days = 0; days < 180 && !former.Lying && career.State.Vessels.Contains(former); days++)
        {
            career.Pass(1);
            Assert.True(career.AtWar(Nation.England, Nation.France));
        }
        Assert.True(former.Lying);
        Assert.Equal(destination, former.From);
    }

    private static Career WithHistory(params CrownAct[] history)
    {
        var rules = GameData.Rules;
        var diplomacy = rules.Data.Diplomacy with { History = history, TruceChance = 0, ReprisalChance = 0 };
        var traffic = rules.Data.Traffic with { MeetChance = 0 };
        return new Career(new CareerRules(rules.Data with { Diplomacy = diplomacy, Traffic = traffic }, rules.Tuning, rules.Weather,
            rules.Ships, rules.Temperaments, rules.Boarding, rules.Chart), 3);
    }

    private static Vessel StageCourier(Career career, Nation nation)
    {
        var vessel = career.State.Vessels.First(v => v.Trade == Trade.Warship && v.Nation == nation);
        var passage = GameData.Chart.Map.Passages.Keys.First();
        (vessel.From, vessel.To, vessel.Position, vessel.SailsOn) = (passage, passage, GameData.Chart.Places[passage], 50);
        return vessel;
    }

    [Fact]
    public void You_only_know_about_a_war_once_somebody_has_told_you()
    {
        var career = Start();
        career.LeavePort();
        career.Proclaim(new Decree(Nation.England, Nation.Spain, War: true, Local: 200));
        Assert.True(career.AtWar(Nation.England, Nation.Spain));
        Assert.False(career.ThoughtAtWar(Nation.England, Nation.Spain));
        Assert.True(Call(career, "curacao").Done); // no concern of the Dutch, and too soon for gossip
        Assert.False(career.ThoughtAtWar(Nation.England, Nation.Spain));
        Assert.True(Call(career, "santiago").Done);
        Assert.True(career.ThoughtAtWar(Nation.England, Nation.Spain));
        Assert.Contains(career.Log, l => l.Text.Contains("England and Spain are at war"));
        career.Pass(210);
        Assert.False(career.AtWar(Nation.England, Nation.Spain));
    }

    [Fact]
    public void A_peace_you_have_not_heard_of_cannot_make_a_reported_enemy_an_ally()
    {
        var career = Start();
        career.LeavePort();
        career.Proclaim(new Decree(Nation.England, Nation.Spain, War: true));
        Assert.True(Call(career, "santiago").Done);
        career.LeavePort();
        career.Proclaim(new Decree(Nation.England, Nation.Spain, War: false));
        Assert.True(career.Allied(Nation.England, Nation.Spain));

        var report = career.ReportedRelations(Nation.England);
        Assert.Contains(Nation.Spain, report.Foes);
        Assert.DoesNotContain(Nation.Spain, report.Allies);
        Assert.True(Call(career, "portRoyal").Done);
        report = career.ReportedRelations(Nation.England);
        Assert.DoesNotContain(Nation.Spain, report.Foes);
        Assert.Contains(Nation.Spain, report.Allies);
    }

    [Fact]
    public void An_alliance_depends_on_the_common_enemy_you_have_heard_about()
    {
        var career = Start();
        career.LeavePort();
        career.Proclaim(new Decree(Nation.Spain, Nation.France, War: false));
        Assert.False(career.Allied(Nation.England, Nation.Spain));
        Assert.Contains(Nation.Spain, career.ReportedRelations(Nation.England).Allies);
        Assert.True(Call(career, "santiago").Done);
        Assert.DoesNotContain(Nation.Spain, career.ReportedRelations(Nation.England).Allies);
        Assert.Contains(Nation.Netherlands, career.ReportedRelations(Nation.England).Allies);
    }

    [Fact]
    public void Ranks_are_granted_in_person_one_step_at_a_time()
    {
        var career = Start();
        career.State.Standing[Nation.England] = 60;
        Assert.True(Call(career, "santiago").Done);
        Assert.False(career.AcceptHonour().Done); // Spain has no reason to
        Assert.True(Call(career, "portRoyal").Done);
        for (var rank = 1; rank <= 4; rank++)
        {
            Assert.True(career.AcceptHonour().Done);
            Assert.Equal(rank, career.With(Nation.England).Rank);
        }

        Assert.False(career.AcceptHonour().Done);
        Assert.Contains("Vice-Admiral at 75", career.WhyNoHonour(Nation.England));
        Assert.Equal("Knight", career.RankOf(Nation.England)!.Title);
    }

    [Fact]
    public void Each_rank_brings_what_it_promises()
    {
        double Of(int rank, Func<Career, double> what)
        {
            var career = rank == 0 ? Start() : Serving(Nation.England, rank);
            // Compare the rank alone, not the goodwill that goes with it.
            career.State.Standing[Nation.England] = 50;
            Call(career, "portRoyal");
            career.Player.Fit(hull: 0.5);
            return what(career);
        }

        double Lawful(Career c)
        {
            var before = c.State.Standing[Nation.England];
            Take(c, Nation.France);
            return c.State.Standing[Nation.England] - before;
        }

        Assert.True(Of(1, Lawful) > Of(0, Lawful) * 1.2, "a commission makes raiding count for more");
        Assert.True(Of(2, c => c.Willing) > Of(1, c => c.Willing) * 1.2);
        Assert.Equal(0.75, Of(3, c => c.RepairCost) / Of(2, c => c.RepairCost), 2);
        Assert.True(Of(4, c => c.Ask(Good.Sugar).Sell) > Of(3, c => c.Ask(Good.Sugar).Sell));
        Assert.True(Of(6, c => c.Ask(Good.Sugar).Sell) < Of(6, c => c.Ask(Good.Sugar).Buy), "buying back must never pay");
        Assert.Equal(0, Of(5, c => c.RepairCost));
        Assert.Null(Serving5().NoSupport);
        Assert.NotNull(Serving5().NoNaming("nassau"));

        static Career Serving5()
        {
            var career = Serving(Nation.England, 5);
            Call(career, "portRoyal");
            return career;
        }
    }

    /// <summary>Puts a merchant alongside with nobody left to fight, and takes her.</summary>
    internal static Vessel Take(Career career, Nation nation, PrizeFate fate = PrizeFate.Sink)
    {
        return Take(career, career.State.Vessels.First(v => v.Nation == nation && v.Trade == Trade.Merchant && v.Id != career.State.Consort?.Vessel), fate);
    }

    internal static Vessel Take(Career career, Vessel prey, PrizeFate fate = PrizeFate.Sink)
    {
        if (career.State.InPort is not null) career.LeavePort();
        var at = new Vec2(-900, 0);
        TrafficTests.Lay(career, prey, at, new Vec2(120, 0));

        // Nobody can be attacked in the first moments after a fight.
        for (var i = 0; i < 1200 && career.World.Engagement is null; i++)
        {
            career.World.Find(prey.Ship)!.MoveTo(career.Player.Position + new Vec2(120, 0), 90, 5);
            career.Step(new Command.CutClock(true), new Command.Engage(prey.Ship, false));
        }

        Assert.NotNull(career.World.Engagement);
        // Use a winning exchange for the bounty fixture. Escape and defeat have separate tests.
        if (career.RivalOf(prey) is not null)
        {
            career.Roll();
            career.Roll();
        }
        career.Take(career.World.Find(prey.Ship)!);
        // Some bounties are now named captains. Settle their challenge before taking the prize.
        while (career.Scene is FaceOff face)
        {
            var moves = face.Now!.Choices;
            career.Choose(face.Won == 2 ? "capture" : moves.Any(m => m.Chance.HasValue)
                ? moves.MaxBy(m => m.Chance)!.Key : (face.Won + face.Lost) % 2 == 0 ? "bargain" : "bluff");
        }
        Assert.True(career.DecidePrize(fate).Done);
        return prey;
    }

    [Fact]
    public void Raiding_without_leave_offends_the_crown_you_serve()
    {
        var career = Serving(Nation.England, 2);
        Assert.False(career.Lawful(Nation.Spain));
        Assert.True(career.Lawful(Nation.France));
        var before = career.State.Standing[Nation.England];
        Take(career, Nation.Spain);
        Assert.True(career.State.Standing[Nation.England] < before - 5);
    }

    [Fact]
    public void Betraying_a_friend_costs_twice_as_much()
    {
        var (friend, stranger) = (Start(), Start());
        friend.State.Standing[Nation.Spain] = 40;
        stranger.State.Standing[Nation.Spain] = 0;
        Take(friend, Nation.Spain);
        Take(stranger, Nation.Spain);
        Assert.Equal(2, (40 - friend.State.Standing[Nation.Spain]) / -stranger.State.Standing[Nation.Spain], 1);
    }

    [Fact]
    public void High_rank_with_one_side_bars_it_with_the_other()
    {
        var career = Serving(Nation.England, 4);
        career.With(Nation.France).Rank = 4;
        career.State.Standing[Nation.France] = 95;
        career.State.Standing[Nation.England] = 80;
        Call(career, "portRoyal");
        Assert.True(career.AcceptHonour().Done);
        Assert.Equal(5, career.With(Nation.England).Rank);
        Assert.Equal(3, career.With(Nation.France).Rank);
        Assert.True(Call(career, "petitGoave").Done);
        Assert.False(career.AcceptHonour().Done);
        Assert.Contains("while they are at war", career.WhyNoHonour(Nation.France));

        // Peace opens the way again.
        career.Proclaim(new Decree(Nation.England, Nation.France, War: false));
        Assert.True(career.AcceptHonour().Done);
    }

    [Theory, InlineData(true), InlineData(false)]
    public void A_war_between_two_nations_that_trust_you_makes_you_choose(bool chooses)
    {
        var career = Serving(Nation.England, 5);
        career.With(Nation.Spain).Rank = 5;
        career.State.Standing[Nation.England] = 80;
        career.State.Standing[Nation.Spain] = 90;
        career.LeavePort();
        career.Proclaim(new Decree(Nation.England, Nation.Spain, War: true));
        Assert.NotNull(career.State.Divided);
        Assert.Equal(182, career.State.Divided.Until - career.Day);
        Assert.True(Call(career, "portRoyal").Done);
        Assert.Contains(career.Log, l => l.Text.Contains("both count on you"));
        if (chooses) Assert.True(career.DeclareFor(Nation.England).Done);
        else career.Pass(190);
        Assert.Null(career.State.Divided);
        // Left alone, the cooler of the two lets you go.
        Assert.Equal((chooses ? 5 : 3, chooses ? 3 : 5), (career.With(Nation.England).Rank, career.With(Nation.Spain).Rank));
    }

    [Fact]
    public void A_warship_answers_a_vice_admiral_and_goes_home_when_her_time_is_up()
    {
        var career = Serving(Nation.England, 5);
        career.State.Standing[Nation.England] = 90;
        Call(career, "portRoyal");
        Assert.True(career.CallSupport().Done);
        Assert.False(career.CallSupport().Done);
        var ship = career.ConsortShip!;
        career.LeavePort();
        for (var i = 0; i < 20 * World.TicksPerSecond; i++) career.Step(new Command.HoldWind(90, 1));
        Assert.True((career.World.Find(ship.Ship)!.Position - career.Player.Position).Length < 250, "she keeps company");
        var saved = Career.Load(GameData.Rules, career.Save(), "In company");
        for (var i = 0; i < 300; i++) { career.Step(); saved.Step(); }
        Assert.Equal(career.Save(), saved.Save());

        // She fights whoever you fight.
        var enemy = career.State.Vessels.First(v => v is { Nation: Nation.France, Trade: Trade.Merchant });
        TrafficTests.Lay(career, enemy, career.Player.Position, new Vec2(150, 0));
        career.Step(new Command.CutClock(true), new Command.Engage(enemy.Ship, false));
        for (var i = 0; i < 60; i++) career.Step();
        Assert.Contains(career.World.Find(ship.Ship)!, career.World.Engagement!.Allies);
        career.Take(career.World.Find(enemy.Ship)!);
        career.DecidePrize(PrizeFate.Sink);
        Call(career, "portRoyal");
        career.Pass(70);
        Assert.Null(career.State.Consort);
        career.Pass(200);
        Assert.Contains(ship, career.State.Vessels);
        Assert.NotNull(career.With(Nation.England));
    }

    [Fact]
    public void A_lieutenant_governor_sends_a_man_who_changes_the_town()
    {
        var career = Serving(Nation.England, 6);
        career.State.Standing[Nation.England] = 95;
        Call(career, "portRoyal");
        for (var i = 0; i < 60 && !career.NameGovernor("nassau", Leaning.Trader).Done; i++) career.Pass(2);
        Assert.False(career.NameGovernor("nassau", Leaning.Soldier).Done);
        Assert.Equal(Leaning.None, career.State.Ports["nassau"].Leaning);
        var ship = career.State.Vessels.First(v => v.Dispatch?.Leaning == Leaning.Trader);
        for (var i = 0; i < 300 && career.State.Vessels.Contains(ship) && career.State.Ports["nassau"].Leaning == Leaning.None; i++) career.Pass(1);
        Assert.Equal(Leaning.Trader, career.State.Ports["nassau"].Leaning);
        career.Pass(300);
        Assert.True(career.State.Ports["nassau"].Wealth > GameData.Rules.Data.Towns["nassau"].Purse * 1.05);
    }

    // Hunted

    [Fact]
    public void A_nation_that_wants_you_sends_ships_to_find_you()
    {
        var career = Start(4);
        career.State.Peace = 0;
        career.State.Standing[Nation.Spain] = -34;
        Take(career, Nation.Spain);
        Assert.True(career.State.Standing[Nation.Spain] <= -40);
        Assert.NotNull(career.Refusal("santiago"));
        Assert.Null(career.Refusal("portRoyal"));
        Call(career, "tortuga");
        career.Pass(20);
        var hunter = Assert.Single(career.State.Vessels, v => v.Hunting);
        Assert.Equal((Nation.Spain, Trade.Warship), (hunter.Nation, hunter.Trade));
        Assert.True(career.Bounty(Nation.Spain) > 0);

        // More for a worse name, but never a fleet.
        career.State.Standing[Nation.Spain] = -100;
        for (var i = 0; i < 12; i++)
        {
            career.With(Nation.Spain).Seen = new Sighting(career.Player.Position, career.Day);
            career.Pass(30);
            Assert.InRange(career.State.Vessels.Count(v => v.Hunting), 0, GameData.Rules.Data.Hunters.Most);
        }

        // Once the quarrel is over they go back to their stations.
        career.State.Standing[Nation.Spain] = 0;
        career.Pass(1);
        Assert.DoesNotContain(career.State.Vessels, v => v.Hunting);
    }

    [Fact]
    public void One_coast_can_close_before_the_whole_nation_does()
    {
        var career = Start();
        career.State.Ports["santiago"].Heat = GameData.Rules.Data.Hunters.Shut + 5;
        Assert.Contains("shut its gates", career.Refusal("santiago"));
        Assert.Null(career.Refusal("havana"));
        career.Pass(60);
        Assert.Null(career.Refusal("santiago"));
    }

    [Fact]
    public void Fines_get_dearer_the_worse_it_is_and_the_oftener_you_need_one()
    {
        var career = Start();
        Call(career, "tortuga");
        career.Company.Fortune = 100000;
        double At(double standing)
        {
            career.State.Standing[Nation.Spain] = standing;
            return career.Fine(Nation.Spain);
        }

        var (bad, worse) = (At(-45), At(-100));
        Assert.True(worse / (100 - 15) > bad / (45 - 15) * 1.4);
        At(-45);
        Assert.True(career.PayFine(Nation.Spain).Done);
        Assert.Equal(-15, career.State.Standing[Nation.Spain]);
        Assert.True(At(-45) > bad * 1.3);
    }

    [Theory, InlineData(true), InlineData(false)]
    public void An_envoy_helps_only_if_his_ship_arrives(bool arrives)
    {
        var career = Start();
        career.State.Standing[Nation.Spain] = -60;
        career.Company.Fortune = 5000;
        Call(career, "portRoyal");
        for (var i = 0; i < 90 && career.NoEnvoy(Nation.Spain) is not null; i++) career.Pass(1);
        Assert.True(career.SendEnvoy(Nation.Spain).Done);
        Assert.False(career.SendEnvoy(Nation.Spain).Done);
        var ship = career.State.Vessels.First(v => v.Dispatch?.Purpose == Consignment.Envoy);
        var before = career.State.Standing[Nation.Spain];
        if (!arrives) career.Lose(ship);
        for (var i = 0; i < 300 && career.With(Nation.Spain).Envoy; i++) career.Pass(1);
        Assert.False(career.With(Nation.Spain).Envoy);
        if (arrives && !career.Log.Any(l => l.Text.Contains("was lost with"))) Assert.True(career.State.Standing[Nation.Spain] > before + 15);
        if (!arrives) Assert.True(career.State.Standing[Nation.Spain] < before + 1);
    }

    [Fact]
    public void A_pardon_is_a_promise()
    {
        var career = Start();
        career.State.Standing[Nation.Spain] = -70;
        Call(career, "tortuga");
        Assert.True(career.AcceptPardon(Nation.Spain).Done);
        Assert.Null(career.Refusal("santiago"));
        var word = career.State.Renown.Word;
        Take(career, Nation.Spain);
        Assert.True(career.State.Standing[Nation.Spain] < -40, "breaking it is worse than the raid");
        Assert.True(career.State.Renown.Word < word - 15);
        Call(career, "tortuga");
        Assert.Contains("won't again", career.NoPardon(Nation.Spain));
    }

    [Fact]
    public void Peace_forgives_what_was_done_under_a_commission()
    {
        double After(int rank)
        {
            var career = rank == 0 ? Start() : Serving(Nation.England, rank);
            for (var i = 0; i < 2; i++) Take(career, Nation.France);
            career.Proclaim(new Decree(Nation.England, Nation.France, War: false));
            return career.State.Standing[Nation.France];
        }

        Assert.True(After(1) > After(0) + 8);
    }

    [Fact]
    public void Goodwill_does_not_fade_away_from_somebody_in_service()
    {
        var career = Serving(Nation.England, 4);
        career.State.Standing[Nation.Spain] = 55;
        career.Pass(365 * 6);
        Assert.InRange(career.State.Standing[Nation.England], 27, 55);
        Assert.InRange(career.State.Standing[Nation.Spain], 0, 10);
    }

    [Fact]
    public void The_crown_mends_a_vice_admirals_ship_for_nothing()
    {
        var career = Serving(Nation.England, 5);
        Call(career, "portRoyal");
        career.Player.Fit(hull: 0.4, sails: 0.5);
        (career.Company.Chest, career.Company.Fortune) = (0, 0);
        Assert.Equal(0, career.RepairCost);
        Assert.True(career.RepairDays >= 1);
        Assert.True(career.Repair().Done);
        Assert.Equal((1, 1), (career.Player.Hull, career.Player.Sails));
    }

    [Fact]
    public void A_knight_sees_letters_that_strangers_only_hear_about()
    {
        foreach (var rank in (int[])[3, 4])
        {
            var career = Serving(Nation.England, rank);
            career.Pass(200);
            Assert.True(Call(career, "portRoyal").Done);
            Assert.True(career.State.Ports["portRoyal"].Post.Count > 1);
            Assert.Equal(rank < 4, career.State.Notebook.Values.Any(r => r.Approximate));
        }
    }

    [Fact]
    public void Taking_the_same_ship_twice_impresses_nobody()
    {
        var career = Serving(Nation.England, 1);
        var prey = Take(career, Nation.France, PrizeFate.LetGo);
        var (england, france, renown) = (career.State.Standing[Nation.England], career.State.Standing[Nation.France], (career.State.Renown.Fear, career.State.Renown.Word));
        Assert.True(england > Service.Ranks[0].Standing);
        Take(career, prey, PrizeFate.LetGo);
        Assert.True(career.State.Standing[Nation.England] <= england);
        Assert.True(career.State.Standing[Nation.France] < france);
        Assert.True(career.State.Renown.Fear <= renown.Fear && career.State.Renown.Word <= renown.Word);

        // Once she has been home there is a new story to tell.
        Assert.True(prey is { Harried: true, Spared: true });
        Call(career, "tortuga");
        for (var i = 0; i < 400 && prey.Spared; i++) career.Pass(1);
        Assert.False(prey.Harried || prey.Spared);
    }

    [Fact]
    public void A_warship_will_not_help_you_rob_her_own_side()
    {
        var career = Serving(Nation.England, 5);
        career.State.Standing[Nation.England] = 95;
        Call(career, "portRoyal");
        Assert.True(career.CallSupport().Done);
        var ship = career.ConsortShip!;
        career.LeavePort();
        var prey = career.State.Vessels.First(v => v is { Nation: Nation.England, Trade: Trade.Merchant });
        TrafficTests.Lay(career, prey, new Vec2(-900, 0), new Vec2(150, 0));
        career.Step(new Command.CutClock(true), new Command.Engage(prey.Ship, false));
        for (var i = 0; i < 120; i++) career.Step();
        Assert.Null(career.State.Consort);
        Assert.Empty(career.World.Engagement!.Allies);
        Assert.Contains(ship, career.State.Vessels);
    }

    [Fact]
    public void Two_wars_at_once_ask_you_twice()
    {
        var career = Serving(Nation.England, 5);
        career.Proclaim(new Decree(Nation.England, Nation.France, War: false));
        foreach (var other in (Nation[])[Nation.France, Nation.Spain]) (career.With(other).Rank, career.State.Standing[other]) = (5, 80);
        career.State.Standing[Nation.England] = 90;
        career.LeavePort();
        career.Proclaim(new Decree(Nation.England, Nation.France, War: true));
        career.Proclaim(new Decree(Nation.England, Nation.Spain, War: true));
        Assert.True(Call(career, "portRoyal").Done);
        Assert.True(career.DeclareFor(Nation.England).Done);
        Assert.NotNull(career.State.Divided);
        Assert.True(career.DeclareFor(Nation.England).Done);
        Assert.Equal((5, 3, 3), (career.With(Nation.England).Rank, career.With(Nation.France).Rank, career.With(Nation.Spain).Rank));
        Assert.False(career.DeclareFor(Nation.England).Done);
    }
}
