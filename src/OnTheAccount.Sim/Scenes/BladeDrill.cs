namespace OnTheAccount.Sim;

public enum BladeMove { Idle, HighChop, LowSlash, Thrust, Duck, Jump, Parry, Taunt }
public enum DeckProp { None, Gaff, Bucket }
public enum DeckFooting { Clear, Stairs }
public enum BladeVenue { Deck, Tavern, Garden }
public enum BladeOutcomeKind
{
    Hit,
    Miss,
    Clash,
    Evade,
    Parry,
    BeginnerParryFallback,
    RopeCounter,
    DodgeCounter,
    PropHit,
    PropMiss,
    TauntSuccess,
    TauntPunished,
    TooEarlyHit,
    TooLateHit,
    WrongCounterHit,
    RecoveryIgnored,
    ReactiveWaiting,
}

public sealed record BladeBeatResult(
    BladeOutcomeKind Kind,
    int PositionDelta,
    int AdvantageDelta,
    DeckProp PropConsumed,
    string Summary);

/// <summary>
/// Playable solo prototype for readable blade heights, counter timing windows, taunts,
/// seeded deck props (gaff and bucket), rope/dodge counters, stair footing recovery,
/// and player-paced vs reactive AI tempo. Self-contained and never alters campaign saves.
/// </summary>
public sealed class BladeDrill
{
    public const int TrackSlots = 17; // 0..16, center 8 (signed -8..+8, score = Slot * 5 in 0..80)
    public const int CenterSlot = 8;
    public const double CounterWindowOpen = 1.0 / 6.0;
    public const double CounterWindowClose = 4.0 / 5.0;
    public const double EarlyCounterCutoff = 1.0 / 3.0;
    public const double ThrustClashCutoff = 0.5;

    private readonly SimRandom rng;
    private readonly DeckProp[] props = new DeckProp[TrackSlots];
    private readonly List<string> log = [];
    private double reactiveTickAccum;

    /// <summary>Advances the opponent's reactive clock in real time while leaving practice mode manually controlled.</summary>
    public bool TickReactive(double deltaSeconds)
    {
        if (!ReactiveOpponent || Finished || deltaSeconds <= 0) return false;
        reactiveTickAccum += deltaSeconds * 60.0;
        var interval = Math.Max(1, ReactionIntervalTicks);
        if (OpponentState is BladeMove.HighChop or BladeMove.LowSlash or BladeMove.Thrust)
        {
            var next = OpponentProgress + reactiveTickAccum / (interval * 2.0);
            reactiveTickAccum = 0;
            if (next >= 1.0)
            {
                var landed = OpponentState;
                var penaltySlots = landed == BladeMove.Thrust ? -1 : -2;
                var posDelta = ShiftSlot(penaltySlots);
                var advDelta = ShiftAdvantage(-10);
                OpponentState = ChooseReactiveMove();
                OpponentProgress = IsAttack(OpponentState) ? 0.05 : 0;
                Record(new BladeBeatResult(
                    BladeOutcomeKind.TooLateHit, posDelta, advDelta, DeckProp.None,
                    $"Too slow — opponent's {MoveName(landed)} lands as the window closes! Position {posDelta} (score {PositionScore})."));
            }
            else
            {
                OpponentProgress = next;
            }
            return true;
        }

        if (reactiveTickAccum >= interval)
        {
            reactiveTickAccum = 0;
            var next = ChooseReactiveMove();
            OpponentState = IsAttack(next) ? next : BladeMove.LowSlash;
            OpponentProgress = 0.05;
            Cue = BuildCue();
            return true;
        }
        return false;
    }

    public BladeDrill(
        ulong seed = 7,
        Difficulty difficulty = Difficulty.AbleSeaman,
        BladeVenue venue = BladeVenue.Deck,
        bool reactiveOpponent = false)
    {
        Seed = seed;
        Difficulty = difficulty;
        Venue = venue;
        ReactiveOpponent = reactiveOpponent;
        rng = new SimRandom(seed);
        Slot = CenterSlot;
        Advantage = 0;
        OpponentState = BladeMove.Idle;
        OpponentProgress = 0;
        PlaceProps();
        Cue = BuildCue();
    }

    public ulong Seed { get; }
    public Difficulty Difficulty { get; }
    public BladeVenue Venue { get; }
    public bool ReactiveOpponent { get; }

