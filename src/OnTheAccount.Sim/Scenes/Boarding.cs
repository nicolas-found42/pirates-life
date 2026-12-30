namespace OnTheAccount.Sim;

/// <summary>One side of a boarding. Morale, officers and condition multiply its strength, and 1 is ordinary.</summary>
public sealed record BoardingSide
{
    [Limits(1, 500)] public required int Crew { get; init; }
    [Limits(0.3, 2)] public required double Morale { get; init; }
    [Limits(0.5, 2)] public required double Officers { get; init; }

    /// <summary>State of the ship under their feet. A wreck is hard to defend.</summary>
    [Limits(0.3, 1.5)] public required double Condition { get; init; }

    /// <summary>Guns that can still fire on the side that touches.</summary>
    [Limits(0, 60)] public required int Guns { get; init; }
}

public sealed record BoardingSituation
{
    public required string Name { get; init; }
    public required string Story { get; init; }
    public required BoardingSide Yours { get; init; }
    public required BoardingSide Theirs { get; init; }

    /// <summary>False colours or darkness, which make surprise possible.</summary>
    public required bool Hidden { get; init; }

    /// <summary>Chance that they see through it.</summary>
    [Limits(0, 1)] public required double Suspicion { get; init; }

    /// <summary>How feared you are, and how well you are known to keep your word.</summary>
    [Limits(0, 1)] public required double Fear { get; init; }
    [Limits(0, 1)] public required double Trust { get; init; }

    /// <summary>True when the hulls only brushed and they have no wish to fight hand to hand, so you can still push off.</summary>
    public bool CanSheerOff { get; init; }
    public BoardingPreparation Preparation { get; init; }

    /// <summary>Optional confrontation context for venue, hull class, and lighting/weather clarity.</summary>
    public string? Venue { get; init; }
    public string? HullClass { get; init; }
    public string? Light { get; init; }
}

public sealed record ApproachTuning
{
    /// <summary>Multiplies your strength in the first rush.</summary>
    [Limits(0.1, 4)] public required double FirstRush { get; init; }

    /// <summary>Men who can fight at once in the first rush. The rest wait behind them and count for little.</summary>
    [Limits(1, 500)] public required double Room { get; init; }

    /// <summary>Share of the guns on each side that fire into the crowd as the ships close.</summary>
    [Limits(0, 1)] public required double UnderGuns { get; init; }
}

public sealed record BoardingTuning
{
    public required ApproachTuning Broadside { get; init; }
    public required ApproachTuning Bow { get; init; }
    public required ApproachTuning Surprise { get; init; }

    /// <summary>First-rush strength when a surprise is seen coming.</summary>
    [Limits(0.1, 1)] public required double SuspectedRush { get; init; }

    /// <summary>What a man waiting behind the front counts for.</summary>
    [Limits(0, 1)] public required double BehindTheFront { get; init; }

    /// <summary>Men lost to each gun that fires.</summary>
    [Limits(0, 20)] public required double MenPerGun { get; init; }

    /// <summary>Their strength after a refused demand or refused terms gives them time to prepare.</summary>
    [Limits(1, 3)] public required double Prepared { get; init; }

    /// <summary>Share of the men in the fight lost by whoever wins and loses a round.</summary>
    [Limits(0, 1)] public required double WinnerLosses { get; init; }
    [Limits(0, 1)] public required double LoserLosses { get; init; }

    /// <summary>Rounds needed to settle it.</summary>
    [Limits(1, 5)] public required int RoundsToWin { get; init; }

    /// <summary>Share of the crew kept back that is enough to cover a retreat.</summary>
    [Limits(0, 1)] public required double CoverNeeded { get; init; }

    /// <summary>Share of the prize kept when they yield on terms.</summary>
    [Limits(0, 1)] public required double PrizeOnTerms { get; init; }
}

public enum BoardingEnd
{
    /// <summary>They gave up when asked, before any fighting.</summary>
    Yielded,
    Captured,
    CapturedOnTerms,
    Withdrew,

    /// <summary>Beaten, but the men held back brought the rest home.</summary>
    ThrownBack,

    /// <summary>Beaten with nobody left to cover the retreat.</summary>
    ShipLost,
}

