namespace OnTheAccount.Sim;

/// <summary>Advice heard ashore, with an optional harbour to look up on the chart.</summary>
public sealed record TavernAdvice(string Text, string? Port = null);

public sealed partial class CareerState
{
    public Dictionary<Nation, int> TavernRecognizedRanks { get; init; } = [];
    public int TavernRecognizedPirateRank { get; set; }
    public string? TravelerReportTaken { get; set; }
    public HashSet<string> TravelerReportsTaken { get; init; } = [];
}

public sealed partial class Career
{
    private const double WeakEconomyWealth = 60;

    private string? BartenderPort => Retired || Scene is not null || Spoils is not null || World.Engagement is not null
        ? null : State.InPort ?? (CanVisitUnderCover(Giver.Tavern) ? CoverPort : null);

    public bool CanConsultBartender => BartenderPort is not null;

    /// <summary>One-time personal acknowledgment for a newly earned commission/promotion or improved Top Ten pirate rank. Pure peek.</summary>
    public string? PendingTavernRecognition()
    {
        if (BartenderPort is not { } here) return null;
        var hereNation = Town(here).Nation;
        var promoted = Crowns
            .Where(n => With(n).Rank > State.TavernRecognizedRanks.GetValueOrDefault(n))
            .OrderByDescending(n => With(n).Rank)
            .ThenByDescending(n => n == hereNation)
            .ThenBy(n => n)
            .ToArray();
        var currentPirateRank = PlayerPirateRank;
        var recognizedPirateRank = State.TavernRecognizedPirateRank > 0 ? State.TavernRecognizedPirateRank : currentPirateRank;
        var improvedPirateRank = currentPirateRank < recognizedPirateRank;
        if (promoted.Length == 0 && !improvedPirateRank) return null;

        List<string> lines = [];
        if (promoted.Length > 0)
        {
            var crown = promoted[0];
            var rank = RankOf(crown)!;
            lines.Add(With(crown).Rank == 1
                ? $"Word of your new letter of marque as {rank.Title} of {The(crown)} has reached {Town(here).Tavern}."
                : $"The regulars raise a glass to your promotion to {rank.Title} of {The(crown)}.");
        }
        if (improvedPirateRank)
            lines.Add($"Captains along the quay say you’ve climbed to #{currentPirateRank} among the Top Ten.");
        return string.Join(" ", lines);
    }

    /// <summary>Consume any pending one-time promotion or Top Ten tavern recognition without exhausting advice topics.</summary>
    public string? AcknowledgeTavernRecognition()
    {
        var message = PendingTavernRecognition();
        if (message is null) return null;
        foreach (var nation in Crowns)
        {
            var rank = With(nation).Rank;
            if (rank > State.TavernRecognizedRanks.GetValueOrDefault(nation))
                State.TavernRecognizedRanks[nation] = rank;
        }
        var currentPirateRank = PlayerPirateRank;
        if (State.TavernRecognizedPirateRank == 0 || currentPirateRank < State.TavernRecognizedPirateRank)
            State.TavernRecognizedPirateRank = currentPirateRank;
        return message;
    }

    /// <summary>Point to work, a commission, or a useful service the captain can use in this port.</summary>
    public TavernAdvice? BartenderService()
    {
        if (BartenderPort is not { } here) return null;
        var town = Town(here);
        if (UnderCover)
        {
            var supplies = QuoteCoverProvisions();
            if (supplies is { Blocked: null })
                return new($"The merchant will send provisions to your boat at {supplies.Cost:N0} pesos a ton. Ask while your papers still hold.", here);
            return new("Keep your head down. Listen for a harbour report in the tavern before you go back to the boat.", here);
        }

        var nation = town.Nation;
        if (!town.Haven && IsCrown(nation) && NextRank(nation) is { } rank && WhyNoHonour(nation) is null)
        {
            var price = LetterPrice(nation);
            var fee = price > 0 ? $" Bring {price:N0} pesos for the commission." : "";
            return new($"Speak to {LowerThe(State.Ports[here].Governor)} about the rank of {rank.Title}.{fee}", here);
        }

        if (Offers.FirstOrDefault(offer => CannotTake(offer) is null) is { } work)
        {
            var contact = work.Giver switch
            {
                Giver.Governor => LowerThe(State.Ports[here].Governor),
                Giver.Merchant => "the merchant",
                Giver.Officer when work.Sponsor is { } officer => OfficerRules.Roster[officer].Name,
                _ => "the people in the corner",
            };
            return new($"Speak to {contact} about this work. {work.Title} pays {work.Pay:N0} pesos.", here);
        }

        if (Willing > 0 && Berths > 0)
            return new($"There are {Math.Min(Willing, Berths)} hands you could take on here. Ask them before you sail.", here);
        if (town.Yard > 0 && (Player.Hull < 1 || Player.Sails < 1 || Player.Guns < Flagship.Guns))
            return new("Show your damage to the shipwright before you sail.", here);
        var food = Ask(here, Good.Provisions);
        if (food.Store < 1)
            return new("The merchant's store is short of provisions. Check the chart for another harbour's market report before you sail.", here);
        if (LowFoodWarning)
            return new($"Your larder is low. The merchant has provisions at {food.Buy:N0} pesos a ton before you put to sea.", here);
        if (!town.Haven && !town.Independent && IsCrown(nation) && State.Ports[here].Wealth < WeakEconomyWealth)
        {
            var foodNote = food.Store >= 1
                ? $" The merchant still has provisions at {food.Buy:N0} pesos a ton."
                : " The merchant's store is short of provisions as well.";
            return new($"Trade has dried up in {PlaceName(here)} with the town purse nearly bare. Speak to {LowerThe(State.Ports[here].Governor)} about rebuilding prosperity or bringing in a new governor.{foodNote}", here);
        }
        if (State.Ports[here].Wealth >= 4500 && BartenderRegionalOpportunity() is { } regional)
            return regional;
        return new($"The merchant has provisions at {food.Buy:N0} pesos a ton. Ask after his cargo orders while you're there.", here);
    }

