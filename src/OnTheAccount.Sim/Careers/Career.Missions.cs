namespace OnTheAccount.Sim;

/// <summary>Work that governors, merchants and people in taverns have for you.</summary>
public sealed partial class Career
{
    private MissionTuning Work => Rules.Data.Missions;

    /// <summary>What is being offered in this port, and what you have taken on.</summary>
    public IEnumerable<Mission> Offers => State.InPort is { } here ? State.Missions.Where(m => m.State == Progress.Offered && m.From == here && StillOffered(m)) : [];
    public IEnumerable<Mission> Orders => State.Missions.Where(m => m.State is Progress.Taken or Progress.Done);

    private bool StillOffered(Mission mission) =>
        (mission.Giver != Giver.Officer || State.Officers.Any(o => o.Id == mission.Sponsor && IsAboard(o))) &&
        (mission.Giver != Giver.Governor || !IsCrown(RulerOf(mission.From)) || mission.For == RulerOf(mission.From)) &&
        mission.Kind switch
    {
        Errand.Intercept => ShipOf(mission) is { Lying: false } ship && ship.To == mission.To,
        Errand.Rescue => Day < Deadline(mission) && Ashore(mission) is not null,
        _ => true,
    };

    /// <summary>The boat must reach the beach before the survivors are gone. Once aboard, the original return date applies.</summary>
    public double Deadline(Mission mission)
    {
        var due = mission.State == Progress.Offered ? Day + mission.Days : mission.Until;
        return mission is { Kind: Errand.Rescue, Along: 0 } ? Math.Min(due, mission.SpotDay + Work.CastawayDays) : due;
    }

    public Vessel? ShipOf(Mission mission) => mission.Vessel is { } id ? State.Vessels.Find(v => v.Id == id) : null;

    /// <summary>What you have promised to do about this ship.</summary>
    public Mission? Concerning(Vessel vessel)
    {
        foreach (var mission in State.Missions)
            if (mission.Vessel == vessel.Id && mission.State == Progress.Taken) return mission;
        return null;
    }

    /// <summary>The mission that makes this ship fair game.</summary>
    private bool Wanted(Vessel vessel) => IsFugitiveShip(vessel) || IsMendozaShip(vessel) || vessel.Prey is { } prey && State.Missions.Any(m => m.State == Progress.Taken && m.Vessel == prey)
        || Concerning(vessel) is { Kind: Errand.Hunt or Errand.Intercept } mission && IsCrown(mission.For);

    /// <summary>True while a commission or a pardon holds you to leave a nation alone, so nobody asks you to hurt it.</summary>
    private bool Bound(Nation nation) => RankOf(nation) is not null || HasPardon(nation);

    private bool Promised(Vessel vessel) => IsSilverConvoyShip(vessel) || IsSubscriberShip(vessel) || IsFugitiveShip(vessel) || IsMendozaShip(vessel) ||
        vessel.Prey is not null || State.Missions.Any(m => m.Vessel == vessel.Id && m.State is Progress.Offered or Progress.Taken);

    // Offers

    /// <summary>Draws up what there is to do, from how things stand on the day you call.</summary>
    private void FindWork(string port)
    {
        State.Missions.RemoveAll(m => m.State == Progress.Offered || m.State == Progress.Failed);
        State.Castaways.RemoveAll(c => Day >= c.Day + Work.CastawayDays);
        FindShoreWork(port);
        if (State.Officers.FirstOrDefault(IsAboard) is not { } sponsor) return;

        // A shipmate may have another lead, but never sell the same cargo or promise the same vessel twice.
        var nation = Town(port).Nation;
        List<Func<Mission?>> ideas = [() => Shortage(port, Giver.Officer), () => FreightFor(port)];
        if (IsCrown(nation) || nation == Nation.Pirates)
        {
            ideas.Add(() => Rescue(port, nation));
            ideas.Add(() => HuntFor(port, nation, pirates: true));
            if (IsCrown(nation)) ideas.Add(() => Convoy(port, Giver.Officer));
        }
        Propose(Giver.Officer, ideas, sponsor);
    }

    private void FindShoreWork(string port)
    {
        var town = Town(port);
        if (town.Haven)
        {
            Propose(Giver.Tavern, [() => Interception(port, Nation.Pirates), () => HuntFor(port, Nation.Pirates), () => Rescue(port, Nation.Pirates), () => Shortage(port, Giver.Tavern)]);
            Propose(Giver.Merchant, [() => FreightFor(port), () => Shortage(port, Giver.Merchant)]);
            return;
        }

        if (!IsCrown(town.Nation))
        {
            Propose(Giver.Merchant, [() => Shortage(port, Giver.Merchant), () => FreightFor(port)]);
            return;
        }

        var (nation, rank) = (town.Nation, With(town.Nation).Rank);
        var trusted = State.Standing[nation] >= 0;
        List<Func<Mission?>> governor = [() => HuntFor(port, nation), () => Shortage(port, Giver.Governor), () => Rescue(port, nation)];
        if (trusted) governor.AddRange([() => Interception(port, nation), () => Convoy(port, Giver.Governor), () => CourierFor(port, nation)]);
        if (rank >= 1) governor.Add(() => EnvoyFor(port, nation));
        if (rank >= 2) governor.Add(() => BlockadeFor(port, nation));
        Propose(Giver.Governor, governor);
        Propose(Giver.Merchant, [() => FreightFor(port), () => Convoy(port, Giver.Merchant), () => Shortage(port, Giver.Merchant)]);
        Propose(Giver.Tavern, [() => Rescue(port, nation), () => HuntFor(port, nation, pirates: true)]);
    }

