namespace OnTheAccount.Sim;

public sealed partial class Career
{
    public string? RescueShorePort => ActiveKidnapping is { ShoreUntil: > 0 } k ? k.ToPort : null;
    public const int RescueShoreHands = 6;
    public const int RescueWatchCost = 180;

    public string? CannotRescueAshore(bool payTheWatch)
    {
        if (RescueShorePort is not { } port || MendozaVessel?.Lying != true)
            return "There is no active rescue ashore.";
        if (State.InPort != port || !CanSave || Retired)
            return $"Go ashore at {PlaceName(port)} to reach the bonded store.";
        if (ActiveKidnapping!.ShoreUntil <= Day) return "The ship is about to sail.";
        if (payTheWatch && Purse < RescueWatchCost) return "The watch insists on payment in full.";
        if (!payTheWatch && Player.Crew < Flagship.MinCrew + RescueShoreHands) return "You have too few spare hands to secure both exits.";
        return null;
    }

    public Reply RescueAshore(bool payTheWatch)
    {
        if (CannotRescueAshore(payTheWatch) is { } why) return Reply.No(why);
        var rescue = ActiveKidnapping!;
        var vessel = MendozaVessel!;
        if (payTheWatch) Spend(RescueWatchCost);
        RescueFromMendoza(vessel, byPlayer: true, shore: State.InPort);
        ExpireInterceptionOffer(vessel);
        State.Vessels.Remove(vessel);
        var partner = Rules.Data.Partners.Single(p => p.Id == rescue.PartnerId);
        return Reply.Yes($"{partner.Name} is safe. Return to {PlaceName(partner.Port)} for the reunion.");
    }

    private Reply ReuniteAfterRescue(PartnerProfile contact, Partner record)
    {
        if (!State.PartnerReunions.Add(contact.Id)) return Reply.No("You have already met after the rescue.");
        if (record.LetterRead && Day >= record.CrisisStarts) record.Helped = true;
        var guide = $"reunion:{contact.Id}";
        return NextLostCityForInformant(guide) is null
            ? RememberPartner(contact, "You talk about what happened. The ruin charts they heard about are already known to you.")
            : GrantLostCityPiece(guide, $"{contact.Name} at the reunion in {PlaceName(contact.Port)}", mission: true, gift: true);
    }
}
