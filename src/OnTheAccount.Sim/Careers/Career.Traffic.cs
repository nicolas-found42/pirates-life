using System.Buffers;
using System.Runtime.InteropServices;

namespace OnTheAccount.Sim;

/// <summary>Merchants, warships and pirates going about their business, and the stores they fill and empty.</summary>
public sealed partial class Career
{
    private readonly Dictionary<(string Port, Good Good), double> incomingCargo = [];

    public Nation RulerOf(string key) => State.Ports[key].Ruler ?? Rules.Data.Towns[key].Nation;

    public TownData Town(string key)
    {
        var town = Rules.Data.Towns[key];
        return State.Ports[key].Ruler is { } ruler
            ? town with { Nation = ruler, Office = $"Governor of {PlaceName(key)}", Governor = State.Ports[key].Governor }
            : town;
    }
    private bool IsPort(string key) => Rules.Data.Towns.ContainsKey(key);

    // Towns

    private void TendTowns()
    {
        var trade = Rules.Data.Trade;
        foreach (var (key, port) in State.Ports)
        {
            if (!IsActivePort(key)) continue;
            TendSettlement(key, port);
            var town = Rules.Data.Towns[key];
            foreach (var (good, store) in town.Stores)
            {
                var full = port.Stores[good] / store.Usual;

                // A town with full stores works less, and one that runs short learns to do without.
                var baseMakes = store.Makes + (good == Good.Sugar ? port.SugarBonus : 0);
                var made = baseMakes * Math.Clamp(2.2 - full, 0, 1.3);
                // When stores run out households ration what is left.
                var used = store.Uses * Math.Min(full, 1.4)
                    * (good is Good.Cocoa or Good.Luxuries ? port.Wealth / town.Purse : (double)port.Population / town.Population);
                port.Stores[good] = Math.Max(0, port.Stores[good] + made - used);
            }

            port.Purse += (port.Wealth - port.Purse) / trade.PurseDays;
            port.Men += (town.Men - port.Men) / trade.MenDays;
        }
    }

    private bool AtWar(string key) => AtWar(RulerOf(key));

    private bool AtWar(Nation ruler)
    {
        foreach (var pact in State.Pacts)
            if (pact.War && (pact.A == ruler || pact.B == ruler)) return true;
        return false;
    }

    /// <summary>What a ton costs with this much in store.</summary>
    public double PriceAt(string port, Good good, double stock)
    {
        var town = Rules.Data.Towns[port];
        var market = State.Ports[port];
        return PriceAt(market, market.Ruler ?? town.Nation, good, town.Stores[good].Usual, stock);
    }

    private double PriceAt(Port market, Nation ruler, Good good, double usual, double stock)
    {
        var trade = Rules.Data.Trade;
        var share = Math.Pow(usual / Math.Max(0.5, stock), trade.Steepness);
        if (market.RaidUntil.GetValueOrDefault(good) > Day) share *= trade.RaidPrice;
        if (market.StormUntil > Day && good == Good.Provisions) share *= trade.StormPrice;
        if (good == Good.Munitions && AtWar(ruler)) share *= trade.WarPrice;
        var duty = market.TreatyUntil > Day ? .96 : 1;
        return Rules.Data.Goods[good].Price * Math.Clamp(share, trade.Lowest, trade.Highest) * duty;
    }

    // Filling the sea

    private void FillTheSea()
    {
        foreach (var (nation, count) in Rules.Data.Traffic.Merchants)
            for (var i = 0; i < count; i++) Launch(nation, Trade.Merchant, first: true);
        foreach (var (nation, count) in Rules.Data.Traffic.Warships)
            for (var i = 0; i < count; i++) Launch(nation, nation == Nation.Pirates ? Trade.Pirate : Trade.Warship, first: true);
    }

    private string[] Homes(Nation nation) => [.. ActivePorts.Where(key => RulerOf(key) == nation)];