public sealed record BoardingResult(BoardingEnd End, int YourLosses, int TheirLosses, int Prize, IReadOnlyList<string> Story)
{
    public bool Won => End is BoardingEnd.Yielded or BoardingEnd.Captured or BoardingEnd.CapturedOnTerms;
}

/// <summary>
/// Taking a ship by hand: choose an approach, commit men, then press on, offer terms or withdraw.
/// </summary>
public sealed class Boarding : IScene<BoardingResult>
{
    private enum Approach { Broadside, Bow, Surprise }

    private readonly BoardingSituation situation;
    private readonly BoardingTuning tuning;
    private readonly SimRandom random;
    private readonly List<string> story = [];
    private Approach approach;
    private bool demanded, offered, suspected, reserveSent, approachPicked;
    private double theirResolve = 1;
    private bool exchangeUsed;
    private bool TheirLineHolds => RoundsLost >= RoundsWon;
    private string Counts => $"{Across} across, {Reserve} held back, {TheirMen} defending.";
    private int lossesYours, lossesTheirs;

    public Boarding(BoardingSituation situation, BoardingTuning tuning, ulong seed)
    {
        (this.situation, this.tuning) = (situation, tuning);
        random = new SimRandom(seed);
        Reserve = situation.Yours.Crew;
        TheirMen = situation.Theirs.Crew;
        Now = ChooseApproach(situation.Story);
    }

    public string Title => situation.Name;
    public SceneStep? Now { get; private set; }
    public BoardingResult? Result { get; private set; }

    /// <summary>Your men on her deck, your men still aboard, and hers.</summary>
    public int Across { get; private set; }
    public int Reserve { get; private set; }
    public int TheirMen { get; private set; }
    public int RoundsWon { get; private set; }
    public int RoundsLost { get; private set; }
    public int StartingYours => situation.Yours.Crew;
    public int StartingTheirs => situation.Theirs.Crew;
    public int YourLosses => lossesYours;
    public int TheirLosses => lossesTheirs;
    public int RoundsToWin => tuning.RoundsToWin;
    public int CoverRequired => (int)Math.Ceiling(situation.Yours.Crew * tuning.CoverNeeded - 1e-9);
    public bool IsCovered => Covered;
    public BoardingPreparation Preparation => situation.Preparation;
    public double TheirResolve => theirResolve;
    public string? Venue => situation.Venue;
    public string? HullClass => situation.HullClass;
    public string? Light => situation.Light;
    public string? ChosenApproach => approachPicked ? approach.ToString() : null;
    public bool ExchangeUsed => exchangeUsed;
    public bool TermsOffered => offered;

    public void Choose(string choice)
    {
        var picked = Now?.Choices.FirstOrDefault(c => c.Key == choice)
            ?? throw new ArgumentException($"'{choice}' is not one of the choices now");
        if (picked.Closed is not null) throw new ArgumentException($"'{choice}' can't be chosen: {picked.Closed}");

        switch (choice)
        {
            case "demand": Demand(); break;
            case "sheer": Finish(BoardingEnd.Withdrew, "Your men lean on the sweeps, and the gap opens again."); break;
            case "broadside": Pick(Approach.Broadside); break;
            case "bow": Pick(Approach.Bow); break;
            case "surprise": Pick(Approach.Surprise); break;
            case "third": Rush(1 / 3.0); break;
            case "most": Rush(2 / 3.0); break;
            case "all": Rush(1); break;
            case "exchange": ReadTheirLine(); break;
            case "brace": MeetTheLine(brace: true); break;
            case "rush-gap": MeetTheLine(brace: false); break;
            case "back-rail": Now = Respond(); break;
            case "press": Fight(); break;
            case "reserve": SendReserve(); break;
            case "terms": OfferTerms(); break;
            case "withdraw": Withdraw(); break;
        }
    }

    // Step 1: approach

