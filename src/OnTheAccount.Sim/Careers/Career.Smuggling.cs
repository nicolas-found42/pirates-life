namespace OnTheAccount.Sim;

/// <summary>One run in a ship's boat. The quoted lot fits both the hold and the buyer's purse.</summary>
public sealed record Offer(string Harbour, Good Goods, double Tons, double Pesos, double Risk);

public sealed partial class Career
{
    public string? ClosedHarbour => AtSea && World.Engagement is null && Offing is { } key && Refusal(key) is not null ? key : null;

    public Offer? Boatload(Good good, int limit)
    {
        if (ClosedHarbour is not { } key || limit <= 0) return null;
        var port = State.Ports[key];
        var tons = Math.Min(Company.Cargo[good], limit);
        var (loaded, value) = (0.0, 0.0);
        while (tons - loaded > .01)
        {
            var part = Math.Min(tons - loaded, 1);
            var price = Bid(key, good, port.Stores[good] + loaded + part) * Rules.Data.Trade.BoatPremium * part;
            if (value + price > port.Purse) break;
            value += price;
            loaded += part;
        }
        var watch = Math.Clamp(.04 + port.Fort / 1000.0 + port.Garrison / 8000.0, .04, .25);
        var risk = 1 - (1 - watch) * Math.Pow(.968, loaded + port.Inspection);
        return loaded == 0 ? null : new Offer(key, good, loaded, value, risk);
    }

    public Reply Smuggle(Good good, int limit)
    {
        if (Boatload(good, limit) is not { } lot) return Reply.No("No buyer for that cargo here.");
        var port = State.Ports[lot.Harbour];
        port.Inspection += lot.Tons;
        Company.Cargo[good] -= lot.Tons;
        Gone(good, lot.Tons);
        port.Stores[good] += lot.Tons;
        var goodName = Rules.Data.Goods[good].Name.ToLowerInvariant();
        var what = $"{lot.Tons:0.#} tons of {goodName}";
        // Each round trip takes six hours. Resolve the quoted price and seizure
        // before the next day can replenish either the purse or the stores.
        if (luck.Chance(lot.Risk))
        {
            Offend(Town(lot.Harbour).Nation, Rules.Data.Standing.Attack, $"Customs seized {what} at {PlaceName(lot.Harbour)}", rewardEnemies: false);
            Pass(.25);
            return Reply.No($"The watch seized {what}. No payment. {Company.Cargo[good]:0.#} t of {goodName} remain aboard and {Company.Chest:0} pesos remain in the chest.");
        }
        Company.Chest += lot.Pesos;
        port.Purse -= lot.Pesos;
        Note(LogKind.Trade, $"You ran {what} ashore at {PlaceName(lot.Harbour)} for {lot.Pesos:0} pesos.");
        Pass(.25);
        return Reply.Yes($"The boat returns with {lot.Pesos:0} pesos in the chest ({Company.Chest:0} pesos total). {Company.Cargo[good]:0.#} t of {goodName} remain aboard.");
    }
}
