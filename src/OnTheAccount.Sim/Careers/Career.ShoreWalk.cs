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

public sealed record ShoreLandmarkSight(string Key, string Name, double Bearing, double Distance, bool Reached);

public sealed record ShoreTreasureLead(
    TreasureHunt Hunt, string MarkName, double PartyDistance, bool Reached,
    double ShipToAnchorageDistance, double ShipToAnchorageBearing, bool ShipInRange);

public sealed partial class Career
{
    private const double BoatRange = 220;
    public const double ShoreWalkRange = 450;
    public const double ShoreWalkStep = 32;
    public const int ShoreWalkMaxTrail = 97;
    public const int ShoreScouts = 6;

    public int MinimumShoreCrew => Flagship.MinCrew + ShoreScouts;
    public int SpareShoreHands => Math.Max(0, (int)Player.Crew - Flagship.MinCrew);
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
        if (Player.Crew < MinimumShoreCrew)
            return $"Need {ShoreScouts} spare scouts beyond the {Flagship.MinCrew}-hand sailing crew ({MinimumShoreCrew} total hands on this {Flagship.Called}; you have {(int)Player.Crew}).";
        return null;
    }

    public ShoreWalk? SendScouts(int offset) =>
        CannotSendScouts(offset) is null && ShoreBeach(offset) is { } beach ? new(Player.Position, beach) : null;

    private bool ShorePartyReady(ShoreWalk walk) => !walk.Returned && AtSea && CanSave &&
        (Player.Position - walk.Ship).Length < 2 && Player.Crew >= MinimumShoreCrew;

    public Vec2 ShoreStep(ShoreWalk walk, int heading) => walk.Party + Vec2.FromBearing(heading, ShoreWalkStep);

    public string? CannotWalkAshore(ShoreWalk walk, Vec2 at)
    {
        var chart = Rules.Chart;
        if (!ShorePartyReady(walk)) return "Return to the boat.";
        if (walk.Trail.Count >= ShoreWalkMaxTrail) return $"Trail limit ({ShoreWalkMaxTrail} points) reached. Follow your tracks back to the boat.";
        if (chart.Inside(at) != at || (at - walk.Beach).Length > ShoreWalkRange) return $"Beyond the {ShoreWalkRange:0} m excursion range or chart edge. Stay within reach of the boat.";
        var gap = at - walk.Party;
        if (gap.Length > ShoreWalkStep + 1) return "That is too far to walk in one step.";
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

    public IReadOnlyList<ShoreLandmarkSight> NearbyShoreMarks(ShoreWalk walk, int limit = 2) =>
        Rules.Chart.Marks
            .Where(pair => !pair.Value.Offshore())
            .Select(pair => (pair.Key, Mark: pair.Value, Offset: pair.Value.Spot() - walk.Party))
            .Where(item => item.Offset.Length <= ShoreWalkRange)
            .OrderBy(item => item.Offset.Length)
            .Take(limit)
            .Select(item => new ShoreLandmarkSight(item.Key, item.Mark.Name, item.Offset.Bearing, item.Offset.Length, item.Offset.Length < 24))
            .ToArray();

    public IReadOnlyList<ShoreTreasureLead> ShoreTreasureLeads(ShoreWalk walk) =>
        TreasureCourses
            .Where(hunt => !hunt.AtSea && Rules.Chart.Marks.TryGetValue(hunt.Mark, out _))
            .Select(hunt =>
            {
                var mark = Rules.Chart.Marks[hunt.Mark];
                var partyDist = (mark.Spot() - walk.Party).Length;
                var toAnchorage = Rules.Chart.Aim(hunt.Mark) - walk.Ship;
                return new ShoreTreasureLead(hunt, mark.Name, partyDist, partyDist < 40, toAnchorage.Length, toAnchorage.Bearing, AtTreasure(hunt));
            })
            .Where(lead => lead.PartyDistance <= ShoreWalkRange)
            .OrderBy(lead => lead.PartyDistance)
            .ToArray();

    public Reply ReturnScouts(ShoreWalk walk)
    {
        if (walk.Returned || !AtSea || (Player.Position - walk.Ship).Length >= 2) return Reply.No("The boat cannot return right now.");
        var reached = ShoreTreasureLeads(walk).Where(lead => lead.Reached).ToArray();
        walk.Returned = true;
        Pass(ReturnDays(walk));
        foreach (var lead in reached)
            Note(LogKind.Sea, lead.ShipInRange
                ? $"Scouts reached {lead.MarkName} ({lead.Hunt.Title}). Your ship is already within the 90 m search anchorage ({lead.ShipToAnchorageDistance:0} m) — put in to launch the treasure expedition."
                : $"Scouts reached {lead.MarkName} ({lead.Hunt.Title}). Steer {lead.ShipToAnchorageBearing:000}° for {lead.ShipToAnchorageDistance:0} m to bring your ship within 90 m of the shore approach to start the expedition.");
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
