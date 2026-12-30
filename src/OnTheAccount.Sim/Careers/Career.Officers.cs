namespace OnTheAccount.Sim;

public sealed partial class Career
{
    public const double OfficerPromiseLoyalty = 25;
    public const double OfficerPromiseBaseWord = 3;

    private OfficerTuning OfficerRules => Rules.Data.Officers;
    private OfficerProfile Profile(Officer officer) => OfficerRules.Roster[officer.Id];

    /// <summary>Player-facing officer promise reward summary showing both the base Word reward and live scaled gain.</summary>
    public string OfficerPromiseRewardSummary
    {
        get
        {
            var before = State.Renown.Word;
            var after = WordAfter(OfficerPromiseBaseWord);
            var gain = after - before;
            return $"fulfilling a promise adds +1 skill (to 3), +{OfficerPromiseLoyalty:0} loyalty and +{OfficerPromiseBaseWord:0} base word (+{gain:0.#} now: {before:0.#} → {after:0.#}).";
        }
    }

    private string OfficerSettleReward(Officer officer)
    {
        var skillText = officer.Skill < 3 ? $"+1 skill ({officer.Skill} → {officer.Skill + 1})" : "skill 3/3 (max)";
        var loyaltyGain = Math.Min(100 - officer.Loyalty, OfficerPromiseLoyalty);
        var before = State.Renown.Word;
        var after = WordAfter(OfficerPromiseBaseWord);
        var wordGain = after - before;
        return $"{skillText} · +{loyaltyGain:0.#} loyalty · +{OfficerPromiseBaseWord:0} base word (+{wordGain:0.#} now: {before:0.#} → {after:0.#})";
    }

    /// <summary>People at this tavern who have never sailed with you.</summary>
    public IEnumerable<Officer> Candidates => State.InPort is not { } here ? [] : OfficerRules.Roster
        .Where(pair => !pair.Value.Passenger && pair.Value.HireAt == here && !OfficerIsFugitive(pair.Key) &&
            !State.DepartedOfficers.Contains(pair.Key) && State.Officers.All(o => o.Id != pair.Key))
        .Select(pair => Candidate(pair.Key, pair.Value));

    private static Officer Candidate(string id, OfficerProfile profile) => new()
    {
        Id = id, Name = profile.Name, Job = profile.Job, Temperament = profile.Temperament,
        Skill = profile.Skill, Loyalty = profile.Loyalty,
    };

    private static string Duty(Job job) => job == Job.MasterGunner ? "master gunner" : job.ToString().ToLowerInvariant();

    public double OfficerFee(Officer officer) => Profile(officer).Fee;

    private string? NoOfficerPlace(Job job) => State.Officers.Any(o => o.Job == job)
        ? $"You already have a {Duty(job)}."
        : State.Officers.Count >= OfficerCapacity ? "All six officer places are filled." : null;

    public string? CannotRecruit(Officer officer)
    {
        if (!Candidates.Any(c => c.Id == officer.Id)) return "That officer is no longer at this tavern.";
        var profile = Profile(officer);
        if (NoOfficerPlace(profile.Job) is { } blocked) return blocked;
        if (Purse < profile.Fee) return $"You need {profile.Fee:0} pesos to sign them on.";
        return null;
    }

    public Reply RecruitOfficer(Officer officer)
    {
        if (CannotRecruit(officer) is { } why) return Reply.No(why);
        var profile = Profile(officer);
        var recruit = Candidate(officer.Id, profile);
        Spend(profile.Fee);
        SignOfficer(recruit);
        Note(LogKind.Crew, $"{recruit.Name} signed on as {Duty(recruit.Job)} for {profile.Fee:0} pesos.");
        return Reply.Yes($"{recruit.Name} is your {Duty(recruit.Job)}.");
    }

    private void SignOfficer(Officer recruit)
    {
        State.Officers.Add(recruit);
        EquipFleet();
        if (State.NextOfficerDispute <= 0) State.NextOfficerDispute = Day + OfficerRules.FirstDisputeDays;
    }

    private bool CanSpeakTo(Officer officer) => IsAboard(officer) ||
        State.InPort is not null && CommandOf(officer) is { } command && State.Prizes.Contains(command);

