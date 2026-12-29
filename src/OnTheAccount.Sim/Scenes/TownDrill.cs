namespace OnTheAccount.Sim;

public enum DrillGround { Road, Grove, Wall, Gate }
public enum DrillRole { AssaultParty, Muskets, Veterans, Guides, Militia, Watch, Horse }
public readonly record struct DrillCell(int X, int Y)
{
    public int Distance(DrillCell other) => Math.Abs(X - other.X) + Math.Abs(Y - other.Y);
}

public sealed class DrillUnit(string name, DrillRole role, bool friendly, DrillCell at, int hands, int front)
{
    public string Name { get; } = name;
    public DrillRole Role { get; } = role;
    public bool Friendly { get; } = friendly;
    public DrillCell At { get; internal set; } = at;
    public int Hands { get; internal set; } = hands;
    public int Morale { get; internal set; } = 80;
    public int Facing { get; internal set; } = front;
    public bool Routed => Hands > 0 && Morale <= 0;
    public bool Steady => Hands > 0 && Morale > 0;
    public int Range => Role switch { DrillRole.Muskets or DrillRole.Militia => 3, DrillRole.Guides or DrillRole.Watch => 2, _ => 1 };
}

/// <summary>A self-contained rehearsal. Orders affect counters on the sketch and never spend the career's hands.</summary>
public sealed class TownDrill
{
    public const int Width = 7;
    public const int Height = 5;
    public static DrillCell Gate { get; } = new(6, 1);
    private readonly DrillUnit[] units;
    private readonly HashSet<DrillUnit> revealed = [];
    private readonly int startingHands;
    private int watch;

    public TownDrill(int hands, int garrison, double readiness, bool ally)
    {
        hands = Math.Clamp(hands, 18, 150);
        var defenders = Math.Clamp((int)Math.Round(garrison * readiness), 6, 150);
        List<DrillUnit> placed =
        [
            new("Assault party", DrillRole.AssaultParty, true, new(0, 2), hands / 3, 1),
            new("Muskets", DrillRole.Muskets, true, new(0, 3), hands / 3, 1),
            new("Veterans", DrillRole.Veterans, true, new(0, 1), hands - 2 * (hands / 3), 1),
            new("Militia", DrillRole.Militia, false, new(4, 3), defenders / 3, -1),
            new("Town watch", DrillRole.Watch, false, new(5, 1), defenders / 3, -1),
            new("Mounted patrol", DrillRole.Horse, false, new(4, 0), defenders - 2 * (defenders / 3), -1),
        ];
        if (ally) placed.Add(new("Local guides", DrillRole.Guides, true, new(0, 4), 6, 1));
        units = [..placed];
        startingHands = units.Where(u => u.Friendly).Sum(u => u.Hands);
        foreach (var u in units.Where(u => u.Friendly || Terrain(u.At) != DrillGround.Grove))
            revealed.Add(u);
    }

    public IReadOnlyList<DrillUnit> Units => units;
    public int Orders { get; private set; }
    public string Message { get; private set; } = "The roads are marked. The side lane passes through a grove, where there may be militia.";
    public string? Result { get; private set; }
    public int Casualties => startingHands - units.Where(u => u.Friendly).Sum(u => u.Hands);
    public int Rejoined => units.Where(u => u.Friendly && u.Routed).Sum(u => u.Hands);

    public bool Visible(DrillUnit unit) => revealed.Contains(unit);
    public DrillUnit? At(DrillCell cell) => units.FirstOrDefault(u => u.At == cell && u.Steady && Visible(u));
    private static bool OnMap(DrillCell at) => at.X >= 0 && at.X < Width && at.Y >= 0 && at.Y < Height;

    public static DrillGround Terrain(DrillCell at) => at == Gate ? DrillGround.Gate : (at.X, at.Y) switch
    {
        (2, 3) or (3, 3) or (4, 3) or (5, 3) or (1, 4) or (4, 4) => DrillGround.Grove,
        (2, 2) or (3, 2) or (5, 2) or (5, 4) => DrillGround.Wall,
        _ => DrillGround.Road,
    };

    private bool InSight(DrillCell start, DrillCell end)
    {
        var distance = start.Distance(end);
        for (var step = 1; step < distance; step++)
        {
            var x = (int)Math.Round(start.X + (end.X - start.X) * (double)step / distance);
            var y = (int)Math.Round(start.Y + (end.Y - start.Y) * (double)step / distance);
            if (Terrain(new(x, y)) == DrillGround.Wall) return false;
        }
        return true;
    }

    public string? MoveBlocked(DrillUnit unit, DrillCell at)
    {
        if (!OnMap(at) || Terrain(at) == DrillGround.Wall) return "Wall · impassable";
        if (units.Any(other => other.Steady && Visible(other) && other.At == at)) return "The square is occupied.";
        var distance = at.Distance(unit.At);
        var reach = unit.Role == DrillRole.Horse && Terrain(unit.At) == DrillGround.Road ? 3 : Terrain(unit.At) == DrillGround.Grove ? 1 : 2;
        var cost = distance + (distance > 1 && Terrain(at) == DrillGround.Grove ? 1 : 0);
        // Two- and three-step moves travel in straight lines. One-step moves can
        // take a turn without jumping over a wall or an occupied square.
        if (cost > reach || distance > 1 && at.X != unit.At.X && at.Y != unit.At.Y) return "Beyond one move.";
        if (!InSight(unit.At, at)) return "A wall cuts off that move.";
        if (units.Any(other => other != unit && other.Steady && Visible(other) && unit.At.Distance(other.At) + other.At.Distance(at) == distance))
            return "Another formation blocks the way.";
        return null;
    }

