namespace OnTheAccount.Sim;

public sealed partial class Career
{
    public IEnumerable<string> CitySearchSites(LostCity city)
    {
        if (!State.LostCities.Contains(city) || city.Pieces.Count < 2 || city.Discovered) return [];
        if (city.Complete) return [city.Mark];
        var marks = Rules.Chart.Marks;
        var reference = marks[city.Reference].Spot();
        var target = marks[city.Mark].Spot() - reference;
        return marks.Where(item => !item.Value.Offshore() && item.Key != city.Reference)
            .OrderBy(item =>
            {
                var option = item.Value.Spot() - reference;
                var bearing = Math.Abs((option.Bearing - target.Bearing + 540) % 360 - 180);
                return Math.Abs(option.Length - target.Length) + (city.Pieces.Contains(2) ? bearing * 3 : 0);
            }).Take(7).Select(x => x.Key).OrderBy(PlaceName);
    }

    public string CitySiteReading(LostCity city, string key)
    {
        var from = Rules.Chart.Marks[city.Reference].Spot();
        var to = Rules.Chart.Marks[key].Spot();
        return $"{(to - from).Length:N0} m on bearing {Angles.Wrap360((to - from).Bearing):000}° from {PlaceName(city.Reference)}";
    }

    public bool AtCitySearchSite(string key) => AtSea && CanSave && !Retired && Player.Fate == Fate.Afloat &&
        Rules.Chart.Marks.TryGetValue(key, out var mark) && !mark.Offshore() &&
        ((Rules.Chart.Aim(key) - Player.Position).Length <= SettlementRange || (mark.Spot() - Player.Position).Length <= SettlementRange);

    public Reply SearchCityApproach(LostCity city, string key, bool followRidge)
    {
        if (!CitySearchSites(city).Contains(key) || !AtCitySearchSite(key))
            return Reply.No("Anchor at a plausible charted approach before sending a party.");
        if (city.SearchedApproaches.Contains(key)) return Reply.No("Your journal already rules out this landing.");
        if (Player.Crew < Flagship.MinCrew) return Reply.No("You need a full sailing watch.");
        if (!followRidge && Company.Cargo[Good.Provisions] < 1)
            return Reply.No("The river approach needs a ton of provisions. Use the ridge if stores are short.");
        if (!followRidge)
        {
            Company.Cargo[Good.Provisions] -= 1;
            Gone(Good.Provisions, 1);
        }
        if (key == city.Mark)
            return DiscoverLostCity(city, followRidge ? "followed the ridge" : "followed the river");

        city.SearchedApproaches.Add(key);
        Pass(followRidge ? 1.5 : 1);
        var description = $"The party returned from {PlaceName(key)} without finding {city.Name}. The journal rules out that approach.";
        Note(LogKind.Name, description);
        return Reply.Yes(description);
    }
}
