namespace OnTheAccount.Sim;

/// <summary>Lost-city informant maps (QUEST-07), Colonel Mendoza hostage rescues (LOVE-04), wedding ceremonies (LOVE-05), and promotion ceremonies &amp; replays (ART-03).</summary>
public sealed partial class Career
{
    public const int LostCityCount = 4;
    public const int LostCityPieceCount = 4;
    public const int LostCityInformantPrice = 150;
    public const string MendozaName = "Colonel Mendoza";
    public const string MendozaShipName = "La Venganza";
    public const int MendozaRescueReward = 1500;

    private static readonly (string Name, string Subtitle, int Reward)[] LostCityCatalog =
    [
        ("Cíbola", "The Seven Cities of Gold", 12000),
        ("El Dorado", "The Gilded Kingdom", 13500),
        ("The Lost Aztec City", "Sun-carved plazas deep behind the coast", 14000),
        ("The Lost Incan City", "Terraced temples above the jungle ridge", 15000),
    ];

    private static readonly string[] LostCityPieceTitles =
    [
        "The Region",
        "The Distance",
        "The Bearing",
        "The Approach",
    ];

    public IReadOnlyList<LostCity> LostCities => State.LostCities;
    public IEnumerable<LostCity> LostCityCourses => State.LostCities.Where(c => c.Complete && !c.Discovered);
    public IEnumerable<LostCity> NearbyLostCities => State.LostCities.Where(city =>
        city.Pieces.Count >= 2 && !city.Discovered &&
        (AtLostCity(city) || CitySearchSites(city).Any(site => !city.SearchedApproaches.Contains(site) && AtCitySearchSite(site))));

    public KidnappingCase? ActiveKidnapping => State.Kidnapping is { Rescued: false } k ? k : null;
    public Vessel? MendozaVessel => ActiveKidnapping is { } k ? State.Vessels.Find(v => v.Id == k.VesselId) : null;
    public bool IsMendozaShip(Vessel vessel) => ActiveKidnapping is { } k && k.VesselId == vessel.Id;
    public bool IsPartnerKidnapped(PartnerProfile contact) => ActiveKidnapping is { } k && k.PartnerId == contact.Id;
    public bool WasPartnerRescued(PartnerProfile contact) => State.RescuedPartners.Contains(contact.Id);

    public IReadOnlyList<CeremonyRecord> Ceremonies => State.Ceremonies;
    public CeremonyRecord? LatestCeremony { get; private set; }
    public void AcknowledgeCeremony() => LatestCeremony = null;

    // Lost Cities (QUEST-07)

