namespace OnTheAccount.Sim;

public sealed partial class CareerState
{
    public int? SubscriberPayShip { get; set; }
    public int? SubscriberCharter { get; set; }
    public double SubscriberPayAfter { get; set; }
    public int? SubscriberHunter { get; set; }
    public double SubscriberHuntUntil { get; set; }
}

public sealed partial class Career
{
    private const double PayShipDelay = 14;
    private const double HunterCommissionDays = 35;

    public Vessel? PayShip => SubscriberVessel(State.SubscriberPayShip);
    public Vessel? AccountHunter => SubscriberVessel(State.SubscriberHunter);

    private Vessel? SubscriberVessel(int? id) => id is { } number ? State.Vessels.Find(v => v.Id == number) : null;

    private bool IsSubscriberShip(Vessel vessel) =>
        vessel.Id == State.SubscriberPayShip || vessel.Id == State.SubscriberHunter || vessel.Id == State.SubscriberCharter;

    private bool IsAccountHunter(Vessel vessel) => vessel.Id == State.SubscriberHunter && Day < State.SubscriberHuntUntil;

    // A charter exists only to carry the paymaster. Regular naval hulls go back to ordinary service.
    public bool ReturningCharter(Vessel vessel) => vessel.Id == State.SubscriberCharter && vessel.Id != State.SubscriberPayShip;

    public string? CannotDispatchPayShip(string port)
    {
        if (!IsPort(port) || RulerOf(port) != Nation.France) return "The paymaster needs a French harbour.";
        if ((State.InPort ?? Offing) != port) return "Visit the harbour or approach its anchorage to hear the schedule.";
        if (Scene is not null || Spoils is not null || World.Engagement is not null || Player.Fate != Fate.Afloat)
            return "Finish what you are doing before asking about the paymaster.";
        if (PayShip is { } pay) return $"The {pay.Name} is already bound for {PlaceName(pay.To)}.";
        if (SubscriberVessel(State.SubscriberCharter) is { } charter) return $"The borrowed {charter.Name} is still at sea.";
        if (Day < State.SubscriberPayAfter)
            return $"The pay office will arrange another voyage in {Math.Ceiling(State.SubscriberPayAfter - Day):0} days.";
        return null;
    }

    internal Reply DispatchPayShip(string port)
    {
        if (CannotDispatchPayShip(port) is { } why) return Reply.No(why);

        var vessel = State.Vessels.FirstOrDefault(v => v.Nation == Nation.France && v.Trade == Trade.Warship &&
            v.From == port && v.Ship < 0 && Idle(v) && !IsSubscriberShip(v));
        if (vessel is null)
        {
            vessel = CharterPayShip(port);
            State.SubscriberCharter = vessel.Id;
        }

        // Give the flagship time to get clear of the anchorage and come alongside.
        var destinations = Homes(Nation.France).Where(h => h != port && !Blockaded(h)).Concat(Rules.Chart.Map.Passages.Keys);
        var to = destinations.OrderBy(h => Metres(port, h) < 900).ThenBy(h => Metres(port, h)).First();
        vessel.SailsOn = Day;
        SetOut(vessel, to);
        State.SubscriberPayShip = vessel.Id;
        var news = $"The paymaster is aboard the {vessel.Name}, sailing from {PlaceName(port)} to {PlaceName(to)}.";
        Note(LogKind.Name, news);
        return Reply.Yes(news);
    }

    private Vessel CharterPayShip(string port)
    {
        const string kind = "sloop_of_war";
        var template = Rules.Ships[kind];
        var id = State.NextVessel++;
        var vessel = new Vessel
        {
            Id = id, Name = $"La Comptable {id}", Kind = kind, Nation = Nation.France, Trade = Trade.Warship,
            Temper = Rules.Temperaments.First(t => t.Value.Trades.Contains(Trade.Warship)).Key,
            Wits = Resolve(), From = port, To = port, Way = [], Along = 0,
            Position = Rules.Chart.Places[port], Cargo = [], Gold = 0,
            Crew = Math.Max(template.MinCrew, Math.Round(template.Crew * .65)), Guns = template.Guns, Hull = 1,
            Sails = 1, SailsOn = Day, Lying = true, Ship = -1,
        };
        State.Vessels.Add(vessel);
        return vessel;
    }

