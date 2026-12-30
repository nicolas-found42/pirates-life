using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>A reported voyage, using the announced endpoints even when the ship is over the horizon.</summary>
internal sealed record PursuitLead(Vessel Vessel, string From, string To, string Harbour, string Title)
{
    internal BarmaidLead? Sighting { get; init; }

    internal static IEnumerable<PursuitLead> Reports(Career career) =>
        career.ActivePursuitTracks().Select(t => new PursuitLead(t.Vessel, t.From, t.To, t.Harbour, t.Title) { Sighting = t.Sighting });

    internal static string? Sighted(CareerStage stage, Ship ship, Vessel vessel)
    {
        if (ship.Fate == Fate.Sunk || stage.Gap(ship) >= stage.Sight) return null;
        if (stage.Career.IsMendozaShip(vessel)) return $"{Career.MendozaName}’s flagship";
        if (ReferenceEquals(vessel, stage.Career.PayShip)) return "Paymaster's ship";
        if (stage.Career.ReturningCharter(vessel)) return "Leaving under safe conduct";
        if (stage.Career.IsFugitiveShip(vessel)) return "Fugitive's ship";
        if (ReferenceEquals(vessel, stage.Career.AccountHunter)) return "Subscribers' hunter";
        foreach (var lead in stage.Career.State.TavernReports)
            if (lead.VesselId == vessel.Id && stage.Career.IsBarmaidLeadCurrent(lead))
                return BarmaidSheet.Subject(lead.Kind);
        return null;
    }
}
