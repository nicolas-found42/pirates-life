namespace OnTheAccount.Sim;

public sealed partial class Career
{
    public bool HasSettlementYard(Settlement settlement) => settlement.Kind == SettlementKind.Haven ||
        settlement.Kind == SettlementKind.European && settlement.Prosperity >= SettlementProsperity.Modest;

    public bool HasSettlementCannon(Settlement settlement) =>
        settlement.Kind is SettlementKind.European or SettlementKind.Haven;

    public IEnumerable<Good> SettlementGoods(Settlement settlement) =>
        new[] { Good.Provisions, settlement.Staple, settlement.Kind switch
        {
            SettlementKind.Mission => settlement.Staple == Good.Cloth ? Good.Cocoa : Good.Cloth,
            SettlementKind.Village => settlement.Staple == Good.Cocoa ? Good.Logwood : Good.Cocoa,
            SettlementKind.European => settlement.Staple == Good.Cloth ? Good.Tobacco : Good.Cloth,
            _ => settlement.Staple == Good.Munitions ? Good.Luxuries : Good.Munitions,
        } }.Distinct();

    public int MinorGoodsStock(Settlement settlement, Good good) =>
        settlement.TradeStocks.GetValueOrDefault(good, settlement.Prosperity == SettlementProsperity.Prosperous ? 5 : 2);

    public int MinorCannonStock(Settlement settlement) => settlement.CannonStock ??
        (settlement.Kind == SettlementKind.Haven ? 4 : 2);

    public (int Buy, int Sell, string? Blocked) SettlementCannonQuote(Settlement settlement)
    {
        var buy = (int)Math.Ceiling(CannonReplacementPrice * (2.2 - .12 * MinorCannonStock(settlement)));
        return (buy, Math.Max(1, (int)Math.Floor(CannonReplacementPrice * .8)),
            VisitingSettlement != settlement || !HasSettlementCannon(settlement)
                ? "There is no cannon counter here." : SettlementTradeRefusal(settlement));
    }

    public Reply TradeSettlementCannon(Settlement settlement, bool buy)
    {
        var (ask, bid, blocked) = SettlementCannonQuote(settlement);
        if (blocked is not null) return Reply.No(blocked);
        var stock = MinorCannonStock(settlement);
        if (buy)
        {
            if (stock == 0 || Player.Guns >= Flagship.Guns || Purse < ask)
                return Reply.No(stock == 0 ? "They have no cannon to spare." :
                    Player.Guns >= Flagship.Guns ? "All the gunports are filled." : $"One cannon costs {ask} pesos.");
            Spend(ask);
            settlement.Purse += ask;
        }
        else
        {
            if (stock >= 6 || Player.Guns <= 1 || settlement.Purse < bid)
                return Reply.No("The counter cannot take another gun, or none can be spared from the flagship.");
            settlement.Purse -= bid;
            Company.Chest += bid;
        }

        settlement.CannonStock = stock + (buy ? -1 : 1);
        Player.Fit(guns: Player.Guns + (buy ? 1 : -1));
        return Reply.Yes(buy ? $"A cannon bought and mounted for {ask} pesos." : $"One cannon sold for {bid} pesos.");
    }

    public (double Cost, int Days, string? Blocked) SettlementRepairQuote(Settlement settlement)
    {
        var damage = (1 - Player.Hull) + .6 * (1 - Player.Sails);
        var cost = Math.Ceiling(Flagship.Price * (Rules.Data.Yard.Hull * (1 - Player.Hull) + Rules.Data.Yard.Sails * (1 - Player.Sails)) * 1.25);
        var days = Math.Max(1, (int)Math.Ceiling(Rules.Data.Yard.Days * Math.Min(1, damage)));
        var blocked = VisitingSettlement != settlement || !HasSettlementYard(settlement)
            ? "No carpenter has opened a yard at this anchorage."
            : SettlementTradeRefusal(settlement) ?? (damage <= 1e-6 ? "The flagship's hull and sails are sound."
                : Purse < cost ? $"The carpenter needs {cost:0} pesos for the work." : null);
        return (cost, days, blocked);
    }

    public Reply RepairAtSettlement(Settlement settlement)
    {
        var (cost, days, blocked) = SettlementRepairQuote(settlement);
        if (blocked is not null) return Reply.No(blocked);
        Spend(cost);
        settlement.Purse += cost;
        Player.Fit(1, 1);
        Pass(days);
        var text = $"{settlement.Name}'s carpenter restored your hull and sails for {cost:0} pesos in {days} d.";
        Note(LogKind.Port, text);
        return Reply.Yes(text);
    }