    /// <summary>0..16 deck track index. Starts at 8 (center). Reaching 0 loses; reaching 16 wins.</summary>
    public int Slot { get; private set; }
    public int TrackPosition => Slot - CenterSlot; // -8..+8
    public int PositionScore => Slot * 5; // 0..80 (PC formula: ends at <1 or >79)
    public int Advantage { get; private set; } // clamped -50..+50 (0..50 on Landsman)
    public BladeMove OpponentState { get; private set; }
    public double OpponentProgress { get; private set; }
    public int RecoveryBeats { get; private set; }
    public bool Finished => Result is not null;
    public string? Result { get; private set; }
    public string Cue { get; private set; }
    public BladeBeatResult? LastBeat { get; private set; }
    public IReadOnlyList<DeckProp> Props => props;
    public IReadOnlyList<string> Log => log;

    public DeckFooting Footing => IsStairSlot(Slot) ? DeckFooting.Stairs : DeckFooting.Clear;
    public DeckProp CurrentProp => props[Slot];
    public bool BeginnerParryFallback => Difficulty == Difficulty.Landsman;
    public bool IncomingAttack => IsAttack(OpponentState);
    private bool SpecialCounterAvailable => !BeginnerParryFallback && Math.Abs(TrackPosition) <= 6;

    /// <summary>Reaction cadence in ticks for reactive mode; harder opponents react sooner.</summary>
    public int ReactionIntervalTicks => Difficulty switch
    {
        Difficulty.Landsman => 24,
        Difficulty.AbleSeaman => 18,
        Difficulty.SeaDog => 13,
        _ => 9,
    };

    public static bool IsStairSlot(int slot) => slot is 4 or 12;

    public static string AttackCue(BladeMove move) => move switch
    {
        BladeMove.HighChop => "HIGH CHOP overhead — Duck.",
        BladeMove.LowSlash => "LOW SLASH at the knees — Jump.",
        BladeMove.Thrust => "STRAIGHT THRUST — Parry or clash with Thrust at 50% or later.",
        BladeMove.Duck or BladeMove.Jump or BladeMove.Parry => "Opponent holds a defensive stance — try a Taunt.",
        _ => "Opponent pauses in guard — strike or Taunt for up to 20 advantage.",
    };

    public static BladeMove LegalCounterFor(BladeMove attack) => attack switch
    {
        BladeMove.HighChop => BladeMove.Duck,
        BladeMove.LowSlash => BladeMove.Jump,
        BladeMove.Thrust => BladeMove.Parry,
        _ => BladeMove.Idle,
    };

    private void PlaceProps()
    {
        Array.Fill(props, DeckProp.None);
        if (Venue is BladeVenue.Tavern or BladeVenue.Garden) return;
        // PC placement rule (ACN-139): four alternating gaff/bucket writes across indices 2..16; later writes may overwrite earlier ones.
        for (var i = 0; i < 4; i++)
        {
            var index = 2 + (int)(rng.NextULong() % 15);
            props[index] = i % 2 == 0 ? DeckProp.Gaff : DeckProp.Bucket;
        }
    }

    /// <summary>Stages an explicit opponent posture and progress (0..1) for deterministic practice and testing.</summary>
    public void StageOpponent(BladeMove move, double progress = 0.5)
    {
        OpponentState = move;
        OpponentProgress = Math.Clamp(progress, 0, 1);
        Cue = BuildCue();
    }

    /// <summary>Places the bout on a specific track slot (0..16) for seeded practice setups.</summary>
    public void MoveToSlot(int slot, bool triggerStairRecovery = true)
    {
        Slot = Math.Clamp(slot, 1, TrackSlots - 2);
        RecoveryBeats = triggerStairRecovery && IsStairSlot(Slot) ? 1 : 0;
        Cue = BuildCue();
    }

    /// <summary>Sets a prop on a slot for controlled practice tests.</summary>
    public void SetProp(int slot, DeckProp prop)
    {
        if (slot is >= 0 and < TrackSlots) props[slot] = prop;
        Cue = BuildCue();
    }

    /// <summary>Reactive AI selects its next response against a pending player move (ACN-162/163/164).</summary>
    public BladeMove ChooseReactiveMove(BladeMove pendingPlayerMove = BladeMove.Idle, double playerProgress = 0.5)
    {
        if (pendingPlayerMove == BladeMove.Taunt)
        {
            // ACN-164: two parity draws -> 50% Thrust, 25% HighChop, 25% LowSlash.
            var first = (rng.NextULong() & 1) == 0;
            var second = (rng.NextULong() & 1) == 0;
            return first ? BladeMove.Thrust : second ? BladeMove.HighChop : BladeMove.LowSlash;
        }
        if (pendingPlayerMove == BladeMove.Thrust) return BladeMove.Parry;
        if (pendingPlayerMove == BladeMove.HighChop && playerProgress > 0.25) return BladeMove.Duck;
        if (pendingPlayerMove == BladeMove.LowSlash && playerProgress > 0.25) return BladeMove.Jump;

        return (int)(rng.NextULong() % 4) switch
        {
            0 => BladeMove.Thrust,
            1 => BladeMove.HighChop,
            2 => BladeMove.LowSlash,
            _ => BladeMove.Idle,
        };
    }

