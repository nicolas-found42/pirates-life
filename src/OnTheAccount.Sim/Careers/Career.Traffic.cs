namespace OnTheAccount.Sim;

/// <summary>Merchants, warships and pirates going about their business, and the stores they fill and empty.</summary>
public sealed partial class Career
{
    private TownData Town(string key) => Rules.Data.Towns[key];
    private bool IsPort(string key) => Rules.Data.Towns.ContainsKey(key);

    // Towns

    private void TendTowns()
    {
        var trade = Rules.Data.Trade;
        foreach (var (key, port) in State.Ports)
        {
            foreach (var (good, store) in Town(key).Stores)
            {
                var full = port.Stores[good] / store.Usual;

                // A town with full stores works less, and one that runs short learns to do without.
                var made = store.Makes * Math.Clamp(2.2 - full, 0, 1.3);
                var used = store.Uses * Math.Clamp(0.25 + 0.75 * full, 0.25, 1.4);
                port.Stores[good] = Math.Max(0, port.Stores[good] + made - used);
            }

            port.Purse += (Town(key).Purse - port.Purse) / trade.PurseDays;
            port.Men += (Town(key).Men - port.Men) / trade.MenDays;
        }
    }

    /// <summary>What a ton costs with this much in store.</summary>
    public double PriceAt(string port, Good good, double stock)
    {
        var trade = Rules.Data.Trade;
        var share = Math.Pow(Town(port).Stores[good].Usual / Math.Max(0.5, stock), trade.Steepness);
        return Rules.Data.Goods[good].Price * Math.Clamp(share, trade.Lowest, trade.Highest);
    }

    // Filling the sea

    private void FillTheSea()
    {
        foreach (var (nation, count) in Rules.Data.Traffic.Merchants)
            for (var i = 0; i < count; i++) Launch(nation, Trade.Merchant, first: true);
        foreach (var (nation, count) in Rules.Data.Traffic.Warships)
            for (var i = 0; i < count; i++) Launch(nation, nation == Nation.Pirates ? Trade.Pirate : Trade.Warship, first: true);
    }

    private string[] Homes(Nation nation) => [.. Rules.Data.Towns.Where(t => t.Value.Nation == nation).Select(t => t.Key)];

    /// <summary>A new ship. The first ones start out in port, and later ones come in from beyond the map.</summary>
    private void Launch(Nation nation, Trade trade, bool first)
    {
        var names = Rules.Data.ShipNames[nation];
        var taken = State.Vessels.Select(v => v.Name).Concat(State.Prizes.Select(p => p.Name)).ToHashSet();
        var free = names.Where(n => !taken.Contains(n)).ToArray();
        var kind = PickKind(trade, nation);
        var tempers = Rules.Temperaments.Where(t => t.Value.Trades.Contains(trade)).Select(t => t.Key).ToArray();
        var temper = Pick(tempers);
        var shipClass = Rules.Ships[kind];
        double Aboard(double most) => most * luck.Range(Rules.Temperaments[temper].Manned, 1);
        var home = Pick(Homes(nation));
        var from = first || nation == Nation.Pirates ? home : Pick([.. Rules.Chart.Map.Passages.Keys]);
        var vessel = new Vessel
        {
            Id = State.NextVessel++, Name = free.Length > 0 ? Pick(free) : $"{Pick(names)} {State.NextVessel}", Kind = kind, Nation = nation, Trade = trade, Temper = temper,
            From = from, To = from, Way = [], Along = 0, Position = Rules.Chart.Places[from], Cargo = [], Gold = Gold(trade, kind),
            Crew = Math.Max(shipClass.MinCrew, Math.Round(Aboard(FullCrew(trade, shipClass)))), Guns = (int)Math.Ceiling(Aboard(shipClass.Guns) / 2) * 2, Hull = 1, Sails = 1,
            SailsOn = Day + (first ? luck.Range(0, 20) : 0), Lying = true, Ship = -1,
        };
        State.Vessels.Add(vessel);
    }

    private double FullCrew(Trade trade, ShipClass kind) => kind.Crew * (trade == Trade.Merchant ? Rules.Data.Traffic.MerchantCrew : 1);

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

