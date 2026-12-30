namespace OnTheAccount.Sim;

public sealed partial class Career
{
    public const double SettlementRange = 115;

    private static readonly string[] SpanishMayors = ["Alcalde Morales", "Alcalde Herrera", "Alcalde Vargas", "Alcalde Navarro", "Alcalde Mendoza", "Alcalde Ruiz"];
    private static readonly string[] EnglishMayors = ["Mayor Aldridge", "Mayor Whitaker", "Mayor Penrose", "Mayor Bramwell", "Mayor Carver", "Mayor Holloway"];
    private static readonly string[] FrenchMayors = ["Maire Delacroix", "Maire Thibault", "Maire Marchand", "Maire Beaulieu", "Maire Renaud", "Maire Vasseur"];
    private static readonly string[] DutchMayors = ["Burgomaster Vermeer", "Burgomaster Brouwer", "Burgomaster Bakker", "Burgomaster Hendriks", "Burgomaster Kuipers", "Burgomaster Visser"];
    private static readonly string[] MissionAbbots = ["Abbot Ignacio", "Abbot Mateo", "Abbot Cristóbal", "Abbot Sebastián", "Abbot Lorenzo", "Abbot Tomás", "Abbot Esteban", "Abbot Bernardo"];
    private static readonly string[] VillageChiefs = ["Chief Caribon", "Chief Taino", "Chief Guacan", "Chief Anaca", "Chief Mataco", "Chief Olancho", "Chief Yara", "Chief Kairi"];
    private static readonly string[] HavenCaptains = ["Captain Rack", "Captain Vex", "Captain Marrow", "Captain Flintlock", "Captain Kettle", "Captain Shroud", "Captain Brine", "Captain Cleaver"];

    public IReadOnlyList<Settlement> Settlements => State.Settlements;
    public Settlement? VisitingSettlement { get; private set; }
    public bool HasCrewStashHere => State.CrewStash is { } stash && State.InPort == stash.Port;

    private void DrawSettlements(ulong seed)
    {
        if (State.Settlements.Count > 0) return;
        var rng = new SimRandom(seed ^ 0x5E771E3E47D1A9B3UL);
        var reserved = Coves.Select(c => c.Mark).ToHashSet();

        void Pick(string landmarkKind, SettlementKind kind, Nation nation, int count, string[] leaders, Good[] staples, bool missionDual = false, bool villageDual = false)
        {
            var pool = Rules.Chart.Marks
                .Where(pair => pair.Value.Kind == landmarkKind && !reserved.Contains(pair.Key))
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .ToList();
            // Deterministic Fisher-Yates shuffle on isolated seed stream
            for (var i = pool.Count - 1; i > 0; i--)
            {
                var j = (int)(rng.NextULong() % (ulong)(i + 1));
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }
            if (State.HistoricalHarbours)
            {
                // Geography stays chartable while the occupation of suitable sites varies.
                // The fixed pool and independent shuffle keep fixtures and saves reproducible.
                double Appeal(Vec2 site)
                {
                    var active = Rules.Chart.Map.Harbours.Where(h => IsActivePort(h.Key)).ToArray();
                    if (kind == SettlementKind.Haven)
                    {
                        var nearLanes = active.Count(h => (h.Value.Anchorage() - site).Length < 1900);
                        return nearLanes * .09;
                    }
                    if (kind == SettlementKind.European)
                    {
                        var closest = active.MinBy(h => (h.Value.Town() - site).Length).Key;
                        return RulerOf(closest) == nation ? .26 : 0;
                    }

                    return 0;
                }
                pool = pool.Select(p => (Site: p, Score: rng.NextDouble() + Appeal(p.Value.Spot())))
                    .OrderByDescending(p => p.Score).Select(p => p.Site).ToList();
            }
            var chosen = pool.Take(Math.Min(count, pool.Count)).ToArray();
            for (var i = 0; i < chosen.Length; i++)
            {
                var (markKey, mark) = chosen[i];
                var actualNation = missionDual ? (i % 3 == 0 ? Nation.France : Nation.Spain)
                    : villageDual ? (i % 2 == 0 ? Nation.Kalinago : Nation.Miskitu)
                    : nation;
                var staple = staples[(int)(rng.NextULong() % (ulong)staples.Length)];
                var prosperity = kind == SettlementKind.European && i % 3 == 0 ? SettlementProsperity.Modest : SettlementProsperity.Poor;
                State.Settlements.Add(new Settlement
                {
                    Mark = markKey,
                    Name = mark.Name,
                    Kind = kind,
                    Nation = actualNation,
                    Leader = leaders[i % leaders.Length],
                    Prosperity = prosperity,
                    Purse = kind switch { SettlementKind.Haven => 420, SettlementKind.European => 320, SettlementKind.Mission => 240, _ => 220 },
                    Provisions = kind == SettlementKind.Mission ? 14 : 10,
                    Staple = staple,
                    StapleStock = 12,
                    Recruits = kind == SettlementKind.Haven ? 10 : kind == SettlementKind.European ? 6 : 0,
                    StrictTrade = kind == SettlementKind.European && (rng.NextULong() & 1) == 0,
                    HasHolyRelic = kind == SettlementKind.Mission && i < 2,
                    Discovered = false,
                    LastVisitDay = -1,
                });
            }
        }

        Pick("Spanish village", SettlementKind.European, Nation.Spain, 4, SpanishMayors, [Good.Sugar, Good.Tobacco, Good.Hides]);
        Pick("English village", SettlementKind.European, Nation.England, 4, EnglishMayors, [Good.Sugar, Good.Tobacco, Good.Cloth]);
        Pick("French village", SettlementKind.European, Nation.France, 4, FrenchMayors, [Good.Sugar, Good.Cocoa, Good.Cloth]);
        Pick("Dutch village", SettlementKind.European, Nation.Netherlands, 4, DutchMayors, [Good.Cloth, Good.Sugar, Good.Cocoa]);
        Pick("Mission", SettlementKind.Mission, Nation.Spain, 6, MissionAbbots, [Good.Tobacco, Good.Cocoa, Good.Cloth], missionDual: true);
        Pick("Village", SettlementKind.Village, Nation.Kalinago, 6, VillageChiefs, [Good.Logwood, Good.Cocoa, Good.Tobacco], villageDual: true);
        Pick("Pirate haven", SettlementKind.Haven, Nation.Pirates, 6, HavenCaptains, [Good.Sugar, Good.Luxuries, Good.Munitions]);
        State.RelicsSeeded = true;
    }