    /// <summary>Tries the ideas in a random order until enough of them come to something.</summary>
    private void Propose(Giver giver, List<Func<Mission?>> ideas, Officer? sponsor = null)
    {
        var found = 0;
        while (ideas.Count > 0 && found < (giver == Giver.Governor ? Work.Offers : 1))
        {
            var idea = Pick(ideas);
            ideas.Remove(idea);
            if (idea() is not { } mission || State.Missions.Any(m => m.Kind == mission.Kind && m.To == mission.To && m.Vessel == mission.Vessel)) continue;
            if (sponsor is not null)
            {
                mission.Giver = giver;
                mission.Sponsor = sponsor.Id;
            }
            State.Missions.Add(mission);
            found++;
        }
    }

    private double Metres(string from, string to) => (Rules.Chart.Aim(from) - Rules.Chart.Aim(to)).Length;

    /// <summary>How far it is by water, which can be three times as far as it looks.</summary>
    private double Sailing(Vec2 from, string to) => Math.Max((Rules.Chart.Aim(to) - from).Length, Rules.Chart.StillToSail(to, from));
    private double Sailing(string from, string to) => Sailing(Rules.Chart.Aim(from), to);
    private double DaysFor(double metres) => Math.Round(metres / Work.MetresPerDay + Work.SpareDays);

    private double PayFor(Errand kind, Nation nation, double metres, double extra = 0)
    {
        var pay = (Work.Errands[kind].Pay + metres * Work.PayPerMetre) * luck.Range(0.9, 1.15) * (IsCrown(nation) ? RankOf(nation)?.Pay ?? 1 : 1) + extra;
        if (State.InPort is { } here && State.Ports[here].Leaning == Leaning.Friend) pay *= 1.25;
        return Math.Round(pay / 10) * 10;
    }

    private Mission? Convoy(string port, Giver giver)
    {
        var nation = Town(port).Nation;
        var ship = State.Vessels.Where(v => v.Trade == Trade.Merchant && v.Nation == nation && v.From == port && Idle(v)).MaxBy(v => v.Gold);
        if (ship is null) return null;

        // Somewhere of her own that is short of something, or the way home with the money.
        var to = Homes(nation).Where(h => h != port && Metres(port, h) is > 500 and < 4200)
            .MinBy(h => State.Ports[h].Stores[Good.Provisions] / Town(h).Stores[Good.Provisions].Usual + Metres(port, h) / 6000);
        if (to is null) return null;
        var metres = Sailing(port, to);
        var rich = ship.Gold > 1500;
        return new Mission
        {
            Id = State.NextMission++, Kind = Errand.Escort, Giver = giver, For = nation, From = port, To = to, Vessel = ship.Id, Ship = ship.Name,
            Title = $"See the {ship.Name} to {PlaceName(to)}",
            Story = $"The {ship.Name}, {Sort(ship)}, sails for {PlaceName(to)} when you do{(rich ? $", with {ship.Gold:0} pesos in her strongroom" : "")}. Raiders wait for ships like her outside the port they are bound for.",
            Pay = PayFor(Errand.Escort, nation, metres, ship.Gold * 0.08), Standing = Work.Errands[Errand.Escort].Standing, Days = DaysFor(metres),
        };
    }

    private Mission? CourierFor(string port, Nation nation)
    {
        var rank = With(nation).Rank;
        var ship = State.Vessels.FirstOrDefault(v => v.Trade == Trade.Warship && v.Nation == nation && v.From == port && Idle(v));
        if (ship is null) return null;
        var others = Crowns.Where(c => c != nation && PactOf(c, nation)!.Local is null && (AtWar(c, nation) || rank >= 2)
            && !State.Decrees.Any(d => PactOf(c, nation)!.Between(d.Decree.By, d.Decree.With))).ToArray();
        if (others.Length == 0) return null;
        var with = Pick(others);
        var war = !AtWar(nation, with);
        var to = Capital(with);
        var metres = Sailing(port, to);
        return new Mission
        {
            Id = State.NextMission++, Kind = Errand.Escort, Giver = Giver.Governor, For = nation, From = port, To = to, Vessel = ship.Id, Ship = ship.Name, Against = war ? with : null,
            Decree = new Decree(nation, with, war, Math.Round(luck.Range(Rules.Data.Diplomacy.LeastDays, Rules.Data.Diplomacy.MostDays))),
            Title = $"See the {(war ? "ultimatum" : "peace offer")} to {PlaceName(to)}",
            Story = war ? $"The {ship.Name} carries an ultimatum to {PlaceName(to)}. If she gets there, {The(nation)} and {The(with)} are at war in these waters."
                : $"The {ship.Name} carries an offer of peace to {PlaceName(to)}. If she gets there, {The(nation)} and {The(with)} will stop fighting in these waters for a while.",
            Pay = PayFor(Errand.Escort, nation, metres), Standing = Work.Errands[Errand.Escort].Standing + 1, Days = DaysFor(metres),
        };
    }

    private Mission? EnvoyFor(string port, Nation nation)
    {
        var others = Crowns.Where(c => c != nation && !Hostile(c) && (AtWar(c, nation) ? PactOf(c, nation)!.Local is null : State.Ports[Capital(c)].TreatyUntil < Day)
            && !State.Decrees.Any(d => PactOf(c, nation)!.Between(d.Decree.By, d.Decree.With))).ToArray();
        if (others.Length == 0) return null;
        var with = Pick(others);
        var war = AtWar(nation, with);
        var to = Capital(with);
        var metres = Sailing(port, to);
        return new Mission
        {
            Id = State.NextMission++, Kind = Errand.Envoy, Giver = Giver.Governor, For = nation, From = port, To = to,
            Decree = war ? new Decree(nation, with, false, Math.Round(luck.Range(Rules.Data.Diplomacy.LeastDays, Rules.Data.Diplomacy.MostDays))) : null,
            Title = war ? $"Carry a peace offer to {PlaceName(to)}" : $"Carry a trade treaty to {PlaceName(to)}",
            Story = war ? $"You would put the governor's terms into the hands of {LowerThe(State.Ports[to].Governor)} yourself. {PlaceName(to)} will respect the white flag."
                : $"Lower duties at both ends for half a year, if {LowerThe(State.Ports[to].Governor)} signs.",
            Pay = PayFor(Errand.Envoy, nation, metres), Standing = Work.Errands[Errand.Envoy].Standing, Days = DaysFor(metres),
        };
    }