    /// <summary>Executes one player input at the current beat and opponent progress.</summary>
    public BladeBeatResult Act(BladeMove input, double? atOpponentProgress = null, bool forcePropMiss = false)
    {
        if (Finished)
            return Record(new(BladeOutcomeKind.ReactiveWaiting, 0, 0, DeckProp.None, Result!));

        if (atOpponentProgress is { } p) OpponentProgress = Math.Clamp(p, 0, 1);

        // ACN-144: Forced footing recovery on stairs rejects input cleanly and unlocks on the next beat.
        if (RecoveryBeats > 0)
        {
            RecoveryBeats--;
            var ignored = new BladeBeatResult(
                BladeOutcomeKind.RecoveryIgnored, 0, 0, DeckProp.None,
                $"Stair footing recovery — {input} ignored while regaining balance. Orders resume on the next beat.");
            return Record(ignored);
        }

        BladeBeatResult beat = input switch
        {
            BladeMove.Taunt => ResolveTaunt(),
            BladeMove.Duck or BladeMove.Jump or BladeMove.Parry => ResolveDefence(input),
            BladeMove.HighChop or BladeMove.LowSlash or BladeMove.Thrust => ResolveAttack(input, forcePropMiss),
            _ => new(BladeOutcomeKind.ReactiveWaiting, 0, 0, DeckProp.None, "You hold your guard and read the deck."),
        };

        return Record(beat);
    }

    private BladeBeatResult ResolveAttack(BladeMove attack, bool forcePropMiss)
    {
        // ACN-087: Mirrored Thrust past half progress clashes instead of hitting.
        if (attack == BladeMove.Thrust && OpponentState == BladeMove.Thrust && OpponentProgress >= ThrustClashCutoff)
        {
            OpponentState = BladeMove.Idle;
            OpponentProgress = 0;
            return new(BladeOutcomeKind.Clash, 0, 0, DeckProp.None,
                "Blade clash! Both straight thrusts meet past mid-lunge — sparks fly and neither captain gives ground.");
        }

        // ACN-140 / ACN-141: Standing on a Gaff or Bucket slot converts HighChop / LowSlash into a prop strike,
        // consuming the prop once on BOTH hit and miss.
        var prop = props[Slot];
        if (prop != DeckProp.None && attack is BladeMove.HighChop or BladeMove.LowSlash)
        {
            props[Slot] = DeckProp.None;
            var expectedCounter = LegalCounterFor(attack);
            var missed = forcePropMiss || OpponentState == expectedCounter;
            var label = (prop, attack) switch
            {
                (DeckProp.Gaff, BladeMove.HighChop) => "high gaff swing",
                (DeckProp.Gaff, _) => "low gaff sweep",
                (DeckProp.Bucket, BladeMove.HighChop) => "high thrown bucket",
                _ => "low kicked bucket",
            };
            OpponentState = ReactiveOpponent ? ChooseReactiveMove(attack, 0.5) : BladeMove.Idle;
            OpponentProgress = ReactiveOpponent ? 0.5 : 0;
            if (missed)
                return new(BladeOutcomeKind.PropMiss, 0, 0, prop,
                    $"Your {label} misses and the {prop.ToString().ToLowerInvariant()} is spent from this spot.");

            var posDelta = ShiftSlot(+2); // +10 position score
            var advDelta = ShiftAdvantage(+25);
            return new(BladeOutcomeKind.PropHit, posDelta, advDelta, prop,
                $"Your {label} connects! +{advDelta} advantage and +{posDelta} position, the {prop.ToString().ToLowerInvariant()} is spent.");
        }

        // Check opponent defensive counter (reactive or staged).
        var defence = ReactiveOpponent && OpponentState == BladeMove.Idle
            ? (rng.Chance(ReactionDefenceChance) ? ChooseReactiveMove(attack, 0.5) : BladeMove.Idle)
            : OpponentState;
        if (defence == LegalCounterFor(attack))
        {
            OpponentState = BladeMove.Idle;
            OpponentProgress = 0;
            return new(BladeOutcomeKind.Miss, 0, 0, DeckProp.None,
                $"Your {MoveName(attack)} is read and turned aside by {MoveName(defence)} — position holds at {PositionScore}.");
        }

        // Clean hit: Chop/Slash shift +10 (2 slots), Thrust shifts +5 (1 slot).
        var slots = attack == BladeMove.Thrust ? 1 : 2;
        var moved = ShiftSlot(slots);
        var gained = ShiftAdvantage(attack == BladeMove.Thrust ? 5 : 10);
        OpponentState = ReactiveOpponent ? ChooseReactiveMove(BladeMove.Idle) : BladeMove.Idle;
        OpponentProgress = ReactiveOpponent && IsAttack(OpponentState) ? 0.45 : 0;
        return new(BladeOutcomeKind.Hit, moved, gained, DeckProp.None,
            $"Clean {MoveName(attack)} lands! Position +{moved} (score {PositionScore}), advantage {gained:+0;-0;0}.");
    }