    public string? CannotDismissOfficer(Officer officer) => !State.Officers.Contains(officer)
        ? "That officer has already gone."
        : State.InPort is null ? "An officer can only leave you in port."
        : !IsAboard(officer) ? "Call them back to the flagship first." : null;

    public Reply DismissOfficer(Officer officer)
    {
        if (CannotDismissOfficer(officer) is { } why) return Reply.No(why);
        LoseOfficer(officer, "you parted in port");
        return Reply.Yes($"{officer.Name} has gone ashore for good.");
    }

    public bool HasOfficerWarning(Officer officer) => State.Officers.Contains(officer) && officer.WarnedUntil > 0;

    private string OfficerThreat(Officer officer) => officer.Temperament switch
    {
        Disposition.Cautious => "walk away",
        Disposition.Steady => "sell your position and plans to the next navy that pays",
        _ => "take a part of the chest and walk away",
    };

    private string Warning(Officer officer)
    {
        var outcome = $"They will {OfficerThreat(officer)} when you call at a harbour";
        var until = officer.WarnedUntil > Day ? $" from {ReportDay(officer.WarnedUntil):d MMMM yyyy}" : "";
        return $"{outcome}{until} unless loyalty recovers to {OfficerRules.ReassuredAt:0}.";
    }

    public string OfficerReport(Officer officer)
    {
        if (!State.Officers.Contains(officer)) return Profile(officer).Bio;
        var station = CommandOf(officer) is { } ship ? $"Commands the {ship.Name}." : "Aboard the flagship.";
        var warning = HasOfficerWarning(officer) ? $" {Warning(officer)}" : "";
        return $"{station} {officer.Temperament}, skill {officer.Skill}/3, loyalty {officer.Loyalty:0}/100.{warning}";
    }

    /// <summary>A destination for the active step of an officer's personal goal.</summary>
    public string? OfficerDestination(Officer officer)
    {
        var profile = Profile(officer);
        return officer.Quest switch
        {
            OfficerQuest.Promised => profile.AskAt,
            OfficerQuest.Ready => profile.SettleAt,
            _ => null,
        };
    }

    public string OfficerGoal(Officer officer)
    {
        var profile = Profile(officer);
        var detail = officer.Quest switch
        {
            OfficerQuest.Promised => $"{profile.Lead} Speak with {officer.Name} in {PlaceName(profile.AskAt)}.",
            OfficerQuest.Ready => profile.SettleAt is { } port ? $"{profile.Next} Finish the promise in {PlaceName(port)}." : profile.Next,
            OfficerQuest.Fulfilled => profile.Done,
            OfficerQuest.Abandoned => "You gave your word and then withdrew it.",
            _ => profile.Lead,
        };
        return $"{profile.Goal}\n{detail}";
    }

    public IReadOnlyList<OfficerAction> OfficerChoices(Officer officer)
    {
        if (!State.Officers.Contains(officer)) return [];
        var profile = Profile(officer);
        var choices = new List<OfficerAction>();
        var away = CanSpeakTo(officer) ? null : "They are aboard another ship.";
        switch (officer.Quest)
        {
            case OfficerQuest.Unoffered:
                choices.Add(new("promise", "Promise to help", away));
                break;
            case OfficerQuest.Promised:
                choices.Add(new("ask", profile.Ask, away ?? NotHere(profile.AskAt)));
                choices.Add(new("abandon", "Withdraw your promise · lose loyalty", away));
                break;
            case OfficerQuest.Ready:
                var reward = OfficerSettleReward(officer);
                if (profile.SettleAt is { } port)
                    choices.Add(new("settle", $"{profile.Settle}{QuestPrice(profile)}\n{reward}", away ?? NotHere(port) ?? CannotSettleQuest(profile)));
                else
                    choices.Add(new("settle", $"{profile.Settle}\n{reward}", away ?? CannotSign(officer)));
                choices.Add(new("abandon", "Withdraw your promise · lose loyalty", away));
                break;
        }

        if (officer.Loyalty < 100)
        {
            var gain = Math.Min(100 - officer.Loyalty, OfficerRules.BonusLoyalty);
            choices.Add(new("bonus", $"Give a private bonus of {OfficerRules.Bonus} pesos (+{gain:0.#} loyalty)", away ?? CannotGiveBonus(officer)));
        }
        return choices;
    }