    private Mission? HuntFor(string port, Nation nation, bool pirates = false)
    {
        var here = Rules.Chart.Places[port];
        bool Prey(Vessel v) => v.Trade != Trade.Merchant && v is { Lying: false, Hunting: false } && v.Id != State.Consort?.Vessel && !Promised(v) && v.Nation != nation
            && (nation == Nation.Pirates ? v.Trade == Trade.Warship : pirates || State.Standing[nation] < 0 ? v.Nation == Nation.Pirates : AtWar(v.Nation, nation))
            && (v.Position - here).Length < Work.Reach && !Bound(v.Nation);
        // One you could hope to beat, or nobody would ask.
        var mine = Player.Class.Guns * 3 + Player.Class.Crew * 0.5;
        var target = State.Vessels.Where(Prey).MinBy(v => Math.Abs(Math.Log((v.Guns * 3 + v.Crew * 0.5) / mine)) * 2500 + (v.Position - here).Length);
        if (target is null) return null;
        var metres = Sailing(target.Position, port);
        return new Mission
        {
            Id = State.NextMission++, Kind = Errand.Hunt, Giver = pirates || nation == Nation.Pirates ? Giver.Tavern : Giver.Governor, For = nation, From = port, To = target.To, Vessel = target.Id, Ship = target.Name,
            Against = target.Nation, Spot = target.Position, SpotDay = Day,
            Title = $"Hunt down the {target.Name}",
            Story = $"The {target.Name}, {Sort(target)}, was seen off {Nearest(target.Position)}, standing for {PlaceName(target.To)}. Take her or sink her."
                + (nation == Nation.Pirates ? " She has hanged too many of us." : ""),
            Pay = PayFor(Errand.Hunt, nation, metres, Rules.Ships[target.Kind].Price * 0.2), Standing = Work.Errands[Errand.Hunt].Standing + (IsCrown(target.Nation) ? 2 : 0), Days = DaysFor(metres) + 60,
        };
    }

    private Mission? Interception(string port, Nation nation)
    {
        var here = Rules.Chart.Places[port];
        var targets = State.Vessels.Where(v => v is { Lying: false, Hunting: false } && v.Nation != nation && IsCrown(v.Nation) && IsPort(v.To) && Town(v.To).Nation != nation && !Promised(v)
            && AtWar(v.Nation, nation) && (v.Trade == Trade.Merchant || v.Dispatch is { Purpose: not Consignment.None })
            && (v.Position - here).Length < Work.Reach && !Bound(v.Nation)
            // There has to be time to get there first.
            && Sailing(v.Position, v.To) > Sailing(here, v.To) * 0.8 + 300).ToArray();
        var target = targets.MaxBy(v => v.Gold + Worth(v.Cargo) * 0.3 + (v.Dispatch is { Purpose: not (Consignment.None or Consignment.Supplies) } ? 800 : 0));
        if (target is null) return null;
        var metres = Sailing(here, target.To);
        var errand = target.Dispatch is { Purpose: not Consignment.None };
        return new Mission
        {
            Id = State.NextMission++, Kind = Errand.Intercept, Giver = nation == Nation.Pirates ? Giver.Tavern : Giver.Governor, For = nation, From = port, To = target.To, Vessel = target.Id, Ship = target.Name,
            Against = target.Nation, Spot = target.Position, SpotDay = Day,
            Title = $"Stop the {target.Name} before {PlaceName(target.To)}",
            Story = $"The {target.Name}, {Sort(target)}, is making for {PlaceName(target.To)} with {(errand ? Purpose(target) : target.Gold > 1200 ? "a full strongroom" : "a good cargo")}. "
                + (nation == Nation.Pirates ? "Whatever you find aboard is yours." : $"She must not get in. What you find aboard is yours, and {The(nation)} will stand by you for it."),
            Pay = PayFor(Errand.Intercept, nation, metres), Standing = Work.Errands[Errand.Intercept].Standing, Days = DaysFor(metres) + 30,
        };
    }

    private Mission? BlockadeFor(string port, Nation nation)
    {
        var to = ActivePorts.Where(k => IsCrown(RulerOf(k)) && AtWar(RulerOf(k), nation) && !Bound(RulerOf(k)) && Metres(port, k) < Work.Reach)
            .MinBy(k => Metres(port, k) - Town(k).Purse * 0.2);
        if (to is null) return null;
        var metres = Sailing(port, to);
        return new Mission
        {
            Id = State.NextMission++, Kind = Errand.Blockade, Giver = Giver.Governor, For = nation, From = port, To = to, Against = Town(to).Nation,
            Title = $"Blockade {PlaceName(to)}",
            Story = $"Lie off {PlaceName(to)} for {Work.StationDays:0} days, and nothing gets in or out. They will send for help.",
            Pay = PayFor(Errand.Blockade, nation, metres), Standing = Work.Errands[Errand.Blockade].Standing, Days = DaysFor(metres) + Work.StationDays + 40,
        };
    }

