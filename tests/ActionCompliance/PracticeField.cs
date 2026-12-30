using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

internal static partial class Program
{
    private const string Field = "On The Account TownDrill legal orders and observed results; 86862d1 ACN land battle evidence for PC expectations.";

    private static DrillUnit Unit(TownDrill field, DrillRole role) => field.Units.Single(unit => unit.Role == role);

    private static TownDrill Drill(bool allies = false) => new(90, 20, 1, allies);

    private static void PracticeField()
    {
        var drill = Drill();
        var dimensions = new[] { TownDrill.Width, TownDrill.Height };
        Measure(32, "board.dimensions", dimensions, new[] { 16, 16 }, new[] { 7, 5 }, Field);
        var terrain = Enumerable.Range(0, TownDrill.Width * TownDrill.Height)
            .Select(i => TownDrill.Terrain(new(i % TownDrill.Width, i / TownDrill.Width))).ToArray();
        Control(32, "board.terrain-counts", new[] { terrain.Count(t => t == DrillGround.Grove), terrain.Count(t => t == DrillGround.Wall) }, new[] { 6, 4 }, Field);
        Control(33, "deployment.opening-cells", drill.Units.Where(u => u.Friendly).Select(u => new[] { u.At.X, u.At.Y }).ToArray(),
            new[] { new[] { 0, 2 }, new[] { 0, 3 }, new[] { 0, 1 } }, Field);
        var odd = new TownDrill(101, 151, .75, false);
        Control(34, "deployment.hands-and-remainder", odd.Units.Select(u => u.Hands).ToArray(), new[] { 33, 33, 35, 37, 37, 39 }, Field);
        var roster = drill.Units.Where(u => !u.Friendly).Select(u => u.Role.ToString()).ToArray();
        Control(35, "deployment.roster-across-garrisons", new[] { roster, odd.Units.Where(u => !u.Friendly).Select(u => u.Role.ToString()).ToArray() },
            new[] { new[] { "Militia", "Watch", "Horse" }, new[] { "Militia", "Watch", "Horse" } }, Field);
        var allied = Drill(true);
        Control(36, "deployment.optional-guides", new[] { Unit(allied, DrillRole.Guides).Hands, allied.Units.Count(u => !u.Friendly) }, new[] { 6, 3 }, Field);

        var veterans = Unit(drill, DrillRole.Veterans);
        drill.OrderMove(veterans, new(2, 1));
        drill.OrderMove(veterans, new(4, 1));
        Control(37, "orders.same-formation-twice", new[] { veterans.At.X, veterans.At.Y, drill.Orders }, new[] { 4, 1, 2 }, Field);
        var sparse = Drill();
        var assault = Unit(sparse, DrillRole.AssaultParty);
        assault.Morale = 42;
        sparse.Scout(assault);
        Control(38, "orders.scouting-does-not-rally", new[] { assault.Morale, sparse.Orders }, new[] { 42, 1 }, Field);
        var diagonal = Drill();
        var column = Unit(diagonal, DrillRole.Veterans);
        diagonal.OrderMove(column, new(1, 0));
        Measure(39, "orders.one-diagonal-step", column.At == new DrillCell(1, 0), true, false, Field);
        diagonal.OrderMove(column, new(0, 0));
        diagonal.OrderMove(column, new(1, 0));
        diagonal.OrderMove(column, new(1, 1));
        Control(40, "orders.facing-after-vertical-move", column.Facing, 1, Field);

        var clear = Drill(true);
        var muskets = Unit(clear, DrillRole.Muskets);
        var watch = Unit(clear, DrillRole.Watch);
        (muskets.At, watch.At) = (new(2, 1), new(5, 0));
        Measure(42, "targeting.three-plus-one-axis-gap", clear.CanAttack(muskets, watch), true, false,
            Field + " PC distance at axis gaps (3,1) is 3.5; the range-three distance gate permits up to 3.666. Other PC validity checks are outside this fixture.");
        (muskets.At, watch.At) = (new(1, 1), new(5, 1));
        Measure(44, "targeting.musket-at-four", clear.CanAttack(muskets, watch), true, false, Field);
        (muskets.At, watch.At) = (new(2, 1), new(5, 1));
        Control(44, "targeting.musket-at-three", clear.CanAttack(muskets, watch), true, Field);
        var militia = Unit(clear, DrillRole.Militia);
        militia.At = new(3, 3);
        var guides = Unit(clear, DrillRole.Guides);
        guides.At = new(3, 4);
        clear.Scout(guides);
        militia.At = new(3, 4);
        muskets.At = new(0, 4);
        Control(45, "targeting.militia-at-three", clear.CanAttack(militia, muskets), true, Field);
        var horse = Unit(clear, DrillRole.Horse);
        horse.At = new(3, 0);
        Control(46, "orders.horse-clear-road-three", clear.MoveBlocked(horse, new(6, 0)) is null, true, Field);
        guides.At = new(5, 0);
        watch.At = new(5, 2);
        Control(48, "targeting.guides-at-two", clear.CanAttack(guides, watch), true, Field);
        muskets.At = new(2, 1);
        watch.At = new(5, 1);
        Measure(51, "targeting.watch-at-three", clear.CanAttack(watch, muskets), true, false, Field + " PC target list uses range 3; manual says 2.");
        assault = Unit(clear, DrillRole.AssaultParty);
        veterans = Unit(clear, DrillRole.Veterans);
        (assault.At, veterans.At, watch.At) = (new(4, 1), new(4, 1), new(5, 1));
        Control(43, "contact.assault-force", clear.AttackPreview(assault, watch).Loss, 6, Field + " Six defending hands cap the observed loss.");
        watch.Hands = 100;
        Control(52, "contact.veteran-over-ordinary-loss", clear.AttackPreview(veterans, watch).Loss > clear.AttackPreview(assault, watch).Loss, true, Field);

        var cover = Drill(true);
        var sheltered = Unit(cover, DrillRole.Militia);
        var scouts = Unit(cover, DrillRole.Guides);
        var company = Unit(cover, DrillRole.Veterans);
        company.At = new(1, 3);
        scouts.At = new(1, 3);
        Control(53, "terrain.woodland-two-step", new[] { cover.MoveBlocked(company, new(3, 3)) is null, cover.MoveBlocked(scouts, new(3, 3)) is null }, new[] { false, false }, Field);
        var before = cover.Visible(sheltered);
        cover.Scout(company);
        var after = cover.Visible(sheltered);
        cover.OrderMove(company, new(2, 3));
        Control(54, "terrain.reveal-and-keep-visible", new[] { before, after, cover.Visible(sheltered) }, new[] { false, true, true }, Field);
        Control(55, "terrain.wall-entry-rejected", cover.MoveBlocked(company, new(2, 2)) is not null, true, Field);
        var contact = Drill();
        var intruder = Unit(contact, DrillRole.Veterans);
        var concealed = Unit(contact, DrillRole.Militia);
        intruder.At = new(3, 3);
        var original = intruder.At;
        var intruderHands = intruder.Hands;
        contact.OrderMove(intruder, concealed.At);
        Control(58, "terrain.unseen-blocker-discovered", contact.Visible(concealed) && intruder.At == original, true, Field);
        Control(58, "terrain.contact-versus-ordered-retaliation", intruderHands - intruder.Hands, 2, Field + " First ordered defender reply after contact; fixed six-hand militia.");

        CombatEffects();
        var skirmish = Drill();
        var first = Unit(skirmish, DrillRole.Veterans);
        var second = Unit(skirmish, DrillRole.Watch);
        (first.At, first.Hands, second.Hands) = (new(4, 1), 3, 25);
        skirmish.OrderAttack(first, second);
        Measure(64, "contact.low-force-exchange-immediately-routes-a-side", first.Routed || second.Routed,
            true, false, Field + " PC melee forces the loser to 100 distress in the normal resolution; neither formation routs after this matched drill order.");
        FieldEndings();
    }

