namespace OnTheAccount.Sim;

public enum RivalClueSource { Tavern, Contacts, Prisoners, Officers, Sighted }

public sealed record RivalIntel(Vec2 At, double Day, string Source, FaceOffTemperament? Temperament, string Hint, RivalStatus ReportedStatus,
    int? EstimatedGold = null, string? ReportedDestination = null, bool HasSighting = true, string? ReportedOrigin = null);
public sealed record RivalAction(string Key, string Title, string? Closed = null);

public sealed class RivalEncounters
{
    public RivalIntel? Intel { get; set; }
    [Limits(-1, 2000000)] public double StoriesThrough { get; set; } = -1;
    public HashSet<RivalClueSource> Clues { get; init; } = [];
    public FaceOffApproach? LastApproach { get; set; }
    [Limits(0, 3)] public int Repetitions { get; set; }
    public bool Allied { get; set; }
    public bool Betrayed { get; set; }
    public bool Captive { get; set; }
    public bool Dealt { get; set; }
    public bool Killed { get; set; }
    [Limits(0, 2000000)] public double CanFaceAfter { get; set; }
    [Limits(0, 2000000)] public double CanSailAfter { get; set; }
}

public sealed partial class Rival
{
    public RivalEncounters Encounters { get; init; } = new();
}

public sealed partial class Career
{
    private const int ParleyDistance = 230;
    private const int NewsDistance = 1500;
    private const int PeaceGift = 180;
    private const int CruiseDays = 60;
    private (Rival Rival, Ship Ship, double Share)? facingRival;

    public RivalIntel? RivalIntel(Rival rival) => rival.Encounters.Intel;

    public static string TemperamentBrief(FaceOffTemperament temperament) => temperament switch
    {
        FaceOffTemperament.Proud => "Face-off opening: Bluff is strong, Bargain is weak (odds still depend on position, gear and repetition — never guaranteed).",
        FaceOffTemperament.Cautious => "Face-off opening: Bargain is strong, Strike is weak (odds still depend on position, gear and repetition — never guaranteed).",
        FaceOffTemperament.Desperate => "Face-off opening: Bargain is strong, Bluff is weak (odds still depend on position, gear and repetition — never guaranteed).",
        FaceOffTemperament.Calculating => "Face-off opening: Strike is strong, Bluff is weak (odds still depend on position, gear and repetition — never guaranteed).",
        _ => "Face-off opening: Bluff is strong, Strike is weak (odds still depend on position, gear and repetition — never guaranteed).",
    };

    public IEnumerable<RivalChronicle> RivalStories(Rival rival) =>
        State.RivalChronicle.Where(e => e.RivalId == rival.Id && e.Day <= rival.Encounters.StoriesThrough);

    private FaceOffTemperament RivalTemperament(Rival rival)
    {
        var profile = Profile(rival);
        if (Enum.TryParse<FaceOffTemperament>(profile.FaceOffTemperament, ignoreCase: true, out var temper)) return temper;
        return profile.FaceOffTemperament switch
        {
            "hunter" => FaceOffTemperament.Desperate,
            "wily" when profile.Showmanship >= 7 => FaceOffTemperament.Vain,
            "wily" or "canny" => FaceOffTemperament.Calculating,
            _ => FaceOffTemperament.Cautious,
        };
    }