    private void DrawLostCities(ulong seed)
    {
        if (State.LostCities.Count > 0) return;
        var rng = new SimRandom(seed ^ 0x4C057C171E5A9B21UL);
        var chart = Rules.Chart;
        var marks = chart.Marks;
        var reserved = State.Treasures.Select(h => h.Mark)
            .Concat(State.RivalCaches.Select(c => c.Hunt.Mark))
            .Concat(State.Settlements.Select(s => s.Mark))
            .Concat(Coves.Select(c => c.Mark))
            .ToHashSet();

        var preferred = marks.Where(p => !p.Value.Offshore() && p.Value.Kind == "Landmark" && !reserved.Contains(p.Key))
            .OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key).ToList();
        var fallback = marks.Where(p => !p.Value.Offshore() && p.Value.Kind != "Landmark" && !reserved.Contains(p.Key))
            .OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key).ToList();

        void Shuffle(List<string> list)
        {
            for (var i = list.Count - 1; i > 0; i--)
            {
                var j = (int)(rng.NextULong() % (ulong)(i + 1));
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
        Shuffle(preferred);
        Shuffle(fallback);

        var pool = preferred.Concat(fallback).ToList();
        for (var i = 0; i < LostCityCount && pool.Count > 0; i++)
        {
            var mark = pool[0];
            pool.RemoveAt(0);
            var spot = marks[mark].Spot();
            var reference = marks.Keys
                .Where(k => k != mark && (marks[k].Spot() - spot).Length >= 180)
                .OrderBy(k => (marks[k].Spot() - spot).Length)
                .FirstOrDefault() ?? marks.Keys.First(k => k != mark);

            var spec = LostCityCatalog[i];
            State.LostCities.Add(new LostCity
            {
                Id = i,
                Name = spec.Name,
                Subtitle = spec.Subtitle,
                Mark = mark,
                Reference = reference,
                Reward = spec.Reward,
            });
        }
    }

    public IReadOnlyList<LostCityPiece> LostCityPieces(LostCity city)
    {
        if (!State.LostCities.Contains(city)) return [];
        var marks = Rules.Chart.Marks;
        var target = marks[city.Mark].Spot();
        var origin = marks[city.Reference].Spot();
        var delta = target - origin;
        var distance = Math.Floor(delta.Length / 100) * 100;
        var bearing = Angles.Wrap360(delta.Bearing);
        string[] clues =
        [
            $"Local guides place {city.Name} inland of {Nearest(target)}.",
            $"The ruins lie roughly {distance:N0}–{distance + 100:N0} metres from {PlaceName(city.Reference)}.",
            $"From {PlaceName(city.Reference)}, follow a bearing of {bearing:000}° ({CompassDirection(bearing)}).",
            $"Make landfall at {PlaceName(city.Mark)} to reach {city.Name}.",
        ];
        return Enumerable.Range(0, LostCityPieceCount).Select(i =>
        {
            var pos = city.Pieces.IndexOf(i);
            var informant = pos >= 0 && pos < city.Informants.Count ? InformantLabel(city.Informants[pos]) : null;
            return new LostCityPiece(i, LostCityPieceTitles[i], pos >= 0 ? clues[i] : null, informant);
        }).ToArray();
    }

    public string InformantLabel(string informantKey)
    {
        if (informantKey.StartsWith("port:", StringComparison.Ordinal))
        {
            var port = informantKey["port:".Length..];
            if (State.Ports.TryGetValue(port, out var p)) return $"{p.Governor} ({PlaceName(port)})";
        }
        if (State.Settlements.FirstOrDefault(s => s.Mark == informantKey) is { } s)
            return $"{s.Leader} ({s.Name})";
        if (informantKey.StartsWith("reunion:", StringComparison.Ordinal)
            && Rules.Data.Partners.FirstOrDefault(p => informantKey == $"reunion:{p.Id}") is { } partner)
            return $"{partner.Name} (reunion at {PlaceName(partner.Port)})";
        if (informantKey.StartsWith("contact:", StringComparison.Ordinal)
            && Rules.Data.Partners.FirstOrDefault(p => informantKey == $"contact:{p.Id}") is { } source)
            return $"{source.Name}’s correspondence";
        return informantKey;
    }

    private static string CompassDirection(double bearing) =>
        ((string[])["north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west"])[(int)Math.Round(Angles.Wrap360(bearing) / 45) % 8];

    public int LostCityInformantCost(bool mission) =>
        (mission ? Tier(Gear.Relic) : Tier(Gear.Artifact)) > 0 ? 0 : LostCityInformantPrice;

    public LostCity? NextLostCityForInformant(string informantKey) =>
        State.LostCities.FirstOrDefault(c => !c.Discovered && !c.Complete && !c.Informants.Contains(informantKey));

    public string? CannotAskSettlementLostCity(Settlement settlement)
    {
        if (Retired || !CanSave) return "Settle the present business first.";
        if (VisitingSettlement != settlement) return "Visit the settlement ashore first.";
        if (settlement.Kind is not (SettlementKind.Village or SettlementKind.Mission))
            return "Only indigenous village chiefs and mission abbots keep lost-city maps.";
        if (State.LostCities.All(c => c.Discovered || c.Complete))
            return "All four lost-city maps are already complete.";
        if (NextLostCityForInformant(settlement.Mark) is null)
            return $"{settlement.Leader} has already shared every ruin chart they know.";
        var cost = LostCityInformantCost(settlement.Kind == SettlementKind.Mission);
        return Purse < cost ? $"A trade gift of {cost} pesos is needed (or carry an {(settlement.Kind == SettlementKind.Mission ? "holy relic" : "native artifact")})." : null;
    }

    public Reply AskSettlementForLostCity(Settlement settlement)
    {
        if (CannotAskSettlementLostCity(settlement) is { } why) return Reply.No(why);
        return GrantLostCityPiece(settlement.Mark, $"{settlement.Leader} at {settlement.Name}", settlement.Kind == SettlementKind.Mission);
    }

    public string? CannotAskIndependentPortLostCity()
    {
        if (Retired || !CanSave) return "Settle the present business first.";
        if (Here is not { Independent: true }) return "Ask at an independent indigenous settlement.";
        if (State.LostCities.All(c => c.Discovered || c.Complete))
            return "All four lost-city maps are already complete.";
        var key = $"port:{State.InPort}";
        if (NextLostCityForInformant(key) is null)
            return $"{HerePort.Governor} has already shared every ruin chart they know.";
        var cost = LostCityInformantCost(mission: false);
        return Purse < cost ? $"A trade gift of {cost} pesos is needed (or carry a native artifact)." : null;
    }

    public Reply AskIndependentPortForLostCity()
    {
        if (CannotAskIndependentPortLostCity() is { } why) return Reply.No(why);
        return GrantLostCityPiece($"port:{State.InPort}", $"{HerePort.Governor} at {PlaceName(State.InPort!)}", mission: false);
    }

    private Reply GrantLostCityPiece(string informantKey, string informantLabel, bool mission, bool gift = false)
    {
        var city = NextLostCityForInformant(informantKey)!;
        var nextPiece = Enumerable.Range(0, LostCityPieceCount).First(i => !city.Pieces.Contains(i));
        var cost = gift ? 0 : LostCityInformantCost(mission);
        if (cost > 0) Spend(cost);
        city.Pieces.Add(nextPiece);
        city.Informants.Add(informantKey);
        var pieceName = LostCityPieceTitles[nextPiece];
        var tail = city.Complete
            ? $" All four pieces are assembled — plot a course to {PlaceName(city.Mark)} to claim {city.Name}!"
            : $" ({city.Pieces.Count} of {LostCityPieceCount} pieces).";
        var text = $"{informantLabel} draws a lost-city map fragment ({pieceName}) for {city.Name}.{tail}";
        Note(LogKind.Name, text);
        return Reply.Yes(text);
    }

    public bool AtLostCity(LostCity city) =>
        State.LostCities.Contains(city) && city.Pieces.Count >= 2 && !city.Discovered && CanSave && AtSea && Player.Fate == Fate.Afloat &&
        Rules.Chart.Marks.TryGetValue(city.Mark, out var mark) &&
        ((Rules.Chart.Aim(city.Mark) - Player.Position).Length <= SettlementRange || (mark.Spot() - Player.Position).Length <= SettlementRange);

    public Reply DiscoverLostCity(LostCity city) => DiscoverLostCity(city, null);

    private Reply DiscoverLostCity(LostCity city, string? route)
    {
        if (!AtLostCity(city)) return Reply.No("Follow at least two map fragments and anchor off the correct approach.");
        if (Player.Crew < Flagship.MinCrew) return Reply.No("You have too few hands to spare for a landing party.");

        city.Discovered = true;
        city.DiscoveredDay = Day;
        Pass(route == "followed the ridge" ? 1.5 : 1);
        Company.Chest += city.Reward;
        State.Deeds.Plunder += city.Reward;
        GiveWord(5, $"You uncovered the ruins of {city.Name}");

        RecordCeremony(
            CeremonyKind.LostCity,
            $"Discovery of {city.Name}",
            State.Captain,
            PlaceName(city.Mark),
            [
                $"Following {city.Pieces.Count} map fragments, your landing party {(route ?? "pushed inland")} from {PlaceName(city.Mark)}.",
                $"Through the canopy rose {city.Name} — {city.Subtitle.ToLowerInvariant()}, untouched by European fleets.",
                $"Your crew carried {city.Reward:N0} pesos in worked gold and relics back to the boats of the {State.Flagship}.",
            ]);

        var text = $"You discovered {city.Name} at {PlaceName(city.Mark)} and recovered {city.Reward:N0} pesos!";
        Note(LogKind.Name, text);
        RecordFame();
        return Reply.Yes(text);
    }

    // Colonel Mendoza Sweetheart Kidnapping Rescue (LOVE-04)

    public string? CannotTriggerKidnapping(PartnerProfile contact)
    {
        if (!Rules.Data.Partners.Contains(contact)) return "That contact does not exist.";
        if (ActiveKidnapping is not null) return $"{MendozaName} is already at sea with a captive.";
        if (State.RescuedPartners.Contains(contact.Id)) return $"{contact.Name} has already been rescued from {MendozaName}.";
        var record = PartnerRecord(contact);
        if (record is null || record.Betrayed || record.Relationship is Relationship.Acquaintance or Relationship.Confidant or Relationship.Friends or Relationship.Estranged)
            return $"You must be courting or committed to {contact.Name} first.";
        return null;
    }

    public Reply TriggerKidnapping(PartnerProfile contact)
    {
        if (CannotTriggerKidnapping(contact) is { } why) return Reply.No(why);
        var (fromPort, toPort) = ChooseMendozaRoute(contact.Port);
        var shipKind = Rules.Ships["fast_galleon"];
        var vessel = new Vessel
        {
            Id = State.NextVessel++,
            Name = MendozaShipName,
            Kind = "fast_galleon",
            Nation = Nation.Spain,
            Trade = Trade.Warship,
            Temper = "hunter",
            Wits = 2.5,
            From = fromPort,
            To = toPort,
            Way = [],
            Along = 0,
            Position = Rules.Chart.Places[fromPort],
            Cargo = new Dictionary<Good, double> { [Good.Luxuries] = 8, [Good.Provisions] = 10 },
            Gold = 2400,
            Crew = Math.Round(shipKind.Crew * 0.85),
            Guns = shipKind.Guns,
            Hull = 1,
            Sails = 1,
            SailsOn = Day,
            Lying = false,
            Ship = -1,
        };
        BeginVoyage(vessel);
        // Move Mendoza slightly offshore so he is immediately under way at sea.
        vessel.Along = Math.Min(260, Math.Max(60, Rules.Chart.StillToSail(toPort, Rules.Chart.Places[fromPort]) * 0.12));
        vessel.Position = Reached(vessel, out _);
        State.Vessels.Add(vessel);

        State.Kidnapping = new KidnappingCase
        {
            PartnerId = contact.Id,
            CaptorName = MendozaName,
            VesselId = vessel.Id,
            VesselName = vessel.Name,
            FromPort = fromPort,
            ToPort = toPort,
            LeadGiven = false,
            StartedDay = Day,
            Rescued = false,
            RescuedDay = 0,
        };

        var msg = $"Urgent word from {PlaceName(contact.Port)}: {MendozaName} has kidnapped {contact.Name} aboard the {vessel.Name}! Call on the governor of {PlaceName(contact.Port)} for a sailing lead.";
        Note(LogKind.Name, msg);
        return Reply.Yes(msg);
    }

    private (string From, string To) ChooseMendozaRoute(string partnerPort)
    {
        var origin = Rules.Chart.Places[partnerPort];
        var spanish = Homes(Nation.Spain).Where(p => p != partnerPort && IsActivePort(p)).ToArray();
        var pool = spanish.Length >= 2 ? spanish : ActivePorts.Where(p => p != partnerPort).ToArray();
        var from = pool.OrderBy(p => (Rules.Chart.Places[p] - origin).Length).First();
        var to = pool.Where(p => p != from)
            .OrderBy(p => Math.Abs((Rules.Chart.Places[p] - Rules.Chart.Places[from]).Length - 2200))
            .First();
        return (from, to);
    }

    public bool CanAskGovernorKidnappingLead()
    {
        if (ActiveKidnapping is not { } k || State.InPort is not { } here || MendozaVessel is null) return false;
        var profile = Rules.Data.Partners.FirstOrDefault(p => p.Id == k.PartnerId);
        if (profile is null) return false;
        if (here == profile.Port || here == RescueShorePort) return true;
        var portNation = RulerOf(profile.Port);
        return IsCrown(portNation) && RulerOf(here) == portNation;
    }

    public Reply AskGovernorKidnappingLead()
    {
        if (!CanAskGovernorKidnappingLead()) return Reply.No("The governor here has no word of Colonel Mendoza.");
        var k = ActiveKidnapping!;
        var vessel = MendozaVessel!;
        var profile = Rules.Data.Partners.Single(p => p.Id == k.PartnerId);
        k.FromPort = vessel.From;
        k.ToPort = vessel.To;
        k.LeadGiven = true;
        if (RescueShorePort is { } refuge)
        {
            var trail = $"{profile.Name} is held in the bonded store at {PlaceName(refuge)} through {ReportDay(k.ShoreUntil):d MMMM}.";
            Note(LogKind.Name, trail);
            return Reply.Yes(trail);
        }
        var msg = $"{HerePort.Governor} confirms {MendozaName} carried {profile.Name} aboard the {k.VesselName}, sailing from {PlaceName(k.FromPort)} to {PlaceName(k.ToPort)}. Plot an interception on your chart!";
        Note(LogKind.Name, msg);
        return Reply.Yes(msg);
    }

    private bool ArrivedMendoza(Vessel vessel)
    {
        if (ActiveKidnapping is not { } k || k.VesselId != vessel.Id) return false;
        if (vessel.Ship >= 0)
        {
            var ship = World.Find(vessel.Ship)!;
            (vessel.Hull, vessel.Sails, vessel.Crew, vessel.Guns) = (ship.Hull, ship.Sails, ship.Crew, ship.Guns);
            World.Remove(ship);
            near.Remove(ship.Id);
            vessel.Ship = -1;
        }

        var current = vessel.To;
        vessel.From = current;
        vessel.Position = Rules.Chart.Places[current];
        vessel.Way = [];
        vessel.Along = 0;
        vessel.Lying = true;
        vessel.SailedOn = null;
        vessel.SailsOn = Day + 35;
        k.ShoreUntil = vessel.SailsOn;
        k.FromPort = current;
        k.ToPort = current;
        Note(LogKind.Name, $"{MendozaName} brought his captive ashore at {PlaceName(current)}. The ship will lie there for 35 days.");
        return true;
    }

    private void DepartRescuePort(Vessel vessel, KidnappingCase k)
    {
        var current = k.ToPort;
        k.ShoreUntil = 0;
        var spanish = Homes(Nation.Spain).Where(p => p != current && IsActivePort(p)).ToArray();
        var pool = spanish.Length > 0 ? spanish : ActivePorts.Where(p => p != current).ToArray();
        var next = pool.OrderBy(p => Math.Abs((Rules.Chart.Places[p] - Rules.Chart.Places[current]).Length - 2200)).First();
        vessel.From = current;
        vessel.To = next;
        (vessel.Hull, vessel.Sails) = (1, 1);
        vessel.Lying = false;
        BeginVoyage(vessel);
        k.FromPort = current;
        k.ToPort = next;
        k.LeadGiven = true;
        Note(LogKind.Name, $"{MendozaName} sailed from {PlaceName(current)} for {PlaceName(next)}.");
    }

    private bool RescueFromMendoza(Vessel vessel, bool byPlayer, string? shore = null, bool sunk = false)
    {
        if (ActiveKidnapping is not { } k || k.VesselId != vessel.Id) return false;
        if (!byPlayer)
        {
            var escaped = Rules.Data.Partners.Single(p => p.Id == k.PartnerId);
            State.Kidnapping = null;
            Note(LogKind.Name, $"{escaped.Name} escaped in a boat and returned to {PlaceName(escaped.Port)}. The watch handled the pursuit.");
            return false;
        }

        var profile = Rules.Data.Partners.Single(p => p.Id == k.PartnerId);
        k.Rescued = true;
        k.RescuedDay = Day;
        k.ShoreUntil = 0;
        State.RescuedPartners.Add(profile.Id);

        if (PartnerRecord(profile) is { } record && record.LetterRead && Day >= record.CrisisStarts)
            record.Helped = true;

        Company.Chest += MendozaRescueReward;
        State.Deeds.Plunder += MendozaRescueReward;
        GiveWord(5, $"You rescued {profile.Name} from {MendozaName}");
        var homeNation = RulerOf(profile.Port);
        if (IsCrown(homeNation)) Please(homeNation, 8, $"You defeated {MendozaName} and rescued {profile.Name}");

        var governor = State.Ports[profile.Port].Governor;
        RecordCeremony(
            CeremonyKind.Rescue,
            $"Rescue of {profile.Name}",
            governor,
            PlaceName(profile.Port),
            [
                shore is not null ? $"You opened the bonded store at {PlaceName(shore)} and led {profile.Name} out through the loading yard."
                    : sunk ? $"Your crew launched a boat when the {k.VesselName} went down and picked up {profile.Name} from a drifting spar."
                    : $"You ran down the {k.VesselName} off {Nearest(vessel.Position)} and brought {profile.Name} safely onto the quarterdeck.",
                $"{profile.Name} will meet you at {PlaceName(profile.Port)} when you are both ashore.",
                $"{governor} of {PlaceName(profile.Port)} honoured your voyage with {MendozaRescueReward:N0} pesos and a lasting debt of gratitude.",
            ],
            partnerId: profile.Id);

        Note(LogKind.Name, $"{profile.Name} is safe. {MendozaRescueReward:N0} pesos paid to the chest. Reunite at {PlaceName(profile.Port)}.");
        RecordFame();
        return true;
    }

    private void TendAdventure()
    {
        if (ActiveKidnapping is { ShoreUntil: > 0 } waiting && waiting.ShoreUntil <= Day && MendozaVessel is { Lying: true } ship)
            DepartRescuePort(ship, waiting);
        // Begin abductions at sea, outside shore conversations.
        if (!AtSea || ActiveKidnapping is not null) return;
        var rng = new SimRandom(State.Luck ^ (ulong)State.Calendar * 0x9E3779B97F4A7C15UL ^ 0xA1B2C3D4E5F60718UL);
        foreach (var profile in Rules.Data.Partners)
        {
            if (CannotTriggerKidnapping(profile) is not null) continue;
            var record = PartnerRecord(profile)!;
            var ripe = record.Relationship == Relationship.Partners
                || record is { Relationship: Relationship.Courtship, LetterRead: true } && Day >= record.CrisisStarts + 14;
            if (!ripe) continue;
            if (rng.Chance(0.12))
            {
                TriggerKidnapping(profile);
                break;
            }
        }
    }

    // Ceremonies & Replays (LOVE-05, ART-03)

    private CeremonyRecord RecordCeremony(
        CeremonyKind kind, string title, string officiant, string place, string[] lines,
        Nation? nation = null, int? rank = null, string? partnerId = null)
    {
        var record = new CeremonyRecord(
            State.NextCeremony++, kind, title, officiant, place, Day, lines, nation, rank, partnerId, State.Captain);
        State.Ceremonies.Add(record);
        LatestCeremony = record;
        return record;
    }

    internal CeremonyRecord RecordPromotionCeremony(Nation nation, int rankLevel, RankData rank, string governor, string port, int landGranted = 0)
    {
        var portName = PlaceName(port);
        var nationName = The(nation);
        var landLine = landGranted > 0
            ? $"By royal grant, {governor} also deeds you {landGranted:N0} acres of land ({With(nation).LandAcres:N0} acres held under {nationName})."
            : $"Your officers raise their hats on the quay as the colours of {nationName} break at the masthead of the {State.Flagship}.";
        string[] lines =
        [
            $"The battery at {portName} fires a harbour salute as your boat pulls up to the governor’s steps.",
            $"{governor} unrolls the royal patent before the assembled captains and reads your commission aloud: {State.Captain} is hereby raised to {rank.Title} of {nationName}.",
            $"Receiving the insignia and ribbon of office, you accept the crown’s charge — {rank.Benefit}.",
            landLine,
        ];
        return RecordCeremony(
            CeremonyKind.Promotion,
            $"Investiture as {rank.Title} of {nationName}",
            governor,
            portName,
            lines,
            nation: nation,
            rank: rankLevel);
    }

    internal CeremonyRecord RecordWeddingCeremony(PartnerProfile contact)
    {
        var portName = PlaceName(contact.Port);
        var portPos = Rules.Chart.Places[contact.Port];
        var officiant = State.Settlements
            .Where(s => s.Kind == SettlementKind.Mission)
            .OrderBy(s => (Rules.Chart.Marks[s.Mark].Spot() - portPos).Length)
            .Select(s => s.Leader)
            .FirstOrDefault() ?? "Father Sebastián";
        var rescuedNote = State.RescuedPartners.Contains(contact.Id)
            ? $"The guests still speak of how you hunted down {MendozaName} to bring {contact.Name} home safely."
            : $"Friends from {portName} and {PlaceName(contact.Correspondent)} fill the chapel overlooking the anchorage.";
        string[] lines =
        [
            $"Bells ring out across {portName} as the chapel doors open above the harbour.",
            $"{officiant} stands before the altar and calls forward Captain {State.Captain} and {contact.Name} to exchange their vows before officers, neighbours, and the port watch.",
            rescuedNote,
            $"With the vows sealed and rings exchanged, {officiant} pronounces you married. Down in the roadstead, the {State.Flagship} answers with a celebratory salute.",
        ];
        return RecordCeremony(
            CeremonyKind.Wedding,
            $"Wedding of {State.Captain} and {contact.Name}",
            officiant,
            portName,
            lines,
            partnerId: contact.Id);
    }

    public IEnumerable<CeremonyRecord> PromotionCeremonies => State.Ceremonies.Where(c => c.Kind == CeremonyKind.Promotion);
    public CeremonyRecord? WeddingCeremony => State.Ceremonies.LastOrDefault(c => c.Kind == CeremonyKind.Wedding);

    // Save Upgrade & Validation

    private void UpgradeAdventure()
    {
        if (State.LostCities.Count == 0) DrawLostCities(State.Luck);
        if (State.NextCeremony <= 0) State.NextCeremony = 1;
        if (State.Ceremonies.Count > 0)
            State.NextCeremony = Math.Max(State.NextCeremony, State.Ceremonies.Max(c => c.Id) + 1);
    }

    private void ValidateAdventure()
    {
        var marks = Rules.Chart.Marks;
        var seenCityIds = new HashSet<int>();
        var seenCityMarks = new HashSet<string>();
        if (State.LostCities.Count != LostCityCount)
            throw new InvalidDataException("The lost-city registry is incomplete.");
        foreach (var city in State.LostCities)
        {
            if (city.Id is < 0 or >= LostCityCount || !seenCityIds.Add(city.Id) ||
                string.IsNullOrWhiteSpace(city.Name) || string.IsNullOrWhiteSpace(city.Subtitle) ||
                city.Reward <= 0 || !seenCityMarks.Add(city.Mark) ||
                !marks.TryGetValue(city.Mark, out var target) || target.Offshore() ||
                !marks.ContainsKey(city.Reference) || city.Reference == city.Mark ||
                city.Pieces.Any(p => p is < 0 or >= LostCityPieceCount) ||
                city.Pieces.Distinct().Count() != city.Pieces.Count ||
                city.Informants.Count != city.Pieces.Count ||
                city.Informants.Any(string.IsNullOrWhiteSpace) ||
                city.Informants.Distinct().Count() != city.Informants.Count ||
                !double.IsFinite(city.DiscoveredDay) || city.DiscoveredDay < 0 || city.DiscoveredDay > Day ||
                city.SearchedApproaches.Any(key => !marks.TryGetValue(key, out var spot) || spot.Offshore() || key == city.Mark) ||
                city.Discovered && city.Pieces.Count < 2)
                throw new InvalidDataException("A lost-city map record is invalid.");
        }

        foreach (var id in State.RescuedPartners)
            if (!Rules.Data.Partners.Any(p => p.Id == id))
                throw new InvalidDataException("A rescued partner record is unknown.");

        if (State.Kidnapping is { } k)
        {
            if (!Rules.Data.Partners.Any(p => p.Id == k.PartnerId) ||
                !State.Partners.Any(p => p.Id == k.PartnerId) ||
                string.IsNullOrWhiteSpace(k.CaptorName) || string.IsNullOrWhiteSpace(k.VesselName) ||
                !IsPort(k.FromPort) || !IsPort(k.ToPort) ||
                !double.IsFinite(k.StartedDay) || k.StartedDay < 0 || k.StartedDay > Day ||
                !double.IsFinite(k.RescuedDay) || k.RescuedDay < 0 || k.RescuedDay > Day || !double.IsFinite(k.ShoreUntil) || k.ShoreUntil < 0)
                throw new InvalidDataException("The kidnapping record is invalid.");
            if (k.Rescued)
            {
                if (k.RescuedDay < k.StartedDay || !State.RescuedPartners.Contains(k.PartnerId))
                    throw new InvalidDataException("A resolved kidnapping record is inconsistent.");
            }
            else if (State.Vessels.Find(v => v.Id == k.VesselId) is not { } ship ||
                ship.Lying != (k.ShoreUntil > 0) || ship.Lying && (ship.From != k.ToPort || ship.SailsOn != k.ShoreUntil))
                throw new InvalidDataException("The rescue vessel does not match the reported whereabouts.");
        }

        if (!State.PartnerReunions.IsSubsetOf(State.RescuedPartners))
            throw new InvalidDataException("A reunion record has no corresponding rescue.");

        var seenCeremonies = new HashSet<int>();
        foreach (var c in State.Ceremonies)
        {
            if (c.Id < 1 || c.Id >= State.NextCeremony || !seenCeremonies.Add(c.Id) ||
                !Enum.IsDefined(c.Kind) || string.IsNullOrWhiteSpace(c.Title) ||
                string.IsNullOrWhiteSpace(c.Officiant) || string.IsNullOrWhiteSpace(c.Place) ||
                c.Lines is not { Length: > 0 } || c.Lines.Any(string.IsNullOrWhiteSpace) ||
                !double.IsFinite(c.Day) || c.Day < 0 || c.Day > Day ||
                c.Nation is { } n && !IsCrown(n) ||
                c.Rank is { } r && (r < 1 || r > Rules.Data.Service.Ranks.Length) ||
                c.PartnerId is { } pid && !Rules.Data.Partners.Any(p => p.Id == pid))
                throw new InvalidDataException("A recorded ceremony is invalid.");
        }
    }
}
