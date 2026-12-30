namespace OnTheAccount.Sim;

public sealed partial class CareerState
{
    public List<BarmaidLead> TavernReports { get; init; } = [];
}

public sealed partial class Career
{
    private string[]? travellingOfficers;

    // Draw once per crossing, independently of the rolls for weather, combat and trade.
    private void BoardPassenger(Vessel vessel)
    {
        if (vessel.Trade != Trade.Merchant || vessel.Passenger is not null || IsSubscriberShip(vessel)) return;
        var seed = State.Treasures[0].Seed ^ ((ulong)vessel.Id << 32) ^ (ulong)Day;
        var draw = new SimRandom(seed);
        if (!draw.Chance(.3)) return;
        travellingOfficers ??= OfficerRules.Roster.Where(p => p.Value.Passenger).Select(p => p.Key).Order(StringComparer.Ordinal).ToArray();
        if (travellingOfficers.Length == 0) return;
        var id = travellingOfficers[(int)(draw.NextDouble() * travellingOfficers.Length)];
        if (State.DepartedOfficers.Contains(id) || State.Officers.Any(o => o.Id == id) ||
            State.Vessels.Any(v => v.Passenger == id)) return;
        vessel.Passenger = id;
    }

    public Officer? SpecialistAboard(Vessel vessel) =>
        vessel.Passenger is { } id && OfficerRules.Roster.TryGetValue(id, out var profile) && profile.Passenger
            ? Candidate(id, profile) : null;

    public Officer? PrizeSpecialist => Spoils is { } prize ? SpecialistAboard(prize.Vessel) : null;

    public string? CannotSignSpecialist => PrizeSpecialist is not { } passenger ? "There is no specialist here."
        : State.DepartedOfficers.Contains(passenger.Id) ? "You have already parted ways." : NoOfficerPlace(passenger.Job);

    public Reply SignSpecialist()
    {
        if (CannotSignSpecialist is { } why) return Reply.No(why);
        var officer = PrizeSpecialist!;
        var prize = Spoils!;
        prize.Vessel.Passenger = null;
        SignOfficer(officer);
        var message = $"{officer.Name} left {prize.Name} to serve as your {Duty(officer.Job)}.";
        Note(LogKind.Crew, message);
        return Reply.Yes(message);
    }

    /// <summary>One dated sighting per subject. The log keeps the story when the voyage ends.</summary>
    public Reply RecordTavernLead(BarmaidLead lead)
    {
        if (!CanConsultBartender || !BarmaidLeads().Contains(lead)) return Reply.No("That report is no longer on offer.");
        if (State.TavernReports.Contains(lead)) return Reply.No("This sighting is already on your chart.");
        State.TavernReports.RemoveAll(entry => entry.Kind == lead.Kind);
        State.TavernReports.Add(lead);
        if (lead.Kind == BarmaidLeadKind.Pirate && lead.RivalId is { } rivalId &&
            State.Rivals.Find(r => r.Id == rivalId) is { } rival)
        {
            var witness = BartenderPort is { } port ? $"{Town(port).Tavern} barmaid" : "Tavern barmaid";
            ReportRival(rival, lead.Position, witness, lead.EstimatedGold, lead.To);
        }
        Note(LogKind.Sea, BarmaidLeadText(lead));
        return Reply.Yes($"The chart now shows the reported passage of {lead.Ship}.");
    }

    public IEnumerable<BarmaidLead> CurrentTavernReports => State.TavernReports.Where(IsBarmaidLeadCurrent);

    public Reply WaitForTavernNews()
    {
        if (State.InPort is null || !CanConsultBartender || !CanSave || Day + 1 >= World.DayLimit)
            return Reply.No("You cannot spend the night here.");
        Pass(1);
        return Reply.Yes($"It is now {Date:d MMMM yyyy}. The morning boats have come in.");
    }

    private void ValidateTavernRecords()
    {
        HashSet<string> passengers = [];
        foreach (var vessel in State.Vessels)
        {
            if (vessel.Passenger is not { } id) continue;
            if (vessel.Lying || vessel.Trade != Trade.Merchant || SpecialistAboard(vessel) is null ||
                State.Officers.Any(o => o.Id == id) || State.DepartedOfficers.Contains(id) || !passengers.Add(id))
                throw new InvalidDataException("A travelling specialist has an invalid passage.");
        }

        HashSet<BarmaidLeadKind> topics = [];
        foreach (var lead in State.TavernReports)
        {
            if (!Enum.IsDefined(lead.Kind) || !topics.Add(lead.Kind) || !Enum.IsDefined(lead.Transport) ||
                lead.VesselId < 1 || lead.VesselId >= State.NextVessel || !double.IsFinite(lead.Day) ||
                lead.Day < 0 || lead.Day > Day || !double.IsFinite(lead.SailsOn) ||
                !double.IsFinite(lead.Position.Length) || !Rules.Chart.Places.ContainsKey(lead.From) ||
                !Rules.Chart.Places.ContainsKey(lead.To) || string.IsNullOrWhiteSpace(lead.Ship) ||
                string.IsNullOrWhiteSpace(lead.Detail) || string.IsNullOrWhiteSpace(lead.ShipType) ||
                (lead.Kind == BarmaidLeadKind.Cargo) != (lead.Cargo is not null) ||
                (lead.Cargo is null) != (lead.Quantity is null) ||
                lead.Cargo is { } good && !Enum.IsDefined(good) ||
                lead.Quantity is { } tons && (!double.IsFinite(tons) || tons < 1) ||
                (lead.Kind == BarmaidLeadKind.Transport) != (lead.Transport != Consignment.None) ||
                (lead.Kind == BarmaidLeadKind.Specialist) != (lead.Passenger is not null) ||
                lead.EstimatedGold is < 0 ||
                lead.RivalRank is < 1 or > 10 ||
                lead.Passenger is { } id && (!OfficerRules.Roster.TryGetValue(id, out var profile) || !profile.Passenger))
                throw new InvalidDataException("An entry in the tavern reports is invalid.");
        }

        if (State.TavernRecognizedPirateRank is < 0 or > 10 ||
            State.TavernRecognizedRanks.Any(pair => !IsCrown(pair.Key) || pair.Value < 0 || pair.Value > Rules.Data.Service.Ranks.Length) ||
            State.ArrivalRollCall is { } rollCall && (!IsPort(rollCall.Port) || rollCall.VisitDays < 0 || rollCall.InlandDays < 0 || rollCall.Deserted < 0 || rollCall.CrewAfter < 0))
            throw new InvalidDataException("The tavern or roll-call records are invalid.");
    }
}
