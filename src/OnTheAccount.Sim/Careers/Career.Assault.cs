namespace OnTheAccount.Sim;

/// <summary>What the captain can learn about a town and the hands available to take it.</summary>
public sealed record AssaultBrief(
    string Port, Nation Nation, int Garrison, int Fort, double Readiness, bool Plans, int PlansPrice, int LandableCrew,
    string? EntryBlocked, string? PlansBlocked, int TownFunds, int DaysUntilSafeToRaid, string Weakness,
    bool TruceActive = false);

public sealed partial class Career
{
    public const int MinimumLandingHands = 18;
    public const int AssaultRecoveryDays = 90;

    /// <summary>A town's preparations, including the reasons the captain cannot act from here.</summary>
    public AssaultBrief? AssaultAt(string port)
    {
        if (!AssaultTarget(port)) return null;
        var town = State.Ports[port];
        var readiness = DefenceReadiness(port);
        var hands = LandingCrews().Sum(c => c.Hands);
        var blocked = AssaultRestricted(port) ?? (town.Fort > 0 ? CannotBombard(port) : CannotLand(port, hands));
        return new(port, Town(port).Nation, town.Garrison, town.Fort, readiness, town.AssaultPlans, PlansPrice(town), hands,
            blocked, CannotBuyPlans(port), Treasury(town), Math.Max(0, (int)Math.Ceiling(town.AssaultUntil - Day)),
            readiness < 0.99 ? "Recent losses of soldiers, stores or payroll have weakened the garrison." : "The garrison is in good order.",
            UnderTruce(port));
    }

    private bool AssaultTarget(string port) => IsPort(port) && !Town(port).Haven && IsCrown(Town(port).Nation);

    /// <summary>Guards the actions shared by naval bombardment and landing.</summary>
    private string? AssaultRestricted(string port)
    {
        if (!AssaultTarget(port)) return "There is no crown town to take there.";
        if (!AtSea || World.Engagement is not null || Player.Fate != Fate.Afloat) return "Finish what you are doing before attacking a town.";
        if (UnderTruce(port)) return "You are sailing here under a truce.";
        if (State.Ports[port].AssaultUntil > Day)
            return $"The town is on its guard after your last attack. Wait {Math.Ceiling(State.Ports[port].AssaultUntil - Day):0} days.";
        return null;
    }

    private string? CannotLand(string port, int hands)
    {
        if (Offing != port) return "Bring the flagship into the anchorage before sending boats ashore.";
        if (hands < MinimumLandingHands) return $"You need {MinimumLandingHands} hands for a landing, besides the crews needed to sail your ships.";
        return null;
    }

    private static int PlansPrice(Port town) => Math.Clamp(120 + 4 * town.Fort + town.Garrison, 150, 1200);
    private static int Treasury(Port port) => (int)Math.Floor(Math.Max(0, Math.Min(port.Purse, port.Wealth)));

    private string? CannotBuyPlans(string port)
    {
        var town = State.Ports[port];
        if (town.AssaultPlans) return "You already have the plans.";
        if (Scene is not null || Spoils is not null || World.Engagement is not null || Player.Fate != Fate.Afloat)
            return "Finish what you are doing before looking for plans.";

        var here = Player.Position;
        var anchorage = Rules.Chart.Map.Harbours[port].Anchorage();
        var range = (anchorage - here).Length;
        var contact = State.InPort is null && range <= 600
            || range <= 950 && State.InPort is { } contactPort && contactPort != port
                && Town(contactPort).Nation != Town(port).Nation && Refusal(contactPort) is null;
        if (!contact) return "Ask a pilot near the town or go to a nearby friendly tavern.";
        var price = PlansPrice(town);
        return Purse < price ? $"The plans cost {price:N0} pesos. You have {Purse:N0}." : null;
    }

    public Reply BuyAssaultPlans(string port)
    {
        if (!AssaultTarget(port)) return Reply.No("There is no crown town to take there.");
        if (CannotBuyPlans(port) is { } why) return Reply.No(why);
        var town = State.Ports[port];
        var price = PlansPrice(town);
        Spend(price);
        town.AssaultPlans = true;
        var news = $"You paid {price:N0} pesos for a drawing of the batteries, walls and streets of {PlaceName(port)}.";
        Note(LogKind.Port, news);
        return Reply.Yes(news);
    }

