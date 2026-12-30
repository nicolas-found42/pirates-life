namespace OnTheAccount.Sim;

public enum DanceStep { Forward, Back, Left, Right, CircleLeft, CircleRight }

public enum StepVerdict { Flourish, Correct, Miss }

public sealed record DanceCueTrack(string Name, int Meter, double BeatSeconds);

public sealed record DanceStepResult(
    int StepIndex,
    int PatternIndex,
    DanceStep Expected,
    DanceStep? Entered,
    StepVerdict Verdict,
    int Delta,
    int ScoreAfter,
    int StreakAfter,
    int PhaseUnits,
    string Feedback);

/// <summary>
/// Optional deterministic timed reception step rehearsal. Keeps a single authoritative
/// beat clock and original cue tracks so visual indicators, input boundaries, flourish
/// windows, streak bonuses and mistake penalties work identically with audio muted.
/// </summary>
public sealed class DanceRehearsal
{
    public const string ModeName = "Timed steps";
    public const int PassingThreshold = 50;
    public const int PerfectThreshold = 250;
    public const int StepsPerPattern = 8;
    public const int DefaultPatternCount = 3;
    public const int BeatUnits = 1000;

    public static readonly DanceCueTrack[] ThreeBeatTracks =
    [
        new("Harbour Minuet I", 3, 0.96),
        new("Harbour Minuet II", 3, 0.90),
        new("Harbour Minuet III", 3, 0.84),
        new("Harbour Minuet IV", 3, 0.78),
        new("Harbour Minuet V", 3, 0.72),
        new("Harbour Minuet VI", 3, 0.67),
        new("Harbour Minuet VII", 3, 0.62),
    ];

    public static readonly DanceCueTrack[] FourBeatTracks =
    [
        new("Quayside Gavotte I", 4, 0.90),
        new("Quayside Gavotte II", 4, 0.82),
        new("Quayside Gavotte III", 4, 0.74),
        new("Quayside Gavotte IV", 4, 0.66),
        new("Quayside Gavotte V", 4, 0.58),
    ];

    /// <summary>Twelve 8-step patterns scaling from forward/back and lateral footwork into mixed circling sequences.</summary>
    public static readonly DanceStep[][] PatternTable =
    [
        [DanceStep.Forward, DanceStep.Back, DanceStep.Forward, DanceStep.Back, DanceStep.Left, DanceStep.Right, DanceStep.Forward, DanceStep.Back],
        [DanceStep.Forward, DanceStep.Left, DanceStep.Back, DanceStep.Right, DanceStep.Forward, DanceStep.Left, DanceStep.Back, DanceStep.Right],
        [DanceStep.Left, DanceStep.Right, DanceStep.Forward, DanceStep.Back, DanceStep.Right, DanceStep.Left, DanceStep.Forward, DanceStep.Back],
        [DanceStep.Forward, DanceStep.Forward, DanceStep.Left, DanceStep.Back, DanceStep.Back, DanceStep.Right, DanceStep.Forward, DanceStep.Back],
        [DanceStep.Forward, DanceStep.CircleLeft, DanceStep.Back, DanceStep.Right, DanceStep.Forward, DanceStep.CircleRight, DanceStep.Back, DanceStep.Left],
        [DanceStep.Left, DanceStep.CircleLeft, DanceStep.Forward, DanceStep.Right, DanceStep.CircleRight, DanceStep.Back, DanceStep.Left, DanceStep.Forward],
        [DanceStep.Forward, DanceStep.Right, DanceStep.CircleRight, DanceStep.Back, DanceStep.Left, DanceStep.CircleLeft, DanceStep.Forward, DanceStep.Back],
        [DanceStep.CircleLeft, DanceStep.Forward, DanceStep.Left, DanceStep.CircleRight, DanceStep.Back, DanceStep.Right, DanceStep.Forward, DanceStep.CircleLeft],
        [DanceStep.Forward, DanceStep.CircleRight, DanceStep.Left, DanceStep.Back, DanceStep.CircleLeft, DanceStep.Right, DanceStep.CircleRight, DanceStep.Forward],
        [DanceStep.CircleRight, DanceStep.Left, DanceStep.Forward, DanceStep.CircleLeft, DanceStep.Right, DanceStep.Back, DanceStep.CircleLeft, DanceStep.CircleRight],
        [DanceStep.Right, DanceStep.CircleLeft, DanceStep.Back, DanceStep.CircleRight, DanceStep.Forward, DanceStep.Left, DanceStep.CircleRight, DanceStep.Back],
        [DanceStep.CircleLeft, DanceStep.Right, DanceStep.CircleRight, DanceStep.Forward, DanceStep.Left, DanceStep.CircleLeft, DanceStep.Back, DanceStep.CircleRight],
    ];