    /// <summary>The opening fleet includes laden ships due in from Europe. Replacements also sail in from abroad.</summary>
    private void Launch(Nation nation, Trade trade, bool first)
    {
        var kind = PickKind(trade, nation);
        var tempers = Rules.Temperaments.Where(t => t.Value.Trades.Contains(trade)).Select(t => t.Key).ToArray();
        var temper = Pick(tempers);
        var shipClass = Rules.Ships[kind];
        double Aboard(double most) => most * luck.Range(Rules.Temperaments[temper].Manned, 1);
        var home = Pick(Homes(nation));
        var from = nation == Nation.Pirates || first && (trade != Trade.Merchant || !luck.Chance(0.32))
            ? home : Pick([.. Rules.Chart.Map.Passages.Keys]);
        var vessel = new Vessel
        {
            Id = State.NextVessel++, Name = NewShipName(nation, trade), Kind = kind, Nation = nation, Trade = trade, Temper = temper,
            Wits = Resolve(), From = from, To = from, Way = [], Along = 0, Position = Rules.Chart.Places[from], Cargo = [], Gold = Gold(trade, kind),
            Crew = Math.Max(shipClass.MinCrew, Math.Round(Aboard(FullCrew(trade, shipClass)))), Guns = ServiceGuns(trade, shipClass, Aboard(1)), Hull = 1, Sails = 1,
            SailsOn = Day + (first ? luck.Range(0, 20) : 0), Lying = true, Ship = -1,
        };
        State.Vessels.Add(vessel);
        if (!first && trade == Trade.Pirate) FillRivalBerths(opening: false);
    }

    internal string NewShipName(Nation nation, Trade trade)
    {
        var names = Rules.Data.ShipNames[nation][trade];
        var taken = State.Vessels.Select(v => v.Name)
            .Concat(State.Prizes.Select(p => p.Name))
            .Concat(State.Cruises.Select(c => c.Prize.Name))
            .Concat(State.Hideout.Berths.Select(p => p.Name))
            .Concat(HideoutGuards.Select(p => p.Name))
            .Concat(Rules.Data.Rivals.Cast.Values.Select(r => r.Ship))
            .Concat(Rules.Data.Fugitives.Values.Select(f => f.Ship))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        taken.Add(State.Flagship);
        taken.Add(MendozaShipName);
        var free = names.Where(n => !taken.Contains(n)).ToArray();
        // Keep one draw per launch at the same point in the career's random stream.
        if (free.Length > 0) return Pick(free);
        var root = Pick(names);
        var suffix = State.NextVessel;
        while (taken.Contains($"{root} {suffix}")) suffix++;
        return $"{root} {suffix}";
    }

    /// <summary>How much it takes before a crew is sure that something is wrong.</summary>
    private double Resolve() => -Math.Log(1 - luck.Range(0, 0.98));

    private double FullCrew(Trade trade, ShipClass kind) => kind.Crew * (trade == Trade.Merchant ? Rules.Data.Traffic.MerchantCrew : 1);

    // Ordinary freighters make their money on the cargo deck. A naval or pirate
    // captain devotes much more of the ship to guns, even in the same hull.
    internal static int ServiceGuns(Trade trade, ShipClass kind, double manned)
    {
        var service = trade == Trade.Merchant ? 0.45 : 1;
        return Math.Min(kind.Guns, (int)Math.Ceiling(kind.Guns * service * manned / 2) * 2);
    }

    private double Gold(Trade trade, string kind) => Math.Round(
        Rules.Ships[kind].Price * Rules.Data.Traffic.Treasure.GetValueOrDefault(kind, 1) * (trade == Trade.Merchant ? luck.Range(0.05, 0.3) : luck.Range(0.1, 0.4)));

    private string PickKind(Trade trade, Nation nation)
    {
        var fleet = Rules.Data.Traffic.Fleets[trade][nation];
        var roll = luck.NextDouble() * fleet.Values.Sum();
        foreach (var (kind, share) in fleet)
            if ((roll -= share) < 0) return kind;
        return fleet.Keys.Last();
    }

