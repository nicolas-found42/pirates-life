namespace OnTheAccount.Sim;

public sealed partial class Career
{
    private CruiseTuning CruiseRules => Rules.Data.Cruises;

    public string CruiseBrief(CruiseTask task) => task switch
    {
        CruiseTask.Trade => "Low risk. Carry a merchant's cargo and bring her fee home yourself.",
        CruiseTask.Raid => "High risk. Look for enemy shipping off a port. Seizing plunder angers its owners.",
        CruiseTask.Scout => "Some risk. Bring back fresh prices, news and sightings from another port.",
        CruiseTask.Guard => "Low risk. Run a passage twice and screen nearby merchants from raiders.",
        _ => throw new ArgumentOutOfRangeException(nameof(task)),
    };

    public IEnumerable<string> CruiseDestinations(CruiseTask task)
    {
        if (State.InPort is not { } from || !Enum.IsDefined(task)) return [];
        return State.Ports.Keys
            .Where(key => key != from && task switch
            {
                CruiseTask.Raid => IsCrown(Town(key).Nation) && !Bound(Town(key).Nation),
                CruiseTask.Trade => Refusal(key) is null && FreightForCruise(from, key) is not null,
                CruiseTask.Guard => Refusal(key) is null,
                _ => true,
            })
            .OrderBy(key => Rules.Chart.StillToSail(key, Rules.Chart.Aim(from)));
    }

    public string? CannotDispatch(Prize prize) => State.InPort is null ? "Send her out from a harbour."
        : !State.Prizes.Contains(prize) ? "She isn't sailing with you."
        : Skipper(prize) is null ? "Put an officer in command first."
        : PrizeCrew(prize) < Rules.Ships[prize.Kind].MinCrew ? "She needs more hands."
        : prize.Hull < .35 || prize.Sails < .25 ? "She needs to be sound enough for the crossing."
        : Laden > Hold - Rules.Ships[prize.Kind].Hold + .01 ? "Unload some of your fleet's cargo before she leaves."
        : null;

    public Reply DispatchPrize(Prize prize, CruiseTask task, string destination)
    {
        if (CannotDispatch(prize) is { } why) return Reply.No(why);
        if (!CruiseDestinations(task).Contains(destination)) return Reply.No("There is no such run from this harbour.");
        var origin = State.InPort!;
        var freight = task == CruiseTask.Trade ? FreightForCruise(origin, destination) : null;
        var tons = freight is { } good ? FreightTons(origin, prize, good) : 0;
        if (freight is not null && tons == 0) return Reply.No("The warehouse has no freight ready for this ship.");

        var cruise = new Cruise
        {
            Prize = prize, Task = task, Origin = origin, Destination = destination, Port = destination,
            Position = Rules.Chart.Aim(origin), Phase = CruisePhase.Outbound, ThreatAfter = Day + 2,
            Freight = freight, FreightTons = tons,
        };
        cruise.Way = [.. Rules.Chart.Route(origin, destination)];
        if (freight is { } loaded) State.Ports[origin].Stores[loaded] -= tons;
        State.Prizes.Remove(prize);
        State.Cruises.Add(cruise);
        var captain = Skipper(prize)!.Name;
        var text = $"{captain} takes the {prize.Name} towards {PlaceName(destination)}.";
        Note(LogKind.Sea, text);
        return Reply.Yes(text);
    }

    private Good? FreightForCruise(string from, string to)
    {
        var origin = State.Ports[from];
        var destination = State.Ports[to];
        if (Blockaded(to) || destination.Purse < 10) return null;
        return Goods.Where(g => g != Good.Provisions && origin.Stores[g] >= 2 && origin.Stores[g] >= Town(from).Stores[g].Usual * .45)
            .Select(g => (Good: g, Value: Bid(to, g, destination.Stores[g] + 4) / PriceAt(from, g, origin.Stores[g])))
            .Where(row => row.Value >= .6)
            .OrderByDescending(row => row.Value)
            .Select(row => (Good?)row.Good)
            .FirstOrDefault();
    }

