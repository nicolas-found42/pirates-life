namespace OnTheAccount.Sim;

/// <summary>Advice heard ashore, with an optional harbour to look up on the chart.</summary>
public sealed record TavernAdvice(string Text, string? Port = null);

public sealed partial class Career
{
    private string? BartenderPort => Retired || Scene is not null || Spoils is not null || World.Engagement is not null
        ? null : State.InPort ?? (CanVisitUnderCover(Giver.Tavern) ? CoverPort : null);

    public bool CanConsultBartender => BartenderPort is not null;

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
        if (MonthsOfFood < 1.5)
            return new($"Your larder is low. The merchant has provisions at {food.Buy:N0} pesos a ton before you put to sea.", here);
        if (BartenderRegionalOpportunity() is { } regional)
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
        if (State.Partners.FirstOrDefault(Committed) is { } partner)
        {
            var known = Rules.Data.Partners.Single(contact => contact.Id == partner.Id);
            return new($"You'll find {known.Name} at {PlaceName(known.Port)}. Call on them through your shore contacts.", known.Port);
        }

        var contacts = Rules.Data.Partners.Where(contact => PartnerRecord(contact) is null &&
            (PortAllowsEntry(contact.Port) || contact.Port == here && UnderCover));
        var destination = NearestTavernPort(here, contacts.Select(contact => contact.Port).Distinct());
        if (destination is null) return new("I have no new introductions for you just now.");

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
    public TavernAdvice? BartenderWanted()
    {
        if (BartenderPort is not { } here) return null;

        if (!UnderCover && FugitiveLeads.FirstOrDefault() is { } local)
            return new($"{local.Charge} Look for the warrant under Fugitives in Contacts and leads.", here);

        if (FugitiveCasesKnown.FirstOrDefault(f => f.Status == FugitiveStatus.Investigating && Day < f.Opened + FugitiveWarrantDays &&
            (FugitiveHidingPort(f) == here || PortAllowsEntry(FugitiveHidingPort(f)))) is { } active)
        {
            var port = FugitiveHidingPort(active);
            var lead = UnderCover && port == here
                ? "Come back openly to question the witnesses before the warrant expires."
                : "Question the witnesses before the warrant expires.";
            return new($"The warrant for {FugitiveName(active)} is still open {PlaceAdvice(here, port)}. {lead}", port);
        }

        if (FugitivePursuit is { } ship && FugitiveCasesKnown.FirstOrDefault(f => f.Vessel == ship.Id) is { } fled)
            return new($"They say {FugitiveName(fled)} fled aboard the {ship.Name}, bound for {PlaceName(ship.To)}. Follow before she makes port.", ship.To);

        var available = FugitiveRecords.Where(entry => PortAllowsEntry(entry.Value.Port) && !State.Fugitives.ContainsKey(entry.Key) &&
            State.Officers.All(officer => officer.Id != entry.Key) && !State.DepartedOfficers.Contains(entry.Key)).ToArray();
        var destination = NearestTavernPort(here, available.Select(entry => entry.Value.Port).Distinct());
        if (destination is null) return null;
        var wanted = available.First(entry => entry.Value.Port == destination);
        return new($"There's a warrant for {OfficerRules.Roster[wanted.Key].Name} {PlaceAdvice(here, destination)}. Look for it under Fugitives when you arrive.", destination);
    }

    private static readonly string[] TavernCompass = ["north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west"];

    private string PlaceAdvice(string from, string to)
    {
        if (from == to) return $"here in {PlaceName(to)}";
        var bearing = (Rules.Chart.Aim(to) - Rules.Chart.Aim(from)).Bearing;
        var direction = TavernCompass[(int)Math.Round(bearing / 45) % TavernCompass.Length];
        return $"in {PlaceName(to)}, {direction} of here";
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
