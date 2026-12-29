using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class WreckageTests
{
    // Fire across open water, making every hit do the requested kind of damage.
    private static (Career Career, Engagement Fight) Broadside(FlotsamKind kind)
    {
        var career = new Career(GameData.Rules, 7);
        career.LeavePort();
        var world = career.World;
        career.Player.MoveTo(new Vec2(-900, 0), 0, 0);
        var target = world.AddShip(GameData.Ships["merchantman"], new Vec2(-805, 0), 0, "merchantman");
        var guns = world.Tuning.Gunnery;
        var damage = guns.Shots[Shot.Round] with
        {
            Crew = kind == FlotsamKind.Swimmer ? 1 : 0, Hull = kind == FlotsamKind.Barrel ? 1 : 0,
            Guns = 0, Sails = 0, Nothing = 0,
        };
        guns = guns with { Spread = 0, FlightError = 0, Shots = new(guns.Shots) { [Shot.Round] = damage } };
        career.Step(new Command.SetTuning(world.Tuning with { Gunnery = guns }), new Command.HoldWind(0, 0),
            new Command.CutClock(true), new Command.Engage(target.Id, false), new Command.Fire());
        for (var i = 0; i < World.TicksPerSecond * 4; i++) career.Step();
        var fight = Assert.IsType<Engagement>(world.Engagement);
        Assert.NotEmpty(fight.Flotsam);
        Assert.All(fight.Flotsam, item => Assert.Equal(kind, item.Kind));
        Assert.False(career.CanSave);
        target.MoveTo(target.Position + new Vec2(160, 0), 0, 0);
        return (career, fight);
    }

    [Fact]
    public void Sail_over_gold_to_add_fifty_to_the_chest_and_plunder_once_per_barrel()
    {
        var (career, fight) = Broadside(FlotsamKind.Barrel);
        var chest = career.Company.Chest;
        var fortune = career.Company.Fortune;
        var plunder = career.State.Deeds.Plunder;
        var count = fight.Flotsam.Count;
        var barrel = fight.Flotsam[0];
        career.Player.MoveTo(barrel.Position, 0, 0);
        career.Step();
        var taken = count - fight.Flotsam.Count;
        Assert.DoesNotContain(barrel, fight.Flotsam);
        Assert.Contains(new WorldEvent.Recovered(FlotsamKind.Barrel, taken), career.World.Events);
        career.Step();
        Assert.Equal(chest + 50 * taken, career.Company.Chest);
        Assert.Equal(plunder + 50 * taken, career.State.Deeds.Plunder);
        Assert.Equal(fortune, career.Company.Fortune);
    }

    [Fact]
    public void A_swimmer_waits_for_room_then_joins_the_crew_and_draws_a_share()
    {
        var (career, fight) = Broadside(FlotsamKind.Swimmer);
        var swimmer = fight.Flotsam[0];
        var crew = career.BerthLimit;
        career.Player.Fit(crew: crew);
        career.Company.Cargo[Good.Sugar] = career.Room;
        Assert.Equal(0, career.Berths);
        career.Player.MoveTo(swimmer.Position, 0, 0);
        career.Step();
        Assert.Contains(swimmer, fight.Flotsam);
        Assert.Equal(crew, career.Player.Crew);
        career.Company.Cargo[Good.Sugar] -= .5;
        var stores = career.EatenAMonth;
        career.Step();
        Assert.DoesNotContain(swimmer, fight.Flotsam);
        Assert.Contains(new WorldEvent.Recovered(FlotsamKind.Swimmer, 1), career.World.Events);
        career.Step();
        Assert.Equal(crew + 1, career.Player.Crew);
        Assert.Equal(crew + 1, career.Company.Shares);
        Assert.Equal(crew, career.Player.FightingCrew);
        Assert.True(career.EatenAMonth > stores);
        Assert.Equal(0, career.Room);
    }

    [Fact]
    public void Debris_drifts_deterministically_and_expires_without_a_reward()
    {
        var (career, fight) = Broadside(FlotsamKind.Barrel);
        var chest = career.Company.Chest;
        var start = fight.Flotsam[0].Position;
        Assert.Equal(start, Broadside(FlotsamKind.Barrel).Fight.Flotsam[0].Position);
        career.Step();
        Assert.NotEqual(start, fight.Flotsam[0].Position);
        for (var i = 0; i < 45 * World.TicksPerSecond; i++) career.Step();
        Assert.Empty(fight.Flotsam);
        Assert.Equal(chest, career.Company.Chest);
    }

    [Fact]
    public void Silence_shortens_the_chase_while_every_actual_gun_restarts_it()
    {
        static World Chase()
        {
            var world = new World(GameData.Rules.Tuning, GameData.EmptySea, 19);
            world.AddShip(GameData.Ships["sloop"], default, 0);
            var enemy = world.AddShip(GameData.Ships["sloop"], new Vec2(160, 0), 0);
            world.Step(new Command.CutClock(true), new Command.Engage(enemy.Id, false), new Command.HoldWind(0, 0));
            enemy.MoveTo(new Vec2(world.Tuning.Engagement.EscapeRange * .83, 0), 0, 0);
            for (var i = 0; i < World.TicksPerSecond * 27; i++) world.Step();
            Assert.True(world.Engagement!.ApartFor > 0);
            return world;
        }

        var silent = Chase();
        var firing = Chase();
        firing.Step(new Command.Fire());
        Assert.Equal(0, firing.Engagement!.ApartFor);
        Assert.Equal(0, firing.Engagement.QuietSeconds);
        var discharged = 1;
        while (firing.Firing(firing.Player))
        {
            firing.Step(new Command.Fire());
            if (firing.Events.Any(e => e is WorldEvent.CannonDischarged))
            {
                discharged++;
                Assert.Equal(0, firing.Engagement.QuietSeconds);
            }
            else Assert.True(firing.Engagement.QuietSeconds > 0);
        }
        Assert.Equal(firing.Player.Guns / 2, discharged);
        for (var i = 0; i < World.TicksPerSecond * 6; i++)
        {
            silent.Step();
            firing.Step();
        }
        Assert.Null(silent.Engagement);
        Assert.NotNull(firing.Engagement);
    }

    [Fact]
    public void Better_powder_can_open_the_action_at_extended_range()
    {
        var world = new World(GameData.Rules.Tuning, GameData.EmptySea, 7);
        var player = world.AddShip(GameData.Ships["sloop"], default, 0);
        var opponent = world.AddShip(GameData.Ships["sloop"], new Vec2(world.Tuning.Engagement.FireRange * 1.1, 0), 0);
        var open = new Command.Engage(opponent.Id, true);
        world.Step(open);
        Assert.Null(world.Engagement);
        player.Effects = player.Effects with { Range = 1.15 };
        world.Step(open, new Command.Fire());
        Assert.NotNull(world.Engagement);
        Assert.Single(world.Balls);
    }
}
