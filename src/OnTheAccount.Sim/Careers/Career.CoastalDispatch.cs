namespace OnTheAccount.Sim;

public sealed partial class Career
{
    public const int VillageRaidCost = 160;
    public const int RaidSortieLimit = 2;

    public string? CannotCommissionVillageRaid(Settlement village, string target)
    {
        if (VisitingSettlement != village || village.Kind != SettlementKind.Village)
            return "Speak to the chief in their village.";
        if (!HavenRaidTargets(Rules.Chart.Aim(village.Mark)).Contains(target))
            return "The war party can only reach the nearby crown towns.";
        if (Day < village.RaidCooldownUntil || HasActiveDispatch(Consignment.VillageRaid, target))
            return "The chief already has a war party abroad or is still mustering.";
        if (State.Vessels.Count(v => v.Dispatch?.Purpose == Consignment.VillageRaid) >= RaidSortieLimit)
            return "Two chiefs already have war parties at sea.";
        return Purse < VillageRaidCost ? $"Outfitting the canoes costs {VillageRaidCost} pesos." : null;
    }

    public Reply CommissionVillageRaid(Settlement village, string target)
    {
        if (CannotCommissionVillageRaid(village, target) is { } reason) return Reply.No(reason);
        var berth = NearestHarbourTo(village.Mark);
        const string kind = "war_canoe";
        var canoe = Rules.Ships[kind];
        var id = State.NextVessel++;
        var name = $"{village.Name} war party {id}";
        var ship = new Vessel
        {
            Id = id, Name = name, Nation = Nation.Pirates, Trade = Trade.Pirate, Kind = kind,
            Temper = Rules.Temperaments.First(t => t.Value.Trades.Contains(Trade.Pirate)).Key,
            Wits = 1, From = berth, To = target, Position = Rules.Chart.Aim(village.Mark),
            Cargo = [], Gold = 0, Crew = canoe.Crew, Guns = canoe.Guns / 2, Hull = 1, Sails = 1,
            Lying = false, Ship = -1, SailsOn = Day, Along = 0,
            Way = Rules.Chart.RouteFrom(Rules.Chart.Aim(village.Mark), target),
            Dispatch = new Dispatch(target, Consignment.VillageRaid, null, Recipient: RulerOf(target), SourceMark: village.Mark)
        };
        State.Vessels.Add(ship);
        Spend(VillageRaidCost);
        village.RaidCooldownUntil = Day + 60;
        var text = $"{name} sails from the landing at {village.Name} against {PlaceName(target)}. Look for a war canoe in the offing.";
        Note(LogKind.Sea, text);
        return Reply.Yes(text);
    }

    public IEnumerable<string> SettlementReinforcementTargets(Settlement settlement) =>
        settlement.Kind == SettlementKind.European && IsCrown(settlement.Nation)
            ? Homes(settlement.Nation).Where(p => State.Ports[p].Garrison < 120 && !Blockaded(p) &&
                !HasActiveDispatch(Consignment.Reinforcement, p)).OrderBy(p => State.Ports[p].Garrison).Take(2)
            : [];

    public Reply DispatchReinforcement(Settlement settlement, string destination)
    {
        const int cost = 180;
        if (VisitingSettlement != settlement || !SettlementReinforcementTargets(settlement).Contains(destination))
            return Reply.No("That port cannot receive a reinforcement from this mayor.");
        if (Purse < cost) return Reply.No($"The passage costs {cost} pesos.");
        var from = Homes(settlement.Nation).Where(p => p != destination && !Blockaded(p))
            .MinBy(p => (Rules.Chart.Aim(p) - Rules.Chart.Aim(settlement.Mark)).Length);
        if (from is null) return Reply.No("There is no other open naval station.");
        var ship = TryLaunchCivicVessel(settlement.Nation, Trade.Warship, from, destination, Consignment.Reinforcement, sourceMark: settlement.Mark);
        if (ship is null) return Reply.No("There is no idle warship ready to sail.");
        Spend(cost);
        var text = $"{ship.Name}, a {Rules.Ships[ship.Kind].Name}, sailed from {PlaceName(ship.From)} to reinforce {PlaceName(destination)}.";
        Note(LogKind.Nation, text);
        return Reply.Yes(text);
    }
}
