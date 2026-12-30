using System.Text.Json.Serialization;

namespace OnTheAccount.Sim;

public sealed record HistoryReport(string Title, string Text, DateOnly Date, string? Place = null,
    TreasureHunt? Wreck = null, bool Relief = false, bool Rumour = false);

public enum RoyalPardonAnswer { Unanswered, Accepted, Refused, Expired }

public sealed partial class CareerState
{
    public bool PortRoyalReliefDelivered { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? EarthquakeFoodUntil { get; set; }
    public RoyalPardonAnswer RoyalPardon { get; set; }
    public TreasureHunt? EarthquakeWreck { get; set; }
    public TreasureHunt? FleetWreck { get; set; }
}

public sealed partial class Career
{
    private const string PortRoyal = "portRoyal";
    private const string SpanishDeparture = "havana";
    private static readonly DateOnly Earthquake = new(1692, 6, 7);
    private static readonly DateOnly FleetLost = new(1715, 7, 31);
    private static readonly DateOnly PardonIssued = new(1717, 9, 5);
    // Surrender is allowed through 5 September, inclusive.
    private static readonly DateOnly PardonEnds = new(1718, 9, 6);
    private const int ReliefTons = 10, ReliefPay = 400, ReliefDays = 180;
    private const int WreckDays = 360;

    private bool HasEarthquake => State.Ports.ContainsKey(PortRoyal);
    private bool HasFleetWreck => State.Ports.ContainsKey(SpanishDeparture) && State.Ports.ContainsKey("augustine");
    private bool HasRoyalPardon => Rules.Data.Towns.Values.Any(t => t.Nation == Nation.England);

    public bool PardonPending => !Retired && State.RoyalPardon == RoyalPardonAnswer.Unanswered && Date >= PardonIssued && Date < PardonEnds && HasRoyalPardon;
    public DateOnly RoyalPardonDeadline => PardonEnds.AddDays(-1);
    public DateOnly PortRoyalReliefDeadline => Earthquake.AddDays(ReliefDays - 1);
    public bool PortRoyalReliefOpen => !Retired && HasEarthquake && !State.PortRoyalReliefDelivered && Date >= Earthquake && Date < Earthquake.AddDays(ReliefDays);
    public double PortTradeWeight(string port) => HistoricalTradeWeight(port);
    private bool IsEarthquakeFoodDisruption(string key, Good good, double raidUntil)
    {
        if (key != PortRoyal || good != Good.Provisions || Date < Earthquake) return false;
        // Older saves only recorded the calendar date. A later raid can extend the shared
        // price timer by just a few hours, so it cannot supply the earthquake's expiry.
        if (State.EarthquakeFoodUntil is not { } expiry) return Date < Earthquake.AddDays(90);
        return Day < expiry && raidUntil <= expiry;
    }

    /// <summary>A local witness can point the captain to a recent report in the chronicle.</summary>
    public HistoryReport? TavernReport()
    {
        if (State.InPort is not { } port || HistoryReports.FirstOrDefault() is not { } fresh ||
            Date.DayNumber - fresh.Date.DayNumber > 30) return null;
        var local = fresh.Date < FleetLost.AddDays(-7) ? port == PortRoyal
            : fresh.Date < PardonIssued.AddDays(-30) ? port is SpanishDeparture or "augustine"
            : RulerOf(port) == Nation.England;
        return local ? fresh : null;
    }

    /// <summary>Index of a cited report title in <see cref="HistoryReports"/>, or -1 if absent.</summary>
    public int HistoryReportIndex(string? title)
    {
        if (string.IsNullOrEmpty(title)) return -1;
        var reports = HistoryReports;
        for (var i = 0; i < reports.Count; i++)
            if (reports[i].Title == title) return i;
        return -1;
    }

