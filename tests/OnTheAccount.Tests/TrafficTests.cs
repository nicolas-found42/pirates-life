using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class TrafficTests
{
    private static Career Start(ulong seed = 7) => new(GameData.Rules, seed);

    [Fact]
    public void Ten_years_go_by_without_the_sea_emptying_or_overflowing()
    {
        Parallel.For(1, 6, seed =>
        {
            var career = Start((ulong)seed);
            var traffic = GameData.Rules.Data.Traffic;
            var full = traffic.Merchants.Values.Sum() + traffic.Warships.Values.Sum();
            var (seen, months) = (0, 0);
            Dictionary<string, int> empty = [];
            for (; months < 120; months++)
            {
                career.Pass(30.4);
                Assert.InRange(career.State.Vessels.Count, full * 0.6, full);
                Assert.Equal(full, career.State.Vessels.Count + career.State.Replacements.Count);
                seen += career.State.Vessels.Count(v => !v.Lying);
                foreach (var (key, port) in career.State.Ports)
                    foreach (var (good, tons) in port.Stores)
                    {
                        Assert.InRange(tons, 0, GameData.Rules.Data.Towns[key].Stores[good].Usual * 6);
                        if (tons < 1) empty[$"{key} {good}"] = empty.GetValueOrDefault($"{key} {good}") + 1;
                    }
            }

            Assert.True(seen / (double)months > full * 0.35, $"only {seen / (double)months:0.0} ships at sea on average");
            Assert.All(empty, e => Assert.True(e.Value < 40, $"{e.Key} was out of stock for {e.Value} months"));
        });
    }

    [Fact]
    public void Following_a_merchant_shows_her_arrive_and_unload()
    {
        var career = Start();
        Vessel? merchant = null;
        while (merchant is null)
        {
            career.Pass(1);
            merchant = career.State.Vessels.Find(v => v is { Trade: Trade.Merchant, Lying: false } && v.Laden > 20 && career.Rules.Data.Towns.ContainsKey(v.To));
        }

        // Keep the player close to her, as a data ship and then as a real one, until she gets in.
        var (to, good, tons) = (merchant.To, merchant.Cargo.MaxBy(c => c.Value).Key, merchant.Cargo.Max(c => c.Value));
        career.State.Peace = double.MaxValue;
        career.LeavePort();
        for (var i = 0; i < 400 * World.TicksPerSecond && !merchant.Lying; i++)
        {
            if (i % 60 == 0) career.Player.MoveTo(career.Rules.Chart.Clear(merchant.Position + new Vec2(120, 90)), 0, 0);
            career.Step();
        }

        Assert.True(merchant.Lying, $"{merchant.Kind} from {merchant.From} to {merchant.To} stopped at {merchant.Position}, bound for {career.Rules.Chart.Places[merchant.To]}, afloat {career.State.Vessels.Contains(merchant)}, ship {merchant.Ship}");
        Assert.Equal(-1, merchant.Ship);
        Assert.Equal(tons, career.State.Ports[to].Landings[good].Tons, 0);
        Assert.Contains(career.Log, l => l.Kind == LogKind.Trade && l.Text.StartsWith($"The {merchant.Name} unloads at"));
    }

    [Theory, InlineData("santiago", Good.Cloth), InlineData("petitGoave", Good.Luxuries), InlineData("portRoyal", Good.Tobacco)]
    public void Cutting_a_port_off_raises_its_prices(string port, Good good)
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var (open, delivered) = ApproachMarket(port, good, seed, cut: false);
            var (closed, heldOutside) = ApproachMarket(port, good, seed, cut: true);
            var tons = open.Ask(port, good).UsualStore / 2;

            Assert.True(delivered.Lying);
            Assert.Equal(port, delivered.From);
            Assert.Empty(delivered.Cargo);
            Assert.Equal(tons, open.State.Ports[port].Landings[good].Tons);
            Assert.Equal(delivered.Name, open.State.Ports[port].Landings[good].Ship);

            Assert.False(heldOutside.Lying);
            Assert.Equal(port, heldOutside.To);
            Assert.Equal(tons, heldOutside.Cargo[good]);
            Assert.False(closed.State.Ports[port].Landings.ContainsKey(good));

            var supplied = open.Ask(port, good);
            var cutOff = closed.Ask(port, good);
            Assert.Equal(tons, supplied.Store - cutOff.Store, 6);
            Assert.True(cutOff.Buy > supplied.Buy * 1.4,
                $"Seed {seed}: {supplied.Buy:0} when the merchant lands, {cutOff.Buy:0} when she's held outside");
        }
    }

    private static (Career Career, Vessel Ship) ApproachMarket(string port, Good good, ulong seed, bool cut)
    {
        var career = Start(seed);
        Assert.True(career.LeavePort().Done);
        var chart = career.Rules.Chart;
        var dock = chart.Places[port];
        var approach = dock + Vec2.FromBearing(chart.Map.Harbours[port].Seaward, 2);
        var tons = career.Ask(port, good).UsualStore / 2;
        var merchant = career.State.Vessels.First(v => v.Trade == Trade.Merchant && v.From != port && career.Rules.Ships[v.Kind].Hold >= tons);
        career.State.Ports[port].Stores[good] = tons;
        merchant.Cargo.Clear();
        merchant.Cargo[good] = tons;
        (merchant.Lying, merchant.To, merchant.Position, merchant.Way, merchant.Along) = (false, port, approach, [approach, dock], 0);
        merchant.Dispatch = null;

        career.Player.MoveTo(dock, 0, 0);
        if (cut)
            career.State.Missions.Add(new Mission
            {
                Id = career.State.NextMission++, Kind = Errand.Blockade, Giver = Giver.Governor,
                For = Nation.Pirates, Against = career.RulerOf(port), From = "tortuga", To = port,
                Title = "Blockade", Story = "Keep ships outside the harbour.", Pay = 0, Standing = 0,
                Days = 20, Until = career.Day + 20, State = Progress.Taken, Along = 1,
            });

        // A half day carries the distant ship into harbour before the daily economy or raid update.
        career.Pass(.5);
        return (career, merchant);
    }

    [Theory, InlineData("santiago", Good.Cloth), InlineData("petitGoave", Good.Luxuries), InlineData("portRoyal", Good.Tobacco)]
    public void A_long_shipping_cut_raises_prices_across_working_markets(string port, Good good)
    {
        const int days = 240;
        const int sampleFrom = days / 2;
        const int sampleEvery = 30;
        var careers = new (double Supplied, double CutOff, bool ReceivedCargo)[16];

        Parallel.For(0, careers.Length, index =>
        {
            var seed = (ulong)(index + 1);
            var open = Start(seed);
            var closed = Start(seed);
            double supplied = 0, cutOff = 0;
            for (var day = 1; day <= days; day++)
            {
                open.Pass(1);
                closed.Pass(1);
                // Remove inbound traffic to isolate this market over a longer period than a mission lasts.
                foreach (var vessel in closed.State.Vessels.Where(v => v.To == port && !v.Lying).ToArray())
                    closed.Lose(vessel);

                if (day < sampleFrom || day % sampleEvery != 0) continue;
                supplied += open.Ask(port, good).Buy;
                cutOff += closed.Ask(port, good).Buy;
            }

            Assert.False(closed.State.Ports[port].Landings.ContainsKey(good), $"A shipment reached {port} in cut-off seed {seed}");
            careers[index] = (supplied, cutOff, open.State.Ports[port].Landings.ContainsKey(good));
        });

        Assert.Contains(careers, sample => sample.ReceivedCargo);
        var samples = careers.Length * ((days - sampleFrom) / sampleEvery + 1);
        var supplied = careers.Sum(sample => sample.Supplied) / samples;
        var cutOff = careers.Sum(sample => sample.CutOff) / samples;
        Assert.True(cutOff > supplied * 1.4,
            $"{port} {good}: {supplied:0.0} with ships coming in, {cutOff:0.0} without across {samples} quotes");
    }

    [Fact]
    public void Attacking_a_nation_makes_it_hostile_and_there_is_a_way_back()
    {
        var career = Start();
        career.State.Standing[Nation.Spain] = -30;
        career.LeavePort();
        var chart = career.Rules.Chart;
        var spaniard = career.State.Vessels.First(v => v.Nation == Nation.Spain && v.Trade == Trade.Merchant);
        Lay(career, spaniard, new Vec2(400, -1000), new Vec2(120, 0));
        career.Step(new Command.Engage(spaniard.Ship, WithGunfire: false));
        Assert.True(career.State.Standing[Nation.Spain] < -30);
        Assert.True(career.State.Standing[Nation.France] > 0, "her enemies should think better of you");
        Assert.Contains(career.Log, l => l.Kind == LogKind.Nation && l.Text.StartsWith("Spain: worse. You attacked the"));

        career.State.Standing[Nation.Spain] = -45;
        Assert.NotNull(career.Refusal("santiago"));
        Assert.Null(career.Refusal("tortuga"));

        // Money settles it, through the go-between.
        career.World.EndEngagement();
        career.Player.MoveTo(chart.Places["tortuga"], 0, 0);
        Assert.True(career.EnterPort().Done);
        career.Company.Fortune = 5000;
        Assert.True(career.PayFine(Nation.Spain).Done);
        Assert.Null(career.Refusal("santiago"));

        // So does time.
        career.State.Standing[Nation.Spain] = -45;
        career.Company.Cargo[Good.Provisions] = 40;
        career.Pass(300);
        Assert.Null(career.Refusal("santiago"));
    }

    [Fact]
    public void Warships_come_after_you_only_once_their_nation_wants_you()
    {
        bool Chased(double standing)
        {
            var career = Start();
            career.State.Standing[Nation.England] = standing;
            career.State.Peace = 0;
            career.LeavePort();
            career.State.Vessels.RemoveAll(v => v.Nation != Nation.England);
            var warship = career.State.Vessels.First(v => v.Trade == Trade.Warship);
            Lay(career, warship, new Vec2(400, -1000), new Vec2(300, 0));
            for (var i = 0; i < 12 * World.TicksPerSecond; i++)
            {
                career.Step();
                if (career.World.Engagement is { } fight) return fight.StartedBy == career.World.Find(warship.Ship);
            }

            return false;
        }

        Assert.False(Chased(0));
        Assert.True(Chased(-60));
    }

    /// <summary>Puts the player and a ship from the traffic within sight of each other.</summary>
    internal static void Lay(Career career, Vessel vessel, Vec2 at, Vec2 apart, string? destination = null)
    {
        career.Player.MoveTo(at, 90, 5);
        if (vessel.Ship >= 0) career.World.Find(vessel.Ship)!.MoveTo(at + apart, 90, 5);
        else
        {
            destination ??= vessel.Nation switch { Nation.England => "portRoyal", Nation.Spain => "santiago", _ => "tortuga" };
            (vessel.Lying, vessel.To, vessel.Position) = (false, destination, at + apart);
            (vessel.Way, vessel.Along) = (career.Rules.Chart.RouteFrom(vessel.Position, vessel.To), 0);
        }

        career.State.UntilLooked = 0;
        career.Step();
        Assert.True(vessel.Ship >= 0, "she didn't appear");
        career.World.Find(vessel.Ship)!.MoveTo(at + apart, 90, 5);
    }
}
