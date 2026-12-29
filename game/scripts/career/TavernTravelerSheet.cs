namespace OnTheAccount.Game;

public partial class TavernTravelerSheet(CareerStage stage) : CareerSheet(stage)
{
    public override void _EnterTree() => Sound.Play("tavern_offer", .57f);

    protected override string Picture => "scenes/tavern.jpg";
    protected override string Portrait => "captain_wily";
    protected override string Title => "The traveler";
    protected override string Subtitle => "A sea chest, a chart tube and a bundle of letters";

    protected override void Fill()
    {
        Choice("Open the sea chest\nBrowse the equipment and see each price before offering to buy.",
            () => Pile.Open(new EquipmentSheet(Stage, trading: true)));
        Choice("Ask who deals in charts\nSee the offered fragments and their prices.",
            () => Pile.Open(new RivalCachesSheet(Stage)));
        Choice("Ask who might know your shipmates\nRead shore contacts and the Good Intent leads before taking any work.",
            () => Pile.Open(new ContactsSheet(Stage)));
        Choice("Back to the tavern", Back);
    }
}
