using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class TownDrillSheet(CareerStage stage, string port, AssaultBrief brief) : CareerSheet(stage)
{
    private TownDrill drill = new(brief.LandableCrew, brief.Garrison, brief.Readiness, false);
    private DrillUnit? selected;
    private DrillCell? destination;
    private bool allies;

    public override void _EnterTree() => Sound.Play("sighted", .43f, .84f);

    protected override string Title => $"Rehearse the landing at {Career.PlaceName(port)}";
    private string OrdersGiven => $"{drill.Orders} {(drill.Orders == 1 ? "order" : "orders")} given";
    protected override string Subtitle => drill.Result is null
        ? $"Practice only (no campaign cost) · {OrdersGiven} · Your turn #{drill.Orders + 1}"
        : $"Practice complete · {OrdersGiven}";
    protected override (float Left, float Right) Place => (.17f, .92f);

    protected override void Fill()
    {
        Write(drill.Message, 18);
        var account = drill.AlliedHands == 0
            ? $"Embarked {drill.EmbarkedHands} · Fielded {drill.FieldedCompanyHands} · Reserve {drill.ReservedHands} · Steady {drill.CompanySteadyHands} · Routed {drill.CompanyRoutedHands} · Dead {drill.CompanyCasualties} · Returning {drill.CompanyReturningHands}"
            : $"Company: Embarked {drill.EmbarkedHands} · Fielded {drill.FieldedCompanyHands} · Reserve {drill.ReservedHands} · Steady {drill.CompanySteadyHands} · Routed {drill.CompanyRoutedHands} · Dead {drill.CompanyCasualties} · Returning {drill.CompanyReturningHands}   |   Local guides: {drill.AlliedSteadyHands}/{drill.AlliedHands} steady, {drill.AlliedRoutedHands} routed, {drill.AlliedCasualties} dead";
        if (drill.LastDefenderAction is { } reaction)
            Write($"Defender’s turn · {reaction}", 17, Ui.Soft);
        if (drill.Result is { } result)
        {
            Write(result, 23, drill.Units.Any(u => u.Friendly && u.Steady && u.At == TownDrill.Gate) || !drill.Units.Any(u => !u.Friendly && u.Steady) ? Ui.Green : Ui.Red);
            Write("Practice result only — your real crew, purse, calendar and town control are unchanged.", 18, Ui.Green);
            Write(account, 17);
            Write($"{drill.Casualties} casualties in the exercise. {drill.Rejoined} routed hands survived and rejoined at the boats.", 17, Ui.Faded);
            Choice("Return to the harbour survey\nChoose your real campaign assault orders or leave.", Back);
            return;
        }

        Write(account, 16, Ui.Faded);
        if (drill.Orders == 0)
        {
            Write(drill.PreDeploymentBrief, 15, Ui.Faded);
            Choice(allies ? "Rehearse without local allies" : "Include a local allied guide party (+6 hands, reach 2)", () =>
            {
                allies = !allies;
                drill = new(brief.LandableCrew, brief.Garrison, brief.Readiness, allies);
                selected = null;
                destination = null;
                Refresh();
            });
        }

        var nextReply = drill.NextDefenderName is { } foeTurn ? $"{foeTurn} replies next" : "No steady defenders remain";
        Write($"Eligible: {string.Join(", ", drill.EligibleFormations.Select(u => u.Name))} (any steady friendly may act again; each move, attack or scout spends 1 order and triggers one defender reply) · {nextReply}.", 16);
        foreach (var shaky in drill.EligibleFormations.Where(u => u.Morale < 25))
            Write($"Warning: {shaky.Name} is near rout ({shaky.Morale} morale) — morale does not cut power while steady, but 0 morale routs it.", 16, Ui.Red);

        Write("A assault · M muskets · V veterans · G guides     m militia · w watch · h horse     · road  ♣ grove  ▪ wall  ◇ gate", 15, Ui.Faded);
        for (var y = 0; y < TownDrill.Height; y++)
        {
            var row = Row();
            for (var x = 0; x < TownDrill.Width; x++)
            {
                var cell = new DrillCell(x, y);
                var square = row.Button(CellName(cell), () => Select(cell), 17);
                square.SizeFlagsHorizontal = Godot.Control.SizeFlags.ExpandFill;
                square.TooltipText = CellTooltip(cell);
                if (square is InkButton ink) ink.SetTab(destination == cell || selected is { At: var at } && at == cell);
            }
        }

        if (selected is { Steady: true } unit)
        {
            var facing = unit.Facing > 0 ? "East →" : "West ←";
            Write($"{unit.Name} · {unit.Hands} hands · {unit.Morale} morale ({TownDrill.MoraleBand(unit)}) · Facing {facing} · Move {drill.MoveReach(unit)} · Reach {unit.Range}", 19);
            Write(TownDrill.RoleSummary(unit.Role), 15, Ui.Faded);
            if (destination is { } at)
            {
                if (drill.At(at) is { Friendly: false } foe)
                {
                    var blocked = drill.AttackBlocked(unit, foe);
                    var preview = blocked is null ? drill.AttackPreview(unit, foe).Detail : blocked;
                    Choice($"Attack {foe.Name.ToLowerInvariant()}\n{preview}", () => Order(() => drill.OrderAttack(unit, foe)), blocked);
                }
                else if (at == unit.At)
                    Write("Already on this square — stationary turns are not available; facing updates only on horizontal movement.", 15, Ui.Faded);
                else
                {
                    var blocked = drill.MoveBlocked(unit, at);
                    var moveInfo = drill.MovePreview(unit, at).Summary;
                    // Disabled choices replace the subtitle with the reason. Keep the route readable.
                    if (blocked is not null) Write(moveInfo, 17);
                    Choice($"Move to column {at.X + 1}, row {at.Y + 1}\n{moveInfo}",
                        () => Order(() => drill.OrderMove(unit, at)), blocked);
                }
            }

            Choice("Scout from this position\nSpends 1 order (triggers defender reply, does not rally morale). Reveals hidden foes within 3 squares with sight; reveals persist.", () => Order(() => drill.Scout(unit)));
        }
        else if (destination is { } inspect && drill.At(inspect) is { } opponent)
        {
            var facing = opponent.Facing > 0 ? "East →" : "West ←";
            Write($"{opponent.Name} · {opponent.Hands} hands · {opponent.Morale} morale ({TownDrill.MoraleBand(opponent)}) · Facing {facing} · Move {drill.MoveReach(opponent)} · Reach {opponent.Range}", 18);
            Write($"{TownDrill.RoleSummary(opponent.Role)} — {drill.OrderBlocked(opponent)}", 15, Ui.Faded);
        }

        foreach (var lost in drill.Units.Where(u => drill.Visible(u) && !u.Steady))
            Write($"{(lost.Friendly ? "Friendly" : "Defender")} · {lost.Name} · {(lost.Routed ? $"{lost.Hands} routed survivors (rejoin at boats)" : "out of action")}", 16, lost.Friendly ? Ui.Red : Ui.Green);
        Choice("Withdraw to the boats\nEnds practice immediately with no campaign cost.", () => Order(drill.Withdraw));
        Foot.Say("Arrows and Enter  select and order      Esc  leave drill", "D-pad and {A}  select and order      {B}  leave drill");
    }

    private string CellTooltip(DrillCell cell)
    {
        var baseText = $"Col {cell.X + 1}, row {cell.Y + 1} · {TownDrill.Terrain(cell)}";
        if (selected is not { Steady: true } unit) return baseText;
        if (drill.At(cell) is { Friendly: false } foe)
            return $"{baseText} · {foe.Name}: {drill.AttackBlocked(unit, foe) ?? "Legal target"}";
        if (cell == unit.At) return $"{baseText} · Selected";
        return $"{baseText} · {drill.MoveBlocked(unit, cell) ?? "Legal move"}";
    }

    private string CellName(DrillCell at) => drill.At(at)?.Role switch
    {
        DrillRole.AssaultParty => "A",
        DrillRole.Muskets => "M",
        DrillRole.Veterans => "V",
        DrillRole.Guides => "G",
        DrillRole.Militia => "m",
        DrillRole.Watch => "w",
        DrillRole.Horse => "h",
        _ => TownDrill.Terrain(at) switch
        {
            DrillGround.Grove => "♣",
            DrillGround.Wall => "▪",
            DrillGround.Gate => "◇",
            _ => "·",
        }
    };

    private void Select(DrillCell at)
    {
        var visible = drill.At(at);
        if (visible is { Friendly: true } unit) selected = unit;
        Sound.Play(visible switch { { Friendly: true } => "stamp", { Friendly: false } => "sighted", _ => "page" }, .42f);
        destination = at;
        Refresh();
    }

    private void Order(Action order)
    {
        var steady = drill.Units.Where(u => u.Steady && u.Friendly).ToDictionary(u => u, u => u.Morale);
        var priorOrders = drill.Orders;
        order();
        var gaveGround = steady.Any(pair => !pair.Key.Steady || pair.Key.Morale < pair.Value);
        if (drill.Result is not null)
        {
            var won = drill.Units.Any(u => u.Friendly && u.Steady && u.At == TownDrill.Gate)
                || !drill.Units.Any(u => !u.Friendly && u.Steady);
            Sound.Play(won ? "encounter_gain" : "shore_retreat", .6f);
        }
        else if (drill.Orders != priorOrders)
            Sound.Play(gaveGround ? "encounter_loss" : "assault_order", .59f);
        if (selected is { Steady: false }) selected = null;
        destination = null;
        RefreshPage();
    }
}
