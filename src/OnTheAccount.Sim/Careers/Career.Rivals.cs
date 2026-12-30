namespace OnTheAccount.Sim;

public sealed partial class Career
{
    private RivalTuning RivalRules => Rules.Data.Rivals;

    public Rival? RivalOf(Vessel vessel)
    {
        foreach (var rival in State.Rivals)
            if (rival.Status == RivalStatus.Active && rival.Vessel == vessel.Id) return rival;
        return null;
    }
    public Vessel? RivalShip(Rival rival) => rival.Status == RivalStatus.Active && rival.Vessel is { } id ? State.Vessels.Find(v => v.Id == id) : null;
    public RivalProfile Profile(Rival rival)
    {
        var profile = RivalRules.Cast[rival.ProfileKey ?? rival.Id];
        if (RivalSuccessorProfile(rival, profile) is { } successor) return successor;
        return rival.Alias is { } name ? profile with
        {
            Name = name, Ship = RivalShip(rival)?.Name ?? rival.SuccessorShip ?? profile.Ship, History = false,
        } : profile;
    }

    public string RivalReport(Rival rival) => rival.Status switch
    {
        RivalStatus.Captured => "Taken captive.",
        RivalStatus.Recruited => "Gave up command to join your company.",
        RivalStatus.Lost => "Lost at sea.",
        RivalStatus.Retired => "Left the sea.",
        _ when rival.Port is { } port => $"{RivalPurpose(rival)} near {PlaceName(port)}.",
        _ => $"{RivalPurpose(rival)}.",
    };

    public string RivalFlagshipClass(Rival rival) => Rules.Ships[RivalShip(rival)?.Kind ?? Profile(rival).Kind].Name;

    public string? MajorHavenFor(Settlement settlement) => settlement.Kind != SettlementKind.Haven ? null :
        Homes(Nation.Pirates).MinBy(port => (Rules.Chart.Aim(port) - Rules.Chart.Aim(settlement.Mark)).Length);

    public IEnumerable<Rival> HavenContacts(Settlement settlement)
    {
        if (VisitingSettlement != settlement || MajorHavenFor(settlement) is not { } home) return [];
        return State.Rivals.Where(rival => rival.Home == home).OrderByDescending(rival => rival.Status == RivalStatus.Active);
    }

    private static string RivalSettlement(Rival rival) =>
        rival.Encounters.Killed ? "Defeated at the rail" : rival.Encounters.Captive ? "Taken prisoner"
        : rival.Encounters.Dealt ? "Made terms with you" : rival.Status == RivalStatus.Recruited ? "Recruited"
        : rival.Encounters.Allied ? "Allied with you" : "Previously settled";

    // Only signing a joint cruise sets CanSailAfter. It survives dismissal and the trimming of old stories.
    private static string? CruiseRecord(Rival rival) => rival.Encounters.CanSailAfter > 0
        ? $"Signed for a {CruiseDays}-day joint cruise" : null;

    private string RivalSettlementHistory(string key, Rival? rival)
    {
        var recorded = State.Fame.RivalMilestones.GetValueOrDefault(key)?.Settlement;
        if (rival is null) return recorded ?? "Settled";
        var history = recorded ?? RivalSettlement(rival);
        if (!Retired && State.Consort is { } consort && rival.Vessel == consort.Vessel)
            return $"{history} · {CruiseDays}-day joint cruise until {ReportDay(consort.Until):d MMM yyyy}";
        if (CruiseRecord(rival) is { } cruise) history += $" · {cruise}";
        if (rival.Encounters.Betrayed) history += " · Pact broken";
        if (rival.Status == RivalStatus.Retired) history += " · Retired";
        if (rival.Status == RivalStatus.Recruited) history += " · Gave up command";
        return history;
    }

    public string RivalCredit(Rival rival)
    {
        if (!IsRivalDefeated(rival)) return "No settlement credit earned";
        var key = rival.ProfileKey ?? rival.Id;
        var how = RivalSettlementHistory(key, rival);
        var list = ClassicNineOrder.Contains(key) ? "Nine Rivals credit" : "Outside the Nine Rivals list";
        var fame = State.Fame.SettledCaptains.Contains(key) ? "Recorded for historical-rival fame (five captains fill its base allowance)" : "No historical-rival fame recorded";
        return $"{how} · {list} · {fame}";
    }

    private string RivalPurpose(Rival rival) => rival.Goal switch
    {
        RivalGoal.Raid => "Looking for a prize",
        RivalGoal.Trade => "Carrying a cargo",
        RivalGoal.Hide => "Keeping out of sight",
        RivalGoal.Repair => "Putting the ship right",
        RivalGoal.Ally => "Seeking allies",
        RivalGoal.Feud => rival.Other is { } foe && State.Rivals.Find(r => r.Id == foe) is { } enemy
            ? $"After {Profile(enemy).Name}" : "Out for revenge",
        _ => "Looking for you",
    };