    private Mission? Shortage(string port, Giver giver)
    {
        var town = Town(port);
        double Full(string key, Good good) => State.Ports[key].Stores[good] / Town(key).Stores[good].Usual;
        // The town itself, or a sister port the governor answers for.
        var places = giver == Giver.Governor ? Homes(town.Nation).Where(h => h == port || Metres(port, h) < Work.Reach * 0.6) : [port];
        var (to, good, full) = places.SelectMany(p => Goods.Select(g => (p, g, Full(p, g)))).Where(x => Day - State.Ports[x.p].Drawn.GetValueOrDefault(x.g, double.NegativeInfinity) > Work.DrawnDays).Where(x => x.g is Good.Provisions or Good.Munitions or Good.Cloth || giver != Giver.Governor)
            .DefaultIfEmpty((port, Good.Provisions, 1.0)).MinBy(x => x.Item3);
        if (full > 0.55) return null;
        var tons = Math.Clamp(Math.Round(Town(to).Stores[good].Usual * 0.35), 5, Math.Max(5, Math.Floor(Flagship.Hold * 0.6)));
        var name = Rules.Data.Goods[good].Name.ToLowerInvariant();
        var metres = Math.Max(1500, Sailing(port, to));
        return new Mission
        {
            Id = State.NextMission++, Kind = Errand.Supply, Giver = giver, For = town.Nation, From = port, To = to, Cargo = good, Tons = tons,
            Title = $"Bring {tons:0} tons of {name} to {PlaceName(to)}",
            Story = $"{PlaceName(to)} has {State.Ports[to].Stores[good]:0} tons left, and usually keeps {Town(to).Stores[good].Usual:0}. Find {name} anywhere you like. They pay well over the price.",
            Pay = PayFor(Errand.Supply, town.Nation, metres, tons * PriceAt(to, good, State.Ports[to].Stores[good])), Standing = Work.Errands[Errand.Supply].Standing, Days = DaysFor(metres * 2) + 40,
        };
    }

    private Mission? FreightFor(string port)
    {
        var market = State.Ports[port];
        var best = (To: "", Good: Good.Sugar, Gain: 0.0);
        foreach (var to in Rules.Data.Towns.Keys)
        {
            if (to == port || Metres(port, to) > Work.Reach || Refusal(to) is not null || !Welcome(Town(port).Nation, to)) continue;
            foreach (var good in Goods)
            {
                if (market.Stores[good] < Town(port).Stores[good].Usual * 0.6) continue;
                var gain = PriceAt(to, good, State.Ports[to].Stores[good]) - PriceAt(port, good, market.Stores[good]);
                if (gain * luck.Range(0.7, 1.3) > best.Gain) best = (to, good, gain);
            }
        }

        if (best.To == "") return null;
        var tons = Math.Floor(Math.Min(Flagship.Hold * 0.4, market.Stores[best.Good] * 0.3));
        if (tons < 4) return null;
        var (metres, name) = (Sailing(port, best.To), Rules.Data.Goods[best.Good].Name.ToLowerInvariant());
        return new Mission
        {
            Id = State.NextMission++, Kind = Errand.Freight, Giver = Giver.Merchant, For = Town(port).Nation, From = port, To = best.To, Cargo = best.Good, Tons = tons,
            Title = $"Carry {tons:0} tons of {name} to {PlaceName(best.To)}",
            Story = $"A cargo of {name} for a partner in {PlaceName(best.To)}. It takes up room in your hold, and it isn't yours to sell.",
            Pay = PayFor(Errand.Freight, Town(port).Nation, metres, tons * best.Gain * 0.5), Standing = Work.Errands[Errand.Freight].Standing, Days = DaysFor(metres) + 20,
        };
    }

    private static bool SameWreck(Mission mission, Castaways group) => mission.Ship == group.Ship && mission.For == group.Nation
        && mission.To == group.Place && mission.SpotDay == group.Day && mission.Tons == group.People;

    private Castaways? Ashore(Mission mission) => State.Castaways.Find(c => SameWreck(mission, c));

    private Mission? Rescue(string port, Nation nation)
    {
        var here = Rules.Chart.Places[port];
        var lost = State.Castaways.Where(c => c.Nation == nation && (Rules.Chart.Aim(c.Place) - here).Length < Work.Reach
            && !State.Missions.Any(m => m.Kind == Errand.Rescue && SameWreck(m, c))).MinBy(c => (Rules.Chart.Aim(c.Place) - here).Length);
        if (lost is null) return null;
        var metres = Math.Max((Rules.Chart.Aim(lost.Place) - here).Length, Rules.Chart.StillFromPort(port, lost.Place)) * 2;
        return new Mission
        {
            Id = State.NextMission++, Kind = Errand.Rescue, Giver = nation == Nation.Pirates ? Giver.Tavern : Giver.Governor, For = nation, From = port, To = lost.Place, Ship = lost.Ship, Spot = Rules.Chart.Aim(lost.Place), SpotDay = lost.Day,
            Title = $"Find the people of the {lost.Ship}",
            Story = $"The {lost.Ship} was lost on {ReportDay(lost.Day):d MMMM yyyy}. {lost.People} got ashore at {PlaceName(lost.Place)}, near {Nearest(Rules.Chart.Aim(lost.Place))}. Take them off and bring them to any {(nation == Nation.Pirates ? "haven" : $"{Adjective(nation)} port")}.",
            Tons = lost.People, Pay = PayFor(Errand.Rescue, nation, metres), Standing = Work.Errands[Errand.Rescue].Standing, Days = Math.Max(20, Math.Min(DaysFor(metres), lost.Day + Work.CastawayDays - Day)),
        };
    }

    // Taking them on

    /// <summary>Why you can't take a mission on. Null when you can.</summary>
    public string? CannotTake(Mission mission) => !Offers.Contains(mission) ? "It is no longer on offer."
        : State.Missions.Count(m => m.State == Progress.Taken) >= Work.Most ? $"You have {Work.Most} promises to keep already."
        : mission.Kind == Errand.Freight && Room < mission.Tons ? $"You need room for {mission.Tons:0} tons, and have {Room:0}."
        : mission is { Kind: Errand.Freight, Cargo: { } good } && HerePort.Stores[good] < mission.Tons ? "The merchant hasn't that much left to send."
        : mission.Vessel is not null && (ShipOf(mission) is not { } ship || mission.Kind == Errand.Escort && !ship.Lying) ? "She is gone." : null;

