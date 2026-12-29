namespace OnTheAccount.Sim;

public sealed partial class Career
{
    public static IReadOnlyList<Cove> Coves { get; } = Array.AsReadOnly<Cove>(
    [
        new("mark28", "Mangrove Pocket", 4, 2, 5),
        new("mark41", "Pilot's Cut", 2, 5, 2),
        new("mark62", "Mosquito Reach", 3, 2, 4),
        new("mark104", "Black Sands", 5, 3, 3),
    ]);

    public const int HideoutFoundingCost = 600;
    public const double CoveRange = 90;
    private Hideout Hideaway => State.Hideout;
    public Cove? HomeCove => Coves.FirstOrDefault(cove => cove.Mark == Hideaway.Mark);
    private bool InCoveReach(Cove cove) =>
        Rules.Chart.Marks.ContainsKey(cove.Mark) && (Player.Position - Rules.Chart.Aim(cove.Mark)).Length <= CoveRange;

    public Cove? NearbyCove => (AtSea && CanSave || VisitingHideout) && Player.Fate == Fate.Afloat
        ? Coves.Where(InCoveReach).MinBy(cove => (Player.Position - Rules.Chart.Aim(cove.Mark)).Length) : null;

    public bool VisitingHideout { get; private set; }
    public bool AtHideout => HomeCove is { } cove &&
        (VisitingHideout || AtSea && CanSave && Player.Fate == Fate.Afloat && InCoveReach(cove));

    public string? CannotFoundHideout(Cove cove)
    {
        if (!Coves.Contains(cove) || NearbyCove != cove) return "Bring the flagship to the cove's anchorage.";
        if (VisitingHideout || HomeCove == cove) return "You already have a hideout here.";
        if (Hideaway.Gold > 0 || Hideaway.Goods.Values.Any(tons => tons > 0) || Hideaway.Berths.Count > 0 || Hideaway.Guards.Count > 0)
            return "Empty the old storehouse and bring out its ships before you move.";
        if (Hideaway.Raid is not null) return "The hideout is under threat. Settle that before you move.";
        return SpendableFortune < HideoutFoundingCost ? "You need 600 spendable pesos of your own." : null;
    }

    public Reply FoundHideout(Cove cove)
    {
        if (CannotFoundHideout(cove) is { } reason) return Reply.No(reason);
        ResetHideoutExposure();
        Hideaway.Mark = cove.Mark;
        (Hideaway.Dock, Hideaway.Storehouse, Hideaway.Tavern, Hideaway.Lookout, Hideaway.Battery) = (0, 0, 0, 0, 0);
        Hideaway.Goods.Clear();
        Hideaway.RecruitedOn = Math.Floor(Day);
        Hideaway.Recruited = 0;
        Hideaway.ReportDay = -1;
        Company.Fortune -= HideoutFoundingCost;
        AnchorAtHideout(cove);
        ExposeHideout(12, "Men go ashore to clear ground for the hideout.");
        Pass(7);
        return HideoutNews($"You claim {cove.Name} for the crew. The camp took seven days to put up.");
    }

    public Reply VisitHideout()
    {
        if (!AtHideout || HomeCove is not { } cove) return Reply.No("Bring the flagship to your hideout.");
        if (VisitingHideout) return Reply.Yes(cove.Name);
        AnchorAtHideout(cove);
        ExposeHideout(3, "Your flagship puts in at the hideout.");
        return Reply.Yes(cove.Name);
    }

    private void AnchorAtHideout(Cove cove)
    {
        ClearTheSea();
        State.UntilLooked = 0;
        VisitingHideout = true;
        Player.MoveTo(Rules.Chart.Aim(cove.Mark), Player.Heading, 0);
        Player.Helm = 0;
    }

    public Reply LeaveHideout()
    {
        if (!VisitingHideout) return Reply.No("You are already out of the hideout.");
        VisitingHideout = false;
        ExposeHideout(2, "The flagship gets under way from the hideout.");
        return Reply.Yes("The crew makes sail.");
    }

