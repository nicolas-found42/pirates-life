namespace OnTheAccount.Sim;

public sealed record SilverConvoyLead(string From, string To, DateOnly Observed, int Ships, string Source,
    Vec2? SeenAt = null, string? Vessel = null, bool Changed = false, string? RedirectedTo = null);

public enum SilverConvoyLeg { Gathering, Coasting, Outbound }

public sealed class SilverConvoy
{
    public required int Year { get; init; }
    public required string GatheringPort { get; init; }
    public required string DeparturePort { get; init; }
    public required List<int> Transports { get; init; }
    public int? Escort { get; set; }
    public SilverConvoyLeg Leg { get; set; }
    public List<string> Stops { get; init; } = [];
    public int StopIndex { get; set; }
    public Dictionary<int, double> StaggerDays { get; init; } = [];
    public Dictionary<int, double> DepartAt { get; init; } = [];

    public bool Includes(int vessel) => Escort == vessel || Transports.Contains(vessel);
}

public sealed partial class CareerState
{
    public SilverConvoy? SilverConvoy { get; set; }
    public int LastSilverConvoyYear { get; set; }
    public SilverConvoyLead? SilverConvoyLead { get; set; }
    public int? FleetSilverAvailable { get; set; }
    public HashSet<int> FleetSilverLoaded { get; init; } = [];
}

public sealed partial class Career
{
    private const string FloridaChannel = "florida";
    private const int SilverPerTransport = 6000;
    private const int GatheringMonths = 2;
    private const int NewsTravel = 2300;
    private static readonly string[] TreasureRoute = ["cumana", "cabello", "cartagena", "veracruz", "santiago", "havana"];

    public SilverConvoyLead? SilverConvoyLead => State.SilverConvoyLead;

    public bool SilverLeadStale(SilverConvoyLead lead) => lead.Changed || Date.DayNumber - lead.Observed.DayNumber > 7 ||
        State.SilverConvoy is not { } convoy || SilverDestination(convoy) != lead.To ||
        convoy.Transports.Count + (convoy.Escort is null ? 0 : 1) < lead.Ships;

    public string SilverSeasonReport()
    {
        var special = Date.Year == FleetLost.Year;
        if (State.SilverConvoy is { } convoy)
        {
            if (Blockaded(SilverDestination(convoy)))
                return "Reports put the convoy on hold at a blocked approach. Its next port is uncertain.";
            return "The convoy has assembled. Ask at a nearby harbour or watch the sea lanes for a dated report.";
        }
        if (State.LastSilverConvoyYear == Date.Year) return "That year's convoy no longer sails together.";
        if (!FriendlySilverPort(SpanishDeparture)) return "No convoy can sail while Havana is outside Spanish hands.";
        if (Blockaded(SpanishDeparture)) return "The convoy assembly is deferred by the blockade of Havana.";
        if (Date.Month >= 4 + GatheringMonths) return "No fleet assembled in this year's sailing window.";
        if (Date.Month < 4 && !special) return "The Spanish silver convoy ordinarily assembles during April and May.";
        var ready = SilverShipsReady();
        if (!ready.Any(ship => ship.Trade == Trade.Merchant) || !ready.Any(ship => ship.Trade == Trade.Warship))
            return "Assembly is waiting for ships. At least one ready merchant and a warship must be available.";
        return special ? "The 1715 fleet will gather at Havana before hurricane season." :
            "Assembly is possible now. Spain can reserve up to three ready merchants and one warship.";
    }


    private string[] ConvoyStops(SilverConvoy convoy) => convoy.Stops.Count > 0
        ? [.. convoy.Stops]
        : convoy.GatheringPort == convoy.DeparturePort ? [convoy.DeparturePort] : [convoy.GatheringPort, convoy.DeparturePort];

    private int ConvoyStopIndex(SilverConvoy convoy, string[] stops) =>
        convoy.Stops.Count == 0 && convoy.Leg == SilverConvoyLeg.Coasting && stops.Length > 1
            ? stops.Length - 1
            : Math.Clamp(convoy.StopIndex, 0, stops.Length - 1);