    private double RivalRoll()
    {
        var draw = new SimRandom(State.RivalLuck);
        var value = draw.NextDouble();
        State.RivalLuck = draw.State;
        return value;
    }

    private int RivalPick(int count) => Math.Min(count - 1, (int)(RivalRoll() * count));

    private void ReportRival(Rival rival, string text)
    {
        State.RivalChronicle.Add(new RivalChronicle(rival.Id, Day, text));
        if (State.RivalChronicle.Count > 1440) State.RivalChronicle.RemoveRange(0, 140);
    }

    private void StartRivals(ulong seed)
    {
        State.RivalLuck = seed ^ 0x44e4ee2076da264bUL;
        FillRivalBerths(opening: true);
    }

    private void UpgradeRivals()
    {
        if (State.Rivals.Count > 0 || State.RivalLuck != 0) return;
        State.RivalLuck = State.Luck ^ 0x44e4ee2076da264bUL;
        FillRivalBerths(opening: false);
    }

    private bool RivalHaven(Rival rival, string port) =>
        IsActivePort(port) && !Blockaded(port) && (Town(port).Haven || rival.Patron is { } crown && RulerOf(port) == crown);

    private string RivalShelter(Rival rival, Vec2 at, string? except = null)
    {
        var havens = State.Ports.Keys.Where(port => port != except && RivalHaven(rival, port));
        return havens.MinBy(port => (Rules.Chart.Aim(port) - at).Length)
            ?? ActivePorts.Where(port => port != except && Town(port).Haven).MinBy(port => (Rules.Chart.Aim(port) - at).Length)
            ?? rival.Home;
    }

    private void FillRivalBerths(bool opening)
    {
        var ready = RivalRules.Cast.Where(p => RivalArrivalYear(p.Value) <= Date.Year && State.Rivals.All(r => r.Id != p.Key))
            .OrderByDescending(p => p.Value.History)
            .ThenBy(p => RivalArrivalYear(p.Value))
            .ToList();
        var templates = RivalRules.Cast.Where(p => !p.Value.History).ToArray();
        var ghosts = State.Rivals.Where(r => r.Status == RivalStatus.Active && RivalShip(r) is null).ToArray();
        foreach (var missing in ghosts)
        {
            missing.Vessel = null;
            missing.Status = RivalStatus.Lost;
        }

        var available = State.Vessels.Where(v => v.Trade == Trade.Pirate && v.Ship < 0 && v.Lying && RivalOf(v) is null
            && v.Id != State.Consort?.Vessel && v.Prey is null && !Promised(v)).ToList();
        // A newly arrived captain can buy an older, invented captain's ship at a haven.
        // An ally or a captain already at sea finishes their own story.
        if (!opening && ready.Any(p => p.Value.History) && available.Count == 0)
        {
            var steppingDown = State.Rivals.Where(r => r.Status == RivalStatus.Active && !Profile(r).History && Day - r.Started > 620
                && r.ToPlayer.Respect < 55 && RivalShip(r) is { Lying: true, Ship: < 0 } v && v.Id != State.Consort?.Vessel && !Promised(v) && RivalHaven(r, v.From)).MinBy(r => r.Started);
            if (steppingDown is not null && RivalShip(steppingDown) is { } sold)
            {
                EndRival(steppingDown, RivalStatus.Retired);
                available.Add(sold);
            }
        }

        foreach (var hull in available)
        {
            if (TryRivalSuccessor(hull)) continue;
            if (ready.Count > 0)
            {
                var (key, profile) = ready[0];
                ready.RemoveAt(0);
                SignOnRival(hull, key, profile, opening);
            }
            else if (templates.Length > 0)
            {
                var (key, profile) = templates[RivalPick(templates.Length)];
                SignOnRival(hull, key, profile, opening: false, State.NextRival++);
            }
        }
    }

    private static readonly string[] RivalForenames = ["Mateo", "Petra", "Isabelle", "Ames", "Jonas", "Marin", "Rose", "Ada", "Tomas", "Sabine", "Pieter", "Luis"];
    private static readonly string[] RivalSurnames = ["Holt", "Soto", "Varin", "Mercer", "Lemaire", "Decker", "Morales", "Rook", "Dupré", "Morin", "Martell", "Rojas", "Finch"];

