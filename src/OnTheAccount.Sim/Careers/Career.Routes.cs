namespace OnTheAccount.Sim;

/// <summary>An estimate in game days, with an optional intermediate point in open water.</summary>
public sealed record PassagePlan(IReadOnlyList<Vec2> Way, double Days, string? Via);

public sealed partial class Career
{
    // The dial asks every frame. Reuse the survey until the ship has moved or conditions change.
    private readonly Dictionary<string, PassagePlan> plans = [];
    private (int X, int Z, int Day, string Kind, int Sails, bool Held, int Wind, int Strength, double Factor, bool Navigator) survey;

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