    public Reply Accept(Mission mission)
    {
        if (CannotTake(mission) is { } why) return Reply.No(why);
        mission.State = Progress.Taken;
        mission.Until = Day + mission.Days;
        if (mission is { Kind: Errand.Freight, Cargo: { } good })
        {
            HerePort.Stores[good] -= mission.Tons;
            Company.Cargo[good] += mission.Tons;
        }

        if (mission.Against is not null) mission.Spot ??= Rules.Chart.Aim(mission.To);
        var whom = mission.Giver switch
        {
            Giver.Governor => LowerThe(HerePort.Governor),
            Giver.Merchant => $"the merchant of {PlaceName(mission.From)}",
            Giver.Officer => Rules.Data.Officers.Roster[mission.Sponsor!].Name,
            _ => $"a contact in {PlaceName(mission.From)}",
        };
        var by = ReportDay(Deadline(mission));
        Note(LogKind.Nation, $"You promise {whom} to {LowerFirst(mission.Title)} by {by:d MMMM yyyy}.");
        return Reply.Yes($"{mission.Title}, by {by:d MMMM yyyy}.");
    }

    private static string LowerFirst(string text) => char.ToLowerInvariant(text[0]) + text[1..];

    /// <summary>A governor's name in the middle of a sentence. Some are only known by their office.</summary>
    private static string LowerThe(string name) => name.StartsWith("The ") ? LowerFirst(name) : name;

    /// <summary>Goes back on a promise.</summary>
    public Reply Abandon(Mission mission)
    {
        if (mission.State != Progress.Taken) return Reply.No("That is settled already.");
        if (mission is { Kind: Errand.Freight, Cargo: { } good }) Company.Cargo[good] = Math.Max(0, Company.Cargo[good] - mission.Tons);
        Fail(mission, "You gave it up");
        return Reply.Yes("You put it out of your mind. They won't.");
    }

    /// <summary>A convoy waits for you while you are in port with her.</summary>
    private bool Waiting(Vessel vessel)
    {
        if (State.InPort != vessel.From) return false;
        foreach (var mission in State.Missions)
            if (mission.Vessel == vessel.Id && mission.Kind == Errand.Escort && mission.State is Progress.Offered or Progress.Taken) return true;
        return false;
    }

    /// <summary>Convoys sail when you do.</summary>
    private void SailInCompany(string port)
    {
        var ahead = 0;
        foreach (var mission in State.Missions.Where(m => m is { State: Progress.Taken, Kind: Errand.Escort } && m.From == port))
            if (ShipOf(mission) is { Lying: true } ship && ship.From == port)
            {
                SetOut(ship, mission.To, mission.Decree is { } decree ? new Dispatch(mission.To, decree.War ? Consignment.War : Consignment.Peace, WriteReport(port, ship.Name), decree, Recipient: RulerOf(mission.To)) : null);
                // She goes out first, so the two hulls don't start on top of each other.
                ship.Along = 80 * ++ahead;
                ship.Position = Reached(ship, out _);
                if (mission.Decree is { } orders)
                    Note(LogKind.Nation, $"{mission.Ship} sailed with your accepted escort. {DecreeTerms(orders)}, to be read at {PlaceName(mission.To)}.");
                SendRaiders(ship, mission);
            }
    }

    /// <summary>Real enemies who are near enough make for the port she is bound for, and wait outside it.</summary>
    private void SendRaiders(Vessel ship, Mission mission)
    {
        var goal = Rules.Chart.Places[mission.To];
        var length = (goal - ship.Position).Length;
        var wanted = ship.Gold > 2000 || mission.Decree is not null ? 2 : 1;
        foreach (var raider in State.Vessels.Where(v => v.Trade != Trade.Merchant && AtWar(v.Nation, ship.Nation) && !v.Hunting && v.Prey is null && v.Id != State.Consort?.Vessel && v.Dispatch is null or { Purpose: Consignment.None } && v.Ship < 0 && Concerning(v) is null && !(v.Lying && v.From == mission.To) && (v.Position - goal).Length < length + 600)
                     .OrderBy(v => (v.Position - goal).Length).Take(wanted).ToArray())
        {
            raider.Prey = ship.Id;
            raider.Dispatch = null;
            if (raider.Lying) SetOut(raider, mission.To);
            else
            {
                raider.To = mission.To;
                raider.Way = Rules.Chart.RouteFrom(raider.Position, raider.To);
                raider.Along = 0;
            }
        }
    }

    /// <summary>Nothing left to wait for, so they go home.</summary>
    private void CallOffRaiders(int prey)
    {
        foreach (var raider in State.Vessels.Where(v => v.Prey == prey))
        {
            raider.Prey = null;
            if (raider.Lying) continue;
            raider.To = Homes(raider.Nation).MinBy(h => (Rules.Chart.Places[h] - raider.Position).Length)!;
            raider.Way = Rules.Chart.RouteFrom(raider.Position, raider.To);
            raider.Along = 0;
            if (World.Captains.FirstOrDefault(c => c.Ship.Id == raider.Ship) is { } captain)
            {
                captain.Bound = raider.To;
                captain.Quarry = null;
                captain.Behaviour = Behaviour.Trader;
            }
        }
    }

    // How they end

    private void Finish(Mission mission, string how)
    {
        mission.State = Progress.Done;
        Note(LogKind.Nation, $"{how}. {(mission.For == Nation.Pirates ? "Any haven" : $"Any {Adjective(mission.For)} port")} will pay you {mission.Pay:0} pesos.");
    }

    private void Fail(Mission mission, string how, double blame = 1)
    {
        mission.State = Progress.Failed;
        Note(LogKind.Nation, $"{mission.Title}: {(blame > 0 ? "failed" : "no longer needed")}. {how}.");
        if (mission.Vessel is { } id) CallOffRaiders(id);
        if (blame <= 0) return;
        OfficerPromised(kept: false);
        GiveWord(-Rules.Data.Renown.MissionBroken * blame, $"You promised to {LowerFirst(mission.Title)}");
        if (IsCrown(mission.For)) Lower(mission.For, Work.Dropped * blame, how);
    }

