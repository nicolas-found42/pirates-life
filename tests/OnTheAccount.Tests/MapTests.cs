using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class MapTests
{
    private static readonly Chart Chart = GameData.Chart;
    private static readonly SeaData Sea = SeaData.Of(Chart);

    // Keep every hull on the original tight passages. The full chart also gets a clearance
    // survey of every leg, and the longer real-time voyages can run as a separate soak.
    private static readonly string[] PilotPorts = Environment.GetEnvironmentVariable("FULL_SAIL") == "1"
        ? [.. Chart.Map.Harbours.Keys] : ["portRoyal", "santiago", "baracoa", "petitGoave", "portDePaix", "tortuga"];

    public static TheoryData<string, string> Voyages
    {
        get
        {
            var all = new TheoryData<string, string>();
            foreach (var ship in GameData.Ships.Keys)
                foreach (var from in PilotPorts) all.Add(ship, from);
            return all;
        }
    }

    /// <summary>Sails a ship to a place the way the game's own captains do.</summary>
    private static (Ship Ship, double Seconds, bool Arrived, int Ashore, int Shallow) Sail(string kind, string from, string to, double windFrom, double limit = 420)
    {
        var world = new World(GameData.Tuning with { Wind = GameData.Tuning.Wind with { Gusts = 0 } }, Sea, 5);
        var route = Chart.Route(from, to).ToArray();
        world.AddShip(GameData.Ships["sloop"], new Vec2(-1500, 400), 0); // the player, out of the way
        var ship = world.AddShip(GameData.Ships[kind], route[0], Chart.Map.Harbours[from].Seaward, kind);
        var captain = world.AddCaptain(ship, Behaviour.Trader);
        captain.Bound = to;
        world.Step(new Command.HoldWind(windFrom, 1));
        var (ashore, shallow) = (0, 0);
        while (!captain.Finished && world.Tick < limit * World.TicksPerSecond)
        {
            world.Step();
            if (ship.Ashore) ashore++;
            if (ship.InShoals) shallow++;
        }

        return (ship, world.Tick * World.TickSeconds, captain.Finished, ashore, shallow);
    }

    [Theory, MemberData(nameof(Voyages))]
    public void Every_ship_can_sail_the_pilot_passages_without_grounding(string ship, string from)
    {
        Parallel.ForEach(PilotPorts.Where(k => k != from), to =>
        {
            var (_, _, arrived, ashore, shallow) = Sail(ship, from, to, 90, PilotPorts.Length > 6 ? 2400 : 420);
            Assert.True(arrived, $"{ship} never got from {from} to {to}");
            Assert.True(ashore == 0, $"{ship} ran ashore between {from} and {to}");
            if (GameData.Ships[ship].Draught != Draught.Shallow) Assert.True(shallow < 30, $"{ship} spent {shallow} ticks in shallows between {from} and {to}");
        });
    }

    [Theory, InlineData("sloop"), InlineData("brigantine"), InlineData("merchantman")]
    public void The_windward_passage_is_slow_against_the_wind_but_never_shut(string ship)
    {
        // From Santiago round to Tortuga is dead to windward in the trades, and back is a run.
        for (var wind = 60; wind <= 120; wind += 30)
        {
            var there = Sail(ship, "santiago", "tortuga", wind);
            var back = Sail(ship, "tortuga", "santiago", wind);
            Assert.True(there.Arrived && back.Arrived, $"{ship} in a wind from {wind}");
            Assert.InRange(there.Seconds / back.Seconds, 1.25, 6);
        }
    }

    [Theory, InlineData("fluyt"), InlineData("west_indiaman"), InlineData("treasure_galleon")]
    public void A_square_rigger_can_tack_past_the_bank_outside_Petit_Goave(string kind)
    {
        foreach (var wind in new[] { 60, 90, 120 })
        {
            var voyage = Sail(kind, "tortuga", "petitGoave", wind);
            Assert.True(voyage.Arrived, $"{kind} in a wind from {wind}");
            Assert.Equal(0, voyage.Ashore);
            if (GameData.Ships[kind].Draught != Draught.Shallow) Assert.Equal(0, voyage.Shallow);
        }
    }

    [Fact]
    public void Every_port_and_passage_has_a_navigable_route_to_every_other_one()
    {
        Assert.True(Chart.Map.Harbours.Count >= 45);
        foreach (var from in Chart.Places.Keys)
            foreach (var to in Chart.Places.Keys.Where(k => k != from))
            {
                var route = Chart.Route(from, to);
                Assert.Equal(Chart.Places[from], route[0]);
                Assert.Equal(Chart.Places[to], route[^1]);
                for (var i = 1; i < route.Count; i++)
                {
                    var gap = route[i] - route[i - 1];
                    for (var n = 0; n < gap.Length; n += 4)
                    {
                        var at = route[i - 1] + gap * (n / gap.Length);
                        if (Chart.FromShoal(at) < 1) Assert.Fail($"{from} to {to} crosses shoals at {at}");
                    }
                }
            }
    }

    [Fact]
    public void Harbours_float_any_ship_and_towns_stand_on_the_shore()
    {
        foreach (var (key, harbour) in Chart.Map.Harbours)
        {
            Assert.True(Chart.FromShoal(harbour.Anchorage()) > 10, $"{key} is too shallow");
            Assert.InRange(Chart.FromShore(harbour.Town()), -6, 6);
        }
    }

    [Fact]
    public void Shallows_let_a_sloop_through_and_punish_a_merchantman()
    {
        var bank = Chart.Map.Banks.First(b => b.Name == "Formigas Bank");
        (double Hull, double Speed) Cross(string kind)
        {
            var world = new World(GameData.Tuning with { Wind = GameData.Tuning.Wind with { Gusts = 0 } }, Sea, 5);
            // Cross the shoal north of the exposed reef at the bank's centre.
            world.AddShip(GameData.Ships[kind], new Vec2(bank.X + bank.Radius, bank.Z - 42), 270);
            world.Step(new Command.HoldWind(90, 1), new Command.CutClock(true), new Command.SetClock(ClockSpeed.Engagement));
            var slowest = double.MaxValue;
            for (var i = 0; i < 15 * World.TicksPerSecond; i++)
            {
                world.Step();
                if (i > 300) slowest = Math.Min(slowest, world.Player.Speed);
            }

            return (world.Player.Hull, slowest);
        }

        var (sloop, merchantman) = (Cross("sloop"), Cross("merchantman"));
        Assert.Equal(1, sloop.Hull);
        Assert.InRange(merchantman.Hull, 0.5, 0.97);
        Assert.True(merchantman.Speed < sloop.Speed * 0.6, $"{merchantman.Speed} against {sloop.Speed}");
    }

    [Fact]
    public void Nobody_sails_off_the_map()
    {
        var world = new World(GameData.Tuning, Sea, 5);
        world.AddShip(GameData.Ships["sloop"], new Vec2(Chart.Map.East - 100, -1550), 90);
        for (var i = 0; i < 30 * World.TicksPerSecond; i++) world.Step();
        Assert.True(world.Player.Position.X <= Chart.Map.East);
        for (var i = 0; i < 30 * World.TicksPerSecond; i++) world.Step(new Command.SetHelm(world.Player.Id, Angles.Wrap180(200 - world.Player.Heading) / 10));
        Assert.True(world.Player.Position.X < Chart.Map.East - 50, "stuck on the edge");
    }
}
