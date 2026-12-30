namespace OnTheAccount.Sim;

/// <summary>The end of one captain's career, recorded once with its date and final score.</summary>
public sealed record CareerEnding(string Title, string[] Lines, double Score, int Age, DateOnly Date, bool Automatic)
{
    public string? Occupation { get; init; }
    public string? OccupationReason { get; init; }
    public string? Residence { get; init; }
    public string[]? Companions { get; init; }
    public int LandAcres { get; init; }
    public double ProtectedSavings { get; init; }
    public double FinalShare { get; init; }
}

/// <summary>Pure preview of what retiring right now will pay and record in the ending.</summary>
public sealed record RetirementPreview(
    double FinalShare,
    double ProtectedGain,
    double SpendableAfter,
    double ProtectedSavingsAfter,
    double TotalFortuneAfter,
    string Residence,
    string Occupation,
    string OccupationReason,
    double ProjectedScore,
    int LandAcres);
public sealed record FameLine(string Source, double Earned, double Weight);
public sealed record FameMilestoneNotice(string Source, double Gained, double Total, Difficulty Difficulty, string Message);

public sealed partial class CareerState
{
    public FameLedger Fame { get; set; } = new();
    public CareerEnding? Epilogue { get; set; }
    public Guid? RecordId { get; set; }
}

public sealed class FameLedger
{
    public FameCredit Wealth { get; init; } = new();
    public FameCredit Story { get; init; } = new();
    public FameCredit Rank { get; init; } = new();
    public FameCredit Rivals { get; init; } = new();
    public HashSet<string> SettledCaptains { get; init; } = [];
    public Dictionary<string, RivalCareerMilestone> RivalMilestones { get; init; } = [];
    public FameCredit Treasure { get; init; } = new();
    public FameCredit Companions { get; init; } = new();
    public FameCredit Hideout { get; init; } = new();
    public bool FirstMilestoneNoted { get; set; }
    public FameMilestoneNotice? PendingMilestone { get; set; }
}

public sealed record RivalCareerMilestone(DateOnly Date, string Place, string? Settlement = null);

public sealed class FameCredit
{
    /// <summary>Greatest unweighted progress reached in this category.</summary>
    public double Progress { get; set; }
    public double Earned { get; set; }
    public Dictionary<Difficulty, double> BaseByDifficulty { get; init; } = [];
}

public sealed partial class Career
{
    public CareerEnding? Epilogue => State.Epilogue;
    public double EarnedFame => State.Fame.Wealth.Earned + State.Fame.Story.Earned + State.Fame.Rank.Earned
        + State.Fame.Rivals.Earned + State.Fame.Treasure.Earned + State.Fame.Companions.Earned + State.Fame.Hideout.Earned;
    public bool Retired => Epilogue is not null;
    /// <summary>An ending created during migration still needs its first autosave.</summary>
    public bool LoadedWithEnding { get; }
    public FameMilestoneNotice? PendingFameMilestone => State.Fame.PendingMilestone;
    public FameMilestoneNotice? ConsumeFameMilestone()
    {
        var notice = State.Fame.PendingMilestone;
        State.Fame.PendingMilestone = null;
        return notice;
    }

    /// <summary>Give a player-facing career an identity before it can leave a record.</summary>
    public void AssignCareerRecord()
    {
        if (!Retired) State.RecordId ??= Guid.NewGuid();
    }

    public IReadOnlyList<FameLine> Fame
    {
        get
        {
            RecordFame();
            return FameSources().Select(source => new FameLine(source.Label, source.Credit.Earned, source.Weight)).ToArray();
        }
    }

    private (string Label, FameCredit Credit, double Weight)[] FameSources() =>
    [
        ("Wealth", State.Fame.Wealth, 20),
        ("Main story", State.Fame.Story, 20),
        ("Rank", State.Fame.Rank, 15),
        ("Rivals", State.Fame.Rivals, 15),
        ("Treasure and legends", State.Fame.Treasure, 10),
        ("Relationships and officers", State.Fame.Companions, 10),
        ("Hideout", State.Fame.Hideout, 10),
    ];

