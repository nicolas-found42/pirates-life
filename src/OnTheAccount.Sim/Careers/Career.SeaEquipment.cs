namespace OnTheAccount.Sim;

public sealed partial class Career
{
    /// <summary>Lookout range on a clear day, before weather and darkness.</summary>
    public double LookoutRange => Rules.Weather.Sight * (1 + 0.2 * Tier(Gear.Spyglass));

    public double Sight => LookoutRange * World.Clearness;

    public bool VisibleToLookout(Ship ship) => ship != Player && ship.Fate != Fate.Sunk
        && (ship.Position - Player.Position).Length < Sight;

    /// <summary>Rutters chart distant villages. Nearby sites and places from other leads can still be found.</summary>
    public bool HasLandmarkOnChart(LandmarkData mark)
    {
        if ((mark.Spot() - Player.Position).Length < Sight) return true;
        return mark.Kind switch
        {
            "Spanish village" or "English village" or "French village" or "Dutch village" => Tier(Gear.Rutter) >= 1,
            "Mission" or "Pirate haven" or "Village" => Tier(Gear.Rutter) >= 2,
            _ => true,
        };
    }
}
