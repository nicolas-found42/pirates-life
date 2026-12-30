namespace OnTheAccount.Sim;

/// <summary>An estimate in game days, with an optional intermediate point in open water.</summary>
public sealed record PassagePlan(IReadOnlyList<Vec2> Way, double Days, string? Via);

/// <summary>A recommended open-water return course toward an active harbour (WLD-082).</summary>
public sealed record OffshoreGuide(string Harbour, Nation Ruler, double DistanceMetres, double PassageDays, bool Open);

public sealed partial class Career
{
    public const double OpenWaterDistance = 900;

    // The dial asks every frame. Reuse the survey until the ship has moved or conditions change.
    private readonly Dictionary<string, PassagePlan> plans = [];
    private (int X, int Z, int Day, string Kind, int Sails, bool Held, int Wind, int Strength, double Factor, bool Navigator) survey;

    public bool IsFarAtSea
    {
        get
        {
            if (!AtSea || World.Engagement is not null) return false;
            var chart = Rules.Chart;
            if (chart.FromShore(Player.Position) < 200) return false;
            var nearest = ActivePorts.Select(k => (chart.Aim(k) - Player.Position).Length).DefaultIfEmpty(0).Min();
            return nearest >= OpenWaterDistance;
        }
    }

    /// <summary>Up to five nearest active harbours from open water, favouring open anchorages first (WLD-082).</summary>
    public IReadOnlyList<OffshoreGuide> OpenWaterReturnCourses(int max = 5)
    {
        if (max <= 0) return [];
        var chart = Rules.Chart;
        var ranked = ActivePorts
            .Select(key => (Key: key, Open: Refusal(key) is null, Distance: chart.StillToSail(key, Player.Position)))
            .OrderByDescending(item => item.Open)
            .ThenBy(item => item.Distance)
            .ThenBy(item => item.Key, StringComparer.Ordinal)
            .Take(max)
            .Select(item => new OffshoreGuide(item.Key, RulerOf(item.Key), item.Distance, PassageDays(item.Key), item.Open))
            .ToArray();
        return ranked;
    }

    /// <summary>Proactive open-water return hint on Landsman when sailing far offshore without a plotted course.</summary>
    public OffshoreGuide? LandsmanOpenWaterPrompt(string? currentCourse) =>
        State.Difficulty == Difficulty.Landsman && currentCourse is null && IsFarAtSea
            ? OpenWaterReturnCourses(1).FirstOrDefault()
            : null;

    /// <summary>Navigable inward compass bearing away from the chart edge.</summary>
    public double InwardBearingFromEdge(Vec2 at)
    {
        var map = Rules.Chart.Map;
        var (dx, dz) = (0.0, 0.0);
        if (at.X <= map.West + 120) dx += 1;
        else if (at.X >= map.East - 120) dx -= 1;
        if (at.Z <= map.North + 120) dz += 1;
        else if (at.Z >= map.South - 120) dz -= 1;
        if (dx == 0 && dz == 0)
        {
            var centre = new Vec2((map.West + map.East) * 0.5, (map.North + map.South) * 0.5);
            return (centre - at).Bearing;
        }
        return new Vec2(dx, dz).Bearing;
    }

    /// <summary>Explains why movement stopped at or nears the edge of the chart and gives a navigable inward bearing (WLD-081).</summary>
    public string? ChartEdgeWarning()
    {
        if (!AtSea || Player.Fate != Fate.Afloat) return null;
        var chart = Rules.Chart;
        var ahead = Player.Position + Vec2.FromBearing(Player.Heading, 120);
        if (!Player.AtChartEdge && !chart.Outside(ahead)) return null;
        var bearing = Angles.Wrap360(InwardBearingFromEdge(Player.Position));
        var dir = TavernCompass[(int)Math.Round(bearing / 45) % TavernCompass.Length];
        return Player.AtChartEdge
            ? $"Edge of the Caribbean chart reached — open ocean lies beyond. Come about {dir} ({bearing:000}°) onto charted water."
            : $"Chart boundary ahead — bear {dir} ({bearing:000}°) to stay within charted waters.";
    }

    public PassagePlan Plot(string destination)
    {
        var at = Player.Position;
        var weather = World.Wind;
        var now = ((int)(at.X / 32), (int)(at.Z / 32), (int)Day, Player.Kind, (int)(Player.Sails * 20),
            weather.Held, (int)(weather.From / 5), (int)(weather.Strength * 10), SailingFactor, CanSurveyFine);
        if (survey != now)
        {
            plans.Clear();
            survey = now;
        }
        if (State.InPort == destination) return new PassagePlan([at], 0, null);
        if (!plans.TryGetValue(destination, out var plan))
            plans[destination] = plan = Plot(State.InPort, at, destination, Flagship, Player.Sails, local: true);
        return plan;
    }

    public double PassageDays(string destination) => Plot(destination).Days;

    public bool HasFineRouteSurvey => CanSurveyFine;
    private bool CanSurveyFine => Has(Job.Navigator) || HasSpecialty(Specialty.Navigation);

    // Compare the direct channel with a few alternatives around the islands. Waypoints
    // are not ports. A ship passing one neither delivers letters nor trades there.
    private PassagePlan Plot(string? origin, Vec2 start, string destination, ShipClass kind, double sails, bool local)
    {
        var chart = Rules.Chart;
        var wind = World.Wind;
        var today = Date;
        IReadOnlyList<Vec2> To(string target) => origin is null ? chart.RouteFrom(start, target) : chart.Route(origin, target);

        // A Navigator takes finer soundings and can plot closer to the wind.
        var navigator = local && CanSurveyFine;
        var speed = local ? SailingFactor : 1;
        double Days(IReadOnlyList<Vec2> way, double elapsed = 0)
        {
            var from = elapsed == 0 ? start : way[0];
            for (var n = 0; n < way.Count; n++)
            {
                var leg = way[n] - from;
                from = way[n];
                if (leg.Length < .01) continue;
                var steps = (int)Math.Ceiling(leg.Length / (navigator ? 160 : 600));
                for (var i = 0; i < steps; i++)
                {
                    var at = from - leg * ((steps - i - .5) / steps);
                    var date = today.AddDays(Math.Min(DateOnly.MaxValue.DayNumber - today.DayNumber, (int)elapsed));
                    var observed = local && elapsed < 5 || wind.Held;
                    var bearing = observed ? wind.From : Rules.Tuning.Wind.UsualFrom + Passage.TradeShift(date);
                    elapsed += leg.Length / steps / speed / Passage.MetresPerDay(chart, Rules.Tuning, kind, at,
                        leg.Bearing, sails, date, bearing, observed ? wind.Strength : 1, observed);
                }
            }
            return elapsed;
        }

        var end = chart.Aim(destination);
        var direct = To(destination);
        var distance = (end - start).Length;
        var best = new PassagePlan(direct, Days(direct), null);
        if (distance < 3000) return best;
        foreach (var (name, via) in chart.Map.Waypoints)
        {
            var approach = (via - start).Length;
            var finish = (end - via).Length;
            if (Math.Min(approach, finish) < 500 || approach + finish > distance * 1.32) continue;
            var outward = To(name);
            var onward = chart.Route(name, destination);
            var time = Days(onward, Days(outward));
            if (time < best.Days * (navigator ? 1 : .97))
                best = new PassagePlan([.. outward, .. onward.Skip(1)], time, name);
        }
        return best;
    }
}
