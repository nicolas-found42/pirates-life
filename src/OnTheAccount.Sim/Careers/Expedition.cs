namespace OnTheAccount.Sim;

public enum ExpeditionLandmark
{
    FigTree, DryCairn, SplitRock,
    ReedFord, StoneBridge, FallenPalm,
    LimeKiln, TwinStones, BrokenWell,
}

public sealed record ExpeditionRoute(int Index, ExpeditionLandmark Landmark, string Name, string Terrain,
    double Provisions, int Hours, bool Searched);

public sealed partial class TreasureHunt
{
    public ExpeditionProgress Expedition { get; init; } = new();
}

public sealed class ExpeditionProgress
{
    public int Leg { get; set; }
    public int Examined { get; set; }
}