    public Settlement? ActiveSettlement(string markKey) =>
        State.Settlements.FirstOrDefault(s => s.Mark == markKey);

    public bool IsInactiveMinorLandmark(string markKey, LandmarkData mark) =>
        mark.Kind is "Spanish village" or "English village" or "French village" or "Dutch village"
            or "Mission" or "Pirate haven" or "Village"
        && ActiveSettlement(markKey) is null;

    /// <summary>Whether an active minor settlement appears on the player's chart.</summary>
    public bool HasSettlementOnChart(Settlement settlement)
    {
        if (settlement.Discovered) return true;
        if (!Rules.Chart.Marks.TryGetValue(settlement.Mark, out var mark)) return false;
        if ((mark.Spot() - Player.Position).Length < Sight || (Rules.Chart.Aim(settlement.Mark) - Player.Position).Length < Sight) return true;
        return settlement.Kind == SettlementKind.European ? Tier(Gear.Rutter) >= 1 : Tier(Gear.Rutter) >= 2;
    }

    private bool InSettlementReach(Settlement s) =>
        Rules.Chart.Marks.TryGetValue(s.Mark, out var mark) &&
        ((Player.Position - Rules.Chart.Aim(s.Mark)).Length <= SettlementRange || (Player.Position - mark.Spot()).Length <= SettlementRange);

    public Settlement? NearbySettlement =>
        VisitingSettlement is { } active ? active
        : AtSea && CanSave && Player.Fate == Fate.Afloat
            ? State.Settlements.Where(InSettlementReach).MinBy(s => (Player.Position - Rules.Chart.Aim(s.Mark)).Length)
            : null;

    public string NearestHarbourTo(string markKey)
    {
        var spot = Rules.Chart.Marks[markKey].Spot();
        return Rules.Chart.Map.Harbours.Where(h => IsActivePort(h.Key)).MinBy(h => (h.Value.Town() - spot).Length).Key;
    }

    public string NearestCrownHarbourTo(string markKey, Nation nation)
    {
        var spot = Rules.Chart.Marks[markKey].Spot();
        var matching = Rules.Chart.Map.Harbours
            .Where(h => IsActivePort(h.Key) && (State.Ports[h.Key].Ruler ?? Rules.Data.Towns[h.Key].Nation) == nation)
            .MinBy(h => (h.Value.Town() - spot).Length).Key;
        return matching ?? NearestHarbourTo(markKey);
    }