    public bool CanAttack(DrillUnit unit, DrillUnit target) => Visible(target) && target.Steady && unit.Steady &&
        unit.Friendly != target.Friendly && unit.At.Distance(target.At) <= unit.Range && InSight(unit.At, target.At);

    public (int Loss, int Shock, string Detail) AttackPreview(DrillUnit unit, DrillUnit target)
    {
        var enfilade = (unit.At.X - target.At.X) * target.Facing <= 0;
        var shelter = Terrain(target.At) == DrillGround.Grove;
        var charge = unit.Role == DrillRole.Horse && !shelter;
        var close = unit.At.Distance(target.At) == 1;
        var k = unit.Role switch
        {
            DrillRole.Veterans when close => .7,
            DrillRole.Muskets when !close => .5,
            DrillRole.Watch when close => .65,
            DrillRole.Horse when charge => .6,
            DrillRole.Horse => .24,
            _ => .36,
        };
        var force = (int)Math.Ceiling(unit.Hands * k * (shelter ? .65 : 1) * (enfilade ? 1.3 : 1));
        var loss = Math.Min(target.Hands, Math.Max(1, force));
        var shock = 12 + 4 * loss + (enfilade ? 9 : 0) + (charge ? 7 : 0);
        return (loss, shock, $"{(enfilade ? "Flank" : "Front")} · {(shelter ? "Grove cover" : charge ? "Mounted charge" : "Clear line")} · {loss} casualties · {shock} morale");
    }

    public void OrderMove(DrillUnit unit, DrillCell at)
    {
        if (Result is not null || !units.Contains(unit) || !unit.Friendly || !unit.Steady || MoveBlocked(unit, at) is not null) return;
        var hidden = units.FirstOrDefault(u => u.At == at && u.Steady && !Visible(u));
        if (hidden is not null)
        {
            revealed.Add(hidden);
            Message = $"{hidden.Name} reveals itself in the grove and stops the move.";
        }
        else
        {
            Move(unit, at);
            Message = $"{unit.Name} takes {(Terrain(at) == DrillGround.Grove ? "cover in the grove" : "the new position")}.";
        }
        Turn();
    }

    public void OrderAttack(DrillUnit unit, DrillUnit target)
    {
        if (Result is not null || !units.Contains(unit) || !unit.Friendly || !units.Contains(target) || !CanAttack(unit, target)) return;
        Message = Attack(unit, target);
        Turn();
    }

    public void Scout(DrillUnit unit)
    {
        if (Result is not null || !units.Contains(unit) || !unit.Friendly || !unit.Steady) return;
        var found = units.Where(u => u.Steady && !Visible(u) && u.At.Distance(unit.At) <= 3 && InSight(unit.At, u.At)).ToArray();
        foreach (var u in found) revealed.Add(u);
        Message = found.Length > 0 ? $"You identify {string.Join(", ", found.Select(u => u.Name.ToLowerInvariant()))} in the grove." : "You see no hidden formation from here.";
        Turn();
    }

    public void Withdraw() => Result ??= "You withdraw to the boats.";

    private static void Move(DrillUnit unit, DrillCell at)
    {
        if (at.X != unit.At.X) unit.Facing = Math.Sign(at.X - unit.At.X);
        unit.At = at;
    }

    private string Attack(DrillUnit unit, DrillUnit target)
    {
        revealed.Add(unit);
        var (loss, morale, _) = AttackPreview(unit, target);
        target.Hands -= loss;
        target.Morale = Math.Max(0, target.Morale - morale);
        return $"{unit.Name} hits {target.Name.ToLowerInvariant()}. {loss} casualties.{(target.Routed ? " The survivors break and run." : "")}";
    }

    private void Turn()
    {
        Orders++;
        if (units.Any(u => u.Friendly && u.Steady && u.At == Gate))
        {
            Result = "You secure the gate while the defenders are still in the field.";
            return;
        }

        var defence = units.Where(u => !u.Friendly && u.Steady).ToArray();
        if (defence.Length == 0)
        {
            Result = "The defending force has broken.";
            return;
        }

        var home = units.Where(u => u.Friendly && u.Steady).ToArray();
        var defender = defence[watch++ % defence.Length];
        if (home.Where(u => CanAttack(defender, u)).MinBy(u => u.Hands) is { } target)
            Message += " " + Attack(defender, target);
        else if (defender.Role == DrillRole.Horse)
        {
            var nearest = home.MinBy(u => u.At.Distance(defender.At));
            if (nearest is not null)
            {
                var at = new DrillCell(defender.At.X - 1, defender.At.Y);
                if (at.Distance(nearest.At) < defender.At.Distance(nearest.At) && MoveBlocked(defender, at) is null &&
                    !units.Any(u => u.Steady && u.At == at))
                    Move(defender, at);
            }
        }

        if (!units.Any(u => u.Friendly && u.Steady)) Result = "The landing party breaks and returns to the boats.";
    }
}
