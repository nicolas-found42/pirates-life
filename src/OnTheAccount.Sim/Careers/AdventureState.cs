using System.Text.Json.Serialization;

namespace OnTheAccount.Sim;

public enum CeremonyKind { Promotion, Wedding, Rescue, LostCity }

/// <summary>A recorded milestone ceremony (promotion investiture, wedding with officiant, hostage reunion, or lost city discovery) that can be replayed.</summary>
public sealed record CeremonyRecord(
    int Id,
    CeremonyKind Kind,
    string Title,
    string Officiant,
    string Place,
    double Day,
    string[] Lines,
    Nation? Nation = null,
    int? Rank = null,
    string? PartnerId = null,
    string? CaptainName = null);

/// <summary>One of the four legendary Lost Cities whose four map pieces are gathered from local informants.</summary>
public sealed class LostCity
{
    public required int Id { get; init; }
    public required string Name { get; init; }
    public required string Subtitle { get; init; }
    public required string Mark { get; init; }
    public required string Reference { get; init; }
    public required int Reward { get; init; }
    public List<int> Pieces { get; init; } = [];
    public List<string> Informants { get; init; } = [];
    public HashSet<string> SearchedApproaches { get; init; } = [];
    public bool Discovered { get; set; }
    public double DiscoveredDay { get; set; }

    [JsonIgnore] public bool Complete => Pieces.Count >= Career.LostCityPieceCount;
}

public sealed record LostCityPiece(int Index, string Title, string? Clue, string? Informant);

/// <summary>A relationship-linked hostage rescue voyage against Colonel Mendoza.</summary>
public sealed class KidnappingCase
{
    public required string PartnerId { get; init; }
    public required string CaptorName { get; init; }
    public required int VesselId { get; set; }
    public required string VesselName { get; init; }
    public required string FromPort { get; set; }
    public required string ToPort { get; set; }
    public bool LeadGiven { get; set; }
    public double ShoreUntil { get; set; }
    public required double StartedDay { get; init; }
    public bool Rescued { get; set; }
    public double RescuedDay { get; set; }
}

public sealed partial class CareerState
{
    public List<LostCity> LostCities { get; init; } = [];
    public KidnappingCase? Kidnapping { get; set; }
    public HashSet<string> RescuedPartners { get; init; } = [];
    public HashSet<string> PartnerReunions { get; init; } = [];
    public List<CeremonyRecord> Ceremonies { get; init; } = [];
    public int NextCeremony { get; set; } = 1;
}
