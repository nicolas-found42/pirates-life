namespace OnTheAccount.Sim;

public sealed record CannonQuote(int Stock, int Buy, int Sell, string? CannotBuy, string? CannotSell);

public sealed partial class Career
{
    private const int MaximumCannonStock = 64;
    private const int CannonRestockDays = 3;

    // Crown and hideout discounts still apply to labour. A replacement gun
    // always costs more than a merchant will pay for the same gun.
    private double CannonReplacementPrice => Math.Max(4, Rules.Data.Yard.Gun);
    private double YardGunPrice(double rate) => Math.Ceiling(Math.Max(1, rate) * CannonReplacementPrice);
    private int MissingGuns => Math.Max(0, Flagship.Guns - Player.Guns);

    private int CannonStock(string key)
    {
        var port = State.Ports[key];
        var usual = Math.Clamp((int)Math.Sqrt(Rules.Data.Towns[key].Stores[Good.Munitions].Usual), 2, MaximumCannonStock / 2);
        if (port.CannonStock is not { } last) return usual;
        var changes = ((int)Day - port.CannonStockDay) / CannonRestockDays;
        return last + Math.Clamp(usual - last, -changes, changes);
    }

    public CannonQuote QuoteCannon()
    {
        var closed = Retired ? "Your career has ended."
            : State.InPort is not { } harbour || !CanSave ? "Bring your ship into port to trade cannon."
            : MerchantRefusal(harbour);
        if (closed is not null) return new(0, 0, 0, closed, closed);

        var key = State.InPort!;
        var stock = CannonStock(key);
        var town = Rules.Data.Towns[key];
        var port = State.Ports[key];
        var ruler = port.Ruler ?? town.Nation;
        var usual = town.Stores[Good.Munitions].Usual;
        var localRate = PriceAt(port, ruler, Good.Munitions, usual, port.Stores[Good.Munitions]) / Rules.Data.Goods[Good.Munitions].Price;
        double Ask(int amount) => CannonReplacementPrice * Math.Clamp(1.2 * localRate + .15 * (6 - amount), 1, 4);
        var buy = (int)Math.Ceiling(Ask(stock));
        var sell = Math.Max(1, (int)Math.Floor(Math.Min(Ask(stock + 1) * BidShare(port, town, ruler), CannonReplacementPrice * .88)));

        var cannotBuy = Player.Guns >= Flagship.Guns ? "All the flagship's gunports are filled."
            : stock == 0 ? "The merchant has no cannon in stock."
            : Purse < buy ? $"You need {buy:0} pesos for one cannon." : null;
        var cannotSell = Player.Guns <= 0 ? "The flagship carries no cannon."
            : stock >= MaximumCannonStock ? "The merchant has no room for another cannon."
            : port.Purse < sell ? $"The merchant has only {port.Purse:0} pesos left." : null;
        return new(stock, buy, sell, cannotBuy, cannotSell);
    }

    public Reply BuyCannon()
    {
        var quote = QuoteCannon();
        if (quote.CannotBuy is { } why) return Reply.No(why);
        Spend(quote.Buy);
        HerePort.Purse += quote.Buy;
        MoveCannon(quote.Stock - 1, Player.Guns + 1);
        return Reply.Yes($"Mounted a cannon on the {State.Flagship} for {quote.Buy:0} pesos.");
    }

    public Reply SellCannon()
    {
        var quote = QuoteCannon();
        if (quote.CannotSell is { } why) return Reply.No(why);
        HerePort.Purse -= quote.Sell;
        Company.Chest += quote.Sell;
        MoveCannon(quote.Stock + 1, Player.Guns - 1);
        return Reply.Yes($"Sold a cannon from the {State.Flagship} for {quote.Sell:0} pesos.");
    }

    private void MoveCannon(int stock, int guns)
    {
        (HerePort.CannonStock, HerePort.CannonStockDay) = (stock, (int)Day);
        Player.Fit(guns: guns);
    }

    private void ValidateCannonStock()
    {
        if (State.Ports.Values.Any(p => p.CannonStock is < 0 or > MaximumCannonStock ||
            p.CannonStockDay < 0 || p.CannonStockDay > Day || p.CannonStock is null && p.CannonStockDay != 0))
            throw new InvalidDataException("A merchant has an invalid cannon inventory.");
    }
}
