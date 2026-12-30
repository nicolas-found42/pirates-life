using System.Reflection;
using System.Text.Json;
using OnTheAccount.Sim;

if (args.Length != 2) throw new ArgumentException("Usage: ContentCompliance <game/data> <output.json>");
var dataPath = Path.GetFullPath(args[0]);
var rules = new CareerRules(Read<CareerData>("career.json"), Read<Tuning>("tuning.json"),
    Read<WeatherTuning>("weather.json"), Read<Dictionary<string, ShipClass>>("ships.json"),
    Read<Dictionary<string, Temperament>>("temperaments.json"), Read<BoardingData>("boardings.json").Tuning,
    new Chart(Read<MapData>("map.json")));

var book = EncyclopediaBook.Build(rules);
var articles = book.All.Select(entry => new
{
    entry.Id,
    entry.Category,
    entry.Title,
    entry.Links,
    entry.Picture,
    HasText = !string.IsNullOrWhiteSpace(entry.Summary) &&
        entry.Paragraphs.Length > 0 && entry.Paragraphs.All(paragraph => !string.IsNullOrWhiteSpace(paragraph)),
    Resolves = ReferenceEquals(entry, book.Find(entry.Id)) &&
        book.InCategory(entry.Category).Contains(entry),
}).ToArray();

var journal = Journal(rules, Path.ChangeExtension(args[1], ".career"));
var warrants = Warrants(rules);
var result = new
{
    EncyclopediaBook.Categories, Articles = articles, Journal = journal, Warrants = warrants,
    Conversation = Conversation(rules, Path.ChangeExtension(args[1], ".speech.career")),
    PortNews = PortNews(rules),
    MarketNews = MarketNews.Measure(rules, args[1]),
    StoryJournal = StoryJournal(rules),
    PoliticalJournal = PoliticalJournal(rules),
    BattleJournal = BattleJournal(rules),
    OriginalMechanics = OriginalMechanics(book),
    SmugglingJournal = SmugglingJournal(rules),
};
File.WriteAllText(args[1], JsonSerializer.Serialize(result, new JsonSerializerOptions
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
}));

T Read<T>(string filename) => DataFile.Load<T>(Path.Combine(dataPath, filename));

static object Conversation(CareerRules rules, string savePath)
{
    // Match --seed=3 --call=antigua and save before asking for the introduction.
    var career = new Career(rules, 3);
    if (career.State.InPort is not null) Require(career.LeavePort());
    career.Stand(rules.Chart.Places["antigua"], 0);
    Require(career.EnterPort());
    var saved = career.Save();
    File.WriteAllText(savePath, saved);
    var first = career.BartenderCourtship();
    var repeat = career.BartenderCourtship();
    var reopened = Career.Load(rules, saved, "Tavern probe");
    var loaded = reopened.BartenderCourtship();
    return new
    {
        Advice = first,
        Repeated = first is not null && first == repeat && first == loaded,
        Unchanged = career.Save() == saved,
        Journal = career.Log.SequenceEqual(reopened.Log),
    };
}

static object Journal(CareerRules rules, string savePath)
{
    var career = new Career(rules, 7);
    Require(career.LeavePort());
    var add = typeof(Career).GetMethod("Note", BindingFlags.NonPublic | BindingFlags.Instance)
        ?? throw new MissingMethodException(nameof(Career), "Note");
    career.State.Log.Clear();
    var snapshots = new List<object>();
    for (var index = 1; index <= 401; index++)
    {
        add.Invoke(career, [LogKind.Sea, $"Journal fixture {index:D3}", null]);
        if (index is 80 or 81 or 400 or 401)
            snapshots.Add(new { Appended = index, Stored = career.Log.Count, First = career.Log[0].Text });
    }
    var saved = career.Save();
    File.WriteAllText(savePath, saved);
    var reopened = Career.Load(rules, saved, "Journal probe");
    return new { Snapshots = snapshots, RoundTrip = career.Log.SequenceEqual(reopened.Log) };
}

