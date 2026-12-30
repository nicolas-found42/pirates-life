namespace OnTheAccount.Sim;

public sealed record CargoLot(double Tons, double Pesos, string? Limit);
public sealed record CargoSale(Good Good, CargoLot Lot);

public sealed partial class Career
{
    public CargoLot QuoteCargo(Good good, double requested, bool buying) =>
        QuoteCargo(good, requested, buying, State.InPort is null ? 0 : buying ? Purse : HerePort.Purse);

    private CargoLot QuoteCargo(Good good, double requested, bool buying, double budget)
    {
        if (State.InPort is not { } key) return new(0, 0, "You are at sea.");
        if (MerchantRefusal(key) is { } refusal) return new(0, 0, refusal);
        var stock = HerePort.Stores[good];
        var held = Company.Cargo[good];
        var total = 0.0;
        var moved = 0.0;
        while (moved < requested - 1e-9)
        {
            string? limit = buying
                ? Room - moved < 1 - 1e-9 ? "Your hold is full."
                : stock - moved < 1 - 1e-9 ? "There is no more stock."
                : null
                : held - moved < .05 ? "You have none left to sell."
                : null;
            if (limit is not null) return new(moved, total, limit);
            var part = buying ? 1 : Math.Min(1, Math.Min(requested - moved, held - moved));
            var price = buying ? BuyPrice(HerePort, Here!, good, stock - moved) : Bid(key, good, stock + moved + part) * part;
            if (price > budget - total)
                return new(moved, total, buying ? "Your purse cannot cover another ton." : "The merchant cannot pay for more. His purse fills slowly.");
            total += price;
            moved += part;
        }
        return new(moved, total, null);
    }

    public IReadOnlyList<CargoSale> QuoteCargoSale(IEnumerable<Good> choices)
    {
        if (State.InPort is null) return [];
        var purse = HerePort.Purse;
        var sales = new List<CargoSale>();
        foreach (var good in choices.Distinct().Where(g => g != Good.Provisions && Company.Cargo[g] >= .05))
        {
            var lot = QuoteCargo(good, Company.Cargo[good], buying: false, purse);
            sales.Add(new(good, lot));
            purse -= lot.Pesos;
        }
        return sales;
    }

    public Reply SellCargo(IEnumerable<Good> choices)
    {
        var plan = QuoteCargoSale(choices);
        var tons = plan.Sum(s => s.Lot.Tons);
        if (tons <= 0) return Reply.No(plan.FirstOrDefault()?.Lot.Limit ?? "No trade cargo is selected.");
        foreach (var sale in plan) ApplySale(sale.Good, sale.Lot);
        return Reply.Yes($"The merchant bought {tons:0.##} tons for {plan.Sum(s => s.Lot.Pesos):0.00} pesos.");
    }

    private void ApplySale(Good good, CargoLot lot)
    {
        if (lot.Tons <= 0) return;
        HerePort.Purse -= lot.Pesos;
        HerePort.Stores[good] += lot.Tons;
        Company.Cargo[good] = Math.Max(0, Company.Cargo[good] - lot.Tons);
        Company.Chest += lot.Pesos;
        Gone(good, lot.Tons);
    }
}

public sealed partial class Career
{
    public string MerchantTerms(string harbour)
    {
        if (MerchantRefusal(harbour) is { } refusal)
        {
            if (!PortAllowsEntry(harbour)) return refusal;
            return $"The harbor admits your ship, but the counter is closed. {refusal} Ask about an under-the-counter sale from the cover menu if it is available.";
        }

        var town = Town(harbour);
        var port = State.Ports[harbour];
        if (town.Haven || !IsCrown(town.Nation)) return "Local merchants trade without a crown restriction.";
        if (port.TreatyUntil > Day) return "The trade treaty opens the counter and lowers the duties.";
        if (UnderTruce(harbour)) return "Your truce opens the counter.";
        if (State.Standing[town.Nation] <= -15 || port.Heat >= 10)
        {
            if (Tier(Gear.Disguise) > 0) return "Your disguise lets you trade despite local suspicion.";
            if (RankOf(town.Nation) is not null) return "Your rank lets you trade despite local suspicion.";
            return "Your charm lets you trade despite local suspicion.";
        }
        return "Your standing and conduct allow ordinary trade. The merchant's purse and stocks continue to change between visits.";
    }
}