    public Reply VisitSettlement(Settlement settlement)
    {
        if (Retired) return Reply.No("Your career has ended.");
        if (!State.Settlements.Contains(settlement)) return Reply.No("That settlement is not on this chart.");
        if (VisitingSettlement == settlement) return Reply.Yes(settlement.Name);
        if (!AtSea || !CanSave || !InSettlementReach(settlement)) return Reply.No("Bring the flagship closer to anchor and send a party ashore.");

        ClearTheSea();
        struck.Clear();
        settlement.Discovered = true;
        RestockSettlement(settlement);
        VisitingSettlement = settlement;
        Player.MoveTo(Rules.Chart.Aim(settlement.Mark), Player.Heading, 0);
        Player.Helm = 0;
        Pass(0.5);
        settlement.LastVisitDay = Day;
        EnsureSettlementJob(settlement);
        Note(LogKind.Port, $"Your shore party visits {settlement.Name} ({SettlementRoleTitle(settlement.Kind)} {settlement.Leader}).");
        return Reply.Yes(settlement.Name);
    }

    public Reply LeaveSettlement()
    {
        if (VisitingSettlement is not { } s) return Reply.No("You are already at sea.");
        if (Laden > Hold + 0.01) return Reply.No($"You have {Laden - Hold:0.#} tons more than your ships can carry. Sell or jettison some first.");
        VisitingSettlement = null;
        var spot = Rules.Chart.Aim(s.Mark);
        Player.MoveTo(spot, Player.Heading, Flagship.Speed * 0.3);
        State.Wake.Clear();
        State.UntilLooked = 0;
        CountShares();
        return Reply.Yes($"Your party returns aboard off {s.Name}.");
    }

    public static string SettlementRoleTitle(SettlementKind kind) => kind switch
    {
        SettlementKind.Mission => "Jesuit mission ·",
        SettlementKind.European => "Settlement ·",
        SettlementKind.Village => "Indigenous village ·",
        SettlementKind.Haven => "Pirate haven ·",
        _ => "",
    };

    private void RestockSettlement(Settlement s)
    {
        if (s.LastVisitDay < 0) return;
        var elapsed = Math.Max(0, Day - s.LastVisitDay);
        if (elapsed <= 0) return;
        var capPurse = s.Prosperity switch { SettlementProsperity.Prosperous => 620, SettlementProsperity.Modest => 440, _ => 300 };
        if (s.Kind == SettlementKind.Haven) capPurse += 140;
        if (s.Purse < capPurse) s.Purse = Math.Min(capPurse, s.Purse + elapsed * 4.5);
        var capProvisions = s.Kind == SettlementKind.Mission ? 18 : 14;
        if (s.Provisions < capProvisions) s.Provisions = Math.Min(capProvisions, s.Provisions + elapsed * 0.25);
        if (s.StapleStock < 18) s.StapleStock = Math.Min(18, s.StapleStock + elapsed * 0.2);
        if (s.Kind is SettlementKind.Haven or SettlementKind.European)
        {
            var capRecruits = s.Kind == SettlementKind.Haven ? 14 : 8;
            if (s.Recruits < capRecruits) s.Recruits = Math.Min(capRecruits, s.Recruits + (int)(elapsed / 12));
        }
    }

    private void EnsureSettlementJob(Settlement s)
    {
        if (s.Kind != SettlementKind.European) return;
        if (s.Job is { Completed: false }) return;
        var target = NearestCrownHarbourTo(s.Mark, s.Nation);
        var hash = s.Name.Aggregate(0u, (h, ch) => h * 31u + ch);
        var roll = (int)((hash + (uint)Math.Max(0, (int)Day / 30)) % 3u);
        s.Job = roll switch
        {
            0 => new SettlementJob { Kind = SettlementJobKind.SupplyProvisions, TargetPort = target, Cargo = Good.Provisions, Tons = 6, Pay = 180 },
            1 => new SettlementJob { Kind = SettlementJobKind.SupplyCloth, TargetPort = target, Cargo = Good.Cloth, Tons = 4, Pay = 340 },
            _ => new SettlementJob { Kind = SettlementJobKind.MayorDispatch, TargetPort = target, Pay = 220 },
        };
    }