    private void SignOnRival(Vessel vessel, string key, RivalProfile profile, bool opening, int newCaptain = 0)
    {
        var rival = new Rival
        {
            Id = newCaptain == 0 ? key : $"{key}-{newCaptain}",
            ProfileKey = newCaptain == 0 ? null : key,
            SuccessorShip = newCaptain == 0 ? null : vessel.Name,
            Alias = newCaptain == 0 ? null : $"{RivalForenames[(newCaptain - 1) % RivalForenames.Length]} {RivalSurnames[(newCaptain - 1) / RivalForenames.Length % RivalSurnames.Length]}",
            Vessel = vessel.Id, Home = profile.Home, Patron = profile.Patron, Fortune = profile.Fortune,
            Goal = profile.Boldness >= 5 ? RivalGoal.Raid : RivalGoal.Trade, Started = Day, ReviewOn = Day + 1 + RivalRoll() * 18,
        };
        State.Rivals.Add(rival);

        // A famous captain starts with the rig promised in the cast. Later fictional captains
        // buy the hull already in the harbour, and join whatever crew was still aboard.
        if (newCaptain == 0)
        {
            var type = Rules.Ships[profile.Kind];
            vessel.Name = profile.Ship;
            vessel.Kind = profile.Kind;
            vessel.Guns = type.Guns;
            vessel.Crew = Math.Max(type.MinCrew, Math.Round(type.Crew * (.60 + .22 * RivalRoll())));
            vessel.Hull = 1;
            vessel.Sails = 1;
        }
        vessel.Temper = profile.FaceOffTemperament;
        if (opening)
        {
            var home = IsActivePort(profile.Home) ? profile.Home : RivalShelter(rival, Rules.Chart.Aim(profile.Home));
            (vessel.From, vessel.To) = (home, home);
            vessel.Position = Rules.Chart.Aim(home);
        }
        vessel.Gold = 0;
        ReportRival(rival, $"{Profile(rival).Name} took command of the {vessel.Name} at {PlaceName(vessel.From)}.");
    }

    private void TendRivals()
    {
        FillRivalBerths(opening: false);
        foreach (var rival in State.Rivals)
        {
            if (RivalShip(rival) is not { } vessel || vessel.Id == State.Consort?.Vessel || Promised(vessel)) continue;
            RememberFlagship(rival, vessel);
            if (rival.ReviewOn > Day) continue;
            RenewRivalPlans(rival, vessel);
        }
    }

    private void RememberFlagship(Rival rival, Vessel vessel)
    {
        if (!AtSea || vessel.Ship < 0 || (Player.Position - vessel.Position).Length > Sight) return;
        rival.PlayerOff = NearestHarbour(Player.Position);
        rival.LastSeenPlayer = Day;
    }

    private RivalRelation Relation(Rival rival, Rival other)
    {
        if (!rival.Relations.TryGetValue(other.Id, out var relation)) rival.Relations.Add(other.Id, relation = new());
        return relation;
    }

