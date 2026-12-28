using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

/// <summary>The data files the game ships with.</summary>
internal static class GameData
{
    public static readonly Tuning Tuning = Load<Tuning>("tuning.json");
    public static readonly Dictionary<string, ShipClass> Ships = Load<Dictionary<string, ShipClass>>("ships.json");
    public static readonly Dictionary<string, SeaData> Seas = Load<Dictionary<string, SeaData>>("seas.json");
    public static readonly Dictionary<string, Temperament> Temperaments = Load<Dictionary<string, Temperament>>("temperaments.json");

    public static readonly BoardingData Boardings = Load<BoardingData>("boardings.json");

    /// <summary>Nothing but water.</summary>
    public static readonly SeaData EmptySea = new() { Radius = 20000, Islands = [] };

    public static T Load<T>(string name) => DataFile.Load<T>(PathTo(name));

    public static string PathTo(string name) => Path.Combine(AppContext.BaseDirectory, "data", name);
}