    /// <summary>
    /// Regional demographic and raid hints in non-pirate crown towns when no urgent supplies problem dominates (WLD-083).
    /// Points only to an actual available sponsor (pirate haven, settler mayor/abbot, or nearby village chief).
    /// </summary>
    public TavernAdvice? BartenderRegionalOpportunity()
    {
        if (BartenderPort is not { } here || UnderCover) return null;
        var town = Town(here);
        if (town.Haven || !IsCrown(town.Nation)) return null;
        var port = State.Ports[here];
        var active = ActivePorts.ToArray();
        if (active.Length == 0) return null;
        var meanPop = active.Average(k => (double)State.Ports[k].Population);
        var herePos = Rules.Chart.Places[here];

        // 1. Wealthy town -> suggest a pirate haven sponsor that can actually commission a raid on this harbour.
        if (port.Wealth >= 4500)
        {
            var minorHaven = State.Settlements
                .Where(s => s.Kind == SettlementKind.Haven && Day >= s.RaidCooldownUntil &&
                            HavenRaidTargets(Rules.Chart.Aim(s.Mark)).Take(2).Contains(here))
                .OrderBy(s => (Rules.Chart.Aim(s.Mark) - herePos).Length)
                .FirstOrDefault();
            if (minorHaven is not null)
                return new($"Trade has filled {PlaceName(here)}’s vaults ({port.Wealth:N0} pesos). {minorHaven.Leader} at {minorHaven.Name} will outfit raiders against this port for {HavenRaidCost(here):N0} pesos.", minorHaven.Mark);

            var majorHaven = active
                .Where(k => Town(k).Haven && HavenRaidTargets(Rules.Chart.Places[k]).Take(3).Contains(here))
                .OrderBy(k => (Rules.Chart.Places[k] - herePos).Length)
                .FirstOrDefault();
            if (majorHaven is not null)
                return new($"Trade has filled {PlaceName(here)}’s vaults ({port.Wealth:N0} pesos). The haven keeper at {PlaceName(majorHaven)} outfits raiders against this port for {HavenRaidCost(here):N0} pesos.", majorHaven);
        }

        // 2. Underpopulated town (below regional active mean) -> suggest a nearby European mayor or mission abbot sponsoring settlers.
        if (port.Population < meanPop)
        {
            var sponsor = State.Settlements
                .Where(s => s.Kind is SettlementKind.European or SettlementKind.Mission &&
                            IsCrown(s.Nation) && !Hostile(s.Nation) && !AtWar(s.Nation, town.Nation) &&
                            Day >= s.CivicEscortUntil &&
                            CivicEscortOffers(s).Any(o => o.Kind == Consignment.Settlers && o.ToPort == here))
                .OrderBy(s => (Rules.Chart.Aim(s.Mark) - herePos).Length)
                .FirstOrDefault();
            if (sponsor is not null)
                return new($"{PlaceName(here)} is short of people ({port.Population:N0} against a regional average of {meanPop:N0}). Speak to {sponsor.Leader} at {sponsor.Name} about bringing settlers to bolster the town.", sponsor.Mark);
        }

        // 3. Well-defended / remaining crown town -> suggest a nearby Indigenous village chief within canoe reach.
        var village = State.Settlements
            .Where(s => s.Kind == SettlementKind.Village && Day >= s.RaidCooldownUntil &&
                        HavenRaidTargets(Rules.Chart.Aim(s.Mark)).Take(2).Contains(here))
            .OrderBy(s => (Rules.Chart.Aim(s.Mark) - herePos).Length)
            .FirstOrDefault();
        if (village is not null)
            return new($"{PlaceName(here)} holds {port.Garrison} soldiers in garrison. {village.Leader} at {village.Name} can outfit a war canoe sortie against this coast for {VillageRaidCost} pesos.", village.Mark);

        return null;
    }

