namespace OnTheAccount.Sim;

public sealed partial class Career
{
    public const int FugitiveWarrantDays = 45;
    private static readonly string[] FugitiveHideouts = ["the cooper’s shed", "the ropewalk loft", "the disused kiln"];
    private Dictionary<string, FugitiveCase> FugitiveRecords => Rules.Data.Fugitives;

    public static string ExitName(FugitiveExit exit) => exit switch
    {
        FugitiveExit.NorthGate => "North gate",
        FugitiveExit.MarketArch => "Market arch",
        FugitiveExit.FishSteps => "Fish steps",
        FugitiveExit.ServicePier => "Service pier",
        _ => throw new ArgumentOutOfRangeException(nameof(exit)),
    };

    public static string FugitiveWitnessName(FugitiveWitness witness) => witness switch
    {
        FugitiveWitness.Lamplighter => "The lamplighter",
        FugitiveWitness.Hawker => "The breakfast hawker",
        FugitiveWitness.WharfClerk => "The wharf clerk",
        _ => throw new ArgumentOutOfRangeException(nameof(witness)),
    };

    public IEnumerable<FugitiveLead> FugitiveLeads => FugitiveRecords
        .Where(entry => AtFugitivePort(entry.Value) && !State.Fugitives.ContainsKey(entry.Key) &&
            State.Officers.All(o => o.Id != entry.Key) && !State.DepartedOfficers.Contains(entry.Key))
        .Select(entry => new FugitiveLead(entry.Key, OfficerRules.Roster[entry.Key].Name, entry.Value.Port, entry.Value.Charge));

    public IReadOnlyCollection<Fugitive> FugitiveCasesKnown => State.Fugitives.Values;
    public bool HasCaughtFugitive => State.Fugitives.Values.Any(f =>
        f.Status is FugitiveStatus.Caught or FugitiveStatus.HandedIn or FugitiveStatus.Released or FugitiveStatus.Recruited);
    public Vessel? FugitivePursuit => FugitivePursuits.FirstOrDefault();
    public IEnumerable<Vessel> FugitivePursuits => State.Vessels.Where(IsFugitiveShip);
    public bool IsFugitiveShip(Vessel vessel) =>
        State.Fugitives.Values.Any(f => f.Status == FugitiveStatus.Fled && f.Vessel == vessel.Id);
    private bool OfficerIsFugitive(string id) =>
        State.Fugitives.TryGetValue(id, out var f) && f.Status != FugitiveStatus.Escaped;

    public string FugitiveName(Fugitive f) => OfficerRules.Roster[f.Id].Name;
    public string FugitivePort(Fugitive f) => FugitiveRecords[f.Id].Port;
    public string FugitiveCharge(Fugitive f) => f.Charge ?? FugitiveRecords[f.Id].Charge;
    public string FugitiveHidingPort(Fugitive f) => f.HidingPort ?? FugitivePort(f);
    public int FugitiveBounty(Fugitive f) => f.Bounty ?? FugitiveRecords[f.Id].Reward;
    public int FugitiveSupplyCredit(Fugitive f) => f.HidingPort != null && FugitiveHidingPort(f) != FugitivePort(f) ? 12 : 8;
    public string FugitiveAccount(Fugitive f) => FugitiveRecords[f.Id].Account;
    public DateOnly FugitiveWarrantExpires(Fugitive f) => ReportDay(f.Opened + FugitiveWarrantDays);
    private bool AtFugitivePort(FugitiveCase record) => !Retired && State.InPort == record.Port && Scene is null && Spoils is null;
    private bool OwnsFugitive(Fugitive f) => State.Fugitives.GetValueOrDefault(f.Id) == f;
    public bool CanInvestigate(Fugitive f) =>
        !Retired && OwnsFugitive(f) && f.Status == FugitiveStatus.Investigating && CanSave && State.InPort == FugitiveHidingPort(f);
    public Vessel? FugitiveShip(Fugitive f) =>
        f.Status == FugitiveStatus.Fled ? State.Vessels.Find(v => v.Id == f.Vessel) : null;

