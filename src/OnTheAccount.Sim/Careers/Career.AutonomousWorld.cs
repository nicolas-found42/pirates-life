namespace OnTheAccount.Sim;

public sealed record CivicEscortOffer(Consignment Kind, Nation Nation, string FromPort, string ToPort, int Pay, string Summary, int Vessel = 0, DateOnly? MeetBy = null, string? Nominee = null);

/// <summary>
/// Stage 13 autonomous world simulation: named civic escorts (WORLD-01), sugar seedlings (WORLD-02),
/// malaria outbreaks and medicine voyages (WORLD-03), church amnesty voyages (WORLD-04),
/// holy relic transports (WORLD-05), commissioned haven raids (WORLD-06), autonomous crown
/// invasions (WORLD-08), and colonial expeditions against Indigenous villages (WORLD-09).
/// </summary>
public sealed partial class Career
{
    public IEnumerable<string> MalariaPorts => State.Ports
        .Where(p => IsActivePort(p.Key) && p.Value.MalariaUntil > Day)
        .Select(p => p.Key);

    private bool HasActiveDispatch(Consignment kind, string? destination = null, string? targetMark = null) =>
        State.Vessels.Any(v => v.Dispatch is { } mail && mail.Purpose == kind
            && (destination is null || mail.Destination == destination)
            && (targetMark is null || mail.TargetMark == targetMark));

    private void TendAutonomousWorld()
    {
        // Use an isolated deterministic RNG so autonomous world events never perturb the core traffic stream.
        var rng = new SimRandom(State.Luck ^ ((ulong)State.Calendar * 0x9E3779B97F4A7C15UL) ^ 0xA070B030UL);
        T Choose<T>(IReadOnlyList<T> items) => items[(int)(rng.NextULong() % (ulong)items.Count)];

        // WORLD-03: Seasonal malaria outbreaks and autonomous medicine dispatches.
        foreach (var (key, port) in State.Ports)
        {
            if (!IsActivePort(key)) continue;
            if (port.MalariaUntil > Day)
            {
                // Neighbouring harbours only know a medicine ship was lost once it becomes overdue.
                if (!HasActiveDispatch(Consignment.Medicine, destination: key) &&
                    !port.Expected.Any(e => e.LostKind == Consignment.Medicine))
                    TryDispatchAutonomousMedicine(key);
                continue;
            }
            if (State.Calendar < 180) continue;
            var town = Town(key);
            if (!IsCrown(town.Nation)) continue;
            var risk = port.Stores[Good.Provisions] < town.Stores[Good.Provisions].Usual * 0.45 ? 0.0002 : 0.00004;
            if (rng.Chance(risk)) TriggerMalariaOutbreak(key);
        }

        if (State.Calendar < 180) return;

        // WORLD-02: Autonomous sugar seedling voyages between friendly crown colonies.
        if (State.Calendar % 90 == 0 && !HasActiveDispatch(Consignment.Seedlings) && rng.Chance(0.20))
        {
            var crown = Choose(Crowns);
            var homes = Homes(crown);
            if (homes.Length >= 2)
            {
                var target = homes.OrderBy(h => State.Ports[h].SugarBonus).First();
                var origin = homes.FirstOrDefault(h => h != target && !Blockaded(h));
                if (origin is not null && State.Ports[target].SugarBonus < 1.8)
                    TryLaunchCivicVessel(crown, Trade.Merchant, origin, target, Consignment.Seedlings);
            }
        }

        // WORLD-05: Autonomous holy relic transfers between Jesuit missions.
        if (State.Calendar % 120 == 0 && !HasActiveDispatch(Consignment.Relic) && rng.Chance(0.20))
        {
            var donor = State.Settlements.FirstOrDefault(s => s.Kind == SettlementKind.Mission && s.HasHolyRelic && !s.RelicInTransit);
            var receiver = State.Settlements.FirstOrDefault(s => s.Kind == SettlementKind.Mission && !s.HasHolyRelic && !HasIncomingRelic(s) && s != donor);
            if (donor is not null && receiver is not null)
                LaunchHolyRelicVoyage(donor, receiver);
        }

        // WORLD-08: Autonomous crown invasions against weakened enemy ports.
        if (State.Calendar % 90 == 0 && !HasActiveDispatch(Consignment.Invasion) && rng.Chance(0.20))
        {
            var attacker = Choose(Crowns);
            var target = ActivePorts
                .Where(k => k != State.InPort && CanChangeRuler(k) && AtWar(attacker, RulerOf(k))
                    && State.Ports[k].Garrison <= 40 && State.Ports[k].Fort <= 20)
                .OrderBy(k => State.Ports[k].Garrison + State.Ports[k].Fort)
                .FirstOrDefault();
            if (target is not null)
                LaunchAutonomousInvasion(attacker, target);
        }

        // WORLD-09: Autonomous colonial expeditions targeting Indigenous villages.
        if (State.Calendar % 150 == 0 && !HasActiveDispatch(Consignment.ColonialExpedition) && rng.Chance(0.20))
        {
            var village = State.Settlements.FirstOrDefault(s => s.Kind == SettlementKind.Village && s != VisitingSettlement);
            if (village is not null)
                LaunchColonialExpedition(Choose(Crowns), village);
        }
    }