    private int FreightTons(string from, Prize prize, Good good) =>
        (int)Math.Floor(Math.Min(Rules.Ships[prize.Kind].Hold * .65, State.Ports[from].Stores[good] * .22)) is > 0 and var tons ? tons : 1;

    private string ReturnPort(Cruise cruise) => Refusal(cruise.Origin) is null && !Blockaded(cruise.Origin)
        ? cruise.Origin
        : State.Ports.Keys.Where(key => Refusal(key) is null && !Blockaded(key))
            .MinBy(key => Rules.Chart.StillToSail(key, cruise.Position)) ?? cruise.Origin;

    public string? CannotRecall(Cruise cruise) => !State.Cruises.Contains(cruise) ? "That assignment is over."
        : cruise.Phase == CruisePhase.Distress ? "Get alongside and help her first."
        : cruise.Phase is CruisePhase.Homeward or CruisePhase.Waiting ? "She is already coming back."
        : World.Engagement is not null || (CruisePosition(cruise) - Player.Position).Length > CruiseRules.Alongside ? "Get alongside out of battle to give her the orders."
        : null;

    public Reply RecallCruise(Cruise cruise)
    {
        if (CannotRecall(cruise) is { } why) return Reply.No(why);
        TurnCruiseHome(cruise);
        var text = $"The {cruise.Prize.Name} is to put in at {PlaceName(cruise.Port)}.";
        Note(LogKind.Sea, text);
        return Reply.Yes(text);
    }

    public string CruiseLandfall(Cruise cruise) => NearestHarbour(CruisePosition(cruise));

    public Vec2 CruisePosition(Cruise cruise) => World.Find(cruise.Prize.Ship)?.Position ?? cruise.Position;

    public string? CannotAid(Cruise cruise) => !State.Cruises.Contains(cruise) || cruise.Phase != CruisePhase.Distress ? "She isn't in distress."
        : Day >= cruise.RescueBy ? "You are too late to reach her."
        : !AtSea || World.Engagement is not null || (CruisePosition(cruise) - Player.Position).Length > CruiseRules.Alongside ? "Get alongside out of battle to send help."
        : Player.Crew - AidHands(cruise) < Flagship.MinCrew ? $"She needs {AidHands(cruise):0} hands and you can't spare them."
        : null;

    private double AidHands(Cruise cruise) => Math.Max(0, Rules.Ships[cruise.Prize.Kind].MinCrew - PrizeCrew(cruise.Prize));

    public Reply AidCruise(Cruise cruise)
    {
        if (CannotAid(cruise) is { } why) return Reply.No(why);
        var prize = cruise.Prize;
        var hands = AidHands(cruise);
        StowCruise(cruise);
        Player.Fit(crew: Player.Crew - hands);
        prize.Crew = PrizeCrew(prize) + hands;
        prize.Hull = Math.Max(prize.Hull, .38);
        prize.Sails = Math.Max(prize.Sails, .34);
        cruise.ThreatAfter = Day + 10;
        cruise.RescueBy = 0;
        TurnCruiseHome(cruise);
        var help = hands > 0 ? $"You send spare canvas and {hands:0} hands" : "You send spare canvas";
        var text = $"{help} to the {prize.Name}. She can sail again.";
        Note(LogKind.Sea, text);
        return Reply.Yes(text);
    }

    public string? CannotRejoin(Cruise cruise)
    {
        if (!State.Cruises.Contains(cruise) || cruise.Phase is not (CruisePhase.Waiting or CruisePhase.Homeward)) return "She still has other orders.";
        if (State.InPort == cruise.Port && cruise.Phase == CruisePhase.Waiting) return null;
        if (cruise.FreightTons > 0) return "She must put in first to land her remaining freight.";
        return AtSea && World.Engagement is null && cruise.Phase == CruisePhase.Homeward &&
            (CruisePosition(cruise) - Player.Position).Length <= CruiseRules.Alongside ? null : "Meet her at her anchorage or get alongside on her way home.";
    }

