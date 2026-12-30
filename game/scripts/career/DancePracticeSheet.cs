using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>
/// Optional timed reception step rehearsal backed by <see cref="DanceRehearsal"/>.
/// Fully playable with audio muted via visual beat bar, directional cue text, and assisted keypad.
/// </summary>
public partial class DancePracticeSheet(CareerStage stage, PartnerProfile contact) : CareerSheet(stage)
{
    private DanceRehearsal rehearsal = stage.Career.StartDanceRehearsal(contact)
        ?? new DanceRehearsal(stage.Career.State.Difficulty, 7, stage.Career.IsFirstTimedRehearsal);
    private bool started;
    private bool settled;
    private string? ending;
    private Label? beatLabel;
    private Label? cueLabel;
    private ProgressBar? beatBar;

    public override void _EnterTree() => Sound.Greet("tavern_offer", .46f, 1.08f);

    protected override string Title => "Reception step rehearsal";
    protected override string Subtitle => $"{contact.Name} · {rehearsal.Meter}/4 {rehearsal.Track.Name}";
    protected override string Picture => "scenes/tavern.jpg";
    protected override (float Left, float Right) Place => (.30f, .965f);

    protected override void Fill()
    {
        beatLabel = null;
        cueLabel = null;
        beatBar = null;

        if (ending is { } result)
        {
            FillEnding(result);
            return;
        }

        if (!started)
        {
            FillOpening();
            return;
        }

        FillActive();
    }

    private void FillOpening()
    {
        Write($"{contact.Name} steps into the reception room with a brief nod and sets the tempo.", 20);
        Write($"Meter: {rehearsal.Meter}/4 ({rehearsal.Track.Name}, {rehearsal.Track.BeatSeconds:0.00}s per beat) · Difficulty: {Career.State.Difficulty} · {rehearsal.Steps.Length} steps.", 17);
        Write($"Score bands · Poor < {DanceRehearsal.PassingThreshold} (feedback) · Passing {DanceRehearsal.PassingThreshold}–{DanceRehearsal.PerfectThreshold - 1} (correspondent report) · Perfect ≥ {DanceRehearsal.PerfectThreshold} (report + accolade).", 16, Ui.Faded);
        Write("Voluntary practice: costs 6 hours upon completion and never changes your relationship. Playable with sound muted using the visual beat bar.", 16, Ui.Faded);
        Rule();
        Choice("Begin the rehearsal", () =>
        {
            started = true;
            Sound.Play("page", .5f);
            RefreshPage();
        });
        Choice($"Switch meter to {(rehearsal.Meter == 3 ? "4/4 Gavotte" : "3/4 Minuet")}", () =>
        {
            var nextMeter = rehearsal.Meter == 3 ? 4 : 3;
            var keepHelp = rehearsal.HelpVisible;
            var wasPinned = rehearsal.HelpPinned;
            rehearsal = Career.StartDanceRehearsal(contact, seed: rehearsal.Seed, meterOverride: nextMeter)
                ?? new DanceRehearsal(Career.State.Difficulty, rehearsal.Seed, Career.IsFirstTimedRehearsal, nextMeter);
            if (wasPinned || keepHelp != rehearsal.HelpVisible)
                rehearsal.SetHelpPinned(keepHelp);
            Refresh();
        });
        Choice(rehearsal.HelpVisible ? "Hide cue help and keypad hints" : "Show cue help and keypad hints", () =>
        {
            rehearsal.ToggleHelp();
            Refresh();
        });
        Choice("Leave the rehearsal", Back);
        Foot.Say("Enter  begin      Arrows / WASD / Q / E  steps      Esc  leave", "D-pad and {A}  choose      {B}  leave");
    }

