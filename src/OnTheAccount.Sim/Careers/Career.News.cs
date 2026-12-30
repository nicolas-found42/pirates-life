using System.Text.Json.Serialization;

namespace OnTheAccount.Sim;

public enum Consignment
{
    None, Governor, Settlers, Soldiers, Treaty, Supplies, War, Peace, Envoy, Payroll,
    Seedlings, Medicine, Amnesty, Relic, PirateRaid, Invasion, ColonialExpedition, Reinforcement, VillageRaid,
    Treasure, Smuggler,
}

public enum PortChartEventKind { OngoingCondition, DatedIncident }

/// <summary>What the captain actually knows for the chart Events overlay — never leaks unobserved live port state.</summary>
public sealed record PortChartNotice(
    PortChartEventKind Kind,
    bool Malaria,
    bool Storm,
    bool Treaty,
    string? Incident,
    int ReportDay,
    string Source,
    bool Stale,
    bool Live)
{
    public bool HasOngoingCondition => Malaria || Storm || Treaty;
    public bool HasDatedIncident => !string.IsNullOrWhiteSpace(Incident);
    public string ConditionSummary => string.Join(", ", new[]
    {
        Malaria ? "malaria outbreak" : null,
        Storm ? "storm damage" : null,
        Treaty ? "trade treaty" : null,
    }.Where(text => text is not null));
}

/// <summary>A letter is written at departure. No reference into the living market may escape with it.</summary>
public sealed record Report(string Origin, string Source, int Day, int Population, int Garrison, int Fort,
    int Wealth, string Governor, string Event, Dictionary<Good, int> Prices, bool Approximate = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Malaria = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Storm = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Treaty = false);
public sealed record Overdue(double Day, string Ship, string Purpose, Good[] Goods, Consignment Defence = Consignment.None,
    Nation? Recipient = null, Consignment LostKind = Consignment.None, string? SourceMark = null, string? TargetMark = null);
public sealed record Dispatch(string Destination, Consignment Purpose, Report? Letter, Decree? Decree = null, Leaning Leaning = Leaning.None,
    Nation? Recipient = null, double Payroll = 0, string? SourceMark = null, string? TargetMark = null, bool LocalApproach = false, string? GovernorNominee = null);

public sealed partial class Career
{
    private Port Found(TownData town)
    {
        var port = new Port
        {
            Population = town.Population, Wealth = town.Purse, Governor = town.Governor,
            Garrison = town.Independent ? 0 : (int)(town.Purse / 26), Fort = town.Independent ? 0 : (int)(town.Purse / 100),
            Stores = town.Stores.ToDictionary(s => s.Key, s => s.Value.Usual * luck.Range(0.75, 1.25)),
            Purse = town.Purse, Men = town.Men, Landings = [], Charity = false,
        };
        return port;
    }

    private Report WriteReport(string key, string source)
    {
        var port = State.Ports[key];
        return new Report(key, source, (int)Day, port.Population, port.Garrison, port.Fort, (int)port.Wealth, port.Governor,
            port.TidingsUntil > Day ? port.Tidings : "", Goods.ToDictionary(g => g, g => (int)Math.Round(PriceAt(key, g, port.Stores[g]))),
            Malaria: port.MalariaUntil > Day,
            Storm: port.StormUntil > Day,
            Treaty: port.TreatyUntil > Day);
    }

    private static void Keep(Dictionary<string, Report> book, Report letter)
    {
        if (!book.TryGetValue(letter.Origin, out var old) || letter.Day > old.Day ||
            letter.Day == old.Day && (!letter.Approximate || old.Approximate)) book[letter.Origin] = letter;
    }

    public Report? Knows(string key) => State.InPort == key ? WriteReport(key, "Your own visit") : State.Notebook.GetValueOrDefault(key);
    public DateOnly ReportDate(Report letter) => new DateOnly(StartYear, 3, 1).AddDays(letter.Day);
    public bool Stale(Report letter) => Day - letter.Day > 90;

    /// <summary>Projects only the port conditions and dated incident the captain can know from visits or received letters.</summary>
    public PortChartNotice? ChartEventFor(string key)
    {
        if (!IsActivePort(key) || Knows(key) is not { } report) return null;
        var hasCondition = report.Malaria || report.Storm || report.Treaty;
        var incident = string.IsNullOrWhiteSpace(report.Event) ? null : report.Event;
        if (!hasCondition && incident is null) return null;
        var live = State.InPort == key;
        return new PortChartNotice(
            hasCondition ? PortChartEventKind.OngoingCondition : PortChartEventKind.DatedIncident,
            report.Malaria, report.Storm, report.Treaty, incident,
            report.Day, report.Source, !live && Stale(report), live);
    }

