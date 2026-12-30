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
        EmbarkedHands = Math.Max(0, hands);
        FieldedCompanyHands = Math.Clamp(hands, 18, 150);
        ReservedHands = Math.Max(0, EmbarkedHands - FieldedCompanyHands);
        AlliedHands = ally ? 6 : 0;
        var defenders = Math.Clamp((int)Math.Round(garrison * readiness), 6, 150);
        DefenderHands = defenders;
        List<DrillUnit> placed =
        [
            new("Assault party", DrillRole.AssaultParty, true, new(0, 2), FieldedCompanyHands / 3, 1),
            new("Muskets", DrillRole.Muskets, true, new(0, 3), FieldedCompanyHands / 3, 1),
            new("Veterans", DrillRole.Veterans, true, new(0, 1), FieldedCompanyHands - 2 * (FieldedCompanyHands / 3), 1),
            new("Militia", DrillRole.Militia, false, new(4, 3), defenders / 3, -1),
            new("Town watch", DrillRole.Watch, false, new(5, 1), defenders / 3, -1),
            new("Mounted patrol", DrillRole.Horse, false, new(4, 0), defenders - 2 * (defenders / 3), -1),
        ];
        if (ally) placed.Add(new("Local guides", DrillRole.Guides, true, new(0, 4), AlliedHands, 1));
        units = [..placed];
        startingHands = units.Where(u => u.Friendly).Sum(u => u.Hands);
        foreach (var u in units.Where(u => u.Friendly || Terrain(u.At) != DrillGround.Grove))
            revealed.Add(u);
    }

    public IReadOnlyList<DrillUnit> Units => units;
    public int EmbarkedHands { get; }
    public int FieldedCompanyHands { get; }
    public int ReservedHands { get; }
    public int AlliedHands { get; }
    public int DefenderHands { get; }
    public int Orders { get; private set; }
    public string Message { get; private set; } = "The roads are marked. The side lane passes through a grove, where there may be militia.";
    public string? LastDefenderAction { get; private set; }
    public string? NextDefenderName => NextDefender is { } next
        ? Visible(next) ? next.Name : "Concealed defender"
        : null;
    public string? Result { get; private set; }
    public int Casualties => startingHands - units.Where(u => u.Friendly).Sum(u => u.Hands);
    public int Rejoined => units.Where(u => u.Friendly && u.Routed).Sum(u => u.Hands);
    public int SteadyHands => units.Where(u => u.Friendly && u.Steady).Sum(u => u.Hands);
    public int ReturningHands => SteadyHands + Rejoined + ReservedHands;
    public int CompanySteadyHands => units.Where(u => u.Friendly && u.Role != DrillRole.Guides && u.Steady).Sum(u => u.Hands);
    public int CompanyRoutedHands => units.Where(u => u.Friendly && u.Role != DrillRole.Guides && u.Routed).Sum(u => u.Hands);
    public int CompanyCasualties => FieldedCompanyHands - units.Where(u => u.Friendly && u.Role != DrillRole.Guides).Sum(u => u.Hands);
    public int CompanyReturningHands => CompanySteadyHands + CompanyRoutedHands + ReservedHands;
    public int AlliedSteadyHands => units.Where(u => u.Role == DrillRole.Guides && u.Steady).Sum(u => u.Hands);
    public int AlliedRoutedHands => units.Where(u => u.Role == DrillRole.Guides && u.Routed).Sum(u => u.Hands);
    public int AlliedCasualties => AlliedHands - units.Where(u => u.Role == DrillRole.Guides).Sum(u => u.Hands);
    public IReadOnlyList<DrillUnit> EligibleFormations => Result is null ? units.Where(u => u.Friendly && u.Steady).ToArray() : [];
    public DrillUnit? NextDefender
    {
        get
        {
            if (Result is not null) return null;
            var defence = units.Where(u => !u.Friendly && u.Steady).ToArray();
            return defence.Length == 0 ? null : defence[watch % defence.Length];
        }
    }

    public string PreDeploymentBrief =>
        $"Fixed 7×5 flat sketch (no elevation): north road past walls to the gate (col 7, row 2) and south grove lane. " +
        $"Fixed west-edge deployment along col 1 (Veterans row 2, Assault party row 3, Muskets row 4; optional 6 Local Guides row 5; no alternate anchors; 18–150 company hands fielded, remainder to Veterans, excess in reserve). " +
        $"Defenders always field {DefenderHands} effective hands (clamped 6–150) as Militia (hidden in grove), Town Watch and Mounted Patrol (remainder to Horse) across all towns and difficulties. " +
        $"No artillery, grenades or enemy guides; optional 6 Local Guides reinforce attackers only.";

    public static string MoraleBand(DrillUnit unit) => unit.Hands <= 0 ? "Out of action"
        : unit.Morale <= 0 ? "Routed"
        : unit.Morale < 25 ? "Near rout"
        : unit.Morale < 50 ? "Shaken"
        : "Steady";

    public static string RoleSummary(DrillRole role) => role switch
    {
        DrillRole.AssaultParty => "Close assault · Move 2 (1 in grove) · Reach 1 · 0.36/hand melee",
        DrillRole.Muskets => "Volley line · Move 2 (1 in grove) · Reach 3 (4th sq out of range) · 0.50/hand ranged, 0.36/hand adjacent",
        DrillRole.Veterans => "Elite assault (takes remainder hands) · Move 2 (1 in grove) · Reach 1 · 0.70/hand melee",
        DrillRole.Guides => "Optional allied ranged guides (6 hands) · Move 2 (1 in grove) · Reach 2 · 0.36/hand",
        DrillRole.Militia => "Garrison skirmishers (start hidden in grove) · Move 2 (1 in grove) · Reach 3 · 0.36/hand",
        DrillRole.Watch => "Town guard · Move 2 (1 in grove) · Reach 2 · 0.65/hand melee, 0.36/hand ranged",
        DrillRole.Horse => "Mounted patrol (takes defender remainder) · Move 3 on road (1 in grove) · Reach 1 · 0.60/hand open charge (+7 shock), 0.24/hand into grove",
        _ => "",
    };

    public string? OrderBlocked(DrillUnit unit)
    {
        if (Result is not null) return "The rehearsal has already ended.";
        if (!units.Contains(unit)) return "That formation is not on this board.";
        if (!unit.Friendly) return "Opposing formations cannot be ordered. Select a steady friendly formation.";
        if (unit.Hands <= 0) return $"{unit.Name} has no hands left and cannot act.";
        if (unit.Routed) return $"{unit.Name} is routed and cannot act; its {unit.Hands} survivors rejoin at the boats.";
        return null;
    }

    public int MoveReach(DrillUnit unit) =>
        unit.Role == DrillRole.Horse && Terrain(unit.At) == DrillGround.Road ? 3 : Terrain(unit.At) == DrillGround.Grove ? 1 : 2;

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

    private static DrillCell[] CardinalPath(DrillCell start, DrillCell end)
    {
        if (start == end || (start.X != end.X && start.Y != end.Y)) return [];
        var dx = Math.Sign(end.X - start.X);
        var dy = Math.Sign(end.Y - start.Y);
        var distance = start.Distance(end);
        var cells = new DrillCell[distance];
        for (var step = 1; step <= distance; step++)
            cells[step - 1] = new(start.X + dx * step, start.Y + dy * step);
        return cells;
    }

    private static int MoveCost(DrillCell start, DrillCell end)
    {
        var distance = end.Distance(start);
        if (distance <= 1) return distance;
        var path = CardinalPath(start, end);
        return distance + path.Count(cell => Terrain(cell) == DrillGround.Grove);
    }

    public string? MoveBlocked(DrillUnit unit, DrillCell at)
    {
        if (at == unit.At) return "Already on this square — no stationary turn.";
        if (!OnMap(at) || Terrain(at) == DrillGround.Wall) return "Wall · impassable";
        if (units.Any(other => other.Steady && Visible(other) && other.At == at)) return "The square is occupied.";
        // Moves travel along straight cardinal lines; diagonal steps are not permitted.
        if (at.X != unit.At.X && at.Y != unit.At.Y) return "Straight cardinal lines only — no diagonal move.";
        if (!InSight(unit.At, at)) return "A wall cuts off that move.";
        var path = CardinalPath(unit.At, at);
        if (path.Any(cell => units.Any(other => other != unit && other.Steady && Visible(other) && other.At == cell)))
            return "Another formation blocks the way.";
        var reach = MoveReach(unit);
        var cost = MoveCost(unit.At, at);
        if (cost > reach) return "Beyond one move.";
        return null;
    }

    public (int Distance, int Cost, int Reach, int NewFacing, string Summary) MovePreview(DrillUnit unit, DrillCell at)
    {
        var distance = at.Distance(unit.At);
        var reach = MoveReach(unit);
        if (at == unit.At)
        {
            var hold = unit.Facing > 0 ? "East →" : "West ←";
            return (0, 0, reach, unit.Facing, $"Current square (col {at.X + 1}, row {at.Y + 1}) · Facing stays {hold} (no stationary turn)");
        }
        if (at.X != unit.At.X && at.Y != unit.At.Y)
        {
            var hold = unit.Facing > 0 ? "East →" : "West ←";
            return (distance, distance, reach, unit.Facing,
                $"Diagonal from ({unit.At.X + 1},{unit.At.Y + 1}) to ({at.X + 1},{at.Y + 1}) (not permitted; cardinal lines only) · Facing stays {hold}");
        }
        var path = CardinalPath(unit.At, at);
        var groves = distance > 1 ? path.Count(cell => Terrain(cell) == DrillGround.Grove) : 0;
        var cost = distance + groves;
        var newFacing = at.X != unit.At.X ? Math.Sign(at.X - unit.At.X) : unit.Facing;
        var facingNote = at.X == unit.At.X
            ? $"Facing stays {(newFacing > 0 ? "East →" : "West ←")} (vertical move; no stationary turn)"
            : $"Facing {(newFacing > 0 ? "East →" : "West ←")}";
        var pathText = string.Join(" → ", path.Prepend(unit.At).Select(c => $"({c.X + 1},{c.Y + 1})"));
        var wall = path.Where(cell => Terrain(cell) == DrillGround.Wall).Cast<DrillCell?>().FirstOrDefault();
        var blocker = path.Select(cell => units.FirstOrDefault(other => other != unit && other.Steady && Visible(other) && other.At == cell)).FirstOrDefault(u => u is not null);
        var obstacle = wall is { } w ? $" · Blocked by wall at ({w.X + 1},{w.Y + 1})"
            : blocker is not null ? $" · Blocked by {blocker.Name} at ({blocker.At.X + 1},{blocker.At.Y + 1})"
            : groves > 0 ? $" · +{groves} woodland cost" : "";
        var terrainNote = Terrain(at) == DrillGround.Grove
            ? "Grove cover (×0.65 incoming force; +1 cost per grove on multi-step moves; leaving grove limits reach to 1; does not re-hide spotted units)"
            : Terrain(at) == DrillGround.Gate ? "Town gate (securing it wins the drill)"
            : Terrain(at) == DrillGround.Wall ? "Wall (impassable)"
            : "Clear road";
        return (distance, cost, reach, newFacing, $"Path {pathText}{obstacle} · {terrainNote} · Cost {cost}/{reach} · {facingNote}");
    }

    public string? AttackBlocked(DrillUnit unit, DrillUnit target)
    {
        if (!unit.Steady) return OrderBlocked(unit) ?? "Formation cannot attack.";
        if (!Visible(target) || !target.Steady) return "Target is not a visible steady enemy.";
        if (unit.Friendly == target.Friendly) return "Cannot attack a friendly formation.";
        if (!InSight(unit.At, target.At)) return "Line of sight is blocked by a wall.";
        var distance = unit.At.Distance(target.At);
        if (distance > unit.Range) return $"Out of reach · taxicab distance {distance} exceeds max range {unit.Range} (diagonals count both axes).";
        return null;
    }

    public bool CanAttack(DrillUnit unit, DrillUnit target) => AttackBlocked(unit, target) is null;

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
        var fate = target.Hands <= loss ? " · eliminates target"
            : target.Morale <= shock ? " · breaks target (rout)" : "";
        var angleText = enfilade ? "Flank (×1.30, +9 shock)" : "Front (×1.00)";
        var groundText = shelter
            ? (unit.Role == DrillRole.Horse ? "Grove cover (horse 0.24/hand × 0.65)" : $"Grove cover ({k:0.00}/hand × 0.65)")
            : charge ? "Mounted charge (0.60/hand, +7 shock)" : $"Clear line ({k:0.00}/hand)";
        return (loss, shock, $"{angleText} · {groundText} · {loss} casualties · {shock} morale{fate} · exact roll, flat ground, attacker holds square (advancing takes a separate move order; 0 self morale cost)");
    }

    public void OrderMove(DrillUnit unit, DrillCell at)
    {
        if (Result is not null || !units.Contains(unit) || !unit.Friendly || !unit.Steady || MoveBlocked(unit, at) is not null) return;
        DrillUnit? hidden = null;
        foreach (var step in CardinalPath(unit.At, at))
        {
            hidden = units.FirstOrDefault(u => u.At == step && u.Steady && !Visible(u));
            if (hidden is not null) break;
        }
        if (hidden is not null)
        {
            revealed.Add(hidden);
            Message = $"{hidden.Name} reveals itself in the grove and stops the move.";
        }
        else
        {
            Move(unit, at);
            Message = $"You move the {unit.Name.ToLowerInvariant()} {(Terrain(at) == DrillGround.Grove ? "into cover in the grove" : "to the new position")}.";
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
        LastDefenderAction = null;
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
            LastDefenderAction = Attack(defender, target);
        else if (defender.Role == DrillRole.Horse)
        {
            var nearest = home.MinBy(u => u.At.Distance(defender.At));
            if (nearest is not null)
            {
                var currentGap = defender.At.Distance(nearest.At);
                var reach = MoveReach(defender);
                DrillCell? best = null;
                var bestGap = currentGap;
                var bestRoad = false;
                foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
                    for (var step = 1; step <= reach; step++)
                    {
                        var at = new DrillCell(defender.At.X + dx * step, defender.At.Y + dy * step);
                        if (MoveBlocked(defender, at) is not null || units.Any(u => u.Steady && u.At == at)) continue;
                        var gap = at.Distance(nearest.At);
                        var open = Terrain(at) != DrillGround.Grove;
                        if (gap < bestGap || (gap == bestGap && best is not null && open && !bestRoad))
                            (best, bestGap, bestRoad) = (at, gap, open);
                    }
                if (best is { } move)
                {
                    Move(defender, move);
                    LastDefenderAction = $"{defender.Name} advances to column {move.X + 1}, row {move.Y + 1}.";
                }
                else LastDefenderAction = $"{defender.Name} holds its ground.";
            }
            else LastDefenderAction = $"{defender.Name} holds its ground.";
        }
        else
        {
            LastDefenderAction = Visible(defender)
                ? $"{defender.Name} holds its position."
                : "A concealed defender holds its position.";
        }

        if (!units.Any(u => u.Friendly && u.Steady)) Result = "The landing party breaks and returns to the boats.";
    }
}
