namespace OnTheAccount.Sim;

public enum BarmaidLeadKind { Cargo, Transport, Pirate, Specialist }

/// <summary>A tavern report records a sighting. It does not track a ship after it leaves.</summary>
public sealed record BarmaidLead(BarmaidLeadKind Kind, int VesselId, string Ship, string ShipType, string From, string To,
    Vec2 Position, double Day, double SailsOn, string Detail, string? Passenger = null, Consignment Transport = Consignment.None)
{
    public Good? Cargo { get; init; }
    public double? Quantity { get; init; }
    public int? EstimatedGold { get; init; }
    public int? RivalRank { get; init; }
    public string? RivalId { get; init; }
}

public sealed partial class Career
{
    private const double BarmaidReportDays = 30;

    public IReadOnlyList<BarmaidLead> BarmaidLeads()
    {
        if (BartenderPort is not { } port || !IsPort(port)) return [];

        var here = Rules.Chart.Aim(port);
        var local = State.Vessels.Where(v => CanReport(v) && (v.Position - here).Length <= Work.Reach)
            .OrderBy(v => (v.Position - here).Length).ThenBy(v => v.Id).ToArray();
        List<BarmaidLead> leads = [];
        var cargo = local.Where(v => NotableCargo(v) is not null && CanReach(v, port))
            .MaxBy(v => Worth(v.Cargo) / (1 + (v.Position - here).Length / Work.Reach));
        if (cargo is not null && NotableCargo(cargo) is { } good)
        {
            var quantity = cargo.Cargo[good];
            var name = Rules.Data.Goods[good].Name.ToLowerInvariant();
            var estValue = Math.Max(50, (int)Math.Round(quantity * Rules.Data.Goods[good].Price / 50.0) * 50);
            var report = Describe(cargo, BarmaidLeadKind.Cargo, $"Her cargo includes about {quantity:0} tons of {name} (worth roughly {estValue:N0} pesos).");
            leads.Add(report with { Cargo = good, Quantity = quantity });
        }

        var transport = local.FirstOrDefault(v => TransportOrder(v) != Consignment.None && CanReach(v, port));
        if (transport is not null)
        {
            var order = TransportOrder(transport);
            var detail = order switch
            {
                Consignment.Treasure => $"Sailing as an independent treasure ship (~{Math.Max(50, (int)Math.Round(transport.Gold / 50.0) * 50):N0} pesos aboard).",
                Consignment.Smuggler => "Running a wartime blockade as a smuggler.",
                _ => $"Carrying {Purpose(transport)}.",
            };
            leads.Add(Describe(transport, BarmaidLeadKind.Transport, detail, transport: order));
        }

        var pirate = local.FirstOrDefault(v => v.Trade == Trade.Pirate);
        if (pirate is not null)
        {
            if (RivalOf(pirate) is { } rival)
            {
                var rank = RivalNotorietyRank(rival);
                var gold = EstimateRivalGold(rival);
                var rankTag = rank is { } r ? $" (#{r} among the Top Ten)" : "";
                var vault = gold > 0 ? $", carrying roughly {gold:N0} pesos aboard." : ", sailing light with little gold aboard.";
                var warning = $"Captained by {Profile(rival).Name}{rankTag}{vault}";
                leads.Add(Describe(pirate, BarmaidLeadKind.Pirate, warning) with
                {
                    EstimatedGold = gold,
                    RivalRank = rank,
                    RivalId = rival.Id,
                });
            }
            else
            {
                var gold = pirate.Gold < 1 ? 0 : Math.Max(50, (int)Math.Round(pirate.Gold / 50.0) * 50);
                var vault = gold > 0 ? $", carrying roughly {gold:N0} pesos aboard." : ", sailing light with little gold aboard.";
                leads.Add(Describe(pirate, BarmaidLeadKind.Pirate, $"A pirate reported in local waters{vault}") with
                {
                    EstimatedGold = gold,
                });
            }
        }

        var specialist = local.Where(v => v.Passenger is not null && CanReach(v, port))
            .Select(v => (Vessel: v, Officer: SpecialistAboard(v)))
            .Where(pair => pair.Officer is not null)
            .OrderBy(pair => State.Officers.Any(o => o.Job == pair.Officer!.Job))
            .FirstOrDefault();
        if (specialist.Officer is { } officer)
        {
            var detail = $"Carrying {officer.Name}, a {Duty(officer.Job)}.";
            detail += NoOfficerPlace(officer.Job) is { } blocked ? $" {blocked}" : " You have a vacant place for this trade.";
            leads.Add(Describe(specialist.Vessel, BarmaidLeadKind.Specialist, detail, passenger: officer.Id));
        }
        return leads;
    }