    public (double Cost, int Days, string? Blocked) SettlementHammocksQuote(Settlement settlement)
    {
        var fitting = FittingRules.Types[Fitting.Hammocks];
        var cost = Math.Ceiling(1.25 * (fitting.Labour + Flagship.Price * fitting.Materials));
        var stapleName = Rules.Data.Goods[settlement.Staple].Name.ToLowerInvariant();
        var reason = VisitingSettlement != settlement || settlement.Kind != SettlementKind.Haven
            ? "Only a pirate haven yard can hang additional hammocks here."
            : State.Fittings.Contains(Fitting.Hammocks) ? "The flagship already has additional hammocks."
            : settlement.StapleStock < 2 ? $"Needs 2 tons of {stapleName} in stock here (only {Math.Floor(settlement.StapleStock):0} t available)."
            : SpendableFortune < cost ? $"You need {cost:0} spendable pesos of your own." : null;
        return (cost, fitting.Days + 1, reason);
    }

    public Reply FitAtSettlementYard(Settlement settlement)
    {
        var (cost, days, blocked) = SettlementHammocksQuote(settlement);
        if (blocked is not null) return Reply.No(blocked);
        Company.Fortune -= cost;
        settlement.Purse += cost;
        settlement.StapleStock -= 2;
        State.Fittings.Add(Fitting.Hammocks);
        EquipFleet();
        Pass(days);
        return Reply.Yes($"Extra hammocks fitted to the flagship for {cost:0} pesos in {days} d.");
    }

    public double SettlementPrizeBid(Settlement settlement, Prize prize) =>
        Math.Min(Math.Floor(settlement.Purse * .6), Math.Floor(Fetches(prize) * .65));

    public string? CannotSellSettlementPrize(Settlement settlement, Prize prize) =>
        VisitingSettlement != settlement || !HasSettlementYard(settlement) ? "No shipwright buys prizes here." :
        SettlementTradeRefusal(settlement) ??
        (!State.Prizes.Contains(prize) ? "She is no longer alongside." :
        prize.Captain is not null ? "Recall her captain before selling the prize." :
        Laden > Hold - PrizeHold(prize) + .01 ? "Make room in the other holds before selling her." :
        SettlementPrizeBid(settlement, prize) < 1 ? "The shipwright has no purse for this prize." : null);

    public Reply SellSettlementPrize(Settlement settlement, Prize prize)
    {
        if (CannotSellSettlementPrize(settlement, prize) is { } reason) return Reply.No(reason);
        var bid = SettlementPrizeBid(settlement, prize);
        State.Prizes.Remove(prize);
        settlement.Purse -= bid;
        Company.Chest += bid;
        State.Deeds.Plunder += bid;
        MenBack((int)PrizeCrew(prize));
        var text = $"Sold the {prize.Name} at {settlement.Name} for {bid:0} pesos.";
        Note(LogKind.Port, text);
        RecordFame();
        return Reply.Yes(text);
    }

    private void PlanMinorHavenCall(Vessel vessel)
    {
        if (vessel.MinorHavenAfter > Day || vessel.Dispatch is not null || vessel.From == vessel.To ||
            RivalOf(vessel) is null || Concerning(vessel) is not null) return;
        var at = Rules.Chart.Aim(vessel.From);
        var end = Rules.Chart.Aim(vessel.To);
        if (vessel.Hull >= .92 && vessel.Sails >= .92 && Day < 90) return;
        // Rivals stop where a watering break adds little to their existing course.
        var direct = (at - end).Length;
        var candidate = Settlements.Where(s => s.Kind == SettlementKind.Haven)
            .Select(s => (s, spot: Rules.Chart.Aim(s.Mark)))
            .Where(s => (s.spot - at).Length is > 180 and < 2400 && (s.spot - end).Length > 180)
            .Select(s => (s.s, detour: (s.spot - at).Length + (s.spot - end).Length - direct))
            .Where(p => p.detour < 600).OrderBy(p => p.detour).FirstOrDefault();
        if (candidate.s is not null) vessel.MinorHavenCall = candidate.s.Mark;
        else vessel.MinorHavenAfter = Day + 20;
    }

    public IEnumerable<Rival> SettlementRivals(Settlement settlement) => settlement.Kind == SettlementKind.Haven
        ? State.Rivals.Where(r => RivalShip(r) is { Lying: true, MinorHavenCall: var call } && call == settlement.Mark)
        : [];

    public Reply HearSettlementRival(Settlement settlement, Rival rival)
    {
        if (VisitingSettlement != settlement || !SettlementRivals(settlement).Contains(rival) || RivalShip(rival) is not { } ship)
            return Reply.No("That captain has already moved on.");
        var text = $"{Profile(rival).Name} drinks at {settlement.Name}. The {ship.Name} is bound for {PlaceName(ship.To)}.";
        Note(LogKind.Sea, text);
        return Reply.Yes(text);
    }
}