    public TavernAdvice? BartenderCourtship()
    {
        if (BartenderPort is not { } here) return null;
        if (State.Partners.FirstOrDefault(p => Committed(p) && !p.Betrayed) is { } partner)
        {
            var known = Rules.Data.Partners.Single(contact => contact.Id == partner.Id);
            if (!PortAllowsEntry(known.Port))
            {
                var access = known.Port == here && UnderCover
                    ? "Visit openly when you can, or slip through your shore contacts under cover."
                    : $"The harbour is closed to your ship ({Refusal(known.Port)}). Slip in under cover or mend standing to call through your shore contacts.";
                return new($"Your partner {known.Name} is at {PlaceName(known.Port)}. {access}", known.Port);
            }
            return new($"You'll find {known.Name} at {PlaceName(known.Port)}. Call on them through your shore contacts.", known.Port);
        }

        var unmet = Rules.Data.Partners.Where(contact => PartnerRecord(contact) is null).ToArray();
        var contacts = unmet.Where(contact => PortAllowsEntry(contact.Port) || contact.Port == here && UnderCover).ToArray();
        var destination = NearestTavernPort(here, contacts.Select(contact => contact.Port).Distinct());
        if (destination is null)
            return unmet.Length > 0
                ? new("No unmet shore contacts live in harbours currently open to you. Mend standing or slip in under cover to reach them.")
                : new("I have no new introductions for you just now.");

        var prospect = contacts.First(contact => contact.Port == destination);
        var invitation = destination == here
            ? UnderCover
                ? "Use your own name when you can visit openly and ask for an introduction."
                : PartnerChoices(prospect).FirstOrDefault(choice => choice.Key == "meet")?.Closed ?? "Ask your shore contacts to introduce you."
            : "Ask your shore contacts to introduce you when you arrive. If they need a recommendation, keep a contract there or return for a second visit.";
        return new($"{prospect.Name} lives {PlaceAdvice(here, destination)}. {invitation}", destination);
    }

    /// <summary>Find a shipwright that actually stocks the fitting and can currently receive the ship.</summary>
    public TavernAdvice? BartenderFitting(Fitting kind)
    {
        if (BartenderPort is not { } here || !Enum.IsDefined(kind)) return null;
        var name = FittingName(kind).ToLowerInvariant();
        var yards = WhereFitted(kind).ToArray();
        var destination = NearestTavernPort(here, yards.Where(PortAllowsEntry));
        if (destination is not null)
            return new($"Ask the shipwright {PlaceAdvice(here, destination)} about {name}.", destination);

        var closed = NearestTavernPort(here, yards);
        return closed is null
            ? new($"I haven't heard of a yard that offers {name}.")
            : new($"The shipwright {PlaceAdvice(here, closed)} offers {name}, but the harbour is closed to your ship. {Refusal(closed)}", closed);
    }

    /// <summary>Report a live warrant or a fugitive's known route without disclosing their hiding place.</summary>
    public TavernAdvice? BartenderWanted() => BartenderWantedLeads().FirstOrDefault();

