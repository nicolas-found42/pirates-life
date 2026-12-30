namespace OnTheAccount.Sim;

public sealed partial class Career
{
    private const double RaidThreshold = 65;
    private const double RaidRange = 1000;

    private Hideout CoveDefences => State.Hideout;
    public double HideoutExposure => CoveDefences.Exposure;
    public HideoutRaid? Raid => CoveDefences.Raid;
    public IEnumerable<Prize> HideoutGuards => CoveDefences.Guards;
    public bool IsHideoutGuard(Prize prize) => CoveDefences.Guards.Contains(prize);

    private void ExposeHideout(double amount, string reason)
    {
        if (HomeCove is not { } cove) return;
        var before = HideoutExposure;
        CoveDefences.Exposure = Math.Min(100, before + amount * (1.35 - cove.Secrecy * .15));
        if (before < RaidThreshold && HideoutExposure >= RaidThreshold)
            Note(LogKind.Name, $"{cove.Name} is being talked about. {reason}",
                $"Cove exposure rose from {before:0.#}% to {HideoutExposure:0.#}%.");
    }

    private void ResetHideoutExposure()
    {
        CoveDefences.Exposure = 0;
        CoveDefences.Raid = null;
        CoveDefences.RaidRest = 0;
        CoveDefences.LastRaidOutcome = null;
    }

    public string? HideoutGuardRefusal(Prize prize)
    {
        if (!VisitingHideout || !CanSave) return "Give orders at your cove, once the waters are quiet.";
        if (IsHideoutGuard(prize)) return null;
        if (!State.Prizes.Contains(prize)) return "She must be sailing with you.";
        if (Skipper(prize) is null) return "Put an officer in command in port first.";
        if (PrizeCrew(prize) < Rules.Ships[prize.Kind].MinCrew) return "She needs enough hands to sail.";
        if (Laden > Hold - PrizeHold(prize) + .01)
            return "Unload some cargo before detaching her from your fleet.";
        return null;
    }

    public Reply OrderHideoutGuard(Prize prize)
    {
        if (HideoutGuardRefusal(prize) is { } reason) return Reply.No(reason);
        string text;
        if (IsHideoutGuard(prize))
        {
            CoveDefences.Guards.Remove(prize);
            State.Prizes.Add(prize);
            text = $"The {prize.Name} rejoins your travelling fleet.";
        }
        else
        {
            CountTheDead();
            ResetFleetOrder(prize);
            Stow(prize);
            State.Prizes.Remove(prize);
            CoveDefences.Guards.Add(prize);
            text = $"The {prize.Name} stays behind to defend {HomeCove!.Name}.";
        }
        EquipFleet();
        ExposeHideout(8, $"Someone saw the {prize.Name} in the offing.");
        Note(LogKind.Sea, text);
        return Reply.Yes(text);
    }

    private bool CanRaidHideout(Vessel ship) =>
        World.Find(ship.Ship) is not { Fate: not Fate.Afloat } && ship.Hull >= .35 &&
        ship.Crew >= Rules.Ships[ship.Kind].MinCrew &&
        (ship.Trade == Trade.Warship && (Outlawed || Hostile(ship.Nation)) && !HasPardon(ship.Nation) ||
         RivalOf(ship) is { Status: RivalStatus.Active } rival && RivalWantsPlayer(rival));

    private void TendRaids()
    {
        if (HomeCove is not { } cove) return;
        foreach (var guard in CoveDefences.Guards.ToArray())
            if (Skipper(guard) is { WarnedUntil: > 0 } commander && commander.WarnedUntil <= Day)
                LoseOfficer(commander, $"they took the guard ship from {cove.Name}");
        if (Raid is { } raid)
        {
            var ship = State.Vessels.Find(v => v.Id == raid.Vessel);
            if (ship is null || !CanRaidHideout(ship))
            {
                Note(LogKind.Sea, $"The {raid.Attacker} no longer threatens the cove.");
                CoveDefences.Raid = null;
                CoveDefences.RaidRest = Day + 10;
            }
            else if (Day >= raid.Due)
                ResolveHideoutRaid(raid, ship, withFlagship: false, evacuate: false);
            return;
        }
        if (HideoutExposure >= RaidThreshold && Day >= CoveDefences.RaidRest)
        {
            var at = Rules.Chart.Aim(cove.Mark);
            var attacker = State.Vessels.Where(v => !v.Lying && CanRaidHideout(v))
                .Where(v => !Promised(v))
                .Where(v => v.Id != State.Consort?.Vessel)
                .MinBy(v => (VesselPosition(v) - at).Length);
            if (attacker is not null && (VesselPosition(attacker) - at).Length < RaidRange)
            {
                var due = Day + 3 + 3 * CoveDefences.Lookout;
                CoveDefences.Raid = new(attacker.Id, attacker.Name, due, PatrolMight(attacker));
                Note(LogKind.Battle, $"The {attacker.Name} is sounding the approaches to {cove.Name}. " +
                    $"Her boats are expected in {due - Day:0} days. Return to the cove to meet them.");
                return;
            }
        }
        // An isolated cove grows quiet when traffic and construction stop.
        CoveDefences.Exposure = Math.Max(0, HideoutExposure - (.08 + cove.Secrecy * .04));
    }