    public string? WelcomeAtSettlement(Settlement s) => s.Kind switch
    {
        SettlementKind.Village when Tier(Gear.Artifact) > 0 =>
            $"{s.Leader} welcomes your {GearName(Gear.Artifact, Tier(Gear.Artifact)).ToLowerInvariant()}. The village offers better trade terms.",
        SettlementKind.Mission when Tier(Gear.Relic) > 0 =>
            $"{s.Leader} honours your {GearName(Gear.Relic, Tier(Gear.Relic)).ToLowerInvariant()}. The mission offers better terms and cheaper intercession.",
        _ => null,
    };

    /// <summary>Merchant refusal at a small European settlement (unevenly enforced compared with crown cities).</summary>
    public string? SettlementTradeRefusal(Settlement s)
    {
        if (s.Kind != SettlementKind.European) return null;
        if (!IsCrown(s.Nation)) return null;
        var standing = State.Standing[s.Nation];
        if (standing > -15) return null;
        if (Tier(Gear.Disguise) >= 1) return null;
        // Lenient small settlements look the other way unless the crown explicitly wants you hanged.
        if (!s.StrictTrade && standing > Rules.Data.Standing.Hostile) return null;
        return $"The factor at {s.Name} refuses trade while {Of(s.Nation)} distrusts you. A disguise or better standing will open the counter.";
    }

    private double SettlementPriceAt(Settlement s, Good good, double stock)
    {
        var basePrice = Rules.Data.Goods[good].Price;
        var factor = Math.Clamp(Math.Pow(10.0 / Math.Max(1, stock), 0.45), 0.65, 1.8);
        if (s.Kind == SettlementKind.Mission && good == Good.Provisions) factor *= 0.85;
        if (s.Kind == SettlementKind.Haven) factor *= 1.1;
        return basePrice * factor;
    }

    private double SettlementSellShare(Settlement s)
    {
        var welcome = s.Kind == SettlementKind.Village ? Tier(Gear.Artifact) * 0.20
            : s.Kind == SettlementKind.Mission ? Tier(Gear.Relic) * 0.20 : 0;
        var share = Rules.Data.Trade.Pays + (1 - Rules.Data.Trade.Pays) * welcome;
        if (s.Kind == SettlementKind.Haven) share = Math.Min(0.95, share + 0.08);
        return share;
    }

    public SettlementQuote QuoteSettlement(Settlement s, Good good)
    {
        var available = good == Good.Provisions ? s.Provisions : good == s.Staple ? s.StapleStock :
            SettlementGoods(s).Contains(good) ? MinorGoodsStock(s, good) : 0;
        var stock = available;
        var buy = SettlementPriceAt(s, good, stock);
        var sell = Math.Max(1, SettlementPriceAt(s, good, stock + 1) * SettlementSellShare(s));
        return new SettlementQuote(good, buy, sell, available, SettlementTradeRefusal(s));
    }

    public bool CanRequestSettlementCharity(Settlement s)
    {
        if (Day < s.CharityUntil || Company.Cargo[Good.Provisions] >= 2) return false;
        var quote = QuoteSettlement(s, Good.Provisions);
        return Purse < quote.Buy && (quote.Refusal is not null || s.Kind == SettlementKind.Mission);
    }

    public Reply BuyAtSettlement(Good good, int tons = 1)
    {
        if (VisitingSettlement is not { } s) return Reply.No("Visit a settlement first.");
        if (!SettlementGoods(s).Contains(good)) return Reply.No($"{s.Name} does not trade in that.");
        var quote = QuoteSettlement(s, good);
        if (quote.Refusal is { } why)
        {
            if (good == Good.Provisions && CanRequestSettlementCharity(s))
            {
                s.CharityUntil = Day + 30;
                Company.Cargo[Good.Provisions] += 2;
                return Reply.Yes($"{s.Leader} quietly sends two tons of provisions down to the boat.");
            }
            return Reply.No(why);
        }
        var bought = 0;
        var paid = 0.0;
        // Reprice each ton as stock drops so batches cannot undercut the buy/sell spread.
        while (bought < tons && Room >= 1)
        {
            var avail = QuoteSettlement(s, good).Stock;
            if (avail < 1) break;
            var price = QuoteSettlement(s, good).Buy;
            if (Purse < price) break;
            Spend(price);
            s.Purse += price;
            if (good == Good.Provisions) s.Provisions -= 1;
            else if (good == s.Staple) s.StapleStock -= 1;
            else s.TradeStocks[good] = MinorGoodsStock(s, good) - 1;
            Company.Cargo[good] += 1;
            bought++;
            paid += price;
        }
        if (bought > 0) return Reply.Yes($"Bought {bought} tons of {Rules.Data.Goods[good].Name.ToLowerInvariant()} at {s.Name} for {paid:0} pesos.");
        if (good == Good.Provisions && CanRequestSettlementCharity(s))
        {
            s.CharityUntil = Day + 30;
            Company.Cargo[Good.Provisions] += 2;
            return Reply.Yes($"{s.Leader} grants two tons of charity provisions from the mission larder.");
        }
        var left = QuoteSettlement(s, good).Stock;
        return Reply.No(Room < 1 ? "Your hold is full." : left < 1 ? "They have none to spare." : "You cannot afford it.");
    }

