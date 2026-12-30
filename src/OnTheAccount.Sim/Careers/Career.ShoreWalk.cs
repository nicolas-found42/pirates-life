namespace OnTheAccount.Sim;

public sealed class ShoreWalk
{
    public Vec2 Ship { get; }
    public Vec2 Beach { get; }
    public Vec2 Party => trail[^1];
    public IReadOnlyList<Vec2> Trail => trail;
    private readonly List<Vec2> trail;
    internal bool Returned { get; set; }

    internal ShoreWalk(Vec2 ship, Vec2 beach)
    {
        Ship = ship;
        Beach = beach;
        trail = [beach];
    }

    internal void Walk(Vec2 at) => trail.Add(at);

    public double TimeAshore => .125 + (trail.Count - 1) / 96.0;
    public bool AtBeach => (Party - Beach).Length <= 10;
}

public sealed partial class Career
{
    private const double BoatRange = 220;
    private const double WalkRange = 450;
    private const double WalkStep = 32;
    private const int ShoreScouts = 6;

    public bool ShoreNearby => Rules.Chart.FromShore(Player.Position) <= BoatRange - 8;

    public Vec2? ShoreBeach(int offset = 0)
    {
        var chart = Rules.Chart;
        if (!ShoreNearby || !AtSea || Player.Fate != Fate.Afloat || !CanSave) return null;
        var inward = chart.Seaward(Player.Position) * -1;
        for (var distance = 12; distance <= BoatRange; distance += 4)
        {
            var at = Player.Position + Vec2.FromBearing(inward.Bearing + offset, distance);
            if (chart.Inside(at) != at) break;
            if (chart.FromShore(at) <= -6) return at;
        }
        return null;
    }

    public string? CannotSendScouts(int offset)
    {
        if (ShoreBeach(offset) is null) return "Your boat cannot reach firm shore in that direction.";
        if (Player.Crew < Flagship.MinCrew + ShoreScouts) return $"Keep a sailing crew aboard and spare {ShoreScouts} scouts.";
        return null;
    }

    public ShoreWalk? SendScouts(int offset) =>
        CannotSendScouts(offset) is null && ShoreBeach(offset) is { } beach ? new(Player.Position, beach) : null;

    private bool ShorePartyReady(ShoreWalk walk) => !walk.Returned && AtSea && CanSave &&
        (Player.Position - walk.Ship).Length < 2 && Player.Crew >= Flagship.MinCrew + ShoreScouts;

    public Vec2 ShoreStep(ShoreWalk walk, int heading) => walk.Party + Vec2.FromBearing(heading, WalkStep);

    public string? CannotWalkAshore(ShoreWalk walk, Vec2 at)
    {
        var chart = Rules.Chart;
        if (!ShorePartyReady(walk)) return "Return to the boat.";
        if (walk.Trail.Count > 96) return "It is too late to go farther. Follow your tracks back.";
        if (chart.Inside(at) != at || (at - walk.Beach).Length > WalkRange) return "Stay within reach of the boat.";
        var gap = at - walk.Party;
        if (gap.Length > WalkStep + 1) return "That is too far to walk in one step.";
        for (var point = 1; point <= 6; point++)
            if (chart.FromShore(walk.Party + gap * (point / 6.0)) >= -3)
                return "Water or broken shore closes that way.";
        return null;
    }

    public Reply WalkAshore(ShoreWalk walk, Vec2 at)
    {
        if (CannotWalkAshore(walk, at) is { } why) return Reply.No(why);
        walk.Walk(at);
        return Reply.Yes("");
    }

    public double ReturnDays(ShoreWalk walk) => walk.TimeAshore + (walk.AtBeach ? 0 : (walk.Trail.Count - 1) / 96.0);

    public Reply ReturnScouts(ShoreWalk walk)
    {
        if (walk.Returned || !AtSea || (Player.Position - walk.Ship).Length >= 2) return Reply.No("The boat cannot return right now.");
        walk.Returned = true;
        Pass(ReturnDays(walk));
        return Reply.Yes("Your party follows its tracks to the boat. The ship has not moved.");
    }

    private Vec2 LandwardGate(string port) => Rules.Chart.Map.Harbours[port].Town()
        - Vec2.FromBearing(Rules.Chart.Map.Harbours[port].Seaward, 54);

    public string? ShoreTownTarget(ShoreWalk walk) => Rules.Chart.Map.Harbours.Keys
        .Where(AssaultTarget).Where(port => (LandwardGate(port) - walk.Party).Length <= 120)
        .MinBy(port => (LandwardGate(port) - walk.Party).Length);

    public string? CannotMarchOnTown(ShoreWalk walk, string port)
    {
        if (!ShorePartyReady(walk) || ShoreTownTarget(walk) != port) return "Your scouts have not reached the landward gate.";
        if (AssaultRestricted(port) is { } why) return why;
        var hands = LandingCrews().Sum(c => c.Hands);
        return hands < MinimumLandingHands ? $"Spare {MinimumLandingHands} hands for the march without leaving your ships short of crew." : null;
    }

    public Reply MarchOnTown(ShoreWalk walk, string port)
    {
        if (CannotMarchOnTown(walk, port) is { } why) return Reply.No(why);
        walk.Returned = true;
        Pass(walk.TimeAshore + .25);
        if (AssaultRestricted(port) is { } blocked) return Reply.No(blocked);
        var crews = LandingCrews();
        if (crews.Sum(c => c.Hands) < MinimumLandingHands) return Reply.No("The march is called off. There are too few hands to spare.");
        return OpenLanding(port, crews, byLand: true);
    }
}