    private void UpgradeSilverConvoy()
    {
        if (State.SilverConvoy is not { Stops.Count: 0 } convoy) return;
        convoy.Stops.AddRange(ConvoyStops(convoy));
        if (convoy.Leg == SilverConvoyLeg.Coasting && convoy.Stops.Count > 1)
            convoy.StopIndex = convoy.Stops.Count - 1;
    }

    private bool IsSilverConvoyShip(Vessel vessel) => State.SilverConvoy?.Includes(vessel.Id) == true;

    internal bool ConvoyWaitingToDepart(Vessel vessel) =>
        State.SilverConvoy is { } convoy && convoy.DepartAt.TryGetValue(vessel.Id, out var departAt) && Day < departAt;

    public string? CannotAskAboutSilverConvoy => Retired || State.InPort is not { } port || !CanSave
        ? "Ask for shipping news in port."
        : ShippingLead(port) is null ? "No recent word of the silver convoy has reached this harbour." : null;

    public Reply AskAboutSilverConvoy()
    {
        if (CannotAskAboutSilverConvoy is { } why) return Reply.No(why);
        var lead = ShippingLead(State.InPort!)!;
        RememberSilverConvoy(lead);
        var route = lead.From == lead.To ? $"gathering at {PlaceName(lead.To)}" : $"bound from {PlaceName(lead.From)} for {PlaceName(lead.To)}";
        return Reply.Yes($"The silver convoy was reported {route}. The report names {lead.Ships} ships.");
    }

    private SilverConvoyLead? ShippingLead(string port)
    {
        if (State.SilverConvoy is not { } convoy) return null;
        var at = Rules.Chart.Places[port];
        var ships = State.Vessels.Where(v => convoy.Includes(v.Id)).ToArray();
        if (ships.Length == 0) return null;
        var closest = ships.Min(vessel => (vessel.Position - at).Length);
        if (closest > NewsTravel) return null;
        var witness = ships.MinBy(vessel => (vessel.Position - at).Length)!;
        return MakeSilverLead(convoy, ships.Length, $"Shipping news at {PlaceName(port)}", witness);
    }

    private SilverConvoyLead MakeSilverLead(SilverConvoy convoy, int ships, string source, Vessel witness)
    {
        var stops = ConvoyStops(convoy);
        var idx = ConvoyStopIndex(convoy, stops);
        var (from, to) = convoy.Leg switch
        {
            SilverConvoyLeg.Gathering => (stops[0], stops[0]),
            SilverConvoyLeg.Coasting => (stops[Math.Max(0, idx - 1)], stops[idx]),
            _ => (stops[^1], FloridaChannel),
        };
        return new SilverConvoyLead(from, to, Date, ships, source, witness.Position, witness.Name);
    }

    private void RememberSilverConvoy(SilverConvoyLead lead)
    {
        if (lead == State.SilverConvoyLead) return;
        var previous = State.SilverConvoyLead;
        State.SilverConvoyLead = lead;
        if (previous is not null && previous.Observed == lead.Observed && previous.Source == lead.Source &&
            previous.To == lead.To && previous.Ships == lead.Ships && !previous.Changed) return;
        var report = lead.From == lead.To ? $"gathering at {PlaceName(lead.To)}" : $"bound for {PlaceName(lead.To)}";
        Note(LogKind.Sea, $"{lead.Source} reports the silver convoy {report}.");
    }

    private void ConvoyWitnessed(Vessel vessel)
    {
        if (State.SilverConvoy is not { } convoy || !convoy.Includes(vessel.Id)) return;
        if ((vessel.Position - Player.Position).Length > Sight) return;

        // A sighting counts the ships actually seen. Orders learned in harbour can name more.
        var sight = Sight;
        var ships = near.Values.Count(v => convoy.Includes(v.Id) && (v.Position - Player.Position).Length <= sight);
        const string source = "Your lookout";
        if (State.SilverConvoyLead is { } known && known.Source == source && known.Observed == Date && known.Ships == ships &&
            known.To == SilverDestination(convoy) && !known.Changed &&
            known.SeenAt is { } at && (vessel.Position - at).Length < 150) return;
        RememberSilverConvoy(MakeSilverLead(convoy, ships, source, vessel));
    }