    private void RenewRivalPlans(Rival rival, Vessel vessel)
    {
        rival.ReviewOn = Day + RivalRules.Month;
        var profile = Profile(rival);
        var type = Rules.Ships[vessel.Kind];
        var safe = vessel.Lying && RivalHaven(rival, vessel.From);
        var repair = vessel.Hull < .64 || vessel.Sails < .58 || vessel.Crew < type.MinCrew;
        if (safe && rival.Fortune >= profile.RetirementFortune && rival.Trips >= 2)
        {
            EndRival(rival, RivalStatus.Retired);
            return;
        }

        var known = State.Rivals.Where(r => r != rival && RivalShip(r) is { } other && (other.Position - vessel.Position).Length <= 1800).ToArray();
        foreach (var peer in known.Where(peer => string.CompareOrdinal(rival.Id, peer.Id) < 0)) TestRivalClaim(rival, peer, vessel);
        var feud = State.Rivals.Where(other => RivalShip(other) is not null && rival.Relations.GetValueOrDefault(other.Id) is { Grudge: >= 30, Respect: < 65 })
            .MaxBy(other => Relation(rival, other).Grudge);
        var ally = known.Where(other => rival.Relations.GetValueOrDefault(other.Id) is null or { Grudge: < 20, Respect: < 60 })
            .Where(other => Profile(other).Loyalty >= 4).MaxBy(other => Profile(other).Loyalty * 3 + Profile(other).Showmanship);
        var memory = Day - rival.LastSeenPlayer;
        var followPlayer = rival.PlayerOff is not null && memory < 180 && rival.ToPlayer.Respect < 55
            && (rival.ToPlayer.Grudge >= 26 || rival.ToPlayer.Grudge > 8 && profile.Boldness >= 8);
        var previousGoal = rival.Goal;
        var before = rival.Other;
        rival.Other = null;
        if (repair && rival.Fortune >= RivalRules.CrewCost * 2)
            rival.Goal = RivalGoal.Repair;
        else
        {
            var poor = rival.Fortune < 220;
            var menu = new (RivalGoal Goal, double Weight)[]
            {
                (RivalGoal.Raid, Math.Max(1, profile.Boldness * 2 + profile.Showmanship - profile.Cunning / 2.0) * (repair ? .18 : poor ? 1.3 : 1)),
                (RivalGoal.Trade, 2 + profile.Cunning + (poor ? 0 : 5)),
                (RivalGoal.Hide, 2 + (10 - profile.Boldness) * .6 + (repair && poor ? 10 : 0)),
                (RivalGoal.Repair, repair ? 3 : 0),
                (RivalGoal.Ally, ally is null ? 0 : 2 + profile.Loyalty + profile.Cunning / 2.0),
                (RivalGoal.Feud, feud is null ? 0 : 4 + Relation(rival, feud).Grudge * .7),
                (RivalGoal.Hunt, followPlayer ? 8 + rival.ToPlayer.Grudge * .8 : 0),
            };
            var draw = RivalRoll() * menu.Sum(c => c.Weight);
            foreach (var choice in menu)
            {
                draw -= choice.Weight;
                if (draw >= 0) continue;
                rival.Goal = choice.Goal;
                break;
            }
        }

        if (rival.Goal is RivalGoal.Feud or RivalGoal.Ally)
        {
            var peer = rival.Goal == RivalGoal.Feud ? feud : ally;
            rival.Other = peer?.Id;
            if (peer is not null && (previousGoal != rival.Goal || before != peer.Id))
                ReportRival(rival, rival.Goal == RivalGoal.Feud
                    ? $"{profile.Name} has sworn to settle a score with {Profile(peer).Name}."
                    : $"{profile.Name} seeks out {Profile(peer).Name} to make common cause.");
        }

        if (rival.Goal == RivalGoal.Hunt && previousGoal != RivalGoal.Hunt)
            ReportRival(rival, $"{profile.Name} has been asking after your ship near {PlaceName(rival.PlayerOff!)}.");
        if (safe && rival.Goal == RivalGoal.Hide)
            vessel.SailsOn = Math.Max(vessel.SailsOn, Day + (8 + (10 - profile.Boldness) * 1.5));
        if (safe && rival.Goal == RivalGoal.Repair) RefitRival(rival, vessel, vessel.From);
        if (rival.Goal == RivalGoal.Ally && ally is not null && RivalShip(ally) is { } otherShip &&
            vessel.Lying && otherShip.Lying && vessel.From == otherShip.From && RivalHaven(rival, vessel.From))
            MakeRivalPact(rival, ally, vessel.From);
    }

    private void TestRivalClaim(Rival rival, Rival peer, Vessel vessel)
    {
        if (RivalShip(peer) is not { } other) return;
        var sameHaven = vessel.Lying && other.Lying && vessel.From == other.From && RivalHaven(rival, vessel.From);
        var sameGround = !vessel.Lying && !other.Lying && vessel.To == other.To
            && (other.Position - vessel.Position).Length <= RivalRules.SailRange * 2;
        if (!sameHaven && !sameGround) return;

        var temper = Profile(rival);
        var opposing = Profile(peer);
        var us = Relation(rival, peer);
        var them = Relation(peer, rival);
        if (us.Respect >= 65 && them.Respect >= 65 || us.Grudge >= 60) return;
        var bothRaiders = rival.Goal is RivalGoal.Raid or RivalGoal.Feud && peer.Goal is RivalGoal.Raid or RivalGoal.Feud;
        var competing = bothRaiders || sameHaven && (rival.RaidsSincePort > 0 || peer.RaidsSincePort > 0);
        var greed = Math.Max(temper.Cruelty + temper.Showmanship, opposing.Cruelty + opposing.Showmanship);
        if (competing && RivalRoll() < .05 + greed * .011)
        {
            us.Grudge = Math.Min(100, us.Grudge + 26 + temper.Cruelty * 2);
            them.Grudge = Math.Min(100, them.Grudge + 24 + opposing.Cruelty * 2);
            us.Respect = Math.Max(0, us.Respect - 16);
            them.Respect = Math.Max(0, them.Respect - 16);
            var claimed = sameHaven ? "the division of a prize" : "the right to cruise the same ground";
            ReportRival(rival, $"{temper.Name} and {opposing.Name} quarrelled over {claimed} off {Nearest(vessel.Position)}.");
            ReportRival(peer, $"{opposing.Name} disputes {claimed} with {temper.Name}.");
        }
        else if (sameHaven && us.Grudge < 20 && them.Grudge < 20 &&
            temper.Loyalty + opposing.Loyalty > 13 && RivalRoll() < .14)
            MakeRivalPact(rival, peer, vessel.From);
    }