    private static double Bond(Partner partner) => partner.Betrayed ? 0 : partner.Relationship switch
    {
        Relationship.Married => 1,
        Relationship.Partners => .9,
        Relationship.Friends => .8,
        Relationship.Crisis or Relationship.Courtship => .6,
        Relationship.Confidant => .3,
        _ => 0,
    };

    private static bool SettledRival(Rival rival) => rival.Encounters is { Captive: true } or { Killed: true } or { Dealt: true }
        or { Allied: true } || rival.Status == RivalStatus.Recruited;

    private void RecordFame() => RecordFame(FameMultiplier);

    private void RecordFame(double multiplier)
    {
        if (Retired) return;
        var fame = State.Fame;
        var earnedBefore = EarnedFame;
        List<string> gainedSources = [];

        void Credit(string label, FameCredit credit, double progress, double weight)
        {
            progress = Math.Clamp(progress, 0, 1);
            if (progress <= credit.Progress) return;
            var gained = (progress - credit.Progress) * weight;
            credit.Earned += gained * multiplier;
            if (multiplier == FameMultiplier)
            {
                var tier = State.Difficulty;
                credit.BaseByDifficulty[tier] = credit.BaseByDifficulty.GetValueOrDefault(tier) + gained;
            }
            credit.Progress = progress;
            gainedSources.Add(label);
        }

        // Personal money and granted land estate count together toward wealth & retirement score (END-06).
        Credit("Wealth", fame.Wealth, (Company.Fortune - StartingFortune + LandEstateValue) / 30000, 20);
        if (fame.Story.Progress < 1)
            Credit("Main story", fame.Story, (AccountPages + (Book.Ending == AccountEnding.Unfinished ? 0 : 1)) / (Signatories.Length + 1.0), 20);
        if (fame.Rank.Progress < 1)
        {
            var rank = 0;
            foreach (var service in State.Service.Values) rank = Math.Max(rank, service.Rank);
            Credit("Rank", fame.Rank, (double)rank / Math.Max(1, Rules.Data.Service.Ranks.Length), 15);
        }
        foreach (var rival in State.Rivals)
            if (SettledRival(rival) && Profile(rival).History)
            {
                var key = rival.ProfileKey ?? rival.Id;
                if (fame.SettledCaptains.Add(key))
                    fame.RivalMilestones[key] = new(Date, State.InPort is { } port ? PlaceName(port) : Nearest(Player.Position), RivalSettlement(rival));
            }
        if (fame.Rivals.Progress < 1)
            Credit("Rivals", fame.Rivals, fame.SettledCaptains.Count / 5.0, 15);
        if (fame.Treasure.Progress < 1)
        {
            var finds = 0;
            foreach (var treasure in State.Treasures) if (treasure.Solved) finds++;
            foreach (var cache in State.RivalCaches) if (cache.Hunt.Solved) finds++;
            foreach (var city in State.LostCities) if (city.Discovered) finds += 2;
            Credit("Treasure and legends", fame.Treasure, (double)finds / TreasureHunt.Count, 10);
        }
        if (fame.Companions.Progress < 1)
        {
            var bond = 0.0;
            foreach (var partner in State.Partners) bond = Math.Max(bond, Bond(partner));
            var quests = 0;
            foreach (var officer in State.Officers) if (officer.Quest == OfficerQuest.Fulfilled) quests++;
            Credit("Relationships and officers", fame.Companions, (bond + Math.Min(1, quests / 3.0)) / 2, 10);
        }
        if (State.Hideout is { Mark: not null } cove)
            Credit("Hideout", fame.Hideout, (1 + cove.Dock + cove.Storehouse + cove.Tavern + cove.Lookout + cove.Battery) / 16.0, 10);

        if (trackingFame && !fame.FirstMilestoneNoted && EarnedFame > 0)
        {
            fame.FirstMilestoneNoted = true;
            var gained = EarnedFame - earnedBefore;
            if (gained <= 0) gained = EarnedFame;
            var sourcesText = gainedSources.Count > 0
                ? string.Join(", ", gainedSources)
                : string.Join(", ", FameSources().Where(s => s.Credit.Earned > 0).Select(s => s.Label));
            var diffName = CareerRoll.DifficultyLabel(State.Difficulty);
            var message = $"First fame earned: +{gained:0.##} from {sourcesText} ({diffName}, ×{FameMultiplier:0.##}). Open Captain’s record to trace all seven sources and multipliers.";
            fame.PendingMilestone = new FameMilestoneNotice(sourcesText, gained, EarnedFame, State.Difficulty, message);
            State.Log.Add(new LogLine(Day, LogKind.Name, message, $"fame {EarnedFame:0.##}"));
            if (State.Log.Count > 400) State.Log.RemoveRange(0, 100);
        }
    }