    public Reply OpenFugitiveCase(string id)
    {
        if (!FugitiveLeads.Any(lead => lead.Id == id)) return Reply.No("There is no warrant here that you can take.");
        var docket = FugitiveRecords[id];
        var harbours = Rules.Data.Towns.Keys.Where(k => k != docket.Port && k != docket.Refuge && IsActivePort(k) && PortAllowsEntry(k))
            .OrderBy(k => (Rules.Chart.Aim(k) - Rules.Chart.Aim(docket.Port)).Length).Take(3).ToArray();
        var moved = harbours.Length > 0 && luck.Chance(.55);
        var f = new Fugitive
        {
            Id = id, Opened = Day, HidingPlace = Pick(Enumerable.Range(0, FugitiveHideouts.Length).ToArray()),
            EscapeExit = Pick(Enum.GetValues<FugitiveExit>()),
            PaidWitness = luck.Chance(.55) ? Pick(Enum.GetValues<FugitiveWitness>()) : null,
            HidingPort = moved ? Pick(harbours) : docket.Port,
            Charge = moved ? $"{docket.Charge.TrimEnd('.')} and using stolen transit papers." : docket.Charge,
            Bounty = docket.Reward + (moved ? 170 : 0),
        };
        State.Fugitives.Add(id, f);
        Note(LogKind.Name, $"You took up the warrant for {FugitiveName(f)} at {PlaceName(FugitivePort(f))}.");
        var next = $"Three witnesses await at {PlaceName(FugitiveHidingPort(f))}. The warrant offers {FugitiveBounty(f)} pesos and runs for {FugitiveWarrantDays} days.";
        Note(LogKind.Name, next);
        return Reply.Yes(next);
    }

    public Reply QuestionFugitiveWitness(Fugitive f, FugitiveWitness witness)
    {
        if (!CanInvestigate(f) || !Enum.IsDefined(witness)) return Reply.No("That witness is unavailable.");
        var clue = ReadFugitiveClue(f, witness);
        if (f.Heard.Add(witness)) Note(LogKind.Name, $"{clue.Name} on {FugitiveName(f)}. {clue.Testimony}");
        return Reply.Yes(clue.Testimony);
    }

    public IEnumerable<FugitiveClue> FugitiveClues(Fugitive f) =>
        OwnsFugitive(f) ? f.Heard.Order().Select(witness => ReadFugitiveClue(f, witness)) : [];

    private static FugitiveClue ReadFugitiveClue(Fugitive fugitive, FugitiveWitness witness)
    {
        var paid = fugitive.PaidWitness == witness;
        var place = FugitiveHideouts[paid ? (fugitive.HidingPlace + 1) % FugitiveHideouts.Length : fugitive.HidingPlace];
        var exits = Enum.GetValues<FugitiveExit>();
        var alternate = exits[((int)fugitive.EscapeExit + 1) % exits.Length];
        var decoy = exits[((int)fugitive.EscapeExit + 3) % exits.Length];
        var first = (int)fugitive.EscapeExit < (int)alternate ? fugitive.EscapeExit : alternate;
        var second = first == fugitive.EscapeExit ? alternate : fugitive.EscapeExit;
        return witness switch
        {
            FugitiveWitness.Lamplighter => new(witness, FugitiveWitnessName(witness), place, paid
                ? $"A neighbour paid me for an extra turn that night. I saw them enter {place} and put a runner by the {ExitName(decoy).ToLowerInvariant()}."
                : $"I was trimming a wick when I saw them at {place}. A runner kept going to the {ExitName(first).ToLowerInvariant()}."),
            FugitiveWitness.Hawker => new(witness, FugitiveWitnessName(witness), place, paid
                ? $"Someone bought all my bread and asked what I saw. They came out of {place}, ready to run to the {ExitName(decoy).ToLowerInvariant()}."
                : $"I delivered a hot meal to {place}. The man who took it asked if the {ExitName(second).ToLowerInvariant()} was still clear."),
            _ => new(witness, FugitiveWitnessName(witness), place, paid
                ? $"A runner brought a copy of the booking from {place}. It says to watch for a signal at the {ExitName(decoy).ToLowerInvariant()}."
                : $"I have the booking in front of me. Their boat will take the first signal from the {ExitName(first).ToLowerInvariant()} or the {ExitName(second).ToLowerInvariant()}. The boatman delivered the chit to {place}."),
        };
    }

    public Reply SearchForFugitive(Fugitive f, FugitiveWitness trust, FugitiveExit first, FugitiveExit second)
    {
        if (!CanInvestigate(f)) return Reply.No("Return to the latest hiding port named on the warrant.");
        if (f.Heard.Count != 3 || !f.Heard.Contains(trust)) return Reply.No("Hear from all three witnesses first.");
        if (!Enum.IsDefined(first) || !Enum.IsDefined(second) || first == second) return Reply.No("Post two crews at two different exits.");
        if (Player.Crew < Flagship.MinCrew + 4) return Reply.No("You need four hands beyond your sailing crew to watch both exits.");

        if (trust != f.PaidWitness && (first == f.EscapeExit || second == f.EscapeExit))
        {
            f.Status = FugitiveStatus.Caught;
            var news = $"Your watch at the {ExitName(f.EscapeExit).ToLowerInvariant()} took {FugitiveName(f)} alive.";
            Note(LogKind.Name, news);
            return Reply.Yes(news);
        }

        var getaway = LaunchFugitiveGetaway(f);
        var miss = trust == f.PaidWitness ? "The hiding place was empty." : $"Nobody was watching the {ExitName(f.EscapeExit).ToLowerInvariant()}.";
        var escape = $"{miss} {FugitiveName(f)} sailed for {PlaceName(getaway.To)} aboard the {getaway.Name}.";
        Note(LogKind.Name, escape);
        return Reply.Yes(escape);
    }