    /// <summary>All current wanted leads: local warrants, active investigations, inbound/departed/distant fleeing ships, and nearest unopened warrant.</summary>
    public IReadOnlyList<TavernAdvice> BartenderWantedLeads()
    {
        if (BartenderPort is not { } here) return [];
        List<TavernAdvice> leads = [];

        if (!UnderCover && FugitiveLeads.FirstOrDefault() is { } local)
            leads.Add(new($"{local.Charge} Look for the warrant under Fugitives in Contacts and leads.", here));

        foreach (var active in FugitiveCasesKnown.Where(f => f.Status == FugitiveStatus.Investigating && Day < f.Opened + FugitiveWarrantDays &&
            (FugitiveHidingPort(f) == here || PortAllowsEntry(FugitiveHidingPort(f)))))
        {
            var port = FugitiveHidingPort(active);
            var daysLeft = Math.Max(0, (int)Math.Ceiling(active.Opened + FugitiveWarrantDays - Day));
            var lead = UnderCover && port == here
                ? "Come back openly to question the witnesses before the warrant expires."
                : "Question the witnesses before the warrant expires.";
            var location = port == here
                ? $"{PlaceAdvice(here, port)} ({daysLeft} {(daysLeft == 1 ? "day" : "days")} left)"
                : $"{PlaceAdvice(here, port)} ({daysLeft} {(daysLeft == 1 ? "day" : "days")} left; stationary ashore there)";
            leads.Add(new($"The warrant for {FugitiveName(active)} is still open {location}. {lead}", port));
        }

        var fleeing = FugitivePursuits
            .Select(ship => (Ship: ship, Case: FugitiveCasesKnown.FirstOrDefault(f => f.Vessel == ship.Id)))
            .Where(item => item.Case is not null)
            .OrderBy(item => item.Ship.To == here ? 0 : item.Ship.From == here ? 1 : 2)
            .ThenBy(item => item.Ship.Id);
        foreach (var (ship, fled) in fleeing)
            leads.Add(DescribeFleeingFugitive(here, fled!, ship));

        if (leads.Count == 0)
        {
            var available = FugitiveRecords.Where(entry => PortAllowsEntry(entry.Value.Port) && !State.Fugitives.ContainsKey(entry.Key) &&
                State.Officers.All(officer => officer.Id != entry.Key) && !State.DepartedOfficers.Contains(entry.Key)).ToArray();
            var destination = NearestTavernPort(here, available.Select(entry => entry.Value.Port).Distinct());
            if (destination is not null)
            {
                var wanted = available.First(entry => entry.Value.Port == destination);
                leads.Add(new($"There's a warrant for {OfficerRules.Roster[wanted.Key].Name} {PlaceAdvice(here, destination)}. Look for it under Fugitives when you arrive.", destination));
            }
        }
        return leads;
    }

    private TavernAdvice DescribeFleeingFugitive(string here, Fugitive fled, Vessel ship)
    {
        var elapsed = Math.Max(0, (int)Math.Floor(Day - ship.SailsOn));
        var sailed = elapsed switch { 0 => "today", 1 => "1 day ago", _ => $"{elapsed} days ago" };
        var name = FugitiveName(fled);
        if (ship.To == here)
            return new($"Word is {name} is inbound here aboard the {ship.Name}, out of {PlaceName(ship.From)} ({sailed}). Watch the approaches before she slips into {PlaceName(here)}.", here);
        if (ship.From == here)
            return new($"They say {name} fled aboard the {ship.Name} — sailed from here {sailed}, heading {CompassDirection(here, ship.To)} toward {PlaceName(ship.To)}. Follow before she makes port.", ship.To);
        return new($"They say {name} fled aboard the {ship.Name} — sailed from {PlaceName(ship.From)} {sailed}, bound for {PlaceName(ship.To)} ({CompassDirection(here, ship.To)} of here). Follow before she makes port.", ship.To);
    }

    private string CompassDirection(string from, string to)
    {
        var bearing = (Rules.Chart.Aim(to) - Rules.Chart.Aim(from)).Bearing;
        return TavernCompass[(int)Math.Round(bearing / 45) % TavernCompass.Length];
    }

    private static readonly string[] TavernCompass = ["north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west"];

    private string PlaceAdvice(string from, string to)
    {
        if (from == to) return $"here in {PlaceName(to)}";
        return $"in {PlaceName(to)}, {CompassDirection(from, to)} of here";
    }

    // Distances depend on the chart alone. Recheck which ports are open on every consultation.
    private readonly Dictionary<(string From, string To), double> tavernRoutes = [];

    private string? NearestTavernPort(string from, IEnumerable<string> ports)
    {
        var origin = Rules.Chart.Aim(from);
        var reach = double.PositiveInfinity;
        string? nearest = null;
        foreach (var (port, direct) in ports.Select(port => (Port: port, Direct: (Rules.Chart.Aim(port) - origin).Length))
                     .OrderBy(item => item.Direct).ThenBy(item => item.Port, StringComparer.Ordinal))
        {
            if (port == from) return from;
            // A sailed route cannot beat the straight line.
            if (direct >= reach) break;
            if (!tavernRoutes.TryGetValue((from, port), out var length))
            {
                var previous = origin;
                length = 0;
                foreach (var point in Rules.Chart.Route(from, port))
                {
                    length += (point - previous).Length;
                    previous = point;
                }
                length += (Rules.Chart.Aim(port) - previous).Length;
                tavernRoutes.Add((from, port), length);
            }

            if (length >= reach) continue;
            reach = length;
            nearest = port;
        }

        return nearest;
    }
}
