namespace OnTheAccount.Sim;

public sealed record YardWork(double Labour, double GunPrice, int Guns, double Days, double Hull, double Sails, string? Closed)
{
    public double Total => Labour + GunPrice * Guns;
}

public sealed partial class Career
{
    public RankData? YardRank => RankHere;

    public YardWork QuoteYardWork(Prize? prize = null, bool replaceGuns = true, bool affordable = true)
    {
        var hull = prize?.Hull ?? Player.Hull;
        var sails = prize?.Sails ?? Player.Sails;
        var kind = prize is null ? Flagship : Rules.Ships[prize.Kind];
        var guns = prize?.Guns ?? Player.Guns;
        if (Here is not { Yard: > 0 } town)
            return new(0, 0, 0, 0, hull, sails, "There is no shipwright here.");
        if (prize is not null && !State.Prizes.Contains(prize))
            return new(0, 0, 0, 0, hull, sails, "That prize isn't here.");
        var labour = Math.Round(town.Yard * (RankHere?.Repairs ?? 1) * kind.Price *
            (Rules.Data.Yard.Hull * (1 - hull) + Rules.Data.Yard.Sails * (1 - sails)));
        var labourDays = Rules.Data.Yard.Days * Math.Max(1 - hull, .6 * (1 - sails));
        var gunPrice = YardGunPrice(town.Yard);
        var share = affordable && labour > 0 ? Math.Min(1, Purse / labour) : 1;
        var missing = replaceGuns ? Math.Max(0, kind.Guns - guns) : 0;
        var replacement = affordable ? (int)Math.Min(missing, Math.Floor(Math.Max(0, Purse - labour * share) / gunPrice)) : missing;
        var closed = share < .02 ? "You can't pay for any of it."
            : replacement == 0 && labourDays == 0 ? missing > 0 ? "You can't pay for a replacement cannon." : "She is sound from truck to keel."
            : null;
        var days = closed is null ? Math.Max(1, Math.Ceiling(labourDays * share + replacement * .2)) : 0;
        return new(labour * share, gunPrice, replacement, days, hull + (1 - hull) * share, sails + (1 - sails) * share, closed);
    }

    public double YardRepairShare(Prize? prize = null, bool replaceGuns = true, bool affordable = true)
    {
        var hull = prize?.Hull ?? Player.Hull;
        var sails = prize?.Sails ?? Player.Sails;
        if (1 - hull <= 1e-9 && 1 - sails <= 1e-9) return 0;
        var work = QuoteYardWork(prize, replaceGuns, affordable);
        var full = QuoteYardWork(prize, replaceGuns, affordable: false);
        if (work.Closed is not null) return 0;
        return full.Labour > 0 ? Math.Clamp(work.Labour / full.Labour, 0, 1) : 1;
    }

    public Reply RepairVessel(Prize? prize, bool replaceGuns)
    {
        var quote = QuoteYardWork(prize, replaceGuns);
        if (quote.Closed is { } why) return Reply.No(why);
        var name = prize?.Name ?? State.Flagship;
        Spend(quote.Total);
        if (prize is null) Player.Fit(quote.Hull, quote.Sails, guns: Player.Guns + quote.Guns);
        else (prize.Hull, prize.Sails, prize.Guns) = (quote.Hull, quote.Sails, prize.Guns + quote.Guns);
        Pass(quote.Days);
        return Reply.Yes($"The {name} comes out of the yard for {quote.Total:0.##} pesos in {quote.Days:0} days.");
    }
}