    private BladeBeatResult ResolveDefence(BladeMove defence)
    {
        if (!IsAttack(OpponentState))
            return new(BladeOutcomeKind.Evade, 0, 0, DeckProp.None,
                $"You {MoveName(defence)} while no strike is coming — position holds.");

        var incoming = OpponentState;
        var progress = OpponentProgress;
        var required = LegalCounterFor(incoming);
        var exactMatch = defence == required;
        var beginnerFallback = !exactMatch && BeginnerParryFallback && defence == BladeMove.Parry;

        // Wrong defence (unless Landsman Parry fallback covers it).
        if (!exactMatch && !beginnerFallback)
        {
            var penaltySlots = incoming == BladeMove.Thrust ? -1 : -2;
            var moved = ShiftSlot(penaltySlots);
            var lost = ShiftAdvantage(-10);
            OpponentState = BladeMove.Idle;
            OpponentProgress = 0;
            return new(BladeOutcomeKind.WrongCounterHit, moved, lost, DeckProp.None,
                $"Wrong counter: {MoveName(defence)} cannot stop {MoveName(incoming)} (needed {MoveName(required)}). Position {moved} (score {PositionScore}).");
        }

        // Open timing window (1/6, 4/5): early <= 1/6, late >= 4/5.
        if (progress <= CounterWindowOpen)
        {
            var penaltySlots = incoming == BladeMove.Thrust ? -1 : -2;
            var moved = ShiftSlot(penaltySlots);
            var lost = ShiftAdvantage(-10);
            OpponentState = BladeMove.Idle;
            OpponentProgress = 0;
            return new(BladeOutcomeKind.TooEarlyHit, moved, lost, DeckProp.None,
                $"Too early ({progress:P0} ≤ 17%): your {MoveName(defence)} drops before {MoveName(incoming)} arrives. Position {moved} (score {PositionScore}).");
        }

        if (progress >= CounterWindowClose)
        {
            var penaltySlots = incoming == BladeMove.Thrust ? -1 : -2;
            var moved = ShiftSlot(penaltySlots);
            var lost = ShiftAdvantage(-10);
            OpponentState = BladeMove.Idle;
            OpponentProgress = 0;
            return new(BladeOutcomeKind.TooLateHit, moved, lost, DeckProp.None,
                $"Too late ({progress:P0} ≥ 80%): {MoveName(incoming)} lands before your {MoveName(defence)} closes. Position {moved} (score {PositionScore}).");
        }

        // ACN-142 / ACN-143: Above Landsman, early Jump vs LowSlash inside (1/6, 1/3) -> Rope Counter; early Duck vs HighChop -> Dodge Counter.
        if (exactMatch && SpecialCounterAvailable && progress < EarlyCounterCutoff)
        {
            if (incoming == BladeMove.LowSlash && defence == BladeMove.Jump)
            {
                var moved = ShiftSlot(+3);
                var gained = ShiftAdvantage(+15);
                OpponentState = BladeMove.Idle;
                OpponentProgress = 0;
                return new(BladeOutcomeKind.RopeCounter, moved, gained, DeckProp.None,
                    $"Rope counter! Your early Jump ({progress:P0}) turns their Low Slash into a swinging kick (+{moved} position, +{gained} advantage).");
            }
            if (incoming == BladeMove.HighChop && defence == BladeMove.Duck)
            {
                var moved = ShiftSlot(+3);
                var gained = ShiftAdvantage(+15);
                OpponentState = BladeMove.Idle;
                OpponentProgress = 0;
                return new(BladeOutcomeKind.DodgeCounter, moved, gained, DeckProp.None,
                    $"Dodge counter! Your early Duck ({progress:P0}) slips under their High Chop and ripostes (+{moved} position, +{gained} advantage).");
            }
        }

        // Valid counter inside (1/6, 4/5).
        OpponentState = BladeMove.Idle;
        OpponentProgress = 0;
        var adv = ShiftAdvantage(+5);
        if (beginnerFallback)
            return new(BladeOutcomeKind.BeginnerParryFallback, 0, adv, DeckProp.None,
                $"Landsman fallback: Parry turned aside {MoveName(incoming)} inside the window ({progress:P0}). Higher difficulties require {MoveName(required)}.");

        var kind = defence == BladeMove.Parry ? BladeOutcomeKind.Parry : BladeOutcomeKind.Evade;
        return new(kind, 0, adv, DeckProp.None,
            $"Clean {MoveName(defence)} ({progress:P0}) evades {MoveName(incoming)} cleanly without converting to a special counter.");
    }

