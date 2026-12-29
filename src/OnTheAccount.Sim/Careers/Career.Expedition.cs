namespace OnTheAccount.Sim;

public sealed partial class Career
{
    public const int ExpeditionLegs = 3;
    public const int ExpeditionCrew = 6;

    private sealed record Trail(ExpeditionLandmark Landmark, string Name, string Terrain, string Clue, double Provisions, int Hours);

    private static readonly Trail[][] Trails =
    [
        [
            new(ExpeditionLandmark.FigTree, "Strangler fig", "Climb the exposed bluff.",
                "First climb where the roots have swallowed a stone.", .12, 3),
            new(ExpeditionLandmark.DryCairn, "Sailors' cairn", "Take the low trail behind the dunes.",
                "First climb to the stones piled by hand. Keep the dunes on your left.", .08, 2),
            new(ExpeditionLandmark.SplitRock, "Split rock", "Take the steep split in the headland.",
                "First find the stone split like an axe-cut. Take the opening.", .16, 4),
        ],
        [
            new(ExpeditionLandmark.ReedFord, "Reed ford", "Wade where the water slows among the reeds.",
                "Cross where reeds hide your knees and the water runs slow.", .10, 3),
            new(ExpeditionLandmark.StoneBridge, "Low stone bridge", "Cross by the old stonework.",
                "Cross where dry stones bear your weight. Keep your boots clean.", .08, 2),
            new(ExpeditionLandmark.FallenPalm, "Fallen palm", "Cross over the palm trunk and cut a path through scrub.",
                "Cross on the trunk. The shoreward end still has its roots.", .16, 4),
        ],
        [
            new(ExpeditionLandmark.LimeKiln, "Lime kiln", "Clear the ashes at the foot of the kiln.",
                "Dig where they once burned shells to make mortar.", .16, 4),
            new(ExpeditionLandmark.TwinStones, "Twin stones", "Excavate between the paired stones.",
                "Dig between the two standing stones where their shadows meet.", .14, 3),
            new(ExpeditionLandmark.BrokenWell, "Broken well", "Lift the stones beside the old well.",
                "Dig where the well has lost its bucket. Stay clear of the opening.", .20, 5),
        ],
    ];

    private bool CanSearch(TreasureHunt hunt) =>
        !hunt.AtSea && Player.Fate == Fate.Afloat && AtTreasure(hunt);

    private static int TrailAnswer(TreasureHunt hunt, int leg)
    {
        // Generate one independent choice for each leg without moving the career's dice.
        var trail = new SimRandom(hunt.Seed + (ulong)leg * 0x9e3779b97f4a7c15UL);
        return (int)(trail.NextULong() % 3);
    }

    public static int? ExpeditionRouteTaken(TreasureHunt hunt, int leg) =>
        leg >= 0 && leg < Math.Min(hunt.Expedition.Leg, ExpeditionLegs) ? TrailAnswer(hunt, leg) : null;

    public string ExpeditionClue(TreasureHunt hunt)
    {
        var leg = hunt.Expedition.Leg;
        if (leg >= ExpeditionLegs) return "";
        var trail = Trails[leg][TrailAnswer(hunt, leg)];
        return HasSpecialty(Specialty.Cunning)
            ? $"{trail.Clue} You recognise the {trail.Name.ToLowerInvariant()} from the description." : trail.Clue;
    }

    public IReadOnlyList<ExpeditionRoute> ExpeditionRoutes(TreasureHunt hunt)
    {
        var leg = hunt.Expedition.Leg;
        if (!CanSearch(hunt) || leg >= ExpeditionLegs) return [];
        return Trails[leg].Select((trail, index) => new ExpeditionRoute(index, trail.Landmark, trail.Name, trail.Terrain,
            trail.Provisions, trail.Hours, (hunt.Expedition.Examined & (1 << (leg * 3 + index))) != 0)).ToArray();
    }

    public string? CannotFollowExpedition(TreasureHunt hunt, ExpeditionRoute route)
    {
        if (!CanSearch(hunt)) return "Anchor off the matched landmark to send a party.";
        if (Player.Crew < Flagship.MinCrew + ExpeditionCrew) return "You need six hands beyond the sailing crew.";
        if (route.Searched) return "You already checked this path and found no trace.";
        if (Company.Cargo[Good.Provisions] < route.Provisions) return $"Needs {route.Provisions:0.00} tons of provisions.";
        return null;
    }

    public Reply FollowExpedition(TreasureHunt hunt, int index)
    {
        if (ExpeditionRoutes(hunt).FirstOrDefault(route => route.Index == index) is not { } route)
            return Reply.No("There is no route to follow.");
        if (CannotFollowExpedition(hunt, route) is { } blocked) return Reply.No(blocked);

        var leg = hunt.Expedition.Leg;
        Company.Cargo[Good.Provisions] -= route.Provisions;
        Pass(route.Hours / 24.0);
        if (index != TrailAnswer(hunt, leg))
        {
            hunt.Expedition.Examined |= 1 << (leg * 3 + index);
            var turn = $"The party found no trace at {route.Name.ToLowerInvariant()} and doubled back.";
            Note(LogKind.Name, turn);
            return Reply.Yes(turn);
        }

        if (leg == ExpeditionLegs - 1)
        {
            var result = RecoverTreasure(hunt);
            if (result.Done) hunt.Expedition.Leg = ExpeditionLegs;
            return result;
        }

        hunt.Expedition.Leg++;
        var progress = leg == 0 ? "You found the old trail. The next clue points to the river." :
            "The party crossed safely. Compare the last clue with the landmarks on the far bank.";
        Note(LogKind.Name, progress);
        return Reply.Yes(progress);
    }

    public Reply ReturnFromExpedition(TreasureHunt hunt)
    {
        if (!CanSearch(hunt)) return Reply.No("Your party is aboard.");
        hunt.Expedition.Leg = 0;
        return Reply.Yes("The party returned to the boat. The map remembers the paths they ruled out.");
    }

    private static void ValidateExpedition(TreasureHunt hunt)
    {
        if (hunt.Expedition is not { } search || search.Leg < 0 || search.Leg > ExpeditionLegs ||
            search.Examined < 0 || search.Examined >= (1 << (ExpeditionLegs * 3)) ||
            ((hunt.AtSea || !hunt.Matched) && (search.Examined != 0 || search.Leg != 0)) ||
            (!hunt.AtSea && hunt.Solved != (search.Leg == ExpeditionLegs)))
            throw new InvalidDataException("Invalid shore expedition.");
        for (var leg = 0; leg < ExpeditionLegs; leg++)
            if ((search.Examined & (1 << (leg * 3 + TrailAnswer(hunt, leg)))) != 0)
                throw new InvalidDataException("An expedition crossed out the trail named in its clue.");
    }
}
