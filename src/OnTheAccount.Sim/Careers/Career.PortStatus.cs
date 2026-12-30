namespace OnTheAccount.Sim;

/// <summary>Dynamic port prosperity, settlement class and active drivers for port arrival, audience and chart views (WLD-045, WLD-046).</summary>
public sealed record PortAssessment(
    int WealthBand,
    string WealthLabel,
    string ArrivalNote,
    string SettlementClass,
    string Inhabitants,
    string Drivers);

/// <summary>Structured chart harbour detail separating static charted facts from report-gated strength and prices (WLD-077).</summary>
public sealed record ChartPortInfo(
    string Key,
    string Name,
    Nation Nation,
    string Access,
    string Approach,
    double InlandDays,
    double PassageDays,
    Good PrimaryExport,
    bool HasYard,
    string YardSummary,
    Report? Report,
    bool Stale,
    PortAssessment? Assessment);

/// <summary>Three-state chart representation for a known rival captain (WLD-078).</summary>
public enum RivalChartState { Travelling, LastSeen, HomeOnly }

/// <summary>A rival's chart pin with live travel destination, last sighting, or home-only fallback when unconfirmed/expired (WLD-078).</summary>
public sealed record RivalChartPin(
    Rival Captain,
    string Name,
    RivalChartState State,
    string Harbour,
    Vec2 Position,
    string Line,
    string? Destination,
    int? EstimatedGold,
    bool SightingExpired);

/// <summary>A trackable active pursuit route on the chart (kidnapping, paymaster, fugitive or current barmaid sighting).</summary>
public sealed record PursuitTrack(
    Vessel Vessel,
    string From,
    string To,
    string Harbour,
    string Title,
    BarmaidLead? Sighting = null);

/// <summary>Shared chart symbol grading used by both ChartSheet and deterministic simulation probes (WLD-072, WLD-073, WLD-074, WLD-076).</summary>
public static class ChartSymbols
{
    /// <summary>Four graded wealth tiers (0..3): distinguishes 4,999 vs 5,000 and illuminates rich 1600/1620 openings.</summary>
    public static int WealthTier(double wealth) => wealth switch
    {
        >= 5000 => 3,
        >= 3000 => 2,
        >= 1500 => 1,
        _ => 0,
    };

    /// <summary>Four graded garrison tiers (0..3): distinguishes 120 vs 150 and highlights major citadels.</summary>
    public static int GarrisonTier(int garrison) => garrison switch
    {
        >= 250 => 3,
        >= 150 => 2,
        >= 100 => 1,
        _ => 0,
    };

    /// <summary>Four population dot tiers (1..4) scaled against the active Caribbean mean population.</summary>
    public static int PopulationTier(int population, double activeMeanPopulation) =>
        Math.Clamp(1 + (int)Math.Floor(2.0 * population / Math.Max(1.0, activeMeanPopulation)), 1, 4);

    /// <summary>Four visual courtship stages (1..4) for active partner pins; 0 when unknown or estranged.</summary>
    public static int PartnerStage(Relationship? status) => status switch
    {
        Relationship.Acquaintance => 1,
        Relationship.Confidant or Relationship.Friends => 2,
        Relationship.Courtship or Relationship.Crisis => 3,
        Relationship.Partners or Relationship.Married => 4,
        _ => 0,
    };
}

public sealed partial class Career
{
    public const double RivalChartSightingDays = 90;

    public double ActiveMeanPopulation => ActivePorts.Select(k => (double)State.Ports[k].Population).DefaultIfEmpty(3000).Average();
    public double ActiveMeanWealth => ActivePorts.Select(k => State.Ports[k].Wealth).DefaultIfEmpty(3000).Average();
    public double ActiveMeanGarrison => ActivePorts.Select(k => (double)State.Ports[k].Garrison).DefaultIfEmpty(100).Average();

