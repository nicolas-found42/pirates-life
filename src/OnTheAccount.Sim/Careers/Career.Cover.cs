namespace OnTheAccount.Sim;

public sealed partial class Career
{
    private sealed class CoverVisit(string harbour, ShoreCover guise)
    {
        public string Harbour { get; } = harbour;
        public ShoreCover Guise { get; } = guise;
        public ShoreArrest? Arrest { get; set; }
        public int Provisions { get; set; }
        public bool HeardNews { get; set; }
        public bool HeardTavern { get; set; }
    }

    private CoverVisit? cover;
    public bool UnderCover => cover is not null;
    public string? CoverPort => cover is { Arrest: null } visit ? visit.Harbour : null;
    public ShoreCover? CoverGuise => cover?.Guise;
    public int CoverProvisionsBought => cover?.Provisions ?? 0;
    public double CoverProvisionsPremium => .25 - .10 * Tier(Gear.Disguise);
    public ShoreArrest? ArrestAshore => cover?.Arrest;
    public bool CanVisitContactsUnderCover => cover is { Arrest: null, Guise: ShoreCover.Fisherman };

    public static double CoverBribeReduction(ShoreBribe bribe) => bribe switch
    {
        ShoreBribe.Discreet => .09,
        ShoreBribe.Generous => .19,
        _ => 0,
    };

    public static IReadOnlyList<CoverDoor> CoverDoors(ShoreCover guise) => guise switch
    {
        ShoreCover.Merchant =>
        [
            new("Merchant", true, "Buy up to 3 t of provisions"),
            new("Tavern", true, "One report & Good Intent tavern leads"),
            new("Governor", false, "Requires Envoy cover"),
            new("Harbour pilot", false, "Requires Fisherman cover"),
        ],
        ShoreCover.Fisherman =>
        [
            new("Tavern", true, "One report & Good Intent tavern leads"),
            new("Harbour pilot", true, "One harbour report & contacts"),
            new("Governor", false, "Requires Envoy cover"),
            new("Merchant", false, "Requires Merchant cover"),
        ],
        _ =>
        [
            new("Governor", true, "War news, one report & Good Intent governor leads"),
            new("Tavern", false, "Requires Merchant or Fisherman cover"),
            new("Merchant", false, "Requires Merchant cover"),
            new("Harbour pilot", false, "Requires Fisherman cover"),
        ],
    };

    public CoverGuidance? DescribeCover(ShoreCover guise, ShoreWatch watch, ShoreBribe bribe, ShorePassage passage = ShorePassage.Quay)
    {
        if (PlanCover(guise, watch, bribe, passage) is not { } plan) return null;
        var town = State.Ports[plan.Harbour];
        var band = plan.Exposure switch
        {
            < .20 => "LOW",
            < .40 => "MODERATE",
            < .60 => "HIGH",
            _ => "SEVERE",
        };
        var watchful = Math.Min(.24, town.Fort / 700.0 + town.Garrison / 6000.0 + town.Inspection * .012);
        var watchSummary = $"Risk band: {band} ({plan.Exposure:P1}, bounds 5%–85%) · Garrison {town.Garrison}, fort {town.Fort}, inspection {town.Inspection} (watchfulness +{watchful:P1}, max +24%) · Difficulty {State.Difficulty} ({DifficultyPressure:+0.#%;-0.#%;0%}).";
        var laneDelta = watch == ShoreWatch.Night ? "−11 pts at night" : "−6 pts by day";
        var routePreview = passage == ShorePassage.BackLane
            ? $"Back lane active ({laneDelta}, +6 hours vs quay). Planning route — no mid-street hide, wall climb or sentry knockout."
            : $"Quay active (fastest route). Switching to the back lane trims exposure ({laneDelta}) for +6 hours.";
        const string commitRule = "Committing rolls exposure once immediately (no mid-street evasion if seen) and raises harbour inspection by +2.";
        var discoveryRule = guise == ShoreCover.Envoy
            ? "If discovered (Envoy): immediate arrest, +3 extra inspection (+5 total), −8 standing, 420-peso ransom, 56 days jail (240 seized), −20% harder escape run."
            : "If discovered (Merchant/Fisherman): immediate arrest, +3 extra inspection (+5 total), −4 standing, 180-peso ransom, 28 days jail (90 seized); one escape run offered (back-lane relief waits 6h for +14%).";
        const string exitHint = "[Exit] Choose 'Slip back to the ship' (or press Esc) to leave once ashore and return straight to sea.";
        return new CoverGuidance(band, watchSummary, routePreview, commitRule, discoveryRule, CoverDoors(guise), exitHint);
    }
    public bool CanVisitUnderCover(Giver giver) => cover is { Arrest: null } visit && (visit.Guise, giver) switch
    {
        (ShoreCover.Merchant, Giver.Merchant or Giver.Tavern) => true,
        (ShoreCover.Fisherman, Giver.Tavern) => true,
        (ShoreCover.Envoy, Giver.Governor) => true,
        _ => false,
    };