    public static string LeaningSummary(Leaning leaning) => leaning switch
    {
        Leaning.Trader => "Merchant (raises town wealth)",
        Leaning.Soldier => "Soldier (builds garrison and fort)",
        Leaning.Friend => "Friend (higher mission pay)",
        _ => "Ordinary administration",
    };

    private void CallOnContacts(string key)
    {
        var port = State.Ports[key];
        port.Visits++;
        Keep(State.Notebook, WriteReport(key, "Your own visit"));
        var letters = RankHere?.Letters ?? 0;
        // A stranger hears one story. Regular visitors see more of the newest shipping letters.
        foreach (var report in port.Post.Values.OrderByDescending(r => r.Day).Take(Math.Min(6, port.Visits + letters)))
            Keep(State.Notebook, port.Visits + letters > 1 ? report : report with
            {
                Approximate = true,
                Prices = report.Prices.ToDictionary(p => p.Key, p => Math.Max(5, (int)Math.Round(p.Value / 5.0) * 5)),
            });
    }

    public string Purpose(Vessel ship) => ship.Dispatch?.Purpose switch
    {
        Consignment.Governor => "new governor",
        Consignment.Settlers => "settlers",
        Consignment.Soldiers => "reinforcements",
        Consignment.Treaty => "trade treaty",
        Consignment.Supplies => "relief stores",
        Consignment.War => "declaration of war",
        Consignment.Peace => "peace terms",
        Consignment.Envoy => "your envoy",
        Consignment.Payroll => "the garrison's payroll",
        Consignment.Seedlings => "sugar seedlings",
        Consignment.Medicine => "vital medicines",
        Consignment.Amnesty => "priest on an amnesty voyage",
        Consignment.Relic => "holy relic",
        Consignment.PirateRaid => "pirate raiders",
        Consignment.Invasion => "invasion force",
        Consignment.ColonialExpedition => "colonial expedition",
        Consignment.Reinforcement => $"reinforcement warship for {PlaceName(ship.To)}",
        Consignment.VillageRaid => "village war party",
        Consignment.Treasure => "treasure ship",
        Consignment.Smuggler => "smuggler",
        _ when IsSilverConvoyShip(ship) => ship.Trade == Trade.Warship ? "silver convoy escort"
            : ship.Gold >= SilverPerTransport ? "carrying silver bullion" : "silver convoy transport",
        _ => ship.Hunting ? "hunting" : ship.Trade == Trade.Pirate ? "raiding" : ship.Trade == Trade.Warship ? "patrol" : "merchant",
    };

    public static string WealthTier(double wealth) => wealth switch
    {
        >= 5000 => "wealthy",
        >= 3000 => "prosperous",
        >= 1800 => "modest",
        _ => "poor",
    };

    /// <summary>Nation, settlement kind and wealth tier readable when approaching a harbour.</summary>
    public string DescribeHarbour(string port, bool figures = false)
    {
        var town = Town(port);
        var state = State.Ports[port];
        var kind = town.Haven ? "Pirate haven" : town.Independent ? $"{Adjective(town.Nation)} town" : $"{Adjective(town.Nation)} port";
        var wealth = WealthTier(state.Wealth);
        return figures ? $"{kind} · {wealth} ({state.Wealth:N0} pesos)" : $"{kind} · {wealth}";
    }

    /// <summary>Nation, kind and prosperity readable when approaching a minor settlement.</summary>
    public string DescribeSettlement(Settlement settlement) => settlement.Kind switch
    {
        SettlementKind.Mission => $"{Adjective(settlement.Nation)} mission · {settlement.Leader}",
        SettlementKind.European => $"{Adjective(settlement.Nation)} settlement ({settlement.Prosperity.ToString().ToLowerInvariant()}) · {settlement.Leader}",
        SettlementKind.Village => $"{Adjective(settlement.Nation)} village · {settlement.Leader}",
        SettlementKind.Haven => $"Pirate haven · {settlement.Leader}",
        _ => settlement.Leader,
    };

