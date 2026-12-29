namespace OnTheAccount.Sim;

public sealed record SilverConvoyLead(string From, string To, DateOnly Observed, int Ships, string Source);

public enum SilverConvoyLeg { Gathering, Coasting, Outbound }

public sealed class SilverConvoy
{
    public required int Year { get; init; }
    public required string GatheringPort { get; init; }
    public required string DeparturePort { get; init; }
    public required List<int> Transports { get; init; }
    public int? Escort { get; set; }
    public SilverConvoyLeg Leg { get; set; }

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
    private static readonly string[] SilverPorts = ["santiago", "cumana", "cartagena", "cabello"];

    public SilverConvoyLead? SilverConvoyLead => State.SilverConvoyLead;

    private bool IsSilverConvoyShip(Vessel vessel) => State.SilverConvoy?.Includes(vessel.Id) == true;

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
        return MakeSilverLead(convoy, ships.Length, $"Shipping news at {PlaceName(port)}");
    }

    private SilverConvoyLead MakeSilverLead(SilverConvoy convoy, int ships, string source)
    {
        var (from, to) = convoy.Leg switch
        {
            SilverConvoyLeg.Gathering => (convoy.GatheringPort, convoy.GatheringPort),
            SilverConvoyLeg.Coasting => (convoy.GatheringPort, convoy.DeparturePort),
            _ => (convoy.DeparturePort, FloridaChannel),
        };
        return new SilverConvoyLead(from, to, Date, ships, source);
    }

    private void RememberSilverConvoy(SilverConvoyLead lead)
    {
        if (lead == State.SilverConvoyLead) return;
        State.SilverConvoyLead = lead;
        var report = lead.From == lead.To ? $"gathering at {PlaceName(lead.To)}" : $"bound for {PlaceName(lead.To)}";
        Note(LogKind.Sea, $"{lead.Source} reports the silver convoy {report}.");
    }

    private void ConvoyWitnessed(Vessel vessel)
    {
        if (State.SilverConvoy is not { } convoy || !convoy.Includes(vessel.Id)) return;
        if ((vessel.Position - Player.Position).Length > Rules.Weather.Sight * World.Clearness) return;

        // A sighting counts the ships actually seen. Orders learned in harbour can name more.
        var sight = Rules.Weather.Sight * World.Clearness;
        var ships = near.Values.Count(v => convoy.Includes(v.Id) && (v.Position - Player.Position).Length <= sight);
        const string source = "Your lookout";
        if (State.SilverConvoyLead is { } known && known.Source == source && known.Observed == Date && known.Ships == ships &&
            known.To == SilverDestination(convoy)) return;
        RememberSilverConvoy(MakeSilverLead(convoy, ships, source));
    }

    private string SilverDestination(SilverConvoy convoy) => convoy.Leg switch
    {
        SilverConvoyLeg.Gathering => convoy.GatheringPort,
        SilverConvoyLeg.Coasting => convoy.DeparturePort,
        _ => FloridaChannel,
    };

    private void TendSilverConvoy()
    {
        var today = ReportDay(State.Calendar);
        if (State.SilverConvoy is { } convoy)
        {
            var ships = State.Vessels.Where(v => convoy.Includes(v.Id)).ToArray();
            if (today.Year > convoy.Year || convoy.Transports.Count == 0 ||
                !FriendlySilverPort(convoy.GatheringPort) || !FriendlySilverPort(convoy.DeparturePort))
            {
                EndSilverConvoy();
                return;
            }

            var destination = SilverDestination(convoy);
            if (ships.Any(v => !v.Lying) || Blockaded(destination)) return;
            if (ships.Any(v => v.From != destination))
            {
                foreach (var ship in ships.Where(v => v.From != destination && !Blockaded(v.From)))
                    SailSilverLeg(ship, destination);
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
            else convoy.Leg++;
            destination = SilverDestination(convoy);
            if (Blockaded(destination)) return;
            foreach (var ship in ships) SailSilverLeg(ship, destination);
            return;
        }

        var firstMonth = today.Year == FleetLost.Year ? 1 : 4;
        if (today.Year == State.LastSilverConvoyYear || today.Year % 2 == 0 ||
            today.Month < firstMonth || today.Month >= 4 + GatheringMonths) return;
        StartSilverConvoy(today.Year);
    }

    private bool FriendlySilverPort(string port) => IsPort(port) && RulerOf(port) == Nation.Spain;

    private void StartSilverConvoy(int year)
    {
        if (!Rules.Chart.Map.Passages.ContainsKey(FloridaChannel) || !FriendlySilverPort(SpanishDeparture) || Blockaded(SpanishDeparture)) return;
        // In 1715 the assembly begins early at Havana so that the ships can
        // lie ready before the storm season departure.
        var gathering = year == FleetLost.Year ? SpanishDeparture
            : SilverPorts.FirstOrDefault(port => FriendlySilverPort(port) && !Blockaded(port));
        if (gathering is null) return;
        var anchorage = Rules.Chart.Places[gathering];
        var available = State.Vessels.Where(v => v.Nation == Nation.Spain && v.Ship < 0 && Idle(v) &&
            FriendlySilverPort(v.From) && !Blockaded(v.From) && v.SailsOn <= Day + 4)
            .OrderBy(v => (v.Position - anchorage).Length).ToArray();
        var transports = available.Where(v => v.Trade == Trade.Merchant).Take(2).ToArray();
        var escort = available.FirstOrDefault(v => v.Trade == Trade.Warship);
        if (transports.Length == 0 || escort is null) return;

        State.SilverConvoy = new SilverConvoy
        {
            Year = year,
            GatheringPort = gathering,
            DeparturePort = SpanishDeparture,
            Transports = transports.Select(v => v.Id).ToList(),
            Escort = escort.Id,
        };
        State.LastSilverConvoyYear = year;
        foreach (var ship in transports)
        {
            if (year != FleetLost.Year) ship.Gold += SilverPerTransport;
            if (ship.From != gathering) SailSilverLeg(ship, gathering);
        }
        if (escort.From != gathering) SailSilverLeg(escort, gathering);
    }

    private void SailSilverLeg(Vessel vessel, string destination)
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
        if (State.SilverConvoy?.Year == FleetLost.Year && vessel.Trade == Trade.Merchant &&
            vessel.From == SpanishDeparture && destination == FloridaChannel && State.FleetSilverLoaded.Add(vessel.Id))
            vessel.Gold += SilverPerTransport;
    }

    private void SilverShipLost(Vessel vessel)
    {
        if (State.SilverConvoy is not { } convoy) return;
        if (convoy.Escort == vessel.Id) convoy.Escort = null;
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
             lead.Observed > Date || lead.Ships is < 1 or > 3 || string.IsNullOrWhiteSpace(lead.Source))) return false;
        if (State.FleetSilverAvailable is { } silver && (Date < FleetLost || silver is < 0 or > SilverPerTransport * 2)) return false;
        if (State.FleetSilverLoaded is null || State.FleetSilverLoaded.Count > 2 ||
            State.FleetSilverLoaded.Count > 0 && (Date < FleetLost.AddDays(-7) || State.FleetSilverLoaded.Any(id => id < 1 || id >= State.NextVessel))) return false;
        if (State.SilverConvoy is not { } convoy) return true;
        return convoy.Year == State.LastSilverConvoyYear && Enum.IsDefined(convoy.Leg) && IsPort(convoy.GatheringPort) &&
            IsPort(convoy.DeparturePort) && (convoy.Year == FleetLost.Year || convoy.GatheringPort != convoy.DeparturePort) &&
            Rules.Chart.Map.Passages.ContainsKey(FloridaChannel) &&
            convoy.Transports is { Count: >= 1 and <= 2 } && convoy.Transports.Distinct().Count() == convoy.Transports.Count &&
            convoy.Transports.All(id => IsRole(id, Trade.Merchant)) &&
            (convoy.Escort is not int escort || IsRole(escort, Trade.Warship));

        bool IsRole(int id, Trade trade) => State.Vessels.Any(ship => ship.Id == id && ship.Nation == Nation.Spain && ship.Trade == trade);
    }
}
