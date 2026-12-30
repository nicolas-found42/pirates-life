namespace OnTheAccount.Game;

public partial class TavernTravelerSheet(CareerStage stage) : CareerSheet(stage)
{
    public override void _EnterTree() => Sound.Greet("tavern_offer", .57f);

    protected override string Picture => "scenes/tavern.jpg";
    protected override string Portrait => "captain_wily";
    protected override string Title => "The traveler";
    protected override string Subtitle => "A sea chest, a chart tube and a bundle of letters";

    protected override void Fill()
    {
        Write("“Have a look before you spend a peso, Captain. Gear, charts, or names — nothing is yours until you say the word.”", 18, Ui.Soft);
        Rule();
        var stockCount = Career.GearOffers().Count();
        Choice($"Open the sea chest · {stockCount} {(stockCount == 1 ? "line" : "lines")} this month\nBrowse the equipment and see each price before offering to buy.",
            () => Pile.Open(new EquipmentSheet(Stage, trading: true)));
        Choice("Ask who deals in charts\nSee the offered fragments and their prices.",
            () => Pile.Open(new RivalCachesSheet(Stage)));
        Choice("Ask who might know your shipmates\nRead shore contacts and the Good Intent leads before taking any work.",
            () => Pile.Open(new ContactsSheet(Stage)));
        if (Career.TravelerCityReportPort() is { } city)
            Choice($"Hear a free market report on {Career.PlaceName(city)}\nMarks {Career.PlaceName(city)} in your chart notebook at no charge.", () =>
            {
                var reply = Career.AcceptTravelerCityReport();
                if (reply.Done && Career.CanSave) Stage.SaveNow();
                Say(reply, "page");
            });
        else
            Write("No unreported remote city news on offer here this month. Check tavern letters or your chart notebook.", 16, Ui.Faded);
        Choice("Back to the tavern", Back);
    }
}