    private void Reward(Mission mission, string how)
    {
        State.Missions.Remove(mission);
        State.Deeds.Missions++;
        Company.Chest += mission.Pay;
        State.Deeds.Plunder += mission.Pay;
        Note(LogKind.Nation, $"{how}. {mission.Pay:0} pesos go into the chest.");
        OfficerPromised(kept: true);
        GiveWord(Rules.Data.Renown.MissionKept, $"You promised to {LowerFirst(mission.Title)}, and did");
        if (IsCrown(mission.For)) Please(mission.For, mission.Standing, how);
        else if (mission.For == Nation.Pirates) SpreadFear(2, "The brethren drink to you");
    }

    /// <summary>Hands over what you brought, and collects what you are owed.</summary>
    private void SettleAccounts(string port)
    {
        var town = Town(port);
        foreach (var mission in State.Missions.ToArray())
        {
            if (mission.State == Progress.Done && (mission.For == town.Nation || mission.For == Nation.Pirates && town.Haven))
            {
                Reward(mission, $"{mission.Title}: done");
                continue;
            }

            if (mission.State != Progress.Taken) continue;
            var home = mission.For == town.Nation || mission.For == Nation.Pirates && town.Haven;
            if (mission is { Kind: Errand.Rescue, Along: >= 1 } && home) Reward(mission, $"You brought home {mission.Tons:0} people of the {mission.Ship}");
            else if (mission.To != port) continue;
            else if (mission is { Kind: Errand.Freight, Cargo: { } good })
            {
                var brought = Math.Min(mission.Tons, Company.Cargo[good]);
                Company.Cargo[good] -= brought;
                HerePort.Stores[good] += brought;
                if (brought > mission.Tons - 0.5) Reward(mission, $"You landed the {Rules.Data.Goods[good].Name.ToLowerInvariant()} at {PlaceName(port)}");
                else Fail(mission, $"Only {brought:0} of {mission.Tons:0} tons arrived", 2);
            }
            else if (mission.Kind == Errand.Envoy) Present(mission, port);
        }
    }

    /// <summary>Why a promised cargo can't be landed yet. Null when it can.</summary>
    public string? CannotLand(Mission mission) => mission is not { Kind: Errand.Supply, State: Progress.Taken, Cargo: { } good } || mission.To != State.InPort ? "That belongs somewhere else."
        : Company.Cargo[good] < mission.Tons ? $"You have {Company.Cargo[good]:0} of the {mission.Tons:0} tons."
        : Company.Cargo[good] - mission.Drawn < mission.Tons - 0.01 ? $"{Math.Min(mission.Drawn, Company.Cargo[good]):0} tons of what you have came out of this town's own store. It has to come from somewhere else." : null;

    public Reply Land(Mission mission)
    {
        if (CannotLand(mission) is { } why) return Reply.No(why);
        var good = mission.Cargo!.Value;
        Company.Cargo[good] -= mission.Tons;
        HerePort.Stores[good] += mission.Tons;
        HerePort.Landings[good] = new Landing(Day, State.Flagship, mission.Tons);
        Reward(mission, $"You brought {PlaceName(mission.To)} the {Rules.Data.Goods[good].Name.ToLowerInvariant()} it needed");
        return Reply.Yes($"{mission.Tons:0} tons landed, and {mission.Pay:0} pesos in the chest.");
    }

    private void Present(Mission mission, string port)
    {
        var with = Town(port).Nation;
        if (mission.Decree is { } decree)
        {
            if (AtWar(decree.By, decree.With)) Proclaim(decree);
            Reward(mission, $"{State.Ports[port].Governor} has signed the truce with {The(mission.For)}");
        }
        else
        {
            foreach (var place in new[] { port, mission.From }) State.Ports[place].TreatyUntil = Day + 180;
            Reward(mission, $"{State.Ports[port].Governor} has signed the treaty with {The(mission.For)}");
        }

        Please(with, mission.Standing * 0.7, "You brought good terms");
    }

    /// <summary>A white flag opens the port an envoy is sent to.</summary>
    private bool UnderTruce(string port)
    {
        foreach (var mission in State.Missions)
            if (mission is { Kind: Errand.Envoy, State: Progress.Taken } && mission.To == port) return true;
        return false;
    }

    /// <summary>The offer was for this voyage. The same ship may sail again.</summary>
    private void ExpireInterceptionOffer(Vessel vessel) =>
        State.Missions.RemoveAll(m => m is { Kind: Errand.Intercept, State: Progress.Offered } && m.Vessel == vessel.Id);

    // Keep her in sight, and don't let the destination cover most of a short run.
    private double EscortRange(Mission mission) =>
        Math.Floor(Math.Min(Math.Min(Work.Company, Rules.Data.Traffic.Near), Metres(mission.From, mission.To) / 3));

    public string MissionBrief(Mission mission)
    {
        var lead = mission.Sponsor is { } id ? $"{Rules.Data.Officers.Roster[id].Name} brings word. " : "";
        var escort = mission.Kind != Errand.Escort ? "" :
            $" She sails her own course from {PlaceName(mission.From)} to {PlaceName(mission.To)}. Stay within {EscortRange(mission):0} m for more than half her sailing distance and be within that range at arrival. " +
            $"An arrival without those conditions earns {Work.WithoutYou:P0} of cash and standing. Losing her nearby counts more heavily than a loss out of sight. Taking her yourself counts as breaking the promise.";
        var blockade = mission.Kind != Errand.Blockade ? "" :
            $" You hold station yourself within {Work.Station:0} m of {PlaceName(mission.To)} for {Work.StationDays:0} days. Leaving the zone pauses progress, and completion costs {The(mission.Against!.Value)} {Work.Errands[Errand.Blockade].Standing:0} standing.";
        var terms = mission.Decree is { } decree
            ? $" {mission.Ship} carries these terms only if you take this order and sail. {DecreeTerms(decree)}. Delivery changes the crowns' relations. A lost dispatch may be reissued."
            : "";
        return lead + mission.Story + escort + blockade + terms;
    }

