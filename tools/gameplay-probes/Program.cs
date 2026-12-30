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