    private string SilverDestination(SilverConvoy convoy)
    {
        var stops = ConvoyStops(convoy);
        var idx = ConvoyStopIndex(convoy, stops);
        return convoy.Leg switch
        {
            SilverConvoyLeg.Gathering => stops[0],
            SilverConvoyLeg.Coasting => stops[idx],
            _ => FloridaChannel,
        };
    }

    private void TendSilverConvoy()
    {
        var today = ReportDay(State.Calendar);
        if (State.SilverConvoy is { } convoy)
        {
            var ships = State.Vessels.Where(v => convoy.Includes(v.Id)).ToArray();
            var stops = ConvoyStops(convoy);
            if (today.Year > convoy.Year + 1 || convoy.Transports.Count == 0 ||
                !FriendlySilverPort(convoy.DeparturePort))
            {
                EndSilverConvoy();
                return;
            }

            // Skip any intermediate stop that fell out of Spanish hands.
            while (convoy.Leg == SilverConvoyLeg.Coasting && convoy.StopIndex < stops.Length - 1 && !FriendlySilverPort(stops[convoy.StopIndex]))
            {
                var skipped = stops[convoy.StopIndex++];
                var refuge = stops[convoy.StopIndex];
                foreach (var ship in ships.Where(v => !v.Lying && v.To == skipped))
                {
                    ship.To = refuge;
                    ship.Dispatch = new Dispatch(refuge, Consignment.None, ship.Dispatch?.Letter);
                    ship.Way = Rules.Chart.RouteFrom(ship.Position, refuge);
                    ship.Along = 0;
                    if (FindCaptain(ship.Ship) is { } captain) captain.Bound = refuge;
                }
                if (State.SilverConvoyLead is { } lead && (lead.RedirectedTo ?? lead.To) == skipped)
                {
                    State.SilverConvoyLead = lead with { Changed = true, RedirectedTo = refuge };
                    Note(LogKind.Sea, $"Reports naming {PlaceName(skipped)} as a convoy stop are now unreliable. Spain no longer holds the harbour.");
                }
            }
            if (convoy.Leg == SilverConvoyLeg.Gathering && !FriendlySilverPort(stops[0]))
            {
                EndSilverConvoy();
                return;
            }

            var destination = SilverDestination(convoy);
            if (ships.Any(v => !v.Lying) || Blockaded(destination)) return;
            if (ships.Any(v => v.From != destination))
            {
                foreach (var ship in ships.Where(v => v.From != destination && !Blockaded(v.From)))
                    SailSilverLeg(ship, destination, convoy.StaggerDays.GetValueOrDefault(ship.Id));
                return;
            }

            if (convoy.Leg == SilverConvoyLeg.Outbound)
            {
                EndSilverConvoy();
                return;
            }

            if (convoy.Year == FleetLost.Year)
            {
                if (today < FleetLost.AddDays(-7)) return;
                convoy.Leg = SilverConvoyLeg.Outbound;
            }
            else if (convoy.Leg == SilverConvoyLeg.Gathering)
            {
                if (stops.Length > 1)
                {
                    convoy.Leg = SilverConvoyLeg.Coasting;
                    convoy.StopIndex = 1;
                }
                else convoy.Leg = SilverConvoyLeg.Outbound;
            }
            else if (convoy.StopIndex + 1 < stops.Length)
            {
                convoy.StopIndex++;
            }
            else convoy.Leg = SilverConvoyLeg.Outbound;

            destination = SilverDestination(convoy);
            if (Blockaded(destination)) return;
            foreach (var ship in ships)
                SailSilverLeg(ship, destination, convoy.StaggerDays.GetValueOrDefault(ship.Id));
            return;
        }

        // Annual opportunity every 12 months once any prior Treasure Fleet has finished.
        var firstMonth = today.Year == FleetLost.Year ? 1 : 4;
        if (today.Year == State.LastSilverConvoyYear ||
            today.Month < firstMonth || today.Month >= 4 + GatheringMonths) return;
        StartSilverConvoy(today.Year);
    }

    private bool FriendlySilverPort(string port) => IsActivePort(port) && RulerOf(port) == Nation.Spain;

