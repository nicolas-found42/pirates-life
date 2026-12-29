namespace OnTheAccount.Sim;

public enum Fitting
{
    CleanHull, LightSails, StrongFrames, FinePowder, Hammocks, SwivelGuns,
    ChainShot, GrapeShot, CopperPlating, CottonSails, BronzeCannon,
}

public sealed record FittingData
{
    /// <summary>Minimum fitting price plus a share of the cost of a sound ship.</summary>
    [Limits(1, 5000)] public required double Labour { get; init; }
    [Limits(0, 1)] public required double Materials { get; init; }
    [Limits(1, 60)] public required int Days { get; init; }

    /// <summary>Multiplier on the fitting's capability, or 1 for an ammunition unlock.</summary>
    [Limits(1, 2)] public required double Factor { get; init; }
}

public sealed record FittingsTuning
{
    public required Dictionary<Fitting, FittingData> Types { get; init; }
    public required Dictionary<string, Fitting[]> Yards { get; init; }
    public required Fitting[] Common { get; init; }

    [Limits(0, 0.2)] public required double Navigator { get; init; }
    [Limits(0, 0.3)] public required double Gunner { get; init; }
    [Limits(0, 0.3)] public required double Boatswain { get; init; }
    [Limits(0, 0.3)] public required double Surgeon { get; init; }
    [Limits(0, 0.2)] public required double Boarding { get; init; }

    internal void Validate(IReadOnlyDictionary<string, TownData> towns)
    {
        var types = Enum.GetValues<Fitting>();
        if (!Types.Keys.ToHashSet().SetEquals(types))
            throw new DataFileException("career.json", "fittings.types", "must define each fitting");
        if (Types.Any(pair => pair.Key is Fitting.ChainShot or Fitting.GrapeShot
                ? pair.Value.Factor != 1 : pair.Value.Factor < 1.01))
            throw new DataFileException("career.json", "fittings.types", "ammunition unlocks need a factor of 1 and other fittings need a benefit");
        if (Yards.Keys.Any(port => !towns.TryGetValue(port, out var town) || town.Yard <= 0))
            throw new DataFileException("career.json", "fittings.yards", "contains a port without a shipwright");

        var offered = Yards.Values.Append(Common);
        if (offered.Any(yard => yard.Length == 0 || yard.Length >= types.Length ||
            yard.Distinct().Count() != yard.Length || yard.Any(kind => !Types.ContainsKey(kind))) ||
            !offered.SelectMany(yard => yard).ToHashSet().SetEquals(types))
            throw new DataFileException("career.json", "fittings.yards", "each yard must offer a subset, with every fitting offered somewhere");
    }
}

public sealed partial record CareerData
{
    public required FittingsTuning Fittings { get; init; }
}

public sealed partial class CareerState
{
    /// <summary>Permanent changes fitted to the flagship's own hull.</summary>
    public List<Fitting> Fittings { get; set; } = [];
}

public sealed partial class Prize
{
    public List<Fitting> Fittings { get; init; } = [];
}

/// <summary>Shipyard work stays with the hull. Specialist officers improve the flagship while serving aboard her.</summary>
public sealed partial class Career
{
    private FittingsTuning FittingRules => Rules.Data.Fittings;

    public IEnumerable<Fitting> FittingOffers => State.InPort is { } port ? FittingsAt(port) : [];

    private Fitting[] FittingsAt(string port) => Town(port).Yard <= 0 ? [] : FittingRules.Yards.GetValueOrDefault(port, FittingRules.Common);

    public IEnumerable<string> WhereFitted(Fitting kind) => ActivePorts.Where(port => FittingsAt(port).Contains(kind));