    private string? NotHere(string port) => State.InPort == port ? null : $"You need to be in {PlaceName(port)}.";

    private string QuestPrice(OfficerProfile profile) => profile.Cost > 0 ? $" · {profile.Cost} pesos from your fortune"
        : profile.Good is { } good ? $" · {profile.Tons} tons of {GoodName(good)}" : "";

    private string GoodName(Good good) => Rules.Data.Goods[good].Name.ToLowerInvariant();

    private string? CannotSettleQuest(OfficerProfile profile)
    {
        if (SpendableFortune < profile.Cost) return $"You need {profile.Cost} spendable pesos of your own.";
        if (profile.Good is not { } good) return null;
        var pledged = State.Missions.Where(m => m is { State: Progress.Taken, Kind: Errand.Freight } && m.Cargo == good).Sum(m => m.Tons);
        return Company.Cargo[good] - pledged + 0.01 < profile.Tons
            ? $"You need {profile.Tons} tons of {GoodName(good)} beyond any freight you promised to carry." : null;
    }

    private string? CannotSign(Officer officer) => State.InPort is null ? "The books must be signed ashore."
        : CommandOf(officer) is not { } prize || !State.Prizes.Contains(prize) ? "Give them command of a prize alongside." : null;

    private string? CannotGiveBonus(Officer officer) => State.InPort is null ? "Pay must be counted out ashore."
        : officer.NextBonus > Day ? $"Their last bonus carries them through to {ReportDay(officer.NextBonus):d MMMM yyyy}."
        : SpendableFortune < OfficerRules.Bonus ? $"You need {OfficerRules.Bonus} spendable pesos of your own." : null;

    public Reply ChooseOfficer(Officer officer, string key)
    {
        if (OfficerChoices(officer).FirstOrDefault(c => c.Key == key) is not { } choice) return Reply.No("There is nothing to settle there.");
        if (choice.Closed is { } why) return Reply.No(why);
        var profile = Profile(officer);
        switch (key)
        {
            case "promise":
                officer.Quest = OfficerQuest.Promised;
                Note(LogKind.Crew, $"You promised to help {officer.Name}. Ask in {PlaceName(profile.AskAt)}.");
                return Reply.Yes($"You and {officer.Name} have an understanding.");
            case "ask":
                officer.Quest = OfficerQuest.Ready;
                Note(LogKind.Crew, $"{officer.Name} has what they came for at {PlaceName(profile.AskAt)}. {profile.Next}");
                return Reply.Yes(profile.Next);
            case "settle":
                Company.Fortune -= profile.Cost;
                if (profile.Good is { } good) Company.Cargo[good] = Math.Max(0, Company.Cargo[good] - profile.Tons);
                return CompleteOfficerQuest(officer);
            case "abandon":
                officer.Quest = OfficerQuest.Abandoned;
                ChangeLoyalty(officer, -22);
                GiveWord(-3, $"You went back on a promise to {officer.Name}");
                Note(LogKind.Crew, $"{officer.Name} will have to see to it alone.", $"loyalty {officer.Loyalty:0} of 100");
                return Reply.Yes($"{officer.Name} takes it hard. Word of it will get about.");
            case "bonus":
                Company.Fortune -= OfficerRules.Bonus;
                officer.NextBonus = Day + OfficerRules.BonusDays;
                ChangeLoyalty(officer, OfficerRules.BonusLoyalty);
                Note(LogKind.Crew, $"You paid {officer.Name} {OfficerRules.Bonus} pesos from your own fortune.");
                return Reply.Yes($"{officer.Name} counts out the money and signs the book.");
            default:
                return Reply.No("There is nothing to settle there.");
        }
    }

    private Reply CompleteOfficerQuest(Officer officer)
    {
        officer.Quest = OfficerQuest.Fulfilled;
        officer.Skill = Math.Min(3, officer.Skill + 1);
        EquipFleet();
        ChangeLoyalty(officer, OfficerPromiseLoyalty);
        GiveWord(OfficerPromiseBaseWord, $"You kept your word to {officer.Name}");
        var profile = Profile(officer);
        Note(LogKind.Crew, $"{profile.Goal}. {profile.Done}");
        return Reply.Yes(profile.Done);
    }