    private void UpgradeLegacy() => RecordFame(1);

    private bool ValidLegacy()
    {
        if (State.Fame is null || State.RecordId == Guid.Empty) return false;
        var total = 0.0;
        foreach (var (_, credit, weight) in FameSources())
        {
            if (credit is null || !double.IsFinite(credit.Progress) || credit.Progress is < 0 or > 1
                || !double.IsFinite(credit.Earned) || credit.Earned < credit.Progress * weight * .75 - 1e-9
                || credit.Earned > credit.Progress * weight * 1.5 + 1e-9) return false;
            if (credit.BaseByDifficulty is not { } breakdown || breakdown.Any(entry =>
                !Enum.IsDefined(entry.Key) || !double.IsFinite(entry.Value) || entry.Value <= 0)
                || breakdown.Values.Sum() > credit.Progress * weight + 1e-9
                || breakdown.Sum(entry => entry.Value * MultiplierFor(entry.Key)) > credit.Earned + 1e-9) return false;
            total += credit.Earned;
        }
        if (State.Fame.FirstMilestoneNoted && total <= 0) return false;
        if (State.Fame.PendingMilestone is { } pending &&
            (!State.Fame.FirstMilestoneNoted || total <= 0
             || string.IsNullOrWhiteSpace(pending.Source) || string.IsNullOrWhiteSpace(pending.Message)
             || !double.IsFinite(pending.Gained) || pending.Gained <= 0
             || !double.IsFinite(pending.Total) || pending.Total <= 0
             || pending.Gained > pending.Total + 1e-9 || pending.Total > total + 1e-9
             || !Enum.IsDefined(pending.Difficulty)))
            return false;

        if (State.Fame.SettledCaptains is not { } settled ||
            settled.Any(id => !RivalRules.Cast.TryGetValue(id, out var profile) || !profile.History) ||
            State.Fame.Rivals.Progress != Math.Min(1, settled.Count / 5.0)) return false;
        if (State.Fame.RivalMilestones is not { } milestones ||
            milestones.Any(entry => !settled.Contains(entry.Key) || entry.Value is null
                || entry.Value.Date > Date || string.IsNullOrWhiteSpace(entry.Value.Place))) return false;
        return Epilogue is not { } ending || (!string.IsNullOrWhiteSpace(ending.Title)
            && ending.Lines is { Length: > 0 } && ending.Lines.All(line => !string.IsNullOrWhiteSpace(line))
            && (ending.Occupation is null || !string.IsNullOrWhiteSpace(ending.Occupation))
            && (ending.Residence is null || !string.IsNullOrWhiteSpace(ending.Residence))
            && (ending.Companions is null || ending.Companions.All(c => !string.IsNullOrWhiteSpace(c)))
            && ending.LandAcres >= 0 && ending.LandAcres % LandGrantUnit == 0 && double.IsFinite(ending.ProtectedSavings) && ending.ProtectedSavings >= 0
            && double.IsFinite(ending.FinalShare) && ending.FinalShare >= 0
            && ending.Score == total && ending.Age == Age && ending.Date == Date);
    }