    private Vessel[] SilverShipsReady() => State.Vessels.Where(v => v.Nation == Nation.Spain && v.Ship < 0 && Idle(v) &&
        FriendlySilverPort(v.From) && !Blockaded(v.From) && v.SailsOn <= Day + 4).ToArray();

    private void StartSilverConvoy(int year)
    {
        if (!Rules.Chart.Map.Passages.ContainsKey(FloridaChannel) || !FriendlySilverPort(SpanishDeparture) || Blockaded(SpanishDeparture)) return;
        var eligible = TreasureRoute.Where(port => FriendlySilverPort(port) && !Blockaded(port)).ToList();
        if (!eligible.Contains(SpanishDeparture)) return;

        var readyAll = SilverShipsReady();

        List<string> stops;
        if (year == FleetLost.Year)
        {
            // In 1715 the assembly begins early at Havana so that the ships can
            // lie ready before the storm season departure.
            stops = [SpanishDeparture];
        }
        else
        {
            var uniqueFrom = readyAll.Select(v => v.From).Distinct().ToArray();
            if (uniqueFrom.Length == 1 && eligible.Contains(uniqueFrom[0]) && uniqueFrom[0] != SpanishDeparture)
            {
                // Preserve exact direct staging when every ready Spanish ship is already gathered at one port.
                var idx = eligible.IndexOf(uniqueFrom[0]);
                stops = [.. eligible.Skip(idx)];
            }
            else
            {
                var interior = eligible.Where(p => p != SpanishDeparture).ToList();
                if (interior.Count == 0) return;
                var startIdx = year % interior.Count;
                stops = [interior[startIdx]];
                // Build a multi-stop Spanish Main circuit of up to 3 ports ending at Havana.
                for (var step = 1; step < interior.Count && stops.Count < 3; step++)
                {
                    var next = interior[(startIdx + step) % interior.Count];
                    if (next == "santiago" || stops.Count < 2) stops.Add(next);
                }
                stops.Add(SpanishDeparture);
            }
        }

        var gathering = stops[0];
        var anchorage = Rules.Chart.Places[gathering];
        var available = readyAll.OrderBy(v => (v.Position - anchorage).Length).ToArray();
        var maxTransports = year == FleetLost.Year ? 2 : 3;
        var transports = available.Where(v => v.Trade == Trade.Merchant).Take(maxTransports).ToArray();
        var escort = available.FirstOrDefault(v => v.Trade == Trade.Warship);
        if (transports.Length == 0 || escort is null) return;

        var fleet = transports.Append(escort).ToArray();
        var stagger = new Dictionary<int, double>();
        for (var i = 0; i < fleet.Length; i++)
            stagger[fleet[i].Id] = i * 0.2;

        State.SilverConvoy = new SilverConvoy
        {
            Year = year,
            GatheringPort = gathering,
            DeparturePort = SpanishDeparture,
            Transports = transports.Select(v => v.Id).ToList(),
            Escort = escort.Id,
            Stops = stops,
            StopIndex = 0,
            StaggerDays = stagger,
        };
        State.LastSilverConvoyYear = year;
        foreach (var ship in transports)
        {
            if (year != FleetLost.Year) ship.Gold += SilverPerTransport;
            if (ship.From != gathering) SailSilverLeg(ship, gathering, stagger[ship.Id]);
        }
        if (escort.From != gathering) SailSilverLeg(escort, gathering, stagger[escort.Id]);
    }

    private void SailSilverLeg(Vessel vessel, string destination, double staggerDays = 0)
    {
        vessel.To = destination;
        // Letters and cargo ride the same passage as the silver. Her vault
        // stays aboard through every stop and is taken only once.
        if (IsPort(destination))
        {
            if (vessel.Trade == Trade.Merchant) ChooseCargo(vessel, destination);
            vessel.Dispatch = new Dispatch(destination, Consignment.None, IsPort(vessel.From) ? WriteReport(vessel.From, vessel.Name) : null);
        }
        BeginVoyage(vessel);
        if (State.SilverConvoy is { } activeConvoy) activeConvoy.DepartAt[vessel.Id] = Day + staggerDays;
        if (State.SilverConvoy?.Year == FleetLost.Year && vessel.Trade == Trade.Merchant &&
            vessel.From == SpanishDeparture && destination == FloridaChannel && State.FleetSilverLoaded.Add(vessel.Id))
            vessel.Gold += SilverPerTransport;
    }

