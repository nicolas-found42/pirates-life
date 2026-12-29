namespace OnTheAccount.Sim;

public sealed partial class Rival
{
    public double GreatHaul { get; set; }
    public bool SparedPrisoners { get; set; }
    public int EscapedHands { get; set; }
    public string? SuccessorShip { get; set; }
}

public sealed partial class Captain
{
    internal bool RefusesQuarter { get; set; }
}

public sealed partial class Career
{
    private const string RackhamCompany = "rackham-company";

    internal bool RivalRefusesTerms(Rival rival) => rival.Id == "vane";

    internal bool RivalNeverStrikes(Vessel ship) => RivalOf(ship) is { } rival && RivalRefusesTerms(rival);

    /// <summary>Order anchorages by the kind of cruise the captain wants.</summary>
    internal static IEnumerable<string> RivalCruisingGrounds(Rival rival, IEnumerable<string> byDistance) =>
        rival is { Id: "tew", Goal: RivalGoal.Raid } ? byDistance.Reverse().Take(2) : byDistance;

    internal static double RivalDiscipline(Rival rival) => rival.Id switch
    {
        "bonnet" => .83 + Math.Min(8, rival.Trips) * .035,
        "roberts" => 1.18,
        _ => 1,
    };

    internal static double RivalRecruiting(Rival rival) => rival.Id == "bellamy" ? 1.42 : 1;
    internal static double RivalSigningPay(Rival rival) => rival.Id == "bellamy" ? 1.35 : 1;

    /// <summary>Lower scores are better. Every will pass a small prize for a richer hold in reach.</summary>
    internal double RivalPrizePriority(Vessel hunter, Vessel prey)
    {
        var distance = (prey.Position - hunter.Position).Length;
        return RivalOf(hunter) is { Id: "every", GreatHaul: 0 }
            ? distance - Math.Min(220, (prey.Gold + Worth(prey.Cargo) * .35) * .09)
            : distance;
    }

    /// <summary>Kidd honors his papers. Blackbeard leaves merchants under terms alone for the rest of their voyage.</summary>
    internal bool RivalWarrantAllows(Rival rival, Vessel prey) => rival switch
    {
        { Id: "kidd", Patron: Nation.England } => AtWar(Nation.England, RivalOf(prey)?.Patron ?? prey.Nation),
        { Id: "teach" } => prey is not { Trade: Trade.Merchant, Spared: true },
        _ => true,
    };

    /// <summary>A merchant may give up the strongroom to Blackbeard and carry on with her crew and cargo.</summary>
    internal bool TryRivalIntimidation(Vessel hunter, Vessel prey, double advantage)
    {
        if (RivalOf(hunter) is not { Id: "teach", Prizes: >= 1 } blackbeard || prey is not { Trade: Trade.Merchant, Ship: < 0, Spared: false }
            || prey.Dispatch?.Purpose == Consignment.Payroll || prey.Gold <= 0 || advantage < .67)
            return false;
        // Word of earlier prizes makes the next crew more inclined to take terms.
        var chance = Math.Min(.9, .12 + (advantage - .67) * 1.65 + blackbeard.Prizes * .038);
        if (RivalRoll() >= chance) return false;

        var gold = Math.Floor(prey.Gold);
        (hunter.Gold, prey.Gold, prey.Spared) = (hunter.Gold + gold, prey.Gold - gold, true);
        blackbeard.Prizes++;
        blackbeard.RaidsSincePort++;
        ReportRival(blackbeard, $"The {prey.Name} paid Blackbeard {gold:0} pesos and sailed on with her people.");
        return true;
    }

    internal void RivalWonHabit(Rival winner, Vessel vessel, Vessel prize)
    {
        if (winner.Id == "england" && prize.Crew > 0)
        {
            // The ordinary capture puts the prize's surviving hands ashore.
            winner.SparedPrisoners = true;
            ReportRival(winner, $"England gave the people of the {prize.Name} water for the shore.");
        }
        else if (winner is { Id: "every", GreatHaul: 0 } && prize.Gold >= Profile(winner).RetirementFortune * .5)
        {
            winner.GreatHaul = prize.Gold;
            winner.Goal = RivalGoal.Hide;
            winner.Other = null;
            winner.ReviewOn = Day + RivalRules.Month;
            if (vessel.Ship < 0 && !vessel.Lying)
            {
                var haven = RivalShelter(winner, vessel.Position);
                vessel.To = haven;
                (vessel.Way, vessel.Along, winner.Port) = (Rules.Chart.RouteFrom(vessel.Position, haven), 0, haven);
            }
            ReportRival(winner, $"Every made for shelter after taking {prize.Gold:0} pesos from the {prize.Name}.");
        }
    }