    private Vec2 VesselPosition(Vessel vessel) => World.Find(vessel.Ship)?.Position ?? vessel.Position;

    private double StationedMight(Prize prize)
    {
        var skill = Skipper(prize)?.Skill ?? 0;
        var ship = World.Find(prize.Ship);
        return (.55 * PrizeFightingCrew(prize) + 1.8 * (ship?.Guns ?? prize.Guns) * Effect(prize.Fittings, Fitting.FinePowder))
            * (ship?.Hull ?? prize.Hull) * (1 + .15 * skill);
    }

    public double HideoutDefence => HomeCove is { } cove
        ? 8 + 3 * cove.Shelter + 24 * CoveDefences.Battery + HideoutGuards.Sum(StationedMight)
        : 0;

    public double HereDefence => HideoutDefence + (.55 * Player.FightingCrew + 1.8 * Player.Guns) * Player.Hull
        + State.Prizes.Where(p => Skipper(p) is not null).Sum(StationedMight);

    public IReadOnlyList<string> HideoutLookout()
    {
        if (!AtHideout || HomeCove is not { } cove || CoveDefences.Lookout == 0) return [];
        List<string> reports = [];
        if (Raid is { } raid)
            reports.Add($"Expect the {raid.Attacker} to raid in {Math.Max(0, Math.Ceiling(raid.Due - Day)):0} days.");
        var at = Rules.Chart.Aim(cove.Mark);
        var reach = (180 + 165 * CoveDefences.Lookout) * World.Clearness;
        var ships = State.Vessels.Where(v => !v.Lying)
            .Select(v => (Vessel: v, Gap: (VesselPosition(v) - at).Length))
            .Where(s => s.Gap <= reach)
            .OrderBy(s => s.Gap)
            .Take(CoveDefences.Lookout * 2);
        foreach (var (ship, gap) in ships)
            reports.Add($"{ship.Name} · {gap:0} m out, bound for {PlaceName(ship.To)}.");
        if (reports.Count == 0) reports.Add("No ships were seen from the lookout.");
        return reports;
    }

    public IReadOnlyList<SceneChoice> HideoutRaidChoices()
    {
        if (Raid is not { } raid) return [];
        var why = !VisitingHideout || !CanSave ? "Return to the cove and prepare outside battle." : null;
        return
        [
            new("defend", "Meet the raiders with your fleet",
                $"Bring {HereDefence:0.#} strength against {raid.Strength:0.#}. Ships taking part can be damaged.", Closed: why),
            new("evacuate", "Ferry the stores aboard",
                "Save up to half the gold and as much as half the cargo within your hold space. The battery and guards fend for themselves.", Closed: why),
        ];
    }

    public Reply ChooseHideoutRaid(string key)
    {
        var choice = HideoutRaidChoices().FirstOrDefault(c => c.Key == key);
        if (choice is null || Raid is not { } raid || State.Vessels.Find(v => v.Id == raid.Vessel) is not { } attacker)
            return Reply.No("There is no raid to settle.");
        if (choice.Closed is { } why) return Reply.No(why);
        if (!CanRaidHideout(attacker)) return Reply.No("The attackers have abandoned the raid.");
        return Reply.Yes(ResolveHideoutRaid(raid, attacker, withFlagship: key == "defend", evacuate: key == "evacuate"));
    }

