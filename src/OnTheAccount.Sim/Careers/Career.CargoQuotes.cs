namespace OnTheAccount.Sim;

public sealed record CargoLot(double Tons, double Pesos, string? Limit);
public sealed record CargoSale(Good Good, CargoLot Lot);
public sealed record MerchantHoldBreakdown(
    double LadenTons,
    int ReserveHands,
    double ReserveTons,
    double FreeHoldTons,
    double EffectiveHoldTons,
    double BaseHoldTons,
    int MountedGuns,
    int MaxGuns,
    int CannonStock);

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
                : held - moved < .05 - 1e-9 ? "You have none left to sell."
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

    /// <summary>The price the next full ton will cost or earn after the quoted lot moves stock.</summary>
    public double? QuoteNextTonAfter(Good good, double requested, bool buying)
    {
        if (State.InPort is not { } key) return null;
        var lot = QuoteCargo(good, requested, buying);
        if (lot.Tons <= 0) return null;
        var afterStock = buying ? HerePort.Stores[good] - lot.Tons : HerePort.Stores[good] + lot.Tons;
        if (buying) return afterStock >= 1 - 1e-9 ? BuyPrice(HerePort, Here!, good, afterStock) : null;
        return Bid(key, good, afterStock + 1);
    }

    /// <summary>Breaks down cargo tonnage, reserve crew space, free hold, mounts and cannon stock for the merchant screen.</summary>
    public MerchantHoldBreakdown InspectMerchantHold()
    {
        var reserves = (int)Math.Round(ReserveCrew + State.Prizes.Sum(p => Math.Max(0, PrizeCrew(p) - Capacity(p.Kind, p.Fittings))));
        var reserveTons = reserves * TonsPerReserve;
        var baseHold = Flagship.Hold + State.Prizes.Sum(p => Rules.Ships[p.Kind].Hold);
        var cannonStock = State.InPort is not null && MerchantRefusal(State.InPort) is null ? QuoteCannon().Stock : 0;
        return new(Laden, reserves, reserveTons, Room, Hold, baseHold, Player.Guns, Flagship.Guns, cannonStock);
    }

    public IReadOnlyList<CargoSale> QuoteCargoSale(IEnumerable<Good> choices)
    {
        if (State.InPort is null) return [];
        var purse = HerePort.Purse;
        var sales = new List<CargoSale>();
        foreach (var good in choices.Distinct().Where(g => g != Good.Provisions && Company.Cargo[g] >= .05 - 1e-9))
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

    public double ProvisionsSurplus => Math.Max(0, Company.Cargo[Good.Provisions] - EatenAMonth);

    public CargoLot QuoteProvisionsSurplus()
    {
        if (State.InPort is not { } key) return new(0, 0, "You are at sea.");
        if (MerchantRefusal(key) is { } refusal) return new(0, 0, refusal);
        return ProvisionsSurplus <= 1e-9
            ? new(0, 0, $"Hold keeps at least {EatenAMonth:0.##} t for one month's rations.")
            : QuoteCargo(Good.Provisions, ProvisionsSurplus, buying: false);
    }

    public Reply SellProvisionsSurplus()
    {
        var lot = QuoteProvisionsSurplus();
        if (lot.Tons <= 0) return Reply.No(lot.Limit ?? "No surplus provisions above one month's ration.");
        ApplySale(Good.Provisions, lot);
        return Reply.Yes($"{lot.Tons:0.##} tons of provisions sold for {lot.Pesos:0.00} pesos, leaving {Company.Cargo[Good.Provisions]:0.##} t.");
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
            return $"The harbor admits your ship, but the counter is closed. {refusal} Other port services stay open, emergency provisions remain available if you carry under 2 tons and lack gold, or you can trade at a haven or lenient small settlement.";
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

    /// <summary>Explains the active merchant bid spread and any treaty, rank, welcome or Charm modifiers.</summary>
    public string MerchantSpreadSummary(string harbour)
    {
        var town = Town(harbour);
        var port = State.Ports[harbour];
        var ruler = port.Ruler ?? town.Nation;
        var bidShare = BidShare(port, town, ruler);
        List<string> notes = [];
        if (port.TreatyUntil > Day) notes.Add("treaty trims 60% of remaining spread and 4% off duties");
        if (!town.Haven && RankOf(ruler) is { Trade: > 0 } rank) notes.Add($"{rank.Title} trims {rank.Trade:P0} of remaining spread");
        var welcome = Welcome(town);
        if (welcome > 0) notes.Add($"sea-chest welcome trims {welcome:P0} of remaining spread");
        if (HasSpecialty(Specialty.Charm)) notes.Add("Charm trims 25% of the purchase margin");
        var active = notes.Count == 0 ? $"base {Rules.Data.Trade.Pays:P0} bid rate" : string.Join("; ", notes);
        return $"Bids pay {bidShare:P0} of market value ({active}). Buying and selling back immediately loses the spread.";
    }
}