    public Reply JettisonExcessCargo()
    {
        if (Laden <= Hold + 0.01) return Reply.No("Your holds are not overloaded.");
        var excess = Laden - Hold;
        foreach (var good in Goods.Where(g => g != Good.Provisions).OrderBy(g => Rules.Data.Goods[g].Price).Append(Good.Provisions))
        {
            var over = Laden - Hold;
            if (over <= 0) break;
            var drop = Math.Min(over, Company.Cargo[good]);
            if (drop <= 0) continue;
            Company.Cargo[good] -= drop;
            Gone(good, drop);
        }
        return Reply.Yes($"Jettisoned {excess:0.#} tons of cargo to clear your holds.");
    }

    public Reply SellAtSettlement(Good good, int tons = 1)
    {
        if (VisitingSettlement is not { } s) return Reply.No("Visit a settlement first.");
        if (!SettlementGoods(s).Contains(good)) return Reply.No($"{s.Name} does not trade in that.");
        var quote = QuoteSettlement(s, good);
        if (quote.Refusal is { } why) return Reply.No(why);
        var sold = 0;
        var got = 0.0;
        // Reprice each ton at stock + 1 (exact inverse of buying the same ton).
        while (sold < tons && Company.Cargo[good] >= 1)
        {
            var price = QuoteSettlement(s, good).Sell;
            if (s.Purse < price) break;
            Company.Cargo[good] -= 1;
            s.Purse -= price;
            Company.Chest += price;
            if (good == Good.Provisions) s.Provisions += 1;
            else if (good == s.Staple) s.StapleStock += 1;
            else if (SettlementGoods(s).Contains(good)) s.TradeStocks[good] = Math.Min(30, MinorGoodsStock(s, good) + 1);
            sold++;
            got += price;
        }
        Gone(good, sold);
        if (sold > 0) return Reply.Yes($"Sold {sold} tons of {Rules.Data.Goods[good].Name.ToLowerInvariant()} at {s.Name} for {got:0} pesos.");
        return Reply.No(Company.Cargo[good] < 1 ? "You have none aboard." : $"{s.Name} has only {s.Purse:0} pesos left.");
    }

    // Jesuit Mission Abbot actions (PORT-07)

    public int AbbotIntercedeCost => Math.Max(0, 180 - 90 * Tier(Gear.Relic));

    public string? CannotAbbotIntercede(Nation nation)
    {
        if (VisitingSettlement is not { Kind: SettlementKind.Mission } s) return "Only a Jesuit mission abbot can intercede with a governor.";
        if (!IsCrown(nation)) return "Only European crowns answer to the church's letter.";
        if (Day < s.IntercededUntil) return $"The mission must wait {Math.Ceiling(s.IntercededUntil - Day):0} days before writing again.";
        var nearPort = NearestCrownHarbourTo(s.Mark, nation);
        if (State.Standing[nation] >= 0 && State.Ports[nearPort].Heat <= 0) return $"{Of(nation)} already holds no grudge against you.";
        if (Purse < AbbotIntercedeCost) return $"A charity offering of {AbbotIntercedeCost} pesos is needed.";
        return null;
    }

    public Reply AbbotIntercede(Nation nation)
    {
        if (CannotAbbotIntercede(nation) is { } why) return Reply.No(why);
        var s = VisitingSettlement!;
        var cost = AbbotIntercedeCost;
        if (cost > 0) Spend(cost);
        var before = State.Standing[nation];
        var raised = Math.Min(10, Math.Max(before + 20, before <= Rules.Data.Standing.Hostile ? Rules.Data.Standing.Hostile + 6 : before + 20));
        var next = Math.Max(before, raised);
        if (next > before)
            Settle(nation, next, $"{s.Leader} at {s.Name} interceded with the governors of {The(nation)}", coolPorts: false);
        var nearPort = NearestCrownHarbourTo(s.Mark, nation);
        State.Ports[nearPort].Heat = 0;
        s.IntercededUntil = Day + 90;
        Pass(1);
        return Reply.Yes($"{s.Leader} sends a letter of intercession to {PlaceName(nearPort)}. Standing with {The(nation)} rises to {State.Standing[nation]:0}.");
    }

