using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class FleetBattleTests
{
    private static readonly Vec2 At = new(400, -1000);

    [Fact]
    public void Up_to_three_officer_led_prizes_join_an_engagement_with_explicit_targets()
    {
        var career = Battle();
        var prizes = Enumerable.Range(0, 5).Select(i => BringPrize(career, i, officer: i != 4)).ToArray();
        var first = PutEnemy(career, new Vec2(180, 0));
        var second = PutEnemy(career, new Vec2(140, -70));
        Assert.False(career.OrderPrize(prizes[0], FleetOrder.Attack, first).Done);
        career.Step(new Command.Engage(first.Id, false), new Command.Engage(second.Id, false));

        var fight = Assert.IsType<Engagement>(career.World.Engagement);
        Assert.Equal(prizes.Take(3).Select(p => p.Ship), fight.Allies.Select(s => s.Id));
        Assert.All(fight.Allies, s => Assert.Equal(FleetOrder.Screen, Controller(career, s).Fleet?.Order));
        Assert.False(career.OrderPrize(prizes[4], FleetOrder.Attack, second).Done);
        Assert.False(career.OrderPrize(prizes[0], FleetOrder.Board, career.Player).Done);
        Assert.True(career.OrderPrize(prizes[0], FleetOrder.Attack, second).Done);
        Assert.Equal(FleetOrder.Attack, Controller(career, Find(career, prizes[0])).Fleet?.Order);
        Assert.Same(second, Controller(career, Find(career, prizes[0])).Fleet?.Target);
        Assert.Equal(second.Id, prizes[0].Target);
    }

    [Fact]
    public void An_automatic_boarding_order_prefers_a_weakened_target_until_you_choose_another()
    {
        var career = Battle();
        var prize = BringPrize(career, 0);
        var closest = PutEnemy(career, new Vec2(100, 0));
        var weakened = PutEnemy(career, new Vec2(180, -70));
        closest.Fit(hull: 1, sails: 1, crew: closest.Class.Crew);
        weakened.Fit(sails: 0.35, crew: 12);
        career.Step(new Command.Engage(closest.Id, false), new Command.Engage(weakened.Id, false));
        Assert.True(career.OrderPrize(prize, FleetOrder.Board).Done);
        var captain = Controller(career, Find(career, prize));
        Assert.Same(weakened, captain.Fleet?.Target);
        Assert.Contains("closing with", career.PrizeOrder(prize));

        Assert.True(career.OrderPrize(prize, FleetOrder.Board, closest).Done);
        Assert.Same(closest, captain.Fleet?.Target);
        Assert.Contains("waiting", career.PrizeOrder(prize));
    }

    [Fact]
    public void An_attack_order_lets_an_officer_fire_at_their_target()
    {
        var career = Battle();
        var prize = BringPrize(career, 0);
        var enemy = PutEnemy(career, new Vec2(155, 0));
        var follower = Find(career, prize);
        career.Step(new Command.Engage(enemy.Id, true), new Command.CutClock(true));
        Assert.True(career.OrderPrize(prize, FleetOrder.Attack, enemy).Done);

        // She has a broadside bearing on the target as the command goes out.
        follower.MoveTo(enemy.Position + new Vec2(-85, 0), 0, 0);
        follower.Prepare(Shot.Round);
        enemy.UnderWay(0);
        career.Step();

        Assert.Contains(career.World.Events, e => e is WorldEvent.BroadsideFired { By: var fired, Shot: Shot.Round } && fired == follower);
        Assert.True(follower.Tally.Broadsides > 0);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(Fitting.ChainShot, Shot.Chain)]
    [InlineData(Fitting.GrapeShot, Shot.Grape)]
    public void A_boarding_order_preserves_the_target_by_firing_only_fitted_chain_or_grape(Fitting? fitting, Shot? expected)
    {
        var career = Battle();
        var prize = BringPrize(career, 0);
        if (fitting is { } installed) prize.Fittings.Add(installed);
        var enemy = PutEnemy(career, new Vec2(155, 0));
        var follower = Find(career, prize);
        enemy.Fit(hull: 1, sails: 1, crew: 100);
        career.Step(new Command.Engage(enemy.Id, true), new Command.CutClock(true), new Command.HoldWind(0, 0));
        Assert.True(career.OrderPrize(prize, FleetOrder.Board, enemy).Done);
        follower.MoveTo(enemy.Position + new Vec2(-70, 0), 0, 0);
        follower.Prepare(Shot.Round);
        enemy.UnderWay(0);
        career.Step();
        var shots = career.World.Events.OfType<WorldEvent.CannonDischarged>().Where(gun => gun.By == follower);
        if (expected is { } shot)
        {
            Assert.Equal(shot, Assert.Single(shots).Shot);
            Assert.Contains("weakening", career.PrizeOrder(prize));
        }
        else
        {
            Assert.Empty(shots);
            Assert.Contains("no chain or grape shot", career.PrizeOrder(prize));
        }
    }

    [Fact]
    public void Manning_a_capture_mid_fight_does_not_add_to_the_flagships_gunfire_losses()
    {
        var career = Battle();
        career.Player.Fit(crew: career.BerthLimit);
        career.Company.Shares = career.Men;
        var enemy = PutEnemy(career, new Vec2(160, 0));
        var captured = PutEnemy(career, new Vec2(-180, 0));
        // These two combatants are armed for the test independently of the merchant spawn band.
        enemy.Fit(guns: enemy.Class.Guns);
        captured.Fit(guns: captured.Class.Guns);
        career.Step(new Command.Engage(enemy.Id, true), new Command.Engage(captured.Id, true),
            new Command.CutClock(true), new Command.HoldWind(0, 0));
        FireGrape(career, enemy, career.Player);
        var shot = career.Company.Shares - career.Player.Crew;
        Assert.True(shot > 0);
        career.Take(captured);
        Assert.True(career.DecidePrize(PrizeFate.Keep).Done);
        Assert.NotNull(career.World.Engagement);
        Assert.Equal(shot, career.Company.Shares - career.Men);
        enemy.Fit(hull: 0);
        career.Step();
        Assert.Null(career.World.Engagement);
        Assert.Equal(career.Rules.Data.Crew.LostCrew * shot / career.Company.Shares, career.Company.Grief, 6);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Gunfire_on_a_prize_costs_the_company_each_life_once_even_if_either_ship_sinks(bool losePrize, bool loseFlagship)
    {
        var career = Battle();
        var prize = BringPrize(career, 0);
        var follower = Find(career, prize);
        var officer = new Officer { Id = "mate", Name = "Mate", Job = Job.Navigator, Temperament = Disposition.Steady };
        career.State.Officers.Add(officer);
        var enemy = PutEnemy(career, new Vec2(180, 0));
        career.Step(new Command.Engage(enemy.Id, true), new Command.CutClock(true), new Command.HoldWind(0, 0));
        Assert.Contains(follower, career.World.Engagement!.Allies);
        var hands = follower.Crew;
        var flagshipHands = career.Player.Crew;
        var morale = career.Company.Morale;
        var loyalty = officer.Loyalty;

        // Send a real broadside through the prize, with the flagship well clear.
        follower.MoveTo(At + new Vec2(130, 0), 0, 0);
        FireGrape(career, enemy, follower);
        var shot = hands - follower.Crew;
        Assert.True(shot > 0);
        Assert.Equal(shot, enemy.Tally.Crew);
        Assert.Equal(flagshipHands, career.Player.Crew);

        if (losePrize) follower.Fit(hull: 0);
        if (loseFlagship) career.Player.Fit(hull: 0);
        else enemy.Fit(hull: 0);
        career.Step();
        Assert.Null(career.World.Engagement);
        var deaths = losePrize ? hands : shot + (loseFlagship ? flagshipHands * 0.6 : 0);
        var hurt = career.Rules.Data.Crew.LostCrew * deaths / career.Company.Shares;
        Assert.Equal(Math.Min(career.Rules.Data.Crew.MostLoss, hurt), career.Company.Grief, 6);
        Assert.Equal(morale - hurt * 0.25, career.Company.Morale, 6);
        Assert.Single(career.Log, l => l.Kind == LogKind.Crew && l.Text.Contains(prize.Name) && l.Text.Contains("gunfire"));
        if (!losePrize && !loseFlagship)
        {
            Assert.Equal(follower.Crew, prize.Crew);
            Assert.Equal(loyalty - career.Rules.Data.Officers.Danger * shot / (shot + flagshipHands), officer.Loyalty, 6);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Boarding_needs_contact_with_an_enemy_that_can_be_taken(bool weak)
    {
        var career = Battle();
        var prize = BringPrize(career, 0);
        var enemy = PutEnemy(career, new Vec2(160, 0));
        var follower = Find(career, prize);
        var crew = follower.Crew;
        enemy.Fit(sails: weak ? 0.35 : 0.95, crew: weak ? 12 : 45, guns: enemy.Class.Guns);
        career.Step(new Command.Engage(enemy.Id, true), new Command.CutClock(true));
        Assert.True(career.OrderPrize(prize, FleetOrder.Board, enemy).Done);

        // The player stays clear while the prize closes the last gap.
        follower.MoveTo(enemy.Position - new Vec2(0, 4), enemy.Heading, 0);
        enemy.UnderWay(0);
        career.Step();

        Assert.Contains(career.World.Events, e => e is WorldEvent.ShipsTouched touched
            && (touched.One == follower && touched.Other == enemy || touched.One == enemy && touched.Other == follower));
        if (!weak)
        {
            Assert.Equal(1, career.World.Engagement?.Opponents.Count);
            Assert.Null(career.Spoils);
            Assert.Equal(crew, follower.Crew);
            Assert.Contains("waiting", career.PrizeOrder(prize));
            return;
        }

        var spoils = Assert.IsType<Spoils>(career.Spoils);
        Assert.Same(enemy, spoils.Ship);
        Assert.True(follower.Crew < crew);
        Assert.Equal(1, career.State.Deeds.Prizes);
        Assert.True(career.DecidePrize(PrizeFate.LetGo).Done);
        Assert.Null(career.Spoils);
        Assert.Equal(crew - follower.Crew, career.State.Company.Shares - career.Men, 6);
        Assert.Equal(career.Rules.Data.Crew.LostCrew * (crew - follower.Crew) / career.Company.Shares, career.Company.Grief, 6);
    }

    [Fact]
    public void Screen_keeps_between_the_enemy_and_player_then_withdraw_moves_to_the_far_side()
    {
        var career = Battle();
        var enemy = PutEnemy(career, new Vec2(180, 0));
        var prize = BringPrize(career, 0, temperament: Disposition.Cautious);
        var follower = Find(career, prize);

        career.Step(new Command.Engage(enemy.Id, true), new Command.CutClock(true), new Command.HoldWind(0, 1));
        follower.MoveTo(career.Player.Position + new Vec2(10, 0), 0, 0);
        var at = career.Player.Position;
        for (var i = 0; i < 60; i++)
        {
            career.Player.MoveTo(at, 0, 0);
            enemy.MoveTo(at + new Vec2(180, 0), 0, 0);
            career.Step();
        }
        Assert.True(follower.Position.X > at.X + 10, "screen should steer toward the enemy side of the flagship");
        Assert.True(follower.Helm > 0);

        Assert.True(career.OrderPrize(prize, FleetOrder.Withdraw).Done);
        Assert.DoesNotContain("hesitating", career.PrizeOrder(prize));
        follower.MoveTo(at + new Vec2(20, 0), 0, 0);
        career.Step();
        Assert.True(follower.Helm < 0, "withdraw should steer toward the far side of the flagship");
    }

    [Fact]
    public void A_reckless_officer_hesitates_before_obeying_withdraw()
    {
        var career = Battle();
        var enemy = PutEnemy(career, new Vec2(200, 0));
        var prize = BringPrize(career, 0, temperament: Disposition.Reckless);
        career.Step(new Command.Engage(enemy.Id, true), new Command.CutClock(true));
        var captain = Controller(career, Find(career, prize));
        Assert.True(career.OrderPrize(prize, FleetOrder.Withdraw).Done);
        Assert.Contains("hesitating", career.PrizeOrder(prize));
        Assert.Equal(FleetOrder.Screen, captain.Fleet?.Order);

        career.Step(new Command.SetClock(ClockSpeed.Paused));
        for (var i = 0; i < 8 * World.TicksPerSecond; i++) career.Step();
        Assert.Contains("hesitating", career.PrizeOrder(prize));
        Assert.Equal(FleetOrder.Screen, captain.Fleet?.Order);
        career.Step(new Command.SetClock(ClockSpeed.Engagement));

        var at = career.Player.Position;
        for (var i = 0; i <= 8 * World.TicksPerSecond; i++)
        {
            career.Player.MoveTo(at, 0, 0);
            enemy.MoveTo(at + new Vec2(200, 0), 0, 0);
            career.Step();
        }
        Assert.Equal(FleetOrder.Withdraw, captain.Fleet?.Order);
        Assert.DoesNotContain("hesitating", career.PrizeOrder(prize));
    }

    [Fact]
    public void A_sunk_prize_costs_her_officer_and_releases_a_battle_slot()
    {
        var career = Battle();
        var enemy = PutEnemy(career, new Vec2(180, 0));
        var prizes = Enumerable.Range(0, 4).Select(i => BringPrize(career, i)).ToArray();
        var officer = career.Skipper(prizes[0])!;
        career.Step(new Command.Engage(enemy.Id, true), new Command.CutClock(true));
        var ship = Find(career, prizes[0]);
        Assert.Contains(ship, career.World.Engagement!.Allies);
        ship.Fit(hull: 0);

        for (var i = 0; i < 120 && !career.World.Engagement.Allies.Contains(Find(career, prizes[3])); i++)
            career.Step();

        Assert.DoesNotContain(officer, career.State.Officers);
        Assert.DoesNotContain(prizes[0], career.State.Prizes);
        Assert.DoesNotContain(ship, career.World.Engagement.Allies);
        Assert.Equal(3, career.World.Engagement.Allies.Count);
        Assert.Contains(Find(career, prizes[3]), career.World.Engagement.Allies);
    }

    private static void FireGrape(Career career, Ship enemy, Ship target)
    {
        enemy.MoveTo(target.Position + new Vec2(50, 0), 0, 0);
        enemy.Fit(guns: 24);
        enemy.Prepare(Shot.Grape);
        Assert.True(career.World.Fire(enemy, target));
        for (var i = 0; i < 2 * World.TicksPerSecond; i++) career.Step();
    }

    private static Career Battle()
    {
        var career = NationTests.Start();
        career.LeavePort();
        career.State.Vessels.RemoveAll(v => v is not { Trade: Trade.Merchant, Nation: Nation.Spain });
        foreach (var vessel in career.State.Vessels) vessel.Lying = true;
        career.Player.MoveTo(At, 0, 0);
        return career;
    }

    private static Prize BringPrize(Career career, int index, bool officer = true, Disposition temperament = Disposition.Steady)
    {
        var prize = new Prize
        {
            Name = $"Fleet ship {index}", Kind = "sloop", Hull = 1, Sails = 1, Guns = 12, Crew = 38, Ship = -1,
        };
        career.State.Prizes.Add(prize);
        if (officer)
        {
            var captain = new Officer
            {
                Id = $"captain-{index}", Name = $"Captain {index}", Job = (Job)index, Temperament = temperament, Skill = 2,
            };
            career.State.Officers.Add(captain);
            prize.Captain = captain.Id;
        }
        career.Step();
        Find(career, prize).MoveTo(At + new Vec2(-90 - 34 * index, 30), 0, 0);
        career.Company.Shares = career.Men;
        return prize;
    }

    private static Ship PutEnemy(Career career, Vec2 offset)
    {
        var vessel = career.State.Vessels.First(v => v.Lying);
        TrafficTests.Lay(career, vessel, At, offset);
        return career.World.Find(vessel.Ship)!;
    }

    private static Captain Controller(Career career, Ship ship) => career.World.Captains.Single(c => c.Ship == ship);
    private static Ship Find(Career career, Prize prize) => career.World.Find(prize.Ship)!;
}
