namespace OnTheAccount.Sim;

public sealed partial class Career
{
    public const string ConversationRehearsalMode = "Conversation";

    public bool IsFirstTimedRehearsal => !State.CompletedTimedRehearsal;

    public bool CanRehearseWith(PartnerProfile contact) =>
        !Retired && CanSave && State.InPort == contact.Port && Rules.Data.Partners.Contains(contact) &&
        !IsPartnerKidnapped(contact) && PartnerRecord(contact) is { } record &&
        record.Relationship is Relationship.Confidant or Relationship.Courtship or Relationship.Partners or Relationship.Married or Relationship.Friends;

    public static RehearsalGrade ConversationGrade(int cuesMet) => cuesMet switch
    {
        >= 3 => RehearsalGrade.Perfect,
        2 => RehearsalGrade.Passing,
        _ => RehearsalGrade.Poor,
    };

    public Reply FinishSocialRehearsal(PartnerProfile contact, bool inStep) =>
        FinishSocialRehearsal(contact, inStep ? 2 : 0, 3);

    public Reply FinishSocialRehearsal(PartnerProfile contact, int cuesMet, int totalCues = 3)
    {
        if (!CanRehearseWith(contact)) return Reply.No("Your contact is no longer here to finish the rehearsal.");
        var total = Math.Max(1, totalCues);
        var met = Math.Clamp(cuesMet, 0, total);
        var grade = ConversationGrade(met);
        var passed = grade != RehearsalGrade.Poor;
        Pass(.25);
        var text = grade switch
        {
            RehearsalGrade.Perfect =>
                $"{contact.Name} says your handover felt natural — every cue landed effortlessly. They tell you what they have heard about {PlaceName(contact.Correspondent)}.",
            RehearsalGrade.Passing =>
                $"{contact.Name} says your handover felt natural. They tell you what they have heard about {PlaceName(contact.Correspondent)}.",
            _ =>
                $"{contact.Name} explains where you talked past one another. You part on good terms.",
        };
        if (passed)
            Keep(State.Notebook, WriteReport(contact.Correspondent, contact.Name));
        if (PartnerRecord(contact) is { } record)
            record.LastRehearsal = new(ConversationRehearsalMode, met, total, grade, passed, Day);
        Note(LogKind.Name, text);
        return Reply.Yes(text);
    }

    public DanceRehearsal? StartDanceRehearsal(PartnerProfile contact, ulong? seed = null, int? meterOverride = null)
    {
        if (!CanRehearseWith(contact)) return null;
        var chosenSeed = seed ?? luck.NextULong();
        return new DanceRehearsal(State.Difficulty, chosenSeed, IsFirstTimedRehearsal, meterOverride);
    }

    public Reply FinishDanceRehearsal(PartnerProfile contact, DanceRehearsal rehearsal)
    {
        if (!CanRehearseWith(contact)) return Reply.No("Your contact is no longer here to finish the rehearsal.");
        if (!rehearsal.Finished) return Reply.No("Finish the rehearsal steps before recording the result.");
        if (rehearsal.Recorded) return Reply.No("You already recorded this rehearsal.");
        rehearsal.Recorded = true;
        State.CompletedTimedRehearsal = true;
        var grade = rehearsal.Grade;
        var passed = grade != RehearsalGrade.Poor;
        Pass(.25);
        var text = grade switch
        {
            RehearsalGrade.Perfect =>
                $"{contact.Name} applauds your {rehearsal.Meter}/4 turn ({rehearsal.Score} points, best streak {rehearsal.BestStreak}). They share what they have heard about {PlaceName(contact.Correspondent)}.",
            RehearsalGrade.Passing =>
                $"{contact.Name} says you kept steady time ({rehearsal.Score} points). They tell you what they have heard about {PlaceName(contact.Correspondent)}.",
            _ =>
                $"{contact.Name} walks you through the missed steps ({rehearsal.Score} points; {DanceRehearsal.PassingThreshold} needed for a report). You part on good terms.",
        };
        if (passed)
            Keep(State.Notebook, WriteReport(contact.Correspondent, contact.Name));
        if (PartnerRecord(contact) is { } record)
            record.LastRehearsal = new(DanceRehearsal.ModeName, rehearsal.Score, DanceRehearsal.PerfectThreshold, grade, passed, Day);
        Note(LogKind.Name, text);
        return Reply.Yes(text);
    }
}