    private readonly List<DanceStepResult> history = [];
    private bool scoredOnBeat;
    private int inputsOnBeat;
    private DanceStep? pendingMismatch;
    private bool helpManuallyHidden;

    public Difficulty Difficulty { get; }
    public int DifficultyLevel => (int)Difficulty;
    public ulong Seed { get; }
    public int Meter { get; }
    public DanceCueTrack Track { get; }
    public int[] PatternIndices { get; }
    public DanceStep[] Steps { get; }
    public double[] CueOffsets { get; }

    public double Elapsed { get; private set; }
    public int CurrentStep { get; private set; }
    internal bool Recorded { get; set; }
    public bool Finished => CurrentStep >= Steps.Length;
    public int Score { get; private set; }
    public int Streak { get; private set; }
    public int BestStreak { get; private set; }
    public int Flourishes { get; private set; }
    public int OrdinarySteps { get; private set; }
    public int Misses { get; private set; }
    public int LastDelta { get; private set; }
    public string LastFeedback { get; private set; }
    public bool FirstPlay { get; }
    public bool HelpVisible { get; private set; }
    public bool HelpPinned { get; private set; }
    public RehearsalGrade Grade => GradeForScore(Score);
    public IReadOnlyList<DanceStepResult> History => history;

    public int CurrentPatternSlot => Math.Min(PatternIndices.Length - 1, CurrentStep / StepsPerPattern);
    public int CurrentPatternIndex => PatternIndices[CurrentPatternSlot];
    public DanceStep CurrentExpectedStep => Finished ? Steps[^1] : Steps[CurrentStep];
    public double CurrentWindowStart => Finished ? CueOffsets[^1] : CueOffsets[CurrentStep];
    public double CurrentWindowEnd => Finished ? CueOffsets[^1] : CueOffsets[CurrentStep + 1];
    public double CurrentBeatDuration => Finished ? Track.BeatSeconds : CurrentWindowEnd - CurrentWindowStart;
    public double TimeToNextBeat => Finished ? 0 : Math.Max(0, CurrentWindowEnd - Elapsed);
    public bool BeatScored => scoredOnBeat;

    public double BeatProgress => Finished
        ? 1.0
        : Math.Clamp((Elapsed - CurrentWindowStart) / CurrentBeatDuration, 0.0, 1.0);

    public int CurrentPhaseUnits => (int)Math.Floor(BeatProgress * BeatUnits);

    public bool InFlourishWindow => !Finished && !scoredOnBeat && inputsOnBeat < 2 &&
        IsFlourishPhase(DifficultyLevel, CurrentPhaseUnits);

    public DanceRehearsal(
        Difficulty difficulty,
        ulong seed,
        bool firstPlay = true,
        int? meterOverride = null,
        int patternCount = DefaultPatternCount)
    {
        if (!Enum.IsDefined(difficulty)) throw new ArgumentOutOfRangeException(nameof(difficulty));
        if (meterOverride is not null and not (3 or 4)) throw new ArgumentOutOfRangeException(nameof(meterOverride));
        if (patternCount is < 1 or > 8) throw new ArgumentOutOfRangeException(nameof(patternCount));

        Difficulty = difficulty;
        Seed = seed;
        FirstPlay = firstPlay;

        var rng = new SimRandom(seed == 0 ? 1UL : seed);
        var meterRoll = (int)(rng.NextULong() % 10_000UL);
        Meter = meterOverride ?? MeterForResidue(DifficultyLevel, meterRoll);

        var trackRoll = (int)(rng.NextULong() % 10_000UL);
        var tracks = Meter == 4 ? FourBeatTracks : ThreeBeatTracks;
        Track = tracks[SelectTrackIndex(Meter, DifficultyLevel, trackRoll)];

        PatternIndices = new int[patternCount];
        var steps = new DanceStep[patternCount * StepsPerPattern];
        var prior = -1;
        for (var round = 0; round < patternCount; round++)
        {
            var pool = Math.Clamp(DifficultyLevel + 6 + round, 6, PatternTable.Length);
            var minIndex = pool / 3;
            var candidates = Enumerable.Range(minIndex, pool - minIndex)
                .Where(index => index != prior)
                .ToArray();
            var picked = candidates[(int)(rng.NextULong() % (ulong)candidates.Length)];
            PatternIndices[round] = picked;
            prior = picked;
            Array.Copy(PatternTable[picked], 0, steps, round * StepsPerPattern, StepsPerPattern);
        }
        Steps = steps;

        CueOffsets = new double[Steps.Length + 1];
        for (var i = 0; i <= Steps.Length; i++)
            CueOffsets[i] = Math.Round(i * Track.BeatSeconds, 6);

        HelpVisible = firstPlay || DifficultyLevel <= 1;
        HelpPinned = false;
        LastFeedback = $"Watch the beat bar ({Meter}/4 {Track.Name}) and match each directional cue.";
    }