    public Reply RejoinCruise(Cruise cruise)
    {
        if (CannotRejoin(cruise) is { } why) return Reply.No(why);
        StowCruise(cruise);
        if (cruise.Freight is { } good && cruise.FreightTons > 0)
            State.Ports[cruise.Port].Stores[good] += cruise.FreightTons;
        if (cruise.MerchantShare > 0) State.Ports[cruise.Origin].Purse += cruise.MerchantShare;
        if (cruise.Letter is { } report) Keep(State.Notebook, report);
        foreach (var sighting in cruise.Sightings) KeepSighting(sighting);
        Company.Chest += cruise.Earnings;
        State.Deeds.Plunder += cruise.Earnings;
        State.Cruises.Remove(cruise);
        State.Prizes.Add(cruise.Prize);
        CountShares();
        var account = CruiseAccount(cruise);
        var note = $"The {cruise.Prize.Name} rejoins you.{(account.Length > 0 ? $" {account}" : "")}";
        Note(LogKind.Sea, note);
        return Reply.Yes(note);
    }

    private void KeepSighting(CruiseSighting sighting)
    {
        var old = State.ScoutSightings.Find(s => s.Vessel == sighting.Vessel);
        if (old is not null && old.Day >= sighting.Day) return;
        if (old is not null) State.ScoutSightings.Remove(old);
        State.ScoutSightings.Add(sighting);
        State.ScoutSightings.RemoveAll(s => s.Day + 90 < Day);
        if (State.ScoutSightings.Count > 18) State.ScoutSightings.RemoveAt(State.ScoutSightings.IndexOf(State.ScoutSightings.MinBy(s => s.Day)!));
        foreach (var mission in State.Missions)
            if (mission is { Kind: Errand.Hunt or Errand.Intercept, State: Progress.Taken } && mission.Vessel == sighting.Vessel && mission.SpotDay < sighting.Day)
                (mission.Spot, mission.SpotDay) = (sighting.Position, sighting.Day);
        Note(LogKind.Sea, $"{sighting.Name} was seen off {Nearest(sighting.Position)}, heading for {PlaceName(sighting.HeadingFor)}.");
    }

    private static string CruiseAccount(Cruise cruise) => cruise.Task switch
    {
        CruiseTask.Scout when cruise.Letter is not null => $"She has fresh news and {cruise.Sightings.Count} sightings for the chart.",
        CruiseTask.Guard when cruise.Finished || cruise.Repelled > 0 => $"She drove off {cruise.Repelled} raiders.",
        CruiseTask.Raid or CruiseTask.Trade when cruise.Earnings > 0 => $"She brings {cruise.Earnings:0} pesos.",
        _ => "",
    };

    public string CruiseReport(Cruise cruise) => cruise.Phase switch
    {
        CruisePhase.Waiting => $"Waiting at {PlaceName(cruise.Port)}. {CruiseAccount(cruise)}".TrimEnd(),
        CruisePhase.Distress => $"Disabled off {Nearest(CruisePosition(cruise))}. {Math.Max(0, Math.Ceiling(cruise.RescueBy - Day)):0} days to reach her.",
        CruisePhase.Working => cruise.Task == CruiseTask.Raid ? $"Looking for prizes off {PlaceName(cruise.Destination)}." : $"Working off {PlaceName(cruise.Destination)}.",
        _ => $"Off {Nearest(CruisePosition(cruise))}, bound for {PlaceName(cruise.Port)}.",
    };

    public Prize? AwayPrize(Ship ship) => State.Cruises.Find(c => c.Prize.Ship == ship.Id)?.Prize;

    private bool TryCruiseSunk(Ship ship)
    {
        if (State.Cruises.Find(c => c.Prize.Ship == ship.Id) is not { } cruise) return false;
        LoseCruise(cruise, $"The {cruise.Prize.Name} goes down off {Nearest(ship.Position)}.", leaveWreck: true);
        return true;
    }