    private string ResolveHideoutRaid(HideoutRaid raid, Vessel attacker, bool withFlagship, bool evacuate)
    {
        var home = CoveDefences;
        var strength = withFlagship ? HereDefence : HideoutDefence;
        var held = strength >= raid.Strength;
        home.Raid = null;
        home.RaidRest = Day + 30;
        home.Exposure = held ? 32 : 20;

        foreach (var guard in HideoutGuards)
        {
            guard.Hull = RaidWear(guard.Hull, held ? .10 : .24);
            guard.Sails = RaidWear(guard.Sails, held ? .05 : .15);
        }
        if (withFlagship)
        {
            Player.Fit(hull: RaidWear(Player.Hull, held ? .06 : .18));
            foreach (var prize in State.Prizes.Where(p => Skipper(p) is not null))
            {
                var damage = held ? .06 : .18;
                if (World.Find(prize.Ship) is { } live)
                    live.Fit(hull: RaidWear(live.Hull, damage));
                else prize.Hull = RaidWear(prize.Hull, damage);
            }
        }

        var withdrawal = evacuate ? EvacuateCoveStores() : "";
        var outcome = held
            ? $"The guns and defenders at {HomeCove!.Name} drove off the {attacker.Name}."
            : $"{attacker.Name}'s boat crews broke through at {HomeCove!.Name}. {RaidDamage()}";
        HurtAttacker(attacker, held ? .18 : .06);
        var text = withdrawal + outcome;
        home.LastRaidOutcome = $"{Date:d MMM yyyy} · {text}";
        Note(LogKind.Battle, text, $"Defence {strength:0.#} against raid strength {raid.Strength:0.#}.");
        return text;
    }

    private static double RaidWear(double condition, double damage) => Math.Min(condition, Math.Max(.12, condition - damage));

    private string EvacuateCoveStores()
    {
        var gold = Math.Floor(CoveDefences.Gold * .5);
        CoveDefences.Gold -= gold;
        Company.Chest += gold;
        var carried = 0d;
        foreach (var good in Goods)
        {
            var tons = Math.Min(Room, Math.Floor(CoveDefences.Goods.GetValueOrDefault(good) * .5));
            if (tons <= 0) continue;
            CoveDefences.Goods[good] -= tons;
            Company.Cargo[good] += tons;
            carried += tons;
        }
        return $"You brought {gold:0} pesos and {carried:0.#} tons aboard. ";
    }

    private string RaidDamage()
    {
        var home = CoveDefences;
        var gold = Math.Min(home.Gold, Math.Ceiling(home.Gold * .45));
        home.Gold -= gold;
        var tons = 0d;
        foreach (var good in home.Goods.Keys.ToArray())
        {
            var taken = home.Goods[good] * .5;
            home.Goods[good] -= taken;
            tons += taken;
        }
        var building = (home.Battery, home.Dock, home.Storehouse, home.Lookout, home.Tavern) switch
        {
            (> 0, _, _, _, _) => "battery",
            (_, > 0, _, _, _) => "dock",
            (_, _, > 0, _, _) => "storehouse",
            (_, _, _, > 0, _) => "lookout",
            (_, _, _, _, > 0) => "tavern",
            _ => null,
        };
        switch (building)
        {
            case "battery": home.Battery--; break;
            case "dock": home.Dock--; break;
            case "storehouse": home.Storehouse--; break;
            case "lookout": home.Lookout--; break;
            case "tavern": home.Tavern--; break;
        }
        var destroyed = building is null ? "" : $" The {building} lost a level.";
        return $"They took {gold:0} pesos and {tons:0.#} tons from the stores.{destroyed}";
    }

    private void ValidateRaids()
    {
        var home = CoveDefences;
        if (!double.IsFinite(home.Exposure) || home.Exposure is < 0 or > 100 ||
            !double.IsFinite(home.RaidRest) || home.RaidRest < 0 ||
            HomeCove is null && (home.Guards.Count != 0 || home.Exposure > 0 || home.Raid is not null || home.LastRaidOutcome is not null) ||
            home.LastRaidOutcome is not null && string.IsNullOrWhiteSpace(home.LastRaidOutcome) ||
            home.Guards.Any(g => Skipper(g) is null || PrizeCrew(g) < Rules.Ships[g.Kind].MinCrew) ||
            home.Raid is { } raid && (raid.Vessel < 1 || string.IsNullOrWhiteSpace(raid.Attacker) ||
                !double.IsFinite(raid.Due) || raid.Due < 0 || !double.IsFinite(raid.Strength) || raid.Strength < 1))
            throw new InvalidDataException("The cove has invalid defences or raid orders.");
    }
}
