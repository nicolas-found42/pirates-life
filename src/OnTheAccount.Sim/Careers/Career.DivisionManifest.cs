namespace OnTheAccount.Sim;

public sealed record DivisionAsset(string Name, string Disposition, double Proceeds = 0);

public sealed partial class Career
{
    public string? DivisionPlace => State.InPort is { } key ? PlaceName(key)
        : VisitingHideout ? HomeCove?.Name
        : VisitingSettlement is { Kind: SettlementKind.European or SettlementKind.Haven } settlement ? settlement.Name
        : null;

    public string? CannotDivide(Division payout) => Retired ? "Your career has ended."
        : DivisionPlace is null ? "The crew wants to be ashore at a town, haven or home cove with its money."
        : !CanSave ? "Settle the present business before dividing."
        : payout.Chest + payout.Extra < 1 ? "There is less than one peso to divide. Bring back a prize, cargo or gold for the chest."
        : null;

    public bool RefitReachesDeadline => Day + Rules.Data.Crew.DivideDays >= World.DayLimit;
    public DateOnly NextVoyageDate => ReportDay(Math.Min(World.DayLimit, Day + Rules.Data.Crew.DivideDays));

    public string DeadlineSettlementRule =>
        "Finishing ashore liquidates uncommanded prizes and trade cargo in the final split. Reaching the deadline at sea splits only undivided gold, leaving prizes and cargo unsold.";

    public string ProtectedDivisionExplanation(double captainShare)
    {
        if (captainShare < 1) return "No captain’s cut is due from an empty split.";
        var standard = Math.Floor(captainShare * ProtectedSavingsShare);
        var locked = ProtectedDivisionGain(captainShare);
        var spendableAfter = SpendableFortune + captainShare - locked;
        var protectedAfter = ProtectedSavings + locked;
        var totalAfter = Company.Fortune + captainShare;
        var lockRule = locked < standard
            ? $"Default 75% lock ({standard:N0} pesos) reduced to {locked:N0} pesos so you retain up to {ProtectedSavingsReserve:N0} spendable pesos."
            : $"Default 75% of your cut ({locked:N0} pesos) locks into protected savings while keeping at least {ProtectedSavingsReserve:N0} spendable.";
        var land = TotalLandAcres > 0 ? $" Land estate {TotalLandAcres:N0} acres ({LandEstateValue:N0} pesos)." : "";
        return $"{lockRule} Personal fortune after split: {totalAfter:N0} pesos ({spendableAfter:N0} spendable + {protectedAfter:N0} protected).{land}";
    }

    private double DivisionSaleValue()
    {
        var gross = State.Prizes.Where(prize => prize.Captain is null).Sum(Fetches)
            + CargoLiquidation(Company.Cargo.Where(line => line.Key != Good.Provisions)
                .Sum(line => line.Value * Rules.Data.Goods[line.Key].Price));
        return gross + Brokerage(gross);
    }

    private static double CargoLiquidation(double value) => Math.Round(value * .6);

    private double Brokerage(double value) => Aboard(Job.Quartermaster) is { } broker
        ? Math.Round(value * (.04 + .02 * broker.Skill))
        : 0;

    /// <summary>Sale lines are the same inputs used for the payout. Rounding is applied to the cargo total.</summary>
    public IReadOnlyList<DivisionAsset> DivisionAssets()
    {
        var assets = new List<DivisionAsset>();
        foreach (var prize in State.Prizes)
            assets.Add(prize.Captain is null ? new(prize.Name, "sold", Fetches(prize)) : new(prize.Name, "retained with her captain"));
        foreach (var cruise in State.Cruises)
            assets.Add(new(cruise.Prize.Name, "retained on her own voyage"));
        foreach (var prize in State.Hideout.Berths)
            assets.Add(new(prize.Name, "retained at the hideout"));
        foreach (var guard in State.Hideout.Guards)
            assets.Add(new(guard.Name, "retained on hideout watch"));

        var cargo = 0.0;
        foreach (var (good, tons) in Company.Cargo.Where(pair => pair.Value > 0))
        {
            var name = $"{tons:0.#} t of {Rules.Data.Goods[good].Name.ToLowerInvariant()}";
            if (good == Good.Provisions)
            {
                assets.Add(new(name, "retained aboard"));
                continue;
            }
            var previous = cargo;
            cargo += tons * Rules.Data.Goods[good].Price;
            assets.Add(new(name, "sold", CargoLiquidation(cargo) - CargoLiquidation(previous)));
        }

        if (Aboard(Job.Quartermaster) is { } broker)
        {
            var bonus = Brokerage(assets.Sum(line => line.Proceeds));
            if (bonus > 0) assets.Add(new(broker.Name, "brokerage bonus", bonus));
        }
        return assets;
    }

    private string[] EquipmentManifest() => State.Equipment.OrderBy(pair => pair.Key)
        .Select(pair => GearName(pair.Key, pair.Value)).ToArray();

    private static string ReportEquipment(string[] before, string[] lost)
    {
        var kept = before.Except(lost).ToArray();
        return (lost.Length == 0 ? "" : $"Sea chest losses — {string.Join(", ", lost)}. ")
            + (kept.Length == 0 ? "" : $"Kept in the sea chest — {string.Join(", ", kept)}.");
    }
}
