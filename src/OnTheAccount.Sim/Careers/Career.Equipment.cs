namespace OnTheAccount.Sim;

/// <summary>Personal belongings travel with the captain, even when changing flagship.</summary>
public enum Gear { Spyglass, Rutter, Barometer, Instrument, Disguise, Medicine, Artifact, Relic, Jewelry, Lockpicks, Signal, Sword, Pistol, Armor, Jacket, Shoes, Hat }

public sealed record GearOffer(Gear Kind, int Tier, int Price, string Port, int Month);

public sealed partial class CareerState
{
    // Captains saved before the first traveller arrived have an empty chest.
    public Dictionary<Gear, int> Equipment { get; init; } = [];
}

public sealed partial class Career
{
    public int Tier(Gear kind) => State.Equipment.GetValueOrDefault(kind);

    private sealed record Item(string Basic, string Improved, int Price);
    private static Item Article(Gear kind) => kind switch
    {
        Gear.Spyglass => new("Quality spyglass", "Fine telescope", 240),
        Gear.Rutter => new("Dutch rutter", "Spanish rutter", 180),
        Gear.Barometer => new("Weather glass", "Precision barometer", 210),
        Gear.Instrument => new("Three-stringed fiddle", "Concertina", 190),
        Gear.Disguise => new("False moustache", "Theatrical disguise", 150),
        Gear.Medicine => new("Medicinal herbs", "Healing salve", 200),
        Gear.Artifact => new("Carved pendant", "Ceremonial staff", 160),
        Gear.Relic => new("Gold cross", "Silver reliquary", 180),
        Gear.Jewelry => new("Ruby ring", "Diamond necklace", 280),
        Gear.Lockpicks => new("Lockpicking kit", "Skeleton key", 170),
        Gear.Signal => new("Signalling mirror", "Signal flare", 140),
        Gear.Sword => new("Deck cutlass", "Guarded hanger", 230),
        Gear.Pistol => new("Pocket flintlock", "Officer’s pistol", 250),
        Gear.Armor => new("Leather jack", "Lined brigandine", 240),
        Gear.Jacket => new("Deck coat", "Short sailing jacket", 180),
        Gear.Shoes => new("Town shoes", "Polished shoes", 140),
        Gear.Hat => new("Cockaded hat", "Dress hat", 150),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static string GearName(Gear kind, int tier) => tier switch
    {
        1 => Article(kind).Basic,
        2 => Article(kind).Improved,
        _ => throw new ArgumentOutOfRangeException(nameof(tier)),
    };

    // Reading the menu must never roll the simulation's dice. Rotate four lines
    // per calendar month, with a different starting point in each harbour.
    public IEnumerable<GearOffer> GearOffers()
    {
        if (Retired || GearMarket is not { } market) yield break;
        var port = market.Id;
        var types = Enum.GetValues<Gear>();
        var month = Date.Year * 12 + Date.Month - 1;
        var start = (port.Sum(c => (int)c) + month * 4) % types.Length;
        for (var i = 0; i < 4; i++)
        {
            var kind = types[(start + i) % types.Length];
            var tier = Tier(kind) + 1;
            if (tier <= 2) yield return new GearOffer(kind, tier, GearPrice(kind, tier, market.IsSmall), port, month);
        }
    }

    public (string Id, bool IsSmall)? GearMarket => State.InPort is { } port ? (port, false)
        : VisitingSettlement is { Kind: SettlementKind.European or SettlementKind.Haven } settlement ? (settlement.Mark, true)
        : null;

    private string? TravelerReportSlot => GearMarket is { } market
        ? $"{market.Id}:{Date.Year * 12 + Date.Month - 1}"
        : null;

    /// <summary>Deterministic unreported active city the traveler can share for free once per market-month.</summary>
    public string? TravelerCityReportPort()
    {
        if (Retired || TravelerReportSlot is not { } slot || State.TravelerReportTaken == slot || State.TravelerReportsTaken.Contains(slot)) return null;
        var here = State.InPort;
        var unreported = ActivePorts
            .Where(port => port != here && !State.Notebook.ContainsKey(port))
            .Order(StringComparer.Ordinal)
            .ToArray();
        if (unreported.Length == 0) return null;
        var month = Date.Year * 12 + Date.Month - 1;
        var index = (GearMarket!.Value.Id.Sum(c => (int)c) + month * 7) % unreported.Length;
        return unreported[index];
    }

    /// <summary>Accept the traveler's free remote city report: charges zero gold and marks only the identified city.</summary>
    public Reply AcceptTravelerCityReport()
    {
        if (TravelerCityReportPort() is not { } target)
            return Reply.No("The traveler has no unreported city news to share here this month.");
        var hereName = VisitingSettlement?.Name ?? PlaceName(State.InPort!);
        var report = WriteReport(target, $"A traveler at {hereName}");
        Keep(State.Notebook, report);
        State.TravelerReportTaken = TravelerReportSlot;
        if (TravelerReportSlot is { } takenSlot) State.TravelerReportsTaken.Add(takenSlot);
        Note(LogKind.Trade, $"A traveler at {hereName} shared fresh news of {PlaceName(target)} at no charge.");
        return Reply.Yes($"The traveler marks {PlaceName(target)} in your chart notebook at no charge.");
    }

    public static int GearPrice(Gear kind, int tier, bool smallSettlement = false) =>
        Article(kind).Price * (tier == 1 ? 1 : 3) * (smallSettlement ? 11 : 10) / 10;

    public Reply BuyGear(GearOffer offer)
    {
        if (!GearOffers().Contains(offer)) return Reply.No("That offer has passed.");
        if (Purse < offer.Price) return Reply.No("You cannot afford it.");
        Spend(offer.Price);
        var message = GrantGear(offer.Kind);
        Note(LogKind.Trade, message, $"−{offer.Price} pesos");
        return Reply.Yes(message);
    }

    private string GrantGear(Gear kind)
    {
        var held = Tier(kind);
        if (held == 2) return "";
        State.Equipment[kind] = held + 1;
        return held == 0 ? $"Added to your sea chest — {GearName(kind, 1)}."
            : $"Your {GearName(kind, 2).ToLowerInvariant()} replaces the {GearName(kind, 1).ToLowerInvariant()}.";
    }

    // The order must survive a save, even when the captain gave away a ring
    // and subsequently bought a new one in the same dictionary slot.
    private string[] LoseGear(bool divided)
    {
        var risk = GearLossChance(divided);
        if (risk == 0 || State.Equipment.Count == 0) return [];
        List<string> lost = [];
        foreach (var kind in State.Equipment.Keys.Order().ToArray())
        {
            if (!luck.Chance(risk)) continue;
            lost.Add(GearName(kind, Tier(kind)));
            State.Equipment.Remove(kind);
        }
        if (lost.Count > 0) Note(LogKind.Crew, $"Lost from your sea chest — {string.Join(", ", lost)}.");
        return lost.ToArray();
    }

    public double GearLossChance(bool divided) => (int)State.Difficulty * (divided ? .05 : .10);

    // A letter of introduction from the mission and the speakers' welcome
    // improve bids, always within the merchant's existing margin.
    private double Welcome(TownData town) => town.Independent ? Tier(Gear.Artifact) * .20
        : town.Mission ? Tier(Gear.Relic) * .20 : 0;

    public string? WelcomeHere => Here switch
    {
        { Independent: true } when Tier(Gear.Artifact) > 0 =>
            $"The speaker recognises your {GearName(Gear.Artifact, Tier(Gear.Artifact)).ToLowerInvariant()}. The community will pay more for your cargo.",
        { Mission: true } when Tier(Gear.Relic) > 0 =>
            $"The brothers at the mission recognise your {GearName(Gear.Relic, Tier(Gear.Relic)).ToLowerInvariant()}. With their introduction the merchant offers better terms.",
        _ => null,
    };
}
