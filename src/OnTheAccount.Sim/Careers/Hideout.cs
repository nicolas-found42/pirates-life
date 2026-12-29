namespace OnTheAccount.Sim;

public enum HideoutBuilding { Dock, Storehouse, Tavern, Lookout, Battery }

/// <summary>A secluded anchorage near a landmark. Ratings run from one to five.</summary>
public sealed record Cove(string Mark, string Name, int Shelter, int Trade, int Secrecy);

public sealed partial class Hideout
{
    public string? Mark { get; set; }
    public int Dock { get; set; }
    public int Storehouse { get; set; }
    public int Tavern { get; set; }
    public int Lookout { get; set; }
    public int Battery { get; set; }
    public double Gold { get; set; }
    public List<Prize> Berths { get; init; } = [];
    public Dictionary<Good, double> Goods { get; init; } = [];
    public double RecruitedOn { get; set; }
    public int Recruited { get; set; }
    public int ReportDay { get; set; } = -1;
}

public sealed partial class CareerState
{
    public Hideout Hideout { get; init; } = new();
}
