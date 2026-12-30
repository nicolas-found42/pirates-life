namespace OnTheAccount.Sim;

public enum FaceOffTemperament { Proud, Cautious, Desperate, Calculating, Vain }
public enum FaceOffApproach { Strike, Bluff, Bargain }
public enum FaceOffEnd { Capture, Death, Deal, Escape, Expose, Blackmail, Settle, Release }
public enum FaceOffEdge { Weak, Even, Strong }

public sealed record FaceOffSituation(
    string Opponent,
    FaceOffTemperament Temperament,
    bool Known,
    double Advantage,
    FaceOffApproach? LastApproach = null,
    int Repetitions = 0,
    string? NoDeal = null,
    bool Subscriber = false,
    bool Proof = false,
    bool LastChance = false,
    double BluffBonus = 0,
    double DifficultyPressure = 0,
    int SwordTier = 0,
    int PistolTier = 0,
    int ArmorTier = 0,
    int JacketTier = 0,
    bool Practice = false);

public sealed record FaceOffResult(
    FaceOffEnd End,
    int Won,
    int Lost,
    bool Wounded,
    FaceOffApproach LastApproach,
    int Repetitions);

/// <summary>The last contest with a named captain or villain. The first side to win two exchanges decides its end.</summary>
public sealed class FaceOff : IScene<FaceOffResult>
{
    private static readonly FaceOffApproach[] Approaches = Enum.GetValues<FaceOffApproach>();
    private readonly FaceOffSituation situation;
    private readonly SimRandom random;
    private FaceOffApproach? last;
    private int repetitions;
    private bool wounded;
    private readonly SimRandom protection;

    public FaceOff(FaceOffSituation situation, ulong seed)
    {
        this.situation = situation;
        random = new SimRandom(seed);
        protection = new SimRandom(seed ^ 0x94D049BB133111EBUL);
        (last, repetitions) = (situation.LastApproach, situation.Repetitions);
        var face = situation.Known ? $"You know how {situation.Opponent} thinks: {situation.Temperament.ToString().ToLowerInvariant()}." : "You have no sure reading of your opponent yet.";
        var opening = situation.Practice
            ? $"{situation.Opponent} salutes with a blunted blade and takes guard."
            : situation.Subscriber
            ? $"{situation.Opponent} reaches for the accounts. {(situation.LastChance ? "This is your last chance." : "If they escape, you have one more chance.")}"
            : $"{situation.Opponent} stands their ground while the fighting falls quiet.";
        Now = Exchange($"{opening} {face}");
    }

    public bool Practice => situation.Practice;
    public string Title => situation.Practice ? $"Practice bout · {situation.Opponent}" : $"Face-off with {situation.Opponent}";
    public string Opponent => situation.Opponent;
    public FaceOffTemperament Temperament => situation.Temperament;
    public bool Known => situation.Known;
    public double Advantage => situation.Advantage;
    public double DifficultyPressure => situation.DifficultyPressure;
    public int SwordTier => situation.SwordTier;
    public int PistolTier => situation.PistolTier;
    public int ArmorTier => situation.ArmorTier;
    public int JacketTier => situation.JacketTier;
    public FaceOffApproach? LastApproach => last;
    public int Repetitions => repetitions;
    public bool Wounded => wounded;
    public SceneStep? Now { get; private set; }
    public FaceOffResult? Result { get; private set; }
    public int Won { get; private set; }
    public int Lost { get; private set; }

    public static FaceOffEdge Edge(FaceOffTemperament temper, FaceOffApproach approach) => (temper, approach) switch
    {
        (FaceOffTemperament.Proud, FaceOffApproach.Bluff) or
        (FaceOffTemperament.Cautious or FaceOffTemperament.Desperate, FaceOffApproach.Bargain) or
        (FaceOffTemperament.Calculating, FaceOffApproach.Strike) or
        (FaceOffTemperament.Vain, FaceOffApproach.Bluff) => FaceOffEdge.Strong,
        (FaceOffTemperament.Proud, FaceOffApproach.Bargain) or
        (FaceOffTemperament.Cautious or FaceOffTemperament.Vain, FaceOffApproach.Strike) or
        (FaceOffTemperament.Desperate or FaceOffTemperament.Calculating, FaceOffApproach.Bluff) => FaceOffEdge.Weak,
        _ => FaceOffEdge.Even,
    };