    /// <summary>Individual clickable achievement recaps for retirement and career roll replay (END-08).</summary>
    public IReadOnlyList<AchievementRecap> AchievementRecaps()
    {
        var items = new List<AchievementRecap>();

        // 1. Crown ranks & land grants
        foreach (var (nation, service) in State.Service.Where(s => s.Value.Rank > 0 || s.Value.LandAcres > 0))
        {
            var title = RankOf(nation)?.Title ?? "Officer";
            var promo = State.Ceremonies.LastOrDefault(c => c.Kind == CeremonyKind.Promotion && c.Nation == nation);
            var landText = service.LandAcres > 0 ? $" · {service.LandAcres:N0} acres granted" : "";
            items.Add(new AchievementRecap(
                "Rank & Estate",
                $"{title} of {The(nation)}",
                $"Rose to {title} of {The(nation)}{landText}.",
                promo is not null ? ReportDay(promo.Day) : null,
                promo?.Id));
        }

        // 2. Defeated / settled historical rivals
        foreach (var id in State.Fame.SettledCaptains.OrderBy(k => k, StringComparer.Ordinal))
        {
            if (!RivalRules.Cast.TryGetValue(id, out var profile)) continue;
            var live = State.Rivals.FirstOrDefault(r => (r.ProfileKey ?? r.Id) == id);
            var recorded = State.Fame.RivalMilestones.GetValueOrDefault(id);
            var how = recorded?.Settlement ?? (live is null ? "Settled at sea" : RivalSettlement(live));
            var cruise = live is not null && CruiseRecord(live) is { } signed ? $" {signed}." : "";
            items.Add(new AchievementRecap(
                "Rivals",
                $"{profile.Name} ({profile.Ship})",
                $"{profile.Name} · {how}{(recorded is null ? "" : $" near {recorded.Place}")}.{cruise}",
                recorded?.Date));
        }

        // 3. Discovered Lost Cities
        foreach (var city in State.LostCities.Where(c => c.Discovered))
        {
            var ceremony = State.Ceremonies.LastOrDefault(c => c.Kind == CeremonyKind.LostCity && c.Title.Contains(city.Name));
            items.Add(new AchievementRecap(
                "Lost Cities",
                city.Name,
                city.Pieces.Count == LostCityPieceCount
                    ? $"Assembled all four local-informant map pieces and uncovered {city.Name} at {PlaceName(city.Mark)} for {city.Reward:N0} pesos."
                    : $"Followed {city.Pieces.Count} local-informant map pieces and uncovered {city.Name} at {PlaceName(city.Mark)} for {city.Reward:N0} pesos.",
                ReportDay(city.DiscoveredDay),
                ceremony?.Id));
        }

        // 4. Recovered treasures, rival caches & solved sea legends
        foreach (var hunt in State.Treasures.Where(h => h.Solved))
            items.Add(new AchievementRecap("Treasures", hunt.Title, $"Recovered {TreasureValue(hunt):N0} pesos at {PlaceName(hunt.Mark)}.",
                hunt.SolvedDay is { } solved ? ReportDay(solved) : null));
        foreach (var cache in State.RivalCaches.Where(c => c.Hunt.Solved))
            items.Add(new AchievementRecap("Rival Caches", cache.Hunt.Title, $"Unearthed {TreasureValue(cache.Hunt):N0} pesos at {PlaceName(cache.Hunt.Mark)}.",
                cache.Hunt.SolvedDay is { } solved ? ReportDay(solved) : null));
        foreach (var legend in State.LegendsSolved.Order())
            items.Add(new AchievementRecap("Sea Legends", SeaLegends.All[legend].Title, SeaLegends.All[legend].Resolution));

        // 5. Marriage & Mendoza hostage rescue
        foreach (var rescuedId in State.RescuedPartners)
        {
            if (Rules.Data.Partners.FirstOrDefault(p => p.Id == rescuedId) is not { } p) continue;
            var ceremony = State.Ceremonies.LastOrDefault(c => c.Kind == CeremonyKind.Rescue && c.PartnerId == rescuedId);
            items.Add(new AchievementRecap(
                "Romance",
                $"Rescued {p.Name} from {MendozaName}",
                $"Found {MendozaName} and brought {p.Name} home to {PlaceName(p.Port)}.",
                ceremony is not null ? ReportDay(ceremony.Day) : null,
                ceremony?.Id));
        }
        if (State.MarriedOnce is { } spouseId && Rules.Data.Partners.FirstOrDefault(p => p.Id == spouseId) is { } spouse)
        {
            var wedding = State.Ceremonies.LastOrDefault(c => c.Kind == CeremonyKind.Wedding && c.PartnerId == spouseId);
            items.Add(new AchievementRecap(
                "Romance",
                $"Married {spouse.Name}",
                wedding is not null ? $"Married at {wedding.Place}, officiated by {wedding.Officiant}." : $"Married {spouse.Name} of {PlaceName(spouse.Port)}.",
                wedding is not null ? ReportDay(wedding.Day) : null,
                wedding?.Id));
        }

        // 6. Main story & hideout
        if (Book.Ending != AccountEnding.Unfinished)
            items.Add(new AchievementRecap("Main Story", $"The Good Intent ({Book.Ending})", AccountEpilogue));
        if (HomeCove is { } cove)
            items.Add(new AchievementRecap("Hideout", cove.Name, $"Established a pirate base at {cove.Name} (Dock {State.Hideout.Dock}, Battery {State.Hideout.Battery})."));

        return items;
    }