    /// <summary>Both chart and nearby ships cover ground. Time spent waiting doesn't count.</summary>
    private void MoveVessel(Vessel vessel, Vec2 position)
    {
        var previous = vessel.Position;
        vessel.Position = position;
        foreach (var mission in State.Missions)
        {
            if (mission is not { Kind: Errand.Escort, State: Progress.Taken } || mission.Vessel != vessel.Id) continue;
            var metres = (position - previous).Length;
            mission.Sailed += metres;
            if (AtSea && (position - Player.Position).Length <= EscortRange(mission)) mission.Guarded += metres;
            break;
        }
    }

    /// <summary>A ship has got where she was going.</summary>
    private void GotIn(Vessel vessel)
    {
        if (Concerning(vessel) is not { } mission) return;
        if (mission.Kind == Errand.Escort && vessel.To == mission.To)
        {
            if (Day > Deadline(mission))
            {
                Fail(mission, $"The {vessel.Name} arrived after the deadline");
                return;
            }
            var together = AtSea && (Rules.Chart.Places[vessel.To] - Player.Position).Length <= EscortRange(mission);
            var guarded = mission.Guarded > mission.Sailed / 2;
            CallOffRaiders(vessel.Id);
            if (!together || !guarded)
            {
                var less = ReducedPay(mission);
                State.Missions[State.Missions.IndexOf(mission)] = less;
                mission = less;
            }

            var how = !together ? $"The {vessel.Name} got to {PlaceName(vessel.To)} without you"
                : !guarded ? $"You met the {vessel.Name} at {PlaceName(vessel.To)} but guarded too little of her voyage"
                : $"The {vessel.Name} is safe in {PlaceName(vessel.To)}";
            mission.EscortOutcome = $"{how}. {mission.Guarded:0} of {mission.Sailed:0} m guarded. " +
                $"{(together && guarded ? "Full credit" : $"{Work.WithoutYou:P0} credit")} · {mission.Pay:0} pesos and {mission.Standing:0.##} base standing.";
            Finish(mission, mission.EscortOutcome.TrimEnd('.'));
        }
        else if (mission.Kind == Errand.Intercept && vessel.To == mission.To) Fail(mission, $"The {vessel.Name} is safe in {PlaceName(vessel.To)}", 0.5);
    }

    private Mission ReducedPay(Mission m) => new()
    {
        Id = m.Id, Kind = m.Kind, Giver = m.Giver, Sponsor = m.Sponsor, For = m.For, From = m.From, To = m.To, Title = m.Title, Story = m.Story, Vessel = m.Vessel, Ship = m.Ship, Decree = m.Decree,
        Pay = Math.Round(m.Pay * Work.WithoutYou), Standing = m.Standing * Work.WithoutYou, Days = m.Days, Until = m.Until, State = m.State,
        Sailed = m.Sailed, Guarded = m.Guarded,
    };

    /// <summary>A ship is gone: taken by you, or lost to somebody else.</summary>
    private void Accounted(Vessel vessel, bool byPlayer)
    {
        CallOffRaiders(vessel.Id);
        if (Concerning(vessel) is not { } mission) return;
        var near = (vessel.Position - Player.Position).Length < Work.Company;
        if (mission.Kind == Errand.Escort)
        {
            if (byPlayer) Fail(mission, $"You took the {vessel.Name} yourself", 3);
            else Fail(mission, $"The {vessel.Name} was lost{(near ? " under your eyes" : "")} off {Nearest(vessel.Position)}", near ? 1 : 0.6);
        }
        else if (byPlayer) Finish(mission, $"The {vessel.Name} will trouble nobody again");
        else Fail(mission, $"Somebody else has dealt with the {vessel.Name}", 0);
    }

    private void Strand(Vessel vessel)
    {
        if (vessel.Nation is Nation.Kalinago or Nation.Miskitu) return;
        State.Castaways.Add(new Castaways(vessel.Name, vessel.Nation, Rules.Chart.Marks.MinBy(m => (m.Value.Spot() - vessel.Position).Length).Key, Day, (int)luck.Range(4, 18)));
        // A new wreck must not evict the people you promised to find.
        if (State.Castaways.Count <= 30) return;
        var oldest = State.Castaways.FindIndex(c => !State.Missions.Any(m => m is { Kind: Errand.Rescue, State: Progress.Taken, Along: 0 } && SameWreck(m, c)));
        if (oldest >= 0) State.Castaways.RemoveAt(oldest);
    }

    /// <summary>A boat can reach a beach between daily updates, including just after the deadline.</summary>
    private Castaways? CheckRescue(Mission mission)
    {
        if (Day >= Deadline(mission)) Fail(mission, "Time has run out", 0.5);
        else if (Ashore(mission) is { } group) return group;
        else Fail(mission, "They are no longer on the beach", 0);
        return null;
    }

    private void TendMissions()
    {
        // Cargo lost in a storm, a wreck or a prize's hold can't be held against you later.
        foreach (var good in Goods) Gone(good, 0);
        foreach (var mission in State.Missions.Where(m => m.State == Progress.Taken).ToArray())
        {
            if (mission is { Kind: Errand.Rescue, Along: 0 })
            {
                CheckRescue(mission);
                continue;
            }
            if (Day > mission.Until)
            {
                // Keeping somebody's cargo is stealing it.
                if (mission.Kind == Errand.Freight) Fail(mission, "You kept the cargo", 2);
                else Fail(mission, "Time has run out");
                continue;
            }

            if (mission.Kind == Errand.Blockade) KeepStation(mission);
        }
    }

    private void KeepStation(Mission mission)
    {
        if (!AtSea || (Player.Position - Rules.Chart.Places[mission.To]).Length > Work.Station) return;
        var port = State.Ports[mission.To];
        if (mission.Along == 0)
        {
            Note(LogKind.Battle, $"You take up station off {PlaceName(mission.To)}. Nothing goes in or out.");
            Alarm(mission.Against!.Value, Player.Position);

            // They send for the nearest warship.
            var help = State.Vessels.Where(v => v.Nation == mission.Against && v.Trade == Trade.Warship && Idle(v) && v.From != mission.To).MinBy(v => (v.Position - Player.Position).Length);
            if (help is not null)
            {
                help.Hunting = true;
                SetOut(help, mission.To);
            }
        }

        mission.Along++;
        foreach (var good in Goods) port.RaidUntil[good] = Day + 25;
        if (mission.Along < Work.StationDays) return;
        Record(port, $"The {State.Flagship} has blockaded the port");
        Lower(mission.Against!.Value, Work.Errands[Errand.Blockade].Standing, $"You blockaded {PlaceName(mission.To)}");
        Finish(mission, $"{PlaceName(mission.To)} has been shut up for {Work.StationDays:0} days");
    }

