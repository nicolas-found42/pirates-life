using System.Text.Json.Serialization;

namespace OnTheAccount.Sim;

public sealed partial class CareerState
{
    public List<TreasureHunt> Treasures { get; init; } = [];
    public HashSet<int> LegendsSolved { get; init; } = [];
}

/// <summary>A single torn chart. The landmarks, weathered ink and little route inland stay the
/// same for this career, even if the captain first looked at it years before landing.</summary>
public sealed partial class TreasureHunt
{
    public required int Id { get; init; }
    public required ulong Seed { get; init; }
    public required string Mark { get; init; }
    public required string Reference { get; init; }
    public required string[] Options { get; init; }
    public bool Bought { get; set; }
    public bool Corrected { get; set; }
    public bool Matched { get; set; }
    public bool Solved { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CacheTitle { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? SalvagedPesos { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? SolvedDay { get; set; }

    private int Index => Id >= 0 && Id < Count ? Id : 0;
    [JsonIgnore] public int Legend => Index < Charts.Length ? -1 : (Index - Charts.Length) / Chapters;
    [JsonIgnore] public int Chapter => Legend < 0 ? 0 : (Id - Charts.Length) % Chapters;
    [JsonIgnore] public string Title => CacheTitle ?? (Id == QuakeId ? "The sunken quay" : Id == FleetId ? "The treasure fleet wreck"
        : Legend < 0 ? Charts[Index].Title : SeaLegends.All[Legend].Title);
    [JsonIgnore] public bool AtSea => Id is QuakeId or FleetId || Offshore(Index);
    [JsonIgnore] public int Price => Legend < 0 ? Charts[Index].Price : 0;
    [JsonIgnore] public int Reward => CacheTitle is not null ? 2800 + (int)(Seed % 8) * 400
        : Id == QuakeId ? 2400 : Id == FleetId ? 12000 : Legend < 0 ? Charts[Index].Pesos : 1500 + 500 * Chapter;
    [JsonIgnore] public bool Misprint => Id == 2 || Id > 2 && Id < Count && Seed % 4 == 1;
    [JsonIgnore] public double Bearing { get; internal set; }
    [JsonIgnore] public double InkBearing { get; internal set; }
    [JsonIgnore] public double ShownBearing => Corrected ? Bearing : InkBearing;

    internal const int QuakeId = -1, FleetId = -2;
    internal const int Chapters = 5;
    internal static int Count => Charts.Length + SeaLegends.All.Count * Chapters;
    internal static bool Offshore(int id) => id < Charts.Length ? id % 2 == 1 :
        SeaLegends.All[(id - Charts.Length) / Chapters].SeaFirst == ((id - Charts.Length) % Chapters % 2 == 0);
    internal static readonly (string Title, int Price, int Pesos)[] Charts =
    [
        ("The cooper’s wages", 0, 1800), ("The lost packet", 0, 2600),
        ("Salt in the strongbox", 200, 4000), ("The coral cradle", 300, 5000),
        ("The mutineers’ cache", 400, 6300), ("The customs cutter", 500, 8000),
    ];
}
