namespace OnTheAccount.Sim;

public sealed record PrizeDisposal(double HoldAfter, double Excess, int Returned, int Discharged, double Payout, string? Closed);

public sealed partial class Career
{
    public const int FleetCapacity = 6;

    public PrizeDisposal QuotePrizeDisposal(Prize prize, bool sale)
    {
        if (!State.Prizes.Contains(prize)) return new(Hold, 0, 0, 0, 0, "She isn't here alongside you.");
        var hands = (int)Math.Floor(PrizeCrew(prize));
        var after = Hold - PrizeHold(prize);
        var excess = Math.Max(0, Laden - after);
        var deck = Math.Max(0, BerthLimit - Player.Crew);
        var possible = Math.Max(0, after - Laden) / TonsPerReserve + deck;
        var returned = Math.Min(hands, Math.Max(0, (int)Math.Floor(Math.Min(possible,
            CarryingCrewLimit(Player.Kind, State.Fittings) - Player.Crew) + 1e-9)));
        after -= ReserveSpace(Player.Crew + returned, BerthLimit) - ReserveSpace(Player.Crew, BerthLimit);
        var closed = sale
            ? Here is not { Yard: > 0 } ? "There is no shipwright here."
            : prize.Captain is not null && excess > .01 ? $"Recall her captain to the flagship and sell or unload {excess:0.##} tons first."
            : prize.Captain is not null ? "Recall her captain to the flagship before you sell her."
            : excess > .01 ? $"Sell or unload {excess:0.##} tons first."
            : null
            : !CanSave || !AtSea ? "Wait until you are at sea and clear of action."
            : World.Find(prize.Ship) is not { Fate: Fate.Afloat } ship || (ship.Position - Player.Position).Length > 180
                ? "Bring her within 180 metres of the flagship."
                : null;
        return new(after, excess, returned, hands - returned, sale ? Fetches(prize) : 0, closed);
    }

    public IReadOnlyList<(Good Good, double Tons)> CargoToShed(double excess)
    {
        if (excess <= 1e-9) return [];
        var cargo = new List<(Good Good, double Tons)>();
        foreach (var good in Goods.Where(g => g != Good.Provisions).OrderBy(g => Rules.Data.Goods[g].Price).Append(Good.Provisions))
        {
            if (excess <= 1e-9) break;
            var tons = Math.Min(excess, Company.Cargo[good]);
            if (tons > 0) cargo.Add((good, tons));
            excess -= tons;
        }
        return cargo;
    }

    public Reply ScuttlePrize(Prize prize)
    {
        var quote = QuotePrizeDisposal(prize, sale: false);
        if (quote.Closed is { } why) return Reply.No(why);
        var officer = Skipper(prize);
        Stow(prize);
        State.Prizes.Remove(prize);
        Player.Fit(crew: Player.Crew + quote.Returned);
        TrimCargo();
        CountShares();
        EquipFleet();
        var text = $"The {prize.Name} is scuttled. {quote.Returned} return, {quote.Discharged} leave in boats, and {quote.Excess:0.##} tons go overboard.";
        if (officer is not null) text += $" {officer.Name} returns to the flagship.";
        Note(LogKind.Sea, text);
        return Reply.Yes(text);
    }

    public Reply RenameFleetVessel(Prize? prize, string name)
    {
        if (!CanSave || Retired) return Reply.No("Finish the action before renaming a ship.");
        if (prize is not null && !State.Prizes.Contains(prize)) return Reply.No("She isn't here alongside you.");
        if (string.IsNullOrEmpty(name)) return Reply.No("Enter a ship name between 1 and 32 characters.");
        if (name.Any(char.IsControl)) return Reply.No("Ship names cannot contain control characters.");
        name = name.Trim();
        if (name.Length == 0) return Reply.No("Enter a ship name between 1 and 32 characters.");
        if (name.Length > 32) return Reply.No("Keep ship names to 32 characters or fewer.");
        var old = prize?.Name ?? State.Flagship;
        if (prize is null) State.Flagship = name;
        else prize.Name = name;
        Note(LogKind.Sea, $"You change the name of the {old} to the {name}.");
        return Reply.Yes($"She is now the {name}.");
    }

    public string? CannotShiftFlag(Prize prize)
    {
        if (!CanSave || Retired) return "Finish the action before moving your flag.";
        if (!State.Prizes.Contains(prize)) return "She must be here alongside you.";
        if (Here is null && (!AtSea || World.Find(prize.Ship) is not { Fate: Fate.Afloat } ship ||
            (ship.Position - Player.Position).Length > 180))
            return "Bring her within 180 metres of the flagship.";
        var old = Player;
        var next = Rules.Ships[prize.Kind];
        var crew = old.Crew - old.Class.MinCrew + PrizeCrew(prize);
        if (old.Crew < old.Class.MinCrew) return "There are too few men to leave on the old flagship.";
        if (crew < next.MinCrew) return "You don't have the men to sail them all.";
        var capacity = CarryingCrewLimit(prize.Kind, prize.Fittings);
        if (crew > capacity) return $"The {prize.Name} can carry {capacity} men. You'd need room for {crew:0}.";
        var extra = ReserveSpace(crew, Capacity(prize.Kind, prize.Fittings)) -
            ReserveSpace(Player.Crew, BerthLimit) - (next.Hold - PrizeHold(prize));
        return extra > Hold - Laden + 1e-9 ? "Free space in the hold before moving that many hands." : null;
    }
}