    private SceneStep ChooseApproach(string text)
    {
        var broadside = FirstRush(Approach.Broadside, situation.Yours.Crew);
        var bow = FirstRush(Approach.Bow, situation.Yours.Crew);
        var surprise = FirstRush(Approach.Surprise, situation.Yours.Crew);
        var ruleNote = $" Orders resolve the boarding in rounds: win {tuning.RoundsToWin} rounds or clear her deck to take her. Waiting at a choice never drains crew.";
        var fullStory = text.EndsWith(ruleNote, StringComparison.Ordinal) ? text : text + ruleNote;
        List<SceneChoice> choices =
        [
            new("broadside", "Broadside to broadside", $"Most men cross at once (frontage {tuning.Broadside.Room:0}, ×{tuning.Broadside.FirstRush:0.0#}), under fire from every gun.", broadside.Chance, broadside.Workings),
            new("bow", "Over the bow", $"Out of reach of their guns, but only {tuning.Bow.Room:0} fit at the front (×{tuning.Bow.FirstRush:0.0#}).", bow.Chance, bow.Workings),
            new("surprise", "By surprise", $"Great advantage (frontage {tuning.Surprise.Room:0}, ×{tuning.Surprise.FirstRush:0.0#}), unless suspected (falls to ×{tuning.SuspectedRush:0.0#}).", surprise.Chance, surprise.Workings,
                demanded ? "They know who you are now." : situation.Hidden ? null : "They can see you plainly."),
            new("demand", "Demand surrender", $"Costs nothing if they yield (100% prize). If refused, they prepare (resolve ×{tuning.Prepared:0.0#}).", YieldChance, YieldWorkings,
                demanded ? "They have already refused." : null),
        ];
        if (situation.CanSheerOff) choices.Add(new("sheer", "Sheer off", "Push clear and go back to the guns. Nobody is lost."));
        return new SceneStep("How do you go in?", fullStory, choices);
    }

    /// <summary>They weigh up all your men, and your name, against their own.</summary>
    private double YieldRatio => Strength(situation.Yours, situation.Yours.Crew) / TheirStrength * (0.1 + 0.9 * situation.Fear);
    private double YieldChance => Odds.FromRatio(YieldRatio);
    private string YieldWorkings => $"Your strength is {Strength(situation.Yours, situation.Yours.Crew) / TheirStrength:0.0} times theirs. Your reputation makes that feel like {YieldRatio:0.0}.";

    private void Demand()
    {
        demanded = true;
        if (random.Chance(YieldChance))
        {
            Finish(BoardingEnd.Yielded, "They look at your crew, then at each other, and haul down their colours.");
            return;
        }

        theirResolve *= tuning.Prepared;
        Now = ChooseApproach("Their captain shouts back a refusal, and men run to block the rails with chests and hammocks.");
    }

    private void Pick(Approach picked)
    {
        approach = picked;
        approachPicked = true;
        SceneChoice Commit(string key, string label, string detail, double share)
        {
            var men = Share(share);
            var held = situation.Yours.Crew - men;
            var (chance, workings) = FirstRush(approach, men);
            var coverText = held >= CoverRequired
                ? $"{men} across, {held} in reserve — covers a retreat (≥{CoverRequired} needed)."
                : $"{men} across, {held} in reserve — below {CoverRequired} needed for a covered retreat.";
            return new SceneChoice(key, $"{label} ({men} men)", $"{detail} {coverText}", chance, workings);
        }

        Now = new SceneStep("How many men?", approach switch
            {
                Approach.Broadside => "The hulls grind together from end to end, and the grapples bite.",
                Approach.Bow => "You cross her bow and lash your side to it. Her guns point at empty water.",
                _ => "You drift closer. Nobody has raised the alarm yet.",
            },
            [
                Commit("third", "A third", "Plenty left to cover a retreat.", 1 / 3.0),
                Commit("most", "Two thirds", "A strong rush, with hands left to bring them home.", 2 / 3.0),
                Commit("all", "Everyone", "Nobody left aboard if it goes wrong.", 1),
            ]);
    }

    // Step 2: commit

    private int Share(double share) => Math.Clamp((int)Math.Round(situation.Yours.Crew * share), 1, situation.Yours.Crew);

    private ApproachTuning Shape(Approach of) => of switch
    {
        Approach.Broadside => tuning.Broadside,
        Approach.Bow => tuning.Bow,
        _ => tuning.Surprise,
    };

    private double Effective(double men, double room) => Math.Min(men, room) + Math.Max(0, men - room) * tuning.BehindTheFront;

