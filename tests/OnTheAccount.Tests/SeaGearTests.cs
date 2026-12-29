using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class SeaGearTests
{
    private static Career AtSea()
    {
        var career = new Career(GameData.Rules, 7);
        Assert.True(career.LeavePort().Done);
        career.Player.MoveTo(career.Rules.Chart.Clear(new Vec2(0, 0)), 90, 0);
        return career;
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public void A_spyglass_brings_a_more_distant_sail_into_the_nearby_simulation(int tier, bool visible)
    {
        var career = AtSea();
        if (tier > 0) career.State.Equipment[Gear.Spyglass] = tier;
        var vessel = career.State.Vessels.First(v => v.Trade == Trade.Merchant && v.Nation == Nation.Spain);
        vessel.Lying = false;
        vessel.Position = career.Player.Position + new Vec2(1000, 0);
        vessel.Way = career.Rules.Chart.RouteFrom(vessel.Position, vessel.To);
        var restored = Career.Load(career.Rules, career.Save(), "Looking for a sail");
        restored.Step();
        var sail = restored.State.Vessels.Single(v => v.Id == vessel.Id);
        Assert.Equal(visible, sail.Ship >= 0);
        Assert.Equal(visible, (sail.Position - restored.Player.Position).Length < restored.Sight);
        Assert.Equal(career.Rules.Weather.Sight * (1 + tier * .2), restored.LookoutRange);
    }

    [Fact]
    public void Rutters_reveal_successive_groups_of_distant_settlements_and_preserve_local_landmarks()
    {
        var career = AtSea();
        var marks = career.Rules.Chart.Map.Landmarks;
        var village = marks.First(m => m.Kind == "Dutch village" && (m.Spot() - career.Player.Position).Length > career.Sight);
        var mission = marks.First(m => m.Kind == "Mission" && (m.Spot() - career.Player.Position).Length > career.Sight);
        Assert.False(career.HasLandmarkOnChart(village));
        Assert.False(career.HasLandmarkOnChart(mission));
        Assert.All(marks.Where(m => m.Kind == "Landmark"), m => Assert.True(career.HasLandmarkOnChart(m)));

        career.State.Equipment[Gear.Rutter] = 1;
        Assert.True(career.HasLandmarkOnChart(village));
        Assert.False(career.HasLandmarkOnChart(mission));

        career.State.Equipment[Gear.Rutter] = 2;
        Assert.True(career.HasLandmarkOnChart(mission));
        career.State.Equipment.Remove(Gear.Rutter);
        career.Player.MoveTo(mission.Spot(), 0, 0);
        Assert.True(career.HasLandmarkOnChart(mission));
    }

    [Fact]
    public void Weather_instruments_protect_the_flagship_near_the_edge_of_a_storm()
    {
        double HullAfter(int tier, double metresFromCenter)
        {
            var career = AtSea();
            if (tier > 0) career.State.Equipment[Gear.Barometer] = tier;
            career.World.Weather!.Brew(career.Player.Position + new Vec2(metresFromCenter, 0), 400, 40);
            career.Step();
            return career.Player.Hull;
        }

        var ordinary = HullAfter(0, 256);
        var glass = HullAfter(1, 256);
        var barometer = HullAfter(2, 256);
        Assert.True(ordinary < glass && glass < barometer);
        Assert.Equal(1, barometer);
        Assert.True(HullAfter(2, 0) < 1);
        Assert.Equal(HullAfter(0, 0), HullAfter(2, 0));
    }

    [Fact]
    public void Music_eases_voyage_weariness_but_does_not_relieve_hunger()
    {
        var career = AtSea();
        career.Company.Began = -280;
        career.Company.Hungry = 2;
        var hungry = career.MoraleCauses.Single(c => c.Why == "They are hungry");
        var ordinary = career.MoraleTarget;

        career.State.Equipment[Gear.Instrument] = 1;
        var fiddle = career.MoraleTarget;
        career.State.Equipment[Gear.Instrument] = 2;
        Assert.True(ordinary < fiddle && fiddle < career.MoraleTarget);
        Assert.Contains(hungry, career.MoraleCauses);

        career.Company.Began = career.Day;
        Assert.DoesNotContain(career.MoraleCauses, c => c.Why.Contains("concertina", StringComparison.Ordinal));
    }
}