    private double RepetitionCost(FaceOffApproach approach) => approach == last ? Math.Min(.3, .13 * repetitions) : 0;

    private bool Proven(FaceOffApproach approach)
    {
        if (!situation.Subscriber || !situation.Proof) return false;
        var edge = Edge(situation.Temperament, approach);
        if (Won + Lost == 0) return edge == FaceOffEdge.Strong;
        return situation.LastChance && Won == 1 && Lost == 0 && last is { } first &&
            Edge(situation.Temperament, first) == FaceOffEdge.Strong && edge == FaceOffEdge.Even;
    }

    private double RawChance(FaceOffApproach approach)
    {
        var edge = Edge(situation.Temperament, approach) switch { FaceOffEdge.Weak => .31, FaceOffEdge.Strong => .73, _ => .52 };
        return edge + Math.Clamp(situation.Advantage, -.19, .19) - RepetitionCost(approach)
            + BluffBonus(approach) + Sword(approach) + Pistol(approach) + Jacket(approach) - situation.DifficultyPressure;
    }

    private double Chance(FaceOffApproach approach) => Proven(approach) ? 1 : Math.Clamp(RawChance(approach), .07, .95);

    private bool FirstExchange => Won + Lost == 0;
    private double Sword(FaceOffApproach approach) => approach == FaceOffApproach.Strike ? .05 * situation.SwordTier : 0;
    private double Pistol(FaceOffApproach approach) => FirstExchange && approach == FaceOffApproach.Strike ? .07 * situation.PistolTier : 0;
    private double Jacket(FaceOffApproach approach) => !FirstExchange && last != approach && approach == FaceOffApproach.Strike
        ? .04 * situation.JacketTier : 0;

    private double BluffBonus(FaceOffApproach approach) => approach == FaceOffApproach.Bluff ? situation.BluffBonus : 0;

    private SceneStep Exchange(string story)
    {
        var choices = Approaches.Select(approach =>
        {
            var (label, detail) = approach switch
            {
                FaceOffApproach.Strike => ("Strike", situation.Practice
                    ? "Close the distance with blunted steel. No real injury in practice."
                    : "Close the distance before they can move. You risk taking a wound if you miss."),
                FaceOffApproach.Bluff => ("Bluff", "Let them think you have men or a weapon they cannot see."),
                _ => ("Bargain", "Offer a way out and see what they give up to take it."),
            };
            if (Sword(approach) > 0) detail += $" Blade +{Sword(approach):0%}.";
            if (Pistol(approach) > 0) detail += $" Personal pistol +{Pistol(approach):0%} for this opening only.";
            if (Jacket(approach) > 0) detail += $" Jacket +{Jacket(approach):0%} for changing approach.";
            if (approach == FaceOffApproach.Strike && situation.ArmorTier > 0 && !situation.Practice)
                detail += $" Armor has a {situation.ArmorTier * 25}% chance to prevent a wound on a lost Strike.";
            if (situation.Known)
                detail += Edge(situation.Temperament, approach) switch
                {
                    FaceOffEdge.Strong => " The accounts you heard point to this opening.",
                    FaceOffEdge.Weak => " The accounts you heard warn against this approach.",
                    _ => "",
                };
            var repeat = RepetitionCost(approach);
            if (Proven(approach))
                return new SceneChoice(approach.ToString().ToLowerInvariant(), label, "Your corroborating witness makes this certain.", 1, "Sworn proof overrides repetition.");
            if (repeat > 0) detail += " They are watching for that move now.";
            var workings = situation.Known ? $"{situation.Temperament} · {Edge(situation.Temperament, approach).ToString().ToLowerInvariant()} approach · position {situation.Advantage:+0%;-0%;0%} · repetition −{repeat:0%}." : null;
            if (workings is not null && BluffBonus(approach) > 0) workings += $" Cunning +{BluffBonus(approach):0%}.";
            if (workings is not null && Sword(approach) > 0) workings += $" Blade +{Sword(approach):0%}.";
            if (workings is not null && Pistol(approach) > 0) workings += $" Pistol +{Pistol(approach):0%} (opening only).";
            if (workings is not null && Jacket(approach) > 0) workings += $" Jacket +{Jacket(approach):0%} (switch).";
            if (workings is not null && situation.DifficultyPressure != 0) workings += $" Difficulty {-situation.DifficultyPressure:+0%;-0%;0%}.";
            if (workings is not null)
            {
                var raw = RawChance(approach);
                if (raw < .07 || raw > .95) workings += " Clamped to 7%–95%.";
            }
            return new SceneChoice(approach.ToString().ToLowerInvariant(), label, detail, situation.Known ? Chance(approach) : null, workings);
        }).ToArray();
        return new SceneStep($"Exchange {Won + Lost + 1} · {Won} to {Lost}", story, choices);
    }