    /// <summary>
    /// Evaluates a port's dynamic wealth band, settlement class, inhabitants and active economic/military drivers.
    /// When <paramref name="known"/> is supplied, uses only that dated report's figures (no fog-of-war leak).
    /// </summary>
    public PortAssessment AssessPort(string key, Report? known = null)
    {
        var town = Town(key);
        var live = State.Ports[key];
        var pop = known?.Population ?? live.Population;
        var wealth = (double)(known?.Wealth ?? (int)Math.Round(live.Wealth));
        var garrison = known?.Garrison ?? live.Garrison;

        var band = wealth switch
        {
            < 1500 => 0,
            < 3000 => 1,
            < 4500 => 2,
            < 6000 => 3,
            _ => 4,
        };
        var (wealthLabel, arrivalNote) = band switch
        {
            0 => ("Impoverished", "Lean times on the quays — warehouses stand half-empty and coin is scarce."),
            1 => ("Modest", "Modest coastal trade keeps the wharf turning, though merchants count every peso."),
            2 => ("Prosperous", "Steady shipping fills the stalls and keeps goods moving along the waterfront."),
            3 => ("Wealthy", "Rich counting-houses and busy quays mark a well-funded colonial market."),
            _ => ("Flourishing", "Laden ships and overflowing strongboxes make this one of the richest harbours in the Indies."),
        };

        var meanPop = ActiveMeanPopulation;
        var meanWealth = ActiveMeanWealth;
        var meanGarrison = ActiveMeanGarrison;
        var largePop = pop >= meanPop;
        var highWealth = wealth >= meanWealth;
        var strongGarrison = garrison >= Math.Max(120.0, meanGarrison);

        var settlementClass = town.Independent ? "Independent council"
            : town.Haven ? (highWealth ? "Thriving pirate haven" : "Pirate haven")
            : (largePop, highWealth, strongGarrison) switch
            {
                (true, true, true) => "Grand citadel",
                (true, true, false) => "Prosperous port",
                (true, false, true) => "Muster town",
                (true, false, false) => "Crowded town",
                (false, true, true) => "Fortified depot",
                (false, true, false) => "Trading post",
                (false, false, true) => "Frontier garrison",
                _ => "Small settlement",
            };

        var hungry = known is null && live.Stores[Good.Provisions] < Rules.Data.Towns[key].Stores[Good.Provisions].Usual * 0.25;
        var sick = known is null && live.MalariaUntil > Day;
        var inhabitants = (hungry || sick) ? "Hard-pressed" : band switch
        {
            0 => "Struggling",
            1 => "Working",
            2 => "Comfortable",
            3 => "Well-to-do",
            _ => "Affluent",
        };

        List<string> drivers = [];
        if (known is null)
        {
            if (live.Leaning == Leaning.Trader) drivers.Add("Trader policy lifts local wealth (+30% target)");
            else if (live.Leaning == Leaning.Soldier) drivers.Add("Soldier policy reinforces garrison (+8/mo) and fort (+1/mo)");
            if (hungry) drivers.Add("Food shortage depresses local wealth and drains garrison");
            if (sick) drivers.Add("Malaria outbreak reduces local wealth, population and garrison");
            if (live.TreatyUntil > Day) drivers.Add("Trade treaty lowers duties");
            if (drivers.Count == 0) drivers.Add("Local economy converges on its own baseline without regional balancing");
        }
        else if (!string.IsNullOrWhiteSpace(known.Event))
        {
            drivers.Add(known.Event);
        }

        return new PortAssessment(band, wealthLabel, arrivalNote, settlementClass, inhabitants, string.Join(" · ", drivers));
    }

    /// <summary>Chart-level harbour summary respecting knowledge state (WLD-077).</summary>
    public ChartPortInfo ChartPortDetail(string key)
    {
        var town = Town(key);
        var report = Knows(key);
        var access = Refusal(key) is not null ? "shut to you" : town.Haven ? "takes anyone" : "open to you";
        var primaryExport = town.Stores.MaxBy(pair => pair.Value.Makes - pair.Value.Uses).Key;
        var hasYard = town.Yard > 0;
        string yardSummary;
        if (!hasYard)
            yardSummary = "No shipyard";
        else if (report is null)
            yardSummary = "Shipyard available";
        else
        {
            var fittings = Enum.GetValues<Fitting>().Count(f => WhereFitted(f).Contains(key));
            yardSummary = fittings > 0 ? $"Shipyard (rating {town.Yard} · {fittings} fittings)" : $"Shipyard (rating {town.Yard})";
        }

        return new ChartPortInfo(
            key,
            PlaceName(key),
            town.Nation,
            access,
            PortApproach(key),
            InlandJourneyDays(key),
            PassageDays(key),
            primaryExport,
            hasYard,
            yardSummary,
            report,
            report is not null && Stale(report),
            report is not null ? AssessPort(key, report) : null);
    }