    private string ClueOf(Rival rival, RivalClueSource source)
    {
        var temper = RivalTemperament(rival);
        var story = (source, temper) switch
        {
            (RivalClueSource.Tavern, FaceOffTemperament.Proud) => "Someone saw them take a quarrel over an insult rather than make terms.",
            (RivalClueSource.Tavern, FaceOffTemperament.Cautious) => "They always ask what a fight will cost before they agree to one.",
            (RivalClueSource.Tavern, FaceOffTemperament.Desperate) => "Corner them and they'll fight dirty, but a way out may be worth more.",
            (RivalClueSource.Tavern, FaceOffTemperament.Calculating) => "They laughed when a skipper claimed to have help coming over the horizon.",
            (RivalClueSource.Tavern, _) => "They let a merchant go by while they were saying how easy she would be to take.",
            (RivalClueSource.Contacts, FaceOffTemperament.Proud or FaceOffTemperament.Vain) => "They notice a show of confidence more than an offer of terms.",
            (RivalClueSource.Contacts, FaceOffTemperament.Cautious or FaceOffTemperament.Desperate) => "Make the choice between a bargain and a costly fight plain to them.",
            (RivalClueSource.Contacts, _) => "A quick stroke works better than a threat. They have heard all the threats.",
            (RivalClueSource.Prisoners, FaceOffTemperament.Proud or FaceOffTemperament.Vain) => "They couldn't bear to be seen backing down in front of their crew.",
            (RivalClueSource.Prisoners, FaceOffTemperament.Cautious or FaceOffTemperament.Desperate) => "A prisoner says they will hear an offer even with steel drawn.",
            (RivalClueSource.Prisoners, _) => "A prisoner says they have often called a captain's bluff, and walked away laughing.",
            (RivalClueSource.Officers, FaceOffTemperament.Proud or FaceOffTemperament.Vain) => "They wait for applause. Use that pause to put them off balance.",
            (RivalClueSource.Officers, FaceOffTemperament.Cautious or FaceOffTemperament.Desperate) => "Give them a way out, says your officer, before they decide they have none.",
            (RivalClueSource.Officers, _) => "Your officer would close the gap before they have time to think.",
            _ => "You know the colours now, but little about the captain.",
        };
        return story;
    }

    private string? RivalSource(Rival rival, RivalClueSource source)
    {
        if (Retired || !State.Rivals.Contains(rival)) return null;
        var ship = RivalShip(rival);
        var port = State.InPort;
        if (source == RivalClueSource.Officers)
            return rival.Encounters.Intel is not null ? State.Officers.FirstOrDefault(IsAboard)?.Name : null;
        if (source == RivalClueSource.Prisoners)
        {
            var prisoner = State.Rivals.FirstOrDefault(r => r.Encounters.Captive && (r == rival || r.Home == rival.Home));
            return prisoner is not null ? Profile(prisoner).Name + ", under guard" : null;
        }
        if (port is null)
            return VisitingSettlement is { Kind: SettlementKind.Haven } haven &&
                source == RivalClueSource.Tavern && MajorHavenFor(haven) == rival.Home ? haven.Leader : null;
        var near = ship is not null && (ship.Position - Rules.Chart.Places[port]).Length < NewsDistance;
        var wordAtHome = rival.Home == port && rival.Encounters.Intel is not null;
        return source switch
        {
            RivalClueSource.Tavern when near || wordAtHome => Town(port).Tavern,
            RivalClueSource.Contacts when near || wordAtHome => $"The harbour pilots at {PlaceName(port)}",
            _ => null,
        };
    }

    public IEnumerable<Rival> RivalRumours(RivalClueSource source) =>
        State.Rivals.Where(r => RivalSource(r, source) is not null)
            .OrderBy(r => r.Encounters.Clues.Contains(source)).ThenBy(r => Profile(r).Name).Take(4);

    public Reply AskAboutRival(Rival rival, RivalClueSource source)
    {
        if (RivalSource(rival, source) is not { } witness) return Reply.No("Nobody here knows enough to tell you.");
        Vec2? report = null;
        string? destination = null;
        string? origin = null;
        int? gold = null;
        bool hearsReports = source is RivalClueSource.Tavern or RivalClueSource.Contacts;
        if (hearsReports && (State.InPort ?? (VisitingSettlement is { Kind: SettlementKind.Haven } haven ? MajorHavenFor(haven) : null)) is { } here)
        {
            rival.Encounters.StoriesThrough = Day;
            var from = VisitingSettlement is { Kind: SettlementKind.Haven } anchorage
                ? Rules.Chart.Aim(anchorage.Mark)
                : Rules.Chart.Places[here];
            if (RivalShip(rival) is { } ship && (ship.Position - from).Length < NewsDistance)
            {
                report = ship.Lying ? ship.Position : new Vec2(Math.Round(ship.Position.X / 100) * 100, Math.Round(ship.Position.Z / 100) * 100);
                origin = !ship.Lying && Rules.Chart.Places.ContainsKey(ship.From) ? ship.From : null;
                destination = !ship.Lying && Rules.Chart.Places.ContainsKey(ship.To) ? ship.To : null;
                gold = EstimateRivalGold(rival);
            }
        }
        LearnRivalClue(rival, source, witness, report, hearsReports ? rival.Status : null, gold, destination, origin);
        var notes = ClueOf(rival, source);
        if (hearsReports && RivalIntel(rival) is { } intel)
        {
            var route = intel.ReportedDestination is { } dest
                ? intel.ReportedOrigin is { } prev && prev != dest
                    ? $" Out of {PlaceName(prev)}, bound for {PlaceName(dest)}."
                    : $" Bound for {PlaceName(dest)}."
                : "";
            var aboard = intel.ReportedStatus == RivalStatus.Active && intel.EstimatedGold is { } g ? $" About {g:N0} pesos aboard, excluding shore wealth." : "";
            notes += $" Report dated {ReportDay(intel.Day):d MMM yyyy}.{route}{aboard}";
        }
        return Reply.Yes(notes);
    }

