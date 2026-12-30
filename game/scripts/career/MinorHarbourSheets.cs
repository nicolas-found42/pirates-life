using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class MinorTavernSheet(CareerStage stage, Settlement settlement) : CareerSheet(stage)
{
    protected override string Title => $"Tavern at {settlement.Name}";
    protected override string Picture => "scenes/tavern.jpg";

    protected override void Fill()
    {
        var market = Career.NearestHarbourTo(settlement.Mark);
        Choice($"Ask after {Career.PlaceName(market)} (nearest harbour)\nFresh market news for {Career.PlaceName(market)} at no charge", () => Say(Career.AskSettlementNews(), "page"));
        Choice($"Sign on local hands · {settlement.Recruits} available", () => Say(Career.RecruitAtSettlement(settlement.Recruits)),
            settlement.Recruits == 0 ? "Nobody is signing on today." : null);
        Choice("Meet the travelling merchant", () => Pile.Open(new EquipmentSheet(Stage, trading: true)));
        if (Career.TravelerCityReportPort() is { } remoteCity)
            Choice($"Hear a free report on {Career.PlaceName(remoteCity)}\nMarks {Career.PlaceName(remoteCity)} in your chart notebook at no charge", () =>
            {
                var reply = Career.AcceptTravelerCityReport();
                if (reply.Done && Career.CanSave) Stage.SaveNow();
                Say(reply, "page");
            });
        var fragment = Career.RivalCaches.Where(Career.CacheKnown).Where(r => !r.Hunt.Solved)
            .SelectMany(r => Career.CachePieces(r).Where(p => p.Clue is null && p.Source == market)
                .Select(p => (Cache: r, Piece: p))).FirstOrDefault();
        if (fragment.Cache is not null)
            Choice($"Buy {fragment.Piece.Title.ToLowerInvariant()} for {fragment.Cache.Hunt.Title} · {fragment.Piece.Price} pesos",
                () => Say(Career.ReadCacheFragment(fragment.Cache, fragment.Piece.Index), "page"),
                Career.CannotReadCacheFragment(fragment.Cache, fragment.Piece.Index));
        var present = Career.SettlementRivals(settlement).ToArray();
        var presentIds = present.Select(r => r.Id).ToHashSet();
        foreach (var rival in present)
            Choice($"Speak to {Career.Profile(rival).Name} about their next passage\nShip lying at {settlement.Name}",
                () => Say(Career.HearSettlementRival(settlement, rival), "page"));
        foreach (var away in Career.HavenContacts(settlement).Where(r => !presentIds.Contains(r.Id)).Take(4))
            Choice($"Speak to {Career.Profile(away).Name} about their next passage",
                () => Say(Career.HearSettlementRival(settlement, away), "page"),
                $"{Career.Profile(away).Name}’s ship is away from {settlement.Name}. Direct passage talk requires the ship here.");
        Choice("Back to the landing", Back);
    }
}

public partial class MinorYardSheet(CareerStage stage, Settlement settlement) : CareerSheet(stage)
{
    protected override string Title => $"Shipwright at {settlement.Name}";
    protected override string Picture => "scenes/shipwright.jpg";

    protected override void Fill()
    {
        if (settlement.Kind == SettlementKind.Haven)
        {
            var staple = Career.Rules.Data.Goods[settlement.Staple].Name.ToLowerInvariant();
            Write($"Flagship hull and rig repairs at 125% base labour. Prize bids cap at 60% of the local purse or 65% of normal resale.", 16, Ui.Faded);
            Write($"Extra hammocks (flagship only): needs 2 t of {staple} ({Math.Floor(settlement.StapleStock):0} t here), 125% base price from spendable fortune, 3 days.", 16, Ui.Faded);
        }
        else
        {
            Write("European yard (requires modest prosperity or higher): flagship hull and rig repairs only at 125% base labour, no gun replacement. Prize bids cap at 60% of local purse or 65% of normal resale.", 16, Ui.Faded);
        }
        var (cost, days, blocked) = Career.SettlementRepairQuote(settlement);
        Choice($"Repair the {Career.State.Flagship} · {cost:0} pesos · {days} d",
            () => Say(Career.RepairAtSettlement(settlement), "stamp"), blocked);
        if (settlement.Kind == SettlementKind.Haven)
        {
            var (price, duration, refused) = Career.SettlementHammocksQuote(settlement);
            Choice($"Fit extra hammocks · {price:0} pesos · {duration} d",
                () => Say(Career.FitAtSettlementYard(settlement), "stamp"), refused);
        }
        foreach (var prize in Career.State.Prizes)
            Choice($"Sell the {prize.Name} · {Career.SettlementPrizeBid(settlement, prize):0} pesos",
                () => Say(Career.SellSettlementPrize(settlement, prize)), Career.CannotSellSettlementPrize(settlement, prize));
        Choice("Back to the landing", Back);
    }
}

public partial class InlandApproachSheet(CareerStage stage, string port) : CareerSheet(stage)
{
    protected override string Title => $"Landing for {Career.PlaceName(port)}";
    protected override string Picture => "scenes/chart_paper.jpg";

    protected override void Fill()
    {
        var days = Career.InlandJourneyDays(port);
        Write($"The flagship will lie off this beach. Walking to the town takes {days:0.#} days each way. Yard work stays with the ship at the coast.", 19);
        Choice("Take the inland track", () =>
        {
            Pile.Close(this);
            Stage.PutIntoPort(inlandConfirmed: true);
        });
        Choice("Stay aboard", Back);
    }
}