    public CoverPlan? PlanCover(ShoreCover guise, ShoreWatch watch, ShoreBribe bribe, ShorePassage passage = ShorePassage.Quay)
    {
        if (UnderCover || ClosedHarbour is not { } port || Player.Fate != Fate.Afloat ||
            !Enum.IsDefined(guise) || !Enum.IsDefined(watch) || !Enum.IsDefined(bribe) || !Enum.IsDefined(passage)) return null;

        var papers = (guise, watch) switch
        {
            (ShoreCover.Merchant, ShoreWatch.Daylight) => .34,
            (ShoreCover.Merchant, ShoreWatch.Night) => .17,
            (ShoreCover.Fisherman, ShoreWatch.Daylight) => .15,
            (ShoreCover.Fisherman, ShoreWatch.Night) => .11,
            (ShoreCover.Envoy, ShoreWatch.Daylight) => .20,
            _ => .37,
        };
        var town = State.Ports[port];
        var wanted = Hostile(RulerOf(port)) ? .10 + State.Renown.Fear * .001 : .025;
        var watchful = Math.Min(.24, town.Fort / 700.0 + town.Garrison / 6000.0 + town.Inspection * .012);
        var hush = bribe switch { ShoreBribe.Discreet => .09, ShoreBribe.Generous => .19, _ => 0 };
        var disguise = guise == ShoreCover.Merchant ? .07 * Tier(Gear.Disguise) : 0;
        var lane = passage == ShorePassage.BackLane;
        var exposure = !lane ? 0 : watch == ShoreWatch.Night ? -.11 : -.06;
        return new(port, Math.Clamp(papers + exposure + wanted + watchful - hush - disguise - (HasSpecialty(Specialty.Cunning) ? .08 : 0) + DifficultyPressure, .05, .85), (watch == ShoreWatch.Night ? .5 : .25) + (lane ? .25 : 0),
            Purse < (int)bribe ? "There is too little money for the bribe." : null);
    }

    public Reply EnterUnderCover(ShoreCover guise, ShoreWatch watch, ShoreBribe bribe, ShorePassage passage = ShorePassage.Quay)
    {
        if (PlanCover(guise, watch, bribe, passage) is not { } plan) return Reply.No("There is no closed harbour to slip into here.");
        if (plan.Blocked is { } why) return Reply.No(why);

        var port = plan.Harbour;
        var town = State.Ports[port];
        Spend((int)bribe);
        cover = new(port, guise);
        town.Inspection += 2;
        var caught = luck.Chance(plan.Exposure);
        if (caught)
        {
            town.Inspection += 3;
            var harsh = guise == ShoreCover.Envoy;
            var wounded = WoundDays > 0;
            var escape = (watch == ShoreWatch.Night ? .70 : .48) - (harsh ? .20 : 0) - (wounded ? .16 : 0);
            cover.Arrest = new(escape, harsh ? 420 : 180, harsh ? 56 : 28, harsh ? 240 : 90, false, wounded);
            Offend(RulerOf(port), harsh ? 8 : 4, $"The watch saw through your disguise at {PlaceName(port)}", rewardEnemies: false);
        }

        Pass(plan.Delay);
        if (caught) return Reply.No("The watch knows your face. They have called for the guard.");
        var text = $"You slipped into {PlaceName(port)}. The ship is waiting for your return.";
        Note(LogKind.Port, text);
        return Reply.Yes(text);
    }

    public CoverPurchase? QuoteCoverProvisions()
    {
        if (!CanVisitUnderCover(Giver.Merchant)) return null;
        var visit = cover!;
        var town = State.Ports[visit.Harbour];
        var premium = .25 - .10 * Tier(Gear.Disguise);
        var price = Math.Ceiling(PriceAt(visit.Harbour, Good.Provisions, town.Stores[Good.Provisions]) * (1 + premium));
        var reason = visit.Provisions >= 3 ? "The boat has no room for more than three tons."
            : Room < 1 ? "Your own hold is full."
            : town.Stores[Good.Provisions] < 1 ? "There are no provisions to spare."
            : Purse < price ? "You cannot pay for it." : null;
        return new(price, reason);
    }

    public Reply BuyCoverProvisions()
    {
        if (QuoteCoverProvisions() is not { } quote) return Reply.No("Your cover will not take you to the merchant.");
        if (quote.Blocked is { } why) return Reply.No(why);
        var visit = cover!;
        var town = State.Ports[visit.Harbour];
        Spend(quote.Cost);
        town.Purse += quote.Cost;
        town.Stores[Good.Provisions]--;
        Company.Cargo[Good.Provisions]++;
        visit.Provisions++;
        town.Drawn[Good.Provisions] = Day;
        foreach (var mission in Asked(Good.Provisions).Where(m => m.To == visit.Harbour)) mission.Drawn++;
        var text = $"The merchant sends a ton of provisions to the boat for {quote.Cost:0} pesos.";
        Note(LogKind.Trade, text);
        return Reply.Yes(text);
    }