    private void LoseCruise(Cruise cruise, string why, bool leaveWreck = false)
    {
        var prize = cruise.Prize;
        var captain = Skipper(prize);
        var hands = PrizeCrew(prize);
        State.Cruises.Remove(cruise);
        if (!leaveWreck && World.Find(prize.Ship) is { } ship) World.Remove(ship);
        Mourn(hands);
        Note(LogKind.Sea, why);
        if (captain is not null) LoseOfficer(captain, $"lost aboard the {prize.Name}");
    }

    private void ClearOfficerCruise(Officer officer)
    {
        if (State.Cruises.Find(c => c.Prize.Captain == officer.Id) is not { } cruise) return;
        State.Cruises.Remove(cruise);
        if (World.Find(cruise.Prize.Ship) is { } ship) World.Remove(ship);
        Note(LogKind.Sea, $"The {cruise.Prize.Name} is gone with {officer.Name}.");
    }

    private void StowCruises()
    {
        foreach (var cruise in State.Cruises)
            if (cruise.Prize.Ship >= 0) StowCruise(cruise);
    }

    private void StowCruise(Cruise cruise)
    {
        var prize = cruise.Prize;
        if (World.Find(prize.Ship) is { } ship)
        {
            (cruise.Position, prize.Hull, prize.Sails, prize.Guns, prize.Crew) = (ship.Position, ship.Hull, ship.Sails, ship.Guns, ship.Crew);
            World.Remove(ship);
            if (CruiseSailing(cruise)) PlotCruise(cruise, cruise.Port);
        }
        prize.Ship = -1;
    }

    private static bool CruiseSailing(Cruise cruise) => cruise.Phase is CruisePhase.Outbound or CruisePhase.Homeward;

    private void PlotCruise(Cruise cruise, string port)
    {
        cruise.Port = port;
        cruise.Way = Rules.Chart.RouteFrom(cruise.Position, port);
        cruise.Position = cruise.Way[0];
        cruise.Along = 0;
    }

    private void TurnCruiseHome(Cruise cruise)
    {
        StowCruise(cruise);
        cruise.Phase = CruisePhase.Homeward;
        PlotCruise(cruise, ReturnPort(cruise));
    }

    private void SailCruises(double days)
    {
        foreach (var cruise in State.Cruises.ToArray())
        {
            if (cruise.Phase == CruisePhase.Distress)
            {
                if (Day >= cruise.RescueBy) LoseCruise(cruise, $"No help reached the {cruise.Prize.Name}. Her captain and crew are missing.");
                continue;
            }
            if (cruise.Phase == CruisePhase.Waiting)
            {
                if (Refusal(cruise.Port) is not null) TurnCruiseHome(cruise);
                continue;
            }
            if (cruise.Phase == CruisePhase.Working)
            {
                if (cruise.Task == CruiseTask.Raid && Day >= cruise.ThreatAfter) CruiseEncounter(cruise, hunt: true);
                if (cruise.Phase != CruisePhase.Working || Day < cruise.WorkUntil) continue;
                FinishCruise(cruise);
                continue;
            }

            if (Day >= cruise.ThreatAfter) CruiseEncounter(cruise, hunt: false);
            if (!CruiseSailing(cruise) || cruise.Prize.Ship >= 0) continue;
            SailCruise(cruise, days);
        }
    }