    internal void HireAccountHunter()
    {
        if (Day < State.SubscriberHuntUntil || AccountHunter is not null) return;
        State.SubscriberHuntUntil = Day + HunterCommissionDays;
        SendAccountHunter();
    }

    private void SendAccountHunter()
    {
        var ship = State.Vessels.Where(v => v.Trade == Trade.Warship && v.Ship < 0 && IsPort(v.From) &&
                !Blockaded(v.From) && Idle(v) && !IsSubscriberShip(v))
            .MinBy(v => (v.Position - Player.Position).Length);
        if (ship is null) return;

        var to = State.Ports.Keys.Where(h => h != ship.From && !Blockaded(h))
            .MinBy(h => (Rules.Chart.Places[h] - Player.Position).Length)
            ?? Lair(ship.Nation, Player.Position, ship.From);
        ship.SailsOn = Day;
        SetOut(ship, to);
        State.SubscriberHunter = ship.Id;
        Note(LogKind.Name, $"A Subscriber hired the {ship.Name} to find you. The captain has orders to look off {PlaceName(to)}.");
    }

    internal void ReleaseSubscriberShip(Vessel vessel)
    {
        if (State.SubscriberPayShip == vessel.Id)
        {
            State.SubscriberPayShip = null;
            State.SubscriberPayAfter = Day + PayShipDelay;
        }

        if (State.SubscriberHunter == vessel.Id)
        {
            State.SubscriberHunter = null;
            State.SubscriberHuntUntil = 0;
        }
    }

    private void SubscriberShipArrived(Vessel vessel)
    {
        if (State.SubscriberPayShip == vessel.Id)
            Note(LogKind.Name, $"The {vessel.Name} reached {PlaceName(vessel.To)} with the paymaster aboard. Ask for the next sailing.");
        if (State.SubscriberHunter == vessel.Id)
            Note(LogKind.Name, $"The {vessel.Name} put in. Its private commission is over.");
        if (SubscriberShipLost(vessel))
            State.Vessels.Remove(vessel);
    }

    // The charter is external to the ordinary traffic pool and never schedules a replacement.
    private bool SubscriberShipLost(Vessel vessel)
    {
        ReleaseSubscriberShip(vessel);
        if (State.SubscriberCharter != vessel.Id) return false;
        State.SubscriberCharter = null;
        return true;
    }

    private void TendSubscriberShips()
    {
        // After the encounter the charter sails away. Retire it once unseen so that
        // a delayed return cannot hold up a new departure after the wait.
        if (State.SubscriberPayShip is null && Day >= State.SubscriberPayAfter &&
            SubscriberVessel(State.SubscriberCharter) is { Ship: < 0 } charter &&
            (charter.Position - Player.Position).Length > Rules.Data.Traffic.Far)
            Lose(charter);

        if (State.SubscriberHuntUntil > Day && State.SubscriberHunter is null)
            SendAccountHunter();
        else if (State.SubscriberHunter is { } id && Day >= State.SubscriberHuntUntil && SubscriberVessel(id) is { } hunter)
        {
            if (hunter.Ship >= 0 && World.Engagement is { } fight &&
                fight.Opponents.Any(ship => ship.Id == hunter.Ship)) return;
            Note(LogKind.Name, $"The {hunter.Name}'s private commission to find you expired.");
            ReleaseSubscriberShip(hunter);
        }
    }

    private void ValidateSubscriberShips()
    {
        static bool InvalidDate(double day) => !double.IsFinite(day) || day < 0;
        if (InvalidDate(State.SubscriberPayAfter) || InvalidDate(State.SubscriberHuntUntil) ||
            State.SubscriberPayShip is not null && PayShip is not { Nation: Nation.France, Trade: Trade.Warship, Lying: false } ||
            State.SubscriberCharter is not null && SubscriberVessel(State.SubscriberCharter) is not { Nation: Nation.France, Trade: Trade.Warship, Lying: false } ||
            State.SubscriberHunter is not null && (AccountHunter is not { Trade: Trade.Warship, Lying: false } ||
                State.SubscriberHunter == State.SubscriberPayShip || State.SubscriberHunter == State.SubscriberCharter))
            throw new InvalidDataException("The Subscribers' ships have invalid orders.");
    }
}
