using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class EquipmentSheet(CareerStage stage, bool trading = false) : CareerSheet(stage)
{
    public override void _EnterTree()
    {
        if (!trading) return;
        Sound.Greet(Career.GearOffers().Any(offer => offer.Price <= Career.Purse) ? "tavern_offer" : "tavern_decline", .42f, 1.1f);
    }

    protected override string Title => trading ? "The travelling merchant" : "Your sea chest";
    protected override string Subtitle => trading
        ? $"{(Career.VisitingSettlement?.Name ?? Career.PlaceName(Career.State.InPort!))}  ·  {Career.Date:MMMM yyyy}  ·  {Career.Purse:N0} pesos to spend"
        : $"{Career.State.Captain}  ·  Personal belongings stay with you when you change ships.";
    protected override string Picture => trading ? "scenes/tavern.jpg" : "scenes/chart_paper.jpg";
    protected override string Portrait => trading ? "captain_wily" : CaptainPortrait.Key(Career.State.Profile);
    protected override (float Left, float Right) Place => (.27f, .85f);

    protected override void Fill()
    {
        if (trading)
        {
            Write("Four categories rotate deterministically each month at each port (courtship does not alter stock). Upgraded articles cost three times the basic tier, and fully owned categories leave their place empty.", 17);
            if (Career.GearMarket is { IsSmall: true }) Write("Small settlement stock costs 10% more. The quote is the full charge.", 17);
            var offers = Career.GearOffers().ToArray();
            if (offers.Length == 0) Write("You have better goods than I can offer this month.", 18, Ui.Faded);
            foreach (var offer in offers)
            {
                var name = Career.GearName(offer.Kind, offer.Tier);
                var cost = offer.Price;
                var upgrade = offer.Tier == 2 ? "Upgrade to " : "";
                var shortfall = cost > Career.Purse ? $"You need {Math.Ceiling(cost - Career.Purse):N0} more pesos." : null;
                Choice($"{upgrade}{name}   ·   {cost:N0} pesos\n{Career.GearEffect(offer.Kind, offer.Tier)}", () =>
                {
                    var reply = Career.BuyGear(offer);
                    if (reply.Done) Stage.SaveNow();
                    Say(reply, "coins", "tavern_decline");
                }, shortfall);
                if (shortfall is not null) Write(Career.GearEffect(offer.Kind, offer.Tier), 16, Ui.Faded);
            }
            Rule();
            Choice($"Your sea chest   ·   {Career.State.Equipment.Count} of {Enum.GetValues<Gear>().Length} kinds", () => Pile.Open(new EquipmentSheet(Stage)));
            Choice("Read the equipment catalogue", () => Pile.Open(new EncyclopediaSheet("gear:guide", Career)));
        }
        else
        {
            if (Career.GearLossChance(false) > 0)
                Write($"Each item has a {Career.GearLossChance(true):P0} chance of being lost at division and {Career.GearLossChance(false):P0} if captured or marooned.", 17);
            else Write("On Landsman your equipment is safe through division, capture and marooning.", 17);
            if (Career.State.Equipment.Count == 0) Write("A travelling merchant sells equipment in the tavern. Friends ashore can also give you presents.", 18);
            foreach (var (kind, tier) in Career.State.Equipment.OrderBy(e => e.Key))
            {
                Rule();
                Write($"{Career.GearName(kind, tier)}  ·  {(tier == 2 ? "Finest" : "Basic")}", 20, Ui.Green);
                Write(Career.GearEffect(kind, tier), 17);
                Choice($"Read about {Career.GearName(kind, tier)}", () => Pile.Open(new EncyclopediaSheet($"gear:{kind.ToString().ToLowerInvariant()}:{tier}", Career)));
            }
        }
        Choice("Back", Back);
        Foot.Say("Esc  back", "{B}  back");
    }
}