    private void OfficerCommanded(Officer officer, Prize prize)
    {
        if (officer.Quest == OfficerQuest.Ready && Profile(officer).SettleAt is null && ReferenceEquals(CommandOf(officer), prize))
            CompleteOfficerQuest(officer);
    }

    private void OfficersDivided(double payRatio)
    {
        var change = Math.Clamp(20 * (payRatio - 0.9), -18, 18);
        foreach (var officer in State.Officers) ChangeLoyalty(officer, change);
    }

    private void OfficersInDanger(double losses)
    {
        foreach (var officer in State.Officers.Where(IsAboard))
        {
            var fear = officer.Temperament switch { Disposition.Cautious => 1.3, Disposition.Reckless => 0.65, _ => 1 };
            ChangeLoyalty(officer, -Math.Clamp(losses, 0, 1) * OfficerRules.Danger * fear);
        }
    }

    private void OfficerPromised(bool kept)
    {
        foreach (var officer in State.Officers.Where(IsAboard)) ChangeLoyalty(officer, kept ? 2 : -6);
    }

    private void ChangeLoyalty(Officer officer, double by)
    {
        officer.Loyalty = Math.Clamp(officer.Loyalty + by, 0, 100);
        if (officer.WarnedUntil > 0 && officer.Loyalty >= OfficerRules.ReassuredAt)
        {
            officer.WarnedUntil = 0;
            Note(LogKind.Crew, $"{officer.Name} has put away their travelling bag. They have decided to stay.");
        }

        if (officer.WarnedUntil == 0 && officer.Loyalty < OfficerRules.WarnBelow)
        {
            officer.WarnedUntil = Day + OfficerRules.WarningDays;
            Note(LogKind.Crew, $"{officer.Name} is thinking of leaving. {Warning(officer)}", $"loyalty {officer.Loyalty:0} of 100");
        }
    }

    private void OfficersInPort(string port)
    {
        foreach (var officer in State.Officers.ToArray())
        {
            if (officer.WarnedUntil > 0 && officer.Loyalty >= OfficerRules.ReassuredAt) ChangeLoyalty(officer, 0);
            if (officer.WarnedUntil <= 0 || officer.WarnedUntil > Day || !CanSpeakTo(officer)) continue;
            var where = PlaceName(port);
            switch (officer.Temperament)
            {
                case Disposition.Cautious:
                    LoseOfficer(officer, $"they went ashore at {where} and sent for their things");
                    break;
                case Disposition.Steady:
                    var enemy = Crowns.MinBy(nation => State.Standing[nation]);
                    Alarm(enemy, Player.Position);
                    Lower(enemy, 8, $"{officer.Name} sold the navy your plans");
                    ExposeHideout(45, $"{officer.Name} sold the navy the location of the cove.");
                    LoseOfficer(officer, $"they sold your plans to {The(enemy)} at {where}");
                    break;
                default:
                    var stolen = Math.Floor(Company.Chest * 0.18);
                    Company.Chest -= stolen;
                    LoseOfficer(officer, $"they slipped away at {where} with {stolen:0} pesos from the chest");
                    break;
            }
        }
    }

    private void OfficersDay()
    {
        if (State.Officers.Count == 0) return;
        foreach (var officer in State.Officers) ChangeLoyalty(officer, IsAboard(officer) && Company.Hungry >= 7 ? -0.45 : 0);
        if (State.OfficerDispute is { } dispute)
        {
            if (Day < dispute.Until) return;
            if (ReadDispute(dispute) is { } two)
            {
                ChangeLoyalty(two.Cautious, -8);
                ChangeLoyalty(two.Reckless, -8);
                Note(LogKind.Crew, $"You left {two.Cautious.Name} and {two.Reckless.Name} to quarrel. Neither is happy about it.");
            }

            CloseDispute();
        }

        if (Day < State.NextOfficerDispute || !AtSea) return;
        var cautious = State.Officers.FirstOrDefault(o => o.Temperament == Disposition.Cautious && IsAboard(o));
        var reckless = State.Officers.FirstOrDefault(o => o.Temperament == Disposition.Reckless && IsAboard(o));
        if (cautious is null || reckless is null) return;
        State.OfficerDispute = new OfficerDispute(cautious.Id, reckless.Id, Day + OfficerRules.DisputeDays);
        Note(LogKind.Crew, $"{cautious.Name} and {reckless.Name} have quarrelled over keeping a night watch. Hear them out under Officers.");
    }