    private Vessel LaunchFugitiveGetaway(Fugitive f)
    {
        var dossier = FugitiveRecords[f.Id];
        var hiding = FugitiveHidingPort(f);
        var at = Rules.Chart.Map.Harbours[hiding].Anchorage();
        var kind = Rules.Ships["sloop"];
        var path = Rules.Chart.RouteFrom(at, dossier.Refuge);
        var getaway = new Vessel
        {
            Id = State.NextVessel++, Name = dossier.Ship, Kind = "sloop", Nation = Nation.Pirates, Trade = Trade.Merchant, Temper = "cautious",
            From = hiding, To = dossier.Refuge, Position = path[0], Way = path, Along = 70, Cargo = [], Gold = 0,
            Crew = kind.MinCrew + 5, Guns = 2, Hull = 1, Sails = .76, SailsOn = Day, Lying = false, Ship = -1,
        };
        getaway.Position = Reached(getaway, out _);
        State.Vessels.Add(getaway);
        f.Status = FugitiveStatus.Fled;
        f.Vessel = getaway.Id;
        return getaway;
    }

    private bool ArrivedFugitive(Vessel vessel) => EndFugitiveVoyage(vessel, FugitiveStatus.Escaped);
    private bool LostFugitive(Vessel vessel) => EndFugitiveVoyage(vessel, FugitiveStatus.Lost);
    private bool CaptureFugitive(Vessel vessel) => EndFugitiveVoyage(vessel, FugitiveStatus.Caught);

    private bool EndFugitiveVoyage(Vessel vessel, FugitiveStatus status)
    {
        var f = State.Fugitives.Values.FirstOrDefault(f => f.Status == FugitiveStatus.Fled && f.Vessel == vessel.Id);
        if (f is null) return false;

        f.Vessel = null;
        f.Status = status;
        if (vessel.Ship >= 0 && World.Find(vessel.Ship) is { } ship) World.Remove(ship);
        near.Remove(vessel.Ship);
        State.Vessels.Remove(vessel);
        var name = FugitiveName(f);
        var news = status switch
        {
            FugitiveStatus.Caught => $"You took {name} from the {vessel.Name} and let the boat carry her crew home.",
            FugitiveStatus.Escaped => $"{name} slipped ashore at {PlaceName(vessel.To)} and disappeared.",
            _ => $"{name} was last seen aboard the {vessel.Name} before she was lost.",
        };
        Note(LogKind.Name, news);
        return true;
    }

    private void TendFugitives()
    {
        foreach (var f in State.Fugitives.Values.Where(f => f.Status == FugitiveStatus.Investigating && Day - f.Opened >= FugitiveWarrantDays))
        {
            var getaway = LaunchFugitiveGetaway(f);
            Note(LogKind.Name, $"The warrant expired at {PlaceName(FugitiveHidingPort(f))}. {FugitiveName(f)} sailed for {PlaceName(getaway.To)} aboard the {getaway.Name}.");
        }
    }

    public IEnumerable<FugitiveChoice> FugitiveChoices(Fugitive f)
    {
        if (!OwnsFugitive(f)) yield break;
        var dossier = FugitiveRecords[f.Id];
        if (f.Status == FugitiveStatus.Caught)
        {
            var profile = OfficerRules.Roster[f.Id];
            yield return new("hand-in", $"Hand over the prisoner · {FugitiveBounty(f)} pesos",
                State.InPort == dossier.Port ? null : $"Bring the prisoner to {PlaceName(dossier.Port)}.");
            yield return new("release", $"Free them for a letter of credit covering up to {FugitiveSupplyCredit(f)} tons of provisions");
            yield return new("recruit", $"Offer a place as {Duty(profile.Job)}", NoOfficerPlace(profile.Job));
        }
        else if (f.Status == FugitiveStatus.Released && !f.FavourUsed)
        {
            yield return new("favour", $"Call in the favour · take up to {FugitiveSupplyCredit(f)} tons of provisions",
                State.InPort is not { } here ? "You need to be at a merchant’s counter."
                    : FavourTons(f, here) < 1 ? "You need room in the hold and provisions in this port." : null);
        }
    }

