using System.Text.Json.Serialization;

namespace OnTheAccount.Sim;

public enum Relationship { Acquaintance, Confidant, Courtship, Crisis, Partners, Married, Friends, Estranged }
public enum Confidence { Kept, Shared }
public enum RehearsalGrade { Poor, Passing, Perfect }

public sealed record RehearsalOutcome(
    string Mode, int Score, int MaxScore, RehearsalGrade Grade, bool AwardedReport, double Day);

public sealed record PartnerProfile(
    string Id, string Name, string Work, string Port, string Correspondent,
    string Goal, string Confidence, string KeepLabel, string ShareLabel, Confidence Preference,
    Good FavourGood, int FavourTons, string Favour, int GiftPrice, string Gift,
    string Letter, string Crisis, string Help, int HelpPrice, string Answer, Gear? RewardGear = null);

public sealed class Partner
{
    public required string Id { get; init; }
    public Relationship Relationship { get; set; }
    public Confidence? Memory { get; set; }
    public bool Favour { get; set; }
    public bool Gift { get; set; }
    public string? LetterPort { get; set; }
    public double LetterDue { get; set; }
    public bool LetterRead { get; set; }
    public double CrisisStarts { get; set; }
    public bool Helped { get; set; }
    public bool Betrayed { get; set; }
    public double NextHelp { get; set; }
    public string? LastGovernor { get; set; }
    public bool WorkInvitation { get; set; }
    public bool DisputeHeard { get; set; }
    public bool ExpeditionLeadGiven { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RehearsalOutcome? LastRehearsal { get; set; }
}

public sealed partial class CareerState
{
    public List<Partner> Partners { get; set; } = [];
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool CompletedTimedRehearsal { get; set; }
    public string? MarriedOnce { get; set; }
}

public sealed partial record CareerData
{
    public PartnerProfile[] Partners { get; init; } = [];

    internal void ValidatePartnerProfiles()
    {
        var ids = new HashSet<string>();
        foreach (var p in Partners)
        {
            string[] text = [p.Id, p.Name, p.Work, p.Goal, p.Confidence, p.KeepLabel, p.ShareLabel,
                p.Favour, p.Gift, p.Letter, p.Crisis, p.Help, p.Answer];
            if (text.Any(string.IsNullOrWhiteSpace) || !ids.Add(p.Id) || p.Port == p.Correspondent ||
                !Towns.ContainsKey(p.Port) || !Towns.ContainsKey(p.Correspondent) ||
                !Enum.IsDefined(p.Preference) || !Goods.ContainsKey(p.FavourGood) ||
                p.FavourTons < 1 || p.GiftPrice < 1 || p.HelpPrice < 1 ||
                p.RewardGear is { } gear && !Enum.IsDefined(gear))
                throw new InvalidDataException("A shore contact has missing or invalid details.");
        }
    }
}

public sealed record PartnerAction(string Key, string Text, string? Closed = null);
