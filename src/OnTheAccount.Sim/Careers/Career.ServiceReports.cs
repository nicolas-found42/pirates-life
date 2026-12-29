namespace OnTheAccount.Sim;

public sealed partial class Career
{
    public double LocalRecruitingMultiplier => RankHere?.Recruits ?? 1;
    public double LocalMerchantMarginReduction => RankHere?.Trade ?? 0;

    public string? GovernorRecommendation(Nation nation) =>
        !IsCrown(nation) || WhyNoHonour(nation) is not null ? null : Homes(nation)
            .Where(p => !Town(p).Haven && PortAllowsEntry(p))
            .MinBy(p => Rules.Chart.StillToSail(p, Player.Position));

    public string? CommissionTarget(Nation nation)
    {
        if (!IsCrown(nation) || With(nation).Rank == 0 || Outlawed) return null;
        return ActivePorts.Where(p => !Town(p).Haven && IsCrown(RulerOf(p)) &&
                ThoughtAtWar(nation, RulerOf(p)) && Lawful(RulerOf(p)) &&
                !HasPardon(RulerOf(p)) && With(RulerOf(p)).Rank == 0)
            .MinBy(p => Rules.Chart.StillToSail(p, Player.Position));
    }

    public string HarbourTerms(string port)
    {
        var nation = RulerOf(port);
        if (!IsCrown(nation)) return Refusal(port) ?? "Open harbour";
        var heat = State.Ports[port].Heat;
        var limit = Rules.Data.Hunters.Shut + With(nation).Rank * 30;
        var gate = UnderTruce(port) ? "White truce keeps harbour and trade open." :
            Refusal(port) ?? (MerchantRefusal(port) is { } refused ? $"Harbour admits you. {refused}" : "Harbour and trade are open.");
        return $"{gate}  ·  {Of(nation)} standing {State.Standing[nation]:0.##}  ·  Local heat {heat:0.##} / {limit:0}";
    }

    public string HunterReport(Nation nation)
    {
        var hunters = State.Vessels.Where(v => v.Hunting).ToArray();
        var reported = hunters.Where(v => v.Told && v.Nation == nation).ToArray();
        var names = reported.Length == 0 ? "" : $" Reported hunters — {string.Join(", ", reported.Select(v => v.Name))}.";
        var service = With(nation);
        if (!Hostile(nation)) return $"The crown has no warrant for a new pursuit.{names}";
        if (!Fresh(service))
            return $"No new pursuit without a sighting within {Rules.Data.Hunters.SightingDays:0} days.{names}";
        if (Day < State.Peace)
            return State.Peace > World.DayLimit ? $"No new pursuit is due in this career.{names}"
                : $"Your spell of respite delays new hunters until {ReportDay(State.Peace):d MMM yyyy}.{names}";
        if (Day < service.HunterAfter) return $"Another hunter may sail from {ReportDay(service.HunterAfter):d MMM yyyy}.{names}";
        if (hunters.Count(v => v.Nation == nation) >= HunterLimit(nation) || hunters.Length >= Rules.Data.Hunters.MostInAll)
            return $"The patrol is at its dispatch limit. New pursuit must wait for a ship to stand down.{names}";
        if (!IdleHunterHulls(nation).Any()) return $"No idle warship is available to follow the sighting yet.{names}";
        return $"A fresh sighting and an idle warship make a new pursuit possible.{names}";
    }

    public string LoyaltyReport(Divided oath)
    {
        var dropped = State.Standing[oath.A] < State.Standing[oath.B] ? oath.A : oath.B;
        var cap = Rules.Data.Service.Ranks[Rules.Data.Service.Capped - 1].Title;
        return $"Declare for {The(oath.A)} or {The(oath.B)} before {ReportDay(oath.Until):d MMM yyyy}. " +
            $"The other crown reduces you to {cap}. Without a choice, {Of(dropped)} reduces you to {cap} on current standing.";
    }

    private string DecreeTerms(Decree decree) =>
        $"{Of(decree.By)} carries {(decree.War ? "terms of war" : "terms of peace")} with {The(decree.With)}" +
        (decree.Local > 0 ? $" for {decree.Local:0} days" : "");

    public string RecentCrownNews(Pact pact) =>
        pact.HeardOn is { } day
            ? $"{Of(pact.A)} and {The(pact.B)} · {(pact.Heard ? "War" : "Peace")} · heard {ReportDay(day):d MMM yyyy}" +
                (pact.HeardUntil is { } until ? $" · local arrangement due to end {ReportDay(until):d MMM yyyy}" : "")
            : $"{Of(pact.A)} and {The(pact.B)} · {(pact.Heard ? "War" : "Peace")} · no dated report";
}