    private void SailCruise(Cruise cruise, double days)
    {
        var route = cruise.Way;
        var left = cruise.Along;
        var heading = (route[^1] - cruise.Position).Bearing;
        for (var i = 1; i < route.Length; i++)
        {
            var leg = route[i] - route[i - 1];
            if (left <= leg.Length && leg.Length > .01)
            {
                heading = leg.Bearing;
                break;
            }
            left -= leg.Length;
        }

        var wind = World.Wind;
        var metres = Passage.MetresPerDay(Rules.Chart, Rules.Tuning, Rules.Ships[cruise.Prize.Kind], cruise.Position, heading,
            cruise.Prize.Sails, Date, wind.Held ? wind.From : Rules.Tuning.Wind.UsualFrom + Passage.TradeShift(Date),
            wind.Held ? wind.Strength : 1, wind.Held) * FittingsTravelFactor(cruise.Prize) * days;
        cruise.Along += metres;
        left = cruise.Along;
        for (var i = 1; i < route.Length; i++)
        {
            var leg = route[i] - route[i - 1];
            if (left < leg.Length)
            {
                cruise.Position = route[i - 1] + leg * (left / leg.Length);
                return;
            }
            left -= leg.Length;
        }

        cruise.Position = route[^1];
        ArriveCruise(cruise);
    }

    private void ArriveCruise(Cruise cruise)
    {
        StowCruise(cruise);
        if (cruise.Phase == CruisePhase.Homeward)
        {
            if (Refusal(cruise.Port) is not null || Blockaded(cruise.Port))
            {
                var alternate = ReturnPort(cruise);
                if (alternate != cruise.Port) PlotCruise(cruise, alternate);
                return;
            }
            cruise.Phase = CruisePhase.Waiting;
            cruise.Position = Rules.Chart.Aim(cruise.Port);
            cruise.Way = [];
            cruise.Along = 0;
            var ready = CruiseAccount(cruise);
            Note(LogKind.Sea, $"The {cruise.Prize.Name} waits at {PlaceName(cruise.Port)}.{(ready.Length > 0 ? $" {ready}" : "")}");
            return;
        }

        if (cruise.Task == CruiseTask.Guard)
        {
            FinishCruise(cruise);
            return;
        }
        if (cruise.Task == CruiseTask.Trade && (Refusal(cruise.Port) is not null || Blockaded(cruise.Port)))
        {
            Note(LogKind.Trade, $"The {cruise.Prize.Name} couldn't enter {PlaceName(cruise.Port)}. She keeps the freight aboard.");
            TurnCruiseHome(cruise);
            return;
        }
        cruise.Phase = CruisePhase.Working;
        cruise.Way = [];
        cruise.Along = 0;
        cruise.ThreatAfter = Day;
        cruise.WorkUntil = Day + (cruise.Task == CruiseTask.Raid ? CruiseRules.RaidDays : CruiseRules.AshoreDays);
        if (cruise.Task == CruiseTask.Raid)
        {
            var harbour = Rules.Chart.Map.Harbours[cruise.Port];
            cruise.Position = Rules.Chart.Clear(harbour.Anchorage() + Vec2.FromBearing(harbour.Seaward, 225));
        }
    }

    private void FinishCruise(Cruise cruise)
    {
        switch (cruise.Task)
        {
            case CruiseTask.Trade:
                DeliverCruiseFreight(cruise);
                break;
            case CruiseTask.Scout:
                SurveyCruise(cruise);
                break;
            case CruiseTask.Raid when cruise.Earnings <= 0:
                Note(LogKind.Sea, $"The {cruise.Prize.Name} found no prize she could take off {PlaceName(cruise.Destination)}.");
                break;
        }

        cruise.Finished = true;
        TurnCruiseHome(cruise);
    }

    private void DeliverCruiseFreight(Cruise cruise)
    {
        if (cruise.Freight is not { } good || cruise.FreightTons == 0 || Refusal(cruise.Port) is not null || Blockaded(cruise.Port)) return;
        var port = State.Ports[cruise.Port];
        var (sold, paid) = (0, 0.0);
        while (sold < cruise.FreightTons)
        {
            var price = Bid(cruise.Port, good, port.Stores[good] + 1);
            if (price > port.Purse) break;
            port.Stores[good]++;
            port.Purse -= price;
            sold++;
            paid += price;
        }
        if (sold == 0) return;
        cruise.FreightTons -= sold;
        var fee = Math.Floor(paid * CruiseRules.FreightFee);
        cruise.Earnings += fee;
        cruise.MerchantShare += paid - fee;
        port.Landings[good] = new Landing(Day, cruise.Prize.Name, sold);
        Note(LogKind.Trade, $"The {cruise.Prize.Name} landed {sold} tons of {Rules.Data.Goods[good].Name.ToLowerInvariant()} at {PlaceName(cruise.Port)}.");
    }