    /// <summary>Fight the guns at sea first. Return to the harbour mouth to land once they are silent.</summary>
    public Reply BeginAssault(string port)
    {
        if (AssaultRestricted(port) is { } blocked) return Reply.No(blocked);
        var town = State.Ports[port];
        if (town.Fort > 0) return Bombard(port);

        var crews = LandingCrews();
        var hands = crews.Sum(c => c.Hands);
        if (CannotLand(port, hands) is { } why) return Reply.No(why);

        return OpenLanding(port, crews);
    }

    private Reply OpenLanding(string port, LandingCrew[] crews, bool byLand = false)
    {
        var town = State.Ports[port];
        var hands = crews.Sum(c => c.Hands);
        var nation = Town(port).Nation;
        var place = PlaceName(port);
        var strength = BoardingStrength * (0.60 + Company.Morale / 175);
        var resistance = DefenceReadiness(port) * (byLand && town.Fort > 0 ? 1.18 : 1);
        Scene = new TownLanding(place, town.Garrison, resistance, hands, strength, town.AssaultPlans, luck, () => AttackTown(port),
            (result, recovery) => AssaultTerms(port, result, recovery), ParseTerms,
            (result, term, key, recovery) => SettleAssault(port, nation, crews, result, term, key, recovery), byLand, liveFort: town.Fort > 0).Open();
        return Reply.Yes(byLand ? $"You reach the roads above {place}." : $"The boats are ready at {place}.");
    }

    public TownVictory? LastTownVictory { get; private set; }

    public void DismissTownVictory() => LastTownVictory = null;

    /// <summary>The first attack breaks promises and warns its ruler, whether or not anybody lands.</summary>
    private void AttackTown(string port)
    {
        var town = State.Ports[port];
        var nation = Town(port).Nation;
        if (ConsortShip?.Nation == nation) Dismiss();
        if (town.AssaultAlarmUntil > Day && !HasPardon(nation)) return;
        town.AssaultAlarmUntil = Day + 21;
        var why = $"You attacked the defences at {PlaceName(port)}";
        Offend(nation, Rules.Data.Standing.Attack * 1.5, why);
        Alarm(nation, Rules.Chart.Places[port]);
        Record(town, "An attack from the sea");
        Note(LogKind.Battle, $"{why}.");
    }

