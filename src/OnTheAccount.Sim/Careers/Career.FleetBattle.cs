namespace OnTheAccount.Sim;

/// <summary>Standing orders for a prize commanded by an officer.</summary>
public enum FleetOrder { Attack, Screen, Board, Withdraw }

public sealed partial class Prize
{
    public FleetOrder Order { get; set; } = FleetOrder.Screen;

    /// <summary>Opponent selected for the current engagement, or null to choose one.</summary>
    public int? Target { get; set; }

    /// <summary>Hands still aboard. Older saves carried the minimum crew.</summary>
    public double? Crew { get; set; }
}

public sealed partial class Career
{
    public const double TowTriggerRange = 70;
    public const double BattleTowTriggerRange = 350;
    public const double UsefulPrizeRange = 180;

    /// <summary>Trailing prize that has fallen beyond useful range while sailing outside combat.</summary>
    public Prize? StragglingPrize => !AtSea || World.Engagement is not null ? null : State.Prizes
        .Where(p => p.Ship >= 0 && World.Find(p.Ship) is { Fate: Fate.Afloat } s && (s.Position - Player.Position).Length > UsefulPrizeRange)
        .MaxBy(p => (World.Find(p.Ship)!.Position - Player.Position).Length);

    public string? StragglerCue => StragglingPrize is { } prize && World.Find(prize.Ship) is { } ship
        ? $"The {prize.Name} is lagging {(ship.Position - Player.Position).Length:0} m astern · slow down while she closes"
        : null;

    public double PrizeCrew(Prize prize) =>
        (prize.Ship >= 0 ? World.Find(prize.Ship)?.Crew : null) ?? prize.Crew ?? Rules.Ships[prize.Kind].MinCrew;

    public string? CannotOrder(Prize prize, FleetOrder order, Ship? target = null)
    {
        if (!State.Prizes.Contains(prize)) return "She isn't sailing with you.";
        if (Skipper(prize) is null) return "Give her an officer to take command first.";
        if (PrizeCrew(prize) < 1 || prize.Ship >= 0 && World.Find(prize.Ship)?.Fate != Fate.Afloat)
            return "She has no hands left to carry out an order.";
        if (!Enum.IsDefined(order)) return "That isn't a fleet order.";
        if (target is null) return null;
        if (target.IsBattery && order == FleetOrder.Board) return "A battery has no deck to board. Use Attack with round shot.";
        if (order is not (FleetOrder.Attack or FleetOrder.Board))
            return "Only attack and board take a chosen target.";
        return World.Engagement?.Opponents.Contains(target) == true && ValidFleetTarget(target, order)
            ? null : "That ship isn't in reach of the fleet's orders.";
    }

    public Reply OrderPrize(Prize prize, FleetOrder order, Ship? target = null)
    {
        if (CannotOrder(prize, order, target) is { } why) return Reply.No(why);
        if (prize.Order == order && prize.Target == target?.Id) return Reply.Yes(PrizeOrder(prize));

        var captain = FindCaptain(prize.Ship);
        if (captain is not null && World.Engagement is { } fight && fight.Allies.Contains(captain.Ship))
        {
            if (order == FleetOrder.Withdraw)
            {
                var officer = Skipper(prize)!;
                var hesitation = officer.Temperament switch
                {
                    Disposition.Reckless => 7.0,
                    Disposition.Steady => 2.0,
                    _ => 0,
                };
                captain.DelayWithdrawal((int)Math.Ceiling(Math.Max(0, hesitation - (officer.Skill - 1) * 0.5) * World.TicksPerSecond));
            }
            else captain.DelayWithdrawal(0);
        }

        (prize.Order, prize.Target) = (order, target?.Id);
        if (captain is not null && World.Engagement?.Allies.Contains(captain.Ship) == true)
            FollowOrders(prize, captain.Ship, captain.Station);
        return Reply.Yes(PrizeOrder(prize));
    }

