namespace OnTheAccount.Sim;

public sealed partial class Career
{
    // Every crown needs a home for its fleets, couriers, pardons and outstanding rewards.
    // Its last port may still be plundered or ransomed.
    public bool CanChangeRuler(string port) => IsActivePort(port) && IsCrown(RulerOf(port)) && Homes(RulerOf(port)).Length > 1;

    private Vec2? RefugeFor(Vessel vessel) => Rules.Chart.Map.Harbours
        .Where(h => IsActivePort(h.Key) && (RulerOf(h.Key) == vessel.Nation || vessel.Nation == Nation.Pirates && Town(h.Key).Haven))
        .Select(h => (Vec2?)h.Value.Anchorage()).MinBy(h => (h!.Value - vessel.Position).Length);

    private void ChangeRuler(string port, Nation nation, bool playerLanding = true)
    {
        if (!CanChangeRuler(port) || !IsCrown(nation) || RulerOf(port) == nation)
            throw new InvalidOperationException("This town cannot change hands.");
        var town = State.Ports[port];
        town.Ruler = nation == Rules.Data.Towns[port].Nation ? null : nation;
        town.Governor = $"The {Adjective(nation)} governor ({Date.Year})";
        town.Leaning = Leaning.None;
        town.TreatyUntil = town.Heat = town.Inspection = 0;
        Record(town, $"{PlaceName(port)} now answers to {The(nation)}");
        if (playerLanding) State.Notebook[port] = WriteReport(port, "Your own landing");

        // Political instructions die with the old administration. Freight and rescue
        // still matter, and a completed promise can be collected elsewhere.
        foreach (var mission in State.Missions.Where(m => m.State is Progress.Taken or Progress.Offered &&
                     (m.To == port && (m.Kind is Errand.Blockade or Errand.Envoy || m.Decree is not null) ||
                      m.From == port && (m.Kind == Errand.Envoy || m.Decree is not null))).ToArray())
        {
            if (mission.State == Progress.Offered) State.Missions.Remove(mission);
            else Fail(mission, $"The government of {PlaceName(port)} has changed", blame: 0);
        }

        foreach (var captain in World.Captains)
            if (VesselOf(captain.Ship) is { } vessel) captain.Refuge = RefugeFor(vessel);
    }

    private void ValidateConquests()
    {
        if (Crowns.Any(nation => Homes(nation).Length == 0) || State.Ports.Any(pair =>
                pair.Value.Ruler is { } ruler && (!IsCrown(ruler) || !IsCrown(Rules.Data.Towns[pair.Key].Nation)) ||
                pair.Value.AssaultUntil < 0 || pair.Value.AssaultAlarmUntil < 0 ||
                pair.Value.DefenceLoss is < 0 or > WorstDefenceLoss))
            throw new InvalidDataException("The rulers or defences of the towns are invalid.");
    }
}