    public string? CannotRetire()
    {
        if (Retired) return "You have already retired.";
        if (!CanSave) return "Settle the present business before you retire.";
        if (State.InPort is null && !VisitingHideout && VisitingSettlement is null) return "Retire when you divide the plunder ashore.";
        var share = Forecast();
        return share.Chest + share.Extra < 1 && State.Deeds.Voyages == 0 ? "Divide the first voyage’s plunder before retiring." : null;
    }

    private string RetirementResidence() => State.InPort is { } retirePort ? PlaceName(retirePort)
        : VisitingSettlement is { } retireSettlement ? retireSettlement.Name
        : VisitingHideout && HomeCove is { } retireCove ? retireCove.Name
        : Nearest(Player.Position);

    /// <summary>Calculates the exact payout, savings, residence and occupation retiring now would seal, without mutating state.</summary>
    public RetirementPreview PreviewRetirement()
    {
        var ashore = State.InPort is not null || VisitingHideout || VisitingSettlement is not null;
        var share = Forecast();
        var proceeds = UndividedGold + (ashore ? share.Extra : 0);
        var finalShare = Retired ? (Epilogue?.FinalShare ?? 0) : proceeds >= 1 ? proceeds * Rules.Data.Crew.CaptainShare : 0;
        var protectedGain = Retired || proceeds < 1 ? 0 : ProtectedDivisionGain(finalShare);
        var fortuneAfter = Company.Fortune + (Retired ? 0 : finalShare);
        var protectedAfter = Company.ProtectedSavings + protectedGain;
        var spendableAfter = Math.Max(0, fortuneAfter - protectedAfter);
        var residence = Epilogue?.Residence ?? RetirementResidence();

        // Project all seven fame categories purely without mutating State.Fame or State.Log.
        var sources = FameSources().Select(s => (s.Label, Earned: s.Credit.Earned, Progress: s.Credit.Progress, s.Weight)).ToArray();
        if (!Retired)
        {
            void Project(int index, double rawProgress)
            {
                var progress = Math.Clamp(rawProgress, 0, 1);
                if (progress > sources[index].Progress)
                    sources[index].Earned += (progress - sources[index].Progress) * sources[index].Weight * FameMultiplier;
            }

            Project(0, (fortuneAfter - StartingFortune + LandEstateValue) / 30000);
            Project(1, (AccountPages + (Book.Ending == AccountEnding.Unfinished ? 0 : 1)) / (Signatories.Length + 1.0));
            var maxRank = 0;
            foreach (var service in State.Service.Values) maxRank = Math.Max(maxRank, service.Rank);
            Project(2, (double)maxRank / Math.Max(1, Rules.Data.Service.Ranks.Length));

            var settledKeys = new HashSet<string>(State.Fame.SettledCaptains, StringComparer.Ordinal);
            foreach (var rival in State.Rivals)
                if (SettledRival(rival) && Profile(rival).History)
                    settledKeys.Add(rival.ProfileKey ?? rival.Id);
            Project(3, settledKeys.Count / 5.0);

            var finds = 0;
            foreach (var treasure in State.Treasures) if (treasure.Solved) finds++;
            foreach (var cache in State.RivalCaches) if (cache.Hunt.Solved) finds++;
            foreach (var city in State.LostCities) if (city.Discovered) finds += 2;
            Project(4, (double)finds / TreasureHunt.Count);

            var maxBond = 0.0;
            foreach (var partner in State.Partners) maxBond = Math.Max(maxBond, Bond(partner));
            var quests = 0;
            foreach (var officer in State.Officers) if (officer.Quest == OfficerQuest.Fulfilled) quests++;
            Project(5, (maxBond + Math.Min(1, quests / 3.0)) / 2);

            if (State.Hideout is { Mark: not null } cove)
                Project(6, (1 + cove.Dock + cove.Storehouse + cove.Tavern + cove.Lookout + cove.Battery) / 16.0);
        }
        var projectedScore = sources.Sum(s => s.Earned);
        var strongest = sources.MaxBy(s => s.Earned);
        var life = AshoreLife(strongest.Label, projectedScore, Book.Ending);
        var reason = Epilogue?.OccupationReason ?? (projectedScore < 10
            ? "Under ten fame, you found steady work on the harbour ferry."
            : $"{strongest.Label} was your strongest source of fame ({strongest.Earned:0.##} points).");
        return new RetirementPreview(
            finalShare,
            protectedGain,
            spendableAfter,
            protectedAfter,
            fortuneAfter,
            residence,
            Epilogue?.Occupation ?? life.Occupation,
            reason,
            Epilogue?.Score ?? projectedScore,
            TotalLandAcres);
    }