    public string PrizeOrder(Prize prize)
    {
        if (Skipper(prize) is null) return "Following astern";
        var captain = FindCaptain(prize.Ship);
        if (World.Engagement is { } fight && captain is not null && !fight.Allies.Contains(captain.Ship) && prize.Order != FleetOrder.Withdraw)
            return $"In reserve · {prize.Order.ToString().ToLowerInvariant()} ordered";
        if (prize.Order == FleetOrder.Withdraw && captain?.HesitatesToWithdraw == true)
            return "Withdraw ordered · captain hesitating";
        if (prize.Order == FleetOrder.Board && captain?.Fleet is { Target: { } target } plan)
        {
            if (MayStorm(target, captain.Ship, plan.Skill, plan.Boarding))
                return $"Board · closing with the {NameOf(target)}";
            return captain.Ship.CanLoad(Shot.Chain) || captain.Ship.CanLoad(Shot.Grape)
                ? $"Board · weakening the {NameOf(target)}"
                : $"Board · waiting for the {NameOf(target)} to weaken (no chain or grape shot)";
        }
        if (prize.Order == FleetOrder.Attack && captain?.Fleet is { Target: { } attacked })
            return $"Attack the {NameOf(attacked)}";
        if (prize.Order is FleetOrder.Attack or FleetOrder.Board && prize.Target is int id && World.Find(id) is { } chosen)
            return $"{prize.Order} the {NameOf(chosen)}";
        return prize.Order switch
        {
            FleetOrder.Attack => "Attack nearest enemy",
            FleetOrder.Board => "Board nearest enemy once weakened",
            FleetOrder.Withdraw => "Withdraw behind the flagship",
            _ => "Screen the flagship",
        };
    }

    private void ResetFleetOrder(Prize prize)
    {
        (prize.Order, prize.Target) = (FleetOrder.Screen, null);
        if (FindCaptain(prize.Ship) is not { } captain) return;
        World.Engagement?.Leave(captain.Ship);
        captain.SetFleet(null);
        captain.DelayWithdrawal(0);
    }

    private void ValidateFleetOrders()
    {
        // An engagement cannot be saved. Targets belong only to the engagement that issued the order.
        var all = State.Prizes.Concat(State.Cruises.Select(c => c.Prize));
        foreach (var prize in all)
        {
            if (!Enum.IsDefined(prize.Order))
                throw new InvalidDataException("A prize has an invalid order.");
            prize.Target = null;
            if (Skipper(prize) is null) prize.Order = FleetOrder.Screen;
        }
    }

    private static bool ValidFleetTarget(Ship target, FleetOrder order) =>
        (target.Fate == Fate.Afloat || order == FleetOrder.Board && target.Fate == Fate.Struck)
        && !(target.IsBattery && order == FleetOrder.Board);

    private Ship? FleetTarget(Prize prize, Ship ship, FleetOrder order, Engagement fight, int skill, double boarding)
    {
        if (order is FleetOrder.Screen or FleetOrder.Withdraw)
            return fight.Opponents.Where(s => s.Fate == Fate.Afloat).MinBy(s => (s.Position - Player.Position).Length);
        if (prize.Target is int id)
        {
            var chosen = fight.Opponents.FirstOrDefault(s => s.Id == id);
            if (chosen is not null && ValidFleetTarget(chosen, order)) return chosen;
            prize.Target = null;
        }

        var candidates = fight.Opponents.Where(s => ValidFleetTarget(s, order));
        if (order == FleetOrder.Board && candidates.Where(s => MayStorm(s, ship, skill, boarding)).MinBy(s => (s.Position - ship.Position).Length) is { } ready)
            return ready;
        return candidates.MinBy(s => (s.Position - ship.Position).Length);
    }

    private void JoinFleet(Engagement fight)
    {
        if (World.Engagement != fight) return;
        foreach (var prize in State.Prizes)
        {
            if (fight.Allies.Count >= Engagement.MostAllies) return;
            if (prize.Order == FleetOrder.Withdraw || Skipper(prize) is not { } officer || World.Find(prize.Ship) is not { Fate: Fate.Afloat, Crew: >= 1 } ship
                || fight.Allies.Contains(ship) || fight.Opponents.Contains(ship) || (ship.Position - Player.Position).Length > Rules.Data.Meeting.HelpRange * World.Clearness)
                continue;

            var target = FleetTarget(prize, ship, prize.Order, fight, officer.Skill, BoardingFactorFor(prize));
            if (target is null) continue;
            var captain = FindCaptain(ship.Id) ?? throw new InvalidOperationException("A prize has no captain.");
            World.Join(captain, target);
            FollowOrders(prize, ship, ship.Position);
            Note(LogKind.Battle, $"{officer.Name} brings the {prize.Name} into the fight.");
        }
    }