    private static double Strength(BoardingSide side, double men) => men * side.Morale * side.Officers * side.Condition;

    private double TheirStrength => Math.Max(0.5, Strength(situation.Theirs, TheirMen) * theirResolve);

    private double RushRatio(Approach by, double men, bool seen)
    {
        var shape = Shape(by);
        var rush = by == Approach.Surprise && seen ? tuning.SuspectedRush : shape.FirstRush;
        var (yours, theirs) = AfterGuns(by, men, TheirMen);
        return Strength(situation.Yours, Effective(yours, shape.Room)) * rush / Math.Max(0.5, Strength(situation.Theirs, theirs) * theirResolve);
    }

    private (double Yours, double Theirs) AfterGuns(Approach by, double yours, double theirs)
    {
        var fire = Shape(by).UnderGuns * tuning.MenPerGun;
        return (Math.Max(1, yours - Math.Min(yours * 0.4, situation.Theirs.Guns * fire)), Math.Max(1, theirs - Math.Min(theirs * 0.4, situation.Yours.Guns * fire)));
    }

    private (double Chance, string Workings) FirstRush(Approach by, int men)
    {
        var good = RushRatio(by, men, seen: false);
        var chance = Odds.FromRatio(good);
        var shape = Shape(by);
        var text = $"{men} men, room for {shape.Room:0}. Morale ×{situation.Yours.Morale:0.0#}, officers ×{situation.Yours.Officers:0.0#}, approach ×{shape.FirstRush:0.0#}. "
            + $"That is {good:0.0} times their strength.";
        if (by != Approach.Surprise) return (chance, text);
        var bad = RushRatio(by, men, seen: true);
        return (chance * (1 - situation.Suspicion) + Odds.FromRatio(bad) * situation.Suspicion,
            $"{text} If suspected ({situation.Suspicion:P0}), approach falls to ×{tuning.SuspectedRush:0.0#} ({bad:0.0} times theirs).");
    }

    private void Rush(double share)
    {
        Across = Share(share);
        Reserve = situation.Yours.Crew - Across;
        if (approach == Approach.Surprise)
        {
            suspected = random.Chance(situation.Suspicion);
            story.Add(suspected ? "A lookout cries the alarm before you touch." : "You are over the rail before they know you.");
        }

        var ratio = RushRatio(approach, Across, suspected);
        var (yours, theirs) = AfterGuns(approach, Across, TheirMen);
        if (Across - (int)Math.Round(yours) + TheirMen - (int)Math.Round(theirs) is var fell and > 0)
            story.Add($"Both broadsides fire into the crowd, and {fell} men fall before a blade is drawn.");
        Lose(yours: Across - (int)Math.Round(yours), theirs: TheirMen - (int)Math.Round(theirs));
        Round(ratio, theirLosses: approach == Approach.Surprise && !suspected ? 1.6 : 1);
    }

    // Step 3: respond

    /// <summary>Your strength as a multiple of theirs once the first rush is over and everyone is on deck.</summary>
    public double Ratio => Strength(situation.Yours, Across) / TheirStrength;

    private void Fight()
    {
        story.Clear();
        Round(Ratio);
    }

    private void ReadTheirLine()
    {
        var cue = TheirLineHolds ? "Their front rank lowers its shoulders and drives toward the rail."
            : "Their lead hands fall away from the rail. A narrow gap opens before the rear can fill it.";
        var braceDetail = situation.Preparation == BoardingPreparation.Guarded
            ? "Prepared (Guarded): a right read grants ×1.42 strength and cuts defender resolve ×0.9; a misread drops to ×0.83."
            : "Unprepared (Quick set): a right read still grants ×1.25 strength; a misread drops to ×0.83.";
        var rushDetail = situation.Preparation == BoardingPreparation.Quick
            ? "Prepared (Quick): a right read grants ×1.42 strength to force the opening; a misread drops to ×0.83."
            : "Unprepared (Guarded set): a right read still grants ×1.25 strength; a misread drops to ×0.83.";
        Now = new SceneStep("At the rail", $"{Counts} {cue}",
        [
            new("brace", "Brace at the rail", braceDetail),
            new("rush-gap", "Rush the gap", rushDetail),
            new("back-rail", "Keep to the company’s orders", "Return to the decision without spending your one-time rail exchange.")
        ]);
    }

