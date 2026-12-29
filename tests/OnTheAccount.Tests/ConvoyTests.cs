using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class ConvoyTests
{
    [Fact]
    public void Spanish_ships_gather_and_sail_with_silver_and_only_nearby_ports_have_a_lead()
    {
        var (career, ships, originalGold) = BuildConvoy(1691);
        var convoy = Assert.IsType<SilverConvoy>(career.State.SilverConvoy);
        Assert.Equal(2, convoy.Transports.Count);
        Assert.NotNull(convoy.Escort);
        Assert.All(ships, ship => Assert.True(convoy.Includes(ship.Id)));
        Assert.All(ships.Where(ship => ship.Trade == Trade.Merchant), ship => Assert.Equal(originalGold[ship.Id] + 6000, ship.Gold));
        Assert.Null(career.SilverConvoyLead);

        Assert.True(NationTests.Call(career, "puertoEspana").Done);
        Assert.False(career.AskAboutSilverConvoy().Done);
        Assert.True(NationTests.Call(career, "santiago").Done);
        Assert.True(career.AskAboutSilverConvoy().Done);
        var lead = Assert.IsType<SilverConvoyLead>(career.SilverConvoyLead);
        Assert.Equal(("santiago", "havana", 3), (lead.From, lead.To, lead.Ships));

        career.Pass(1);
        Assert.All(ships, ship => Assert.True(!ship.Lying && ship.To == "havana"));
        Assert.Equal(SilverConvoyLeg.Coasting, convoy.Leg);
        Assert.Equal(lead, career.SilverConvoyLead);
        var loaded = Career.Load(career.Rules, career.Save(), "Silver convoy under way");
        Assert.Equal(lead, loaded.SilverConvoyLead);
        Assert.Equal(convoy.Leg, loaded.State.SilverConvoy!.Leg);
        foreach (var ship in ships)
            Assert.Equal(ship.Way, loaded.State.Vessels.Single(vessel => vessel.Id == ship.Id).Way);
        Assert.True(loaded.AskAboutSilverConvoy().Done);
        Assert.Equal("havana", loaded.SilverConvoyLead!.To);
    }

    [Fact]
    public void The_lookout_reports_only_visible_ships_and_the_pilot_can_follow_the_last_leg()
    {
        var (career, ships, _) = BuildConvoy(1715);
        Jump(career, new DateOnly(1715, 7, 23));
        career.Pass(1);
        Assert.True(career.LeavePort().Done);
        var at = career.Rules.Chart.Clear(new Vec2(0, 0));
        TrafficTests.Lay(career, ships[0], at, new Vec2(140, 0), "florida");
        var lead = Assert.IsType<SilverConvoyLead>(career.SilverConvoyLead);
        Assert.Equal(("havana", "florida", 1, "Your lookout"), (lead.From, lead.To, lead.Ships, lead.Source));
        Assert.Equal(ships[0].Name, lead.Vessel);
        Assert.NotNull(lead.SeenAt);
        Assert.Equal(lead, Career.Load(career.Rules, career.Save(), "lookout report").SilverConvoyLead);
        Assert.True(career.PassageDays(lead.To) > 0);
        career.Player.MoveTo(career.Rules.Chart.Aim(lead.To), 0, 0);
        Assert.Equal("Passage reached", new PassagePilot(lead.To).Stop(career.World));
    }

    [Fact]
    public void The_1715_wreck_only_offers_silver_still_aboard_the_lost_transports()
    {
        var (career, ships, _) = BuildConvoy(1715);
        var convoy = Assert.IsType<SilverConvoy>(career.State.SilverConvoy);
        var taken = ships.First(ship => ship.Trade == Trade.Merchant);
        var other = ships.Last(ship => ship.Trade == Trade.Merchant);
        Assert.Equal(SilverConvoyLeg.Gathering, convoy.Leg);
        Assert.Empty(career.State.FleetSilverLoaded);
        Assert.Equal("silver convoy transport", career.Purpose(taken));
        Jump(career, new DateOnly(1715, 7, 23));
        career.Pass(1);
        Assert.Equal(SilverConvoyLeg.Outbound, convoy.Leg);
        Assert.Equal(2, career.State.FleetSilverLoaded.Count);
        Assert.Equal("carrying silver bullion", career.Purpose(taken));
        var headcount = career.State.Vessels.Count + career.State.Replacements.Count;
        career.Lose(taken);
        Jump(career, new DateOnly(1715, 7, 30));
        career.Pass(1);
        var wreck = Assert.IsType<TreasureHunt>(career.State.FleetWreck);
        Assert.Equal(6000, career.TreasureValue(wreck));
        Assert.DoesNotContain(other, career.State.Vessels);
        Assert.Null(career.State.SilverConvoy);
        Assert.Equal(headcount, career.State.Vessels.Count + career.State.Replacements.Count);
        var loaded = Career.Load(career.Rules, career.Save(), "After the hurricane");
        Assert.Equal(6000, loaded.TreasureValue(loaded.State.FleetWreck!));
    }

    [Fact]
    public void No_silver_is_available_to_divers_when_both_vaults_have_been_emptied()
    {
        var (career, ships, _) = BuildConvoy(1715);
        Jump(career, new DateOnly(1715, 7, 23));
        career.Pass(1);
        foreach (var ship in ships.Where(v => v.Trade == Trade.Merchant))
        {
            Assert.True(ship.Gold >= 6000);
            ship.Gold = 0; // The prize crew took the contents and released the transport.
            Assert.Equal("silver convoy transport", career.Purpose(ship));
        }
        var restored = Career.Load(career.Rules, career.Save(), "Released convoy");
        Jump(restored, new DateOnly(1715, 7, 30));
        restored.Pass(1);
        var wreck = Assert.IsType<TreasureHunt>(restored.State.FleetWreck);
        Assert.Equal(0, restored.TreasureValue(wreck));
        Assert.DoesNotContain(wreck, restored.TreasureCourses);
    }

    [Fact]
    public void Blockaded_arrival_waits_and_a_changed_stop_redirects_survivors_across_reload()
    {
        var (c, ships, _) = BuildConvoy(1691);
        var convoy = Assert.IsType<SilverConvoy>(c.State.SilverConvoy);
        convoy.Stops.Insert(1, "cartagena");
        c.Pass(1);
        Assert.All(ships, ship => Assert.Equal("cartagena", ship.To));
        Assert.True(NationTests.Call(c, "santiago").Done);
        Assert.True(c.AskAboutSilverConvoy().Done);
        var original = Assert.IsType<SilverConvoyLead>(c.SilverConvoyLead);
        Assert.NotNull(original.SeenAt);
        Assert.Equal("cartagena", original.To);
        Assert.True(c.LeavePort().Done);

        c.State.Ports["cartagena"].Ruler = Nation.France;
        c.Pass(1);
        Assert.True(c.SilverConvoyLead!.Changed);
        Assert.True(c.SilverLeadStale(c.SilverConvoyLead));
        Assert.All(ships, ship =>
        {
            Assert.Equal("havana", ship.To);
            Assert.Equal(c.Rules.Chart.Aim("havana"), ship.Way[^1]);
        });
        var lost = ships.First(ship => ship.Trade == Trade.Merchant);
        c.Lose(lost, byPlayer: true);
        var restored = Career.Load(c.Rules, c.Save(), "redirected surviving ships");
        var resumed = Assert.IsType<SilverConvoy>(restored.State.SilverConvoy);
        Assert.Equal(convoy.Transports, resumed.Transports);
        Assert.DoesNotContain(lost.Id, resumed.Transports);
        Assert.All(resumed.Transports, id => Assert.Equal("havana", restored.State.Vessels.Single(v => v.Id == id).To));
        Assert.True(restored.SilverLeadStale(restored.SilverConvoyLead!));
        Assert.Equal("havana", restored.SilverConvoyLead!.RedirectedTo);
        Assert.Equal(resumed.Year, restored.State.LastSilverConvoyYear);

        restored.Stand(c.Rules.Chart.Aim("havana"), 0);
        restored.State.Missions.Add(new Mission
        {
            Id = restored.State.NextMission++, Kind = Errand.Blockade, Giver = Giver.Governor, For = Nation.France,
            Against = Nation.Spain, From = "tortuga", To = "havana", Title = "Blockade", Story = "Keep the roadstead closed.",
            Pay = 0, Standing = 0, Days = 2, Until = restored.Day + 10, State = Progress.Taken, Along = 1
        });
        Assert.Contains("hold", restored.SilverSeasonReport());
    }

    private static (Career Career, Vessel[] Ships, Dictionary<int, double> Gold) BuildConvoy(int year)
    {
        var career = NationTests.Start();
        var assembly = year == 1715 ? "havana" : "santiago";
        var harbour = career.Rules.Chart.Places[assembly];
        var ships = career.State.Vessels.Where(v => v.Nation == Nation.Spain && v.Trade == Trade.Merchant).Take(2)
            .Append(career.State.Vessels.First(v => v.Nation == Nation.Spain && v.Trade == Trade.Warship)).ToArray();
        career.State.Vessels.ForEach(v => v.SailsOn = v.Nation == Nation.Spain ? double.MaxValue : v.SailsOn);
        foreach (var ship in ships)
        {
            ship.Lying = true;
            ship.From = assembly;
            ship.To = assembly;
            ship.SailsOn = 0;
            ship.Position = harbour;
            ship.Way = [];
            career.State.Missions.RemoveAll(m => m.Vessel == ship.Id);
        }

        Jump(career, new DateOnly(year, 3, 31));
        var gold = ships.ToDictionary(ship => ship.Id, ship => ship.Gold);
        career.Pass(1);
        return (career, ships, gold);
    }

    private static void Jump(Career career, DateOnly date)
    {
        var day = date.DayNumber - new DateOnly(career.Rules.Data.Start.Year, 3, 1).DayNumber;
        career.World.Skip(day - career.Day);
        career.State.Calendar = day;
        career.State.Moved = day;
    }
}