    private SceneStep AssaultTerms(string port, LandingResult result, double recovery)
    {
        var town = State.Ports[port];
        var nation = Town(port).Nation;
        var capture = Rules.Data.Standing.Capture;
        var supporters = CanChangeRuler(port) ? Crowns.Where(c => c != nation && !Hostile(c) && AtWar(c, nation)).ToArray() : [];
        var required = (int)Math.Ceiling(1.5 * town.Garrison);
        var closed = !result.Decisive(town.Garrison) ? $"{result.Survivors} hands are left. You need at least {required} to change the ruler."
            : !CanChangeRuler(port) ? $"{PlaceName(port)} is {The(nation)}'s last harbour."
            : supporters.Length == 0 ? "No crown willing to deal with you is at war with this town's ruler." : null;
        var treasury = Treasury(town);
        var share = (double)result.Survivors / result.Party.Total;
        var silver = PlunderFrom(town, recovery);
        var ransom = RansomFrom(town, result);
        var ransomWord = WordAfter(Rules.Data.Renown.TermsKept) - State.Renown.Word;
        var plunderFear = FearAfter(Rules.Data.Renown.Taken) - State.Renown.Fear;
        var availableStores = Goods.Sum(good => Math.Floor(town.Stores[good] * recovery * .15));
        var loadableStores = Math.Min(Room, availableStores);
        var roomNote = Room < availableStores ? $" ({availableStores:0.#} t available; hold has {Room:0.#} t free)" : "";
        var plunderDelta = LowerDelta(nation, capture * 2);
        var ransomDelta = LowerDelta(nation, capture * 1.15);
        var transferOffence = LowerDelta(nation, capture * 3);
        var remainingDefenders = Math.Max(0, town.Garrison - result.GarrisonLosses);
        List<SceneChoice> choices =
        [
            new("plunder", $"Plunder the town · {silver:N0} pesos",
                $"Load up to {loadableStores:0.#} tons of stores{roomNote}. Remaining town wealth falls by 18% regardless of ruler, prices are disrupted for at least 25 days, {Of(nation)} standing {plunderDelta:+0.#;-0.#;0}, Fear +{plunderFear:0.#}. {AssaultRecoveryDays}-day guard lock.",
                Workings: $"Per-good cap floor(stock × {recovery:P0} recovery × 15%): {availableStores:0.#} t available, {loadableStores:0.#} t fit in {Room:0.#} t free hold. Uniform −18% post-payment wealth cut (no crown exemption); ≥25-day price disruption."),
            new("ransom", $"Take a ransom · {ransom:N0} pesos",
                $"Leave the stores and trade intact with no 18% sack wealth cut, and keep the current ruler. {Of(nation)} standing {ransomDelta:+0.#;-0.#;0} (less than a sack). Word +{ransomWord:0.#}. Exact-peso truncation (not rounded to hundreds); {AssaultRecoveryDays}-day guard lock.",
                Workings: $"floor(min(purse {town.Purse:N0}, wealth {town.Wealth:N0}) = {treasury:N0}) × (33% + 12% × {share:P0} survivors), truncated to whole pesos = {ransom:N0}. Stores untouched."),
        ];
        if (supporters.Length == 0)
            choices.Add(new("new-ruler", "Name a new ruler · 0 pesos",
                $"No payment or goods (forgoes {ransom:N0} pesos ransom or {silver:N0} pesos plunder). Occupation requires at least {required} surviving hands (1.5× original garrison of {town.Garrison}).",
                Workings: $"Occupation bar: {result.Survivors} of {required} surviving hands required (1.5× original garrison of {town.Garrison}). Transfer pays 0 cash and omits the 18% plunder wealth cut.",
                Closed: closed));
        else
            foreach (var crown in supporters)
            {
                var patronGain = TransferPatronDelta(nation, crown, capture);
                choices.Add(new($"ruler-{crown}", $"Hand the town to {The(crown)} · 0 pesos",
                    $"No payment or goods (forgoes {ransom:N0} pesos ransom or {silver:N0} pesos plunder). {Of(crown)} holds the town; standing improves ({patronGain:+0.#;-0.#;0}) with them and falls ({transferOffence:+0.#;-0.#;0}) with {Of(nation)}. No 18% sack wealth cut. {AssaultRecoveryDays}-day guard lock.",
                    Workings: $"Occupation bar: {result.Survivors} of {required} surviving hands required (1.5× original garrison of {town.Garrison}). Transfer pays 0 cash and omits the 18% plunder wealth cut and 25-day disruption for any successor.",
                    Closed: closed));
            }
        return new("Set terms", $"The garrison at {PlaceName(port)} has given way ({result.GarrisonLosses} defenders fell; {remainingDefenders} remain for the next visit). {result.Survivors} of the {result.Party.Total} who landed are still standing (occupation requires {required}). You decide what follows.", choices);
    }

    private static TownTerms ParseTerms(string key) => key switch
    {
        "plunder" => TownTerms.Plunder,
        "ransom" => TownTerms.Ransom,
        _ when key.StartsWith("ruler-", StringComparison.Ordinal) => TownTerms.NewRuler,
        _ => TownTerms.Withdraw,
    };

    private static int PlunderFrom(Port town, double recovery) => (int)(Treasury(town) * (0.2 + 0.5 * recovery));

    private static int RansomFrom(Port town, LandingResult result) => (int)(Treasury(town) * (0.33 + 0.12 * result.Survivors / result.Party.Total));