    private T Pick<T>(IReadOnlyList<T> from) => from[Math.Min(from.Count - 1, (int)(luck.NextDouble() * from.Count))];

    private void TendTraffic()
    {
        foreach (var due in State.Replacements.Where(r => r.Day <= Day).ToArray())
        {
            State.Replacements.Remove(due);
            Launch(due.Nation, due.Trade, first: false);
        }

        TendSilverConvoy();
        var summer = Passage.HurricaneSeason(Date);
        foreach (var ship in State.Vessels)
        {
            if (ship.Lying || ship.Id == State.Consort?.Vessel) continue;
            // Only faraway ships use the daily storm roll. Nearby rigging is hit by the actual squall.
            if (ship.Ship < 0 && luck.Chance(summer ? .0024 : .00025))
                ship.Sails *= .8;
        }
        foreach (var vessel in State.Vessels.Where(v => v.Lying && v.Id != State.Consort?.Vessel && v.SailsOn <= Day && !IsSilverConvoyShip(v) && !IsMendozaShip(v) && !Waiting(v) && !Blockaded(v.From) && !RivalStaysInPort(v)).ToArray()) SetOut(vessel);
        MeetAtSea();
    }

    /// <summary>Takes a ship off the sea for good. Another takes her place in time.</summary>
    internal void Lose(Vessel vessel, bool byPlayer = false)
    {
        var index = State.Vessels.IndexOf(vessel);
        if (index < 0) return;
        if (LostFugitive(vessel)) return;
        var mendoza = State.Kidnapping is { } kidnap && kidnap.VesselId == vessel.Id;
        if (IsMendozaShip(vessel)) RescueFromMendoza(vessel, byPlayer, sunk: true);
        var charter = SubscriberShipLost(vessel);
        RivalGone(vessel);
        State.Vessels.RemoveAt(index);
        SilverShipLost(vessel);
        ExpireInterceptionOffer(vessel);
        Missed(vessel);
        Accounted(vessel, byPlayer);
        if (vessel.Ship >= 0) near.Remove(vessel.Ship);
        if (!charter && !mendoza && vessel.Dispatch?.Purpose != Consignment.VillageRaid) State.Replacements.Add(new Replacement(Day + Rules.Data.Traffic.ReplaceDays * luck.Range(0.34, 1), vessel.Nation, vessel.Trade));
    }

    // Voyages

    /// <summary>The bearing a distant ship is sailing on.</summary>
    private static double Heading(Vessel vessel) => CurrentLeg(vessel)?.Bearing ?? 0;

    private static Vec2? CurrentLeg(Vessel vessel)
    {
        var left = vessel.Along;
        for (var i = 1; i < vessel.Way.Length; i++)
        {
            var leg = vessel.Way[i] - vessel.Way[i - 1];
            var length = leg.Length;
            if (left <= length || i == vessel.Way.Length - 1) return leg;
            left -= length;
        }

        return null;
    }

    private static Vec2 Reached(Vessel vessel, out bool there)
    {
        var left = vessel.Along;
        there = false;
        for (var i = 1; i < vessel.Way.Length; i++)
        {
            var leg = vessel.Way[i] - vessel.Way[i - 1];
            var length = leg.Length;
            if (left <= length) return vessel.Way[i - 1] + leg * (left / Math.Max(1e-9, length));
            left -= length;
        }

        there = true;
        return vessel.Way[^1];
    }

