using OnTheAccount.Sim;

if (args.Length != 2)
    throw new ArgumentException("Usage: Fixtures <game-data-dir> <disposable-saves-dir>");

var data = args[0];
T Read<T>(string name) => DataFile.Load<T>(Path.Combine(data, name));
var rules = new CareerRules(
    Read<CareerData>("career.json"), Read<Tuning>("tuning.json"), Read<WeatherTuning>("weather.json"),
    Read<Dictionary<string, ShipClass>>("ships.json"), Read<Dictionary<string, Temperament>>("temperaments.json"),
    Read<BoardingData>("boardings.json").Tuning, new Chart(Read<MapData>("map.json")));
var saves = new SaveFolder(args[1]);

Career NewVoyage()
{
    var career = new Career(rules, 7);
    career.State.Peace = double.MaxValue;
    if (!career.LeavePort().Done)
        throw new InvalidOperationException("The fixture could not leave its starting port.");
    career.Company.Chest = 1000;
    career.Company.Fortune = 0;
    career.AssignCareerRecord();
    return career;
}

foreach (var (name, standing, hotPort) in new (string, double, string?)[]
{
    ("nearest", 0, "veracruz"),
    ("farther", 0, "santiago"),
    ("clear", 0, null),
    ("negative", -1, null),
})
{
    var career = NewVoyage();
    var mission = career.Settlements.First(place => place.Kind == SettlementKind.Mission);
    if (mission.Mark != "mark169" || career.NearestCrownHarbourTo(mission.Mark, Nation.Spain) != "veracruz")
        throw new InvalidOperationException("San Timon or its nearest Spanish harbour changed.");
    career.Player.MoveTo(rules.Chart.Aim(mission.Mark), 0, 0);
    career.State.Standing[Nation.Spain] = standing;
    foreach (var port in career.ActivePorts.Where(port => career.RulerOf(port) == Nation.Spain))
        career.State.Ports[port].Heat = port == hotPort ? 25 : 0;
    saves.Write(name, career.Save());
}

var journal = NewVoyage();
journal.State.Log.Clear();
for (var number = 1; number <= 100; number++)
    journal.State.Log.Add(new LogLine(journal.Day, LogKind.Sea, $"Audit voyage entry {number:000}"));
saves.Write("journal", journal.Save());

// Put a known convoy on its first coastal leg through the calendar, then dock where the news is available.
var convoy = new Career(rules, 7);
convoy.State.Peace = double.MaxValue;
const string harbor = "santiago";
var spanish = convoy.State.Vessels.Where(ship => ship.Nation == Nation.Spain).ToArray();
var reserved = spanish.Where(ship => ship.Trade == Trade.Merchant).Take(2)
    .Append(spanish.First(ship => ship.Trade == Trade.Warship)).ToArray();
foreach (var ship in spanish) ship.SailsOn = double.MaxValue;
foreach (var ship in reserved)
{
    ship.Lying = true;
    ship.From = harbor;
    ship.To = harbor;
    ship.SailsOn = 0;
    ship.Position = rules.Chart.Places[harbor];
    ship.Way = [];
    convoy.State.Missions.RemoveAll(mission => mission.Vessel == ship.Id);
}

var marchEnd = new DateOnly(1691, 3, 31).DayNumber - Career.OpeningDate(convoy.StartYear).DayNumber;
convoy.World.Skip(marchEnd - convoy.Day);
convoy.State.Calendar = marchEnd;
convoy.State.Moved = marchEnd;
convoy.Pass(1);
if (!convoy.LeavePort().Done)
    throw new InvalidOperationException("The convoy fixture could not leave its starting port.");
convoy.Player.MoveTo(rules.Chart.Places[harbor], 0, 0);
if (!convoy.EnterPort().Done || convoy.SilverConvoyLead is not null)
    throw new InvalidOperationException("The convoy fixture must begin in Santiago before hearing the report.");
convoy.AssignCareerRecord();
saves.Write("convoy", convoy.Save());

if (!convoy.AskAboutSilverConvoy().Done)
    throw new InvalidOperationException("The stale-report fixture has no shipping news to age.");
convoy.Pass(8);
saves.Write("convoy-stale", convoy.Save());