    private void LearnRivalClue(Rival rival, RivalClueSource source, string witness, Vec2? report = null, RivalStatus? status = null,
        int? estimatedGold = null, string? destination = null, string? origin = null)
    {
        var known = rival.Encounters.Intel;
        var fresh = report.HasValue || status is { } latest && latest != known?.ReportedStatus;
        var learned = rival.Encounters.Clues.Add(source);
        var notes = ClueOf(rival, source);
        var gold = estimatedGold ?? (fresh ? null : known?.EstimatedGold);
        var bound = report.HasValue ? destination : known?.ReportedDestination;
        var departed = report.HasValue ? origin : known?.ReportedOrigin;
        rival.Encounters.Intel = new RivalIntel(
            report ?? known?.At ?? Player.Position,
            fresh ? Day : known?.Day ?? Day,
            fresh ? witness : known?.Source ?? witness,
            rival.Encounters.Clues.Count >= 2 ? RivalTemperament(rival) : null,
            notes,
            status ?? known?.ReportedStatus ?? rival.Status,
            gold,
            bound, report.HasValue || known?.HasSighting == true, departed);
        if (learned) Note(LogKind.Name, $"{witness} on {Profile(rival).Name}: {notes}");
    }

    private void SpokeToPrizeCrew(Vessel vessel)
    {
        var rival = State.Rivals.FirstOrDefault(r => r.Status == RivalStatus.Active &&
            r.Encounters.Intel is not null && !r.Encounters.Clues.Contains(RivalClueSource.Prisoners) &&
            (r.Home == vessel.From || r.Home == vessel.To));
        if (rival is not null) LearnRivalClue(rival, RivalClueSource.Prisoners, $"Prisoners from the {vessel.Name}");
    }

    private void RivalWitnessed(Vessel vessel)
    {
        if (RivalOf(vessel) is not { } rival || World.Find(vessel.Ship) is not { } ship ||
            (ship.Position - Player.Position).Length >= ParleyDistance * World.Clearness) return;
        ReportRival(rival, ship.Position, "Seen from your deck");
    }

    private void ReportRival(Rival rival, Vec2 position, string source, int? estimatedGold = null, string? destination = null)
    {
        var known = rival.Encounters.Intel;
        var ship = RivalShip(rival);
        var bound = destination ?? (ship is { Lying: false } && Rules.Chart.Places.ContainsKey(ship.To) ? ship.To : null);
        var origin = ship is { Lying: false } && Rules.Chart.Places.ContainsKey(ship.From) ? ship.From : null;
        var gold = estimatedGold ?? (rival.Status == RivalStatus.Active ? EstimateRivalGold(rival) : known?.EstimatedGold);
        rival.Encounters.Intel = new RivalIntel(position, Day, source, known?.Temperament, known?.Hint ?? ClueOf(rival, RivalClueSource.Sighted),
            rival.Status, gold, bound, HasSighting: true, ReportedOrigin: origin);
    }

    private bool TookRivalCache(Rival rival) =>
        State.RivalCaches.Any(c => c.Rival == rival.Id && c.Hunt.Solved);

    /// <summary>Contextual parley remark reflecting cache theft and/or overtaking the rival on the Top Ten board.</summary>
    public string? RivalParleyRemark(Rival rival)
    {
        if (NoParley(rival) is not null) return null;
        var name = Profile(rival).Name;
        var lines = new List<string>();
        if (TookRivalCache(rival) && !rival.Encounters.Allied)
            lines.Add($"{name} has heard you dug up their buried cache and eyes your crew coldly.");
        if (RivalNotorietyRank(rival) is { } rank && PlayerPirateRank < rank
            && RivalChoices(rival).Any(action => action is { Key: "befriend" or "recruit", Closed: null }))
            lines.Add($"{name} remarks that your voyages have put you ahead in the standings.");
        return lines.Count == 0 ? null : string.Join(" ", lines);
    }