    public int HideoutLevel(HideoutBuilding building) => building switch
    {
        HideoutBuilding.Dock => Hideaway.Dock,
        HideoutBuilding.Storehouse => Hideaway.Storehouse,
        HideoutBuilding.Tavern => Hideaway.Tavern,
        HideoutBuilding.Lookout => Hideaway.Lookout,
        HideoutBuilding.Battery => Hideaway.Battery,
        _ => throw new ArgumentOutOfRangeException(nameof(building)),
    };

    public int HideoutUpgradeCost(HideoutBuilding building) =>
        ((HideoutLevel(building) + 1) * (HideoutLevel(building) + 1)) * (building switch
        {
            HideoutBuilding.Dock => 520,
            HideoutBuilding.Storehouse => 380,
            HideoutBuilding.Tavern => 340,
            HideoutBuilding.Lookout => 280,
            HideoutBuilding.Battery => 650,
            _ => throw new ArgumentOutOfRangeException(nameof(building)),
        });

    public string? CannotUpgradeHideout(HideoutBuilding building) => !VisitingHideout ? "Go ashore at your hideout first."
        : !Enum.IsDefined(building) ? "There are no plans for that building."
        : HideoutLevel(building) >= 3 ? "It is already at level three."
        : SpendableFortune < HideoutUpgradeCost(building) ? "There is too little spendable in your own purse." : null;

    public Reply UpgradeHideout(HideoutBuilding building)
    {
        if (CannotUpgradeHideout(building) is { } reason) return Reply.No(reason);
        var level = HideoutLevel(building) + 1;
        var price = HideoutUpgradeCost(building);
        Company.Fortune -= price;
        switch (building)
        {
            case HideoutBuilding.Dock: Hideaway.Dock = level; break;
            case HideoutBuilding.Storehouse: Hideaway.Storehouse = level; break;
            case HideoutBuilding.Tavern: Hideaway.Tavern = level; break;
            case HideoutBuilding.Lookout: Hideaway.Lookout = level; break;
            case HideoutBuilding.Battery: Hideaway.Battery = level; break;
        }

        HideoutNews($"{building} reached level {level}. You paid {price} pesos of your own.");
        ExposeHideout(4 + 2 * level, "Supplies and labour arrive from beyond the cove.");
        Pass(3 * level);
        return Reply.Yes($"{building} works completed in {3 * level} days.");
    }

    public int HideoutBerths => Hideaway.Dock;
    public double HideoutCargoCapacity => Hideaway.Storehouse * 16;
    public double HideoutGoldCapacity => Hideaway.Storehouse * 4000;

    public Reply StoreHideoutGold(double pesos)
    {
        if (!VisitingHideout || !double.IsFinite(pesos) || pesos == 0) return Reply.No("Make the transfer at the hideout.");
        if (pesos > 0 && (pesos > Company.Chest || pesos > HideoutGoldCapacity - Hideaway.Gold))
            return Reply.No("The undivided chest or the storehouse cannot cover that transfer.");
        if (pesos < 0 && -pesos > Hideaway.Gold) return Reply.No("There is not that much gold ashore.");
        Company.Chest -= pesos;
        Hideaway.Gold += pesos;
        return Reply.Yes($"{Math.Abs(pesos):0.##} pesos moved {(pesos > 0 ? "ashore" : "aboard")}. They still belong to the crew.");
    }

    public Reply StoreHideoutGood(Good good, double tons)
    {
        if (!VisitingHideout || !Enum.IsDefined(good) || !double.IsFinite(tons) || tons == 0)
            return Reply.No("Move goods between the hold and the hideout.");
        var stored = Hideaway.Goods.GetValueOrDefault(good);
        if (tons > 0)
        {
            if (tons > Company.Cargo[good] || tons > HideoutCargoCapacity - Hideaway.Goods.Values.Sum())
                return Reply.No("The hold or the storehouse cannot cover that transfer.");
            if (Asked(good).Any(work => work.Drawn > Company.Cargo[good] - tons))
                return Reply.No("The purser is still sorting the cargo for an open supply contract.");
        }
        else if (-tons > stored || -tons > Room) return Reply.No("There is too little stock or room in the hold.");
        Company.Cargo[good] -= tons;
        if (stored + tons == 0) Hideaway.Goods.Remove(good);
        else Hideaway.Goods[good] = stored + tons;
        return Reply.Yes($"{Math.Abs(tons):0.##} tons moved {(tons > 0 ? "ashore" : "aboard")}.");
    }

