namespace OnTheAccount.Sim;

public sealed partial class Career
{
    // A version-one career has only the Windward Passage. Keep the captain, her holdings
    // and the local traffic, and put ships on the new stations once, at the time of loading.
    private void ExpandChart()
    {
        string[] old = ["portRoyal", "santiago", "baracoa", "petitGoave", "portDePaix", "tortuga"];
        Good[] staples = [Good.Provisions, Good.Sugar, Good.Tobacco, Good.Cloth, Good.Luxuries];
        if (!old.ToHashSet().SetEquals(State.Ports.Keys) ||
            !staples.ToHashSet().SetEquals(Company.Cargo.Keys) ||
            State.Ports.Values.Any(p => !staples.ToHashSet().SetEquals(p.Stores.Keys)) ||
            !State.Standing.Keys.ToHashSet().SetEquals([Nation.England, Nation.France, Nation.Spain]))
            throw new InvalidDataException("The old chart is missing towns, goods or nations.");
        if (State.Vessels.Any(v => !Rules.Chart.Places.ContainsKey(v.From) || !Rules.Chart.Places.ContainsKey(v.To) ||
                !Rules.Ships.ContainsKey(v.Kind) || !Rules.Temperaments.ContainsKey(v.Temper) || !v.Lying && v.Way.Length == 0) ||
            State.Replacements.Any(r => !Rules.Data.ShipNames.ContainsKey(r.Nation)))
            throw new InvalidDataException("A ship has no valid captain or route on the old chart.");
        State.Standing.Add(Nation.Netherlands, 0);
        foreach (var good in Goods.Except(staples)) Company.Cargo.Add(good, 0);
        foreach (var (key, town) in Rules.Data.Towns)
        {
            var port = Found(town);
            if (State.Ports.TryGetValue(key, out var original))
            {
                foreach (var (good, tons) in original.Stores) port.Stores[good] = tons;
                (port.Charity, port.Purse, port.Men) = (original.Charity, original.Purse, original.Men);
                foreach (var (good, landing) in original.Landings) port.Landings.Add(good, landing);
            }
            State.Ports[key] = port;
        }

        // The six original harbours have moved. Preserve each ship's offset from
        // the old coast by blending nearby survey points, then sound the new water.
        Vec2[] former = [new(-973.1, 722.1), new(-477.3, -432.9), new(308.4, -767.9),
            new(1159.5, 313.9), new(1078.3, -528.7), new(1227.4, -575.1)];
        Vec2 Transfer(Vec2 at)
        {
            Vec2 change = default;
            var sum = 0.0;
            for (var i = 0; i < old.Length; i++)
            {
                var gap = (former[i] - at).Length;
                var weight = 1 / Math.Max(1, gap * gap);
                change += (Rules.Chart.Places[old[i]] - former[i]) * weight;
                sum += weight;
            }
            return Rules.Chart.Clear(at + change * (1 / sum));
        }
        State.Wake.Clear();
        foreach (var hull in World.Ships) hull.MoveTo(Transfer(hull.Position), hull.Heading, hull.Speed);
        if (State.InPort is { } portKey)
        {
            var berth = Rules.Chart.Map.Harbours[portKey];
            Player.MoveTo(berth.Anchorage(), berth.Seaward, 0);
        }
        foreach (var ship in State.Vessels)
        {
            if (ship.Lying) ship.Position = Rules.Chart.Places[ship.From];
            else
            {
                ship.Position = World.Find(ship.Ship)?.Position ?? Transfer(ship.Position);
                ship.Way = Rules.Chart.RouteFrom(ship.Position, ship.To);
                ship.Along = 0;
            }
        }

        void AddShips(Nation nation, Trade trade, int count)
        {
            count -= State.Vessels.Count(s => s.Nation == nation && s.Trade == trade);
            count -= State.Replacements.Count(s => s.Nation == nation && s.Trade == trade);
            for (var i = 0; i < count; i++) Launch(nation, trade, first: true);
        }
        foreach (var (nation, count) in Rules.Data.Traffic.Merchants) AddShips(nation, Trade.Merchant, count);
        foreach (var (nation, count) in Rules.Data.Traffic.Warships) AddShips(nation, nation == Nation.Pirates ? Trade.Pirate : Trade.Warship, count);
        if (State.InPort is { } here) CallOnContacts(here);
    }
}
