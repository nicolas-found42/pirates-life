using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

/// <summary>The data files the game ships with.</summary>
internal static class GameData
{
    public static readonly Tuning Tuning = Load<Tuning>("tuning.json");

    public static T Load<T>(string name) => DataFile.Load<T>(PathTo(name));

    public static string PathTo(string name) => Path.Combine(AppContext.BaseDirectory, "data", name);
}