    private static void CombatEffects()
    {
        var field = Drill();
        var watch = Unit(field, DrillRole.Watch);
        var veterans = Unit(field, DrillRole.Veterans);
        (watch.At, watch.Hands, veterans.At) = (new(5, 1), 100, new(4, 1));
        var front = field.AttackPreview(veterans, watch);
        veterans.At = new(5, 0);
        var flank = field.AttackPreview(veterans, watch);
        Control(57, "contact.front-and-flank", new[] { front.Loss, flank.Loss, flank.Shock - (12 + 4 * flank.Loss) }, new[] { 21, 28, 9 }, Field);
        var horse = Unit(field, DrillRole.Horse);
        (horse.At, horse.Hands, veterans.At, veterans.Hands) = (new(3, 3), 100, new(3, 4), 100);
        var open = field.AttackPreview(horse, veterans);
        veterans.At = new(4, 3);
        var sheltered = field.AttackPreview(horse, veterans);
        Control(59, "contact.horse-open-versus-grove", new[] { open.Loss, sheltered.Loss }, new[] { 78, 21 }, Field);

        var losses = new HashSet<int>();
        for (var attempt = 0; attempt < 8; attempt++)
        {
            var shot = Drill();
            var muskets = Unit(shot, DrillRole.Muskets);
            var target = Unit(shot, DrillRole.Watch);
            (muskets.At, target.Hands) = (new(2, 1), 100);
            shot.OrderAttack(muskets, target);
            losses.Add(100 - target.Hands);
        }
        Measure(60, "volley.repeated-matched-shot-varies", losses.Count > 1, true, false, Field);
        var battery = Unit(field, DrillRole.Muskets);
        (battery.At, battery.Hands, watch.At) = (new(1, 3), 100, new(4, 3));
        var wooded = field.AttackPreview(battery, watch).Loss;
        watch.At = new(4, 4);
        var fromAbove = field.AttackPreview(battery, watch).Loss;
        watch.At = new(4, 1);
        var exposed = field.AttackPreview(battery, watch).Loss;
        Control(61, "volley.tree-penalty", new[] { wooded, fromAbove, exposed }, new[] { 33, 33, 50 }, Field + " Preview samples equal ranged coefficient with two grove tiles and one clear tile.");
        (veterans.At, watch.At, watch.Hands) = (new(4, 1), new(5, 1), 100);
        veterans.Morale = 75;
        var calm = field.AttackPreview(veterans, watch).Loss;
        veterans.Morale = 1;
        var nervous = field.AttackPreview(veterans, watch).Loss;
        Measure(63, "morale.force-changes-with-distress", calm != nervous, true, false, Field);
        veterans.Morale = 0;
        Control(62, "morale.steady-then-routed", new[] { nervous == calm, veterans.Routed, veterans.Steady }, new[] { true, true, false }, Field);
    }

