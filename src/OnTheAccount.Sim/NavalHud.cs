namespace OnTheAccount.Sim;

public enum StormZone { Clear, WhiteSquall, StormEdge, StormCore }

public enum ConditionBand { Healthy, Worn, Critical }

/// <summary>Storm edge/core exposure for the flagship and any accompanying prizes.</summary>
public sealed record StormExposure(
    StormZone Zone,
    bool BarometerShielding,
    bool FlagshipTakingHarm,
    bool FlagshipReefed,
    IReadOnlyList<string> ExposedPrizes);

/// <summary>Authoritative firing-solution readout shared between the HUD and simulation tests.</summary>
public sealed record GunnerySummary(
    int Loaded,
    int Guns,
    bool Ready,
    bool Firing,
    bool ChangingSail,
    double Reach,
    double? TargetDistance,
    bool OutOfRange,
    Ship? SolutionTarget,
    Side? SolutionSide,
    bool Bears,
    Ship? ObstructedBy,
    string Line,
    string? SolutionLine);

/// <summary>Authoritative ship condition and knowable-fittings readout for the target panel.</summary>
public sealed record ConditionMetrics(
    double HullShare,
    ConditionBand HullBand,
    double SailShare,
    ConditionBand SailBand,
    int Guns,
    int MaxGuns,
    ConditionBand GunBand,
    int FightingCrew,
    int MaxCrew,
    ConditionBand CrewBand,
    int LoadedGuns,
    IReadOnlyList<Fitting> ObservedFittings,
    IReadOnlyList<Fitting> KnownFittings,
    string? FittingsLine);

/// <summary>Pure deterministic naval HUD formatting shared between Godot HUD widgets and compliance probes.</summary>
public static class NavalHud
{
    private static readonly string[] CompassPoints =
        ["north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west"];

    public static string Compass(double bearing) =>
        CompassPoints[(int)Math.Round(Angles.Wrap360(bearing) / 45) % 8];

    public static string SailLabel(Ship ship) =>
        ship.Dismasted ? "Rig down"
        : ship.ChangingSail ? "Changing sail"
        : ship.Sail == Sail.Full ? "Full sail"
        : "Reduced sail";

    public static string SpeedBand(Ship ship) =>
        ship.InIrons ? "In irons!"
        : (ship.Speed / ship.Class.Speed) switch
        {
            < 0.25 => "Barely\u00a0moving",
            < 0.55 => "Slow",
            < 0.85 => "Good\u00a0speed",
            _ => "Flying",
        };

    public static string WindBand(double windStrength) =>
        windStrength < 0.7 ? "Light airs"
        : windStrength < 1.2 ? "Fair breeze"
        : windStrength < 1.6 ? "Strong wind"
        : "Gale";

    public static ConditionBand BandFor(double share) =>
        share > 0.55 ? ConditionBand.Healthy : share > 0.35 ? ConditionBand.Worn : ConditionBand.Critical;

    public static string? StormStatusLine(StormExposure exposure) => exposure.Zone switch
    {
        StormZone.WhiteSquall => "White squall · extra speed",
        StormZone.StormEdge => exposure.BarometerShielding ? "Storm edge · barometer shields hull" : "Storm edge · high wind",
        StormZone.StormCore => exposure.FlagshipReefed ? "Storm core · reefed (quarter harm)" : "Storm core · taking damage, reef sail",
        _ => null,
    };

    public static string? StormWarningLine(StormExposure exposure)
    {
        if (exposure.ExposedPrizes.Count > 0 && exposure.FlagshipTakingHarm)
            return $"Storm core · flagship & {string.Join(", ", exposure.ExposedPrizes)} taking damage";
        if (exposure.ExposedPrizes.Count > 0)
            return $"Storm core · {string.Join(", ", exposure.ExposedPrizes)} taking damage";
        if (exposure.FlagshipTakingHarm && !exposure.FlagshipReefed)
            return "Storm core · take in sail to cut damage";
        return null;
    }