    private void EndFleetBattle(Engagement fight)
    {
        foreach (var prize in State.Prizes)
        {
            prize.Target = null;
            if (World.Find(prize.Ship) is { } ship && fight.Allies.Contains(ship))
                prize.Crew = ship.Crew;
        }
    }

    private void FollowOrders(Prize prize, Ship follower, Vec2 station)
    {
        if (FindCaptain(follower.Id) is not { } captain) return;
        captain.Station = station;

        if (World.Engagement is { } fight && fight.Allies.Contains(follower))
        {
            if (Skipper(prize) is { } officer && follower.Crew >= 1)
            {
                if (captain.HesitatesToWithdraw && captain.Fleet is not null) return;
                var order = prize.Order;
                var skill = Math.Clamp(officer.Skill, 1, 3);
                var boarding = BoardingFactorFor(prize);
                var target = FleetTarget(prize, follower, order, fight, skill, boarding);
                var stationIndex = 0;
                while (fight.Allies[stationIndex] != follower) stationIndex++;
                captain.SetFleet(new FleetManeuver(order, target, officer.Temperament, skill, stationIndex, boarding));
                return;
            }
            ResetFleetOrder(prize);
        }

        if (World.Engagement is { } underway && prize.Order == FleetOrder.Withdraw)
        {
            var enemy = underway.Opponents.Where(s => s.Fate == Fate.Afloat).MinBy(s => (s.Position - Player.Position).Length);
            captain.Station = Captain.WithdrawalStation(Player, enemy, Math.Max(0, State.Prizes.IndexOf(prize)));
            return;
        }

        var lag = (station - follower.Position).Length - (World.Engagement is null ? TowTriggerRange : BattleTowTriggerRange);
        if (lag > 0) follower.Tow(station, lag * World.TickSeconds * World.Flow);
    }

    // Boarding an afloat target needs both a damaged ship and an advantage in men. A struck ship can be secured.
    internal static bool MayStorm(Ship target, Ship by, int skill, double boarding) => !target.IsBattery && (target.Fate == Fate.Struck
        || target.Fate == Fate.Afloat && (target.Sails <= 0.55 || target.Hull <= 0.55 || target.CrewShare <= 0.5)
        && by.FightingCrew * boarding * (1 + (skill - 1) * 0.15) >= target.FightingCrew * 1.2);

    private bool FleetContact(Ship one, Ship other) => StormFrom(one, other) || StormFrom(other, one);

    private bool StormFrom(Ship by, Ship target)
    {
        if (Player.Fate != Fate.Afloat || World.Engagement is not { } fight || by.Fate != Fate.Afloat || VesselOf(target) is null
            || !fight.Allies.Contains(by) || !fight.Opponents.Contains(target)
            || (target.Position - Player.Position).Length > Rules.Data.Meeting.HelpRange * World.Clearness
            || PrizeOf(by) is not { } prize || Skipper(prize) is not { } officer
            || FindCaptain(by.Id)?.Fleet is not { Order: FleetOrder.Board } orders
            || by.Crew < 1 || orders.Target != target || !MayStorm(target, by, orders.Skill, orders.Boarding))
            return false;

        if (target.Fate != Fate.Struck)
        {
            var dead = Math.Min(Math.Max(0, by.FightingCrew - 1), Math.Ceiling(target.FightingCrew * (0.29 - orders.Skill * 0.04)));
            var defending = Math.Ceiling((by.FightingCrew - dead) * 0.17);
            by.Fit(crew: by.Crew - dead);
            target.Fit(crew: Math.Max(1, target.Crew - defending));
            Mourn(dead);
            if (dead > 0) Note(LogKind.Battle, $"The {prize.Name} lost {dead:0} men going aboard.");
        }
        Note(LogKind.Battle, $"{officer.Name} takes the {NameOf(target)} alongside the {prize.Name}.");
        Take(target);
        return true;
    }
}