    public Reply Retire()
    {
        if (CannotRetire() is { } why) return Reply.No(why);
        SealCareer(automatic: false);
        return Reply.Yes(Epilogue!.Title);
    }

    private void SealCareer(bool automatic)
    {
        if (Retired) return;
        var ashore = State.InPort is not null || VisitingHideout || VisitingSettlement is not null;
        var proceeds = UndividedGold + (ashore ? Forecast().Extra : 0);
        var share = proceeds * Rules.Data.Crew.CaptainShare;
        if (proceeds >= 1) PayCompany(share, ashore);
        RecordFame();
        var sources = FameSources();
        var score = sources.Sum(line => line.Credit.Earned);
        var missingPages = Signatories.Length - AccountPages;
        var accountLine = Book.Ending != AccountEnding.Unfinished ? AccountEpilogue
            : missingPages == 0
                ? $"You left the Good Intent’s account unfinished. You had {AccountPages} of its {Signatories.Length} pages, with no final verdict entered."
                : $"You left the Good Intent’s account unfinished. You had {AccountPages} of its {Signatories.Length} pages ({missingPages} {(missingPages == 1 ? "page" : "pages")} still missing).";
        var lines = new List<string>
        {
            automatic ? "Your last year at sea has come to a close." : "You paid off the company and chose a life ashore.",
            accountLine,
        };
        lines.AddRange(AccountWitnessOutcomes);
        if (AccountDossierSummary is { } dossiers) lines.Add(dossiers);
        lines.AddRange(AccountUnresolvedWitnessOutcomes);
        if (proceeds >= 1)
            lines.Add(ashore ? $"Your final share came to {share:N0} pesos."
                : $"Your share of the company’s gold came to {share:N0} pesos. At sea, cargo and ships went unsold.");
        if (State.PortRoyalReliefDelivered) lines.Add("The kitchens at Port Royal fed survivors with the provisions you brought ashore.");
        if (State.FleetWreck?.SalvagedPesos is int silver)
            lines.Add($"Your divers brought up {silver:N0} pesos from the Spanish silver fleet.");
        if (State.RoyalPardon == RoyalPardonAnswer.Accepted) lines.Add("You signed the king’s pardon in return for a promise to leave English shipping alone.");
        if (State.RoyalPardon == RoyalPardonAnswer.Refused) lines.Add("You refused the king’s pardon and took your chances with the hunters.");
        if (WoundDays > 0)
            lines.Add("You were still recovering when you left the quarterdeck.");
        if (State.InPort is { } port)
            lines.Add($"You signed off the {State.Flagship} at {PlaceName(port)}.");
        else if (VisitingSettlement is { } settlement)
            lines.Add($"You signed off the {State.Flagship} at {settlement.Name}.");
        var rank = State.Service.MaxBy(entry => entry.Value.Rank);
        if (rank.Value is { Rank: > 0 } && RankOf(rank.Key) is { } title)
        {
            var influence = rank.Value.Rank >= 6
                ? "Your word carried weight from the fort to the governor’s council."
                : rank.Value.Rank >= 4
                    ? "Governors and merchants sought your counsel on harbour affairs."
                    : "Officers along the quay still knew your commission.";
            lines.Add($"Your service with {The(rank.Key)} brought you the rank of {title.Title}. {influence}");
        }
        var rival = State.Rivals.Where(SettledRival).FirstOrDefault(r => Profile(r).History);
        if (rival is not null)
        {
            var profile = Profile(rival);
            lines.Add(rival.Encounters.Killed
                ? $"The crew still told how you defeated {profile.Name} at the rail."
                : $"Sailors remembered how you settled your business with {profile.Name} ({RivalSettlement(rival).ToLowerInvariant()}).");
        }
        var settledCount = State.Fame.SettledCaptains.Count;
        if (settledCount >= 5)
            lines.Add($"Taverns across the Caribbean knew your name after settling scores with {settledCount} famous captains.");
        else if (settledCount >= 3)
            lines.Add($"Captains along the trade lanes spoke quietly of the {settledCount} famous rivals you met and settled.");
        else if (settledCount == 2)
            lines.Add("Two famous captains entered the stories told of your voyages.");
        var finds = State.Treasures.Count(treasure => treasure.Solved);
        var caches = State.RivalCaches.Count(cache => cache.Hunt.Solved);
        var lostCities = State.LostCities.Count(city => city.Discovered);
        if (caches > 0)
            lines.Add(caches == 1 ? "You unearthed one rival’s buried fortune." : $"You unearthed the buried fortunes of {caches} rivals.");
        if (lostCities > 0)
            lines.Add(lostCities == 1 ? "Following local informants’ fragments, you uncovered a legendary lost city." : $"Following local informants’ fragments, you uncovered {lostCities} of the four lost cities.");
        if (finds > 0)
            lines.Add($"You recovered {finds} {(finds == 1 ? "find" : "finds")} from torn charts and legends, and finished {State.LegendsSolved.Count} of the four legends.");
        if (State.RescuedPartners.Count > 0)
        {
            var rescued = State.RescuedPartners.Select(id => Rules.Data.Partners.FirstOrDefault(p => p.Id == id)?.Name).OfType<string>().ToArray();
            if (rescued.Length > 0)
                lines.Add($"You caught up with {MendozaName} and brought {string.Join(" and ", rescued)} safely home.");
        }
        var residence = RetirementResidence();
        if (ActiveKidnapping is { } captive && Rules.Data.Partners.FirstOrDefault(p => p.Id == captive.PartnerId) is { } missing)
            lines.Add($"{missing.Name} was still missing when you left the quarterdeck.");
        var bond = State.Partners.Where(partner => partner.Id != ActiveKidnapping?.PartnerId).MaxBy(Bond);
        if (bond is not null && Bond(bond) >= .8 && Rules.Data.Partners.FirstOrDefault(p => p.Id == bond.Id) is { } companion)
            lines.Add(bond.Relationship == Relationship.Married ? $"You settled in {residence} with your spouse, {companion.Name}."
                : $"You kept in touch with {companion.Name} in {PlaceName(companion.Port)}.");
        var loyal = State.Officers.Where(officer => officer.Quest == OfficerQuest.Fulfilled)
            .MaxBy(officer => officer.Loyalty) ?? State.Officers.Where(officer => officer.Loyalty >= 70).MaxBy(officer => officer.Loyalty);
        if (loyal is not null) lines.Add($"{loyal.Name} stayed with your company to the end.");
        if (HomeCove is { } cove) lines.Add($"You left the crew an anchorage at {cove.Name}.");
        var voyages = State.Deeds.Voyages;
        var companions = new List<string>();
        if (bond is not null && Bond(bond) >= .8 && Rules.Data.Partners.FirstOrDefault(p => p.Id == bond.Id) is { } spouseOrPartner)
            companions.Add($"{spouseOrPartner.Name} ({(bond.Relationship == Relationship.Married ? "spouse" : bond.Relationship == Relationship.Friends ? "friend" : "partner")})");
        foreach (var officer in State.Officers.OrderByDescending(o => o.Quest == OfficerQuest.Fulfilled).ThenByDescending(o => o.Loyalty).Take(2))
            if (officer.Loyalty >= 50 || officer.Quest == OfficerQuest.Fulfilled)
                companions.Add($"{officer.Name} ({Duty(officer.Job).ToLowerInvariant()})");
        if (companions.Count == 0)
            companions.Add($"veteran shipmates of the {State.Flagship}");

        if (TotalLandAcres > 0)
            lines.Add($"You held {TotalLandAcres:N0} acres of granted land (valued at {LandEstateValue:N0} pesos toward your retirement).");
        var savingsDetail = Company.ProtectedSavings >= 1
            ? $" ({Company.ProtectedSavings:N0} pesos locked in protected retirement savings)"
            : "";
        lines.Add($"You ended your career with {Company.Fortune:N0} pesos in your own purse{savingsDetail} and {voyages} completed {(voyages == 1 ? "voyage" : "voyages")}.");
        lines.Add(Company.ProtectedSavings >= 10_000
            ? "Your protected savings kept a grand household overlooking the harbour."
            : Company.ProtectedSavings >= 5_000
                ? "Your protected savings afforded a comfortable house with modest luxuries ashore."
                : Company.ProtectedSavings >= 1
                    ? "Your protected savings kept modest lodgings near the waterfront."
                    : "Without protected savings set aside, you kept plain quarters ashore.");
        lines.Add($"You took up residence in {residence} alongside {string.Join(", ", companions)}.");

        var strongest = sources.MaxBy(line => line.Credit.Earned).Label;
        var life = AshoreLife(strongest, score, Book.Ending);
        lines.Add(life.Later);
        var heading = score < 10 ? "A Quiet Retirement" : strongest switch
        {
            "Wealth" => "A Fortune Made at Sea",
            "Main story" => "The Good Intent Remembered",
            "Rank" => "A Captain of Distinction",
            "Rivals" => "The Name They Remember",
            "Treasure and legends" => "The Keeper of Lost Charts",
            "Relationships and officers" => "A Company That Stayed",
            _ => "A Harbour of Your Own",
        };
        State.Epilogue = new CareerEnding(heading, lines.ToArray(), score, Age, Date, automatic)
        {
            Occupation = life.Occupation,
            OccupationReason = score < 10 ? "Under ten fame, you found steady work on the harbour ferry."
                : $"{strongest} was your strongest source of fame ({sources.Max(line => line.Credit.Earned):0.##} points).",
            Residence = residence,
            Companions = companions.ToArray(),
            LandAcres = TotalLandAcres,
            ProtectedSavings = Company.ProtectedSavings,
            FinalShare = proceeds >= 1 ? share : 0,
        };
    }