    public static string SailingReadout(Career career, string? course = null, string? courseTravelTime = null,
        bool figures = false, bool wideScale = false)
    {
        var world = career.World;
        var player = career.Player;
        var wind = world.WindAt(player.Position);
        var flow = Passage.Current(career.Rules.Chart, player.Position);
        var exposure = career.CurrentStormExposure();

        var text = $"{SailLabel(player)}  ·  {SpeedBand(player)}\n"
            + $"{WindBand(wind)} · {Compass(world.Wind.From)}";
        if (StormStatusLine(exposure) is { } stormLine) text += $"\n{stormLine}";
        if (exposure.ExposedPrizes.Count > 0) text += $"\nStorm risk · {string.Join(", ", exposure.ExposedPrizes)}";
        if (flow.Length > .4) text += $"\nCurrent {Compass(flow.Bearing)} {flow.Length:0.#}\u00a0m/s";
        if (course is not null && courseTravelTime is not null)
            text += $"\nTo {career.PlaceName(course)}: {courseTravelTime}{(career.CourseCrossesStorm(course) ? " (storm on route)" : "")}";
        if (figures)
            text += $"\n{player.Speed:0.0} / {player.Class.Speed:0.0}\u00a0m/s{(wideScale ? "\n" : " · ")}Wind ×{wind:0.0#}";
        return text;
    }

    public static GunnerySummary GunneryReadout(Career career, Ship? selectedTarget)
    {
        var world = career.World;
        var player = career.Player;
        var fight = world.Engagement;
        var selectedId = fight is not null && selectedTarget is not null && fight.Opponents.Contains(selectedTarget)
            ? selectedTarget.Id
            : (int?)null;
        var aim = fight is not null ? world.FireTarget(selectedId) : selectedTarget;
        var reach = player.ShotRange(world.Tuning.Gunnery, player.Shot);
        var gap = aim is null ? (double?)null : (aim.Position - player.Position).Length;
        var outOfRange = gap is double d && d > reach;
        var firing = world.Firing(player);

        string line;
        if (firing) line = "Firing broadside…";
        else
        {
            line = $"{(int)player.Loaded} of {player.Guns} loaded";
            if (player.ChangingSail && !player.Ready) line += ", waiting for the sails";
            else if (player.Ready) line += "  ·  Ready";
            if (outOfRange) line += $"  ·  {gap!.Value:0} m off (range {reach:0} m)";
        }

        Side? side = null;
        var bears = false;
        Ship? blocker = null;
        string? solutionLine = null;
        if (fight is not null && aim is not null && !firing)
        {
            side = Gunnery.Facing(player, aim);
            bears = world.Bears(player, aim);
            blocker = bears ? world.LineOfFireObstructedBy(player, aim) : null;
            var sideName = side == Side.Port ? "port" : "starboard";
            var arc = bears ? $"{sideName} guns bear" : $"{sideName} · outside aim";
            var warn = blocker is not null ? $" · check fire ({career.NameOf(blocker)} in line)" : "";
            solutionLine = $"{career.NameOf(aim)} · {arc}{warn}";
        }

        return new GunnerySummary(
            (int)player.Loaded, player.Guns, player.Ready, firing, player.ChangingSail,
            reach, gap, outOfRange, aim, side, bears, blocker, line, solutionLine);
    }