    public static int MeterForResidue(int difficultyLevel, int roll)
    {
        var level = Math.Clamp(difficultyLevel, 0, 4);
        var mod = level + 3;
        var residue = ((roll % mod) + mod) % mod;
        return residue > 2 ? 4 : 3;
    }

    public static int SelectTrackIndex(int meter, int difficultyLevel, int roll)
    {
        var level = Math.Clamp(difficultyLevel, 0, 4);
        var offset = ((roll % 3) + 3) % 3 - 1;
        if (meter == 4)
            return Math.Clamp(offset + level / 2, 0, FourBeatTracks.Length - 1);
        return Math.Clamp(offset + level, 0, ThreeBeatTracks.Length - 1);
    }

    public static int EarlyFlourishUnits(int difficultyLevel) => 20 * (10 - Math.Clamp(difficultyLevel, 0, 4));

    public static int LateFlourishMarginUnits(int difficultyLevel) => 25 - 5 * Math.Clamp(difficultyLevel, 0, 4);

    public static bool IsFlourishPhase(int difficultyLevel, int phaseUnits) =>
        phaseUnits < EarlyFlourishUnits(difficultyLevel) ||
        phaseUnits > BeatUnits - LateFlourishMarginUnits(difficultyLevel);

    public static int MistakeDivisor(int difficultyLevel) => Math.Clamp(4 - Math.Clamp(difficultyLevel, 0, 4), 2, 4);

    public static int HelpAutoOffScore(int difficultyLevel) => 500 / (Math.Clamp(difficultyLevel, 0, 4) + 1);

    public static RehearsalGrade GradeForScore(int score) => score switch
    {
        >= PerfectThreshold => RehearsalGrade.Perfect,
        >= PassingThreshold => RehearsalGrade.Passing,
        _ => RehearsalGrade.Poor,
    };

    public static string StepLabel(DanceStep step) => step switch
    {
        DanceStep.Forward => "Step forward",
        DanceStep.Back => "Step back",
        DanceStep.Left => "Step left",
        DanceStep.Right => "Step right",
        DanceStep.CircleLeft => "Circle left",
        DanceStep.CircleRight => "Circle right",
        _ => throw new ArgumentOutOfRangeException(nameof(step)),
    };

    public static string StepHandCue(DanceStep step) => step switch
    {
        DanceStep.Forward => "Partner beckons forward",
        DanceStep.Back => "Partner steps back with palms raised",
        DanceStep.Left => "Partner gestures left across the floor",
        DanceStep.Right => "Partner gestures right across the floor",
        DanceStep.CircleLeft => "Partner sweeps left hand in a counter-turn",
        DanceStep.CircleRight => "Partner sweeps right hand in a turn",
        _ => throw new ArgumentOutOfRangeException(nameof(step)),
    };

    public static string StepKeys(DanceStep step) => step switch
    {
        DanceStep.Forward => "W / Up / Num8",
        DanceStep.Back => "S / Down / Num2",
        DanceStep.Left => "A / Left / Num4",
        DanceStep.Right => "D / Right / Num6",
        DanceStep.CircleLeft => "Q / Num7 / Num3",
        DanceStep.CircleRight => "E / Num9 / Num1",
        _ => throw new ArgumentOutOfRangeException(nameof(step)),
    };