    /// <summary>True when a sailing vessel is returning from a foreign port or heading abroad.</summary>
    public bool IsHomeward(Vessel vessel)
    {
        if (!IsPort(vessel.To)) return true;
        if (!IsPort(vessel.From)) return false;
        var fromHome = vessel.Nation == Nation.Pirates ? Town(vessel.From).Haven : RulerOf(vessel.From) == vessel.Nation;
        return !fromHome;
    }

    /// <summary>Knowable elapsed voyage time on the current leg, switching from days to whole weeks at 14 days.</summary>
    public string? ElapsedVoyage(Vessel vessel)
    {
        if (vessel.Lying || vessel.SailedOn is not { } departed) return null;
        var days = Math.Max(0, (int)Math.Floor(Day - departed));
        if (days < 1) return "under a day out";
        if (days == 1) return "1 day out";
        if (days < 14) return $"{days} days out";
        var weeks = days / 7;
        return $"{weeks} {(weeks == 1 ? "week" : "weeks")} out";
    }

    /// <summary>Close-range route hail combining direction, endpoints and elapsed time when knowable.</summary>
    public string ContactRouteSummary(Vessel vessel) =>
        $"{(IsHomeward(vessel) ? "Homeward" : "Outbound")} · {PlaceName(vessel.From)} → {PlaceName(vessel.To)}"
        + (ElapsedVoyage(vessel) is { } elapsed ? $" · {elapsed}" : "");

    /// <summary>Visual hull-trim cue for a passing merchant: heavy cargo rides low, an empty hold rides light.</summary>
    public string? CargoLoadCue(Vessel vessel, Ship ship) => vessel.Trade != Trade.Merchant ? null
        : vessel.Laden > ship.Class.Hold * 0.5 ? "low in the water"
        : vessel.Laden < 0.5 ? "riding light"
        : null;

    /// <summary>Pre-battle stand-off warning within 250 m × clearness. Distinct from committed gunfire.</summary>
    public string? PreBattleWarning(Vessel vessel, Ship ship)
    {
        if (World.Engagement is not null || ship.Fate != Fate.Afloat || vessel.Nation == Nation.Pirates || Fooled(vessel)) return null;
        if (vessel.Id == State.Consort?.Vessel || Concerning(vessel) is { Kind: Errand.Escort }) return null;
        if ((ship.Position - Player.Position).Length >= 250 * World.Clearness) return null;
        if (!State.Standing.TryGetValue(vessel.Nation, out var standing) || standing > -15) return null;
        if (vessel.Trade == Trade.Merchant && vessel.Laden < 0.5 && ship.Morale < 3)
            return "Hails you to stand off — claims an empty hold.";
        if (ship.Guns > 0 && ship.Morale < 3)
            return "Runs out her guns as a warning to stand clear.";
        return Hostile(vessel.Nation) ? "Hostile colours — keep clear or commit to battle." : null;
    }

    /// <summary>True when the selected ship can be pursued into an engagement without firing.</summary>
    public bool CanPursueTarget(Ship? target) =>
        AtSea && World.Engagement is null && target is { Fate: Fate.Afloat } && VesselOf(target) is not null
        && (target.Position - Player.Position).Length <= World.Tuning.Engagement.CommitRange * World.Clearness;

    public string? PursuitHint(Ship? target) =>
        target is not null && CanPursueTarget(target) && VesselOf(target) is { } vessel
            ? $"{(Concerning(vessel) is { Kind: Errand.Escort } ? "Turn on" : "Go after")} the {vessel.Name}"
            : null;

    /// <summary>True when the flagship can fire on the current target or within an active engagement.</summary>
    public bool CanOpenFireOn(Ship? target)
    {
        if (!AtSea || Player.Guns == 0 || World.Firing(Player) || Player.Broadside == 0) return false;
        if (World.Engagement is not null) return true;
        if (target is not { Fate: Fate.Afloat } || VesselOf(target) is null) return false;
        var reach = Math.Min(Player.OpeningRange(World.Tuning.Engagement), Player.ShotRange(World.Tuning.Gunnery, Player.Shot));
        return (target.Position - Player.Position).Length < reach;
    }

