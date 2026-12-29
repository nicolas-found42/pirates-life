using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class AtlasTests
{
    private static readonly Chart Chart = GameData.Chart;

    [Fact]
    public void All_survey_regions_and_all_44_historical_towns_are_accounted_for()
    {
        var map = Chart.Map;
        Assert.Equal(58, map.Regions.Count);
        Assert.Equal(490, map.Regions.Values.Sum());
        // These two cays near Abaco and Puerto Rico fit between the eight-metre soundings.
        Assert.True(Chart.FromShore(new Vec2(-709, -4019)) < 0);
        Assert.True(Chart.FromShore(new Vec2(4934, 516)) < 0);
        foreach (var i in Enumerable.Range(1, 10)) Assert.True(map.Regions[$"coastal{i}"] > 0);
        foreach (var i in Enumerable.Range(1, 11)) Assert.True(map.Regions[$"antilles{i}"] > 0);
        foreach (var i in Enumerable.Range(1, 3)) Assert.True(map.Regions[$"exuma_cays{i}"] > 0);
        Assert.Contains("bermuda", map.Regions.Keys);
        Assert.Equal(53, map.Harbours.Count);
        Assert.Equal(map.Harbours.Keys.Order(), GameData.Rules.Data.Towns.Keys.Order());

        string[] cities =
        [
            "Antigua", "Barbados", "Campeche", "Caracas", "Cartagena", "Coro", "Cumana", "Curacao",
            "Eleuthera", "Florida Keys", "Gibraltar", "Gran Granada", "Grand Bahama", "Guadeloupe",
            "Havana", "Leogane", "Maracaibo", "Margarita", "Martinique", "Montserrat", "Nevis", "Nassau",
            "Nombre de Dios", "Panama", "Petit-Goave", "Port-de-Paix", "Port Royale", "Puerto Bello",
            "Puerto Cabello", "Puerto Principe", "Rio de la Hacha", "San Juan", "Santa Catalina",
            "Santo Domingo", "Santiago", "Santa Marta", "St. Augustine", "St. Eustatius", "St. Kitts",
            "St. Martin", "Tortuga", "Trinidad", "Vera Cruz", "Villa Hermosa",
        ];
        Assert.Equal(cities.Order(), map.Harbours.Values.Select(h => h.ChartName).OfType<string>().Order());
        var inland = map.Harbours.Where(h => h.Value.Inland.HasValue).ToArray();
        Assert.Equal(["granada", "panama", "principe"], inland.Select(h => h.Key).Order());
        foreach (var (_, h) in inland)
        {
            Assert.True(Chart.FromShore(h.Inland!.Value) < 0);
            Assert.True(Chart.FromShoal(h.Anchorage()) > 10);
        }
    }

    [Fact]
    public void Every_charted_feature_has_a_safe_approach_from_the_open_sea()
    {
        Assert.Equal(200, Chart.Marks.Count);
        Assert.Equal(Chart.Map.Banks.Select(b => b.Name).Order(),
            Chart.Marks.Values.Where(m => m.Offshore()).Select(m => m.Name).Order());
        var settlements = Chart.Marks.Values.Where(m => !m.Offshore() && m.Kind != "Landmark").GroupBy(m => m.Kind).ToArray();
        Assert.Equal(7, settlements.Length);
        Assert.All(settlements, g => Assert.Equal(20, g.DistinctBy(m => m.Name).Count()));
        Assert.Equal(32, Chart.Marks.Values.Count(m => m.Kind == "Landmark"));
        foreach (var feature in new[] { "Shark Reef", "Boarded Shack", "Painted Rock", "Deserted Cabin" })
            Assert.Single(Chart.Marks.Values, m => m.Name == feature);
        Assert.Equal(["wreck_1", "wreck_2", "wreck_3"], Chart.Marks.Values.Where(m => m.Kind == "Shipwreck").Select(m => m.Model).Distinct().Order());
        foreach (var (key, mark) in Chart.Marks)
        {
            Assert.False(Chart.Outside(mark.Spot()));
            if (mark.Offshore()) Assert.True(Chart.FromShoal(mark.Spot()) < 0 && Chart.FromShore(mark.Spot()) > 20);
            else Assert.True(Chart.FromShore(mark.Spot()) < -25, mark.Name);
            var at = Chart.Aim(key);
            Assert.True(Chart.FromShoal(at) >= 48);
            Assert.True((at - mark.Spot()).Length < 340, mark.Name);
            var route = Chart.Route("tortuga", key);
            Assert.Equal(at, route[^1]);
            for (var i = 1; i < route.Count; i++)
            {
                var gap = route[i] - route[i - 1];
                for (var n = 0; n < gap.Length; n += 4)
                {
                    var point = route[i - 1] + gap * (n / gap.Length);
                    if (Chart.FromShoal(point) < 1) Assert.Fail($"{mark.Name} across shallows at {point}");
                }
            }
        }
    }

    [Fact]
    public void Open_sea_turns_do_not_create_extra_markets_or_run_through_reefs()
    {
        var career = new Career(GameData.Rules, 3);
        var found = false;
        foreach (var key in Chart.Map.Waypoints.Keys)
        {
            Assert.False(Chart.Places.ContainsKey(key));
            Assert.True(Chart.FromShoal(Chart.Aim(key)) > 80);
        }
        foreach (var from in new[] { "veracruz", "havana", "trujillo", "barbados" })
        {
            career.Stand(Chart.Places[from], 0);
            foreach (var to in Chart.Map.Harbours.Keys.Where(k => k != from))
            {
                var course = career.Plot(to);
                Assert.Equal(Chart.Places[to], course.Way[^1]);
                Assert.True(course.Days > 0 && double.IsFinite(course.Days));
                if (course.Via is not { } key) continue;
                Assert.Contains(Chart.Aim(key), course.Way);
                found = true;
            }
        }
        Assert.True(found, "No route took advantage of an offshore turn.");
    }
}
