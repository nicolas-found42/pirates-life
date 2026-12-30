using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class CargoSaleSheet(CareerStage stage) : CareerSheet(stage)
{
    private readonly HashSet<Good> excluded = [];
    private bool completed;
    protected override string Title => "A mixed sale";
    protected override string Subtitle => "Provisions and mounted cannon stay aboard";

    protected override void Fill()
    {
        if (completed)
        {
            Choice("Return to the merchant", Back);
            return;
        }
        var goods = Career.Goods.Where(g => g != Good.Provisions && Career.Company.Cargo[g] >= .05 - 1e-9).ToArray();
        var selected = goods.Where(g => !excluded.Contains(g)).ToArray();
        var plan = Career.QuoteCargoSale(selected);
        var tons = plan.Sum(s => s.Lot.Tons);
        var totalPesos = plan.Sum(s => s.Lot.Pesos);
        var purseBefore = Career.State.Ports[Career.State.InPort!].Purse;
        var purseAfter = Math.Max(0, purseBefore - totalPesos);
        Write($"{tons:0.##} tons for {totalPesos:0.00} pesos · in the order shown", 19, Ui.Green);
        Write($"Merchant purse · {purseBefore:0.00} → {purseAfter:0.00} pesos remaining", 16, Ui.Faded);
        foreach (var good in goods)
        {
            var name = Career.Rules.Data.Goods[good].Name;
            var lot = plan.FirstOrDefault(s => s.Good == good)?.Lot;
            var aboard = Career.Company.Cargo[good];
            var line = lot is null ? $"{aboard:0.##} t stay aboard (excluded)"
                : $"{lot.Tons:0.##} t sold for {lot.Pesos:0.00} · {Math.Max(0, aboard - lot.Tons):0.##} t stay aboard"
                    + (lot.Limit is not null && aboard - lot.Tons >= .05 - 1e-9 ? $" · {lot.Limit}" : "");
            Choice($"{(lot is null ? "Include" : "Exclude")} {name}\n{line}", () =>
            {
                if (!excluded.Add(good)) excluded.Remove(good);
                Refresh();
            });
        }
        Choice("Confirm this sale", () =>
        {
            var reply = Career.SellCargo(selected);
            completed = reply.Done;
            if (reply.Done) Stage.SaveNow();
            Say(reply);
        }, tons > 0 ? null : "The merchant cannot buy this selection.");
        Choice("Back to the merchant", Back);
    }
}