    private void SealOrders(Vessel vessel)
    {
        if (vessel.Dispatch is not null || vessel.Hunting || vessel.Prey is not null || !IsPort(vessel.To) || vessel.Trade == Trade.Pirate) return;
        var target = Town(vessel.To);
        var purpose = Consignment.None;
        if (vessel.Trade == Trade.Warship && target.Nation == vessel.Nation)
        {
            purpose = luck.NextDouble() switch
            {
                < .08 => Consignment.Governor,
                < .28 => Consignment.Soldiers,
                < .42 => Consignment.Treaty,
                < .60 => Consignment.Settlers,
                < .73 => Consignment.Payroll,
                _ => Consignment.None,
            };
        }
        else
        {
            bool Relief(Good good) => vessel.Cargo.GetValueOrDefault(good) >= 5 &&
                State.Ports[vessel.To].Stores[good] < target.Stores[good].Usual * .7;
            if (Relief(Good.Provisions) || Relief(Good.Munitions)) purpose = Consignment.Supplies;
        }
        var payroll = purpose == Consignment.Payroll ? Math.Round(Math.Clamp(target.Purse * .12, 240, 1200)) : 0;
        var bullion = 0.0;
        if (vessel.Trade == Trade.Merchant && purpose == Consignment.None && IsPort(vessel.From) && !IsSilverConvoyShip(vessel))
        {
            var routeRng = new SimRandom(State.RouteSeed ^ ((ulong)vessel.Id * 0x9E3779B97F4A7C15UL) ^ ((ulong)State.Calendar * 0x517CC1B727220A95UL) ^ 0x7BEA504EUL);
            // Independent treasure sailings (WLD-049): two wealthy ports outside convoy status load extra bullion.
            var originWealth = State.Ports[vessel.From].Wealth;
            var destWealth = State.Ports[vessel.To].Wealth;
            var product = originWealth * destWealth;
            var weightedExisting = State.Vessels.Sum(v => v.Dispatch?.Purpose == Consignment.Treasure ? (v.From == vessel.From ? 2 : 1) : 0);
            if (!AtWar(vessel.Nation, target.Nation) && product >= 8_000_000.0 * (weightedExisting + 2) && routeRng.Chance(0.45))
            {
                purpose = Consignment.Treasure;
                bullion = Math.Round(Math.Clamp(Math.Sqrt(product) * 0.45, 1200, 3500) / 50.0) * 50.0;
            }
            // Wartime blockade runners / smugglers (WLD-051): merchants running contraband across enemy lines during war.
            else if (IsCrown(vessel.Nation) && AtWar(vessel.Nation) &&
                     Concerning(vessel) is null &&
                     State.Vessels.Count(v => v.Dispatch?.Purpose == Consignment.Smuggler) < 6 &&
                     routeRng.Chance(0.14))
            {
                var originPos = Rules.Chart.Places[vessel.From];
                var candidates = ActivePorts
                    .Where(k => k != vessel.From && IsCrown(RulerOf(k)) && !Town(k).Haven && !Blockaded(k) && AtWar(vessel.Nation, RulerOf(k)))
                    .OrderBy(k => (Rules.Chart.Places[k] - originPos).Length)
                    .Take(3)
                    .ToArray();
                if (candidates.Length > 0)
                {
                    var enemyPort = candidates[(int)(routeRng.NextULong() % (ulong)candidates.Length)];
                    var originPort = State.Ports[vessel.From];
                    var originTown = Rules.Data.Towns[vessel.From];
                    foreach (var (good, tons) in vessel.Cargo)
                        originPort.Stores[good] = Math.Min(originTown.Stores[good].Usual * 5.5, originPort.Stores[good] + tons);
                    vessel.Cargo.Clear();

                    vessel.To = enemyPort;
                    target = Town(enemyPort);
                    purpose = Consignment.Smuggler;
                    var destPort = State.Ports[enemyPort];
                    var contraband = Goods
                        .Where(g => destPort.Stores[g] < target.Stores[g].Usual * 1.8)
                        .OrderBy(g => destPort.Stores[g] / Math.Max(1.0, target.Stores[g].Usual))
                        .FirstOrDefault(Good.Luxuries);
                    var room = Math.Max(2, Math.Min(10, Math.Floor(Rules.Ships[vessel.Kind].Hold * 0.2)));
                    var spare = Math.Max(0, originPort.Stores[contraband] - originTown.Stores[contraband].Usual * Rules.Data.Traffic.Reserve);
                    var load = Math.Min(room, Math.Floor(spare));
                    if (load >= 2) originPort.Stores[contraband] -= load;
                    else load = Math.Max(2, Math.Min(6, room));
                    vessel.Cargo[contraband] = load;
                }
            }
        }
        vessel.Gold += payroll + bullion;
        vessel.Dispatch = new Dispatch(vessel.To, purpose, IsPort(vessel.From) ? WriteReport(vessel.From, vessel.Name) : null,
            Recipient: purpose == Consignment.None ? null : target.Nation, Payroll: payroll + bullion);
        if (purpose == Consignment.Smuggler && State.InPort == vessel.From)
            Note(LogKind.Trade, $"Harbour talk says the {vessel.Name} slipped out of {PlaceName(vessel.From)} as a smuggler bound for {PlaceName(vessel.To)}.");
    }