    public void ToggleHelp()
    {
        HelpVisible = !HelpVisible;
        HelpPinned = HelpVisible;
        helpManuallyHidden = !HelpVisible;
    }

    public void SetHelpPinned(bool visible)
    {
        HelpVisible = visible;
        HelpPinned = visible;
        helpManuallyHidden = !visible;
    }

    /// <summary>Advance the authoritative beat clock. Expired beats settle automatically.</summary>
    public IReadOnlyList<DanceStepResult> Advance(double dt)
    {
        if (dt < 0 || !double.IsFinite(dt)) throw new ArgumentOutOfRangeException(nameof(dt));
        if (Finished) return [];
        Elapsed += dt;
        var resolved = new List<DanceStepResult>();
        while (!Finished && Elapsed >= CurrentWindowEnd - 1e-9)
        {
            if (!scoredOnBeat)
                resolved.Add(RecordMiss(pendingMismatch));
            AdvanceBeatState();
        }
        return resolved;
    }

    /// <summary>Submit a directional input at the current beat clock time.</summary>
    public DanceStepResult? Submit(DanceStep step)
    {
        if (!Enum.IsDefined(step)) throw new ArgumentOutOfRangeException(nameof(step));
        if (Finished) return null;
        if (Elapsed >= CurrentWindowEnd - 1e-9) Advance(0);
        if (Finished || scoredOnBeat) return null;

        var expected = CurrentExpectedStep;
        var phaseUnits = CurrentPhaseUnits;
        if (step != expected)
        {
            inputsOnBeat++;
            pendingMismatch = step;
            LastDelta = 0;
            LastFeedback = $"Wrong step: pressed {StepLabel(step)}, expected {StepLabel(expected)}.";
            return null;
        }

        var flourish = inputsOnBeat < 2 && IsFlourishPhase(DifficultyLevel, phaseUnits);
        var patternIndex = CurrentPatternIndex;
        var numerator = patternIndex + 3 + Streak;
        var points = flourish ? numerator : numerator / 2;
        Score += points;
        if (flourish)
        {
            Flourishes++;
            Streak++;
            if (Streak > BestStreak) BestStreak = Streak;
        }
        else
        {
            OrdinarySteps++;
            Streak = 0;
        }

        LastDelta = points;
        LastFeedback = flourish
            ? $"Flourish! {StepLabel(expected)} · +{points} pts (streak {Streak})"
            : $"On beat: {StepLabel(expected)} · +{points} pts (streak reset)";
        scoredOnBeat = true;
        pendingMismatch = null;
        UpdateHelpVisibility();

        var entry = new DanceStepResult(
            CurrentStep, patternIndex, expected, step,
            flourish ? StepVerdict.Flourish : StepVerdict.Correct,
            points, Score, Streak, phaseUnits, LastFeedback);
        history.Add(entry);

        if (CurrentStep == Steps.Length - 1)
            AdvanceBeatState();

        return entry;
    }

    private DanceStepResult RecordMiss(DanceStep? wrong)
    {
        var expected = CurrentExpectedStep;
        var patternIndex = CurrentPatternIndex;
        var divisor = MistakeDivisor(DifficultyLevel);
        var penalty = Score / divisor;
        Score = Math.Max(0, Score - penalty);
        Streak = 0;
        Misses++;
        LastDelta = -penalty;
        var detail = wrong is { } entered ? $"pressed {StepLabel(entered)}" : "late";
        LastFeedback = $"Missed {StepLabel(expected)} ({detail}) · −{penalty} pts (1/{divisor} penalty)";
        UpdateHelpVisibility();

        var entry = new DanceStepResult(
            CurrentStep, patternIndex, expected, wrong,
            StepVerdict.Miss, -penalty, Score, Streak, BeatUnits, LastFeedback);
        history.Add(entry);
        return entry;
    }

    private void AdvanceBeatState()
    {
        CurrentStep++;
        scoredOnBeat = false;
        inputsOnBeat = 0;
        pendingMismatch = null;
    }

    private void UpdateHelpVisibility()
    {
        if (helpManuallyHidden) return;
        if (!HelpPinned && Score > HelpAutoOffScore(DifficultyLevel))
            HelpVisible = false;
        else if (!HelpPinned && DifficultyLevel <= 1 && Score < 5)
            HelpVisible = true;
    }
}
