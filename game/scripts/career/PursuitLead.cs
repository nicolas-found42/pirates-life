using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>A reported voyage, using the announced endpoints even when the ship is over the horizon.</summary>
internal sealed record PursuitLead(Vessel Vessel, string From, string To, string Harbour, string Title)
{
    internal BarmaidLead? Sighting { get; init; }

    internal static IEnumerable<PursuitLead> Reports(Career career)
    {
        if (career.ActiveKidnapping is { LeadGiven: true } kidnap && career.MendozaVessel is { Lying: false } mendoza)
        {
            var victim = career.Rules.Data.Partners.FirstOrDefault(p => p.Id == kidnap.PartnerId)?.Name ?? "your sweetheart";
            yield return Report(career, mendoza, $"{kidnap.CaptorName} · rescue {victim}");
        }
        if (career.PayShip is { Lying: false } payShip)
            yield return Report(career, payShip, "Paymaster's ship");
        foreach (var fugitive in career.FugitivePursuits.Where(ship => !ship.Lying))
            yield return Report(career, fugitive, "Fugitive's ship");
        foreach (var lead in career.CurrentTavernReports)
        {
            var vessel = career.State.Vessels.First(ship => ship.Id == lead.VesselId);
            yield return Report(career, vessel, lead.Detail) with { Sighting = lead };
        }
    }

    private static PursuitLead Report(Career career, Vessel vessel, string title)
    {
        var chart = career.Rules.Chart;
        var end = vessel.To;
        var harbour = chart.Map.Harbours.ContainsKey(end) ? end
            : chart.Map.Harbours.MinBy(p => (p.Value.Anchorage() - chart.Places[end]).Length).Key;
        return new PursuitLead(vessel, vessel.From, end, harbour, title);
    }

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