    public IReadOnlyList<HistoryReport> HistoryReports
    {
        get
        {
            List<HistoryReport> reports = [];
            void Read(DateOnly date, string title, string text, string? place = null, TreasureHunt? wreck = null, bool relief = false, bool rumour = false)
            {
                if (Date >= date) reports.Add(new(title, text, date, place, wreck, relief, rumour));
            }
            if (HasEarthquake)
            {
                Read(Earthquake.AddDays(-3), "Tremors in Jamaica", "Boatmen say the ground shook in Port Royal. Some merchants are moving their goods to higher ground.", PortRoyal, rumour: true);
                Read(Earthquake, "Port Royal earthquake",
                    "The harbourfront fell into the sea. Merchants took their trade elsewhere. Relief ships brought provisions while the wharves were rebuilt."
                    + (State.PortRoyalReliefDelivered ? " You brought provisions to the survivors." : ""),
                    PortRoyal, ReportWreck(State.EarthquakeWreck), relief: true);
            }
            if (HasFleetWreck)
            {
                Read(FleetLost.AddDays(-7), "Silver ships leaving Havana", "The Spanish fleet is bound for the Florida passage. Captains report heavy swells and falling glass.", SpanishDeparture, rumour: true);
                Read(FleetLost, "The treasure fleet wreck", "A hurricane scattered the silver fleet off Florida. Some wreckage washed onto Cay Sal Bank, where crews out of Havana started looking for silver."
                    + WreckNews(State.FleetWreck), State.FleetWreck?.Mark ?? "augustine", ReportWreck(State.FleetWreck));
            }
            if (HasRoyalPardon)
            {
                Read(PardonIssued.AddDays(-30), "Talk of a royal pardon", "An English packet brought word that the king is considering clemency for pirates who surrender.", rumour: true);
                Read(PardonIssued, "The royal pardon", State.RoyalPardon switch
                {
                    RoyalPardonAnswer.Accepted => "You accepted the king’s pardon and promised to leave English shipping alone.",
                    RoyalPardonAnswer.Refused => "You refused the pardon. England has put your name on its orders to hunt.",
                    RoyalPardonAnswer.Expired => "The deadline passed. England had pardoned some pirates and sent them to hunt others.",
                    _ when Date >= PardonEnds => "The deadline to take the king’s pardon has passed.",
                    _ => "England offers a pardon through 5 September 1718. Accept and promise to leave English shipping alone, or refuse and risk being hunted."
                });
            }
            reports.Reverse();
            return reports;
        }
    }

    private string WreckNews(TreasureHunt? wreck) => wreck switch
    {
        null => "",
        { Solved: true } => $" Your crew brought up {TreasureValue(wreck):N0} pesos in silver.",
        _ when WreckRemaining(wreck) == 0 => " The other crews have cleared the bank.",
        _ => $" About {WreckRemaining(wreck):N0} pesos remain within reach at {PlaceName(wreck.Mark)}."
    };

    private TreasureHunt? ReportWreck(TreasureHunt? wreck) => wreck is { Solved: true } ? wreck : AvailableWreck(wreck);

    private TreasureHunt? AvailableWreck(TreasureHunt? wreck) => wreck is { Solved: false } && WreckRemaining(wreck) > 0 ? wreck : null;

    private IEnumerable<TreasureHunt> HistoryWrecks()
    {
        if (AvailableWreck(State.EarthquakeWreck) is { } quake) yield return quake;
        if (AvailableWreck(State.FleetWreck) is { } fleet) yield return fleet;
    }

    private bool IsHistoryWreck(TreasureHunt hunt) => ReferenceEquals(hunt, State.EarthquakeWreck) || ReferenceEquals(hunt, State.FleetWreck);

    public int TreasureValue(TreasureHunt hunt) => CacheFor(hunt) is { } cache
        ? cache.Payout ?? (hunt.Solved ? hunt.Reward : hunt.Reward + CacheStakes(cache))
        : hunt.SalvagedPesos ?? WreckRemaining(hunt);

    private int WreckRemaining(TreasureHunt hunt)
    {
        if (!IsHistoryWreck(hunt)) return hunt.Reward;
        var opening = hunt.Id == TreasureHunt.FleetId ? State.FleetSilverAvailable ?? hunt.Reward : hunt.Reward;
        var days = Math.Max(0, Date.DayNumber - (hunt.Id == TreasureHunt.QuakeId ? Earthquake : FleetLost).DayNumber);
        return days >= WreckDays ? 0 : opening - days / 30 * (opening / 12);
    }