    private void SilverShipLost(Vessel vessel)
    {
        if (State.SilverConvoy is not { } convoy || !convoy.Includes(vessel.Id)) return;
        if (convoy.Escort == vessel.Id) convoy.Escort = null;
        if (State.SilverConvoyLead is { } lead)
        {
            State.SilverConvoyLead = lead with { Changed = true };
            if (vessel.Ship >= 0)
                Note(LogKind.Sea, $"The convoy lost {vessel.Name}. Follow surviving ships or seek a fresh report.");
        }
        if (!convoy.Transports.Remove(vessel.Id)) return;
        if (convoy.Transports.Count == 0) EndSilverConvoy();
    }

    private void EndSilverConvoy() => State.SilverConvoy = null;

    private void WreckSilverFleet()
    {
        // The historical sailing also contains transports outside the simulated traffic pool.
        // Only assign their share to visible merchants when those merchants put to sea.
        var convoy = State.SilverConvoy;
        var unassigned = (2 - State.FleetSilverLoaded.Count) * SilverPerTransport;
        var wrecked = State.Vessels.Where(v => convoy?.Transports.Contains(v.Id) == true && State.FleetSilverLoaded.Contains(v.Id) &&
            !v.Lying && v.To == FloridaChannel && v.Ship < 0).ToArray();
        State.FleetSilverAvailable = unassigned + wrecked.Sum(ship => (int)Math.Clamp(ship.Gold, 0, SilverPerTransport));
        foreach (var ship in wrecked)
        {
            Strand(ship);
            Lose(ship);
        }
        EndSilverConvoy();
    }

    private bool ValidSilverConvoy()
    {
        if (State.LastSilverConvoyYear < 0 || State.LastSilverConvoyYear > Date.Year) return false;
        if (State.SilverConvoyLead is { } lead &&
            (!Rules.Chart.Places.ContainsKey(lead.From) || !Rules.Chart.Places.ContainsKey(lead.To) ||
             lead.RedirectedTo is { } reroute && !Rules.Chart.Places.ContainsKey(reroute) ||
             lead.Observed > Date || lead.Ships is < 1 or > 4 || string.IsNullOrWhiteSpace(lead.Source) ||
             lead.SeenAt is { } at && (!double.IsFinite(at.X) || !double.IsFinite(at.Z)))) return false;
        if (State.FleetSilverAvailable is { } silver && (Date < FleetLost || silver is < 0 or > SilverPerTransport * 2)) return false;
        if (State.FleetSilverLoaded is null || State.FleetSilverLoaded.Count > 2 ||
            State.FleetSilverLoaded.Count > 0 && (Date < FleetLost.AddDays(-7) || State.FleetSilverLoaded.Any(id => id < 1 || id >= State.NextVessel))) return false;
        if (State.SilverConvoy is not { } convoy) return true;
        return convoy.Year == State.LastSilverConvoyYear && Enum.IsDefined(convoy.Leg) && IsPort(convoy.GatheringPort) &&
            IsPort(convoy.DeparturePort) && (convoy.Year == FleetLost.Year || convoy.GatheringPort != convoy.DeparturePort) &&
            Rules.Chart.Map.Passages.ContainsKey(FloridaChannel) &&
            convoy.Transports is { Count: >= 1 and <= 3 } && convoy.Transports.Distinct().Count() == convoy.Transports.Count &&
            convoy.Transports.All(id => IsRole(id, Trade.Merchant)) &&
            (convoy.Stops.Count == 0 || convoy.Stops.All(IsPort) && convoy.StopIndex >= 0 && convoy.StopIndex < convoy.Stops.Count) &&
            convoy.StaggerDays.Values.All(d => double.IsFinite(d) && d >= 0) &&
            convoy.DepartAt.Values.All(d => double.IsFinite(d) && d >= 0) &&
            (convoy.Escort is not int escort || IsRole(escort, Trade.Warship));

        bool IsRole(int id, Trade trade) => State.Vessels.Any(ship => ship.Id == id && ship.Nation == Nation.Spain && ship.Trade == trade);
    }
}