    /// <summary>Known active rivals with Travelling, LastSeen and HomeOnly chart states (WLD-078).</summary>
    public IReadOnlyList<RivalChartPin> RivalChartPins(Rival? requested = null)
    {
        var chart = Rules.Chart;
        List<RivalChartPin> pins = [];
        foreach (var rival in State.Rivals.Where(r => RivalIntel(r) is not null)
                     .OrderByDescending(r => RivalIntel(r)!.Day)
                     .ThenBy(r => Profile(r).Name, StringComparer.CurrentCulture))
        {
            var intel = RivalIntel(rival)!;
            if (intel.ReportedStatus != RivalStatus.Active) continue;
            var name = Profile(rival).Name;
            var expired = intel.HasSighting && Day - intel.Day > RivalChartSightingDays;
            if (intel.HasSighting && (!expired || rival == requested))
            {
                var harbour = chart.Map.Harbours.MinBy(h => (h.Value.Anchorage() - intel.At).Length).Key;
                var dest = RivalReportedDestination(rival);
                var state = dest is not null ? RivalChartState.Travelling : RivalChartState.LastSeen;
                var date = ReportDay(intel.Day);
                var staleTag = expired ? " · Old news" : "";
                var goldTag = intel.EstimatedGold is > 0 ? $" · ~{intel.EstimatedGold.Value:N0} pesos aboard" : "";
                var destTag = dest is not null ? $" · Bound for {PlaceName(dest)}" : "";
                var line = $"Last sighted off {Nearest(intel.At)} · {date:d MMM yyyy}{staleTag}{destTag}{goldTag}";
                pins.Add(new RivalChartPin(rival, name, state, harbour, intel.At, line, dest, intel.EstimatedGold, expired));
            }
            else
            {
                var homePos = chart.Aim(rival.Home);
                var reason = expired ? "sighting expired" : "home haven only";
                var line = $"Home haven · {PlaceName(rival.Home)} ({reason})";
                pins.Add(new RivalChartPin(rival, name, RivalChartState.HomeOnly, rival.Home, homePos, line, null, intel.EstimatedGold, expired));
            }
        }
        return pins;
    }

    /// <summary>Active pursuit tracks (kidnapping once lead given, paymaster, fugitives, current barmaid sightings).</summary>
    public IReadOnlyList<PursuitTrack> ActivePursuitTracks()
    {
        var chart = Rules.Chart;
        PursuitTrack Make(Vessel vessel, string title, BarmaidLead? sighting = null)
        {
            var end = vessel.To;
            var harbour = chart.Map.Harbours.ContainsKey(end) ? end
                : chart.Map.Harbours.MinBy(p => (p.Value.Anchorage() - chart.Places[end]).Length).Key;
            return new PursuitTrack(vessel, vessel.From, end, harbour, title, sighting);
        }

        List<PursuitTrack> tracks = [];
        if (ActiveKidnapping is { LeadGiven: true } kidnap && MendozaVessel is { Lying: false } mendoza)
        {
            var victim = Rules.Data.Partners.FirstOrDefault(p => p.Id == kidnap.PartnerId)?.Name ?? "your sweetheart";
            tracks.Add(Make(mendoza, $"{kidnap.CaptorName} · rescue {victim}"));
        }
        if (PayShip is { Lying: false } payShip)
            tracks.Add(Make(payShip, "Paymaster's ship"));
        foreach (var fugitive in FugitivePursuits.Where(ship => !ship.Lying))
            tracks.Add(Make(fugitive, "Fugitive's ship"));
        foreach (var lead in CurrentTavernReports)
        {
            if (State.Vessels.FirstOrDefault(ship => ship.Id == lead.VesselId) is { } vessel)
                tracks.Add(Make(vessel, lead.Detail, lead));
        }
        return tracks;
    }

    /// <summary>Legible pre-payment outcome rule and defence brief for village canoe and haven pirate commissions (WLD-020, WLD-027).</summary>
    public string RaidBrief(string targetPort, bool villageCanoe)
    {
        var report = Knows(targetPort);
        if (villageCanoe)
        {
            var canoe = Rules.Ships["war_canoe"];
            var strength = canoe.Crew * 2 + (canoe.Guns / 2) * 4;
            var defence = report is not null
                ? $" Reported defence: {report.Garrison} soldiers, fort {report.Fort} (score {report.Garrison + 2 * report.Fort} vs canoe {strength:0})."
                : $" Scout or check port news to compare defence against canoe strength {strength:0}.";
            return $"Wins if {strength:0} >= (garrison + 2 × fort) × readiness. Hit cuts 12 soldiers and 3 fort; repulse deals no damage.{defence}";
        }

        var info = report is not null
            ? $" Reported defence: {report.Garrison} soldiers, fort {report.Fort} (threshold {report.Garrison + 2 * report.Fort})."
            : " Check port news for garrison and fort reports.";
        return $"Wins if 2 × crew + 4 × guns >= (garrison + 2 × fort) × readiness. Hit cuts wealth, purse, garrison (−18) and fort (−6); repulse deals no damage. Up to {RaidSortieLimit} sorties at sea.{info}";
    }
}
