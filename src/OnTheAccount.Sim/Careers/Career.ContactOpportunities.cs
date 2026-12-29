namespace OnTheAccount.Sim;

public sealed partial class Career
{
    private static bool NeedsWorkInvitation(PartnerProfile contact) => contact.Id == "vale";

    private string? CourtInvitationRefusal(PartnerProfile contact, Partner record) =>
        NeedsWorkInvitation(contact) && !record.WorkInvitation && RankOf(RulerOf(contact.Port)) is null
            ? "Arrange a meeting through their work or earn a local title. They still want to hear your intentions in person."
            : null;

    private Reply ResolvePartnerDispute(PartnerProfile contact, Partner record, string key)
    {
        record.DisputeHeard = true;
        if (key == "dispute-face")
        {
            GiveWord(2, $"You testified openly for {contact.Name}");
            State.Ports[contact.Port].Heat += 8;
            return RememberPartner(contact, "Your challenge went on the public record. The clerk dismissed the rival’s claim, and now the watch knows who you are.");
        }
        if (key == "dispute-negotiate")
        {
            Spend(90);
            return RememberPartner(contact, "They accept the clerk’s settlement. The rival withdrew the claim without letting it reach the watch.");
        }
        return RememberPartner(contact, "They will decide how to answer the rival themselves. You are still welcome here.");
    }
}