    private (Officer Cautious, Officer Reckless)? ReadDispute(OfficerDispute dispute)
    {
        var cautious = State.Officers.Find(o => o.Id == dispute.Cautious);
        var reckless = State.Officers.Find(o => o.Id == dispute.Reckless);
        return cautious is null || reckless is null ? null : (cautious, reckless);
    }

    private void CloseDispute()
    {
        State.OfficerDispute = null;
        State.NextOfficerDispute = Day + OfficerRules.DisputeRest;
    }

    public OfficerDispute? OfficerDispute => State.OfficerDispute;

    public string OfficerConflict()
    {
        if (State.OfficerDispute is not { } dispute || ReadDispute(dispute) is not { } two) return "";
        return $"{two.Cautious.Name} wants a night watch in pairs after a man fell asleep at his post. {two.Reckless.Name} says doubling the lookouts will take the best hands off the braces. Settle it by {ReportDay(dispute.Until):d MMMM yyyy}.";
    }

    public IReadOnlyList<OfficerAction> DisputeChoices()
    {
        if (State.OfficerDispute is not { } dispute || ReadDispute(dispute) is not { } two) return [];
        var closed = !CanSpeakTo(two.Cautious) || !CanSpeakTo(two.Reckless) ? "Both officers need to be here." : null;
        return
        [
            new("pair", $"Pair the lookouts as {two.Cautious.Name} asks", closed),
            new("rest", $"Keep the regular watch as {two.Reckless.Name} asks", closed),
        ];
    }

    public Reply ResolveOfficerDispute(string key)
    {
        if (State.OfficerDispute is not { } dispute || ReadDispute(dispute) is not { } two ||
            DisputeChoices().FirstOrDefault(c => c.Key == key) is not { } choice) return Reply.No("There is no such quarrel to settle.");
        if (choice.Closed is { } why) return Reply.No(why);
        var (backed, slighted) = key == "pair" ? (two.Cautious, two.Reckless) : (two.Reckless, two.Cautious);
        ChangeLoyalty(backed, 8);
        ChangeLoyalty(slighted, -12);
        CloseDispute();
        var verdict = key == "pair" ? "There will be two hands on the lookout after dark." : "The watch will stand as it is.";
        Note(LogKind.Crew, $"{verdict} {backed.Name} is satisfied. {slighted.Name} still thinks you are wrong.");
        return Reply.Yes(verdict);
    }

    /// <summary>Record a loss before its ship links and the officer are cleared.</summary>
    private void MarkOfficerGone(Officer officer)
    {
        if (!State.DepartedOfficers.Contains(officer.Id)) State.DepartedOfficers.Add(officer.Id);
        if (State.OfficerDispute is { } dispute && (dispute.Cautious == officer.Id || dispute.Reckless == officer.Id)) CloseDispute();
    }

    private void ValidateOfficers()
    {
        var roster = OfficerRules.Roster;
        if (State.Officers.Count > OfficerCapacity || State.Officers.Select(o => o.Id).Distinct().Count() != State.Officers.Count ||
            State.Officers.Select(o => o.Job).Distinct().Count() != State.Officers.Count ||
            State.Officers.Any(o => !roster.TryGetValue(o.Id, out var profile) || o.Name != profile.Name || o.Job != profile.Job ||
                o.Temperament != profile.Temperament || o.Skill is < 1 or > 3 || o.Loyalty is < 0 or > 100 ||
                !Enum.IsDefined(o.Quest) || o.WarnedUntil < 0 || o.NextBonus < 0 || State.DepartedOfficers.Contains(o.Id)) ||
            State.DepartedOfficers.Any(id => !roster.ContainsKey(id)) || State.DepartedOfficers.Distinct().Count() != State.DepartedOfficers.Count ||
            State.NextOfficerDispute < 0 || State.OfficerDispute is { } dispute &&
                (ReadDispute(dispute) is not { Cautious.Temperament: Disposition.Cautious, Reckless.Temperament: Disposition.Reckless } || dispute.Until < 0))
            throw new InvalidDataException("The officers' books are incomplete.");
    }
}