    public string? CannotTendAtSettlement(Settlement s) =>
        VisitingSettlement != s || s.Kind is not (SettlementKind.Mission or SettlementKind.Village)
            ? "There are no healers here."
            : Math.Floor(s.HealedOnDay) == Math.Floor(Day)
                ? "They have already tended your crew today."
                : null;

    public Reply TendAtSettlement()
    {
        if (VisitingSettlement is not { Kind: SettlementKind.Mission or SettlementKind.Village } s)
            return Reply.No("There are no healers here.");
        if (CannotTendAtSettlement(s) is { } why)
            return Reply.No(why);
        s.HealedOnDay = Day;
        var healed = WoundDays > 0;
        if (healed) State.Wound = Math.Floor(State.Wound * 0.5);
        Company.Morale = Math.Min(100, Company.Morale + 4);
        SetSpirits();
        var msg = s.Kind == SettlementKind.Mission
            ? $"{s.Leader} and the brothers tend your crew{(healed ? " and dress your wounds" : "")}."
            : $"{s.Leader}'s herbalists refresh your crew{(healed ? " and treat your wounds" : "")}.";
        Note(LogKind.Crew, msg);
        return Reply.Yes(msg);
    }

    public Reply AskSettlementNews()
    {
        if (VisitingSettlement is not { } s) return Reply.No("Visit a settlement first.");
        var near = NearestHarbourTo(s.Mark);
        var report = WriteReport(near, $"{s.Leader} at {s.Name}");
        Keep(State.Notebook, report);
        return Reply.Yes($"{s.Leader} shares fresh news from {PlaceName(near)}. Look in your chart.");
    }

    // Small European settlement Mayor jobs (PORT-08)

    public string? CannotActOnMayorJob()
    {
        if (VisitingSettlement is not { Kind: SettlementKind.European, Job: { Completed: false } job } s)
            return "There is no local work here right now.";
        if (job.Kind == SettlementJobKind.MayorDispatch)
            return job.Accepted ? $"Deliver the mayor's letter to {PlaceName(job.TargetPort)}." : null;
        var held = Company.Cargo[job.Cargo!.Value];
        return held < job.Tons ? $"Bring {job.Tons} tons of {Rules.Data.Goods[job.Cargo.Value].Name.ToLowerInvariant()} (you have {held:0.#} t)." : null;
    }

    public Reply ActOnMayorJob()
    {
        if (CannotActOnMayorJob() is { } why) return Reply.No(why);
        var s = VisitingSettlement!;
        var job = s.Job!;
        if (job.Kind == SettlementJobKind.MayorDispatch)
        {
            job.Accepted = true;
            var msg = $"{s.Leader} entrusts you with civic dispatches for {PlaceName(job.TargetPort)} ({job.Pay} pesos on arrival).";
            Note(LogKind.Port, msg);
            return Reply.Yes(msg);
        }

        Company.Cargo[job.Cargo!.Value] -= job.Tons;
        Gone(job.Cargo.Value, job.Tons);
        Company.Chest += job.Pay;
        job.Completed = true;
        State.Deeds.Missions++;
        if (s.Prosperity < SettlementProsperity.Prosperous) s.Prosperity++;
        if (IsCrown(s.Nation)) Raise(s.Nation, 4, $"You supplied {s.Name} for {s.Leader}");
        var done = $"Delivered {job.Tons} tons to {s.Name} for {job.Pay} pesos. The settlement is now {s.Prosperity.ToString().ToLowerInvariant()}.";
        Note(LogKind.Trade, done);
        return Reply.Yes(done);
    }

    private void SettleMayorDispatches(string port)
    {
        foreach (var s in State.Settlements)
        {
            if (s.Job is not { Kind: SettlementJobKind.MayorDispatch, Accepted: true, Completed: false } job || job.TargetPort != port)
                continue;
            job.Completed = true;
            Company.Chest += job.Pay;
            State.Deeds.Missions++;
            if (s.Prosperity < SettlementProsperity.Prosperous) s.Prosperity++;
            if (IsCrown(s.Nation)) Raise(s.Nation, 4, $"Delivered {s.Leader}'s dispatches from {s.Name}");
            Note(LogKind.Port, $"Delivered {s.Leader}'s dispatches from {s.Name} to {PlaceName(port)} for {job.Pay} pesos.");
        }
    }