    public string FittingName(Fitting kind) => kind switch
    {
        Fitting.CleanHull => "Clean hull",
        Fitting.LightSails => "Light sails",
        Fitting.StrongFrames => "Strong frames",
        Fitting.FinePowder => "Fine powder",
        Fitting.Hammocks => "Extra hammocks",
        Fitting.SwivelGuns => "Swivel guns",
        Fitting.ChainShot => "Chain shot",
        Fitting.GrapeShot => "Grape shot",
        Fitting.CopperPlating => "Copper plating",
        Fitting.CottonSails => "Cotton sails",
        Fitting.BronzeCannon => "Bronze cannon",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public string FittingEffect(Fitting kind, Prize? prize = null)
    {
        var factor = FittingRules.Types[kind].Factor;
        var more = factor - 1;
        var capacity = Rules.Ships[prize?.Kind ?? Player.Kind].Crew;
        return kind switch
        {
            Fitting.CleanHull => $"{more:P0} faster with a fair wind",
            Fitting.LightSails => $"Set and reduce sail {more:P0} faster",
            Fitting.StrongFrames => $"{1 - 1 / factor:P0} less damage to the hull",
            Fitting.FinePowder => $"{more:P0} more range and damage to hulls and rigging",
            Fitting.Hammocks => $"Room for {(int)Math.Floor(capacity * factor) - capacity} more hands",
            Fitting.SwivelGuns => $"{more:P0} stronger in a boarding",
            Fitting.ChainShot => "Load chain shot to damage sails and rigging",
            Fitting.GrapeShot => "Load grape shot against enemy crews at close range",
            Fitting.CopperPlating => $"Turn {more:P0} faster",
            Fitting.CottonSails => $"Sail {more:P0} faster",
            Fitting.BronzeCannon => $"{1 - 1 / factor:P0} less shot spread · {more:P0} wider assisted aim",
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    public int FittingDays(Fitting kind) => FittingRules.Types[kind].Days;

    /// <summary>Rank discount multiplier on shipyard fittings at a crown harbour (CROWN-03: cheaper for Knight/Vice-Admiral, free at top rank).</summary>
    public double FittingDiscountRate
    {
        get
        {
            if (Here is not { Haven: false } town || !IsCrown(town.Nation)) return 1.0;
            var rank = With(town.Nation).Rank;
            var top = Rules.Data.Service.Ranks.Length;
            if (rank >= top) return 0.0;
            if (rank == top - 1) return 0.5;
            if (rank == top - 2) return 0.75;
            return 1.0;
        }
    }

    public double FittingCost(Fitting kind, Prize? prize = null)
    {
        if (Here is not { Yard: > 0 } yard || !FittingRules.Types.TryGetValue(kind, out var fitting)) return 0;
        var ship = Rules.Ships[prize?.Kind ?? Player.Kind];
        var full = Math.Ceiling(yard.Yard * (fitting.Labour + ship.Price * fitting.Materials));
        return Math.Ceiling(full * FittingDiscountRate);
    }

    public string? CannotFit(Fitting kind, Prize? prize = null)
    {
        if (Here is not { Yard: > 0 }) return "There is no shipwright here.";
        if (prize is not null && !State.Prizes.Contains(prize)) return "She must be in this harbour.";
        if ((prize?.Fittings ?? State.Fittings).Contains(kind)) return "She already has this fitting.";
        if (!FittingOffers.Contains(kind)) return "The shipwright doesn't offer it here.";
        var cost = FittingCost(kind, prize);
        return cost > SpendableFortune ? $"It costs {cost:N0} pesos. You have {SpendableFortune:N0} spendable pesos of your own." : null;
    }

    public Reply FitShip(Fitting kind, Prize? prize = null)
    {
        if (CannotFit(kind, prize) is { } why) return Reply.No(why);
        var fittings = prize?.Fittings ?? State.Fittings;
        var cost = FittingCost(kind, prize);
        var days = FittingDays(kind);
        var name = FittingName(kind).ToLowerInvariant();
        var ship = prize?.Name ?? State.Flagship;
        Company.Fortune -= cost;
        fittings.Add(kind);
        EquipFleet();
        Pass(days);
        var priceText = cost < 1 ? "at the crown’s expense" : $"for {cost:0} pesos";
        Note(LogKind.Port, $"The {ship} was fitted with {name} {priceText}.");
        return Reply.Yes($"{FittingName(kind)} fitted to the {ship} in {days} {(days == 1 ? "day" : "days")} {priceText}.");
    }

    public bool Fitted(Fitting kind) => State.Fittings.Contains(kind);

    private double Effect(List<Fitting> fittings, Fitting kind) =>
        fittings.Contains(kind) ? FittingRules.Types[kind].Factor : 1;

    public int Capacity(string kind, List<Fitting> fittings) =>
        (int)Math.Floor(Rules.Ships[kind].Crew * Effect(fittings, Fitting.Hammocks));

    public double SailingFactor => HullSpeed(State.Fittings) * Specialist(Job.Navigator, FittingRules.Navigator) * SpecialtyBonus(Specialty.Navigation, 1.12);

    public double FittingsTravelFactor(Prize prize) => HullSpeed(prize.Fittings);

    private double HullSpeed(List<Fitting> fittings) =>
        Effect(fittings, Fitting.CleanHull) * Effect(fittings, Fitting.CottonSails);

    /// <summary>The yard purchase needed to load this shot on the chosen hull.</summary>
    public Fitting? MissingShotFitting(Shot shot, Prize? prize = null)
    {
        var fittings = prize?.Fittings ?? State.Fittings;
        return shot switch
        {
            Shot.Chain when !fittings.Contains(Fitting.ChainShot) => Fitting.ChainShot,
            Shot.Grape when !fittings.Contains(Fitting.GrapeShot) => Fitting.GrapeShot,
            _ => null,
        };
    }

    public double BoardingFactor => Effect(State.Fittings, Fitting.SwivelGuns) * Specialist(Job.Boatswain, FittingRules.Boarding);

    public double BoardingFactorFor(Prize prize) => Effect(prize.Fittings, Fitting.SwivelGuns);

    public double SurgeonFactor => 1 - 1 / (Specialist(Job.Surgeon, FittingRules.Surgeon) * SpecialtyBonus(Specialty.Medicine, 1.24));

    private double Specialist(Job job, double perPoint) => 1 + (Aboard(job)?.Skill ?? 0) * perPoint;

    private double GunneryReloading => Specialist(Job.MasterGunner, FittingRules.Gunner) * SpecialtyBonus(Specialty.Gunnery, 1.18);

    private static readonly ShipEffects BasicCareerGuns = ShipEffects.Ordinary with { ChainShot = false, GrapeShot = false };

    private void EquipFleet(bool refreshAll = false)
    {
        if (State.Fittings.Count != 0 || State.Officers.Count != 0 || State.Profile.Specialty != Specialty.None)
            Equip(Player, State.Fittings, flagship: true);
        else
        {
            Player.Effects = BasicCareerGuns;
            if (!Player.CanLoad(Player.Shot)) Player.Shot = Shot.Round;
        }

        foreach (var prize in State.Prizes)
            if ((refreshAll || prize.Fittings.Count != 0) && prize.Ship >= 0 && World.Find(prize.Ship) is { } ship)
                EquipPrize(prize, ship);

        foreach (var cruise in State.Cruises)
            if ((refreshAll || cruise.Prize.Fittings.Count != 0) && cruise.Prize.Ship >= 0 && World.Find(cruise.Prize.Ship) is { } ship)
                EquipPrize(cruise.Prize, ship);
    }

    private void EquipPrize(Prize prize, Ship ship) => Equip(ship, prize.Fittings, flagship: false);

    private void Equip(Ship ship, List<Fitting> fittings, bool flagship)
    {
        var sailWork = Effect(fittings, Fitting.LightSails);
        if (flagship) sailWork *= Specialist(Job.Boatswain, FittingRules.Boatswain);
        var powder = Effect(fittings, Fitting.FinePowder);
        var aiming = Effect(fittings, Fitting.BronzeCannon);
        if (flagship) aiming *= SpecialtyBonus(Specialty.Gunnery, 1.2);
        ship.Effects = new ShipEffects(
            Sailing: flagship ? SailingFactor : HullSpeed(fittings),
            SailWork: sailWork,
            HullGuard: Effect(fittings, Fitting.StrongFrames),
            Reloading: flagship ? GunneryReloading : 1,
            Powder: powder,
            CasualtyShare: flagship ? 1 - SurgeonFactor : 1,
            Berths: Capacity(ship.Kind, fittings),
            Aiming: aiming,
            Turning: Effect(fittings, Fitting.CopperPlating),
            Range: powder,
            ChainShot: fittings.Contains(Fitting.ChainShot),
            GrapeShot: fittings.Contains(Fitting.GrapeShot));
        // Earlier saves could carry any selected shot on an unfitted hull.
        if (!ship.CanLoad(ship.Shot)) ship.Shot = Shot.Round;
    }

    private void ValidateFittings()
    {
        static bool Valid(List<Fitting> fittings) => fittings.All(Enum.IsDefined) && fittings.Distinct().Count() == fittings.Count;
        if (!Valid(State.Fittings) || State.Prizes.Concat(HideoutGuards).Concat(State.Hideout.Berths).Any(prize => !Valid(prize.Fittings)) ||
            State.Cruises.Any(cruise => !Valid(cruise.Prize.Fittings)))
            throw new InvalidDataException("A ship has invalid fittings.");
    }
}