    internal void TriggerMalariaOutbreak(string portKey)
    {
        if (!IsActivePort(portKey) || !State.Ports.TryGetValue(portKey, out var port)) return;
        port.MalariaUntil = Math.Max(port.MalariaUntil, Day + 90);
        Record(port, "Malaria outbreak in the town — vital medicines needed");
        if (State.InPort == portKey)
            Note(LogKind.Port, $"Malaria has broken out in {PlaceName(portKey)}. Vital medicines are urgently needed.");
    }

    private Vessel? TryLaunchCivicVessel(Nation nation, Trade trade, string origin, string destination, Consignment purpose,
        string? sourceMark = null, string? targetMark = null, Nation? recipient = null)
    {
        if ((!IsActivePort(origin) || !IsActivePort(destination)) || origin == destination && targetMark is null) return null;
        bool Eligible(Vessel v) => v.Nation == nation && v.Ship < 0 && Idle(v) && !IsSilverConvoyShip(v) && RivalOf(v) is null;
        var ship = State.Vessels.FirstOrDefault(v => Eligible(v) && v.Trade == trade && v.From == origin && !Blockaded(origin))
            ?? State.Vessels.FirstOrDefault(v => Eligible(v) && v.From == origin && !Blockaded(origin) && purpose is not (Consignment.Invasion or Consignment.ColonialExpedition or Consignment.Reinforcement))
            ?? State.Vessels.FirstOrDefault(v => Eligible(v) && v.Trade == trade && IsActivePort(v.From) && v.From != destination && !Blockaded(v.From));
        if (ship is null) return null;
        var dispatch = new Dispatch(destination, purpose, WriteReport(ship.From, ship.Name),
            Recipient: recipient ?? RulerOf(destination), SourceMark: sourceMark, TargetMark: targetMark,
            LocalApproach: targetMark is not null);
        AssignDispatch(ship, dispatch, sourceMark is not null && VisitingSettlement?.Mark == sourceMark);
        return ship;
    }

    private double DepartureWindow(string origin) => Math.Ceiling(Day + PassageDays(origin)) + 2;

    private void AssignDispatch(Vessel ship, Dispatch dispatch, bool collectAtHarbour)
    {
        if (collectAtHarbour)
        {
            ship.SailsOn = DepartureWindow(ship.From);
            ship.To = dispatch.Destination;
            ship.Dispatch = dispatch;
        }
        else
        {
            ship.SailsOn = Day;
            SetOut(ship, dispatch.Destination, dispatch);
        }
    }

    private string DispatchOrders(Vessel ship, string destination)
    {
        var posting = ship.Lying
            ? $"Meet the {ship.Name} at {PlaceName(ship.From)} by {ReportDay(ship.SailsOn):d MMM}."
            : $"The {ship.Name} sailed from {PlaceName(ship.From)}.";
        return $"{posting} Bound for {destination} with {Purpose(ship)}.";
    }

    private Vessel? TryDispatchAutonomousMedicine(string sickPort)
    {
        var nation = RulerOf(sickPort);
        if (!IsCrown(nation)) return null;
        var origin = Homes(nation).Where(h => h != sickPort && !Blockaded(h))
            .OrderBy(h => (Rules.Chart.Places[h] - Rules.Chart.Places[sickPort]).Length)
            .FirstOrDefault();
        return origin is null ? null : TryLaunchCivicVessel(nation, Trade.Merchant, origin, sickPort, Consignment.Medicine);
    }

    // Special hostile & cross-settlement deliveries (WORLD-05, WORLD-06, WORLD-08, WORLD-09)

