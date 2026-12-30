namespace OnTheAccount.Sim;

public enum Job { Quartermaster, Navigator, MasterGunner, Boatswain, Carpenter, Surgeon, Cooper, Cook, Sailmaker }
public enum Disposition { Cautious, Steady, Reckless }

/// <summary>One individual, whether serving aboard the flagship or commanding a prize.</summary>
public sealed partial class Officer
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required Job Job { get; init; }
    public required Disposition Temperament { get; init; }
    [Limits(1, 3)] public int Skill { get; set; } = 1;
    [Limits(0, 100)] public double Loyalty { get; set; } = 50;
}

/// <summary>Comparable crew, fighting berth and hold figures for one fleet hull.</summary>
public sealed record FleetCrewInfo(
    string Name,
    string ClassName,
    int CurrentHands,
    int FightingHands,
    int ReserveHands,
    int MinCrew,
    int FightingBerths,
    int MaxCarryingHands,
    double ReserveTons,
    double BaseHold,
    double EffectiveHold);

public sealed partial class Career
{
    public const int OfficerCapacity = 6;

    public FleetCrewInfo InspectFleetCrew(Prize? prize = null)
    {
        if (prize is null)
        {
            var current = (int)Math.Floor(Player.Crew);
            var fighting = (int)Math.Floor(Player.FightingCrew);
            var berths = BerthLimit;
            var reserves = Math.Max(0, current - berths);
            var reserveTons = ReserveSpace(Player.Crew, berths);
            return new(State.Flagship, Flagship.Name, current, fighting, reserves, Flagship.MinCrew,
                berths, CarryingCrewLimit(Player.Kind, State.Fittings), reserveTons, Flagship.Hold, Flagship.Hold - reserveTons);
        }
        var kind = Rules.Ships[prize.Kind];
        var hands = (int)Math.Floor(PrizeCrew(prize));
        var fighters = (int)Math.Floor(PrizeFightingCrew(prize));
        var rating = Capacity(prize.Kind, prize.Fittings);
        var prizeReserves = Math.Max(0, hands - rating);
        var tons = ReserveSpace(PrizeCrew(prize), rating);
        return new(prize.Name, kind.Name, hands, fighters, prizeReserves, kind.MinCrew,
            rating, CarryingCrewLimit(prize.Kind, prize.Fittings), tons, kind.Hold, kind.Hold - tons);
    }

    public int FleetCount => 1 + State.Prizes.Count + State.Cruises.Count + State.Hideout.Guards.Count;
    public int BerthLimit => Capacity(Player.Kind, State.Fittings);
    public Officer? Skipper(Prize prize) => prize.Captain is null ? null : State.Officers.Find(o => o.Id == prize.Captain);

    public Prize? CommandOf(Officer officer)
    {
        foreach (var prize in State.Prizes) if (prize.Captain == officer.Id) return prize;
        foreach (var cruise in State.Cruises) if (cruise.Prize.Captain == officer.Id) return cruise.Prize;
        foreach (var prize in HideoutGuards) if (prize.Captain == officer.Id) return prize;
        return null;
    }

    public bool IsAboard(Officer officer) => State.Officers.Contains(officer) && CommandOf(officer) is null;

    public Officer? Aboard(Job job)
    {
        foreach (var officer in State.Officers)
            if (officer.Job == job && CommandOf(officer) is null) return officer;
        return null;
    }

    public bool Has(Job job) => Aboard(job) is not null;

    public string? CannotAssign(Prize prize, Officer? officer)
    {
        if (Here is null) return "Change commands in port.";
        if (!State.Prizes.Contains(prize)) return "She must be in port with you.";
        if (officer is null) return prize.Captain is null ? "She has no captain." : null;
        if (!State.Officers.Contains(officer)) return "That officer is no longer with you.";
        if (CommandOf(officer) is { } command) return $"{officer.Name} already commands the {command.Name}.";
        return null;
    }

    /// <summary>Each command is recorded only on the hull. Changing posts costs the flagship a specialist.</summary>
    public Reply Assign(Prize prize, Officer? officer)
    {
        if (CannotAssign(prize, officer) is { } why) return Reply.No(why);
        var former = Skipper(prize);
        ResetFleetOrder(prize);
        prize.Captain = officer?.Id;
        if (officer is not null) OfficerCommanded(officer, prize);
        EquipFleet();
        var text = (former is null ? "" : $"{former.Name} returns to the flagship. ")
            + (officer is null ? $"The {prize.Name} will follow in tow." : $"{officer.Name} takes command of the {prize.Name}.");
        Note(LogKind.Crew, text);
        return Reply.Yes(text);
    }

