namespace OnTheAccount.Sim;

/// <summary>A named ship's boat parties are preparing to raid the cove.</summary>
public sealed record HideoutRaid(int Vessel, string Attacker, double Due, double Strength);

public sealed partial class Hideout
{
    [Limits(0, 100)] public double Exposure { get; set; }
    public double RaidRest { get; set; }
    public HideoutRaid? Raid { get; set; }
    public string? LastRaidOutcome { get; set; }

    /// <summary>Commanded ships stationed at the cove. They stay with their officers when the flagship sails.</summary>
    public List<Prize> Guards { get; init; } = [];
}