    private void FillActive()
    {
        var hearts = rehearsal.Streak > 0 ? new string('♥', Math.Min(rehearsal.Streak, 8)) : "·";
        var standingColour = rehearsal.Grade switch
        {
            RehearsalGrade.Perfect => Ui.Green,
            RehearsalGrade.Passing => Ui.Ink,
            _ => Ui.Soft,
        };
        Write($"Score {rehearsal.Score} ({rehearsal.Grade})  ·  Streak {rehearsal.Streak} {hearts}  ·  Step {rehearsal.CurrentStep + 1} of {rehearsal.Steps.Length} (Pattern {rehearsal.CurrentPatternSlot + 1}/{rehearsal.PatternIndices.Length})", 18, standingColour);

        var expected = rehearsal.CurrentExpectedStep;
        cueLabel = Write($"Cue · {DanceRehearsal.StepLabel(expected).ToUpperInvariant()}" + (rehearsal.HelpVisible ? $"  [{DanceRehearsal.StepKeys(expected)}]" : ""), 24, rehearsal.InFlourishWindow ? Ui.Green : Ui.Ink);
        if (rehearsal.HelpVisible)
            Write($"Partner cue: {DanceRehearsal.StepHandCue(expected)}.", 17, Ui.Faded);

        beatLabel = Write(BeatReadout(), 16, rehearsal.InFlourishWindow ? Ui.Green : Ui.Faded);
        beatBar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = DanceRehearsal.BeatUnits,
            Value = rehearsal.CurrentPhaseUnits,
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(0, Ui.Points(16)),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        Body.AddChild(beatBar);

        var feedbackColour = rehearsal.LastDelta > 0 ? Ui.Green : rehearsal.LastDelta < 0 || rehearsal.LastFeedback.StartsWith("Wrong", StringComparison.Ordinal) ? Ui.Red : Ui.Ink;
        Write(rehearsal.LastFeedback, 17, feedbackColour);
        Rule();

        var topRow = Row();
        AddStepButton(topRow, DanceStep.CircleLeft);
        AddStepButton(topRow, DanceStep.Forward);
        AddStepButton(topRow, DanceStep.CircleRight);

        var bottomRow = Row();
        AddStepButton(bottomRow, DanceStep.Left);
        AddStepButton(bottomRow, DanceStep.Back);
        AddStepButton(bottomRow, DanceStep.Right);

        Choice(rehearsal.HelpVisible ? "Hide cue help (H)" : "Show cue help (H)", () =>
        {
            rehearsal.ToggleHelp();
            Refresh();
        });
        Choice("Leave the rehearsal", Back);
        Foot.Say("W/A/S/D or Arrows  steps      Q/E  circle      H  help      Esc  leave", "D-pad and {A}  step      {B}  leave");
    }

    private void AddStepButton(HBoxContainer row, DanceStep step)
    {
        var text = rehearsal.HelpVisible
            ? $"{DanceRehearsal.StepLabel(step)}\n{DanceRehearsal.StepKeys(step)}"
            : DanceRehearsal.StepLabel(step);
        var button = row.Button(text, () => SubmitStep(step), 16);
        button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }

    private void FillEnding(string result)
    {
        var (heading, colour) = rehearsal.Grade switch
        {
            RehearsalGrade.Perfect => ($"Perfect rehearsal · {rehearsal.Score} points", Ui.Green),
            RehearsalGrade.Passing => ($"Passing rehearsal · {rehearsal.Score} points", Ui.Ink),
            _ => ($"Poor rehearsal · {rehearsal.Score} points", Ui.Red),
        };
        Write(heading, 23, colour);
        Write($"Flourishes {rehearsal.Flourishes} · On beat {rehearsal.OrdinarySteps} · Misses {rehearsal.Misses} · Best streak {rehearsal.BestStreak}", 17, Ui.Faded);
        var strip = string.Join(" ", rehearsal.History.Select(item => item.Verdict switch
        {
            StepVerdict.Flourish => "★",
            StepVerdict.Correct => "●",
            _ => "○",
        }));
        Write($"Step record · {strip}", 16, Ui.Faded);
        Rule();
        Write(result, 20);
        Choice("Return to the conversation", Back);
        Foot.Say("Enter  return", "{A}  return");
    }

