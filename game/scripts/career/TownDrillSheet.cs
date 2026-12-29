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
    protected override string Subtitle => $"A tabletop exercise · {drill.Orders} orders given";
    protected override (float Left, float Right) Place => (.17f, .92f);

    protected override void Fill()
    {
        Write(drill.Message, 18);
        if (drill.Result is { } result)
        {
            Write(result, 23);
            Write($"{drill.Casualties} casualties in the exercise. {drill.Rejoined} routed hands survived and rejoined at the boats.", 18);
            Choice("Return to the harbour survey", Back);
            return;
        }

        if (drill.Orders == 0 && selected is null)
            Choice(allies ? "Rehearse without local allies" : "Include a local allied guide party", () =>
            {
                allies = !allies;
                drill = new(brief.LandableCrew, brief.Garrison, brief.Readiness, allies);
                Refresh();
            });

        Write("Choose a friendly formation and a square. Each committed order gives one defending formation a turn.", 16);
        Write("A assault · M muskets · V veterans · G guides     m militia · w watch · h horse", 16);
        Write("· road     ♣ grove     ▪ wall     ◇ gate", 16);
        for (var y = 0; y < TownDrill.Height; y++)
        {
            var row = Row();
            for (var x = 0; x < TownDrill.Width; x++)
            {
                var cell = new DrillCell(x, y);
                var square = row.Button(CellName(cell), () => Select(cell), 17);
                square.SizeFlagsHorizontal = Godot.Control.SizeFlags.ExpandFill;
                square.TooltipText = $"Column {x + 1}, row {y + 1} · {TownDrill.Terrain(cell)}";
                if (square is InkButton ink) ink.SetTab(destination == cell || selected is { At: var at } && at == cell);
            }
        }

        if (selected is { Steady: true } unit)
        {
            Write($"{unit.Name} · {unit.Hands} hands · {unit.Morale} morale", 20);
            if (destination is { } at)
            {
                if (drill.At(at) is { Friendly: false } foe)
                {
                    var hasShot = drill.CanAttack(unit, foe);
                    var preview = hasShot ? drill.AttackPreview(unit, foe).Detail : "Out of reach or sight.";
                    Choice($"Attack {foe.Name.ToLowerInvariant()}\n{preview}", () => Order(() => drill.OrderAttack(unit, foe)), hasShot ? null : preview);
                }
                else if (at != unit.At)
                    Choice($"Move to column {at.X + 1}, row {at.Y + 1}\n{TownDrill.Terrain(at)}", () => Order(() => drill.OrderMove(unit, at)), drill.MoveBlocked(unit, at));
            }

            Choice("Scout from this position\nLook for a concealed formation within three squares.", () => Order(() => drill.Scout(unit)));
        }
        else if (destination is { } inspect && drill.At(inspect) is { } opponent)
            Write($"{opponent.Name} · {opponent.Hands} hands · {opponent.Morale} morale · reach {opponent.Range}", 18);

        foreach (var lost in drill.Units.Where(u => drill.Visible(u) && !u.Steady))
            Write($"{lost.Name} · {(lost.Routed ? $"{lost.Hands} routed survivors" : "out of action")}", 16);
        Choice("Withdraw to the boats", () => Order(drill.Withdraw));
        Foot.Say("Arrows and Enter  select and order      Esc  leave drill", "D-pad and {A}  select and order      {B}  leave drill");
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