    /// <summary>Tavern warning pointing the captain to their worst hostile crown bounty in Ship's papers.</summary>
    public string? TavernBountyWarning()
    {
        if (!CanConsultBartender) return null;
        var hostile = Crowns.Where(Hostile)
            .OrderByDescending(Bounty)
            .ThenBy(n => State.Standing[n])
            .ThenBy(n => n)
            .ToArray();
        if (hostile.Length == 0) return null;
        var worst = hostile[0];
        return $"Word on the quay: {Of(worst)} has {Bounty(worst):N0} pesos on your head. Check Nations in Ship’s papers for hunter sightings and ways to make amends.";
    }

    public string BarmaidLeadText(BarmaidLead lead) =>
        $"{lead.Ship}, {lead.ShipType}, was seen off {Nearest(lead.Position)} on {ReportDay(lead.Day):d MMM yyyy}, "
        + $"bound for {PlaceName(lead.To)}. {lead.Detail}";

    /// <summary>
    /// True while a recorded sighting is within 30 days and still matches the vessel's live voyage.
    /// Cargo sightings enforce a minimum-quantity rule (&gt;= reported tons): unloading or reducing the
    /// named lot below the sighted tonnage invalidates the report, while any additional tonnage keeps
    /// the sighting current until replaced by a fresher lead from <see cref="BarmaidLeads"/>.
    /// </summary>
    public bool IsBarmaidLeadCurrent(BarmaidLead lead)
    {
        if (Day - lead.Day is < 0 or > BarmaidReportDays) return false;
        foreach (var vessel in State.Vessels)
        {
            if (vessel.Id != lead.VesselId) continue;
            if (!CanReport(vessel) || vessel.SailsOn != lead.SailsOn || vessel.From != lead.From ||
                vessel.To != lead.To || vessel.Name != lead.Ship)
                return false;

            return lead.Kind switch
            {
                BarmaidLeadKind.Cargo => lead.Cargo is { } good && lead.Quantity is { } tons && vessel.Cargo.GetValueOrDefault(good) >= tons,
                BarmaidLeadKind.Transport => lead.Transport != Consignment.None && TransportOrder(vessel) == lead.Transport,
                BarmaidLeadKind.Pirate => vessel.Trade == Trade.Pirate,
                BarmaidLeadKind.Specialist => lead.Passenger is not null && vessel.Passenger == lead.Passenger,
                _ => false,
            };
        }

        return false;
    }

    private bool CanReport(Vessel vessel) => !vessel.Lying && !vessel.Spared && vessel.Way.Length > 1
        && vessel.Id != State.Consort?.Vessel && Spoils?.Vessel != vessel
        && Concerning(vessel) is not { Kind: Errand.Escort };

    // A ship across a headland can be close as the crow flies and weeks away by sea.
    // Offer nearby traffic or a voyage on which we have a head start to the destination.
    private bool CanReach(Vessel vessel, string port) =>
        Sailing(vessel.Position, port) <= Work.Company ||
        Sailing(vessel.Position, vessel.To) > Sailing(port, vessel.To) + 300;

    private Good? NotableCargo(Vessel vessel) => vessel.Trade != Trade.Merchant ? null : vessel.Cargo
        .Where(pair => pair.Value >= 1 && pair.Value * Rules.Data.Goods[pair.Key].Price >= 100)
        .OrderByDescending(pair => pair.Value * Rules.Data.Goods[pair.Key].Price)
        .ThenBy(pair => pair.Key)
        .Select(pair => (Good?)pair.Key)
        .FirstOrDefault();

    private static Consignment TransportOrder(Vessel vessel) => vessel.Dispatch is { } orders
        && orders.Destination == vessel.To && orders.Purpose is Consignment.Soldiers or Consignment.Settlers or Consignment.Payroll or Consignment.Treasure or Consignment.Smuggler
        ? orders.Purpose : Consignment.None;

    private BarmaidLead Describe(Vessel vessel, BarmaidLeadKind kind, string detail, string? passenger = null,
        Consignment transport = Consignment.None) => new(kind, vessel.Id, vessel.Name, Sort(vessel), vessel.From, vessel.To,
        vessel.Position, Day, vessel.SailsOn, detail, passenger, transport);
}
