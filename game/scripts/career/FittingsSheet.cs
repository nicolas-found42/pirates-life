using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class FittingsSheet(CareerStage stage, Prize? prize = null) : CareerSheet(stage)
{
    private string ShipName => prize?.Name ?? Career.State.Flagship;

    protected override string Title => $"Fit out the {ShipName}";
    protected override string Subtitle => Standing();
    protected override string Picture => "scenes/shipwright.jpg";
    protected override string Portrait => "shipwright";

    protected override void Fill()
    {
        var installed = prize?.Fittings ?? Career.State.Fittings;
        var ammunition = Enum.GetValues<Shot>().Where(shot => Career.MissingShotFitting(shot, prize) is null);
        Write($"Ammunition aboard · {string.Join(" · ", ammunition)}", 18);
        if (installed.Count > 0)
        {
            Write("Aboard", 22);
            foreach (var item in installed)
                Write($"{Career.FittingName(item)} · {Career.FittingEffect(item, prize)}", 17, Ui.Green);
            Rule();
        }

        var offers = Career.FittingOffers.Where(f => !installed.Contains(f)).ToArray();
        if (offers.Length > 0)
        {
            Write("At this yard", 22);
            var discountNote = Career.FittingDiscountRate == 0 ? " Your top crown rank covers fittings free of charge."
                : Career.FittingDiscountRate < 1 ? $" Your crown rank grants a {1 - Career.FittingDiscountRate:P0} discount." : "";
            Write($"Fittings come from your spendable fortune ({Career.SpendableFortune:N0} pesos; {Career.ProtectedSavings:N0} protected).{discountNote}", 17, Ui.Faded);
            foreach (var item in offers)
            {
                var days = Career.FittingDays(item);
                var cost = Career.FittingCost(item, prize);
                var priceLabel = cost < 1 ? "Free (crown rank)" : $"{cost:N0} pesos";
                Choice($"{Career.FittingName(item)} · {priceLabel}\n{Career.FittingEffect(item, prize)}. {days} {(days == 1 ? "day" : "days")}.", () => Say(Career.FitShip(item, prize), "stamp"), Career.CannotFit(item, prize));
            }
        }
        else
        {
            Write("The shipwright has no more fittings for her here. Other ports may have different stock.", 17, Ui.Faded);
        }

        var elsewhere = Enum.GetValues<Fitting>().Where(f => !installed.Contains(f) && !offers.Contains(f)).ToArray();
        if (elsewhere.Length > 0)
        {
            Rule();
            Write("Other shipwrights", 22);
            foreach (var item in elsewhere)
            {
                var port = Career.WhereFitted(item).Where(key => Career.Refusal(key) is null)
                    .MinBy(key => (Career.Rules.Chart.Aim(key) - Career.Player.Position).Length);
                if (port is not null) Write($"{Career.FittingName(item)} at {Career.PlaceName(port)}", 17);
                else if (Career.WhereFitted(item).Any()) Write($"{Career.FittingName(item)} · stocked only at currently closed harbours", 16, Ui.Faded);
            }
        }

        Choice("Done", Back);
        Foot.Say("Esc  back", "{B}  back");
    }
}