    private double FavourTons(Fugitive fugitive, string port) => Math.Floor(Math.Min(FugitiveSupplyCredit(fugitive), Math.Min(Room, State.Ports[port].Stores[Good.Provisions])));

    public Reply ResolveFugitive(Fugitive f, string action)
    {
        if (Retired || Scene is not null || Spoils is not null || World.Engagement is not null || Player.Fate != Fate.Afloat)
            return Reply.No("Finish what you are doing first.");
        if (FugitiveChoices(f).FirstOrDefault(c => c.Key == action) is not { } choice) return Reply.No("That offer is no longer open.");
        if (choice.Closed is { } closed) return Reply.No(closed);
        var name = FugitiveName(f);
        string response;
        switch (action)
        {
            case "hand-in":
                f.Status = FugitiveStatus.HandedIn;
                Company.Chest += FugitiveBounty(f);
                response = $"You handed over {name} at {PlaceName(FugitivePort(f))} and collected {FugitiveBounty(f)} pesos.";
                break;
            case "release":
                f.Status = FugitiveStatus.Released;
                GiveWord(3, $"You let {name} go free");
                response = $"{name} left a letter of credit for {FugitiveSupplyCredit(f)} tons of provisions. You can use it once at any merchant.";
                break;
            case "recruit":
                var recruit = Candidate(f.Id, OfficerRules.Roster[f.Id]);
                f.Status = FugitiveStatus.Recruited;
                SignOfficer(recruit);
                response = $"{name} signed on as your {Duty(recruit.Job)}.";
                break;
            case "favour":
                var here = State.InPort!;
                var tons = FavourTons(f, here);
                f.FavourUsed = true;
                State.Ports[here].Stores[Good.Provisions] -= tons;
                Company.Cargo[Good.Provisions] += tons;
                response = $"The merchant honoured {name}’s letter and loaded {tons:0} tons of provisions.";
                break;
            default:
                throw new InvalidOperationException("Unknown fugitive resolution.");
        }

        Note(LogKind.Name, response);
        return Reply.Yes(response);
    }

    private void ValidateFugitives()
    {
        var ships = new HashSet<int>();
        foreach (var (id, f) in State.Fugitives)
        {
            if (id != f.Id || !FugitiveRecords.TryGetValue(id, out var dossier) || !OfficerRules.Roster.ContainsKey(id) ||
                f.Bounty is { } bounty && (bounty < 1 || bounty > 10_000) ||
                f.HidingPort is { } hiding && (!Rules.Data.Towns.ContainsKey(hiding) || hiding == dossier.Refuge) ||
                f.Charge is { } charge && string.IsNullOrWhiteSpace(charge) ||
                f.HidingPlace < 0 || f.HidingPlace >= FugitiveHideouts.Length ||
                !Enum.IsDefined(f.EscapeExit) || !Enum.IsDefined(f.Status) ||
                f.PaidWitness is { } paid && !Enum.IsDefined(paid) ||
                !double.IsFinite(f.Opened) || f.Opened < 0 || f.Opened > Day || f.Heard.Any(w => !Enum.IsDefined(w)) ||
                f.Status is (FugitiveStatus.Fled or FugitiveStatus.Caught or FugitiveStatus.HandedIn or FugitiveStatus.Released or FugitiveStatus.Recruited)
                    && f.Heard.Count != 3 && Day - f.Opened < FugitiveWarrantDays ||
                f.FavourUsed && f.Status != FugitiveStatus.Released || (f.Status == FugitiveStatus.Fled) != f.Vessel.HasValue ||
                f.Vessel is { } vessel && (!ships.Add(vessel) || State.Vessels.Find(v => v.Id == vessel) is not
                    { Lying: false, Nation: Nation.Pirates, Trade: Trade.Merchant, Kind: "sloop" } boat ||
                    boat.Name != dossier.Ship || boat.From != FugitiveHidingPort(f) || boat.To != dossier.Refuge) ||
                f.Status == FugitiveStatus.Recruited && !State.Officers.Any(o => o.Id == id) && !State.DepartedOfficers.Contains(id) ||
                f.Status is not (FugitiveStatus.Recruited or FugitiveStatus.Escaped) && State.Officers.Any(o => o.Id == id))
                throw new InvalidDataException("The fugitive records contain an invalid warrant or vessel.");
        }
    }
}
