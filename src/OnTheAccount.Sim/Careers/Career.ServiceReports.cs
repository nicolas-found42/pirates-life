namespace OnTheAccount.Sim;

public sealed partial class Career
{
    private bool fencingPracticeActive;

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

    /// <summary>Live reachable lawful enemy merchant for a novice privateer, using only existing vessels.</summary>
    public Vessel? CommissionMerchantLead(Nation nation)
    {
        if (!IsCrown(nation) || With(nation).Rank != 1 || Outlawed || State.InPort is not { } port) return null;
        var here = Rules.Chart.Places[port];
        return State.Vessels
            .Where(v => v is { Lying: false, Trade: Trade.Merchant, Spared: false } && IsCrown(v.Nation)
                && v.Nation != nation && ThoughtAtWar(nation, v.Nation) && Lawful(v.Nation)
                && !HasPardon(v.Nation) && With(v.Nation).Rank == 0 && !Promised(v)
                && (v.Position - here).Length <= Work.Reach && CanReach(v, port))
            .OrderBy(v => Sailing(v.Position, port))
            .ThenBy(v => v.Id)
            .FirstOrDefault();
    }

    /// <summary>Explains the Commodore rank cap before accepting when an opposing Vice-Admiralty is held.</summary>
    public string? ServiceCapNotice(Nation nation)
    {
        if (!IsCrown(nation) || Rival(nation) is not { } rival) return null;
        var cap = Rules.Data.Service.Ranks[Rules.Data.Service.Capped - 1].Title;
        return $"{Of(nation)} caps advancement at {cap} while you hold {RankOf(rival)!.Title} of {The(rival)} and they are at war.";
    }

    private void RecordServiceNote(Service service, bool favorable, string action, double delta)
    {
        service.PendingNotes.Add(new ServiceNote(Day, favorable, action, delta));
        if (service.PendingNotes.Count > 8) service.PendingNotes.RemoveRange(0, service.PendingNotes.Count - 8);
    }

    /// <summary>Recorded favorable and unfavorable standing actions for this crown awaiting a governor audience recap.</summary>
    public IReadOnlyList<ServiceNote> PendingAudienceNotes(Nation nation) =>
        IsCrown(nation) ? With(nation).PendingNotes.ToArray() : [];

    /// <summary>Returns and clears this crown's pending merits and offenses when visiting one of its governors.</summary>
    public IReadOnlyList<ServiceNote> ConsumeAudienceRecap(Nation nation)
    {
        if (!IsCrown(nation) || Here is not { Haven: false } town || town.Nation != nation) return [];
        var notes = With(nation).PendingNotes.ToArray();
        With(nation).PendingNotes.Clear();
        return notes;
    }

    public string FormatAudienceNote(Nation nation, ServiceNote note) =>
        $"{Of(nation)} ({(note.Favorable ? "+" : "−")}) · {note.Action} ({ReportDay(note.Day):d MMM yyyy}).";

    /// <summary>Separates newly reported crown war/peace changes from already-known relations for a governor audience.</summary>
    public (string[] NewlyReported, string KnownSummary, string? AllianceNote) ReadGovernorRelations(Nation nation, bool acknowledge = false)
    {
        if (!IsCrown(nation)) return ([], "", null);
        var fresh = new List<string>();
        foreach (var pact in State.Pacts)
        {
            if (!pact.NewlyHeard) continue;
            var until = pact.HeardUntil is { } end ? $"; local terms hold until {ReportDay(end):d MMM yyyy}" : "";
            var heard = pact.HeardOn is { } on ? $" (heard {ReportDay(on):d MMM yyyy}{until})" : "";
            fresh.Add($"Newly reported · {Of(pact.A)} and {The(pact.B)} are now at {(pact.Heard ? "war" : "peace")}{heard}.");
            if (acknowledge) pact.NewlyHeard = false;
        }
        var (foes, friends) = ReportedRelations(nation);
        string Listed(Nation[] list) => list.Length < 2 ? string.Concat(list.Select(The)) : $"{string.Join(", ", list[..^1].Select(The))} and {The(list[^1])}";
        var known = $"Known relations · {Of(nation)} is {(foes.Length == 0 ? "at peace" : $"at war with {Listed(foes)}")}{(friends.Length == 0 ? "" : $", and allied with {Listed(friends)}")}.";
        var allianceNote = friends.Length > 0
            ? "Shared-enemy alignment drives ally reactions to attacks and ends if that shared war ends."
            : null;
        return ([.. fresh], known, allianceNote);
    }

    /// <summary>Wounded Landsman captains at a crown governor are offered a safe practice bout with the fencing master.</summary>
    public bool CanPracticeFencing => !Retired && Here is { Haven: false } town && IsCrown(town.Nation)
        && WoundDays > 0 && State.Difficulty == Difficulty.Landsman && !State.FencingPracticeDone
        && Scene is null && Spoils is null && World.Engagement is null;

    public Reply BeginFencingPractice()
    {
        if (!CanPracticeFencing) return Reply.No("The fencing master is not offering a practice bout here.");
        var place = PlaceName(State.InPort!);
        fencingPracticeActive = true;
        Scene = new FaceOff(new FaceOffSituation(
            $"Fencing master of {place}",
            FaceOffTemperament.Cautious,
            Known: true,
            Advantage: 0,
            Practice: true,
            BluffBonus: HasSpecialty(Specialty.Cunning) ? .10 : 0,
            DifficultyPressure: DifficultyPressure,
            SwordTier: Tier(Gear.Sword),
            PistolTier: Tier(Gear.Pistol),
            ArmorTier: Tier(Gear.Armor),
            JacketTier: Tier(Gear.Jacket)), luck.NextULong());
        return Reply.Yes($"The governor’s fencing master at {place} takes guard with blunted steel.");
    }

    private bool FinishFencingPractice(IScene scene)
    {
        if (!fencingPracticeActive || scene is not FaceOff { Result: { } result }) return false;
        fencingPracticeActive = false;
        State.FencingPracticeDone = true;
        var place = State.InPort is { } port ? PlaceName(port) : "port";
        Note(LogKind.Port, result.Won >= 2
            ? $"You bested the governor’s fencing master at {place} in a practice bout ({result.Won}–{result.Lost})."
            : $"You completed a practice bout with the governor’s fencing master at {place} ({result.Won}–{result.Lost}).");
        return true;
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
        var daysLeft = Math.Max(0, Math.Ceiling(oath.Until - Day));
        return $"Declare for {The(oath.A)} or {The(oath.B)} before {ReportDay(oath.Until):d MMM yyyy} ({daysLeft:0} days left). " +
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