    private void SettleAssault(string port, Nation previous, LandingCrew[] crews, LandingResult result, TownTerms term, string key, double recovery)
    {
        var town = State.Ports[port];
        var place = PlaceName(port);
        CountLandingCasualties(crews, result.Casualties);
        var decisive = result.Decisive(town.Garrison);
        town.Garrison = Math.Max(0, town.Garrison - result.GarrisonLosses);
        town.AssaultUntil = Day + AssaultRecoveryDays;

        var capture = Rules.Data.Standing.Capture;
        string outcome;
        switch (term)
        {
            case TownTerms.Plunder:
                var plunder = CollectAssaultPayment(town, PlunderFrom(town, recovery));
                var cargo = TakeFromStores(town, recovery);
                State.Deeds.CitiesSacked++;
                town.Wealth *= 0.82;
                foreach (var good in Goods) town.RaidUntil[good] = Math.Max(town.RaidUntil.GetValueOrDefault(good), Day + 25);
                outcome = $"You plundered {place} for {plunder:N0} pesos and {cargo:0.#} tons of stores";
                Offend(previous, capture * 2, outcome);
                SpreadFear(Rules.Data.Renown.Taken, outcome);
                break;
            case TownTerms.Ransom:
                var ransom = CollectAssaultPayment(town, RansomFrom(town, result));
                State.Deeds.CitiesSacked++;
                outcome = $"You took {ransom:N0} pesos in ransom from {place} and left its stores alone";
                Offend(previous, capture * 1.15, outcome);
                GiveWord(Rules.Data.Renown.TermsKept, "You kept the terms you set for the town");
                break;
            case TownTerms.NewRuler when decisive && CanChangeRuler(port)
                && Enum.TryParse<Nation>(key.AsSpan(6), out var crown) && IsCrown(crown) && crown != previous && AtWar(crown, previous) && !Hostile(crown):
                ChangeRuler(port, crown);
                State.Deeds.CitiesSacked++;
                town.AssaultPlans = false;
                outcome = $"You took {place} from {The(previous)} and handed it to {The(crown)}";
                Offend(previous, capture * 3, outcome);
                Please(crown, capture * 1.25, $"{Of(crown)} thanks you for winning {place}", plain: true);
                break;
            default:
                outcome = result is { Won: false, Withdrew: false } ? $"The garrison repulsed your assault on {place}"
                    : $"You withdrew from {place} without taking it";
                break;
        }

        if (result.Won) Cheer(Rules.Data.Crew.Victory);
        SetSpirits();
        Record(town, outcome);
        Note(LogKind.Battle, $"{outcome}. {result.Casualties} casualties ashore, and {town.Garrison} of the garrison remain.");
        Pass(result.Won ? 3 : 1);
        LastTownVictory = result.Won ? new TownVictory(port, outcome, result.Casualties, result.GarrisonLosses, town.Garrison, result.Survivors, result.Party.Total) : null;
    }

    private int CollectAssaultPayment(Port town, int pesos)
    {
        town.Purse -= pesos;
        town.Wealth -= pesos;
        Company.Chest += pesos;
        State.Deeds.Plunder += pesos;
        return pesos;
    }

    private double TakeFromStores(Port town, double recovery)
    {
        var capacity = Room;
        foreach (var good in Goods)
        {
            var tons = Math.Min(Room, Math.Floor(town.Stores[good] * recovery * 0.15));
            if (tons <= 0) continue;
            Company.Cargo[good] += tons;
            town.Stores[good] -= tons;
        }
        return capacity - Room;
    }

    private sealed record LandingCrew(Ship Ship, Prize? Prize, int Hands);

    private LandingCrew[] LandingCrews()
    {
        List<LandingCrew> crews = [];
        var flagshipHands = (int)(Player.Crew - Flagship.MinCrew);
        if (flagshipHands > 0) crews.Add(new(Player, null, flagshipHands));
        foreach (var prize in State.Prizes)
        {
            if (prize.Order == FleetOrder.Withdraw || World.Find(prize.Ship) is not { Fate: Fate.Afloat } ship
                || (ship.Position - Player.Position).Length > Rules.Data.Meeting.HelpRange) continue;
            var hands = (int)(ship.Crew - ship.Class.MinCrew);
            if (hands > 0) crews.Add(new(ship, prize, hands));
        }
        return [.. crews];
    }

    private void CountLandingCasualties(LandingCrew[] crews, int casualties)
    {
        var hands = crews.Sum(c => c.Hands);
        foreach (var crew in crews)
        {
            var losses = (int)Math.Round(casualties * (double)crew.Hands / hands);
            casualties -= losses;
            hands -= crew.Hands;
            if (losses == 0) continue;
            if (crew.Prize is null) BoardingLosses(losses, "in the landing");
            else
            {
                crew.Ship.Fit(crew: crew.Ship.Crew - losses);
                crew.Prize.Crew = crew.Ship.Crew;
                Mourn(losses);
                Note(LogKind.Crew, $"The {crew.Prize.Name} lost {losses} {(losses == 1 ? "hand" : "hands")} in the landing.");
            }
        }
    }
}