    private void SailTraffic(double days)
    {
        var date = Date;
        var held = World.Wind.Held;
        var from = held ? World.Wind.From : Rules.Tuning.Wind.UsualFrom + Passage.TradeShift(date);
        var strength = held ? World.Wind.Strength : 1;
        var count = State.Vessels.Count;
        // Arrival can retire a vessel. Keep the starting order and membership for this pass.
        var vessels = ArrayPool<Vessel>.Shared.Rent(count);
        try
        {
            State.Vessels.CopyTo(vessels);
            foreach (var vessel in vessels.AsSpan(0, count))
            {
                if (vessel.Lying || vessel.Ship >= 0 || vessel.Id == State.Consort?.Vessel) continue;
                // An ambush waits off the port, and a port under blockade takes nobody in.
                if ((vessel.Prey is not null || Blockaded(vessel.To)) && (vessel.Position - Rules.Chart.Places[vessel.To]).Length < Work.Lurk) continue;
                var moveDays = days;
                if (State.SilverConvoy is { } convoy && convoy.DepartAt.TryGetValue(vessel.Id, out var departAt) && departAt > Day - days)
                    moveDays = Math.Max(0, Day - departAt);
                if (moveDays <= 0) continue;
                vessel.Along += vessel.Sailing.MetresPerDay(Rules.Chart, Rules.Tuning, Rules.Ships[vessel.Kind],
                    vessel.Position, CurrentLeg(vessel), vessel.Sails, date, from, strength, held) * moveDays;
                MoveVessel(vessel, Reached(vessel, out var there));
                if (there) Arrive(vessel);
            }
        }
        finally
        {
            vessels.AsSpan(0, count).Clear();
            ArrayPool<Vessel>.Shared.Return(vessels);
        }
    }

