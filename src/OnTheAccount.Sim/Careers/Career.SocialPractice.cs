namespace OnTheAccount.Sim;

public sealed partial class Career
{
    public bool CanRehearseWith(PartnerProfile contact) =>
        !Retired && CanSave && State.InPort == contact.Port && Rules.Data.Partners.Contains(contact) &&
        !IsPartnerKidnapped(contact) && PartnerRecord(contact) is { } record &&
        record.Relationship is Relationship.Confidant or Relationship.Courtship or Relationship.Partners or Relationship.Married or Relationship.Friends;

    public Reply FinishSocialRehearsal(PartnerProfile contact, bool inStep)
    {
        if (!CanRehearseWith(contact)) return Reply.No("Your contact is no longer here to finish the rehearsal.");
        Pass(.25);
        var text = inStep
            ? $"{contact.Name} says your handover felt natural. They tell you what they have heard about {PlaceName(contact.Correspondent)}."
            : $"{contact.Name} explains where you talked past one another. You part on good terms.";
        if (inStep)
            Keep(State.Notebook, WriteReport(contact.Correspondent, contact.Name));
        Note(LogKind.Name, text);
        return Reply.Yes(text);
    }
}
