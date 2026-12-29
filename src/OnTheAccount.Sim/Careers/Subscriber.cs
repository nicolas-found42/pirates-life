namespace OnTheAccount.Sim;

public enum Subscriber { Insurer, Silver, Paymaster, Banker, Signature }
public enum SubscriberVerdict { Expose, Blackmail, Settle }
public enum AccountEnding { Unfinished, Revenge, Blackmail, Pardon }

public sealed record SubscriberProfile(string Name, string Office, FaceOffTemperament Temperament,
    string Source, string Harbour, string Rumour, string Testimony, string Page);

public sealed partial record CareerData
{
    public required Dictionary<Subscriber, SubscriberProfile> Subscribers { get; init; }

    internal void ValidateSubscribers()
    {
        if (!Subscribers.Keys.ToHashSet().SetEquals(Enum.GetValues<Subscriber>()))
            throw new DataFileException("career.json", "subscribers", "needs five distinct subscribers");
        foreach (var (id, p) in Subscribers)
        {
            if (!Towns.ContainsKey(p.Source) || !Towns.ContainsKey(p.Harbour) || !Enum.IsDefined(p.Temperament) ||
                new[] { p.Name, p.Office, p.Rumour, p.Testimony, p.Page }.Any(string.IsNullOrWhiteSpace))
                throw new DataFileException("career.json", $"subscribers.{id}", "needs two known ports, a temperament and a complete trail");
        }
    }
}

public sealed class SubscriberHunt
{
    public bool Witness { get; set; }
    public bool WitnessSafeguarded { get; set; }
    public bool WhereaboutsBought { get; set; }
    public bool Proof { get; set; }
    public bool Ready { get; set; }
    public int Attempts { get; set; }
    public SubscriberVerdict? Verdict { get; set; }
    public FaceOffApproach? LastMove { get; set; }
    public int Repetitions { get; set; }
}

public sealed class VoyageAccount
{
    public Dictionary<Subscriber, SubscriberHunt> Hunts { get; init; } = [];
    public bool Identified { get; set; }
    public string? FinalApproach { get; set; }
    public Subscriber? Fled { get; set; }
    public Subscriber? Offer { get; set; }
    public bool TookOffer { get; set; }
    public AccountEnding Ending { get; set; }
    public double NextDividend { get; set; }
}

public sealed partial class CareerState
{
    public VoyageAccount Account { get; init; } = new();
}