static object Warrants(CareerRules rules)
{
    var career = new Career(rules, 7);
    career.State.Peace = double.MaxValue;
    var entry = career.FugitiveLeads.Single();
    var before = career.Log.Count;
    Require(career.OpenFugitiveCase(entry.Id));
    var warrant = career.FugitiveCasesKnown.Single();
    var name = career.FugitiveName(warrant);
    var hidingPort = career.FugitiveHidingPort(warrant);
    var openingNotes = career.Log.Skip(before).ToArray();
    if (career.State.InPort is not null) Require(career.LeavePort());
    career.Player.MoveTo(rules.Chart.Places[hidingPort], 0, 0);
    Require(career.EnterPort());

    foreach (var witness in Enum.GetValues<FugitiveWitness>())
        Require(career.QuestionFugitiveWitness(warrant, witness));
    var accounts = career.FugitiveClues(warrant).GroupBy(clue => clue.Place).Single(claims => claims.Count() >= 2);
    var exits = Enum.GetValues<FugitiveExit>().Where(exit => accounts.Any(clue =>
        clue.Testimony.Contains(Career.ExitName(exit), StringComparison.OrdinalIgnoreCase))).ToArray();
    if (exits.Length != 2) throw new InvalidDataException("Expected two corroborated exits.");

    before = career.Log.Count;
    Require(career.SearchForFugitive(warrant, accounts.First().Witness, exits[0], exits[1]));
    var arrestNotes = career.Log.Skip(before).ToArray();
    var reopened = Career.Load(rules, career.Save(), "Warrant probe");
    return new
    {
        Opened = openingNotes.Any(note => note.Text.Contains(name, StringComparison.Ordinal) &&
            note.Text.Contains(career.PlaceName(hidingPort), StringComparison.Ordinal)),
        Arrest = warrant.Status == FugitiveStatus.Caught &&
            arrestNotes.Any(note => note.Text.Contains(name, StringComparison.Ordinal)),
        RoundTrip = reopened.HasCaughtFugitive && career.Log.SequenceEqual(reopened.Log),
    };
}

static void Require(Reply reply)
{
    if (!reply.Done) throw new InvalidOperationException(reply.Text);
}

static object PortNews(CareerRules rules)
{
    var seedlings = NewAtSea(rules);
    var village = seedlings.Settlements.First(site => site.Kind == SettlementKind.European);
    seedlings.Player.MoveTo(rules.Chart.Aim(village.Mark), 0, 0);
    Require(seedlings.VisitSettlement(village));
    var target = seedlings.SeedlingTargets(village).First();
    var market = seedlings.State.Ports[target];
    var bonus = market.SugarBonus;
    Require(seedlings.DispatchSeedlings(village, target));
    var seedShip = seedlings.State.Vessels.Single(ship => ship.Dispatch?.Purpose == Consignment.Seedlings);
    Require(seedlings.LeaveSettlement());
    Depart(seedlings, seedShip);
    var seedLost = Career.Load(rules, seedlings.Save(), "Intercepted seedlings");
    var caught = seedLost.State.Vessels.Single(ship => ship.Id == seedShip.Id);
    var wreck = BringShipIntoView(seedLost, caught);
    var interceptedBefore = seedLost.Log.Count;
    seedLost.Take(wreck);
    Require(seedLost.DecidePrize(PrizeFate.Sink));
    var specializedLoss = HasEntry(seedLost, interceptedBefore, LogKind.Sea, caught.Name,
        "will never bring sugar seedlings", seedLost.PlaceName(target));
    Call(seedlings, target);
    Arrive(seedlings, seedShip);
    var seedResult = market.SugarBonus > bonus &&
        market.Tidings.Contains(seedShip.Name, StringComparison.Ordinal) &&
        seedlings.Log.Any(note => note.Kind == LogKind.Trade &&
            note.Text.Contains(seedShip.Name, StringComparison.Ordinal) &&
            note.Text.Contains(seedlings.PlaceName(target), StringComparison.Ordinal)) &&
        seedLost.State.Ports[target].SugarBonus == bonus;