    private BladeBeatResult ResolveTaunt()
    {
        // ACN-091 & ACN-164: Vulnerable when idle or holding a defensive stance; punished if opponent is already attacking.
        if (IsAttack(OpponentState))
        {
            var moved = ShiftSlot(OpponentState == BladeMove.Thrust ? -1 : -2);
            var lost = ShiftAdvantage(-20);
            var incoming = OpponentState;
            OpponentState = BladeMove.Idle;
            OpponentProgress = 0;
            return new(BladeOutcomeKind.TauntPunished, moved, lost, DeckProp.None,
                $"Bad timing! Taunting into a live {MoveName(incoming)} costs {-lost} advantage and gives ground (score {PositionScore}).");
        }

        var gained = ShiftAdvantage(+20);
        // Provoke a seeded attack distribution (50% Thrust, 25% HighChop, 25% LowSlash) at readable mid-window progress (0.45)
        // so the player always has a viable recovery/counter action next beat.
        var provoked = ChooseReactiveMove(BladeMove.Taunt);
        OpponentState = provoked;
        OpponentProgress = 0.45;
        return new(BladeOutcomeKind.TauntSuccess, 0, gained, DeckProp.None,
            $"Taunt lands (+{gained} advantage)! Opponent lunges into {MoveName(provoked)} — counter with {MoveName(LegalCounterFor(provoked))}.");
    }

    private int ShiftSlot(int deltaSlots)
    {
        var before = Slot;
        Slot = Math.Clamp(Slot + deltaSlots, 0, TrackSlots - 1);
        RecoveryBeats = IsStairSlot(Slot) ? 1 : 0;
        if (PositionScore < 1) Result = "Backed to the rail — the opponent takes the bout.";
        else if (PositionScore > 79) Result = "Driven over the far rail — you win the bout!";
        return (Slot - before) * 5;
    }

    private int ShiftAdvantage(int delta)
    {
        var min = Difficulty == Difficulty.Landsman ? 0 : -50;
        var before = Advantage;
        Advantage = Math.Clamp(Advantage + delta, min, 50);
        return Advantage - before;
    }

    private BladeBeatResult Record(BladeBeatResult beat)
    {
        LastBeat = beat;
        log.Add(beat.Summary);
        Cue = BuildCue();
        return beat;
    }

    private string BuildCue()
    {
        if (Result is not null) return Result;
        if (RecoveryBeats > 0)
            return "STAIRS RECOVERY — your next order restores balance. Act again to move.";
        var special = OpponentState switch
        {
            BladeMove.HighChop when SpecialCounterAvailable => " Duck early for a Dodge counter.",
            BladeMove.LowSlash when SpecialCounterAvailable => " Jump early for a Rope counter.",
            _ => "",
        };
        var propNote = CurrentProp == DeckProp.None ? "" : $" Chop or slash spends the {CurrentProp}.";
        var fallbackNote = BeginnerParryFallback ? " Parry guards all heights." : "";
        return $"{AttackCue(OpponentState)}{special}{propNote}{fallbackNote}";
    }

    public double ReactionDefenceChance
    {
        get
        {
            var baseRate = Difficulty switch
            {
                Difficulty.Landsman => 0.20,
                Difficulty.AbleSeaman => 0.35,
                Difficulty.SeaDog => 0.55,
                _ => 0.70,
            };
            return Math.Clamp(baseRate - Advantage * 0.004, 0.10, 0.85);
        }
    }

    private static bool IsAttack(BladeMove move) => move is BladeMove.HighChop or BladeMove.LowSlash or BladeMove.Thrust;

    private static string MoveName(BladeMove move) => move switch
    {
        BladeMove.HighChop => "High Chop",
        BladeMove.LowSlash => "Low Slash",
        BladeMove.Thrust => "Thrust",
        BladeMove.Duck => "Duck",
        BladeMove.Jump => "Jump",
        BladeMove.Parry => "Parry",
        BladeMove.Taunt => "Taunt",
        _ => "Guard",
    };
}