        foreach (var vessel in State.Vessels.Where(v => v.Lying && v.SailsOn <= Day).ToArray()) SetOut(vessel);
        MeetAtSea();
    }

    /// <summary>Takes a ship off the sea for good. Another takes her place in time.</summary>
    internal void Lose(Vessel vessel)
    {
        if (vessel.Ship >= 0) near.Remove(vessel.Ship);
        State.Vessels.Remove(vessel);
        State.Replacements.Add(new Replacement(Day + Rules.Data.Traffic.ReplaceDays * luck.Range(0.34, 1), vessel.Nation, vessel.Trade));
    }

    // Voyages

    /// <summary>The bearing a distant ship is sailing on.</summary>
    private static double Heading(Vessel vessel)
    {
        var left = vessel.Along;
        for (var i = 1; i < vessel.Way.Length; i++)
        {
            var leg = vessel.Way[i] - vessel.Way[i - 1];
            if (left <= leg.Length || i == vessel.Way.Length - 1) return leg.Bearing;
            left -= leg.Length;
        }

        return 0;
    }

    private static Vec2 Reached(Vessel vessel, out bool there)
    {
        var left = vessel.Along;
        there = false;
        for (var i = 1; i < vessel.Way.Length; i++)
        {
            var leg = vessel.Way[i] - vessel.Way[i - 1];
            if (left <= leg.Length) return vessel.Way[i - 1] + leg * (left / Math.Max(1e-9, leg.Length));
            left -= leg.Length;
        }

        there = true;
        return vessel.Way[^1];
    }

    /// <summary>Metres a day a ship makes good on a bearing, tacking when she has to.</summary>
    private double MadeGood(ShipClass kind, double bearing, double sails)
    {
        var off = Angles.Between(bearing, World.Wind.From);
        var best = 0.0;
        for (var tack = 0; tack <= 50; tack += 10)
        {
            var share = kind.WindShare(Math.Min(180, off + tack)) * Math.Cos(tack * Math.PI / 180);
            best = Math.Max(best, share);
        }

        return kind.Speed * Rules.Tuning.Sailing.TravelSpeed * Rules.Tuning.Clock.TravelSecondsPerDay * Math.Max(0.15, best) * 0.85 * (0.25 + 0.75 * sails);
    }

    private void SailTraffic(double days)
    {
        foreach (var vessel in State.Vessels.ToArray())
        {
            if (vessel.Lying || vessel.Ship >= 0) continue;
            vessel.Along += MadeGood(Rules.Ships[vessel.Kind], Heading(vessel), vessel.Sails) * days;
            vessel.Position = Reached(vessel, out var there);
            if (there) Arrive(vessel);
        }
    }

    private void Arrive(Vessel vessel)
    {
        if (vessel.Ship >= 0)
        {
            var ship = World.Find(vessel.Ship)!;
            (vessel.Hull, vessel.Sails, vessel.Crew, vessel.Guns) = (ship.Hull, ship.Sails, ship.Crew, ship.Guns);
            World.Remove(ship);
            near.Remove(ship.Id);
            vessel.Ship = -1;
        }

        var traffic = Rules.Data.Traffic;
        var seen = AtSea && (vessel.Position - Player.Position).Length < Rules.Weather.Sight * World.Clearness;
        (vessel.From, vessel.Lying, vessel.Way, vessel.Along) = (vessel.To, true, [], 0);
        vessel.Position = Rules.Chart.Places[vessel.To];
        if (IsPort(vessel.To))
        {
            var port = State.Ports[vessel.To];
            List<string> landed = [];
            foreach (var (good, tons) in vessel.Cargo)
            {
                if (tons < 0.5) continue;
                var before = PriceAt(vessel.To, good, port.Stores[good]);
                port.Stores[good] += tons;
                port.Landings[good] = new Landing(Day, vessel.Name, Math.Round(tons));
                landed.Add($"{tons:0} tons of {Rules.Data.Goods[good].Name.ToLowerInvariant()} ({before:0} to {PriceAt(vessel.To, good, port.Stores[good]):0} pesos a ton)");
            }

            if (seen && landed.Count > 0) Note(LogKind.Trade, $"The {vessel.Name} unloads at {PlaceName(vessel.To)}: {string.Join(", ", landed)}.");
        }

        // A yard, or whatever lies beyond the map, puts her right again.
        vessel.Cargo.Clear();
        var kind = Rules.Ships[vessel.Kind];
        (vessel.Hull, vessel.Sails) = (1, 1);
        vessel.Crew = Math.Max(vessel.Crew, Math.Round(FullCrew(vessel.Trade, kind) * Math.Max(0.5, Rules.Temperaments[vessel.Temper].Manned)));
        vessel.Guns = Math.Max(vessel.Guns, (int)Math.Ceiling(kind.Guns * Rules.Temperaments[vessel.Temper].Manned / 2) * 2);
        vessel.Gold = Gold(vessel.Trade, vessel.Kind);
        vessel.SailsOn = Day + (IsPort(vessel.To) ? traffic.Layover : traffic.Abroad) * luck.Range(0.34, 1);
    }

    private void SetOut(Vessel vessel)
    {
        if (vessel.Trade == Trade.Merchant) ChooseCargo(vessel);
        else Patrol(vessel);
        vessel.Way = [.. Rules.Chart.Route(vessel.From, vessel.To)];
        (vessel.Along, vessel.Position, vessel.Lying) = (0, vessel.Way[0], false);
    }

    /// <summary>Warships and pirates go between their own ports and out to the passages, where the merchants come in.</summary>
    private void Patrol(Vessel vessel)
    {
        var homes = Homes(vessel.Nation);
        string[] places = [.. homes, .. homes, .. Rules.Chart.Map.Passages.Keys];
        do vessel.To = Pick(places);
        while (vessel.To == vessel.From);
    }

    /// <summary>
    /// Finds the voyage that pays best for each day it takes, with some luck and hearsay in the judging, and loads
    /// what sells there.
    /// </summary>
    private void ChooseCargo(Vessel vessel)
    {
        var hold = Rules.Ships[vessel.Kind].Hold;
        var (bestScore, bestPlace) = (double.MinValue, "");
        foreach (var to in Rules.Chart.Places.Keys)
        {
            if (to == vessel.From || IsPort(to) && !Welcome(vessel.Nation, to)) continue;
            if (!IsPort(vessel.From) && !IsPort(to)) continue;
            var gain = Load(vessel.From, to, hold, null);
            var way = Rules.Chart.Route(vessel.From, to);
            var days = 12 + way.Zip(way.Skip(1), (a, b) => (b - a).Length / MadeGood(Rules.Ships[vessel.Kind], (b - a).Bearing, 1)).Sum();
            var score = (gain + 150) / days * luck.Range(0.5, 1.5);
            if (score > bestScore) (bestScore, bestPlace) = (score, to);
        }

        vessel.To = bestPlace;
        Load(vessel.From, bestPlace, hold, vessel);
    }

    private bool Welcome(Nation nation, string port) => Town(port).Haven || !Rules.AtWar(Town(port).Nation, nation);

    /// <summary>What a hold full of the best goods would earn between two places. Loads them too when given a ship.</summary>
    private double Load(string from, string to, double hold, Vessel? vessel)
    {
        double Costs(Good good) => IsPort(from) ? PriceAt(from, good, State.Ports[from].Stores[good]) : Rules.Data.Goods[good].Price * Rules.Data.Goods[good].AbroadCosts;
        double Pays(Good good, double more) => IsPort(to) ? PriceAt(to, good, State.Ports[to].Stores[good] + more) : Rules.Data.Goods[good].Price * Rules.Data.Goods[good].AbroadPays;
        double Spare(Good good) => IsPort(from) ? Math.Max(0, State.Ports[from].Stores[good] - Town(from).Stores[good].Usual * Rules.Data.Traffic.Reserve)
            : Rules.Data.Goods[good].AbroadCosts > 0 ? hold * 0.6 : 0;

        // A few tons at a time, always of whatever pays best next, because each ton landed brings its price down.
        var (gain, part) = (0.0, Math.Max(2, Math.Round(hold / 10)));
        var loaded = Goods.ToDictionary(g => g, _ => 0.0);
        while (hold >= part)
        {
            var (best, profit) = (Good.Provisions, 0.0);
            foreach (var good in Goods)
            {
                if (Spare(good) - loaded[good] < part) continue;
                var margin = Pays(good, loaded[good] + part) - Costs(good) * 1.1;
                if (margin > profit) (best, profit) = (good, margin);
            }

            if (profit <= 0) break;
            loaded[best] += part;
            hold -= part;
            gain += part * profit;
        }

        if (vessel is null) return gain;
        foreach (var (good, tons) in loaded.Where(l => l.Value > 0))
        {
            vessel.Cargo[good] = tons;
            if (IsPort(from)) State.Ports[from].Stores[good] -= tons;
        }

        return gain;
    }

    // Meetings far from the player

    private void MeetAtSea()
    {
        var traffic = Rules.Data.Traffic;
        foreach (var hunter in State.Vessels.Where(v => v.Trade != Trade.Merchant && v is { Lying: false, Ship: < 0 }).ToArray())
        {
            if (!State.Vessels.Contains(hunter)) continue;
            var prey = State.Vessels.Where(v => v is { Lying: false, Ship: < 0 } && Rules.AtWar(v.Nation, hunter.Nation) && (v.Position - hunter.Position).Length < traffic.MeetRange)
                .MinBy(v => (v.Position - hunter.Position).Length);
            if (prey is null || !luck.Chance(traffic.MeetChance)) continue;

            static double Might(Vessel v) => (v.Crew * 0.5 + v.Guns * 3) * v.Hull * (v.Trade == Trade.Merchant ? 0.55 : 1);
            var chance = Odds.FromRatio(Might(hunter) / Might(prey));
            if (luck.Chance(chance * 0.6)) Taken(hunter, prey);
            else if (prey.Trade != Trade.Merchant && luck.Chance((1 - chance) * 0.6)) Taken(prey, hunter);
            else foreach (var hurt in (Vessel[])[hunter, prey]) (hurt.Hull, hurt.Sails) = (hurt.Hull * luck.Range(0.7, 1), hurt.Sails * luck.Range(0.7, 1));
        }
    }

    private void Taken(Vessel by, Vessel prey)
    {
        Lose(prey);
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
