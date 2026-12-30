using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>A short, untimed performance with a contact before their next reception.</summary>
public partial class SocialPracticeSheet(CareerStage stage, PartnerProfile contact) : CareerSheet(stage)
{
    private readonly List<bool> cues = [];
    private int beat, met, streak;
    private bool lastCueMet;
    public override void _EnterTree() => Sound.Greet("tavern_offer", .46f, 1.16f);
    private string? feedback, ending;

    protected override string Title => "Practise the introduction";
    protected override string Subtitle => contact.Name;
    protected override string Picture => "scenes/tavern.jpg";

    protected override void Fill()
    {
        var portName = Career.PlaceName(contact.Port);
        var hostNation = Career.Of(Career.RulerOf(contact.Port));
        if (ending is { } result)
        {
            var grade = Career.ConversationGrade(met);
            var (heading, colour) = grade switch
            {
                RehearsalGrade.Perfect => ("Perfect rehearsal · 3 of 3 cues", Ui.Green),
                RehearsalGrade.Passing => ("Passing rehearsal · 2 of 3 cues", Ui.Ink),
                _ => ($"Poor rehearsal · {met} of 3 cues", Ui.Red),
            };
            Write($"Rehearsal at {portName} ({hostNation}) · Complete", 16, Ui.Faded);
            Write(heading, 23, colour);
            Write($"Standing · {StandingMarks()}   (0–1 Poor · 2 Passing · 3 Perfect · 6 hours, relationship unchanged)", 16, Ui.Faded);
            if (!string.IsNullOrEmpty(feedback)) Write(feedback, 17, lastCueMet ? Ui.Green : Ui.Red);
            Rule();
            Write(result, 20, met >= 2 ? Ui.Green : Ui.Red);
            Write(met >= 2
                ? $"Reward · Fresh harbour report for {Career.PlaceName(contact.Correspondent)} entered in your chart."
                : "Outcome · No harbour report earned this time. You may rehearse again or continue talking.",
                17, met >= 2 ? Ui.Green : Ui.Soft);
            Choice("Return to the conversation", Back);
            return;
        }

        Write($"Exchange {beat + 1} of 3 · {met} met so far · {portName} ({hostNation})", 16, Ui.Faded);
        Write($"You have offered to rehearse a reception with {contact.Name}. Listen for the handover. There is no time limit.", 18);
        var standingColour = beat == 0 ? Ui.Faded : cues[^1] ? Ui.Green : Ui.Red;
        Write($"Cue {beat + 1} of 3 · {StandingMarks()} · {met} of {beat} met · Streak {streak}", 17, standingColour);
        if (feedback is not null) Write(feedback, 18, lastCueMet ? Ui.Green : Ui.Red);
        Rule();
        if (beat == 0)
        {
            Write("“Let me finish introducing myself. When I set down the glass, tell them why you came.” The glass is still in their hand.", 20);
            Choice("Wait for the glass to come down", () => Answer(true, "You leave room for the introduction, then take up the conversation."));
            Choice("Step in with your story now", () => Answer(false, "Your first words land on top of theirs."));
            Choice("Practise your answer to a confidence", () => Pile.Open(new ConfidencePracticeSheet(contact)));
        }
        else if (beat == 1)
        {
            Write($"They mention their work as {contact.Work.ToLowerInvariant()}, then turn to you. “Will you ask how that work is going?”", 20);
            Choice("Ask what they are working toward", () => Answer(true, "They pick up the question and make the conversation their own."));
            Choice("Raise your glass and change the subject", () => Answer(false, "The toast is pleasant, but the question goes unanswered."));
        }
        else
        {
            Write("They collect their papers. “I must leave when the next bell rings. Can you bring us to a close?”", 20);
            Choice("Thank them for their time and close", () => Answer(true, "You close cleanly before the bell rings."));
            Choice("Ask for one more long story", () => Answer(false, "They are caught looking toward the door as the bell sounds."));
        }

        Choice("Leave the rehearsal", Back);
        Foot.Say("Arrows and Enter  answer      Esc  leave", "D-pad and {A}  answer      {B}  leave");
    }

    private string StandingMarks() =>
        string.Join("  ", Enumerable.Range(0, 3).Select(i => i < cues.Count ? (cues[i] ? "●" : "○") : "·"));

    private void Answer(bool readCue, string note)
    {
        lastCueMet = readCue;
        feedback = note;
        cues.Add(readCue);
        if (readCue)
        {
            met++;
            streak++;
        }
        else
        {
            streak = 0;
        }
        if (++beat == 3)
        {
            var reply = Career.FinishSocialRehearsal(contact, met, 3);
            ending = $"{met} of 3 cues met. {reply.Text}";
            if (reply.Done)
            {
                Sound.Play(met >= 2 ? "encounter_gain" : "encounter_loss", .57f);
                Stage.SaveNow();
            }
            else Sound.Play("tavern_decline", .52f);
        }
        else
        {
            Sound.Play(readCue ? "tavern_whisper" : "tavern_decline", .58f, 1 + beat * .06f);
        }
        RefreshPage();
    }
}

/// <summary>Repeat the contact's real choices without recording an answer or advancing the clock.</summary>
public partial class ConfidencePracticeSheet(PartnerProfile contact) : Sheet
{
    private string? feedback;
    protected override string Title => "Practise your answer";
    protected override string Subtitle => contact.Name;
    protected override string Picture => "scenes/tavern.jpg";

    protected override void Fill()
    {
        Write(contact.Confidence, 18);
        Write("There is no time limit. Try either reply as often as you like. Only your answer in the conversation counts.", 17, Ui.Faded);
        if (feedback is not null) Write(feedback, 18, Ui.Green);
        Choice(contact.KeepLabel, () => Preview("You keep the matter private. The people involved can settle it among themselves."));
        Choice(contact.ShareLabel, () => Preview("You speak up. Others can now act on what you tell them."));
        Choice("Return without answering", Back);
        Foot.Say("Enter  try reply     Esc  return", "{A}  try reply     {B}  return");
    }

    private void Preview(string answer)
    {
        feedback = answer;
        Refresh();
    }
}