    private string? NoParley(Rival rival)
    {
        if (Retired) return "Your career has ended.";
        if (!State.Rivals.Contains(rival) || rival.Status != RivalStatus.Active || RivalShip(rival) is not { } ship) return "The captain is no longer at liberty.";
        if (Scene is not null || Spoils is not null || World.Engagement is not null) return "You cannot speak freely in a fight.";
        if (State.InPort is { } here) return ship.Lying && ship.From == here ? null : "The captain is not in this harbour.";
        if (!AtSea) return "Follow the report after setting sail.";
        return ship.Ship >= 0 && (ship.Position - Player.Position).Length < ParleyDistance * World.Clearness ? null : "You are too far away to speak.";
    }

    public IReadOnlyList<RivalAction> RivalChoices(Rival rival)
    {
        if (Retired || !State.Rivals.Contains(rival) || rival.Encounters.Intel is null && NoParley(rival) is not null) return [];
        var choices = new List<RivalAction>();
        foreach (var (source, key, title) in new[]
        {
            (RivalClueSource.Tavern, "tavern", "Ask around the tavern"),
            (RivalClueSource.Contacts, "contacts", "Speak to the harbour pilots"),
            (RivalClueSource.Prisoners, "prisoners", "Ask a prisoner"),
            (RivalClueSource.Officers, "officers", "Hear an officer's opinion"),
        })
            if (RivalSource(rival, source) is not null && (!rival.Encounters.Clues.Contains(source) || source is RivalClueSource.Tavern or RivalClueSource.Contacts))
                choices.Add(new(key, title));

        if (rival.Encounters.Captive)
        {
            choices.Add(new("release", "Set the captive ashore to retire", Here is null ? "You must put in first." : null));
            return choices;
        }

        if (rival.Encounters.Intel?.ReportedStatus is not RivalStatus.Active && NoParley(rival) is not null) return choices;
        var parley = NoParley(rival);
        if (rival.Encounters.Allied)
        {
            choices.Add(new("recruit", $"Recruit their ship for a {CruiseDays}-day joint cruise", parley ?? NoRivalCruise(rival)));
            choices.Add(new("betray", "Break your agreement", parley));
        }
        else
        {
            var refuse = RivalRefusesTerms(rival) ? "Vane refuses your terms."
                : rival.Encounters.Betrayed ? "They remember what you did."
                : rival.ToPlayer.Grudge >= 36 ? (TookRivalCache(rival) ? "They have not forgotten their plundered cache." : "They remember what you did.") : null;
            choices.Add(new("befriend", $"Offer {PeaceGift} pesos for an alliance · safe passage", parley ?? refuse
                ?? (Purse < PeaceGift ? "You do not have the money." : null)));
        }

        return choices;
    }

    private string? NoRivalCruise(Rival rival)
    {
        if (State.InPort is null) return "Sign the agreement ashore.";
        if (State.Consort is not null) return "You already have a consort.";
        if (Day < rival.Encounters.CanSailAfter) return "They are taking a rest from your service.";
        if (RivalShip(rival) is not { Dispatch: null, Hunting: false } ship || Promised(ship)) return "Their ship already has orders.";
        return null;
    }

    public Reply ChooseRival(Rival rival, string key)
    {
        if (RivalChoices(rival).FirstOrDefault(a => a.Key == key) is not { } choice) return Reply.No("There is nothing to settle.");
        if (choice.Closed is { } closed) return Reply.No(closed);
        var name = Profile(rival).Name;
        switch (key)
        {
            case "tavern": return AskAboutRival(rival, RivalClueSource.Tavern);
            case "contacts": return AskAboutRival(rival, RivalClueSource.Contacts);
            case "officers": return AskAboutRival(rival, RivalClueSource.Officers);
            case "prisoners": return AskAboutRival(rival, RivalClueSource.Prisoners);
            case "release":
                RecordFame();
                rival.Encounters.Captive = false;
                EndRival(rival, RivalStatus.Retired);
                ReportRival(rival, Player.Position, "Released by you");
                GiveWord(4, $"You let {name} leave in peace");
                return Reply.Yes($"{name} gives up the sea and goes ashore.");
            case "befriend":
                Spend(PeaceGift);
                rival.Fortune += PeaceGift;
                AgreeWithRival(rival, "Accepted your friendship");
                return Reply.Yes($"{name} takes your hand and agrees to leave your ship in peace.");
            case "recruit":
                var ship = RivalShip(rival)!;
                State.Consort = new Consort(ship.Id, Day + CruiseDays);
                rival.Encounters.CanSailAfter = Day + CruiseDays + 90;
                ship.Position = Player.Position;
                ReportRival(rival, ship.Position, "In your company");
                var agreement = $"{name} signed the {ship.Name} on for a {CruiseDays}-day joint cruise until {ReportDay(State.Consort.Until):d MMM yyyy}.";
                ReportRival(rival, agreement);
                Note(LogKind.Name, agreement);
                return Reply.Yes(agreement);
            case "betray":
                BreakWithRival(rival);
                return Reply.Yes($"{name} knows the agreement is broken.");
            default: return Reply.No("There is nothing to settle.");
        }
    }