    private bool RivalStaysInPort(Vessel vessel)
    {
        if (RivalOf(vessel) is not { } rival || !RivalHaven(rival, vessel.From)) return false;
        return rival.Goal == RivalGoal.Hide && Day < rival.ReviewOn;
    }

    private bool SetRivalCourse(Vessel vessel)
    {
        if (RivalOf(vessel) is not { } rival) return false;
        var at = vessel.From;
        if (rival.Id == "hornigold" && rival.Patron is null && Date >= PardonIssued && IsPort(at) && (Town(at).Haven || RulerOf(at) == Nation.England))
        {
            rival.Patron = Nation.England;
            ReportRival(rival, "Hornigold put his name to an English pardon. He has offered to hunt pirates for the crown.");
        }
        var type = Rules.Ships[vessel.Kind];
        var safe = RivalHaven(rival, at);
        var shelter = RivalShelter(rival, vessel.Position, at);
        var other = rival.Other is { } id ? State.Rivals.Find(r => r.Id == id) : null;
        string to;
        if (!safe && (rival.Goal is RivalGoal.Hide or RivalGoal.Repair or RivalGoal.Trade || vessel.Crew < type.MinCrew))
            to = shelter;
        else switch (rival.Goal)
        {
            case RivalGoal.Repair:
            case RivalGoal.Hide:
                to = shelter;
                break;
            case RivalGoal.Trade:
                to = OpenRivalMarket(rival, vessel, shelter);
                break;
            case RivalGoal.Ally when other is not null:
                var home = RivalShip(other) is { Lying: true } partner ? partner.From : other.Home;
                to = home != at && RivalHaven(rival, home) ? home : shelter;
                break;
            case RivalGoal.Feud when other is not null && RivalShip(other) is { } enemy:
                to = RivalHaven(rival, other.Home) && other.Home != at ? other.Home : WhereRivalsLurk(rival, vessel);
                if (!enemy.Lying && enemy.From == at) to = WhereRivalsLurk(rival, vessel);
                break;
            case RivalGoal.Hunt:
                to = rival.PlayerOff is { } port && port != at && RivalHaven(rival, port)
                    ? port : WhereRivalsLurk(rival, vessel, rival.PlayerOff);
                break;
            default:
                to = safe ? WhereRivalsLurk(rival, vessel) : shelter;
                break;
        }

        vessel.To = to == at ? shelter : to;
        rival.Port = IsPort(vessel.To) ? vessel.To : NearestHarbour(Rules.Chart.Aim(vessel.To));
        if (rival.Goal == RivalGoal.Trade && safe && RivalHaven(rival, vessel.To)) BuyRivalCargo(rival, vessel);
        return vessel.To != at;
    }

    private string WhereRivalsLurk(Rival rival, Vessel vessel, string? off = null)
    {
        // A pirate cruises the approaches, using reports from the nearest haven.
        // She cannot magically know where another captain has just put her helm.
        var from = off is not null ? Rules.Chart.Aim(off) : vessel.Position;
        var passages = Rules.Chart.Map.Passages.Keys.Where(port => port != vessel.From)
            .OrderBy(port => (Rules.Chart.Aim(port) - from).Length);
        var nearby = RivalCruisingGrounds(rival, passages).Take(3).ToArray();
        if (nearby.Length > 0 && rival.Goal == RivalGoal.Hunt) return nearby[0];
        return nearby.Length == 0 ? RivalShelter(rival, vessel.Position, vessel.From) : nearby[RivalPick(nearby.Length)];
    }

    private string OpenRivalMarket(Rival rival, Vessel vessel, string fallback)
    {
        var markets = State.Ports.Keys.Where(port => port != vessel.From && RivalHaven(rival, port));
        var source = State.Ports[vessel.From];
        return markets.MaxBy(port =>
        {
            var destination = State.Ports[port];
            var distance = (Rules.Chart.Aim(port) - vessel.Position).Length;
            var gain = Goods.Max(good => PriceAt(port, good, destination.Stores[good] + 4) - PriceAt(vessel.From, good, source.Stores[good]));
            return (gain + 20) / (1200 + distance);
        }) ?? fallback;
    }

