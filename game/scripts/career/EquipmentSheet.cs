using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class EquipmentSheet(CareerStage stage, bool trading = false) : CareerSheet(stage)
{
    protected override string Title => trading ? "The travelling merchant" : "Your sea chest";
    protected override string Subtitle => trading
        ? $"{Career.PlaceName(Career.State.InPort!)}  ·  {Career.Date:MMMM yyyy}  ·  {Career.Purse:N0} pesos to spend"
        : $"{Career.State.Captain}  ·  Personal belongings stay with you when you change ships.";
    protected override string Picture => trading ? "scenes/tavern.jpg" : "scenes/chart_paper.jpg";
    protected override (float Left, float Right) Place => (.27f, .85f);

    protected override void Fill()
    {
        if (trading)
        {
            Write("Stock changes each month and varies from port to port. A finer piece replaces the one you carry.", 17);
            var offers = Career.GearOffers().ToArray();
            if (offers.Length == 0) Write("You have better goods than I can offer this month.", 18, Ui.Faded);
            foreach (var offer in offers)
            {
                var name = Career.GearName(offer.Kind, offer.Tier);
                var cost = offer.Price;
                var upgrade = offer.Tier == 2 ? "Upgrade to " : "";
                var shortfall = cost > Career.Purse ? $"You need {Math.Ceiling(cost - Career.Purse):N0} more pesos." : null;
                Choice($"{upgrade}{name}   ·   {cost:N0} pesos\n{Use(offer.Kind, offer.Tier)}", () =>
                {
                    var reply = Career.BuyGear(offer);
                    if (reply.Done) Stage.SaveNow();
                    Say(reply);
                }, shortfall);
                if (shortfall is not null) Write(Use(offer.Kind, offer.Tier), 16, Ui.Faded);
            }
            Rule();
            Choice($"Your sea chest   ·   {Career.State.Equipment.Count} of {Enum.GetValues<Gear>().Length} kinds", () => Pile.Open(new EquipmentSheet(Stage)));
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
                Write(Use(kind, tier), 17);
            }
        }
        Choice("Back", Back);
        Foot.Say("Esc  back", "{B}  back");
    }

    private static string Use(Gear kind, int tier) => kind switch
    {
        Gear.Spyglass => $"Spot ships {20 * tier}% farther away.",
        Gear.Rutter => tier == 1 ? "Charts distant European villages." : "Charts villages, missions and pirate havens.",
        Gear.Barometer => tier == 1 ? "Take less damage on the edge of a storm." : "Sail deeper into the storm before taking damage.",
        Gear.Instrument => $"Ease the crew’s discontent over small shares by {15 * tier}%.",
        Gear.Disguise => $"Safer passage as a merchant. Pay a {25 - 10 * tier}% premium for supplies under cover.",
        Gear.Medicine => $"Heal wounds {25 * tier}% faster.",
        Gear.Artifact => $"The speakers at independent ports offer better prices for cargo. Their margin falls by {20 * tier}%.",
        Gear.Relic => $"The mission at Port-de-Paix vouches for you. The merchant’s margin falls by {20 * tier}%.",
        Gear.Jewelry => tier == 1 ? "Give as a keepsake in courtship." : "A gift in courtship that also improves your word.",
        Gear.Lockpicks => $"Pick a town jail lock. Attempts to escape captivity take about {20 * tier}% less time.",
        Gear.Signal => $"Signal a passing ship when marooned. Each attempt takes about {20 * tier}% less time.",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