    public static ConditionMetrics OpponentReadout(Career career, Ship ship, bool detailed)
    {
        var gunShare = ship.Class.Guns == 0 ? 0 : (double)ship.Guns / ship.Class.Guns;
        var prize = career.PrizeOf(ship);
        var maxCrew = prize is not null ? career.Capacity(prize.Kind, prize.Fittings) : ship.Class.Crew;

        IReadOnlyList<Fitting> observed;
        IReadOnlyList<Fitting> known;
        string? fittingsLine = null;

        if (prize is not null)
        {
            observed = prize.Fittings;
            known = prize.Fittings;
            if (prize.Fittings.Count > 0)
                fittingsLine = $"Fittings · {string.Join(", ", prize.Fittings.Select(career.FittingName))}";
        }
        else
        {
            List<Fitting> seen = [];
            if (ship.Tally.Fired[Shot.Chain] > 0) seen.Add(Fitting.ChainShot);
            if (ship.Tally.Fired[Shot.Grape] > 0) seen.Add(Fitting.GrapeShot);
            observed = seen;
            known = detailed ? career.CarriedSpecialShot(ship) : observed;

            if (observed.Count > 0 && (!detailed || observed.Count == known.Count))
                fittingsLine = $"Observed shot · {string.Join(", ", observed.Select(career.FittingName))}";
            else if (detailed)
                fittingsLine = known.Count > 0
                    ? $"Special shot · {string.Join(", ", known.Select(career.FittingName))}"
                    : "Special shot · round only";
        }

        return new ConditionMetrics(
            ship.Hull, BandFor(ship.Hull),
            ship.Sails, BandFor(ship.Sails),
            ship.Guns, ship.Class.Guns, BandFor(gunShare),
            (int)Math.Round(ship.FightingCrew), maxCrew, BandFor(ship.CrewShare),
            (int)ship.Loaded, observed, known, fittingsLine);
    }
}

public sealed partial class Career
{
    internal IReadOnlyList<Fitting> CarriedSpecialShot(Ship ship) => ShipFittings(FindCaptain(ship.Id));

    public StormExposure CurrentStormExposure()
    {
        var weather = World.Weather;
        if (weather is null) return new(StormZone.Clear, false, false, Player.SailSet < 0.05, []);

        var zone = StormZone.Clear;
        var barometerShielding = false;
        var flagshipHarm = false;
        var reefed = Player.SailSet < 0.05;

        if (weather.Storm is { Power: > 0.02 } storm && storm.DepthAt(Player.Position) > 0)
        {
            var baseHarm = weather.HarmAt(Player.Position, 0);
            var actualHarm = weather.HarmAt(Player.Position, World.StormEdgeAllowance);
            zone = actualHarm > 0 ? StormZone.StormCore : StormZone.StormEdge;
            barometerShielding = actualHarm <= 0 && baseHarm > 0;
            flagshipHarm = actualHarm > 0;
        }
        else if (weather.FairSquall is { Power: > 0.02 } fair && fair.Power * fair.DepthAt(Player.Position) > 0.02)
        {
            zone = StormZone.WhiteSquall;
        }

        List<string> exposed = [];
        if (weather.Storm is { Power: > 0.02 })
        {
            foreach (var prize in State.Prizes)
                if (prize.Ship >= 0 && World.Find(prize.Ship) is { Fate: Fate.Afloat } hull && weather.HarmAt(hull.Position, 0) > 0)
                    exposed.Add(prize.Name);
        }

        return new(zone, barometerShielding, flagshipHarm, reefed, exposed);
    }

    public bool CourseCrossesStorm(string destination)
    {
        if (World.Weather?.Storm is not { Power: > 0.02 } storm) return false;
        if ((storm.Position - Player.Position).Length - storm.Radius >= LookoutRange) return false;
        var way = Plot(destination).Way;
        var from = Player.Position;
        for (var i = 0; i < way.Count; i++)
        {
            var to = way[i];
            var seg = to - from;
            var len2 = seg.X * seg.X + seg.Z * seg.Z;
            var t = len2 < 1e-6 ? 0 : Math.Clamp(((storm.Position.X - from.X) * seg.X + (storm.Position.Z - from.Z) * seg.Z) / len2, 0, 1);
            var nearest = from + seg * t;
            if ((storm.Position - nearest).Length <= storm.Radius) return true;
            from = to;
        }
        return false;
    }
}