    /// <summary>Older orders were addressed to the port's original ruler.</summary>
    private Nation? DispatchRecipient(Dispatch mail) => mail.Recipient ?? (mail.Decree is { } decree
        ? decree.Local > 0 ? decree.With : decree.By
        : mail.Purpose == Consignment.None ? null : Rules.Data.Towns[mail.Destination].Nation);

    private void Deliver(Vessel vessel, Port port)
    {
        if (vessel.Dispatch is not { } mail || mail.Destination != vessel.To) return;
        if (mail.Letter is { } letter)
        {
            Keep(port.Post, letter);
            if (State.InPort == vessel.To && port.Visits > 1) Keep(State.Notebook, letter);
        }
        var town = Town(vessel.To);
        // Hostile and cross-settlement voyages resolve against live world state before friendly-recipient checks.
        if (mail.Purpose is Consignment.PirateRaid or Consignment.Invasion or Consignment.ColonialExpedition or Consignment.Relic or Consignment.VillageRaid)
        {
            DeliverSpecialVoyage(vessel, port, mail);
            return;
        }
        if (mail.Purpose == Consignment.Smuggler)
        {
            port.Wealth = Math.Min(town.Purse * 2, port.Wealth + Math.Max(40, vessel.Laden * 12));
            port.Purse = Math.Min(town.Purse * 2, port.Purse + Math.Max(40, vessel.Laden * 10));
            port.Deliveries++;
            Record(port, $"A blockade-running smuggler ({vessel.Name}) slipped contraband ashore");
            if (State.InPort == vessel.To)
                Note(LogKind.Trade, $"A smuggler ({vessel.Name}) ran the wartime blockade into {PlaceName(vessel.To)}.");
            return;
        }
        if (DispatchRecipient(mail) is { } recipient && recipient != town.Nation)
        {
            if (mail.Decree is { } oldOrders) Astray(oldOrders);
            if (mail.Purpose == Consignment.Envoy && IsCrown(recipient)) With(recipient).Envoy = false;
            if (State.InPort == vessel.To)
                Note(LogKind.Port, $"The {vessel.Name} came with orders for the old governor. The new one would not receive them.");
            return;
        }

        switch (mail.Purpose)
        {
            case Consignment.Governor:
                port.Governor = mail.GovernorNominee ?? $"Governor from {PlaceName(mail.Letter?.Origin ?? vessel.From)} ({Date.Year})";
                port.Wealth = Math.Min(town.Purse * 2, port.Wealth + 250);
                if (mail.Leaning == Leaning.None) break;
                port.Leaning = mail.Leaning;
                port.Heat = 0;
                break;
            case Consignment.Settlers:
                port.Population = Math.Min(town.Population * 2, port.Population + 110);
                port.Men += 5;
                break;
            case Consignment.Reinforcement:
                port.Garrison = Math.Max(port.Garrison, Math.Min((int)town.Purse / 8, port.Garrison + Math.Max(10, (int)vessel.Crew / 3)));
                RestoreDefence(port, .20);
                vessel.PatrolHarbour = vessel.To;
                vessel.PatrolUntil = Day + 180;
                Note(LogKind.Nation, $"{vessel.Name} reported for six months of patrol duty at {PlaceName(vessel.To)}.");
                break;
            case Consignment.Soldiers:
                port.Garrison = Math.Max(port.Garrison, Math.Min((int)town.Purse / 8, port.Garrison + 45));
                port.Fort = Math.Min(100, port.Fort + 4);
                RestoreDefence(port, DefenceWeight(mail.Purpose));
                break;
            case Consignment.Treaty:
                port.TreatyUntil = Day + 120;
                break;
            case Consignment.Supplies:
                if (vessel.Cargo.GetValueOrDefault(Good.Provisions) + vessel.Cargo.GetValueOrDefault(Good.Munitions) < 1)
                {
                    MissDefence(port, mail.Purpose);
                    Record(port, $"The {vessel.Name} arrived without the relief stores");
                    return;
                }
                port.Wealth = Math.Min(town.Purse * 2, port.Wealth + vessel.Laden);
                RestoreDefence(port, DefenceWeight(mail.Purpose));
                break;
            case Consignment.Treasure:
                var bullionDelivered = Math.Min(mail.Payroll, vessel.Gold);
                if (bullionDelivered <= 0)
                {
                    Record(port, $"The {vessel.Name} arrived without its bullion");
                    return;
                }
                port.Wealth = Math.Min(town.Purse * 2, port.Wealth + bullionDelivered * 0.12);
                port.Purse += Math.Min(bullionDelivered * 0.25, Math.Max(0, town.Purse * 2 - port.Purse));
                Record(port, $"{vessel.Name} delivered merchant bullion from {PlaceName(mail.Letter?.Origin ?? vessel.From)}");
                port.Deliveries++;
                if (State.InPort == vessel.To)
                    Note(LogKind.Trade, $"The treasure ship {vessel.Name} landed bullion at {PlaceName(vessel.To)}.");
                return;
            case Consignment.Payroll:
                var paid = Math.Min(mail.Payroll, vessel.Gold);
                var share = mail.Payroll > 0 ? paid / mail.Payroll : 0;
                port.Purse += Math.Min(paid, Math.Max(0, town.Purse * 2 - port.Purse));
                RestoreDefence(port, DefenceWeight(mail.Purpose) * share);
                if (share < 1)
                {
                    MissDefence(port, mail.Purpose, 1 - share);
                    Record(port, $"The {vessel.Name} arrived short of pay for the garrison");
                    return;
                }
                break;
            case Consignment.War or Consignment.Peace when mail.Decree is { } decree:
                Proclaim(decree);
                port.Deliveries++;
                return;
            case Consignment.Envoy:
                With(town.Nation).Envoy = false;
                Please(town.Nation, Rules.Data.Amends.EnvoyWins, $"Your envoy reached {PlaceName(vessel.To)} and spoke well", plain: true);
                break;
            case Consignment.Seedlings:
                port.SugarBonus = Math.Min(2.0, port.SugarBonus + 0.45);
                port.Stores[Good.Sugar] += 6;
                port.Wealth = Math.Min(town.Purse * 2, port.Wealth + 220);
                if (mail.SourceMark is { } seedMark && ActiveSettlement(seedMark) is { } seedOrigin && seedOrigin.Prosperity < SettlementProsperity.Prosperous)
                    seedOrigin.Prosperity++;
                Record(port, $"{vessel.Name} brought sugar seedlings — local sugar production expands");
                port.Deliveries++;
                if (State.InPort == vessel.To)
                    Note(LogKind.Trade, $"The {vessel.Name} landed sugar seedlings at {PlaceName(vessel.To)}, boosting local crops and prosperity.");
                return;
            case Consignment.Medicine:
                port.MalariaUntil = 0;
                port.Expected.RemoveAll(e => e.LostKind == Consignment.Medicine);
                port.Population = Math.Min(town.Population * 2, port.Population + 40);
                port.Men += 3;
                Record(port, $"{vessel.Name} brought vital medicines — the malaria outbreak subsides");
                port.Deliveries++;
                if (State.InPort == vessel.To)
                    Note(LogKind.Port, $"The {vessel.Name} delivered vital medicines to {PlaceName(vessel.To)}, ending the malaria outbreak.");
                return;
            case Consignment.Amnesty:
                if (IsCrown(town.Nation))
                {
                    var before = State.Standing[town.Nation];
                    var next = Math.Min(10, Math.Max(0, before + 25));
                    if (next > before)
                        Settle(town.Nation, next, $"A Jesuit priest aboard the {vessel.Name} reached {PlaceName(vessel.To)} and secured church amnesty");
                    else
                        Note(LogKind.Nation, $"A Jesuit priest aboard the {vessel.Name} reached {PlaceName(vessel.To)} and cleared local heat across {The(town.Nation)}.");
                    foreach (var home in Homes(town.Nation)) State.Ports[home].Heat = 0;
                    Record(port, $"A priest aboard {vessel.Name} secured church amnesty for your crew");
                    port.Deliveries++;
                }
                return;
            default: return;
        }
        port.Deliveries++;
        if (mail.Purpose != Consignment.Supplies || port.TidingsUntil <= Day)
            Record(port, $"{vessel.Name} brought {Purpose(vessel)}");
        if (State.InPort == vessel.To)
            Note(LogKind.Port, $"The {vessel.Name} brought {Purpose(vessel)} to {PlaceName(vessel.To)}.");
    }

