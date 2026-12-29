using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class BarmaidTests
{
    private const string Harbour = "tortuga";
    private const string Destination = "baracoa";

    [Fact]
    public void Reports_name_actual_local_vessels_and_describe_their_cargo_or_purpose()
    {
        var career = HarbourCareer();
        var cargo = AtSea(career, Trade.Merchant, 400);
        cargo.Cargo[Good.Luxuries] = 12;
        var poor = AtSea(career, Trade.Merchant, 100);
        // Give the poorer ship fewer tons of a cheaper good.
        poor.Cargo[Good.Provisions] = 12;
        var transport = AtSea(career, Trade.Warship, 450);
        transport.Dispatch = new Dispatch(Destination, Consignment.Soldiers, null);
        var pirate = AtSea(career, Trade.Pirate, 500);
        var distant = AtSea(career, Trade.Merchant, 8000);
        distant.Cargo[Good.Luxuries] = 1000;
        var berthed = AtSea(career, Trade.Merchant, 100);
        berthed.Lying = true;
        berthed.Cargo[Good.Luxuries] = 1000;

        var reports = career.BarmaidLeads().ToDictionary(lead => lead.Kind);

        Assert.Equal(3, reports.Count);
        Assert.Equal(cargo.Id, reports[BarmaidLeadKind.Cargo].VesselId);
        Assert.Contains("12 tons of luxuries", reports[BarmaidLeadKind.Cargo].Detail, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(transport.Id, reports[BarmaidLeadKind.Transport].VesselId);
        Assert.Contains("reinforcements", reports[BarmaidLeadKind.Transport].Detail);
        Assert.Equal(pirate.Id, reports[BarmaidLeadKind.Pirate].VesselId);
        Assert.All(reports.Values, report =>
        {
            Assert.Equal(Destination, report.To);
            Assert.Contains(career.PlaceName(Destination), career.BarmaidLeadText(report));
            Assert.Contains(report.Ship, career.BarmaidLeadText(report));
            Assert.True(career.IsBarmaidLeadCurrent(report));
        });
        Assert.Equal(reports.Values.ToArray(), career.BarmaidLeads().ToArray());
    }

    [Theory]
    [InlineData(Consignment.Soldiers)]
    [InlineData(Consignment.Settlers)]
    [InlineData(Consignment.Payroll)]
    public void A_transport_lead_ends_if_the_dispatch_is_lost_or_the_ship_hides_in_another_port(Consignment purpose)
    {
        var career = HarbourCareer();
        var vessel = AtSea(career, Trade.Warship, 80);
        vessel.Dispatch = new Dispatch(Destination, purpose, null);
        var lead = Assert.Single(career.BarmaidLeads());
        Assert.Equal(purpose, lead.Transport);

        vessel.Dispatch = new Dispatch(Harbour, purpose, null);
        Assert.Empty(career.BarmaidLeads());
        Assert.False(career.IsBarmaidLeadCurrent(lead));
        vessel.Dispatch = null;
        Assert.False(career.IsBarmaidLeadCurrent(lead));
    }

    [Fact]
    public void A_recorded_sighting_stays_fixed_and_expires_when_the_ship_unloads_or_leaves_on_another_passage()
    {
        var career = HarbourCareer();
        var vessel = AtSea(career, Trade.Merchant, 400);
        vessel.Cargo[Good.Luxuries] = 12;
        var lead = Assert.Single(career.BarmaidLeads());
        var text = career.BarmaidLeadText(lead);
        vessel.Position += new Vec2(100, 300);
        Assert.NotEqual(vessel.Position, lead.Position);
        Assert.True(career.IsBarmaidLeadCurrent(lead));
        Assert.Equal(text, career.BarmaidLeadText(lead));
        vessel.Harried = true;
        Assert.True(career.IsBarmaidLeadCurrent(lead));

        vessel.Lying = true;
        Assert.False(career.IsBarmaidLeadCurrent(lead));
        vessel.Lying = false;
        vessel.SailsOn += 10;
        Assert.False(career.IsBarmaidLeadCurrent(lead));

        var next = Assert.Single(career.BarmaidLeads());
        vessel.Cargo.Clear();
        Assert.False(career.IsBarmaidLeadCurrent(next));
        Assert.Empty(career.BarmaidLeads());
    }

    [Fact]
    public void A_transport_you_have_promised_to_guard_no_longer_appears_as_a_target()
    {
        var career = HarbourCareer();
        var vessel = AtSea(career, Trade.Warship, 150);
        vessel.Dispatch = new Dispatch(Destination, Consignment.Soldiers, null);
        var lead = Assert.Single(career.BarmaidLeads());
        var escort = new Mission
        {
            Id = career.State.NextMission++, Kind = Errand.Escort, Giver = Giver.Governor, For = vessel.Nation,
            From = Harbour, To = Destination, Title = $"See the {vessel.Name} in", Story = "",
            Vessel = vessel.Id, Pay = 50, Standing = 2, Days = 30, State = Progress.Offered,
        };
        career.State.Missions.Add(escort);
        Assert.True(career.IsBarmaidLeadCurrent(lead));
        escort.State = Progress.Taken;
        Assert.False(career.IsBarmaidLeadCurrent(lead));
        Assert.Empty(career.BarmaidLeads());
    }

    [Fact]
    public void Even_a_vessel_still_at_sea_outlives_an_old_sighting()
    {
        var career = HarbourCareer();
        AtSea(career, Trade.Pirate, 800);
        var first = Assert.Single(career.BarmaidLeads());

        career.World.Skip(31);
        Assert.False(career.IsBarmaidLeadCurrent(first));
        var recent = Assert.Single(career.BarmaidLeads());
        Assert.Equal(first.VesselId, recent.VesselId);
        Assert.True(career.IsBarmaidLeadCurrent(recent));
    }

    [Fact]
    public void Specialist_report_prefers_a_job_you_are_missing_and_ends_when_the_passenger_leaves()
    {
        var career = HarbourCareer();
        var candidates = career.Rules.Data.Officers.Roster.Where(pair => pair.Value.Passenger).DistinctBy(pair => pair.Value.Job).Take(2).ToArray();
        Assert.Equal(2, candidates.Length);
        var near = AtSea(career, Trade.Merchant, 80);
        near.Passenger = candidates[0].Key;
        var next = AtSea(career, Trade.Merchant, 180);
        next.Passenger = candidates[1].Key;
        var first = Assert.Single(career.BarmaidLeads());
        Assert.Equal(BarmaidLeadKind.Specialist, first.Kind);
        Assert.Equal(near.Id, first.VesselId);

        career.State.Officers.Add(career.SpecialistAboard(near)!);
        var second = Assert.Single(career.BarmaidLeads());
        Assert.Equal(next.Id, second.VesselId);
        Assert.Equal(candidates[1].Key, second.Passenger);
        Assert.Contains(candidates[1].Value.Name, second.Detail);
        next.Passenger = null;
        Assert.False(career.IsBarmaidLeadCurrent(second));
    }

    [Fact]
    public void You_cannot_request_fresh_tavern_intelligence_while_underway()
    {
        var career = HarbourCareer();
        var vessel = AtSea(career, Trade.Pirate, 500);
        var lead = Assert.Single(career.BarmaidLeads());
        Assert.Equal(vessel.Id, lead.VesselId);

        career.State.InPort = null;
        Assert.Empty(career.BarmaidLeads());
        Assert.True(career.IsBarmaidLeadCurrent(lead));
        career.State.Vessels.Remove(vessel);
        Assert.False(career.IsBarmaidLeadCurrent(lead));
    }

    private static Career HarbourCareer()
    {
        var career = NationTests.Start();
        foreach (var vessel in career.State.Vessels) vessel.Lying = true;
        return career;
    }

    private static Vessel AtSea(Career career, Trade trade, double metres)
    {
        var vessel = career.State.Vessels.First(v => v.Trade == trade && v.Lying);
        var here = career.Rules.Chart.Aim(Harbour);
        vessel.From = Harbour;
        vessel.To = Destination;
        vessel.Position = here + new Vec2(metres, 0);
        vessel.Way = [here, career.Rules.Chart.Aim(Destination)];
        vessel.Cargo.Clear();
        vessel.Dispatch = null;
        vessel.Lying = false;
        return vessel;
    }
}
