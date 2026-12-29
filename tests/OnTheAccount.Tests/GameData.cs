using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

/// <summary>The data files the game ships with.</summary>
internal static class GameData
{
    /// <summary>Isolate a few ships in a fixture while preserving each captain's history in saves.</summary>
    public static void RemoveTraffic(Career career, Predicate<Vessel> remove)
    {
        foreach (var rival in career.State.Rivals)
            if (career.RivalShip(rival) is { } vessel && remove(vessel))
                career.EndRival(rival, RivalStatus.Retired);
        career.State.Vessels.RemoveAll(remove);
    }

    public static readonly Tuning Tuning = Load<Tuning>("tuning.json");
    public static readonly Dictionary<string, ShipClass> Ships = Load<Dictionary<string, ShipClass>>("ships.json");
    public static readonly Dictionary<string, SeaData> Seas = Load<Dictionary<string, SeaData>>("seas.json");
    public static readonly Dictionary<string, Temperament> Temperaments = Load<Dictionary<string, Temperament>>("temperaments.json");

    public static readonly WeatherTuning Weather = Load<WeatherTuning>("weather.json");

    /// <summary>The real map, worked out once for every test.</summary>
    public static readonly Chart Chart = new(Load<MapData>("map.json"));

    public static readonly BoardingData Boardings = Load<BoardingData>("boardings.json");

    public static readonly CareerRules Rules = new(Load<CareerData>("career.json"), Tuning, Weather, Ships, Temperaments, Boardings.Tuning, Chart);

    /// <summary>Nothing but water.</summary>
    public static readonly SeaData EmptySea = new() { Radius = 20000, Islands = [] };

    public static T Load<T>(string name) => DataFile.Load<T>(PathTo(name));

    public static string PathTo(string name) => Path.Combine(AppContext.BaseDirectory, "data", name);
}