    private void DeliverSpecialVoyage(Vessel vessel, Port port, Dispatch mail)
    {
        var town = Town(vessel.To);
        switch (mail.Purpose)
        {
            case Consignment.Relic:
                var origin = mail.SourceMark is { } sm ? ActiveSettlement(sm) : null;
                var dest = mail.TargetMark is { } tm ? ActiveSettlement(tm) : null;
                if (origin is not null)
                {
                    origin.HasHolyRelic = false;
                    origin.RelicInTransit = false;
                }
                if (dest is not null)
                {
                    dest.HasHolyRelic = true;
                    if (dest.Prosperity < SettlementProsperity.Prosperous) dest.Prosperity++;
                }
                port.HasHolyRelic = true;
                port.Wealth = Math.Min(town.Purse * 2, port.Wealth + 200);
                port.Deliveries++;
                var relText = origin is not null && dest is not null
                    ? $"{vessel.Name} delivered a holy relic from {origin.Name} to {dest.Name}"
                    : $"{vessel.Name} delivered a holy relic to {PlaceName(vessel.To)}";
                Record(port, relText);
                Note(LogKind.Port, relText + ".");
                return;

            case Consignment.PirateRaid:
            case Consignment.VillageRaid:
                if (town.Haven) return;
                if (vessel.Crew * 2 + vessel.Guns * 4 < (port.Garrison + port.Fort * 2) * (1 - port.DefenceLoss))
                {
                    Record(port, $"{PlaceName(vessel.To)} repelled the raid led by {vessel.Name}");
                    Note(LogKind.Sea, $"{PlaceName(vessel.To)} drove {vessel.Name} off the coast. The garrison held.");
                    return;
                }
                if (mail.Purpose == Consignment.VillageRaid)
                {
                    port.Garrison = Math.Max(0, port.Garrison - 12);
                    port.Fort = Math.Max(0, port.Fort - 3);
                    var home = mail.SourceMark is { } mark ? PlaceName(mark) : "the village";
                    Record(port, $"The war party from {home} struck the garrison");
                    Note(LogKind.Sea, $"The war party from {home} struck {PlaceName(vessel.To)} and withdrew.");
                    return;
                }
                port.Wealth = Math.Max(town.Purse * 0.25, port.Wealth * 0.80);
                port.Purse = Math.Max(100, port.Purse * 0.78);
                port.Garrison = Math.Max(5, port.Garrison - 18);
                port.Fort = Math.Max(0, port.Fort - 6);
                MissDefence(port, Consignment.Soldiers, 0.5);
                port.RaidUntil[Good.Luxuries] = Day + 45;
                if (RivalOf(vessel) is { } captain)
                {
                    captain.CitiesSacked++;
                    ReportRival(captain, $"{Profile(captain).Name} sacked {PlaceName(vessel.To)} aboard the {vessel.Name}.");
                }
                Record(port, $"Pirate raiders aboard {vessel.Name} struck {PlaceName(vessel.To)}");
                Note(LogKind.Sea, $"Pirate raiders aboard the {vessel.Name} raided {PlaceName(vessel.To)}, weakening its garrison and treasury.");
                return;

            case Consignment.Invasion:
                if (!IsCrown(vessel.Nation) || !AtWar(vessel.Nation, RulerOf(vessel.To)) || !CanChangeRuler(vessel.To) || State.InPort == vessel.To)
                    return;
                var attackPower = vessel.Crew * 1.4 + vessel.Guns * 3.0;
                var defencePower = (port.Garrison + port.Fort * 1.5) * (1 - port.DefenceLoss);
                if (attackPower >= defencePower)
                {
                    port.Garrison = Math.Max(20, (int)Math.Round(vessel.Crew * 0.6));
                    port.Fort = Math.Max(5, port.Fort / 2);
                    ChangeRuler(vessel.To, vessel.Nation, playerLanding: false);
                    Record(port, $"A {Adjective(vessel.Nation)} invasion force ({vessel.Name}) captured {PlaceName(vessel.To)}");
                    Note(LogKind.Nation, $"{PlaceName(vessel.To)} fell to an autonomous {Adjective(vessel.Nation)} invasion force ({vessel.Name}).");
                }
                else
                {
                    port.Garrison = Math.Max(15, port.Garrison - 15);
                    Record(port, $"{PlaceName(vessel.To)} repelled a {Adjective(vessel.Nation)} invasion by {vessel.Name}");
                    Note(LogKind.Nation, $"{PlaceName(vessel.To)} beat off a {Adjective(vessel.Nation)} invasion led by the {vessel.Name}.");
                }
                return;

            case Consignment.ColonialExpedition:
                if (!IsCrown(vessel.Nation) || mail.TargetMark is not { } vMark) return;
                if (ActiveSettlement(vMark) is not { Kind: SettlementKind.Village } village) return;
                if (village == VisitingSettlement || village.Recruits + 2 * (int)village.Prosperity + 12 > vessel.Crew * vessel.Hull)
                {
                    Record(port, $"{village.Name} resisted the expedition led by {vessel.Name}");
                    Note(LogKind.Nation, $"{village.Name} resisted the expedition led by {vessel.Name}.");
                    return;
                }
                village.Kind = SettlementKind.European;
                village.Nation = vessel.Nation;
                village.Leader = $"Mayor of {village.Name}";
                village.Prosperity = SettlementProsperity.Poor;
                village.Purse = 220;
                village.Recruits = 4;
                village.Job = null;
                village.HealedOnDay = -1;
                Record(port, $"A {Adjective(vessel.Nation)} expedition ({vessel.Name}) settled {village.Name}");
                Note(LogKind.Nation, $"A {Adjective(vessel.Nation)} colonial expedition ({vessel.Name}) claimed {village.Name} for {The(vessel.Nation)}.");
                return;
        }
    }