    private void AgreeWithRival(Rival rival, string source)
    {
        rival.Encounters.Allied = true;
        rival.ToPlayer.Respect = Math.Min(100, rival.ToPlayer.Respect + 24);
        rival.ToPlayer.Grudge = Math.Max(0, rival.ToPlayer.Grudge - 15);
        ReportRival(rival, Player.Position, source);
        Note(LogKind.Name, $"You made an agreement with {Profile(rival).Name}.");
    }

    private void BreakWithRival(Rival rival)
    {
        rival.Encounters.Allied = false;
        rival.Encounters.Betrayed = true;
        rival.ToPlayer.Grudge = Math.Min(100, rival.ToPlayer.Grudge + 46);
        rival.ToPlayer.Respect = Math.Max(0, rival.ToPlayer.Respect - 16);
        if (rival.Vessel is not null && State.Consort?.Vessel == rival.Vessel) Dismiss();
        var name = Profile(rival).Name;
        ReportRival(rival, Player.Position, "You broke the agreement");
        GiveWord(-12, $"You broke your agreement with {name}");
    }

    private void RivalWasAttacked(Vessel vessel)
    {
        if (RivalOf(vessel) is not { } rival) return;
        if (rival.Encounters.Allied) BreakWithRival(rival);
        if (!vessel.Harried)
        {
            rival.ToPlayer.Grudge = Math.Min(100, rival.ToPlayer.Grudge + 9);
            rival.ToPlayer.Fear = Math.Min(100, rival.ToPlayer.Fear + 4);
        }
        ReportRival(rival, vessel.Position, "Fought you at sea");
    }

    private bool OpenRivalFaceOff(Ship ship, double share)
    {
        if (VesselOf(ship) is not { } vessel || RivalOf(vessel) is not { } rival || rival.Status != RivalStatus.Active) return false;
        if (Day < rival.Encounters.CanFaceAfter)
        {
            LetRivalSail(ship, vessel);
            Note(LogKind.Name, $"{Profile(rival).Name} keeps out of your reach after the last fight.");
            return true;
        }

        var encounters = rival.Encounters;
        var temper = RivalTemperament(rival);
        var advantage = Math.Clamp((Player.Crew - ship.Crew) / (Player.Crew + ship.Crew + 1) * .12 + (State.Renown.Word - 50) / 700
            + rival.ToPlayer.Respect / 1500 - (WoundDays > 0 ? .14 : 0), -.19, .19);
        var noDeal = RivalRefusesTerms(rival) ? "Vane refuses your terms."
            : encounters.Betrayed ? "They will make no more agreements with you." : encounters.Dealt ? "They have already made terms with you." : null;
        facingRival = (rival, ship, share);
        Scene = new FaceOff(new FaceOffSituation(Profile(rival).Name, temper, encounters.Intel?.Temperament is not null,
            advantage, encounters.LastApproach, encounters.Repetitions, noDeal,
            BluffBonus: HasSpecialty(Specialty.Cunning) ? .10 : 0, DifficultyPressure: DifficultyPressure,
            SwordTier: Tier(Gear.Sword), PistolTier: Tier(Gear.Pistol), ArmorTier: Tier(Gear.Armor), JacketTier: Tier(Gear.Jacket)), luck.NextULong());
        return true;
    }