    public Reply RecruitAtSettlement(int men)
    {
        if (VisitingSettlement is not { Kind: SettlementKind.European or SettlementKind.Haven } s)
            return Reply.No("No sailors are signing on here.");
        var count = Math.Min(men, Math.Min(s.Recruits, Berths));
        if (count <= 0) return Reply.No(Berths == 0 ? "Your ship is full." : "Nobody here will sign on today.");
        s.Recruits -= count;
        Player.Fit(crew: Player.Crew + count);
        CountShares();
        return Reply.Yes($"{count} hands sign on at {s.Name}.");
    }

    // Prison crew-saved property recovery (PORT-03)

    private void StashCrewProperty(string releasePort, double chestBefore, List<Fitting> fittingsBefore,
        Dictionary<Good, double> cargoBefore, List<Prize> prizesBefore, bool loyalOfficer, double moraleBefore)
    {
        var diffFactor = State.Difficulty switch
        {
            Difficulty.SeaDog => 0.75,
            Difficulty.Terror => 0.50,
            _ => 1.0,
        };
        var share = Math.Min(0.50, (0.25 + (loyalOfficer ? 0.10 : 0) + (moraleBefore >= 60 ? 0.10 : 0)) * diffFactor);
        var savedGold = Math.Floor(chestBefore * share);
        var maxFittings = loyalOfficer ? 2 : 1;
        var savedFittings = fittingsBefore.Take(maxFittings).ToList();
        var savedCargo = new Dictionary<Good, double>();
        foreach (var (good, tons) in cargoBefore)
        {
            if (good == Good.Provisions) continue;
            var kept = Math.Floor(tons * share);
            if (kept >= 1) savedCargo[good] = kept;
        }
        // If a loyal officer slipped out of captivity, they keep a hidden prize tender waiting for the reunion.
        var escaped = prizesBefore.FirstOrDefault(p => p.Captain is not null)
            ?? (loyalOfficer ? prizesBefore.FirstOrDefault(p => p.Hull > 0.25) : null);
        Prize? savedPrize = escaped is not null ? new Prize
        {
            Name = escaped.Name,
            Kind = escaped.Kind,
            Hull = escaped.Hull,
            Sails = escaped.Sails,
            Guns = escaped.Guns,
            Ship = -1,
            Captain = escaped.Captain,
            Crew = escaped.Crew,
            Fittings = [.. escaped.Fittings],
        } : loyalOfficer && Rules.Ships.TryGetValue(Rules.Data.Start.Ship, out var tender) ? new Prize
        {
            Name = $"{State.Flagship} Tender",
            Kind = Rules.Data.Start.Ship,
            Hull = 0.85,
            Sails = 0.85,
            Guns = tender.Guns,
            Ship = -1,
            Crew = tender.MinCrew,
        } : null;

        if (savedGold < 1 && savedFittings.Count == 0 && savedCargo.Count == 0 && savedPrize is null)
        {
            State.CrewStash = null;
            return;
        }
        State.CrewStash = new CrewStash
        {
            Port = releasePort,
            Gold = savedGold,
            Fittings = savedFittings,
            Cargo = savedCargo,
            Prize = savedPrize,
            SavedDay = Day,
        };
    }