    public Reply AskCoverNews()
    {
        if (cover is not { Arrest: null } visit) return Reply.No("You have not got into town.");
        if (visit.Guise == ShoreCover.Merchant) return AskCoverTavernNews();
        if (visit.HeardNews) return Reply.No("You have heard all there is for this visit.");
        visit.HeardNews = true;
        if (visit.Guise == ShoreCover.Envoy)
        {
            HearOfWars(visit.Harbour);
            var source = State.Ports[visit.Harbour].Governor;
            Keep(State.Notebook, WriteReport(visit.Harbour, source));
            return Reply.Yes($"{source} receives your papers. The governor's report is in your chart.");
        }
        var pilot = $"A pilot at {PlaceName(visit.Harbour)}";
        Keep(State.Notebook, WriteReport(visit.Harbour, pilot));
        return Reply.Yes("A pilot speaks while you mend your nets. The harbour report is in your chart.");
    }

    public Reply AskCoverTavernNews()
    {
        if (!CanVisitUnderCover(Giver.Tavern)) return Reply.No("Your cover will not take you to the tavern.");
        var visit = cover!;
        if (visit.HeardTavern) return Reply.No("You have heard all the tavern has for this visit.");
        visit.HeardTavern = true;
        if (State.Ports[visit.Harbour].Post.Values.MaxBy(r => r.Day) is not { } report)
            return Reply.Yes("The tavern has heard no report from another port lately.");
        Keep(State.Notebook, report);
        return Reply.Yes($"At the tavern you hear what the {report.Source} carried from {PlaceName(report.Origin)}. Look in your chart.");
    }

    public int? LockpickDays => ArrestAshore is { } arrest ? Tier(Gear.Lockpicks) switch
    {
        1 => arrest.JailDays / 2,
        2 => arrest.JailDays / 4,
        _ => null,
    } : null;

    public double EscapeChance(EscapePassage passage) => ArrestAshore is { } arrest
        ? Math.Clamp(arrest.ChanceToEscape + (passage == EscapePassage.WaitForRelief ? .14 : 0), .05, .95) : 0;

    public Reply ResolveArrest(ArrestChoice choice, EscapePassage passage = EscapePassage.Quay)
    {
        if (cover is not { Arrest: { } arrest } visit) return Reply.No("You are not under arrest.");
        var town = State.Ports[visit.Harbour];
        string result;
        switch (choice)
        {
            case ArrestChoice.Run when !arrest.TriedToRun:
                if (!Enum.IsDefined(passage)) return Reply.No("Choose a way back to the boat.");
                if (passage == EscapePassage.WaitForRelief) Pass(.25);
                if (!luck.Chance(EscapeChance(passage)))
                {
                    visit.Arrest = arrest with { TriedToRun = true };
                    WoundCaptain("trying to outrun the guard");
                    return Reply.No("The guard catches you at the quay. They have barred the way to the boat.");
                }
                result = passage == EscapePassage.WaitForRelief
                    ? "Their relief arrives arguing over the keys. You make it to the boat down the back lane."
                    : "You reach the boat before the watch shuts the quay.";
                break;
            case ArrestChoice.Ransom when Purse >= arrest.Ransom:
                Spend(arrest.Ransom);
                town.Purse += arrest.Ransom;
                result = $"The keeper takes {arrest.Ransom} pesos and lets you out the side gate.";
                break;
            case ArrestChoice.PickLock when LockpickDays is { } days:
                Pass(days);
                result = $"After {days} days you open the cell door and return to your ship.";
                break;
            case ArrestChoice.PickLock:
                return Reply.No("You have no tools for the cell lock.");
            case ArrestChoice.Wait:
                var seized = Math.Min(Purse, arrest.Seized);
                Spend(seized);
                town.Purse += seized;
                Pass(arrest.JailDays);
                result = $"After {arrest.JailDays} days in jail, you return to your ship. The watch kept {seized:0} pesos.";
                break;
            case ArrestChoice.Ransom:
                return Reply.No("You cannot pay that ransom.");
            default:
                return Reply.No("The way to the boat is blocked.");
        }

        cover = null;
        Note(LogKind.Port, result);
        return Reply.Yes(result);
    }

    public Reply LeaveCover()
    {
        if (cover is not { Arrest: null }) return Reply.No("You have to settle with the watch first.");
        cover = null;
        return Reply.Yes("You make it back to your ship.");
    }
}