    private void Arrive(Vessel vessel)
    {
        if (ArrivedFugitive(vessel)) return;
        if (ArrivedMendoza(vessel)) return;
        vessel.Passenger = null;
        ExpireInterceptionOffer(vessel);
        if (vessel.Ship >= 0)
        {
            var ship = World.Find(vessel.Ship)!;
            (vessel.Hull, vessel.Sails, vessel.Crew, vessel.Guns) = (ship.Hull, ship.Sails, ship.Crew, ship.Guns);
            World.Remove(ship);
            near.Remove(ship.Id);
            vessel.Ship = -1;
        }

        var traffic = Rules.Data.Traffic;
        var seen = AtSea && (vessel.Position - Player.Position).Length < Sight;
        var launchPort = vessel.From;
        (vessel.From, vessel.Lying, vessel.Way, vessel.Along, vessel.SailedOn) = (vessel.To, true, [], 0, null);
        (vessel.Harried, vessel.Spared) = (false, false);
        if (vessel.MinorHavenCall is { } minorMark)
        {
            vessel.Position = Rules.Chart.Aim(minorMark);
            vessel.Lying = true;
            vessel.Way = [];
            vessel.Along = 0;
            vessel.SailsOn = Day + 5;
            return;
        }

        var landfall = Rules.Chart.Aim(VoyageEnd(vessel));
        vessel.Position = landfall;
        // A frightened ship can run to shelter before reaching her orders' destination.
        // Pay and military stores stay aboard for the second leg, even if partly looted.
        var specialHostile = vessel.Dispatch?.Purpose is Consignment.PirateRaid or Consignment.Invasion or Consignment.ColonialExpedition or Consignment.VillageRaid;
        var reliefInTransit = IsPort(vessel.To) && vessel.Dispatch is { Purpose: Consignment.Supplies } relief && relief.Destination != vessel.To;
        if (IsPort(vessel.To))
        {
            var port = State.Ports[vessel.To];
            Deliver(vessel, port);
            GotIn(vessel);
            if (!specialHostile)
            {
                var smuggler = vessel.Dispatch?.Purpose == Consignment.Smuggler;
                var marketTown = Rules.Data.Towns[vessel.To];
                List<string> landed = [];
                foreach (var (good, tons) in vessel.Cargo)
                {
                    if (reliefInTransit && good is Good.Provisions or Good.Munitions) continue;
                    var unload = smuggler ? Math.Min(tons, Math.Max(0, marketTown.Stores[good].Usual * 5 - port.Stores[good])) : tons;
                    if (unload < 0.5) continue;
                    var before = seen ? PriceAt(vessel.To, good, port.Stores[good]) : 0;
                    port.Stores[good] += unload;
                    port.Landings[good] = new Landing(Day, vessel.Name, Math.Round(unload));
                    if (seen) landed.Add($"{unload:0} tons of {Rules.Data.Goods[good].Name.ToLowerInvariant()} ({before:0} to {PriceAt(vessel.To, good, port.Stores[good]):0} pesos a ton)");
                }

                if (seen && landed.Count > 0) Note(LogKind.Trade, $"The {vessel.Name} unloads at {PlaceName(vessel.To)}: {string.Join(", ", landed)}.");
            }
        }

        if (vessel.Dispatch?.Purpose == Consignment.VillageRaid)
        {
            State.Vessels.Remove(vessel);
            return;
        }
        if (VoyageEnd(vessel) != vessel.To)
        {
            // The small settlement is the real landfall. The nearby port files the report.
            vessel.Dispatch = null;
            vessel.Cargo.Clear();
            var to = Homes(vessel.Nation).Where(h => !Blockaded(h))
                .MinBy(h => (Rules.Chart.Aim(h) - landfall).Length) ?? vessel.To;
            vessel.To = to;
            vessel.Way = Rules.Chart.RouteFrom(landfall, to);
            vessel.Along = 0;
            vessel.SailsOn = Day;
            vessel.Lying = false;
            return;
        }

        // Hostile raiders, repelled invaders, blockade-running smugglers, and foreign expeditions sail straight home rather than lying in an enemy harbour.
        if ((specialHostile || vessel.Dispatch?.Purpose == Consignment.Smuggler) && IsPort(vessel.To) &&
            (vessel.Dispatch?.Purpose == Consignment.PirateRaid || !Welcome(vessel.Nation, vessel.To)))
        {
            vessel.Dispatch = null;
            vessel.Cargo.Clear();
            var refuge = IsActivePort(launchPort) && !Blockaded(launchPort) && launchPort != vessel.From
                ? launchPort
                : Homes(vessel.Nation).Where(h => h != vessel.From && !Blockaded(h))
                    .Concat(Rules.Chart.Map.Passages.Keys)
                    .MinBy(h => (Rules.Chart.Places[h] - vessel.Position).Length);
            if (refuge is not null)
            {
                vessel.To = refuge;
                vessel.SailsOn = Day;
                BeginVoyage(vessel);
                return;
            }
        }

        // A rival has to live on the proceeds of the voyage and pay for repairs.
        if (ArriveRival(vessel))
        {
            vessel.Cargo.Clear();
            vessel.Dispatch = null;
            return;
        }
        // A yard, or whatever lies beyond the map, puts her right again.
        if (reliefInTransit)
        {
            foreach (var good in Goods)
                if (good is not (Good.Provisions or Good.Munitions)) vessel.Cargo.Remove(good);
        }
        else vessel.Cargo.Clear();
        if (vessel.Dispatch is { } mail && mail.Destination == vessel.To || !IsPort(vessel.To)) vessel.Dispatch = null;
        else if (vessel.Dispatch is { Purpose: Consignment.None }) vessel.Dispatch = null;
        var kind = Rules.Ships[vessel.Kind];
        (vessel.Hull, vessel.Sails) = (1, 1);
        vessel.Crew = Math.Max(vessel.Crew, Math.Round(FullCrew(vessel.Trade, kind) * Math.Max(0.5, Rules.Temperaments[vessel.Temper].Manned)));
        vessel.Guns = Math.Max(vessel.Guns, ServiceGuns(vessel.Trade, kind, Rules.Temperaments[vessel.Temper].Manned));
        // Shelter leaves undelivered pay and bullion aboard. Convoy silver unloads abroad.
        var deliveredSilver = vessel.To == FloridaChannel && State.SilverConvoy?.Leg == SilverConvoyLeg.Outbound;
        if (vessel.Dispatch?.Purpose is not (Consignment.Payroll or Consignment.Treasure) && (!IsSilverConvoyShip(vessel) || deliveredSilver))
            vessel.Gold = Gold(vessel.Trade, vessel.Kind);
        vessel.SailsOn = Day + (IsPort(vessel.To) ? traffic.Layover : traffic.Abroad) * luck.Range(0.34, 1);
        // She ran in for shelter with orders still to carry out, or found nobody and wants news.
        if (vessel.Dispatch is not null || Concerning(vessel) is { Kind: Errand.Escort }) vessel.SailsOn = Day + 2;
        else if (vessel.Hunting) SearchAgain(vessel);
        SubscriberShipArrived(vessel);
    }

