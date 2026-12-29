namespace OnTheAccount.Sim;

/// <summary>The shore emplacement and the sector its seaward guns can cover.</summary>
public sealed record BatteryPlan(Vec2 Position, double Heading, double HalfArc, double Range)
{
    internal const double WallDepth = 36;

    public bool Covers(Vec2 point)
    {
        var reach = point - Position;
        return reach.Length <= Range && Angles.Between(reach.Bearing, Heading) <= HalfArc;
    }

    /// <summary>Check for land between the front wall of the battery and the ship.</summary>
    public bool HasLine(Chart? chart, Vec2 water)
    {
        if (chart is null) return true;
        if (chart.FromShore(water) < 0) return false;
        var gap = water - Position;
        var reach = gap.Length;
        // Guns stand in the seaward face of the works, ahead of the battery's centre.
        for (var distance = WallDepth; distance < reach; distance += Chart.Cell)
            if (chart.FromShore(Position + gap * (distance / reach)) < 0) return false;
        return true;
    }
}

public sealed partial class Career
{
    private const double BatteryArc = 55;
    private const double BatteryRange = 255;
    private readonly Dictionary<string, BatteryPlan> batteryPlans = [];
    private int originalFort;
    private int remainingWorks;

    /// <summary>Town whose battery is taking part in the current engagement.</summary>
    public string? Bombarding { get; private set; }
    public Ship? BatteryShip { get; private set; }

    public BatteryPlan BatteryAt(string port)
    {
        if (batteryPlans.TryGetValue(port, out var known)) return known;
        var harbour = Rules.Chart.Map.Harbours[port];
        var chart = Rules.Chart;
        var anchorage = harbour.Anchorage();
        var broadside = Rules.Tuning.Gunnery.Shots[Shot.Round].Range;
        List<(BatteryPlan Plan, double Score)> sites = [];

        for (var distance = 28; distance <= Math.Min(225, broadside - 8); distance += 6)
            for (var bearing = 0; bearing < 360; bearing += 10)
            {
                var shore = anchorage + Vec2.FromBearing(bearing, distance);
                var depth = -chart.FromShore(shore);
                if (depth is < 10 or > 34) continue;
                var plan = new BatteryPlan(shore, Angles.Wrap360(bearing + 180), BatteryArc, BatteryRange);
                if (!plan.HasLine(chart, anchorage)) continue;
                var score = (shore - harbour.Town()).Length + distance * 0.35 + Math.Abs(depth - 17) * 2;
                sites.Add((plan, score));
            }

        // Prefer a site with a navigable flank inside ship gun range as well as a defended approach.
        var sorted = sites.OrderBy(s => s.Score).Select(s => s.Plan).ToArray();
        var chosen = sorted.FirstOrDefault(plan => HasFlank(plan, broadside));
        if (chosen is null && sorted.Length > 0) chosen = sorted[0];
        if (chosen is null) throw new InvalidDataException($"No battery site at {harbour.Name}.");
        batteryPlans.Add(port, chosen);
        return chosen;
    }

    private bool HasFlank(BatteryPlan plan, double reach)
    {
        for (var distance = 70; distance <= reach - 20; distance += 20)
            foreach (var angle in new[] { -110, -90, -70, 70, 90, 110 })
            {
                var water = plan.Position + Vec2.FromBearing(plan.Heading + angle, distance);
                if (Rules.Chart.FromShore(water) >= 25 && Rules.Chart.FromShoal(water) >= 10 && plan.HasLine(Rules.Chart, water))
                    return true;
            }
        return false;
    }

    public string? CannotBombard(string port)
    {
        if (AssaultRestricted(port) is { } why) return why;
        if (State.Ports[port].Fort <= 0) return "The battery is silent. Sail to the anchorage to land.";
        if (!World.CanStartBatteryEngagement) return "Put some distance between you and the last fight first.";
        if (Player.Guns < 1 && !State.Prizes.Any(p => Skipper(p) is not null && (World.Find(p.Ship)?.Guns ?? p.Guns) > 0 && PrizeCrew(p) >= 1))
            return "There are no working guns in your fleet.";
        var battery = BatteryAt(port);
        var approach = Math.Max(battery.Range, Rules.Tuning.Gunnery.Shots[Shot.Round].Range) + 30;
        return (battery.Position - Player.Position).Length > approach ? "Bring the fleet within range of the battery." : null;
    }

    public Reply Bombard(string port)
    {
        if (CannotBombard(port) is { } why) return Reply.No(why);
        var site = BatteryAt(port);
        originalFort = remainingWorks = State.Ports[port].Fort;
        var guns = GunsAt(originalFort);
        var batteryClass = Flagship with
        {
            Name = $"{PlaceName(port)} battery", Length = 52, Hull = 6 + 0.16 * originalFort, Guns = guns, Crew = guns * 3, MinCrew = 1,
        };
        var emplacement = World.AddShip(batteryClass, site.Position, site.Heading + 90, battery: site);
        emplacement.Fit(sails: 0);
        Bombarding = port;
        BatteryShip = emplacement;
        var fight = World.StartBatteryEngagement(emplacement);
        if (ConsortShip?.Nation == RulerOf(port)) Dismiss();
        Begun(fight);
        AttackTown(port);
        var message = $"You open the attack on {PlaceName(port)}. Use round shot against the works.";
        Note(LogKind.Battle, message);
        return Reply.Yes(message);
    }

    // The guns on the wall all face seaward. The combat model divides the stored gun count between two sides.
    private static int GunsAt(int fort) => fort <= 0 ? 0 : 2 * (int)Math.Round(1 + fort * 0.11);

    /// <summary>Commit damage to the town as it happens so withdrawing cannot restore the guns.</summary>
    private void TendBattery()
    {
        if (Bombarding is not { } key || BatteryShip is not { } emplacement) return;
        var left = (int)Math.Ceiling(emplacement.Hull * originalFort);
        var port = State.Ports[key];
        if (left < remainingWorks)
        {
            port.Fort = left == 0 ? 0 : Math.Max(1, port.Fort - (remainingWorks - left));
            remainingWorks = left;
        }
        // New soldiers can bring more guns while the fight is still on.
        var guns = GunsAt(port.Fort);
        if (emplacement.Guns != guns) emplacement.Fit(guns: guns, crew: Math.Max(1, guns * 3));
    }

    private void EndBombardment(Engagement fight)
    {
        if (Bombarding is not { } key || BatteryShip is not { } emplacement || !fight.Opponents.Contains(emplacement)) return;
        TendBattery();
        var works = State.Ports[key].Fort;
        var where = PlaceName(key);
        if (works == 0)
            Note(LogKind.Battle, $"The guns at {where} have fallen silent. Bring your ship into the anchorage to land.");
        else if (Player.Fate == Fate.Afloat)
            Note(LogKind.Battle, $"You break off the attack on {where}. The battery is still in action at {works}/100 strength.");
        ClearBattery();
    }

    private void ClearBattery()
    {
        if (BatteryShip is not { } emplacement) return;
        World.Remove(emplacement);
        (BatteryShip, Bombarding) = (null, null);
    }
}