    private void SurveyCruise(Cruise cruise)
    {
        cruise.Letter = WriteReport(cruise.Destination, $"The {cruise.Prize.Name}");
        foreach (var vessel in State.Vessels.Where(v => !v.Lying && (v.Position - cruise.Position).Length < 1500)
            .OrderBy(v => (v.Position - cruise.Position).Length).Take(3))
            cruise.Sightings.Add(new CruiseSighting(vessel.Id, vessel.Name, vessel.Nation, vessel.To, vessel.Position, Day));
    }

    private bool ThreatToCruise(Vessel vessel, Cruise cruise) =>
        vessel.Trade != Trade.Merchant && (vessel.Nation == Nation.Pirates ||
            IsCrown(vessel.Nation) && (Hostile(vessel.Nation) || cruise.Task == CruiseTask.Raid && Town(cruise.Destination).Nation == vessel.Nation));

    private void CruiseEncounter(Cruise cruise, bool hunt)
    {
        cruise.ThreatAfter = Day + 1;
        var position = CruisePosition(cruise);
        var range = hunt ? CruiseRules.EncounterRange * 1.5 : CruiseRules.EncounterRange;
        var targetNation = Town(cruise.Destination).Nation;
        var nearby = State.Vessels.Where(v => !v.Lying && v.Id != State.Consort?.Vessel && v.Prey is null && !v.Hunting
            && (v.Position - position).Length < range
            && (World.Engagement is null || v.Ship < 0 || World.Find(v.Ship) is { } ship && !World.Engagement.Opponents.Contains(ship)));
        var enemy = nearby.Where(v => ThreatToCruise(v, cruise)).MinBy(v => (v.Position - position).Length);
        var chance = cruise.Task switch { CruiseTask.Raid => CruiseRules.RaidRisk, CruiseTask.Scout => CruiseRules.ScoutRisk, CruiseTask.Guard => CruiseRules.GuardRisk, _ => CruiseRules.TradeRisk };
        if (enemy is not null && luck.Chance(chance))
        {
            DefendCruise(cruise, enemy);
            if (cruise.Phase == CruisePhase.Distress) return;
        }

        if (!hunt || cruise.Earnings > 0 || Bound(targetNation)) return;
        var prize = nearby.Where(v => v.Trade == Trade.Merchant && v.Nation == targetNation && !Promised(v))
            .MinBy(v => (v.Position - position).Length);
        if (prize is null || !luck.Chance(CruiseRules.RaidChance)) return;
        var ratio = CruiseMight(cruise) / PatrolMight(prize);
        if (!luck.Chance(Odds.FromRatio(ratio)))
        {
            DefendCruise(cruise, prize);
            return;
        }

        cruise.Earnings = Math.Floor(prize.Gold * .6);
        prize.Gold -= cruise.Earnings;
        Offend(prize, Rules.Data.Standing.Attack + Rules.Data.Standing.Capture, $"The {cruise.Prize.Name} raided the {prize.Name}");
        Alarm(prize.Nation, position);
        SpreadFear(Repute.Taken, $"The {cruise.Prize.Name} took a prize");
        State.Deeds.Prizes++;
        Strand(prize);
        Lose(prize, byPlayer: true);
        if (World.Find(prize.Ship) is { } taken) World.Remove(taken);
        HarmCruise(cruise, .1, .12, 0);
        if (cruise.Phase != CruisePhase.Distress) FinishCruise(cruise);
    }

    private static double PatrolMight(Vessel vessel) => Math.Max(1, (.55 * vessel.Crew + 1.8 * vessel.Guns) * vessel.Hull);