    internal void RivalPortHabit(Rival captain, Vessel vessel)
    {
        var port = vessel.To;
        if (captain is { Id: "england", SparedPrisoners: true })
        {
            captain.SparedPrisoners = false;
            var men = Math.Min(Math.Max(0, (int)vessel.Crew - Rules.Ships[vessel.Kind].MinCrew), (int)Math.Floor(vessel.Crew * .18));
            if (men > 0)
            {
                vessel.Crew -= men;
                State.Ports[port].Men += men;
                ReportRival(captain, $"{men} hands quit England's ship at {PlaceName(port)} after he spared the last prize.");
            }
        }
        else if (captain is { Id: "every", GreatHaul: > 0 } && captain.Fortune >= Profile(captain).RetirementFortune * .65)
        {
            EndRival(captain, RivalStatus.Retired);
        }
        else if (captain.Id == "kidd")
        {
            var wartime = Crowns.Any(other => AtWar(Nation.England, other));
            if (captain.Patron == Nation.England && (!wartime || captain.Fortune < 160))
            {
                captain.Patron = null;
                ReportRival(captain, $"Kidd put his English commission away at {PlaceName(port)} and sailed on his own account.");
            }
            else if (captain.Patron is null && wartime && captain.Fortune >= 400 &&
                     State.Ports.Keys.Any(office => RulerOf(office) == Nation.England &&
                         (Rules.Chart.Aim(port) - Rules.Chart.Aim(office)).Length < 3200))
            {
                const int brokerFee = 100;
                captain.Fortune -= brokerFee;
                State.Ports[port].Purse += brokerFee;
                captain.Patron = Nation.England;
                ReportRival(captain, $"Kidd paid {brokerFee} pesos for English papers through a broker at {PlaceName(port)}.");
            }
        }
    }

    internal void RememberRivalCrew(Rival previous, RivalStatus outcome)
    {
        if (previous.Id != "rackham" || outcome is not (RivalStatus.Captured or RivalStatus.Lost) ||
            RivalShip(previous) is not { } vessel || Profile(previous).CrewNames.Length < 2)
            return;
        var hull = World.Find(vessel.Ship);
        if (hull?.Fate == Fate.Sunk || (hull?.Crew ?? vessel.Crew) < 8) return;

        var hands = Math.Min(6, (int)(hull?.Crew ?? vessel.Crew) / 4);
        previous.EscapedHands = hands;
        vessel.Crew = Math.Max(0, vessel.Crew - hands);
        if (hull is not null) hull.Fit(crew: hull.Crew - hands);
        ReportRival(previous, "Anne Bonny and Mary Read got away in a boat with a few hands.");
    }

    internal bool TryRivalSuccessor(Vessel ship)
    {
        if (ship is not { Trade: Trade.Pirate, Lying: true, Ship: < 0 } || RivalOf(ship) is not null ||
            !IsPort(ship.From) || !Town(ship.From).Haven || State.Rivals.Any(r => r.Id == RackhamCompany)
            || State.Rivals.Find(r => r.Id == "rackham" && r.EscapedHands > 0) is not { } old)
            return false;
        var profile = Profile(old);
        if (profile.CrewNames.Length < 2) return false;
        var successor = new Rival
        {
            Id = RackhamCompany,
            ProfileKey = old.Id,
            Alias = profile.CrewNames[0],
            Home = ship.From,
            Port = ship.From,
            Vessel = ship.Id,
            Goal = RivalGoal.Raid,
            Started = Day,
            ReviewOn = Day + 12,
            Fortune = 0,
            SuccessorShip = ship.Name,
        };
        var type = Rules.Ships[ship.Kind];
        ship.Crew = Math.Min(type.Crew, ship.Crew + old.EscapedHands);
        ship.Temper = profile.FaceOffTemperament;
        old.EscapedHands = 0;
        State.Rivals.Add(successor);
        ReportRival(old, $"Bonny took command of the {ship.Name} at {PlaceName(ship.From)}, with Read aboard.");
        ReportRival(successor, $"{successor.Alias} and Mary Read sailed again aboard the {ship.Name}.");
        return true;
    }

    private RivalProfile? RivalSuccessorProfile(Rival rival, RivalProfile original) => rival.Id == RackhamCompany && original.CrewNames.Length >= 2
        ? original with
        {
            Name = rival.Alias ?? original.CrewNames[0],
            Ship = RivalShip(rival)?.Name ?? rival.SuccessorShip ?? original.Ship,
            Home = rival.Home,
            Description = "Bonny kept the company together when Rackham fell. Read knows which hands stayed and which asked for the boat.",
            CrewNames = [original.CrewNames[1]],
        }
        : null;
}