    private void Record(Port port, string news)
    {
        port.Tidings = news;
        port.TidingsUntil = Day + 60;
    }

    // An intercepted letter never arrives. The port can only tell that a ship
    // is overdue once she would have had time to finish the crossing.
    private void Missed(Vessel ship)
    {
        var errand = ship.Dispatch is { Purpose: not Consignment.None };
        var destination = errand ? ship.Dispatch!.Destination : ship.To;
        if (ship.Lying || !State.Ports.TryGetValue(destination, out var port)) return;
        var lost = ship.Cargo.Where(c => c.Value >= .5).Select(c => c.Key).ToArray();
        var recipient = ship.Dispatch is { } mail ? DispatchRecipient(mail) : null;
        if (ship.Dispatch?.Decree is { } decree) Astray(decree);
        if (ship.Dispatch?.Purpose == Consignment.Envoy && recipient is { } envoyTo && IsCrown(envoyTo))
        {
            With(envoyTo).Envoy = false;
            Note(LogKind.Nation, $"Your envoy to {Of(envoyTo)} was lost with the {ship.Name}.");
        }
        if (ship.Dispatch?.Purpose == Consignment.Amnesty && recipient is { } amnestyTo && IsCrown(amnestyTo))
            Note(LogKind.Nation, $"The Jesuit priest’s amnesty voyage to {Of(amnestyTo)} was lost with the {ship.Name}.");
        if (ship.Dispatch?.Purpose == Consignment.Relic)
        {
            if (ship.Dispatch.SourceMark is { } src && ActiveSettlement(src) is { } origin)
            {
                origin.HasHolyRelic = false;
                origin.RelicInTransit = false;
            }
            Note(LogKind.Sea, $"The holy relic aboard the {ship.Name} was lost at sea.");
        }
        if (!errand && lost.Length == 0) return;
        var metres = Rules.Chart.StillToSail(VoyageEnd(ship), ship.Position);
        var speed = Passage.MetresPerDay(Rules.Chart, Rules.Tuning, Rules.Ships[ship.Kind], ship.Position,
            Heading(ship), ship.Sails, Date, World.Wind.From, World.Wind.Strength, World.Wind.Held);
        var what = errand
            ? ship.Dispatch?.Decree is { } dispatchDecree
                ? $"{Purpose(ship)} between {Of(dispatchDecree.By)} and {The(dispatchDecree.With)}"
                : Purpose(ship)
            : "cargo";
        var dueIn = Math.Clamp(metres / speed, 2, 365);
        var defence = ship.Dispatch?.Purpose is { } purpose && DefenceWeight(purpose) > 0 ? purpose : Consignment.None;
        var lostKind = ship.Dispatch?.Purpose ?? Consignment.None;
        port.Expected.Add(new Overdue(Day + dueIn, ship.Name, what, lost, defence, recipient, lostKind, ship.Dispatch?.SourceMark, ship.Dispatch?.TargetMark));
        if (ship.Ship >= 0)
            Note(LogKind.Sea, $"The {ship.Name} will never bring {what} to {PlaceName(destination)}."
                + (DefenceWeight(defence) > 0 ? $" The garrison expects her in {Math.Ceiling(dueIn):0} days." : ""));
    }