    private void BuyRivalCargo(Rival rival, Vessel vessel)
    {
        var origin = State.Ports[vessel.From];
        var destination = State.Ports[vessel.To];
        var room = Math.Floor(Math.Min(Rules.Ships[vessel.Kind].Hold - vessel.Laden, 16 + Profile(rival).Cunning * 3));
        if (room < 1) return;
        var goods = Goods.Where(g => origin.Stores[g] > Town(vessel.From).Stores[g].Usual * .50)
            .Select(g => (Good: g, Gain: RivalBid(vessel.To, g, destination.Stores[g] + 4) - PriceAt(vessel.From, g, origin.Stores[g])))
            .Where(row => row.Gain > 0).OrderByDescending(row => row.Gain).ToArray();
        foreach (var row in goods)
        {
            var good = row.Good;
            var bought = 0;
            var reserve = Town(vessel.From).Stores[good].Usual * .50;
            while (room >= 1 && origin.Stores[good] - 1 >= reserve)
            {
                var price = PriceAt(vessel.From, good, origin.Stores[good]);
                if (price > rival.Fortune - 25 || RivalBid(vessel.To, good, destination.Stores[good] + bought + 1) <= price) break;
                origin.Stores[good]--;
                origin.Purse += price;
                rival.Fortune -= price;
                vessel.Cargo[good] = vessel.Cargo.GetValueOrDefault(good) + 1;
                bought++;
                room--;
            }
        }
    }

    private double RivalBid(string port, Good good, double stock) => PriceAt(port, good, stock) * Rules.Data.Trade.Pays;

    private bool ArriveRival(Vessel vessel)
    {
        if (RivalOf(vessel) is not { } rival) return false;
        var at = vessel.To;
        var profile = Profile(rival);
        rival.Trips++;
        rival.Port = IsPort(at) ? at : NearestHarbour(Rules.Chart.Aim(at));
        vessel.SailsOn = Day + (IsPort(at) ? 3 + 6 * RivalRoll() : .5 + 2 * RivalRoll());
        if (!RivalHaven(rival, at)) return true;

        var port = State.Ports[at];
        var ashore = Math.Min(vessel.Gold, Math.Floor(vessel.Gold * .8));
        if (ashore > 0)
        {
            rival.Fortune += ashore;
            vessel.Gold -= ashore;
        }
        var traded = 0.0;
        foreach (var (good, tons) in vessel.Cargo)
        {
            var price = Math.Min(port.Purse, RivalBid(at, good, port.Stores[good]) * tons);
            port.Purse -= price;
            rival.Fortune += price;
            traded += price;
        }
        if (traded >= 1)
        {
            var verb = rival.RaidsSincePort > 0 ? "sold captured cargo" : "sold a cargo";
            ReportRival(rival, $"{profile.Name} {verb} for {traded:0} pesos at {PlaceName(at)}.");
        }
        if (rival.RaidsSincePort > 0)
            foreach (var peer in State.Rivals.Where(peer => peer != rival && RivalShip(peer) is { Lying: true } visitor && visitor.From == at))
                TestRivalClaim(rival, peer, vessel);
        rival.RaidsSincePort = 0;
        RefitRival(rival, vessel, at);
        RivalPortHabit(rival, vessel);
        if (rival.Status != RivalStatus.Active) return true;

        if (rival.Goal == RivalGoal.Hide) vessel.SailsOn = Math.Max(vessel.SailsOn, Day + Math.Min(RivalRules.Month, 10 + (10 - profile.Boldness)));
        if (rival.Other is { } id && rival.Goal == RivalGoal.Ally && State.Rivals.Find(r => r.Id == id) is { } other &&
            RivalShip(other) is { Lying: true } company && company.From == at)
            MakeRivalPact(rival, other, at);

        if (rival.Fortune >= profile.RetirementFortune && rival.Trips >= 2)
            EndRival(rival, RivalStatus.Retired);
        return true;
    }

    private void RefitRival(Rival rival, Vessel vessel, string at)
    {
        var profile = Profile(rival);
        var port = State.Ports[at];
        var type = Rules.Ships[vessel.Kind];
        var yard = Town(at).Yard;
        var hasHullDamage = vessel.Hull < .92 || vessel.Sails < .88 || vessel.Guns < type.Guns;
        if (hasHullDamage && yard > 0 && rival.Fortune >= 10)
        {
            var price = Math.Max(10, yard * type.Price * RivalRules.RepairCost
                * ((1 - vessel.Hull) + (1 - vessel.Sails) * .6 + (type.Guns - vessel.Guns) / Math.Max(1.0, type.Guns) * .4));
            var paid = Math.Min(price, rival.Fortune);
            var share = paid / price;
            vessel.Hull += (1 - vessel.Hull) * share;
            vessel.Sails += (1 - vessel.Sails) * share;
            vessel.Guns += (int)Math.Floor((type.Guns - vessel.Guns) * share);
            rival.Fortune -= paid;
            port.Purse += paid;
            vessel.SailsOn = Math.Max(vessel.SailsOn, Day + Math.Ceiling(4 + paid / 80));
            rival.Refits++;
            ReportRival(rival, $"{profile.Name} paid {paid:0} pesos for repairs at {PlaceName(at)}.");
        }

        var fee = RivalRules.CrewCost * RivalSigningPay(rival);
        var needed = Math.Floor(type.Crew * (.56 + .038 * profile.Showmanship) - vessel.Crew);
        var affordable = Math.Floor(rival.Fortune / fee);
        var hands = Math.Floor(Math.Min(Math.Min(needed, affordable), Math.Min(port.Men, RivalRules.RecruitShare * (.5 + .09 * profile.Loyalty) * RivalRecruiting(rival))));
        if (hands < 1) return;
        port.Men -= hands;
        vessel.Crew += hands;
        rival.Fortune = Math.Max(0, rival.Fortune - hands * fee);
        rival.Hires += (int)hands;
        ReportRival(rival, $"{hands:0} hands signed with {profile.Name} at {PlaceName(at)}.");
    }

