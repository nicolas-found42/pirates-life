using System.Text.Json.Nodes;
using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed partial class NavalAuditTests
{
    [Theory, InlineData("proud", Goal.Outgun), InlineData("cautious", Goal.Flee)]
    public void Encounter_captains_choose_range_and_shot_by_role(string temperament, Goal expected)
    {
        var world = new World(GameData.Tuning, GameData.EmptySea, 20);
        var player = world.AddShip(GameData.Ships["sloop"], default, 0);
        var merchant = world.AddShip(GameData.Ships["sloop"], new(95, 0), 0);
        var escort = world.AddShip(GameData.Ships["brig"], new(-115, 0), 0);
        var lead = world.AddCaptain(merchant, Behaviour.Trader, GameData.Temperaments[temperament]);
        var guard = world.AddCaptain(escort, Behaviour.Raider, GameData.Temperaments["steady"]);
        world.Step(new Command.HoldWind(90, 1), new Command.CutClock(true), new Command.Engage(merchant.Id, false));
        world.Join(guard, player);
        Assert.Contains(escort, world.Engagement!.Opponents);
        Assert.Contains(world.Events, e => e is WorldEvent.JoinedFight { AgainstYou: true } j && j.Ship == escort);
        var opening = new Dictionary<Ship, (long Tick, Shot Shot, double Range)>();
        for (var i = 0; i < 120; i++)
        {
            foreach (var fire in world.Events.OfType<WorldEvent.BroadsideFired>())
                opening.TryAdd(fire.By, (world.Tick, fire.Shot, (fire.By.Position - player.Position).Length));
            world.Step();
        }
        Assert.Equal(expected, lead.Goal);
        var first = opening[escort];
        Assert.InRange(first.Range, 80, 145);
        Report.WriteLine($"{temperament} lead {lead.Goal}, escort first {first.Shot} at {first.Tick * World.TickSeconds:F3} s, {first.Range:F1} m");
        if (expected == Goal.Outgun)
        {
            first = opening[merchant];
            Report.WriteLine($"{temperament} lead first {first.Shot} at {first.Tick * World.TickSeconds:F3} s, {first.Range:F1} m");
        }
        else if (opening.TryGetValue(merchant, out first))
            Report.WriteLine($"{temperament} lead fires while fleeing, {first.Shot} at {first.Tick * World.TickSeconds:F3} s, {first.Range:F1} m");
        else
            Report.WriteLine($"{temperament} lead held fire through 2 s");
    }

    [Fact]
    public void Direct_fire_entry_preserves_contact_roster_and_fort_controls_breakaway()
    {
        foreach (var shot in new[] { false, true })
        {
            var world = new World(GameData.Tuning, GameData.EmptySea, 80);
            var player = world.AddShip(GameData.Ships["sloop"], default, 0);
            var opponent = world.AddShip(GameData.Ships["pinnace"], new(238, 0), 0);
            var neutral = world.AddShip(GameData.Ships["fluyt"], new(300, 90), 0);
            world.Step(new Command.HoldWind(90, 0), new Command.CutClock(true), new Command.Engage(opponent.Id, shot));
            var fight = Assert.IsType<Engagement>(world.Engagement);
            Assert.Equal(shot, fight.WithGunfire);
            Assert.Same(opponent, Assert.Single(fight.Opponents));
            if (shot)
            {
                world.Step(new Command.Fire(opponent.Id));
                Assert.Contains(world.Events, e => e is WorldEvent.BroadsideFired fired && fired.By == player && fired.Side == Side.Starboard);
            }
            var fort = new Ship(88, GameData.Ships["frigate"], new(290, 0), 0) { Battery = new(new(290, 0), 270, 55, 255) };
            fight.Join(fort);
            opponent.MoveTo(new(1000, 0), 0, 0);
            fight.Observe([], 90, 60);
            Assert.True(fight.EscapeDistance(GameData.Tuning.Engagement, .6) < 290);
            Assert.False(fight.Step(player, GameData.Tuning.Engagement, .6, 1));
            Assert.Equal(0, fight.ApartFor);
            player.MoveTo(new(-30, 0), 0, 0);
            Assert.True(fight.Step(player, GameData.Tuning.Engagement, .6, 10));
            world.EndEngagement();
            Assert.Same(opponent, world.Find(opponent.Id));
            Assert.Same(neutral, world.Find(neutral.Id));
            Assert.All(world.Ships, ship => Assert.Equal(Fate.Afloat, ship.Fate));
            Assert.Equal(ClockSpeed.Travel, world.Clock);
        }
    }

    [Theory, InlineData("pinnace"), InlineData("frigate")]
    public void Copper_takes_less_time_to_turn_through_thirty_degrees(string type)
    {
        var kind = GameData.Ships[type];
        var copper = GameData.Rules.Data.Fittings.Types[Fitting.CopperPlating].Factor;
        double Time(double factor)
        {
            var ship = new Ship(0, kind, default, 0) { Helm = 1, Effects = ShipEffects.Ordinary with { Turning = factor } };
            ship.UnderWay(kind.Speed / 2);
            var ticks = 0;
            do
            {
                ship.Move(Sailing, Guns, GameData.EmptySea, 270, 1, 1, 1, World.TickSeconds);
                Assert.True(++ticks < 600);
            } while (ship.Heading < 30);
            return ticks * World.TickSeconds;
        }
        var plain = Time(1);
        var plated = Time(copper);
        Assert.True(plated < plain);
        Report.WriteLine($"{type} turns 30° in {plain:F3}s plain and {plated:F3}s plated");
    }

    [Fact]
    public void Prize_volunteers_depend_on_surviving_crew_and_reserve_room()
    {
        const int totalCrew = 30;
        (Career Career, Ship Ship, int Offers) Open(int crew)
        {
            var (career, enemies) = AtSea(new Vec2(82, 0));
            var ship = Assert.Single(enemies);
            ship.Fit(crew: crew);
            career.Company.Morale = 95;
            career.Company.Repute = 1.2;
            career.Player.Fit(crew: career.BerthLimit - 1);
            career.Company.Cargo[Good.Provisions] = career.Hold - Career.TonsPerReserve;
            career.Take(ship);
            return (career, ship, career.Spoils!.Volunteers);
        }
        var healthy = Open(totalCrew);
        var battered = Open(9);
        Assert.True(healthy.Offers > battered.Offers);
        Assert.Equal(2, healthy.Career.Berths);
        var before = healthy.Career.Men;
        var cargo = healthy.Career.Laden;
        Assert.True(healthy.Career.TakeMen(healthy.Offers).Done);
        Assert.Equal(before + 2, healthy.Career.Men);
        Assert.Equal(totalCrew - 2, healthy.Ship.Crew);
        Assert.Equal(cargo, healthy.Career.Laden);
        Assert.False(healthy.Career.TakeMen(1).Done);
        Report.WriteLine($"Undamaged {healthy.Offers} volunteers, crew reduced to 9 offers {battered.Offers}; one deck and one reserve accepted");
    }

    [Fact]
    public void Sheering_off_opens_a_gap_and_gives_time_to_return_to_the_helm()
    {
        var (career, ships) = AtSea(new Vec2(32, 0));
        var enemy = Assert.Single(ships);
        var player = career.Player;
        player.MoveTo(player.Position, 0, 0);
        player.Fit(crew: 14, guns: 2);
        enemy.Fit(crew: 30, guns: enemy.Class.Guns);
        enemy.MoveTo(player.Position + new Vec2(26, 0), 0, 0);
        career.Step(new Command.HoldWind(90, 0), new Command.CutClock(true), new Command.Engage(enemy.Id, false));
        enemy.MoveTo(player.Position + new Vec2(1, 0), 0, 0);
        career.Step();
        Assert.IsType<Boarding>(career.Scene);
        Assert.Contains(career.Scene!.Now!.Choices, pick => pick.Key == "sheer");
        career.Choose("sheer");
        Assert.True(career.AtSea);
        Assert.True((enemy.Position - player.Position).Length >= 40);
        Assert.True(career.State.GrappleRest > 0);
        enemy.MoveTo(player.Position + new Vec2(1, 0), 0, 0);
        career.Step();
        Assert.Null(career.Scene);
        Assert.Contains(career.Log, line => line.Text.Contains("cut free", StringComparison.OrdinalIgnoreCase));
    }
    [Fact]
    public void Captured_special_shot_stays_with_its_hull_through_reload_and_flag_change()
    {
        var (source, ships) = AtSea(new Vec2(82, 0));
        var enemy = Assert.Single(ships);
        source.Player.Fit(guns: source.Flagship.Guns - 2);
        var save = JsonNode.Parse(source.Save())!;
        var helm = Assert.Single(save["world"]!["captains"]!.AsArray(), node => (int)node!["ship"]! == enemy.Id)!;
        helm["hasChain"] = true;
        helm["hasGrape"] = true;
        var career = Career.Load(source.Rules, save.ToJsonString(), "Fitted capture");
        var hull = career.World.Find(enemy.Id)!;
        hull.Fit(guns: 6);
        var market = career.State.Ports["tortuga"].CannonStock;
        var name = career.NameOf(hull);
        career.Take(hull);
        Assert.Equal(new[] { Fitting.ChainShot, Fitting.GrapeShot }, career.Spoils!.Fittings);
        Assert.True(career.TakePrizeGuns().Done);
        Assert.Equal(4, hull.Guns);
        Assert.True(career.DecidePrize(PrizeFate.Keep).Done);
        var loaded = Career.Load(career.Rules, career.Save(), "Kept fitted hull");
        var prize = Assert.Single(loaded.State.Prizes);
        Assert.Equal(name, prize.Name);
        Assert.Equal(4, prize.Guns);
        Assert.Equal(career.Flagship.Guns, loaded.Player.Guns);
        Assert.Equal(market, loaded.State.Ports["tortuga"].CannonStock);
        Assert.False(loaded.Player.CanLoad(Shot.Grape));
        Assert.True(NationTests.Call(loaded, "tortuga").Done);
        Assert.True(loaded.ShiftFlag(prize).Done);
        Assert.True(loaded.Player.CanLoad(Shot.Chain));
        Assert.True(loaded.Player.CanLoad(Shot.Grape));
        Assert.Empty(Assert.Single(loaded.State.Prizes).Fittings);
    }

    [Fact]
    public void Traffic_name_exhaustion_keeps_reserved_and_shared_names_distinct()
    {
        var career = NationTests.Start();
        var reserved = career.Rules.Data.Rivals.Cast.Values.Select(profile => profile.Ship)
            .Concat(career.Rules.Data.Fugitives.Values.Select(profile => profile.Ship))
            .Append(Career.MendozaShipName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var (nation, fleets) in career.Rules.Data.ShipNames)
        foreach (var (trade, pool) in fleets)
        {
            foreach (var name in pool)
                career.State.Prizes.Add(new Prize { Name = name, Kind = "sloop", Ship = -1, Hull = 1, Sails = 1, Guns = 0 });
            var suffix = career.NewShipName(nation, trade);
            Assert.EndsWith(career.State.NextVessel.ToString(), suffix);
            Assert.DoesNotContain(suffix, reserved);
            Assert.DoesNotContain(suffix, career.State.Prizes.Select(prize => prize.Name), StringComparer.OrdinalIgnoreCase);
            career.State.Prizes.Clear();
        }
        var saved = Career.Load(career.Rules, career.Save(), "Naming");
        Assert.Equal(career.State.Vessels.Select(vessel => vessel.Name), saved.State.Vessels.Select(vessel => vessel.Name));
        Assert.Equal(career.State.Flagship, saved.State.Flagship);
    }

    [Theory]
    [InlineData(8UL)]
    [InlineData(9UL)]
    [InlineData(10UL)]
    public void Enemy_grapples_announce_defence_and_cut_free_reopens_the_helm(ulong seed)
    {
        var (career, ships) = AtSeaWithSeed(seed, new Vec2(32, 0));
        var enemy = Assert.Single(ships);
        var player = career.Player;
        player.MoveTo(player.Position, 0, 0);
        player.Fit(crew: 12, guns: player.Class.Guns);
        enemy.Fit(crew: enemy.Class.Crew, guns: 0);
        enemy.MoveTo(player.Position + new Vec2(27, 0), 0, 0);
        career.Step(new Command.HoldWind(90, 0), new Command.CutClock(true), new Command.Engage(enemy.Id, false));
        enemy.MoveTo(player.Position + new Vec2(1, 0), 0, 0);
        career.Step();
        var boarders = Assert.IsType<Repel>(career.Scene);
        Assert.Contains("Boarders from", boarders.Title);
        for (var attempt = 0; attempt < 5 && career.Scene is Repel; attempt++)
            career.Choose("cut");
        Assert.Equal(RepelEnd.CutFree, boarders.Result?.End);
        Assert.True(career.AtSea);
        Assert.True((enemy.Position - player.Position).Length >= 40);
        Assert.True(career.State.GrappleRest > 0);
    }

}