    /// <param name="to">Where she has been told to go. Otherwise she decides for herself.</param>
    private void SetOut(Vessel vessel, string? to = null, Dispatch? orders = null)
    {
        if (vessel.MinorHavenCall is not null)
        {
            vessel.MinorHavenCall = null;
            vessel.MinorHavenAfter = Day + 90;
            vessel.Way = Rules.Chart.RouteFrom(vessel.Position, vessel.To);
            vessel.Along = 0;
            vessel.Lying = false;
            vessel.SailedOn = Day;
            return;
        }
        vessel.Dispatch = orders ?? vessel.Dispatch;
        to ??= vessel.Dispatch?.Destination ?? (Concerning(vessel) is { Kind: Errand.Escort } promise ? promise.To
            : vessel.Hunting && With(vessel.Nation).Seen is { } seen ? Lair(vessel.Nation, seen.At, vessel.From) : null);
        if (vessel.Trade == Trade.Merchant && vessel.Dispatch?.Purpose != Consignment.Supplies) ChooseCargo(vessel, to);
        else if (to is null) Patrol(vessel);
        else vessel.To = to;
        SealOrders(vessel);
        BeginVoyage(vessel);
        BoardPassenger(vessel);
    }

    private string VoyageEnd(Vessel vessel) =>
        vessel.MinorHavenCall ?? (vessel.Dispatch is { LocalApproach: true, TargetMark: { } mark } mail && vessel.To == mail.Destination
            ? mark : vessel.To);

    private void BeginVoyage(Vessel vessel)
    {
        if (VoyageEnd(vessel) != vessel.To)
        {
            vessel.Way = Rules.Chart.RouteFrom(vessel.Position, VoyageEnd(vessel));
            (vessel.Along, vessel.Position, vessel.Lying, vessel.SailedOn) = (0, vessel.Way[0], false, Day);
            return;
        }
        var start = Rules.Chart.Places[vessel.From];
        vessel.Way = (Rules.Chart.Places[vessel.To] - start).Length < 3000 ? [.. Rules.Chart.Route(vessel.From, vessel.To)] :
            [.. Plot(vessel.From, start, vessel.To, Rules.Ships[vessel.Kind], vessel.Sails, local: false).Way];
        (vessel.Along, vessel.Position, vessel.Lying, vessel.SailedOn) = (0, vessel.Way[0], false, Day);
    }

    /// <summary>Warships and pirates go between their own ports and out to the passages, where the merchants come in.</summary>
    private void Patrol(Vessel vessel)
    {
        if (SetRivalCourse(vessel))
        {
            PlanMinorHavenCall(vessel);
            return;
        }
        if (vessel.PatrolHarbour is { } patrol && Day < vessel.PatrolUntil && IsActivePort(patrol) &&
            RulerOf(patrol) == vessel.Nation && !Blockaded(patrol) && vessel.From != patrol)
        {
            vessel.To = patrol;
            return;
        }
        var homes = Homes(vessel.Nation);
        string[] places = [.. homes, .. homes, .. Rules.Chart.Map.Passages.Keys];
        do vessel.To = Pick(places);
        while (vessel.To == vessel.From);
    }

    // Freight already promised to a destination matters: otherwise every merchant
    // chases the same shortage, and the next ship arrives to find a glutted market.
    private void CountIncomingCargo()
    {
        incomingCargo.Clear();
        foreach (var vessel in State.Vessels)
        {
            if (vessel.Lying || vessel.Id == State.Consort?.Vessel) continue;
            foreach (var (good, tons) in vessel.Cargo)
                CollectionsMarshal.GetValueRefOrAddDefault(incomingCargo, (vessel.To, good), out _) += tons;
        }
    }