    private static (string Occupation, string Later) AshoreLife(string strongest, double score, AccountEnding account)
    {
        if (score < 10) return ("Ferry hand", "You crossed the harbour for a living and slept ashore each night.");
        return strongest switch
        {
            "Wealth" when score >= 70 => ("Shipping investor", "You financed voyages for captains who could now afford to sail under their own names."),
            "Wealth" => ("Quayside merchant", "You rented a warehouse and kept your own books for the first time."),
            "Main story" when account == AccountEnding.Blackmail => ("Broker", "You kept a desk near the harbour. People who trusted you with a secret knew its price."),
            "Main story" => ("Seamen’s advocate", "You heard the claims of sailors whose names had disappeared from the books and took their papers to court."),
            "Rank" => ("Harbour commissioner", "You heard petitions from arriving captains and answered for the ships under your watch."),
            "Rivals" => ("Convoy pilot", "You taught merchant captains where an ambush was likely and how to bring their ships home together."),
            "Treasure and legends" => ("Chartmaker", "You drew the soundings and landmarks that the printed charts had missed."),
            "Relationships and officers" => ("Schoolkeeper", "Your old companions helped you open a school for the children of working sailors."),
            _ => ("Boatyard keeper", "You took small craft under cover and trained apprentices to keep them sound."),
        };
    }
}