    public string? CannotBerthPrize(Prize prize) => !VisitingHideout || !State.Prizes.Contains(prize) ? "Bring that ship into the hideout."
        : prize.Captain is not null ? "Recall her captain before tying her up."
        : Hideaway.Berths.Count >= HideoutBerths ? "There is no berth left at the dock."
        : prize.Ship >= 0 && World.Find(prize.Ship)?.Fate != Fate.Afloat ? "She will not make it to the berth."
        : Laden > Hold - PrizeHold(prize) ? "Unload cargo before giving up her hold." : null;

    public Reply BerthPrize(Prize prize)
    {
        if (CannotBerthPrize(prize) is { } reason) return Reply.No(reason);
        Stow(prize);
        var hands = (int)PrizeCrew(prize);
        State.Prizes.Remove(prize);
        prize.Crew = 0;
        prize.Target = null;
        prize.Order = FleetOrder.Screen;
        Hideaway.Berths.Add(prize);
        MenBack(hands);
        State.Wake.Clear();
        ExposeHideout(12, "A prize puts in to be laid up.");
        return HideoutNews($"The {prize.Name} is laid up at the hideout.");
    }

    public string? CannotUnberthPrize(Prize prize) => !VisitingHideout || !Hideaway.Berths.Contains(prize) ? "Visit her at your hideout."
        : FleetCount >= FleetCapacity ? "You already command six ships."
        : Player.Crew - Rules.Ships[prize.Kind].MinCrew < Flagship.MinCrew ? "You need more hands to take her out." : null;

    public Reply UnberthPrize(Prize prize)
    {
        if (CannotUnberthPrize(prize) is { } reason) return Reply.No(reason);
        var crew = Rules.Ships[prize.Kind].MinCrew;
        Player.Fit(crew: Player.Crew - crew);
        prize.Crew = crew;
        Hideaway.Berths.Remove(prize);
        State.Prizes.Add(prize);
        State.Wake.Clear();
        ExposeHideout(10, "A laid-up ship leaves the hideout.");
        return HideoutNews($"The {prize.Name} is ready to follow the flagship again.");
    }

    public double HideoutRepairCost => HomeCove is not { } cove || Hideaway.Dock == 0 ? 0
        : Math.Ceiling(Flagship.Price * (Rules.Data.Yard.Hull * (1 - Player.Hull) + Rules.Data.Yard.Sails * (1 - Player.Sails)) *
            (1.2 - .09 * Hideaway.Dock - .04 * cove.Shelter) +
            YardGunPrice(1.2 - .09 * Hideaway.Dock - .04 * cove.Shelter) * MissingGuns);

    public string? CannotRepairAtHideout => !VisitingHideout || Hideaway.Dock == 0 ? "You need a dock at your hideout."
        : HideoutRepairCost == 0 ? "The flagship is sound."
        : Purse < HideoutRepairCost ? $"The work will cost {HideoutRepairCost:0} pesos." : null;

    public Reply RepairAtHideout()
    {
        if (CannotRepairAtHideout is { } reason) return Reply.No(reason);
        var cost = HideoutRepairCost;
        Spend(cost);
        var days = Math.Max(1, Math.Ceiling(RepairDays / (double)Hideaway.Dock));
        Player.Fit(1, 1, guns: Math.Max(Player.Guns, Flagship.Guns));
        Pass(days);
        return HideoutNews($"The flagship is repaired in {days:0} days for {cost:0} pesos.");
    }