    // WORLD-01: Dedicated named civic escort jobs (settlers / new governor) from mayors & abbots.

    public CivicEscortOffer? GetCivicEscortOffer(Settlement s) => CivicEscortOffers(s).FirstOrDefault();

    public IReadOnlyList<CivicEscortOffer> CivicEscortOffers(Settlement s)
    {
        if (s.Kind is not (SettlementKind.European or SettlementKind.Mission) || !IsCrown(s.Nation) ||
            Day < s.CivicEscortUntil) return [];
        var from = NearestCrownHarbourTo(s.Mark, s.Nation);
        var hash = s.Name.Aggregate(0u, (h, ch) => h * 31u + ch);
        var kind = ((hash + (uint)(Day / 30)) & 1) == 0 ? Consignment.Settlers : Consignment.Governor;
        var pay = kind == Consignment.Governor ? 420 : 320;
        var targets = kind == Consignment.Governor ? Homes(s.Nation).AsEnumerable() : ActivePorts.Where(h =>
            IsCrown(RulerOf(h)) && !AtWar(s.Nation, RulerOf(h)) && !Hostile(RulerOf(h)));
        bool IdleEscort(Vessel v, string to) =>
            v.Nation == s.Nation && v.Ship < 0 && Idle(v) && !IsSilverConvoyShip(v) && RivalOf(v) is null &&
            IsActivePort(v.From) && v.From != to && !Blockaded(v.From);
        List<CivicEscortOffer> offers = [];
        var nearby = targets.Where(h => h != from && !Blockaded(h))
            .OrderBy(h => (Rules.Chart.Places[h] - Rules.Chart.Places[from]).Length).ToArray();
        var preferred = kind == Consignment.Settlers ? nearby.DistinctBy(RulerOf).Concat(nearby).Distinct() : nearby;
        foreach (var to in preferred)
        {
            if (offers.Count >= 4) break;
            var trade = kind == Consignment.Governor ? Trade.Warship : Trade.Merchant;
            var vessel = State.Vessels.FirstOrDefault(v => IdleEscort(v, to) && v.Trade == trade && v.From == from)
                ?? State.Vessels.FirstOrDefault(v => IdleEscort(v, to) && v.From == from)
                ?? State.Vessels.Where(v => IdleEscort(v, to) && v.Trade == trade)
                    .MinBy(v => (Rules.Chart.Places[v.From] - Rules.Chart.Aim(s.Mark)).Length);
            if (vessel is null) continue;
            var nominee = kind == Consignment.Governor ? $"Governor {s.Nation switch
            {
                Nation.Spain => SpanishMayors[vessel.Id % SpanishMayors.Length].Split(' ')[1],
                Nation.England => EnglishMayors[vessel.Id % EnglishMayors.Length].Split(' ')[1],
                Nation.France => FrenchMayors[vessel.Id % FrenchMayors.Length].Split(' ')[1],
                _ => DutchMayors[vessel.Id % DutchMayors.Length].Split(' ')[1],
            }}" : null;
            var office = $"{nominee} from {PlaceName(vessel.From)}";
            var summary = kind == Consignment.Governor ? office : $"{Adjective(s.Nation)} settlers from {PlaceName(vessel.From)}";
            var due = ReportDay(DepartureWindow(vessel.From));
            offers.Add(new CivicEscortOffer(kind, s.Nation, vessel.From, to, pay,
                $"{vessel.Name} · {summary} to {PlaceName(to)} ({Adjective(RulerOf(to))}) · Meet by {due:d MMM}", vessel.Id, due, nominee));
        }
        return offers;
    }

    public string? CannotAcceptCivicEscort(Settlement s, string? target = null)
    {
        if (VisitingSettlement != s) return "Visit this settlement first.";
        if (CivicEscortOffers(s).FirstOrDefault(o => target is null || o.ToPort == target) is not { } offer) return "No civic escort is awaiting departure here.";
        if (Hostile(offer.Nation)) return $"{Of(offer.Nation)} will not trust you with its citizens while hostile.";
        return null;
    }

    public Reply AcceptCivicEscort(Settlement s, string? target = null)
    {
        if (CannotAcceptCivicEscort(s, target) is { } why) return Reply.No(why);
        var offer = CivicEscortOffers(s).First(o => target is null || o.ToPort == target);
        var ship = State.Vessels.Single(v => v.Id == offer.Vessel);
        ship.SailsOn = DepartureWindow(ship.From);
        ship.To = offer.ToPort;
        ship.Dispatch = new Dispatch(offer.ToPort, offer.Kind, WriteReport(ship.From, ship.Name),
            Recipient: RulerOf(offer.ToPort), SourceMark: s.Mark, GovernorNominee: offer.Nominee);

        var metres = Sailing(ship.From, offer.ToPort);
        var mission = new Mission
        {
            Id = State.NextMission++,
            Kind = Errand.Escort,
            Giver = Giver.Governor,
            For = offer.Nation,
            From = ship.From,
            To = offer.ToPort,
            Vessel = ship.Id,
            Ship = ship.Name,
            Title = offer.Kind == Consignment.Governor
                ? $"Escort new governor aboard {ship.Name} to {PlaceName(offer.ToPort)}"
                : $"Escort settlers aboard {ship.Name} to {PlaceName(offer.ToPort)}",
            Story = $"{s.Leader} at {s.Name} asks you to see the {ship.Name} safely to {PlaceName(offer.ToPort)} with {(offer.Kind == Consignment.Governor ? "the new governor" : "new settlers")}.",
            Pay = offer.Pay,
            Standing = Work.Errands[Errand.Escort].Standing + 1,
            Days = DaysFor(metres),
            Until = ship.SailsOn + DaysFor(metres),
            State = Progress.Taken,
        };
        State.Missions.Add(mission);
        s.CivicEscortUntil = Day + 45;
        Note(LogKind.Port, $"{s.Leader} entrusted you to escort the {ship.Name} ({Purpose(ship)}) to {PlaceName(offer.ToPort)}.");
        return Reply.Yes($"Meet the {ship.Name} at {PlaceName(ship.From)} by {offer.MeetBy:d MMM}. She carries {Purpose(ship)} to {PlaceName(offer.ToPort)}.");
    }

    // WORLD-02: Mayor dispatches sugar seedlings to a compatible crown colony.

    public IEnumerable<string> SeedlingTargets(Settlement s) =>
        s.Kind == SettlementKind.European && IsCrown(s.Nation)
            ? Homes(s.Nation).Where(h => State.Ports[h].SugarBonus < 1.8 && !Blockaded(h))
                .OrderBy(h => State.Ports[h].SugarBonus).Take(3)
            : [];

    public string? CannotDispatchSeedlings(Settlement s, string targetPort)
    {
        if (VisitingSettlement != s) return "Visit this settlement first.";
        if (s.Kind != SettlementKind.European || !IsCrown(s.Nation)) return "Only a European settlement can supply sugar seedlings.";
        if (!IsActivePort(targetPort) || RulerOf(targetPort) != s.Nation) return "Seedlings must go to a friendly crown colony.";
        if (State.Ports[targetPort].SugarBonus >= 1.8) return $"{PlaceName(targetPort)} already has flourishing sugar plantations.";
        if (Blockaded(targetPort)) return $"{PlaceName(targetPort)} is under blockade.";
        if (HasActiveDispatch(Consignment.Seedlings)) return "A sugar seedling coaster is already at sea.";
        if (Purse < 80) return "Hiring a seedling coaster costs 80 pesos.";
        return null;
    }

    public Reply DispatchSeedlings(Settlement s, string targetPort)
    {
        if (CannotDispatchSeedlings(s, targetPort) is { } why) return Reply.No(why);
        var origin = Homes(s.Nation).Where(h => h != targetPort && !Blockaded(h))
            .OrderBy(h => (Rules.Chart.Places[h] - Rules.Chart.Marks[s.Mark].Spot()).Length)
            .FirstOrDefault();
        if (origin is null) return Reply.No("No friendly harbour can launch the seedling ship.");
        var ship = TryLaunchCivicVessel(s.Nation, Trade.Merchant, origin, targetPort, Consignment.Seedlings, sourceMark: s.Mark);
        if (ship is null) return Reply.No("No suitable merchant vessel is ready right now.");
        Spend(80);
        Raise(s.Nation, 3, $"Sponsored sugar seedlings for {PlaceName(targetPort)}");
        var orders = DispatchOrders(ship, PlaceName(targetPort));
        Note(LogKind.Trade, orders);
        return Reply.Yes(orders);
    }

    // WORLD-03: Dispatch vital medicines to a port suffering malaria.

    public string? CannotDispatchMedicine(string sickPort)
    {
        if (!IsActivePort(sickPort) || State.Ports[sickPort].MalariaUntil <= Day) return "That harbour is not suffering a malaria outbreak.";
        if (VisitingSettlement is not { Kind: SettlementKind.Mission or SettlementKind.Village } && State.InPort is null)
            return "Dispatch medicines from a village healer, Jesuit mission or harbour.";
        if (HasActiveDispatch(Consignment.Medicine, destination: sickPort)) return $"Vital medicines are already sailing for {PlaceName(sickPort)}.";
        if (Purse < 120) return "Vital medicines and charter cost 120 pesos.";
        return null;
    }

    public Reply DispatchMedicine(string sickPort)
    {
        if (CannotDispatchMedicine(sickPort) is { } why) return Reply.No(why);
        var nation = RulerOf(sickPort);
        var origin = State.InPort is { } here && here != sickPort ? here
            : Homes(nation).FirstOrDefault(h => h != sickPort && !Blockaded(h))
                ?? ActivePorts.FirstOrDefault(k => k != sickPort && !Blockaded(k));
        if (origin is null) return Reply.No("No harbour can dispatch the medicine ship.");
        var ship = TryLaunchCivicVessel(IsCrown(nation) ? nation : Nation.Spain, Trade.Merchant, origin, sickPort, Consignment.Medicine,
            sourceMark: VisitingSettlement?.Mark);
        if (ship is null) return Reply.No("No merchant ship is ready to sail with medicines.");
        Spend(120);
        if (IsCrown(nation)) Raise(nation, 5, $"Dispatched vital medicines to {PlaceName(sickPort)}");
        var orders = DispatchOrders(ship, PlaceName(sickPort));
        Note(LogKind.Port, orders);
        return Reply.Yes(orders);
    }

    // WORLD-04: Church-sponsored amnesty voyage dispatched by a Jesuit mission abbot.

    public int AmnestyVoyageCost => Math.Max(0, 220 - 110 * Tier(Gear.Relic));

    public bool NeedsChurchAmnesty(Nation nation) => IsCrown(nation) &&
        (State.Standing[nation] < 0 || Homes(nation).Any(h => State.Ports[h].Heat > 0));

    public string? CannotDispatchAmnestyPriest(Nation nation)
    {
        if (VisitingSettlement is not { Kind: SettlementKind.Mission } s) return "Only a Jesuit mission abbot can send an amnesty priest.";
        if (!IsCrown(nation)) return "Only European crowns receive a church amnesty voyage.";
        if (!NeedsChurchAmnesty(nation))
            return $"{Of(nation)} already holds no grudge against you.";
        if (HasActiveDispatch(Consignment.Amnesty) && State.Vessels.Any(v => v.Dispatch is { Purpose: Consignment.Amnesty, Recipient: var r } && r == nation))
            return $"A Jesuit priest is already sailing to {The(nation)} on your behalf.";
        if (Purse < AmnestyVoyageCost) return $"An offering of {AmnestyVoyageCost} pesos is needed for the voyage.";
        return null;
    }

    public Reply DispatchAmnestyPriest(Nation nation)
    {
        if (CannotDispatchAmnestyPriest(nation) is { } why) return Reply.No(why);
        var s = VisitingSettlement!;
        var target = NearestCrownHarbourTo(s.Mark, nation);
        var origin = Homes(nation).FirstOrDefault(h => h != target && !Blockaded(h))
            ?? ActivePorts.FirstOrDefault(k => k != target && Welcome(nation, k));
        if (origin is null) return Reply.No("No vessel can carry the priest right now.");
        var ship = TryLaunchCivicVessel(nation, Trade.Merchant, origin, target, Consignment.Amnesty, sourceMark: s.Mark, recipient: nation);
        if (ship is null) return Reply.No("No ship is ready to carry the priest right now.");
        var cost = AmnestyVoyageCost;
        if (cost > 0) Spend(cost);
        Note(LogKind.Nation, $"{s.Leader} dispatched a priest aboard the {ship.Name} toward {PlaceName(target)} to secure church amnesty with {The(nation)}.");
        return Reply.Yes($"{DispatchOrders(ship, PlaceName(target))} Amnesty takes effect on arrival.");
    }

    // WORLD-05: Holy relic transport between settlements/missions.

    private bool HasIncomingRelic(Settlement destination) =>
        HasActiveDispatch(Consignment.Relic, targetMark: destination.Mark);

    public IEnumerable<Settlement> HolyRelicDestinations(Settlement source) =>
        source.Kind == SettlementKind.Mission && source.HasHolyRelic && !source.RelicInTransit
            ? State.Settlements.Where(other => other.Kind == SettlementKind.Mission && !other.HasHolyRelic && !HasIncomingRelic(other) && other != source)
            : [];

    public string? CannotDispatchHolyRelic(Settlement source, Settlement destination)
    {
        if (VisitingSettlement != source) return "Visit the mission holding the relic first.";
        if (!source.HasHolyRelic) return $"{source.Name} has no holy relic to send.";
        if (source.RelicInTransit) return "The holy relic is already in transit.";
        if (destination == source || destination.HasHolyRelic) return $"{destination.Name} does not need the relic.";
        if (HasIncomingRelic(destination)) return $"{destination.Name} already has a holy relic in transit.";
        return null;
    }

    public Reply DispatchHolyRelic(Settlement source, Settlement destination)
    {
        if (CannotDispatchHolyRelic(source, destination) is { } why) return Reply.No(why);
        var ship = LaunchHolyRelicVoyage(source, destination);
        if (ship is null) return Reply.No("No vessel is available to carry the holy relic right now.");
        Note(LogKind.Port, $"The {ship.Name} carries the holy relic from {source.Name} toward {destination.Name} ({PlaceName(ship.To)}).");
        return Reply.Yes(DispatchOrders(ship, $"{destination.Name}’s landing"));
    }

    internal Vessel? LaunchHolyRelicVoyage(Settlement source, Settlement destination)
    {
        if (!source.HasHolyRelic || source.RelicInTransit || source == destination || destination.HasHolyRelic || HasIncomingRelic(destination))
            return null;
        var origin = NearestHarbourTo(source.Mark);
        var target = NearestHarbourTo(destination.Mark);
        var nation = IsCrown(source.Nation) ? source.Nation : Nation.Spain;
        var ship = TryLaunchCivicVessel(nation, Trade.Merchant, origin, target, Consignment.Relic,
            sourceMark: source.Mark, targetMark: destination.Mark, recipient: RulerOf(target));
        if (ship is not null) source.RelicInTransit = true;
        return ship;
    }

    // WORLD-06: Ask a pirate haven captain to dispatch an independent pirate raid against a nearby crown city.

    public IEnumerable<string> HavenRaidTargets(Vec2 origin) =>
        ActivePorts
            .Where(k => IsCrown(RulerOf(k)) && !Town(k).Haven && (Rules.Chart.Places[k] - origin).Length <= 2800)
            .OrderBy(k => (Rules.Chart.Places[k] - origin).Length)
            .Take(4);

    public int HavenRaidCost(string targetPort)
    {
        var baseCost = 360 + State.Ports[targetPort].Garrison * 2;
        var discount = Math.Min(0.35, State.Renown.Fear / 250.0);
        return (int)Math.Round(baseCost * (1 - discount) / 10.0) * 10;
    }

    public string? CannotCommissionHavenRaid(string targetPort)
    {
        var minor = VisitingSettlement is { Kind: SettlementKind.Haven } h ? h : null;
        var atMinorHaven = minor is not null;
        var atMajorHaven = State.InPort is { } portKey && Town(portKey).Haven;
        if (!atMinorHaven && !atMajorHaven) return "Speak to a pirate haven captain to commission a raid.";
        var at = atMinorHaven ? Rules.Chart.Aim(minor!.Mark) : Rules.Chart.Aim(State.InPort!);
        if (!HavenRaidTargets(at).Contains(targetPort)) return "Choose one of the nearby crown cities the raiders can reach.";
        if (minor is not null && Day < minor.RaidCooldownUntil)
            return $"The haven’s raiders need {Math.Ceiling(minor.RaidCooldownUntil - Day):0} days before another sortie.";
        if (HasActiveDispatch(Consignment.PirateRaid, destination: targetPort))
            return $"Pirate raiders are already sailing for {PlaceName(targetPort)}.";
        if (State.Vessels.Count(v => v.Dispatch?.Purpose == Consignment.PirateRaid) >= RaidSortieLimit)
            return "The haven’s raiding captains are already out on commissioned sorties.";
        var cost = HavenRaidCost(targetPort);
        if (Purse < cost) return $"The haven captain asks {cost} pesos to fit out the raid.";
        return null;
    }

    public Reply CommissionHavenRaid(string targetPort)
    {
        if (CannotCommissionHavenRaid(targetPort) is { } why) return Reply.No(why);
        var origin = State.InPort is { } here && Town(here).Haven ? here
            : Homes(Nation.Pirates).OrderBy(h => (Rules.Chart.Places[h] - Rules.Chart.Places[targetPort]).Length).FirstOrDefault();
        if (origin is null) return Reply.No("No pirate anchorage can launch raiders right now.");
        var ship = State.Vessels.FirstOrDefault(v => v.Trade == Trade.Pirate && v.Ship < 0 && Idle(v) && RivalOf(v) is null && v.From == origin && !Blockaded(origin))
            ?? State.Vessels.FirstOrDefault(v => v.Trade == Trade.Pirate && v.Ship < 0 && Idle(v) && RivalOf(v) is null && IsActivePort(v.From) && !Blockaded(v.From) && v.From != targetPort)
            ?? State.Vessels.FirstOrDefault(v => v.Trade == Trade.Pirate && v.Ship < 0 && Idle(v) && v.From == origin && !Blockaded(origin))
            ?? State.Vessels.FirstOrDefault(v => v.Trade == Trade.Pirate && v.Ship < 0 && Idle(v) && IsActivePort(v.From) && !Blockaded(v.From) && v.From != targetPort);
        if (ship is null) return Reply.No("Every pirate captain is already out at sea.");

        var cost = HavenRaidCost(targetPort);
        Spend(cost);
        if (VisitingSettlement is { Kind: SettlementKind.Haven } h) h.RaidCooldownUntil = Day + 45;
        var patron = VisitingSettlement;
        AssignDispatch(ship, new Dispatch(targetPort, Consignment.PirateRaid, WriteReport(ship.From, ship.Name),
            Recipient: RulerOf(targetPort), SourceMark: patron?.Mark), patron is not null);
        SpreadFear(4, $"Commissioned a pirate raid on {PlaceName(targetPort)}");
        var orders = DispatchOrders(ship, PlaceName(targetPort));
        Note(LogKind.Sea, orders);
        return Reply.Yes($"{orders} {cost} pesos paid.");
    }

    // WORLD-08 & WORLD-09: Autonomous crown invasion & colonial expedition launchers.

    internal Vessel? LaunchAutonomousInvasion(Nation attacker, string targetPort)
    {
        if (!IsCrown(attacker) || !IsActivePort(targetPort) || !CanChangeRuler(targetPort) || !AtWar(attacker, RulerOf(targetPort)) || targetPort == State.InPort)
            return null;
        var origin = Homes(attacker).OrderBy(h => (Rules.Chart.Places[h] - Rules.Chart.Places[targetPort]).Length).FirstOrDefault();
        if (origin is null) return null;
        return TryLaunchCivicVessel(attacker, Trade.Warship, origin, targetPort, Consignment.Invasion, recipient: attacker);
    }

    internal Vessel? LaunchColonialExpedition(Nation crown, Settlement village)
    {
        if (!IsCrown(crown) || village.Kind != SettlementKind.Village || village == VisitingSettlement) return null;
        var targetPort = NearestHarbourTo(village.Mark);
        var origin = Homes(crown).Where(h => h != targetPort && !Blockaded(h))
            .OrderBy(h => (Rules.Chart.Places[h] - Rules.Chart.Marks[village.Mark].Spot()).Length)
            .FirstOrDefault();
        if (origin is null) return null;
        return TryLaunchCivicVessel(crown, Trade.Warship, origin, targetPort, Consignment.ColonialExpedition,
            targetMark: village.Mark, recipient: crown);
    }

    private void ValidateAutonomousWorld()
    {
        if (State.Ports.Values.Any(p => !double.IsFinite(p.SugarBonus) || p.SugarBonus is < 0 or > 2.0
                || !double.IsFinite(p.MalariaUntil) || p.MalariaUntil < 0
                || p.Expected.Any(l => !Enum.IsDefined(l.LostKind)
                    || l.SourceMark is { } sm && !Rules.Chart.Marks.ContainsKey(sm)
                    || l.TargetMark is { } tm && !Rules.Chart.Marks.ContainsKey(tm))))
            throw new InvalidDataException("A port has invalid crop or outbreak records.");
        foreach (var vessel in State.Vessels)
        {
            if (vessel.Dispatch is not { } mail) continue;
            if (mail.LocalApproach && mail.TargetMark is null ||
                mail.SourceMark is { } sm && !Rules.Chart.Marks.ContainsKey(sm)
                || mail.TargetMark is { } tm && !Rules.Chart.Marks.ContainsKey(tm))
                throw new InvalidDataException("A ship's voyage references an unknown landmark.");
        }
    }
}