    public void Choose(string choice)
    {
        var picked = Now?.Choices.FirstOrDefault(c => c.Key == choice) ?? throw new ArgumentException($"'{choice}' is not one of the choices now");
        if (picked.Closed is not null) throw new ArgumentException($"'{choice}' can't be chosen: {picked.Closed}");

        if (Won == 2)
        {
            Finish(choice switch
            {
                "capture" => FaceOffEnd.Capture,
                "death" => FaceOffEnd.Death,
                "deal" => FaceOffEnd.Deal,
                "release" => FaceOffEnd.Release,
                "expose" => FaceOffEnd.Expose,
                "blackmail" => FaceOffEnd.Blackmail,
                "settle" => FaceOffEnd.Settle,
                _ => throw new ArgumentException($"'{choice}' is not an ending"),
            });
            return;
        }

        var approach = Enum.Parse<FaceOffApproach>(choice, ignoreCase: true);
        var won = random.Chance(Chance(approach));
        repetitions = approach == last ? Math.Min(3, repetitions + 1) : 1;
        last = approach;
        var warded = false;
        if (won) Won++;
        else
        {
            Lost++;
            if (approach == FaceOffApproach.Strike && !situation.Practice)
            {
                warded = situation.ArmorTier > 0 && protection.Chance(.25 * situation.ArmorTier);
                wounded |= !warded;
            }
        }

        if (Lost == 2)
        {
            Finish(FaceOffEnd.Escape);
            return;
        }
        if (Won == 2 && situation.Practice)
        {
            Finish(FaceOffEnd.Release);
            return;
        }

        var line = (approach, won) switch
        {
            (FaceOffApproach.Strike, true) => "Your blade knocks theirs aside and drives them back.",
            (FaceOffApproach.Strike, false) when situation.Practice => "They turn your blade and tap your guard with the blunted point.",
            (FaceOffApproach.Strike, false) when warded => "They turn your blade, but your armor takes the blow.",
            (FaceOffApproach.Strike, false) => "They turn your blade and draw blood.",
            (FaceOffApproach.Bluff, true) => "They look for the danger behind them and give ground.",
            (FaceOffApproach.Bluff, false) => "They call your bluff and step in.",
            (FaceOffApproach.Bargain, true) => "They listen long enough for you to take the better position.",
            _ => "They refuse your terms and take another step forward.",
        };
        if (Won < 2) Now = Exchange(line);
        else if (situation.Subscriber)
            Now = new SceneStep("A page of the account", $"{line} You have the signed page. What will you do with {situation.Opponent}?",
            [
                new("expose", "Expose the fraud", "Publish a copy. Your Word improves and a witness will support a pardon."),
                new("blackmail", "Demand a share", "Take 400 pesos and the names of the agents. Your Word suffers."),
                new("settle", "Settle it yourself", "End their life. You gain Fear and lose Word."),
            ]);
        else Now = new SceneStep("Their guard is down", $"{line} This is your chance to decide what happens next.",
        [
            new("capture", "Take them alive", "Take their ship as a prize and keep the captain under guard."),
            new("death", "Finish the fight", "The captain dies. Their ship is still yours to deal with."),
            new("deal", "Let them sail on your terms", "Leave their ship and cargo alone in exchange for goodwill.", Closed: situation.NoDeal),
            new("release", "Let them sail without terms", "Spare the captain, ship and cargo. No prize, pact or standing change; they keep clear for 7 days."),
        ]);
    }

    private void Finish(FaceOffEnd end)
    {
        Result = new FaceOffResult(end, Won, Lost, wounded, last!.Value, repetitions);
        Now = null;
    }
}