    private void TendHistory()
    {
        var today = ReportDay(State.Calendar);
        if (HasEarthquake)
        {
            if (today == Earthquake.AddDays(-3)) Note(LogKind.Port, "Boatmen report tremors in Port Royal. Warehouses on the quay are being emptied.");
            if (today == Earthquake) ShakePortRoyal();
        }
        if (HasFleetWreck)
        {
            if (today == FleetLost.AddDays(-7)) AnnounceSilverFleet();
            if (today == FleetLost)
            {
                WreckSilverFleet();
                State.FleetWreck = HistoryWreck(TreasureHunt.FleetId);
                Note(LogKind.Sea, "The treasure fleet broke up off Florida. Spanish boats are already looking for silver.");
                Record(State.Ports[SpanishDeparture], "Crews are fitting out to recover silver from the treasure fleet");
            }
        }
        if (today < PardonIssued.AddDays(-30) || !HasRoyalPardon) return;
        if (today == PardonIssued.AddDays(-30)) Note(LogKind.Nation, "An English packet brings talk of a pardon for pirates.");
        if (today == PardonIssued)
        {
            Note(LogKind.Nation, "The king offers a pardon to pirates. Read the proclamation in the historical chronicle.");
            if (State.Rivals.Find(r => r is { Id: "hornigold", Status: RivalStatus.Active, Patron: null }) is { } rival)
            {
                rival.Patron = Nation.England;
                rival.Goal = RivalGoal.Raid;
                ReportRival(rival, "Hornigold has taken an English pardon and gone hunting his old companions.");
            }
        }
        if (today == PardonEnds && State.RoyalPardon == RoyalPardonAnswer.Unanswered)
        {
            State.RoyalPardon = RoyalPardonAnswer.Expired;
            Note(LogKind.Nation, "The deadline to take the king's pardon has passed.");
        }
    }

    private void AnnounceSilverFleet()
    {
        Note(LogKind.Sea, "The Spanish silver fleet is sailing into heavy weather in the Florida passage.");
        Record(State.Ports[SpanishDeparture], "The silver fleet is due to make for the Florida Channel");
        if (State.SilverConvoy?.Year == FleetLost.Year || !Rules.Chart.Map.Passages.ContainsKey("florida")) return;
        var escort = State.Vessels.FirstOrDefault(v =>
            v.From == SpanishDeparture && v.Nation == Nation.Spain && v.Trade == Trade.Warship && Idle(v));
        if (escort is null) return;
        SetOut(escort, "florida");
        Record(State.Ports[SpanishDeparture], $"The {escort.Name} sailed ahead to watch the channel for the silver fleet");
    }

    private TreasureHunt? HistoryWreck(int id)
    {
        var name = id == TreasureHunt.QuakeId ? "Portland Bight" : "Cay Sal Bank";
        var mark = Rules.Chart.Marks.FirstOrDefault(entry => entry.Value.Name == name && entry.Value.Offshore()).Key;
        if (mark is null) return null;
        // The report provides the location, while the sounding book identifies the right bed.
        var hunt = new TreasureHunt
        {
            Id = id, Seed = (State.Treasures.FirstOrDefault()?.Seed ?? 0UL) ^ (ulong)(id + 65537),
            Mark = mark, Reference = SketchPoints(mark).Reference, Options = [mark], Matched = true,
        };
        SetBearings(hunt);
        return hunt;
    }

