using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>A buoy can be close enough to reach an expedition, a settlement, or a cove as well as the port.</summary>
public partial class LandingSheet(CareerStage stage, TreasureHunt[] hunts, Cove? cove, Settlement? settlement = null, LostCity[]? lostCities = null) : CareerSheet(stage)
{
    protected override string Title => "Where will you land?";

    protected override void Fill()
    {
        foreach (var city in lostCities ?? [])
            Choice($"{city.Name} · Land and explore the lost city", () =>
            {
                Pile.Close(this);
                Pile.Open(new LostCitySheet(Stage, city));
            });
        foreach (var hunt in hunts)
            Choice($"{hunt.Title} · {(hunt.AtSea ? "Search the wreck" : "Go ashore")}", () =>
            {
                Pile.Close(this);
                Pile.Open(FieldChartSheet.Activity(Stage, hunt));
            });
        if (settlement is not null)
            Choice($"{settlement.Name} · {Career.SettlementRoleTitle(settlement.Kind)} {settlement.Leader}", () =>
            {
                Pile.Close(this);
                Pile.Open(new SettlementSheet(Stage, settlement));
            });
        if (cove is not null)
            Choice(cove.Name, () =>
            {
                Pile.Close(this);
                Pile.Open(new HideoutSheet(Stage));
            });
        if (Career.Offing is { } port)
            Choice($"Approach {Career.PlaceName(port)}", () =>
            {
                Pile.Close(this);
                Stage.PutIntoPort();
            });
        Choice("Stay at sea", Back);
        Foot.Say("Arrows and Enter  choose      [back]  stay at sea", "D-pad and {A}  choose      {B}  stay at sea");
    }
}