    private void TendSettlement(string key, Port port)
    {
        var town = Town(key);
        port.Inspection = Math.Max(0, port.Inspection - .75);
        RestoreDefence(port, DailyDefenceRecovery);
        for (var i = port.Expected.Count - 1; i >= 0; i--)
        {
            var late = port.Expected[i];
            if (Day < late.Day) continue;
            port.Expected.RemoveAt(i);
            if (late.Recipient is { } recipient && recipient != town.Nation && late.LostKind is not (Consignment.Relic or Consignment.PirateRaid or Consignment.Invasion or Consignment.ColonialExpedition)) continue;
            foreach (var good in late.Goods) port.RaidUntil[good] = Day + 25;
            MissDefence(port, late.Defence);
            if (late.LostKind == Consignment.Medicine)
            {
                if (port.MalariaUntil > Day)
                {
                    port.MalariaUntil = Math.Max(port.MalariaUntil, Day + 45);
                    port.Population = Math.Max(Math.Min(port.Population, 100), port.Population - 35);
                    Record(port, $"The {late.Ship} was lost with vital medicines — malaria worsens");
                }
                else
                    Record(port, $"The {late.Ship} was overdue with vital medicines");
            }
            else if (late.LostKind == Consignment.Governor)
            {
                port.Wealth = Math.Max(town.Purse * .25, port.Wealth * .9);
                Record(port, $"The new governor was lost aboard {late.Ship}. The sitting officeholder remains.");
            }
            else if (late.LostKind == Consignment.Reinforcement)
            {
                MissDefence(port, Consignment.Soldiers);
                Record(port, $"The naval reinforcement {late.Ship} never reported for duty");
            }
            else if (late.LostKind is Consignment.PirateRaid or Consignment.VillageRaid)
                Record(port, $"The raider {late.Ship} was intercepted before reaching {PlaceName(key)}");
            else if (late.LostKind == Consignment.Invasion)
                Record(port, $"The invasion force aboard {late.Ship} was intercepted before reaching {PlaceName(key)}");
            else if (late.LostKind == Consignment.Treasure)
                Record(port, $"The treasure ship {late.Ship} never arrived at {PlaceName(key)}");
            else if (late.LostKind == Consignment.Smuggler)
                Record(port, $"The blockade runner {late.Ship} failed to reach {PlaceName(key)}");
            else if (late.LostKind == Consignment.ColonialExpedition)
                Record(port, $"The expedition aboard {late.Ship} never reached {(late.TargetMark is { } mark ? PlaceName(mark) : PlaceName(key))}");
            else if (late.LostKind == Consignment.Relic)
                Record(port, $"The {late.Ship} failed to arrive with the holy relic");
            else
                Record(port, $"The {late.Ship} is overdue with {late.Purpose}");
        }
        var hungry = port.Stores[Good.Provisions] < town.Stores[Good.Provisions].Usual * 0.25;
        var sick = port.MalariaUntil > Day;
        var target = town.Purse * (hungry ? 0.58 : 1) * (sick ? 0.78 : 1) * (port.Leaning == Leaning.Trader ? 1.3 : 1);
        if (port.Leaning == Leaning.Soldier && State.Calendar % 30 == 0) (port.Fort, port.Garrison) = (Math.Min(100, port.Fort + 1), Math.Min((int)town.Purse / 8, port.Garrison + 8));
        port.Wealth += (target - port.Wealth) / 200;
        if (State.Calendar % 30 == 0)
        {
            port.Population += (int)((town.Population * (hungry ? .58 : 1) * (sick ? 0.85 : 1) - port.Population) / 26);
            if ((hungry || sick) && port.Garrison > 15) port.Garrison -= Math.Max(1, port.Garrison / 50);
        }
        var at = Rules.Chart.Places[key];
        // Distant ports face the same seasonal risk even outside the local weather simulation.
        if (Day < port.StormUntil || !(World.Weather!.HarmAt(at) > 0.6 || luck.Chance(Passage.HurricaneSeason(Date) ? 0.0016 : 0.0002))) return;
        port.StormUntil = Day + 35;
        port.Stores[Good.Provisions] *= 0.52;
        port.Wealth *= 0.88;
        port.Fort = Math.Max(0, port.Fort - 4);
        Record(port, "Storm damage on the quays");
    }

    public IReadOnlyList<string> Rumours()
    {
        List<string> heard = [];
        foreach (var r in State.Notebook.Values.Where(r => r.Origin != State.InPort && r.Source != "Your own visit").OrderByDescending(r => r.Day).Take(4))
        {
            var best = Goods.MaxBy(g => r.Prices[g] / Rules.Data.Goods[g].Price);
            var eventText = r.Event.Length > 0 ? $" {r.Event}." : "";
            heard.Add($"{r.Source}, {ReportDate(r):d MMM yyyy}{(Stale(r) ? " (old news)" : "")}. {PlaceName(r.Origin)} asked {(r.Approximate ? "about " : "")}{r.Prices[best]} pesos a ton for {Rules.Data.Goods[best].Name.ToLowerInvariant()}.{eventText}");
        }
        if (heard.Count == 0) heard.Add("No letters yet. Call again and the regulars will share more news.");
        return heard;
    }
}