    private double CruiseMight(Cruise cruise)
    {
        var prize = cruise.Prize;
        var skill = Skipper(prize)?.Skill ?? 1;
        var live = World.Find(prize.Ship);
        return Math.Max(1, (.55 * PrizeCrew(prize) + (live?.Guns ?? prize.Guns) * 1.8 * Effect(prize.Fittings, Fitting.FinePowder)) * (live?.Hull ?? prize.Hull) * (1 + .15 * skill));
    }

    private bool DefendCruise(Cruise cruise, Vessel attacker)
    {
        var odds = Odds.FromRatio(CruiseMight(cruise) / PatrolMight(attacker));
        var held = luck.Chance(odds);
        HarmCruise(cruise, held ? .08 : .32, held ? .10 : .36, held ? 0 : Math.Ceiling(PrizeCrew(cruise.Prize) * .16));
        HurtAttacker(attacker, held ? .22 : .08);
        var name = cruise.Prize.Name;
        var off = Nearest(CruisePosition(cruise));
        var text = held ? $"The {name} beat off the {attacker.Name} off {off}." : $"The {attacker.Name} caught the {name} off {off}.";
        Note(LogKind.Battle, text);
        return held;
    }

    private void HurtAttacker(Vessel attacker, double harm)
    {
        if (World.Find(attacker.Ship) is { Fate: Fate.Afloat } ship)
        {
            ship.Fit(hull: Math.Max(.12, ship.Hull - harm), sails: Math.Max(.2, ship.Sails - harm));
            attacker.Hull = ship.Hull;
            attacker.Sails = ship.Sails;
        }
        else
        {
            attacker.Hull = Math.Max(.12, attacker.Hull - harm);
            attacker.Sails = Math.Max(.2, attacker.Sails - harm);
        }
    }

    private void HarmCruise(Cruise cruise, double hull, double sails, double hands)
    {
        var ship = World.Find(cruise.Prize.Ship);
        var prize = cruise.Prize;
        prize.Hull = Math.Max(.08, (ship?.Hull ?? prize.Hull) - hull / Effect(prize.Fittings, Fitting.StrongFrames));
        prize.Sails = Math.Max(.04, (ship?.Sails ?? prize.Sails) - sails);
        var before = PrizeCrew(prize);
        var survivors = Math.Max(1, before - hands);
        prize.Crew = survivors;
        ship?.Fit(hull: prize.Hull, sails: prize.Sails, crew: survivors);
        // These encounters emit no gunfire events. A later ship loss counts only the survivors.
        Mourn(before - survivors);
        if (prize.Hull < .23 || prize.Sails < .16 || survivors < Rules.Ships[prize.Kind].MinCrew) CruiseInDistress(cruise);
    }

    private void CruiseInDistress(Cruise cruise)
    {
        if (cruise.Phase == CruisePhase.Distress) return;
        cruise.Phase = CruisePhase.Distress;
        StowCruise(cruise);
        cruise.Way = [];
        cruise.Along = 0;
        cruise.RescueBy = Day + CruiseRules.RescueDays;
        cruise.Earnings = 0;
        cruise.MerchantShare = 0;
        cruise.FreightTons = 0;
        Note(LogKind.Sea, $"The {cruise.Prize.Name} is disabled off {Nearest(cruise.Position)}. Get alongside before {ReportDay(cruise.RescueBy):d MMMM yyyy} to save her.");
    }