    private void LetRivalSail(Ship ship, Vessel vessel)
    {
        if (pendingSpoilsOutcome is { } pending && pending.VesselId == vessel.Id)
            pendingSpoilsOutcome = null;
        ship.Fate = Fate.Afloat;
        vessel.Doubt = double.MaxValue;
        vessel.Spared = true;
        World.Captains.FirstOrDefault(c => c.Ship == ship)?.Avoid(24);
    }

    private bool FinishRivalFaceOff(IScene scene)
    {
        if (scene is not FaceOff { Result: { } result } || facingRival is not { } face) return false;
        facingRival = null;
        var (rival, ship, share) = face;
        if (VesselOf(ship) is not { } vessel || RivalOf(vessel) != rival) return true;
        var encounters = rival.Encounters;
        (encounters.LastApproach, encounters.Repetitions) = (result.LastApproach, result.Repetitions);
        var name = Profile(rival).Name;
        if (result.Wounded && WoundDays == 0) WoundCaptain($"facing {name}");
        switch (result.End)
        {
            case FaceOffEnd.Escape:
                encounters.CanFaceAfter = Day + 7;
                rival.ToPlayer.Fear = Math.Min(100, rival.ToPlayer.Fear + 6);
                ReportRival(rival, ship.Position, "Escaped you");
                LetRivalSail(ship, vessel);
                Note(LogKind.Battle, $"{name} slips back aboard and gets clear with their ship.");
                break;
            case FaceOffEnd.Release:
                encounters.CanFaceAfter = Day + 7;
                ReportRival(rival, ship.Position, "Spared without terms");
                LetRivalSail(ship, vessel);
                Note(LogKind.Battle, $"You let {name} and their ship sail without terms.");
                break;
            case FaceOffEnd.Deal:
                encounters.Dealt = true;
                encounters.CanFaceAfter = Day + 30;
                AgreeWithRival(rival, "Made terms with you");
                LetRivalSail(ship, vessel);
                GiveWord(6, $"You kept your terms with {name}");
                break;
            case FaceOffEnd.Capture:
            case FaceOffEnd.Death:
                encounters.Killed = result.End == FaceOffEnd.Death;
                encounters.Captive = result.End == FaceOffEnd.Capture;
                encounters.Allied = false;
                EndRival(rival, encounters.Captive ? RivalStatus.Captured : RivalStatus.Lost);
                ReportRival(rival, ship.Position, encounters.Captive ? "Your prisoner" : "Died in your duel");
                Note(LogKind.Battle, encounters.Captive ? $"You take {name} alive." : $"{name} falls at the rail.");
                if (encounters.Killed)
                {
                    SpreadFear(9, $"You killed {name}");
                    GiveWord(-5, $"You gave {name} no quarter");
                }
                OpenSpoils(ship, share, rivalPrize: true);
                break;
        }

        return true;
    }

    private void ValidateRivalEncounters()
    {
        foreach (var rival in State.Rivals)
        {
            var record = rival.Encounters;
            if (record.Repetitions is < 0 or > 3 ||
                (record.LastApproach is { } approach ? !Enum.IsDefined(approach) || record.Repetitions == 0 : record.Repetitions != 0) ||
                record.Clues.Any(source => source == RivalClueSource.Sighted || !Enum.IsDefined(source)) ||
                record.Captive && (rival.Status != RivalStatus.Captured || record.Killed) ||
                record.Allied && (record.Betrayed || record.Captive || record.Killed) ||
                record.Intel is { } intel &&
                    (!double.IsFinite(intel.At.X) || !double.IsFinite(intel.At.Z) || !(intel.Day >= 0 && intel.Day <= Day) ||
                     string.IsNullOrWhiteSpace(intel.Source) || string.IsNullOrWhiteSpace(intel.Hint) ||
                     !Enum.IsDefined(intel.ReportedStatus) ||
                     intel.EstimatedGold is < 0 ||
                     intel.ReportedDestination is { } dest && !Rules.Chart.Places.ContainsKey(dest) ||
                     intel.ReportedOrigin is { } orig && !Rules.Chart.Places.ContainsKey(orig) ||
                     intel.Temperament is { } temper &&
                         (record.Clues.Count < 2 || temper != RivalTemperament(rival))) ||
                rival.CitiesSacked < 0 ||
                !(record.StoriesThrough >= -1 && record.StoriesThrough <= Day))
                throw new InvalidDataException("A rival's encounter record is invalid.");
        }
    }
}