    private int RecruitsUsed => (int)Math.Max(0,
        Hideaway.Recruited - (Math.Floor(Day) - Hideaway.RecruitedOn) * Hideaway.Tavern);
    public int HideoutRecruits => !VisitingHideout || Hideaway.Tavern == 0 || HomeCove is not { } cove ? 0
        : Math.Min(Berths, Math.Max(0, cove.Trade + 4 * Hideaway.Tavern - RecruitsUsed));

    public Reply RecruitAtHideout(int men)
    {
        men = Math.Min(men, HideoutRecruits);
        if (men <= 0) return Reply.No("No one else here will sign on.");
        Hideaway.Recruited = RecruitsUsed + men;
        Hideaway.RecruitedOn = Math.Floor(Day);
        Player.Fit(crew: Player.Crew + men);
        CountShares();
        ExposeHideout(3 + men * .35, "New sailors have learned where the hideout lies.");
        return HideoutNews($"{men} hands sign on at the hideout.");
    }

    public Reply HearHideoutRumours()
    {
        if (!VisitingHideout || Hideaway.Tavern == 0 || HomeCove is not { } cove) return Reply.No("Build a tavern to hear shipping news.");
        if (Hideaway.ReportDay == (int)Day) return Reply.No("No more letters have come in today.");
        Hideaway.ReportDay = (int)Day;
        var ports = Rules.Data.Towns.Keys.OrderBy(key => (Rules.Chart.Aim(key) - Rules.Chart.Aim(cove.Mark)).Length)
            .Take(Hideaway.Tavern + (cove.Trade >= 4 ? 1 : 0)).ToArray();
        foreach (var port in ports)
            Keep(State.Notebook, WriteReport(port, cove.Name + " tavern") with { Approximate = true });
        return HideoutNews($"Your tavern brings reports from {string.Join(", ", ports.Select(PlaceName))}.");
    }

    private Reply HideoutNews(string message)
    {
        Note(LogKind.Port, message);
        return Reply.Yes(message);
    }

    private void ValidateHideout()
    {
        if (Hideaway is null || Hideaway.Mark is not null && (HomeCove is null || !Rules.Chart.Marks.ContainsKey(Hideaway.Mark)) ||
            Hideaway.Mark is null && (Hideaway.Gold != 0 || Hideaway.Goods.Count != 0 || Hideaway.Berths.Count != 0 ||
                Enum.GetValues<HideoutBuilding>().Any(building => HideoutLevel(building) != 0)) ||
            Enum.GetValues<HideoutBuilding>().Any(building => HideoutLevel(building) is < 0 or > 3) ||
            !double.IsFinite(Hideaway.Gold) || Hideaway.Gold is < 0 or > 12000 || Hideaway.Berths.Count > 3 ||
            Hideaway.Goods.Any(pair => !Enum.IsDefined(pair.Key) || !double.IsFinite(pair.Value) || pair.Value <= 0) ||
            Hideaway.Goods.Values.Sum() > 48.000001 || !double.IsFinite(Hideaway.RecruitedOn) || Hideaway.RecruitedOn < 0 ||
            Hideaway.RecruitedOn > Day || Hideaway.Recruited is < 0 or > 17 || Hideaway.ReportDay < -1 || Hideaway.ReportDay > Day)
            throw new InvalidDataException("The hideout has invalid stores, buildings or records.");

        if (Hideaway.Berths.Any(p => p.Captain is not null || p.Crew != 0))
            throw new InvalidDataException("A laid-up ship still has a crew.");

        foreach (var prize in Hideaway.Berths.Concat(HideoutGuards))
            if (prize.Ship != -1 || prize.Target is not null ||
                !Rules.Ships.ContainsKey(prize.Kind) || string.IsNullOrWhiteSpace(prize.Name) ||
                !(prize.Hull > 0 && prize.Hull <= 1) || !(prize.Sails >= 0 && prize.Sails <= 1) ||
                prize.Guns < 0 || !Enum.IsDefined(prize.Order))
                throw new InvalidDataException("A ship at the hideout has invalid records.");
    }
}