    private void ChooseCargo(Vessel vessel, string? ordered = null)
    {
        var hold = Rules.Ships[vessel.Kind].Hold;
        var from = vessel.From;
        var origin = Rules.Chart.Places[from];
        var best = double.NegativeInfinity;
        var local = IsPort(from);
        CountIncomingCargo();
        Span<double> spare = stackalloc double[Goods.Length];
        Span<double> costs = stackalloc double[Goods.Length];
        foreach (var good in Goods)
        {
            var info = Rules.Data.Goods[good];
            var stock = local ? State.Ports[from].Stores[good] : 0;
            spare[(int)good] = local ? Math.Max(0, stock - Rules.Data.Towns[from].Stores[good].Usual * Rules.Data.Traffic.Reserve)
                : info.AbroadCosts > 0 ? hold * .6 : 0;
            costs[(int)good] = local ? PriceAt(from, good, stock) : info.Price * info.AbroadCosts;
        }

        // A quartermaster pays a premium to fill empty warehouses. Price the cargo
        // against the stock expected after the voyage, including other ships under way.
        double Pays(string to, TownData? town, Port? port, Good good, double more)
        {
            if (town is null || port is null) return Rules.Data.Goods[good].Price * Rules.Data.Goods[good].AbroadPays;
            var store = town.Stores[good];
            var expected = port.Stores[good] + incomingCargo.GetValueOrDefault((to, good)) + more;
            var daily = Math.Max(0, store.Uses - store.Makes);
            var need = Math.Max(0, 1 - expected / (store.Usual * .62));
            return PriceAt(port, port.Ruler ?? town.Nation, good, store.Usual,
                Math.Max(store.Usual * .1, expected - daily * 60)) + 440 * need * need;
        }

        if (ordered is not null) vessel.To = ordered;
        else foreach (var (to, position) in Rules.Chart.Places)
        {
            if (to == from || IsPort(to) && !IsActivePort(to)) continue;
            var town = Rules.Data.Towns.GetValueOrDefault(to);
            var port = town is null ? null : State.Ports[to];
            if (port is null ? !local : !Welcome(vessel.Nation, town!, port)) continue;
            var gain = 0.0;
            foreach (var good in Goods)
            {
                var tons = Math.Min(hold, spare[(int)good]);
                if (tons < 1) continue;
                var margin = Pays(to, town, port, good, Math.Min(tons, 8)) - costs[(int)good] * 1.1;
                if (margin > 0) gain += margin * Math.Min(tons, hold * .35);
            }
            // A distance estimate shortlists the route. Only the winner needs a full manifest.
            var score = (gain + (port is not null ? 120 : 2850)) / (4000 + (position - origin).Length) * luck.Range(.65, 1.35) * HistoricalTradeWeight(to);
            if (score > best) (best, vessel.To) = (score, to);
        }

        var destination = Rules.Data.Towns.GetValueOrDefault(vessel.To);
        var market = destination is null ? null : State.Ports[vessel.To];
        var part = Math.Max(1, Math.Round(hold / 14.0));
        for (var room = (double)hold; room >= 1;)
        {
            var (choice, profit, take) = (Good.Provisions, 0.0, 0.0);
            foreach (var good in Goods)
            {
                var loaded = vessel.Cargo.GetValueOrDefault(good);
                var tons = Math.Floor(Math.Min(Math.Min(room, part), spare[(int)good] - loaded));
                if (tons < 1) continue;
                var margin = Pays(vessel.To, destination, market, good, loaded + tons) - costs[(int)good] * 1.1;
                if (margin > profit) (choice, profit, take) = (good, margin, tons);
            }

            if (take == 0) break;
            vessel.Cargo[choice] = vessel.Cargo.GetValueOrDefault(choice) + take;
            if (local) State.Ports[from].Stores[choice] -= take;
            room -= take;
        }
    }