    var amnesty = NewAtSea(rules);
    var mission = amnesty.Settlements.First(site => site.Kind == SettlementKind.Mission);
    var crown = Nation.Spain;
    amnesty.State.Standing[crown] = amnesty.Rules.Data.Standing.Hostile - 45;
    amnesty.Player.MoveTo(rules.Chart.Aim(mission.Mark), 0, 0);
    Require(amnesty.VisitSettlement(mission));
    Require(amnesty.DispatchAmnestyPriest(crown));
    var priest = amnesty.State.Vessels.Single(ship => ship.Dispatch?.Purpose == Consignment.Amnesty);
    var landing = amnesty.State.Ports[priest.To];
    landing.Heat = 25;
    var pending = amnesty.Hostile(crown);
    Require(amnesty.LeaveSettlement());
    Depart(amnesty, priest);
    var priestLost = Career.Load(rules, amnesty.Save(), "Intercepted amnesty");
    priestLost.Lose(priestLost.State.Vessels.Single(ship => ship.Id == priest.Id), byPlayer: true);
    Arrive(amnesty, priest);
    var amnestyResult = pending && priestLost.Hostile(crown) && !amnesty.Hostile(crown) && landing.Heat == 0 &&
        landing.Tidings.Contains(priest.Name, StringComparison.Ordinal) &&
        amnesty.Log.Any(note => note.Text.Contains(priest.Name, StringComparison.Ordinal) &&
            note.Text.Contains(amnesty.PlaceName(priest.To), StringComparison.Ordinal));

    return new
    {
        Seedlings = seedResult,
        SpecializedLoss = specializedLoss,
        Amnesty = amnestyResult,
        Governor = Escort(rules, Consignment.Governor),
        Immigration = Escort(rules, Consignment.Settlers),
    };
}

static object Escort(CareerRules rules, Consignment kind)
{
    var career = NewAtSea(rules);
    var patron = career.Settlements.FirstOrDefault(site => site.Kind == SettlementKind.European &&
        career.CivicEscortOffers(site).Any(offer => offer.Kind == kind));
    if (patron is null)
    {
        career.Pass(30);
        patron = career.Settlements.First(site => site.Kind == SettlementKind.European &&
            career.CivicEscortOffers(site).Any(offer => offer.Kind == kind));
    }
    career.Player.MoveTo(rules.Chart.Aim(patron.Mark), 0, 0);
    Require(career.VisitSettlement(patron));
    var offer = career.CivicEscortOffers(patron).First(item => item.Kind == kind);
    Require(career.AcceptCivicEscort(patron, offer.ToPort));
    var ship = career.State.Vessels.Single(vessel => vessel.Id == offer.Vessel);
    var place = career.State.Ports[offer.ToPort];
    var governorBefore = place.Governor;
    var populationBefore = place.Population;
    Require(career.LeaveSettlement());
    Depart(career, ship);

    var lost = Career.Load(rules, career.Save(), "Intercepted civic escort");
    lost.Lose(lost.State.Vessels.Single(vessel => vessel.Id == ship.Id), byPlayer: true);
    var lostPort = lost.State.Ports[offer.ToPort];
    var overdue = lostPort.Expected.Single(entry => entry.Ship == ship.Name);
    lost.Pass(overdue.Day - lost.Day + 1.1);
    Call(career, offer.ToPort);
    Arrive(career, ship);