    private void ShakePortRoyal()
    {
        var town = State.Ports[PortRoyal];
        if (town.Population > 1) town.Population = Math.Max(1, (int)(town.Population * .46));
        town.Garrison /= 2;
        town.Fort /= 2;
        town.Wealth *= .36;
        town.Purse *= .40;
        town.Men *= .40;
        foreach (var good in Goods) town.Stores[good] *= good == Good.Provisions ? .10 : .28;
        town.StormUntil = Math.Max(town.StormUntil, Day + 45);
        var foodUntil = Day + 90;
        State.EarthquakeFoodUntil = foodUntil;
        town.RaidUntil[Good.Provisions] = Math.Max(town.RaidUntil.GetValueOrDefault(Good.Provisions), foodUntil);

        foreach (var ship in State.Vessels.Where(v => v.From == PortRoyal && v.Trade == Trade.Merchant && Idle(v)))
            ship.SailsOn = Math.Max(ship.SailsOn, Day + 14);

        State.EarthquakeWreck = HistoryWreck(TreasureHunt.QuakeId);
        Record(town, "The earthquake destroyed the harbourfront. Ships are carrying relief provisions");
        Note(LogKind.Port, "An earthquake has wrecked Port Royal. Food is scarce and wreckage lies in the bight.");
    }

    private double HistoricalTradeWeight(string port)
    {
        if (port != PortRoyal) return 1;
        var elapsed = Date.DayNumber - Earthquake.DayNumber;
        return elapsed is >= 0 and < 720 ? .35 + .65 * elapsed / 720 : 1;
    }

    public string? CannotBringEarthquakeRelief => Retired || !HasEarthquake || Date < Earthquake ? "No one has called for relief."
        : State.PortRoyalReliefDelivered ? "You have already brought food for the relief kitchens."
        : Date >= Earthquake.AddDays(ReliefDays) ? "The last of the relief kitchens has closed."
        : State.InPort != PortRoyal || !CanSave ? "Put in at Port Royal to land the food."
        : Company.Cargo.GetValueOrDefault(Good.Provisions) < ReliefTons ? $"Bring {ReliefTons} tons of free provisions."
        : null;

    public Reply BringEarthquakeRelief()
    {
        if (CannotBringEarthquakeRelief is { } why) return Reply.No(why);
        var port = State.Ports[PortRoyal];
        Company.Cargo[Good.Provisions] -= ReliefTons;
        port.Stores[Good.Provisions] += ReliefTons;
        port.Landings[Good.Provisions] = new Landing(Day, State.Flagship, ReliefTons);
        State.PortRoyalReliefDelivered = true;
        Company.Fortune += ReliefPay;
        Please(RulerOf(PortRoyal), 8, "you supplied the relief kitchens");
        var text = $"Landed {ReliefTons} tons of provisions for the survivors and received {ReliefPay} pesos.";
        Record(port, text);
        Note(LogKind.Trade, text);
        return Reply.Yes(text);
    }

    public Reply AnswerRoyalPardon(bool accept)
    {
        if (!PardonPending) return Reply.No("There is no open royal pardon to answer.");
        if (!CanSave || Player.Fate != Fate.Afloat) return Reply.No("Settle the danger before answering the king.");
        var service = With(Nation.England);
        State.RoyalPardon = accept ? RoyalPardonAnswer.Accepted : RoyalPardonAnswer.Refused;
        if (accept)
        {
            service.PardonUntil = Math.Max(service.PardonUntil, Day + Rules.Data.Amends.PardonDays);
            service.NextPardon = Math.Max(service.NextPardon, Day + Rules.Data.Amends.PardonAgain);
            Settle(Nation.England, Math.Max(State.Standing[Nation.England], Rules.Data.Amends.AfterPardon), "you accepted the king’s pardon");
            if (Outlawed) Hoist(new Ensign(Colours.Own));
            foreach (var hunter in State.Vessels.Where(v => v.Hunting && v.Nation == Nation.England)) Recall(hunter);
            return Reply.Yes("You have the king’s pardon and have promised to leave English ships alone.");
        }

        var before = State.Standing[Nation.England];
        State.Standing[Nation.England] = Math.Min(before, Math.Max(-100, Rules.Data.Standing.Hostile - 8));
        service.Why = "Worse. You refused the king’s pardon.";
        if (State.Standing[Nation.England] < before - 1e-6)
            RecordServiceNote(service, favorable: false, "You refused the king’s pardon", State.Standing[Nation.England] - before);
        service.PardonUntil = 0;
        service.HunterAfter = Day;
        service.Seen = new Sighting(Player.Position, Day);
        CommissionPardonHunter();
        Note(LogKind.Nation, "You refused the king’s pardon. English captains have orders to find you.", $"{before:0} to {State.Standing[Nation.England]:0} of 100");
        return Reply.Yes("You refused the pardon. England’s hunters will look for you near these waters.");
    }