    private bool Welcome(Nation nation, string port) => IsActivePort(port) && Welcome(nation, Rules.Data.Towns[port], State.Ports[port]);

    private bool Welcome(Nation nation, TownData town, Port port) =>
        town.Haven || !AtWar(port.Ruler ?? town.Nation, nation) || port.TreatyUntil > Day;

    // Meetings far from the player

    private void MeetAtSea()
    {
        var traffic = Rules.Data.Traffic;
        foreach (var hunter in State.Vessels.Where(v => v.Trade != Trade.Merchant && v is { Lying: false, Ship: < 0 } && v.Id != State.Consort?.Vessel && !IsMendozaShip(v)).ToArray())
        {
            if (!State.Vessels.Contains(hunter)) continue;
            if (hunter.Prey is { } wanted)
            {
                // An ambush that you weren't there to break up.
                if (State.Vessels.Find(v => v.Id == wanted) is { Lying: false, Ship: < 0 } quarry && (quarry.Position - hunter.Position).Length < Work.Pounce && luck.Chance(0.5))
                {
                    if (RouteGuarded(quarry, hunter)) continue;
                    if (luck.Chance(0.75)) Taken(hunter, quarry);
                    else hunter.Prey = null;
                }

                continue;
            }

            Vessel? prey = null;
            var best = double.PositiveInfinity;
            foreach (var vessel in State.Vessels)
            {
                if (vessel == hunter || vessel.Lying || vessel.Ship >= 0 || (vessel.Position - hunter.Position).Length >= traffic.MeetRange
                    || !RivalMayAttack(hunter, vessel) || vessel.Id == State.Consort?.Vessel || IsMendozaShip(vessel)) continue;
                var priority = RivalPrizePriority(hunter, vessel);
                if (prey is null || priority.CompareTo(best) < 0) (prey, best) = (vessel, priority);
            }
            if (prey is null || !luck.Chance(traffic.MeetChance) || RouteGuarded(prey, hunter)) continue;

            double Might(Vessel v) => (v.Crew * 0.5 + v.Guns * 3) * v.Hull * (v.Trade == Trade.Merchant ? 0.55 : 1) * RivalBattleFactor(v);
            var chance = Odds.FromRatio(Might(hunter) / Might(prey));
            if (TryRivalIntimidation(hunter, prey, chance)) continue;
            if (luck.Chance(chance * 0.6)) Taken(hunter, prey);
            else if (prey.Trade != Trade.Merchant && luck.Chance((1 - chance) * 0.6)) Taken(prey, hunter);
            else foreach (var hurt in (Vessel[])[hunter, prey]) (hurt.Hull, hurt.Sails) = (hurt.Hull * luck.Range(0.7, 1), hurt.Sails * luck.Range(0.7, 1));
        }
    }

    private void Taken(Vessel by, Vessel prey)
    {
        RivalTaken(by, prey);
        Strand(prey);
        Lose(prey);
        by.Prey = null;
        by.Gold += prey.Gold;
        by.Hull = Math.Max(0.4, by.Hull * luck.Range(0.7, 1));
        by.Crew = Math.Max(Rules.Ships[by.Kind].MinCrew, Math.Round(by.Crew * luck.Range(0.75, 1)));

        // What she carried goes home with whoever took her.
        var room = Rules.Ships[by.Kind].Hold - by.Laden;
        foreach (var (good, tons) in prey.Cargo)
        {
            var kept = Math.Min(room, Math.Floor(tons * 0.7));
            if (kept < 1) continue;
            by.Cargo[good] = by.Cargo.GetValueOrDefault(good) + kept;
            room -= kept;
        }

        if ((prey.Position - Player.Position).Length < 1600)
            Note(LogKind.Sea, $"Gunfire near {Nearest(prey.Position)}. The {Adjective(by.Nation)} {by.Name} has taken the {prey.Name}{(prey.Laden > 5 ? ", cargo and all" : "")}.");
    }
}