    public override void _Process(double delta)
    {
        if (!Visible || !started || ending is not null) return;

        var stepBefore = rehearsal.CurrentStep;
        var resolved = rehearsal.Advance(delta);
        if (rehearsal.Finished)
        {
            Settle();
            return;
        }
        if (resolved.Count > 0)
            Sound.Play("tavern_decline", .52f);

        if (rehearsal.CurrentStep != stepBefore)
        {
            Refresh();
            return;
        }

        if (beatBar is not null) beatBar.Value = rehearsal.CurrentPhaseUnits;
        if (beatLabel is not null)
        {
            beatLabel.Text = BeatReadout();
            beatLabel.AddThemeColorOverride("font_color", rehearsal.InFlourishWindow ? Ui.Green : Ui.Faded);
        }
        cueLabel?.AddThemeColorOverride("font_color", rehearsal.InFlourishWindow ? Ui.Green : Ui.Ink);
    }

    public override void _Input(InputEvent @event)
    {
        if (!Visible || !started || ending is not null) return;
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;

        if (key.Keycode == Key.H)
        {
            rehearsal.ToggleHelp();
            Refresh();
            GetViewport().SetInputAsHandled();
            return;
        }

        DanceStep? step = key.Keycode switch
        {
            Key.W or Key.Up or Key.Kp8 => DanceStep.Forward,
            Key.S or Key.Down or Key.Kp2 => DanceStep.Back,
            Key.A or Key.Left or Key.Kp4 => DanceStep.Left,
            Key.D or Key.Right or Key.Kp6 => DanceStep.Right,
            Key.Q or Key.Kp7 or Key.Kp3 => DanceStep.CircleLeft,
            Key.E or Key.Kp9 or Key.Kp1 => DanceStep.CircleRight,
            _ => null,
        };
        if (step is null) return;

        SubmitStep(step.Value);
        GetViewport().SetInputAsHandled();
    }

    private void SubmitStep(DanceStep step)
    {
        if (!started || ending is not null) return;
        var outcome = rehearsal.Submit(step);
        if (outcome is null)
        {
            if (rehearsal.LastFeedback.StartsWith("Wrong", StringComparison.Ordinal))
                Sound.Play("tavern_decline", .52f);
            Refresh();
            return;
        }

        if (rehearsal.Finished)
        {
            Settle();
            return;
        }
        Sound.Play(outcome.Verdict == StepVerdict.Flourish ? "tavern_whisper" : "page", .58f,
            outcome.Verdict == StepVerdict.Flourish ? 1.15f : 1.0f);
        Refresh();
    }

    private void Settle()
    {
        if (settled) return;
        settled = true;
        var reply = Career.FinishDanceRehearsal(contact, rehearsal);
        ending = reply.Text;
        if (reply.Done)
        {
            Sound.Play(rehearsal.Grade != RehearsalGrade.Poor ? "encounter_gain" : "encounter_loss", .57f);
            Stage.SaveNow();
        }
        else
        {
            Sound.Play("tavern_decline", .52f);
        }
        RefreshPage();
    }

    private string BeatReadout()
    {
        var early = DanceRehearsal.EarlyFlourishUnits(rehearsal.DifficultyLevel) / 10.0;
        var late = 100.0 - DanceRehearsal.LateFlourishMarginUnits(rehearsal.DifficultyLevel) / 10.0;
        var state = rehearsal.BeatScored ? "Step landed — wait for next beat"
            : rehearsal.InFlourishWindow ? "FLOURISH WINDOW"
            : "On-beat window";
        var phasePercent = rehearsal.CurrentPhaseUnits / 10.0;
        return $"Beat {rehearsal.CurrentStep % rehearsal.Meter + 1}/{rehearsal.Meter} · {state} · Phase {phasePercent:0.0}% (Flourish < {early:0}% or > {late:0.#}%)";
    }
}