    return new
    {
        Arrived = kind == Consignment.Governor ? place.Governor == offer.Nominee : place.Population > populationBefore,
        Intercepted = lostPort.Tidings.Contains(ship.Name, StringComparison.Ordinal) &&
            lost.State.Missions.Any(order => order.Vessel == ship.Id && order.State == Progress.Failed) &&
            (kind != Consignment.Governor || lostPort.Governor == governorBefore),
        DestinationNews = place.Tidings.Contains(ship.Name, StringComparison.Ordinal),
        CaptainLog = career.Log.Any(note => note.Kind == LogKind.Port &&
            note.Text.Contains(ship.Name, StringComparison.Ordinal) &&
            note.Text.Contains(career.PlaceName(offer.ToPort), StringComparison.Ordinal)),
    };
}

static Career NewAtSea(CareerRules rules)
{
    var career = new Career(rules, 7);
    career.State.Peace = double.MaxValue;
    career.Company.Chest = 1000;
    Require(career.LeavePort());
    return career;
}

static void Call(Career career, string port)
{
    if (career.State.InPort is not null) Require(career.LeavePort());
    career.Player.MoveTo(career.Rules.Chart.Places[port], 0, 0);
    Require(career.EnterPort());
}

static void Depart(Career career, Vessel ship)
{
    if (ship.Lying) career.Pass(ship.SailsOn - career.Day + 0.4);
    if (ship.Lying || ship.Way.Length == 0)
        throw new InvalidDataException("Expected a dispatch to be at sea before the arrival fixture.");
}

static void Arrive(Career career, Vessel ship)
{
    var length = ship.Way.Zip(ship.Way.Skip(1)).Sum(pair => (pair.First - pair.Second).Length);
    ship.SailsOn = career.Day - 1;
    ship.Along = length + 100;
    career.Pass(0.2);
}

static object StoryJournal(CareerRules rules)
{
    var account = new Career(rules, 7);
    var initial = account.Log.Count;
    var briefing = account.OpenAccount();
    Require(briefing);
    var source = account.AccountDestination(Subscriber.Insurer)
        ?? throw new InvalidDataException("The insurer's initial witness has no port.");
    Call(account, source);
    var testimony = account.Pursue(Subscriber.Insurer, "witness");
    Require(testimony);
    var witness = HasEntry(account, initial, LogKind.Name, testimony.Text,
        account.SubscriberName(Subscriber.Insurer));
    var ongoing = Career.Load(rules, account.Save(), "Subscriber journal");
    var inquiry = ongoing.Investigating && witness &&
        HasEntry(ongoing, initial, LogKind.Name, briefing.Text, "Good Intent") &&
        HasEntry(ongoing, initial, LogKind.Name, testimony.Text);

    var relationships = new Career(rules, 29);
    relationships.State.Peace = double.MaxValue;
    var contact = rules.Data.Partners.Single(profile => profile.Id == "reid");
    Call(relationships, contact.Port);
    relationships.State.Ports[contact.Port].Visits = Math.Max(2, relationships.State.Ports[contact.Port].Visits);
    relationships.Company.Fortune = 6500;
    var before = relationships.Log.Count;
    var introduction = relationships.ChoosePartner(contact, "meet");
    Require(introduction);
    Require(relationships.ChoosePartner(contact, contact.Preference == Confidence.Kept ? "private" : "public"));
    Require(relationships.ChoosePartner(contact, "gift"));
    Call(relationships, contact.Correspondent);
    relationships.Company.Cargo[contact.FavourGood] = contact.FavourTons;
    Require(relationships.ChoosePartner(contact, "favour"));
    Call(relationships, contact.Port);
    if (relationships.PartnerChoices(contact).Any(choice => choice.Key == "invitation" && choice.Closed is null))
        Require(relationships.ChoosePartner(contact, "invitation"));
    var courtship = relationships.ChoosePartner(contact, "court");
    Require(courtship);
    var courtshipNoted = HasEntry(relationships, before, LogKind.Name, introduction.Text, contact.Name) &&
        HasEntry(relationships, before, LogKind.Name, courtship.Text, contact.Name);