    // A guard can break up an encounter only if both ships are within her reach.
    private bool RouteGuarded(Vessel merchant, Vessel attacker)
    {
        if (merchant.Trade != Trade.Merchant) return false;
        var guard = State.Cruises.Find(c => c.Task == CruiseTask.Guard && CruiseSailing(c) && Day >= c.GuardAfter
            && (CruisePosition(c) - merchant.Position).Length < CruiseRules.GuardRange
            && (CruisePosition(c) - attacker.Position).Length < CruiseRules.GuardRange);
        if (guard is null) return false;
        guard.GuardAfter = Day + 3;
        guard.ThreatAfter = Math.Max(guard.ThreatAfter, guard.GuardAfter);
        if (!DefendCruise(guard, attacker) || guard.Phase == CruisePhase.Distress) return false;
        guard.Repelled++;
        if (attacker.Prey == merchant.Id) attacker.Prey = null;
        Note(LogKind.Battle, $"The {guard.Prize.Name} kept the {attacker.Name} away from the {merchant.Name}.");
        return true;
    }

    private void CheckCruises()
    {
        foreach (var cruise in State.Cruises)
        {
            if (cruise.Phase == CruisePhase.Waiting || cruise is { Phase: CruisePhase.Working, Task: not CruiseTask.Raid }) continue;
            var prize = cruise.Prize;
            var traffic = Rules.Data.Traffic;
            if (prize.Ship < 0 && (cruise.Position - Player.Position).Length < traffic.Near)
            {
                var sailing = CruiseSailing(cruise);
                var heading = sailing ? (Rules.Chart.Aim(cruise.Port) - cruise.Position).Bearing : Player.Heading;
                var hull = World.AddShip(Rules.Ships[prize.Kind], cruise.Position, heading, prize.Kind);
                hull.Fit(prize.Hull, prize.Sails, PrizeCrew(prize), prize.Guns);
                var captain = World.AddCaptain(hull, sailing ? Behaviour.Trader : Behaviour.Follower);
                if (sailing) captain.Bound = cruise.Port;
                else captain.Station = cruise.Position;
                prize.Ship = hull.Id;
                EquipPrize(prize, hull);
            }

            if (World.Find(prize.Ship) is not { Fate: not Fate.Sunk } ship) continue;
            if (cruise.Phase != CruisePhase.Distress &&
                (ship.Fate == Fate.Struck || ship.Hull < .23 || ship.Sails < .16 || ship.Crew < Rules.Ships[prize.Kind].MinCrew))
            {
                CruiseInDistress(cruise);
                continue;
            }
            if (CruiseSailing(cruise) && World.Captains.FirstOrDefault(c => c.Ship == ship)?.Finished == true)
            {
                ArriveCruise(cruise);
                continue;
            }
            if ((ship.Position - Player.Position).Length > traffic.Far) StowCruise(cruise);
        }
    }

    private void ValidateCruises()
    {
        var captains = new HashSet<string>();
        foreach (var cruise in State.Cruises)
        {
            var prize = cruise.Prize;
            if (prize.Ship < -1 || prize.Captain is not { } skipper || !captains.Add(skipper) || Skipper(prize) is null
                || !Rules.Ships.ContainsKey(prize.Kind) || !Enum.IsDefined(cruise.Task) || !Enum.IsDefined(cruise.Phase)
                || !IsPort(cruise.Port) || !IsPort(cruise.Origin) || !IsPort(cruise.Destination)
                || CruiseSailing(cruise) && cruise.Way.Length < 2
                || cruise is { FreightTons: < 0 } || cruise.FreightTons > 0 && (cruise.Freight is not { } good || !Enum.IsDefined(good))
                || cruise.Earnings < 0 || cruise.MerchantShare < 0 || cruise.RescueBy < 0 || cruise.Along < 0
                || prize.Ship >= 0 && !World.Captains.Any(c => c.Ship.Id == prize.Ship && c.Ship.Kind == prize.Kind))
                throw new InvalidDataException("An independent prize has an invalid captain, cargo or voyage.");
        }
        if (State.ScoutSightings.Concat(State.Cruises.SelectMany(c => c.Sightings)).Any(s => !Rules.Chart.Places.ContainsKey(s.HeadingFor) || s.Day < 0 || s.Day > Day || !Enum.IsDefined(s.Nation)))
            throw new InvalidDataException("A scouting report has an invalid date or destination.");
    }
}
