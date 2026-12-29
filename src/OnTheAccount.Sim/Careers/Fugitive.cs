namespace OnTheAccount.Sim;

public enum FugitiveStatus { Investigating, Fled, Caught, HandedIn, Released, Recruited, Escaped, Lost }
public enum FugitiveExit { NorthGate, MarketArch, FishSteps, ServicePier }
public enum FugitiveWitness { Lamplighter, Hawker, WharfClerk }

/// <summary>A warrant and its single outcome. A fleeing fugitive has a live traffic vessel.</summary>
public sealed class Fugitive
{
    public required string Id { get; init; }
    public required int HidingPlace { get; init; }
    public required FugitiveExit EscapeExit { get; init; }
    public required FugitiveWitness? PaidWitness { get; init; }
    public required double Opened { get; init; }
    public FugitiveStatus Status { get; set; }
    public HashSet<FugitiveWitness> Heard { get; init; } = [];
    public int? Vessel { get; set; }
    public bool FavourUsed { get; set; }
    public string? HidingPort { get; init; }
    public string? Charge { get; init; }
    public int? Bounty { get; init; }
}

public sealed record FugitiveLead(string Id, string Name, string Port, string Charge);
public sealed record FugitiveClue(FugitiveWitness Witness, string Name, string Place, string Testimony);
public sealed record FugitiveChoice(string Key, string Label, string? Closed = null);

public sealed partial class CareerState
{
    public Dictionary<string, Fugitive> Fugitives { get; init; } = [];
}

public sealed partial record CareerData
{
    public Dictionary<string, FugitiveCase> Fugitives { get; init; } = [];
}

public sealed record FugitiveCase(
    string Port, string Refuge, string Ship, string Charge, string Account, int Reward)
{
    internal static void Validate(CareerData data)
    {
        foreach (var (id, warrant) in data.Fugitives)
            if (!data.Officers.Roster.ContainsKey(id) || !data.Towns.ContainsKey(warrant.Port) ||
                !data.Towns.ContainsKey(warrant.Refuge) || warrant.Port == warrant.Refuge || warrant.Reward is < 1 or > 10_000 ||
                new[] { warrant.Ship, warrant.Charge, warrant.Account }.Any(string.IsNullOrWhiteSpace))
                throw new DataFileException("career.json", $"fugitives.{id}", "needs a known officer, two distinct ports, a boat and a warrant");
    }
}