    public Reply SetPrizeCrew(Prize prize, int men)
    {
        if (Here is null || !State.Prizes.Contains(prize)) return Reply.No("Both ships must be here in port.");
        if (CrewTransferBlocked(prize, men) is { } reason) return Reply.No(reason);
        var change = men - PrizeCrew(prize);
        prize.Crew = men;
        Player.Fit(crew: Player.Crew - change);
        var prizeFight = PrizeFightingCrew(prize);
        var prizeReserve = PrizeReserveCrew(prize);
        var prizeDetail = prizeReserve > 0 ? $" ({prizeFight:0} fighting, {prizeReserve:0} in reserve)" : $" ({prizeFight:0} fighting)";
        var flagDetail = ReserveCrew > 0 ? $" ({Player.FightingCrew:0} fighting, {ReserveCrew:0} in reserve)" : $" ({Player.FightingCrew:0} fighting)";
        var text = $"{men} men aboard the {prize.Name}{prizeDetail}, {Player.Crew:0} on the flagship{flagDetail}.";
        Note(LogKind.Crew, text);
        return Reply.Yes(text);
    }

    /// <summary>Most hands that can move in one direction, accounting for the hold space released and occupied.</summary>
    public int TransferableHands(Prize prize, bool toPrize)
    {
        var current = (int)PrizeCrew(prize);
        var upper = toPrize
            ? Math.Min(CarryingCrewLimit(prize.Kind, prize.Fittings) - current, (int)Player.Crew - Flagship.MinCrew)
            : Math.Min(CarryingCrewLimit(Player.Kind, State.Fittings) - (int)Math.Ceiling(Player.Crew),
                current - Rules.Ships[prize.Kind].MinCrew);
        var rating = Capacity(prize.Kind, prize.Fittings);
        var spaceInBerths = toPrize ? Math.Max(0, rating - current) : Math.Max(0, BerthLimit - Player.Crew);
        var reservesLeaving = toPrize ? ReserveCrew : Math.Max(0, current - rating);
        var across = (int)Math.Floor(spaceInBerths + reservesLeaving + Room / TonsPerReserve + 1e-9);
        return Math.Max(0, Math.Min(upper, across));
    }

    private string? CrewTransferBlocked(Prize prize, int men)
    {
        var min = Rules.Ships[prize.Kind].MinCrew;
        var max = CarryingCrewLimit(prize.Kind, prize.Fittings);
        var current = PrizeCrew(prize);
        var flagship = Player.Crew + current - men;
        if (men < min || men > max) return $"The {prize.Name} takes between {min} and {max} men.";
        if (flagship < Flagship.MinCrew) return $"Keep at least {Flagship.MinCrew} men on the flagship.";
        if (flagship > CarryingCrewLimit(Player.Kind, State.Fittings)) return "The flagship has nowhere to put the returning crew.";
        if (men == current) return "They are aboard already.";
        var rating = Capacity(prize.Kind, prize.Fittings);
        var extra = ReserveSpace(flagship, BerthLimit) + ReserveSpace(men, rating)
            - ReserveSpace(Player.Crew, BerthLimit) - ReserveSpace(current, rating);
        return extra > Room + 1e-9 ? "Make room in the hold for the extra hands first." : null;
    }

    private void LoseOfficer(Officer officer, string reason)
    {
        if (!State.Officers.Contains(officer)) return;
        if (CommandOf(officer) is { } prize)
        {
            if (State.Prizes.Contains(prize))
            {
                ResetFleetOrder(prize);
                prize.Captain = null;
            }
            else if (State.Hideout.Guards.Remove(prize))
            {
                ExposeHideout(45, $"{officer.Name} carried word of the cove ashore.");
                Note(LogKind.Sea, $"The {prize.Name} is gone from the cove with {officer.Name}.");
            }
            else ClearOfficerCruise(officer);
        }
        State.Officers.Remove(officer);
        MarkOfficerGone(officer);
        EquipFleet();
        Note(LogKind.Crew, $"{officer.Name} is gone, {reason}.");
    }

    private void ValidateCommands()
    {
        foreach (var mission in State.Missions)
            if ((mission.Giver == Giver.Officer) != (mission.Sponsor is not null) ||
                mission.Sponsor is { } id && !Rules.Data.Officers.Roster.ContainsKey(id))
                throw new InvalidDataException("A mission has an unknown sponsor.");
        HashSet<string> commanders = [];
        var live = State.Vessels.Where(v => v.Ship >= 0).Select(v => v.Ship).ToHashSet();
        if (FleetCount > FleetCapacity) throw new InvalidDataException("Too many ships.");
        foreach (var prize in State.Prizes.Concat(State.Cruises.Select(c => c.Prize)).Concat(HideoutGuards))
        {
            if (prize.Ship >= 0 && (!live.Add(prize.Ship) || World.Find(prize.Ship)?.Fate == Fate.Sunk || State.InPort is not null))
                throw new InvalidDataException("A prize is not sailing independently of the other hulls.");
            if (prize.Captain is { } id && (Skipper(prize) is null || !commanders.Add(id)))
                throw new InvalidDataException("A prize has a missing captain or one who commands another ship.");
            if (prize.Crew is { } crew && (crew < 0 || crew > CarryingCrewLimit(prize.Kind, prize.Fittings)))
                throw new InvalidDataException("A prize has an impossible crew.");
        }
    }
}
