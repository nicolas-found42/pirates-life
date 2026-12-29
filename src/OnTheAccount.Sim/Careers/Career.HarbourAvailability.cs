namespace OnTheAccount.Sim;

public sealed partial class CareerState
{
    // Older careers retain their original markets, contacts and sailing orders.
    public bool HistoricalHarbours { get; init; }
}

public sealed partial class Career
{
    /// <summary>Historical opening roster. Coastal landmarks and saved market records remain addressable.</summary>
    public static bool HarbourOpenAtStart(string key, int year) => year switch
    {
        1600 => key is not ("antigua" or "barbados" or "curacao" or "guadeloupe" or "leogane" or "martinique" or
            "montserrat" or "nevis" or "nassau" or "petitGoave" or "portDePaix" or "portRoyal" or "catalina" or
            "eustatius" or "kitts" or "puertoEspana"),
        1620 => key is not ("antigua" or "guadeloupe" or "leogane" or "martinique" or "montserrat" or "nevis" or
            "nassau" or "portDePaix" or "portRoyal" or "catalina" or "eustatius" or "kitts"),
        1640 => key is not ("coro" or "leogane" or "nassau" or "portRoyal" or "catalina"),
        1660 => key != "coro",
        1680 => key is not ("coro" or "gibraltar"),
        _ => true,
    };

    public static DateOnly OpeningDate(int year) => new(year, 3, 1);

    public double InlandJourneyDays(string key)
    {
        var harbour = Rules.Chart.Map.Harbours[key];
        return harbour.Inland is { } market ? Math.Max(0.5, Math.Ceiling((market - harbour.Town()).Length / 125) / 2) : 0;
    }

    public string PortApproach(string key)
    {
        var berth = Rules.Chart.Map.Harbours[key];
        var clearance = Rules.Chart.FromShoal(berth.Anchorage());
        return $"{(clearance < 42 ? "close shoals" : "clear anchorage")} · exit {Math.Round(berth.Seaward):000}°";
    }

    public bool IsActivePort(string key) => Rules.Data.Towns.ContainsKey(key) &&
        (!State.HistoricalHarbours || HarbourOpenAtStart(key, StartYear));

    public IEnumerable<string> ActivePorts => Rules.Data.Towns.Keys.Where(IsActivePort);
}