    private void MakeRivalPact(Rival rival, Rival other, string port)
    {
        var us = Relation(rival, other);
        var them = Relation(other, rival);
        if (us.Respect >= 60 || them.Grudge >= 30) return;
        us.Respect = Math.Min(100, us.Respect + 40 + Profile(other).Loyalty * 3);
        them.Respect = Math.Min(100, them.Respect + 40 + Profile(rival).Loyalty * 3);
        ReportRival(rival, $"{Profile(rival).Name} and {Profile(other).Name} agreed to stand by one another at {PlaceName(port)}.");
        ReportRival(other, $"{Profile(other).Name} made common cause with {Profile(rival).Name} at {PlaceName(port)}.");
        var ours = RivalShip(rival);
        var theirs = RivalShip(other);
        if (ours is not null && theirs is not null)
        {
            var (poor, rich) = rival.Fortune < other.Fortune ? (rival, other) : (other, rival);
            if (poor.Fortune >= 80 || rich.Fortune < 280) return;
            const int loan = 80;
            poor.Fortune += loan;
            rich.Fortune -= loan;
        }
    }

    private bool RivalMayAttack(Vessel attacker, Vessel prey)
    {
        if (RivalOf(attacker) is not { } rival) return AtWar(attacker.Nation, RivalOf(prey)?.Patron ?? prey.Nation);
        var pardonedHunter = rival.Id == "hornigold" && rival.Patron == Nation.England;
        if (prey.Nation == rival.Patron || rival.Id == "hornigold" && prey.Nation == Nation.England ||
            pardonedHunter && prey.Trade != Trade.Pirate || !RivalWarrantAllows(rival, prey))
            return false;
        if (RivalOf(prey) is { } peer)
        {
            var relation = rival.Relations.GetValueOrDefault(peer.Id);
            return (pardonedHunter && rival.Goal == RivalGoal.Raid ||
                rival.Goal == RivalGoal.Feud && peer.Id == rival.Other || relation is { Grudge: >= 75 }) &&
                relation is not { Respect: >= 65 };
        }
        var profile = Profile(rival);
        return rival.Goal == RivalGoal.Raid && (prey.Trade == Trade.Merchant ||
            profile.Boldness >= 8 && prey.Trade == Trade.Warship && prey.Hull + .18 < attacker.Hull);
    }

    private double RivalBattleFactor(Vessel vessel) => RivalOf(vessel) is { } rival
        ? (.94 + Profile(rival).Cunning * .025 + Profile(rival).Boldness * .011) * RivalDiscipline(rival) : 1;

    internal bool RivalWantsPlayer(Rival rival)
    {
        if (rival.Encounters.Allied || Day < rival.Encounters.CanSailAfter || rival.ToPlayer.Respect >= 60 && rival.ToPlayer.Grudge < 50) return false;
        if (rival.Patron is { } patron && State.Flag is { Kind: Colours.Nation, Nation: var flying } && flying == patron) return false;
        if (rival.Patron == Nation.England && State.RoyalPardon == RoyalPardonAnswer.Accepted && HasPardon(Nation.England)) return false;
        if (rival.Id == "hornigold" && rival.Patron == Nation.England) return (Outlawed || State.RoyalPardon == RoyalPardonAnswer.Refused && Hostile(Nation.England))
            && rival.Goal is RivalGoal.Raid or RivalGoal.Hunt;
        return rival.Goal == RivalGoal.Hunt || rival.ToPlayer.Grudge >= 68 ||
            rival.Goal == RivalGoal.Raid && !Outlawed && Profile(rival).Boldness >= 6 && rival.ToPlayer.Fear < 60;
    }