    private void CommissionPardonHunter()
    {
        var rival = State.Rivals.Where(r => r.Status == RivalStatus.Active && RivalShip(r) is not null &&
            !r.Encounters.Captive && r.Patron is null or Nation.England)
            .OrderByDescending(r => r.Encounters.Allied).ThenByDescending(r => r.Id == "hornigold").FirstOrDefault();
        if (rival is null) return; // Existing English warships can still be ordered to hunt.
        var allied = rival.Encounters.Allied;
        rival.Patron = Nation.England;
        rival.Goal = RivalGoal.Hunt;
        rival.ToPlayer.Grudge = Math.Max(68, rival.ToPlayer.Grudge);
        rival.ToPlayer.Respect = Math.Min(45, rival.ToPlayer.Respect);
        rival.PlayerOff = NearestHarbour(Player.Position);
        rival.LastSeenPlayer = Day;
        if (allied)
        {
            rival.Encounters.Allied = false;
            if (rival.Vessel is not null && State.Consort?.Vessel == rival.Vessel) Dismiss();
        }
        ReportRival(rival, allied ? "Your former ally has taken the king’s pardon and will lead the hunt." : "The king has commissioned this captain to hunt you.");
    }

    private void UpgradeHistory()
    {
        // Keep past markets and settlements from the saved career. Sites that could still
        // be recovered remain available, and no historical reward is applied twice.
        var today = ReportDay(State.Calendar);
        if (HasEarthquake && today >= Earthquake && today < Earthquake.AddDays(WreckDays))
            State.EarthquakeWreck = HistoryWreck(TreasureHunt.QuakeId);
        if (HasFleetWreck && today >= FleetLost && today < FleetLost.AddDays(WreckDays))
            State.FleetWreck = HistoryWreck(TreasureHunt.FleetId);
        if (HasRoyalPardon && today >= PardonEnds)
            State.RoyalPardon = RoyalPardonAnswer.Expired;
    }

    private bool ValidHistory()
    {
        if (State.EarthquakeFoodUntil is { } expiry)
        {
            var firstExpiry = Earthquake.DayNumber - OpeningDate(StartYear).DayNumber + 90;
            if (!HasEarthquake || Date < Earthquake || expiry < firstExpiry || expiry >= firstExpiry + 1) return false;
        }
        if (!Enum.IsDefined(State.RoyalPardon) || State.RoyalPardon != RoyalPardonAnswer.Unanswered && (!HasRoyalPardon || Date < PardonIssued) ||
            State.PortRoyalReliefDelivered && (!HasEarthquake || Date < Earthquake)) return false;
        return Valid(State.EarthquakeWreck, TreasureHunt.QuakeId, HasEarthquake, Earthquake) &&
            Valid(State.FleetWreck, TreasureHunt.FleetId, HasFleetWreck, FleetLost);

        bool Valid(TreasureHunt? hunt, int id, bool enabled, DateOnly date)
        {
            if (hunt is null) return true;
            if (!enabled || Date < date || hunt.Id != id || hunt.CacheTitle is not null || !hunt.Matched || hunt.Corrected || hunt.Bought ||
                HistoryWreck(id) is not { } expected || hunt.Mark != expected.Mark || hunt.Reference != expected.Reference ||
                hunt.Options is not [var option] || option != hunt.Mark || hunt.Seed != expected.Seed ||
                (hunt.Solved ? hunt.SalvagedPesos is null or <= 0 || hunt.SalvagedPesos > hunt.Reward : hunt.SalvagedPesos is not null))
                return false;
            SetBearings(hunt);
            ValidateSalvage(hunt);
            return true;
        }
    }
}