    private static void FieldEndings()
    {
        var (field, veterans) = GateApproach(20);
        var watch = Unit(field, DrillRole.Watch);
        var before = veterans.At;
        field.OrderAttack(veterans, watch);
        Measure(66, "contact.occupies-defenders-square", veterans.At == watch.At, true, false, Field);
        Control(66, "contact.attacker-holds-original-square", veterans.At == before, true, Field);
        field.OrderMove(veterans, TownDrill.Gate);
        Measure(68, "victory.gate-with-defenders-present", field.Result?.Contains("secure the gate", StringComparison.Ordinal) == true &&
            field.Units.Any(u => !u.Friendly && u.Steady), true, true, Field);

        (field, veterans) = GateApproach(6);
        foreach (var defender in field.Units.Where(u => !u.Friendly && u.Role != DrillRole.Watch)) defender.Morale = 0;
        field.OrderAttack(veterans, Unit(field, DrillRole.Watch));
        Measure(69, "victory.last-defender-before-gate", field.Result?.Contains("defending force has broken", StringComparison.Ordinal) == true &&
            field.Units.All(u => u.At != TownDrill.Gate), true, true, Field);
        (field, veterans) = GateApproach(20);
        veterans.Morale = 0;
        field.Withdraw();
        Control(67, "withdrawal.routed-hands-rejoin", field.Rejoined, veterans.Hands, Field);
        Control(70, "withdrawal.terminal", field.Result?.Contains("withdraw", StringComparison.Ordinal) == true, true, Field);
    }

    private static (TownDrill Field, DrillUnit Veterans) GateApproach(int defenders)
    {
        var drill = new TownDrill(90, defenders, 1, false);
        var veterans = Unit(drill, DrillRole.Veterans);
        drill.OrderMove(veterans, new(2, 1));
        drill.OrderMove(veterans, new(4, 1));
        return (drill, veterans);
    }
}