    before = relationships.Log.Count;
    Require(relationships.TriggerKidnapping(contact));
    var launched = HasEntry(relationships, before, LogKind.Name, contact.Name, Career.MendozaName);
    var ship = relationships.MendozaVessel ?? throw new InvalidDataException("No Mendoza ship.");
    for (var day = 0; day < 60 && !ship.Lying; day++) relationships.Pass(1);
    var landing = relationships.RescueShorePort ?? throw new InvalidDataException("No shore rescue window.");
    var shoreNote = HasEntry(relationships, before, LogKind.Name, Career.MendozaName, relationships.PlaceName(landing), "35 days");
    var restored = Career.Load(rules, relationships.Save(), "Hostage journal");
    Call(restored, landing);
    var treasure = restored.Company.Chest;
    Require(restored.RescueAshore(true));

    return new
    {
        Inquiry = inquiry,
        Courtship = courtshipNoted,
        Hostage = launched && shoreNote && restored.WasPartnerRescued(contact) &&
            restored.Company.Chest - treasure == Career.MendozaRescueReward &&
            HasEntry(restored, before, LogKind.Name, contact.Name, "is safe", restored.PlaceName(contact.Port)),
    };
}

static object PoliticalJournal(CareerRules rules)
{
    var career = new Career(rules, 7);
    career.State.Peace = double.MaxValue;
    var england = Nation.England;
    var france = Nation.France;
    var spain = Nation.Spain;
    foreach (var existing in career.State.Pacts)
    {
        existing.Crown = false;
        existing.Local = null;
    }
    career.State.Divided = null;
    foreach (var crown in new[] { england, france, spain })
    {
        career.With(crown).Rank = rules.Data.Service.Exclusive;
        career.State.Standing[crown] = 85;
    }
    Call(career, career.Capital(england));
    career.Proclaim(new Decree(england, france, War: false));
    var count = career.Log.Count;
    career.Proclaim(new Decree(england, france, War: true));
    var war = HasEntry(career, count, LogKind.Nation, "England", "France", "at war") &&
        career.AtWar(england, france);
    career.Proclaim(new Decree(england, spain, War: false));
    career.Proclaim(new Decree(england, spain, War: true));
    var opposed = career.ReportedRelations(england).Foes;
    var diplomacy = war && opposed.Contains(france) && opposed.Contains(spain) &&
        HasEntry(career, count, LogKind.Nation, "England", "Spain", "at war");
    var loyaltyBefore = career.Log.Count;
    Require(career.DeclareFor(england));
    Require(career.DeclareFor(england));
    var loyalty = career.With(england).Rank == rules.Data.Service.Exclusive &&
        career.With(france).Rank < rules.Data.Service.Exclusive && career.With(spain).Rank < rules.Data.Service.Exclusive &&
        HasEntry(career, loyaltyBefore, LogKind.Nation, "France", "declared for England") &&
        HasEntry(career, loyaltyBefore, LogKind.Nation, "Spain", "declared for England");
    var peaceBefore = career.Log.Count;
    career.Proclaim(new Decree(england, france, War: false));
    var peace = !career.AtWar(england, france) && HasEntry(career, peaceBefore, LogKind.Nation, "England", "France", "at peace");

    var contacts = new Career(rules, 7);
    contacts.State.Peace = double.MaxValue;
    var rival = contacts.State.Rivals.First(candidate => contacts.RivalShip(candidate) is not null);
    var vessel = contacts.RivalShip(rival)!;
    var nearbyPort = contacts.ActivePorts.MinBy(port => (rules.Chart.Places[port] - vessel.Position).Length)
        ?? throw new InvalidDataException("No nearby port for a rival sighting.");
    Call(contacts, nearbyPort);
    var teacher = contacts.RivalRumours(RivalClueSource.Tavern).First();
    var reportBefore = contacts.Log.Count;
    Require(contacts.AskAboutRival(teacher, RivalClueSource.Tavern));
    var intel = contacts.RivalIntel(teacher);
    var sighting = intel is { HasSighting: true } &&
        HasEntry(contacts, reportBefore, LogKind.Name, intel.Source, contacts.Profile(teacher).Name);