    private void MeetTheLine(bool brace)
    {
        exchangeUsed = true;
        var read = brace == TheirLineHolds;
        var prepared = situation.Preparation == (brace ? BoardingPreparation.Guarded : BoardingPreparation.Quick);
        var factor = read ? prepared ? 1.42 : 1.25 : .83;
        story.Clear();
        story.Add(read
            ? brace ? "You meet the rush with feet planted." : "You take the gap before they can close it."
            : brace ? "They use your hesitation to close the open gap." : "You run into a line that is already moving.");
        if (read && prepared) story.Add("Your prepared boarding party is ready for the signal.");
        if (brace && prepared && read)
        {
            // The guarding party absorbs the first push without exposing its rear rank.
            theirResolve *= .9;
        }
        Round(Ratio * factor);
    }

    private void SendReserve()
    {
        story.Clear();
        var beforeAcross = Across;
        var sent = Reserve;
        reserveSent = true;
        (Across, Reserve) = (Across + Reserve, 0);
        story.Add($"All {sent} hands in reserve swing across ({beforeAcross} → {Across} across, {sent} → 0 held back).");
        Round(Ratio);
    }

    private void Round(double ratio, double theirLosses = 1)
    {
        var won = random.Chance(Odds.FromRatio(ratio));
        double Toll(double share) => share * random.Range(0.7, 1.3);
        Lose((int)Math.Round(Across * Toll(won ? tuning.WinnerLosses : tuning.LoserLosses)),
            (int)Math.Round(TheirMen * theirLosses * Toll(won ? tuning.LoserLosses : tuning.WinnerLosses)));
        if (won) RoundsWon++;
        else RoundsLost++;

        if (RoundsWon >= tuning.RoundsToWin || TheirMen <= 0)
            Finish(BoardingEnd.Captured, "They throw down their arms. The ship is yours.");
        else if (RoundsLost >= tuning.RoundsToWin || Across <= 0) Beaten();
        else
        {
            story.Add(won ? "Your men drive them back past the mainmast." : "They hold, and push your men back to the rail.");
            Now = Respond();
        }
    }

    private bool Covered => Reserve >= CoverRequired;

    private SceneStep Respond()
    {
        string Compare(double men) => $"{men:0} men against {TheirMen}, which comes to {Strength(situation.Yours, men) / TheirStrength:0.0} times their strength.";
        var press = Odds.FromRatio(Ratio);
        var reserve = Odds.FromRatio(Strength(situation.Yours, Across + Reserve) / TheirStrength);
        var termsPrize = (int)Math.Round(100 * tuning.PrizeOnTerms);
        var refusalResolve = 1 + (tuning.Prepared - 1) / 2;
        var stateWords = RoundsWon > RoundsLost ? "ahead (×1.6)" : RoundsWon == RoundsLost ? "tied (×1.0)" : "behind (×0.6)";
        List<SceneChoice> choices = [new("press", "Press on", $"One more push with {Across} men across (win {tuning.RoundsToWin} rounds or clear her deck for 100% prize).", press, Compare(Across))];
        if (Reserve > 0) choices.Add(new("reserve", $"Send in the last {Reserve}", $"Moves all {Reserve} held back onto her deck ({Across} → {Across + Reserve} across, {Reserve} → 0 reserve). Nobody covers a retreat.", reserve, Compare(Across + Reserve)));
        choices.Add(new("terms", "Offer terms", $"One-time offer: {termsPrize}% prize vs 100% full capture, sparing further losses. Refusal raises defender resolve ×{refusalResolve:0.0#}.", TermsChance,
            $"Round state {stateWords}, trust factor ×{0.4 + 0.9 * situation.Trust:0.00} (word {(situation.Trust > 0.65 ? "known to be good" : situation.Trust > 0.35 ? "little known" : "worth little")}). Refusal raises resolve ×{refusalResolve:0.0#}.",
            offered ? "They have already refused." : null));
        if (!exchangeUsed && situation.Preparation != BoardingPreparation.Standard)
        {
            var prepNote = situation.Preparation == BoardingPreparation.Quick
                ? "Prepared: Quick (×1.42 on a right rush vs ×1.25 unprepared; ×0.83 misread). Offered once."
                : "Prepared: Guarded (×1.42 and defender resolve ×0.9 on a right brace vs ×1.25 unprepared; ×0.83 misread). Offered once.";
            choices.Add(new("exchange", "Read their line at the rail", prepNote));
        }
        choices.Add(new("withdraw", "Withdraw",
            Covered
                ? $"Covered ({Reserve} held back, ≥{CoverRequired} needed / {tuning.CoverNeeded:P0} of {StartingYours}): guaranteed break-away."
                : $"Uncovered ({Reserve} held back, {CoverRequired} needed / {tuning.CoverNeeded:P0} of {StartingYours}): risks {tuning.LoserLosses:P0} losses across on escape, or ship loss if caught.",
            RetreatChance,
            Covered
                ? $"Covered withdrawal ({Reserve}/{CoverRequired} reserve threshold met): 100% safe retreat."
                : $"Uncovered withdrawal ({Reserve}/{CoverRequired} reserve): 45% + 50% × round odds ({Odds.FromRatio(Ratio):P0})."));
        return new SceneStep(RoundsWon > RoundsLost ? "You have the upper hand" : RoundsWon == RoundsLost ? "It hangs in the balance" : "It is going badly", $"{Counts} {string.Join(" ", story)}", choices);
    }