    public Reply RecoverCrewStash()
    {
        if (State.CrewStash is not { } stash) return Reply.No("There is no saved property waiting for you.");
        if (State.InPort != stash.Port) return Reply.No($"Your crew hid the property at {PlaceName(stash.Port)}.");

        List<string> recovered = [];
        var remainingGold = stash.Gold;
        if (remainingGold >= 1)
        {
            Company.Chest += remainingGold;
            recovered.Add($"{remainingGold:N0} pesos");
            remainingGold = 0;
        }
        foreach (var fitting in stash.Fittings)
        {
            if (!State.Fittings.Contains(fitting))
            {
                State.Fittings.Add(fitting);
                recovered.Add(FittingName(fitting).ToLowerInvariant());
            }
        }

        // Restore the saved tender before measuring hold capacity so its hold can carry saved cargo.
        var remainingPrize = stash.Prize;
        if (remainingPrize is { } prize && FleetCount < 6)
        {
            if (prize.Captain is { } cid && (State.Officers.FirstOrDefault(o => o.Id == cid) is not { } skipper || CommandOf(skipper) is not null))
                prize.Captain = null;
            State.Prizes.Add(prize);
            CountShares();
            remainingPrize = null;
            recovered.Add($"the {prize.Name}");
        }

        var cargoTotal = 0.0;
        var remainingCargo = new Dictionary<Good, double>();
        foreach (var (good, tons) in stash.Cargo)
        {
            var take = Math.Min(tons, Math.Floor(Room));
            if (take > 0)
            {
                Company.Cargo[good] += take;
                cargoTotal += take;
            }
            var left = tons - take;
            if (left >= 1e-9) remainingCargo[good] = left;
        }
        if (cargoTotal > 0) recovered.Add($"{cargoTotal:0.#} tons of cargo");

        var remaining = remainingGold >= 1 || remainingCargo.Count > 0 || remainingPrize is not null;
        State.CrewStash = remaining ? new CrewStash
        {
            Port = stash.Port,
            Gold = remainingGold,
            Fittings = [],
            Cargo = remainingCargo,
            Prize = remainingPrize,
            SavedDay = stash.SavedDay,
        } : null;
        EquipFleet();

        if (recovered.Count == 0 && remaining)
        {
            return Reply.No(remainingPrize is not null && FleetCount >= 6
                ? "Your fleet is already full (6 ships) and your holds cannot take the rest of the stash yet."
                : "Make room in your hold to collect the rest of your crew’s saved cargo.");
        }

        var tail = remaining ? " The rest remains safely hidden here until you make room." : "";
        var summary = recovered.Count == 0 ? "Your crew had nothing left that you did not already carry."
            : $"Reunited with property your crew saved — {string.Join(", ", recovered)}.{tail}";
        Note(LogKind.Crew, summary);
        return Reply.Yes(summary);
    }

    private void ValidateSettlements()
    {
        if (State.Settlements.Count == 0) DrawSettlements(State.Luck);
        if (!State.RelicsSeeded)
        {
            State.RelicsSeeded = true;
            if (!State.Settlements.Any(s => s.HasHolyRelic) && !State.Ports.Values.Any(p => p.HasHolyRelic))
                foreach (var mission in State.Settlements.Where(s => s.Kind == SettlementKind.Mission).Take(2))
                    mission.HasHolyRelic = true;
        }
        foreach (var s in State.Settlements)
        {
            if (!Rules.Chart.Marks.ContainsKey(s.Mark) || !Enum.IsDefined(s.Kind) || !Enum.IsDefined(s.Nation) || !Enum.IsDefined(s.Prosperity) || !Enum.IsDefined(s.Staple))
                throw new InvalidDataException("A settlement record is invalid.");
            if (!double.IsFinite(s.Purse) || !double.IsFinite(s.Provisions) || !double.IsFinite(s.StapleStock) ||
                !double.IsFinite(s.IntercededUntil) || !double.IsFinite(s.CharityUntil) ||
                !double.IsFinite(s.RaidCooldownUntil) || !double.IsFinite(s.CivicEscortUntil) ||
                s.CannonStock is < 0 or > 6 || s.TradeStocks.Any(g => !Enum.IsDefined(g.Key) || g.Value is < 0 or > 30) ||
                s.Purse < 0 || s.Provisions < 0 || s.StapleStock < 0 || s.Recruits < 0 ||
                s.IntercededUntil < 0 || s.CharityUntil < 0 || s.RaidCooldownUntil < 0 || s.CivicEscortUntil < 0)
                throw new InvalidDataException("A settlement has negative stores.");
            if (s.Job is { } job && (!Enum.IsDefined(job.Kind) || !IsPort(job.TargetPort) || job.Pay < 0 || job.Tons < 0 ||
                job.Cargo is { } cargo && !Enum.IsDefined(cargo)))
                throw new InvalidDataException("A settlement job is invalid.");
        }
        if (State.CrewStash is { } stash)
        {
            if (!IsPort(stash.Port) || stash.Gold < 0 || !double.IsFinite(stash.Gold) ||
                stash.Fittings.Any(f => !Enum.IsDefined(f)) ||
                stash.Cargo.Any(c => !Enum.IsDefined(c.Key) || c.Value < 0) ||
                stash.Prize is { } p && !Rules.Ships.ContainsKey(p.Kind))
                throw new InvalidDataException("The crew's saved property record is invalid.");
        }
    }
}