    return new { Diplomacy = diplomacy && peace, Loyalty = loyalty, Sighting = sighting, Convoy = ConvoyJournal(rules) };
}

static bool ConvoyJournal(CareerRules rules)
{
    const string haven = "santiago";
    var career = new Career(rules, 7);
    career.State.Peace = double.MaxValue;
    var spanish = career.State.Vessels.Where(ship => ship.Nation == Nation.Spain).ToArray();
    var reserve = spanish.Where(ship => ship.Trade == Trade.Merchant).Take(2)
        .Append(spanish.First(ship => ship.Trade == Trade.Warship)).ToArray();
    foreach (var ship in spanish) ship.SailsOn = double.MaxValue;
    foreach (var ship in reserve)
    {
        ship.Lying = true;
        ship.From = haven;
        ship.To = haven;
        ship.SailsOn = 0;
        ship.Position = rules.Chart.Places[haven];
        ship.Way = [];
        career.State.Missions.RemoveAll(order => order.Vessel == ship.Id);
    }
    var boundary = new DateOnly(1691, 3, 31).DayNumber - Career.OpeningDate(career.StartYear).DayNumber;
    career.World.Skip(boundary - career.Day);
    career.State.Calendar = boundary;
    career.State.Moved = boundary;
    career.Pass(1);
    Call(career, haven);
    var before = career.Log.Count;
    Require(career.AskAboutSilverConvoy());
    var lead = career.SilverConvoyLead;
    return lead is { Ships: 3 } && lead.Observed == career.Date &&
        HasEntry(career, before, LogKind.Sea, lead.Source, "silver convoy", career.PlaceName(lead.To)) &&
        Career.Load(rules, career.Save(), "Silver journal").SilverConvoyLead == lead;
}

static bool HasEntry(Career career, int count, LogKind kind, params string[] words) =>
    career.Log.Skip(count).Any(entry => entry.Kind == kind &&
        words.All(word => entry.Text.Contains(word, StringComparison.Ordinal)));

static object BattleJournal(CareerRules rules)
{
    var career = NewAtSea(rules);
    var spanish = Nation.Spain;
    var ship = career.State.Vessels.First(vessel => vessel is { Nation: Nation.Spain, Trade: Trade.Merchant, Dispatch: null }
        && rules.Chart.Places.ContainsKey(vessel.To) && career.RivalOf(vessel) is null);
    career.Player.Fit(crew: 70);
    var hull = BringShipIntoView(career, ship);

    career.State.Standing[spanish] = rules.Data.Standing.Hostile + 1;
    var allies = new[] { Nation.England, Nation.France };
    foreach (var ally in allies)
    {
        career.State.Standing[ally] = 0;
        career.Proclaim(new Decree(ally, spanish, War: true));
    }
    var treasure = career.Company.Chest;
    var aboard = Math.Round(ship.Gold);
    var before = career.Log.Count;
    career.Take(hull);
    var captured = career.Spoils?.Name == ship.Name && career.Company.Chest == treasure + aboard &&
        HasEntry(career, before, LogKind.Battle, ship.Name, "You have taken", $"{aboard:0} pesos");
    var offense = career.State.Standing[spanish] < rules.Data.Standing.Hostile + 1 &&
        HasEntry(career, before, LogKind.Nation, "Spain: worse", ship.Name);
    var hunting = career.Hostile(spanish) &&
        HasEntry(career, before, LogKind.Nation, "Spain", ship.Name, "warships will hunt you");
    var encouragement = allies.All(ally => career.State.Standing[ally] > 0) &&
        HasEntry(career, before, LogKind.Nation, "England", "France", "think better of you");
    Require(career.DecidePrize(PrizeFate.Keep));
    var flagship = career.State.Flagship;
    var afterCapture = career.Log.Count;
    career.Defeated(null, sunk: true);
    var command = career.State.Flagship == ship.Name &&
        HasEntry(career, afterCapture, LogKind.Battle, flagship, ship.Name, "largest prize");