    /// <summary>True while a nation has ships looking for you because you are blockading it.</summary>
    private bool Relieving(Nation nation) => State.Missions.Any(m => m is { Kind: Errand.Blockade, State: Progress.Taken, Along: > 0 } && m.Against == nation);

    /// <summary>Whether a port is closed by your blockade.</summary>
    private bool Blockaded(string port)
    {
        if (!AtSea) return false;
        foreach (var mission in State.Missions)
            if (mission is { Kind: Errand.Blockade, State: Progress.Taken, Along: > 0 } && mission.To == port)
                return (Player.Position - Rules.Chart.Places[port]).Length <= Work.Station;
        return false;
    }

    /// <summary>Sends the boat for castaways when you are near enough.</summary>
    private void PickUpCastaways()
    {
        if (World.Engagement is not null) return;
        foreach (var mission in State.Missions)
        {
            if (mission is not { Kind: Errand.Rescue, State: Progress.Taken, Along: 0, Spot: { } spot } || (Player.Position - spot).Length > Work.Boat) continue;
            if (CheckRescue(mission) is not { } group) continue;
            mission.Along = 1;
            State.Castaways.Remove(group);
            Note(LogKind.Sea, $"The boat comes back with {mission.Tons:0} people from the {mission.Ship}. They want to go home.");
        }
    }

    /// <summary>News in port of where your quarry was last seen.</summary>
    private void AskAfterQuarry()
    {
        foreach (var mission in State.Missions.Where(m => m is { State: Progress.Taken, Kind: Errand.Hunt or Errand.Intercept }))
            if (ShipOf(mission) is { } ship) (mission.Spot, mission.SpotDay) = (ship.Position, Day);
    }

    private string ConvoyReport(Mission mission)
    {
        if (ShipOf(mission) is not { } ship) return "";
        if (ship.Lying) return $"The {mission.Ship} is waiting to sail with you.";
        var position = ship.Ship >= 0 ? World.Find(ship.Ship)!.Position : ship.Position;
        var range = EscortRange(mission);
        var company = AtSea && (position - Player.Position).Length <= range;
        var progress = mission.Sailed > 0 ? $" · {mission.Guarded:0} of {mission.Sailed:0} m guarded ({mission.Guarded / mission.Sailed:P0})" : "";
        return $"Off {Nearest(position)}{progress}\nEscort limit {range:0} m · {(company ? "in range" : "out of range")}";
    }

    /// <summary>One line on how a mission stands.</summary>
    public string Standing(Mission m) => m.State == Progress.Done
        ? $"{(m.EscortOutcome is { } outcome ? $"{outcome}\n" : "")}Done. {m.Pay:0} pesos at any {(m.For == Nation.Pirates ? "haven" : $"{Adjective(m.For)} port")}."
        : m.Kind switch
        {
            Errand.Escort => ConvoyReport(m),
            Errand.Hunt or Errand.Intercept => $"The {m.Ship} was last seen off {Nearest(m.Spot!.Value)}, {(Day - m.SpotDay is >= 1 and var days ? $"{days:0} days ago" : "today")}, bound for {PlaceName(m.To)}.",
            Errand.Blockade => m.Along > 0
                ? $"{m.Along:0} of {Work.StationDays:0} days on station (hold within {Work.Station:0} m of {PlaceName(m.To)})."
                : $"Not on station yet (hold within {Work.Station:0} m of {PlaceName(m.To)} for {Work.StationDays:0} days).",
            Errand.Supply => $"{Math.Min(m.Tons, Company.Cargo[m.Cargo!.Value]):0} of {m.Tons:0} tons aboard.",
            Errand.Rescue => m.Along >= 1 ? $"{m.Tons:0} people aboard, bound for home." : $"They are ashore at {PlaceName(m.To)}.",
            Errand.Envoy => $"The papers are in your cabin. {PlaceName(m.To)} will let you in.",
            _ => $"The cargo is aboard for {PlaceName(m.To)}.",
        };

    /// <summary>The place to set a course for: somewhere on the chart, near what you are after.</summary>
    public string Destination(Mission m)
    {
        var home = m.State == Progress.Done || m is { Kind: Errand.Rescue, Along: >= 1 };
        if (home) return ActivePorts.Where(k => m.For == Nation.Pirates ? Town(k).Haven : RulerOf(k) == m.For).MinBy(k => Rules.Chart.StillToSail(k, Player.Position))!;
        if (m.Kind != Errand.Hunt || m.Spot is null) return m.To;
        var at = m.State == Progress.Offered ? m.Spot.Value : Mark(m);
        return ActivePorts.Concat(Rules.Chart.Marks.Keys).MinBy(k => (Rules.Chart.Aim(k) - at).Length)!;
    }

    /// <summary>Where a mission leads next.</summary>
    public Vec2 Mark(Mission m) => m is { Kind: Errand.Hunt or Errand.Intercept, Spot: { } spot, State: Progress.Taken } ? ShipOf(m) is { Ship: >= 0 } near ? World.Find(near.Ship)!.Position : spot
        : m is { Kind: Errand.Rescue, Along: 0, Spot: { } beach } ? beach
        : m is { Kind: Errand.Escort, State: Progress.Taken } && ShipOf(m) is { } ship ? ship.Ship >= 0 ? World.Find(ship.Ship)!.Position : ship.Position
        : Rules.Chart.Aim(Destination(m));
}