    private void RivalTaken(Vessel winner, Vessel loser)
    {
        var champion = RivalOf(winner);
        var defeated = RivalOf(loser);
        if (champion is not null)
        {
            champion.Prizes++;
            champion.RaidsSincePort++;
            RivalWonHabit(champion, winner, loser);
            ReportRival(champion, $"{Profile(champion).Name} took the {loser.Name} off {Nearest(loser.Position)}.");
            if (defeated is not null)
            {
                var theirOpinion = Relation(defeated, champion);
                theirOpinion.Fear = Math.Min(100, theirOpinion.Fear + 35);
                theirOpinion.Grudge = Math.Min(100, theirOpinion.Grudge + 40);
                var opinion = Relation(champion, defeated);
                opinion.Respect = Math.Min(100, opinion.Respect + 15);
            }
        }
        if (defeated is null) return;
        var name = Profile(defeated).Name;
        var by = champion is null ? $"the {winner.Name}" : Profile(champion).Name;
        var mercy = champion is null ? .72 : .78 - Profile(champion).Cruelty * .065;
        var captive = RivalRoll() < mercy;
        EndRival(defeated, captive ? RivalStatus.Captured : RivalStatus.Lost, captive
            ? $"{name} was taken by {by} off {Nearest(loser.Position)}."
            : $"{name} died when {by} took the {loser.Name} off {Nearest(loser.Position)}.");
    }

    private void RivalGone(Vessel vessel, RivalStatus status = RivalStatus.Lost)
    {
        if (RivalOf(vessel) is { } rival) EndRival(rival, status);
    }

    internal void EndRival(Rival rival, RivalStatus status, string? report = null)
    {
        if (rival.Status == status) return;
        if (status == RivalStatus.Active) throw new ArgumentOutOfRangeException(nameof(status));
        var profile = Profile(rival);
        // The intended port can be hundreds of miles from where a ship actually fell.
        if (RivalShip(rival) is { } ship) rival.Port = NearestHarbour(ship.Position);
        RememberRivalCrew(rival, status);
        rival.Encounters.Allied = false;
        rival.Status = status;
        var place = rival.Port is { } port ? $" off {PlaceName(port)}" : "";
        rival.Vessel = null;
        var text = status switch
        {
            RivalStatus.Captured => $"{profile.Name} was taken{place}.",
            RivalStatus.Retired => $"{profile.Name} left the sea with {rival.Fortune:0} pesos.",
            RivalStatus.Recruited => $"{profile.Name} gave up command to serve with your company.",
            _ => $"{profile.Name} did not return from sea.",
        };
        ReportRival(rival, report ?? text);
    }

    private void ValidateRivals()
    {
        HashSet<string> names = [];
        HashSet<int> hulls = [];
        var next = 1;
        foreach (var rival in State.Rivals)
        {
            if (rival.ProfileKey is { } template && rival.Id != RackhamCompany && rival.Id != $"{template}-{next++}")
                throw new InvalidDataException("A replacement captain has an invalid number.");
            if (!names.Add(rival.Id) || !RivalRules.Cast.ContainsKey(rival.ProfileKey ?? rival.Id) || !Enum.IsDefined(rival.Goal) ||
                !Enum.IsDefined(rival.Status) || !IsPort(rival.Home) || rival.Port is { } port && !IsPort(port) ||
                rival.Fortune < 0 || rival.Prizes < 0 || rival.Trips < 0 || rival.Started < 0 || rival.Started > Day ||
                rival.Patron is { } patron && !IsCrown(patron) || rival.PlayerOff is { } sighting && !IsPort(sighting) ||
                rival.Id == RackhamCompany && rival.ProfileKey != "rackham" ||
                !double.IsFinite(rival.GreatHaul) || rival.GreatHaul < 0 || rival.EscapedHands is < 0 or > 6 ||
                rival.EscapedHands != 0 && (rival.Id != "rackham" || rival.Status is not (RivalStatus.Captured or RivalStatus.Lost)) ||
                (rival.Status == RivalStatus.Active) != rival.Vessel.HasValue ||
                rival.Vessel is { } id && (!hulls.Add(id) || State.Vessels.Find(v => v.Id == id) is not { Trade: Trade.Pirate }))
                throw new InvalidDataException("A rival career has invalid orders or a mismatched ship.");
        }
        if (State.NextRival != next)
            throw new InvalidDataException("The next replacement captain has an invalid number.");
        if (State.Rivals.Any(r => r.Other is { } other && !names.Contains(other) || r.Relations.Keys.Any(k => !names.Contains(k))))
            throw new InvalidDataException("A rival's account refers to an unknown captain.");
        if (State.RivalChronicle.Any(e => !names.Contains(e.RivalId) || e.Day < 0 || e.Day > Day))
            throw new InvalidDataException("A rival's recorded history has an invalid date or captain.");
    }
}