    return new { Captured = captured, Offense = offense, Hunting = hunting, Encouragement = encouragement, Command = command };
}

static object OriginalMechanics(EncyclopediaBook book)
{
    bool HasWords(string id, params string[] words)
    {
        if (book.Find(id) is not { } article) return false;
        var text = string.Join(" ", article.Paragraphs.Prepend(article.Summary));
        return words.All(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));
    }

    return new
    {
        Hideout = HasWords("term:hideout", "600", "4,000", "16 tons", "1–3", "undivided crew chest"),
        ProtectedSavings = HasWords("term:protected-savings", "75%", "400-peso", "cannot pay", "Wealth fame"),
        Northers = HasWords("weather:northers", "December", "February", "45%"),
        Currents = HasWords("weather:currents", "Caribbean Current", "Yucatan Channel", "Florida Channel", "Panama"),
        LostCities = HasWords("term:lost-cities", "150 pesos", "four pieces"),
        PrisonMarooning = HasWords("term:prison-marooning", "ransom", "escape", "salvage"),
        HostageRescue = HasWords("term:hostage-rescue", "Colonel Mendoza", "La Venganza"),
        GlossaryDirect = new[] { "sea:anchor", "sea:fore", "sea:aft", "sea:abaft", "sea:bow", "sea:stern", "sea:port", "sea:starboard", "sea:windward", "sea:leeward" }
            .All(id => book.Find(id) is { Paragraphs.Length: > 0 }),
    };
}

static object SmugglingJournal(CareerRules rules)
{
    var career = NewAtSea(rules);
    var closed = career.ActivePorts.First(port => career.RulerOf(port) == Nation.Spain && career.Town(port).Purse >= 500);
    career.State.Standing[Nation.Spain] = rules.Data.Standing.Hostile - 10;
    career.Company.Cargo[Good.Sugar] = 8;
    career.Player.MoveTo(rules.Chart.Places[closed], 0, 0);
    var before = career.Log.Count;
    var lot = career.Boatload(Good.Sugar, 4);
    var reply = lot is not null ? career.Smuggle(Good.Sugar, 4) : Reply.No("No boatload.");
    var traced = reply.Done
        ? HasEntry(career, before, LogKind.Trade, "ran", career.PlaceName(closed), "pesos")
        : HasEntry(career, before, LogKind.Nation, "Customs seized", career.PlaceName(closed));
    var reopened = Career.Load(rules, career.Save(), "Smuggling probe");
    var hasAutonomousSmuggler = Enum.IsDefined(Consignment.Smuggler);
    return new
    {
        ClosedHarbourRecognized = career.ClosedHarbour == closed,
        BoatloadQuoted = lot is { Tons: > 0, Pesos: > 0 },
        TraceableInLog = traced,
        RoundTrip = career.Log.SequenceEqual(reopened.Log),
        AutonomousSmugglerDispatchSupported = hasAutonomousSmuggler,
    };
}

static Ship BringShipIntoView(Career career, Vessel vessel)
{
    var offset = new Vec2(65, 0);
    var position = career.Rules.Chart.Clear(vessel.Position - offset);
    career.Player.MoveTo(position, 90, 5);
    if (vessel.Ship >= 0)
        career.World.Find(vessel.Ship)!.MoveTo(position + offset, 90, 5);
    else
    {
        vessel.Lying = false;
        vessel.Position = position + offset;
        vessel.Way = career.Rules.Chart.RouteFrom(vessel.Position, vessel.To);
        vessel.Along = 0;
    }
    career.State.UntilLooked = 0;
    career.Step();
    return career.World.Find(vessel.Ship) ?? throw new InvalidDataException("The prize hull did not appear.");
}