    private double TermsChance => Odds.FromRatio(Ratio * (0.4 + 0.9 * situation.Trust) * (RoundsWon > RoundsLost ? 1.6 : RoundsWon == RoundsLost ? 1 : 0.6));

    private void OfferTerms()
    {
        offered = true;
        story.Clear();
        if (random.Chance(TermsChance))
        {
            Finish(BoardingEnd.CapturedOnTerms, "Their captain hands over his sword and asks you to keep your word.");
            return;
        }

        var factor = 1 + (tuning.Prepared - 1) / 2;
        theirResolve *= factor;
        story.Add($"They laugh at the offer, catch their breath, and stiffen their line (defender resolve ×{factor:0.0#}).");
        Now = Respond();
    }

    private double RetreatChance => Covered ? 1 : 0.45 + 0.5 * Odds.FromRatio(Ratio);

    private void Withdraw()
    {
        if (!random.Chance(RetreatChance))
        {
            Finish(BoardingEnd.ShipLost, "They follow your men back over the rail. There is nobody left to stop them.");
            return;
        }

        if (!Covered) Lose((int)Math.Round(Across * tuning.LoserLosses), 0);
        Finish(BoardingEnd.Withdrew, "You cut the grapples and drift clear.");
    }

    private void Beaten()
    {
        if (Covered) Finish(BoardingEnd.ThrownBack, "Your men are thrown back, but those you kept aboard hold the rail and cut you free.");
        else Finish(BoardingEnd.ShipLost, reserveSent ? "You sent everyone, and they broke. Now your own deck is theirs." : "Your men break, and with too few left aboard, your own deck is theirs.");
    }

    private void Lose(int yours, int theirs)
    {
        yours = Math.Clamp(yours, 0, Across);
        theirs = Math.Clamp(theirs, 0, TheirMen);
        (Across, TheirMen) = (Across - yours, TheirMen - theirs);
        (lossesYours, lossesTheirs) = (lossesYours + yours, lossesTheirs + theirs);
    }

    private void Finish(BoardingEnd end, string line)
    {
        story.Add(line);
        story.Add($"You lost {lossesYours} hands. They lost {lossesTheirs}.");
        Now = null;
        var prize = end switch
        {
            BoardingEnd.Yielded or BoardingEnd.Captured => 100,
            BoardingEnd.CapturedOnTerms => (int)Math.Round(100 * tuning.PrizeOnTerms),
            _ => 0,
        };
        Result = new BoardingResult(end, lossesYours, lossesTheirs, prize, [.. story]);
    }
}

/// <summary>The contents of game/data/boardings.json.</summary>
public sealed record BoardingData
{
    public required BoardingTuning Tuning { get; init; }
    public required BoardingSituation[] Situations { get; init; }
}
