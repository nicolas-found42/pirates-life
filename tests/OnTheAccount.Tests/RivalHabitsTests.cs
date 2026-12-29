using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class RivalHabitsTests
{
    private static (Career Career, Rival Captain, Vessel Ship) PutIn(string id)
    {
        var career = NationTests.Start(7);
        career.State.Rivals.Clear();
        career.State.RivalChronicle.Clear();
        var profile = career.Rules.Data.Rivals.Cast[id];
        var ship = career.State.Vessels.First(v => v.Trade == Trade.Pirate);
        var type = career.Rules.Ships[profile.Kind];
        ship.Name = profile.Ship;
        ship.Kind = profile.Kind;
        ship.Temper = profile.FaceOffTemperament;
        ship.From = ship.To = career.State.InPort!;
        ship.Position = career.Rules.Chart.Aim(ship.From);
        (ship.Lying, ship.Crew, ship.Guns) = (true, type.Crew, type.Guns);
        var rival = new Rival { Id = id, Vessel = ship.Id, Home = profile.Home, Goal = RivalGoal.Raid, Fortune = 550 };
        career.State.Rivals.Add(rival);
        return (career, rival, ship);
    }

    [Theory, InlineData(2, false), InlineData(30, true)]
    public void Rackhams_survivors_can_take_a_vacant_ship_after_he_is_captured(int crew, bool escape)
    {
        var (career, rackham, william) = PutIn("rackham");
        william.Crew = crew;
        career.EndRival(rackham, RivalStatus.Captured);
        Assert.Equal(escape, rackham.EscapedHands > 0);
        Assert.Equal(crew - rackham.EscapedHands, william.Crew);

        career = Career.Load(GameData.Rules, career.Save(), "After Rackham");
        rackham = career.State.Rivals.Single();
        var replacement = career.State.Vessels.First(v => v.Trade == Trade.Pirate && v.Id != william.Id);
        replacement.Crew = career.Rules.Ships[replacement.Kind].MinCrew;
        var hands = rackham.EscapedHands;
        replacement.From = replacement.To = "florida";
        Assert.False(career.TryRivalSuccessor(replacement));
        replacement.From = replacement.To = "keys";
        Assert.Equal(escape, career.TryRivalSuccessor(replacement));
        Assert.False(career.TryRivalSuccessor(replacement));
        Assert.Equal(RivalStatus.Captured, rackham.Status);
        Assert.Equal(0, rackham.EscapedHands);
        if (escape)
        {
            var profile = career.Profile(career.RivalOf(replacement)!);
            Assert.Equal("Anne Bonny", profile.Name);
            Assert.Equal(new[] { "Mary Read" }, profile.CrewNames);
            Assert.Equal(replacement.Name, profile.Ship);
            Assert.Equal(career.Rules.Ships[replacement.Kind].MinCrew + hands, replacement.Crew);
            var bonny = career.RivalOf(replacement)!;
            career.EndRival(bonny, RivalStatus.Retired);
            Assert.Equal(replacement.Name, career.Profile(bonny).Ship);
        }
    }

    [Fact]
    public void Vane_turns_down_a_peace_gift_and_fights_when_he_is_dismasted()
    {
        var (career, vane, vessel) = PutIn("vane");
        var purse = career.Purse;
        Assert.Contains("refuses", career.ChooseRival(vane, "befriend").Text);
        Assert.Equal(purse, career.Purse);

        career.LeavePort();
        career.State.Vessels.RemoveAll(v => v != vessel);
        TrafficTests.Lay(career, vessel, new Vec2(-900, 0), new Vec2(0, 120), "keys");
        var ship = career.World.Find(vessel.Ship)!;
        ship.Fit(sails: 0);
        career.Step(new Command.CutClock(true), new Command.Engage(ship.Id, false));
        for (var i = 0; i < 10; i++) career.Step();
        Assert.True(ship.Dismasted);
        Assert.Equal(Fate.Afloat, ship.Fate);
        Assert.Equal(Goal.Board, career.World.Captains.Single(c => c.Ship == ship).Goal);
    }

    [Fact]
    public void England_loses_hands_ashore_once_after_sparing_a_prize()
    {
        var (career, england, ship) = PutIn("england");
        var prize = career.State.Vessels.First(v => v.Trade == Trade.Merchant);
        var port = career.State.Ports[ship.To];
        var (hands, recruiting) = (ship.Crew, port.Men);
        career.RivalWonHabit(england, ship, prize);
        Assert.Equal(hands, ship.Crew);
        career.RivalPortHabit(england, ship);
        Assert.InRange(ship.Crew, career.Rules.Ships[ship.Kind].MinCrew, hands - 1);
        Assert.Equal(recruiting + hands - ship.Crew, port.Men, 6);
        var quit = ship.Crew;
        career.RivalPortHabit(england, ship);
        Assert.Equal(quit, ship.Crew);
    }

    [Fact]
    public void Blackbeard_can_take_the_gold_without_harming_a_merchants_people()
    {
        var (career, teach, ship) = PutIn("teach");
        var prey = career.State.Vessels.First(v => v.Trade == Trade.Merchant);
        prey.Dispatch = null;
        prey.Gold = 120;
        var (gold, crew, cargo, hull) = (ship.Gold, prey.Crew, prey.Laden, prey.Hull);
        Assert.False(career.TryRivalIntimidation(ship, prey, .95));
        teach.Prizes = 8;
        career.State.RivalLuck = Enumerable.Range(1, 50).Select(x => (ulong)x)
            .First(seed => new SimRandom(seed).NextDouble() < .1);
        Assert.True(career.TryRivalIntimidation(ship, prey, .95));
        Assert.Equal(0, prey.Gold);
        Assert.Equal(gold + 120, ship.Gold);
        Assert.Equal(9, teach.Prizes);
        Assert.Equal((crew, cargo, hull), (prey.Crew, prey.Laden, prey.Hull));
        Assert.Contains(prey, career.State.Vessels);
        Assert.False(career.TryRivalIntimidation(ship, prey, .95));
        Assert.False(career.RivalWarrantAllows(teach, prey));
    }

    [Fact]
    public void Every_makes_for_shelter_after_his_first_big_prize()
    {
        var (career, every, ship) = PutIn("every");
        var nearby = career.State.Vessels.First(v => v.Trade == Trade.Merchant);
        var rich = career.State.Vessels.First(v => v.Trade == Trade.Merchant && v != nearby);
        nearby.Position = ship.Position + new Vec2(30, 0);
        rich.Position = ship.Position + new Vec2(130, 0);
        nearby.Cargo.Clear();
        nearby.Gold = 150;
        rich.Gold = 3000;
        Assert.True(career.RivalPrizePriority(ship, rich) < career.RivalPrizePriority(ship, nearby));
        career.RivalWonHabit(every, ship, nearby);
        Assert.Equal(0, every.GreatHaul);
        career.RivalWonHabit(every, ship, rich);
        Assert.Equal(3000, every.GreatHaul);
        Assert.Equal(RivalGoal.Hide, every.Goal);
        rich.Gold = 5000;
        career.RivalWonHabit(every, ship, rich);
        Assert.Equal(3000, every.GreatHaul);
        career.RivalPortHabit(every, ship);
        Assert.Equal(RivalStatus.Active, every.Status);
        every.Fortune += 2800; // captured gold brought ashore
        career.RivalPortHabit(every, ship);
        Assert.Equal(RivalStatus.Retired, every.Status);
    }

    [Fact]
    public void Kidds_papers_limit_his_targets_and_he_can_abandon_them()
    {
        var (career, kidd, ship) = PutIn("kidd");
        var neutral = career.State.Vessels.First(v => v.Nation == Nation.Spain);
        var enemy = career.State.Vessels.First(v => v.Nation == Nation.France);
        ship.Gold = 0;
        ship.Cargo.Clear();
        (ship.Way, ship.Lying) = ([ship.Position], false);
        var purse = career.State.Ports[ship.To].Purse;
        career.Pass(.5);
        Assert.Equal(Nation.England, kidd.Patron);
        Assert.Equal(450, kidd.Fortune);
        Assert.Equal(purse + 100, career.State.Ports[ship.To].Purse);
        Assert.False(career.RivalWarrantAllows(kidd, neutral));
        Assert.True(career.RivalWarrantAllows(kidd, enemy));
        kidd.Fortune = 60;
        career.RivalPortHabit(kidd, ship);
        Assert.Null(kidd.Patron);
        Assert.True(career.RivalWarrantAllows(kidd, neutral));
    }

    [Fact]
    public void Captains_cruise_hire_and_fight_in_their_own_ways()
    {
        var (_, tew, _) = PutIn("tew");
        var (_, bonnet, _) = PutIn("bonnet");
        var (_, roberts, _) = PutIn("roberts");
        var (_, bellamy, _) = PutIn("bellamy");
        string[] fromNearest = ["florida", "atlantic", "main", "yucatan"];
        Assert.Equal(new[] { "yucatan", "main" }, Career.RivalCruisingGrounds(tew, fromNearest));
        Assert.Equal(fromNearest, Career.RivalCruisingGrounds(bonnet, fromNearest));
        Assert.True(Career.RivalDiscipline(bonnet) < 1);
        bonnet.Trips = 7;
        Assert.True(Career.RivalDiscipline(bonnet) > 1);
        Assert.True(Career.RivalDiscipline(roberts) > 1);
        Assert.True(Career.RivalRecruiting(bellamy) > 1);
        Assert.True(Career.RivalSigningPay(bellamy) > 1);
    }
}
