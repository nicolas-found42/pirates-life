using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>The hideout ledger. The career settles building work and transfers.</summary>
public partial class HideoutSheet(CareerStage stage) : CareerSheet(stage)
{
    private bool charting;
    private bool openedVisit;
    private HideoutBuilding? building;
    private Cove? founding;
    private Good? good;
    private string? defending;

    protected override (float Left, float Right) Place => (0.39f, 0.975f);
    protected override string Title => founding is { } cove ? cove.Name
        : building is { } service ? service.ToString()
        : charting || Career.HomeCove is null ? "Hideout coves" : Career.HomeCove.Name;
    protected override string Subtitle => founding is not null ? "Choose where to make your base"
        : building is { } service ? $"{Career.HomeCove?.Name} · {Status(service)}"
        : Career.VisitingHideout ? "Your hideout" : "Anchor at a cove to establish or visit your base";

    public override void _Ready()
    {
        if (Career.AtHideout && !Career.VisitingHideout)
            openedVisit = Career.VisitHideout().Done;
        base._Ready();
    }

    public override void _ExitTree()
    {
        if (openedVisit && Career.VisitingHideout) Career.LeaveHideout();
        base._ExitTree();
    }

    protected override void Fill()
    {
        Foot.Say("Arrows and Enter  choose     Esc  back", "D-pad and {A}  choose     {B}  back");
        if (founding is { } candidate)
            ConfirmCove(candidate);
        else if (charting || !Career.VisitingHideout)
            ListCoves();
        else if (building is { } service)
            Service(service);
        else
            Overview();
    }

    private void Overview()
    {
        Write(Standing(), 16, Ui.Faded);
        if (Career.HomeCove is { } home) Write(Profile(home), 17);
        Write(Exposure(), 17, Career.Raid is null ? Ui.Faded : Ui.Red);
        Write($"Cove defence · {Career.HideoutDefence:0.#} (with fleet here · {Career.HereDefence:0.#})", 16, Ui.Faded);
        if (Career.Raid is { } raid)
            Choice($"{raid.Attacker} · {DaysLeft(raid.Due)} · attack strength {raid.Strength:0.#}\nReview the defences", () => Show(HideoutBuilding.Battery));
        else if (Career.State.Hideout.LastRaidOutcome is { } lastRaid)
            Write($"Last raid · {lastRaid}", 17, lastRaid.Contains("drove off", StringComparison.OrdinalIgnoreCase) ? Ui.Green : Ui.Red);
        Rule();

        foreach (var service in Enum.GetValues<HideoutBuilding>())
            Choice($"{service} · {Status(service)}\n{Purpose(service)}", () => Show(service));
        Rule();

        var share = Career.Forecast();
        var division = Career.CannotDivide(share);
        Choice("Divide the plunder · Pay the crew or retire", () => Pile.Open(new DivideSheet(Stage)));
        if (division is not null) Write(division, 16, Ui.Faded);
        if (division is not null && Career.CannotRetire() is { } noRetire) Write(noRetire, 16, Ui.Faded);
        Choice("Consult the cove chart", () =>
        {
            charting = true;
            Page();
        });
        Choice("Make sail", Back);
    }

    private string Status(HideoutBuilding service) => Career.HideoutLevel(service) is 0 ? "unbuilt" : $"level {Career.HideoutLevel(service)} of 3";

    private string Exposure()
    {
        var exposure = Career.HideoutExposure;
        var risk = exposure switch { < 25 => "Quiet", < 50 => "Word is spreading", < 65 => "Watched", _ => "Widely known" };
        return $"Exposure · {risk}{(Figures ? $" ({exposure:0}/100)" : "")}";
    }

    private static string Purpose(HideoutBuilding service) => service switch
    {
        HideoutBuilding.Dock => "Repair the flagship and berth spare ships.",
        HideoutBuilding.Storehouse => "Cache cargo and undivided gold.",
        HideoutBuilding.Tavern => "Sign on hands and hear rumours.",
        HideoutBuilding.Lookout => "Watch for ships and see raiders coming.",
        _ => "Build shore guns and assign fleet guards.",
    };

    private static string Profile(Cove cove) => $"Shelter {cove.Shelter}/5 · Nearness to trade {cove.Trade}/5 · Secrecy {cove.Secrecy}/5";

    private void ListCoves()
    {
        var home = Career.HomeCove;
        var near = Career.NearbyCove;
        if (home is not null)
        {
            Write($"Your base · {home.Name}", 22);
            Write(Exposure(), 17, Career.Raid is null ? Ui.Faded : Ui.Red);
            Write($"Cove defence · {Career.HideoutDefence:0.#}", 16, Ui.Faded);
            if (Career.Raid is { } raid)
                Write($"{raid.Attacker} threaten the cove (strength {raid.Strength:0.#}). {DaysLeft(raid.Due)}.", 18, Ui.Red);
            else if (Career.State.Hideout.LastRaidOutcome is { } lastRaid)
                Write($"Last raid · {lastRaid}", 17, lastRaid.Contains("drove off", StringComparison.OrdinalIgnoreCase) ? Ui.Green : Ui.Red);
            Rule();
        }

        foreach (var cove in Career.Coves.OrderBy(c => c != home).ThenBy(c => c != near)
                     .ThenBy(c => (Career.Rules.Chart.Aim(c.Mark) - Career.Player.Position).Length))
        {
            var title = cove == home ? $"{cove.Name} · your hideout" : cove.Name;
            var where = cove == near ? "At the anchorage" : ChartSheet.TravelTime(Career, cove.Mark);
            Choice($"{title}\n{Profile(cove)} · {where}", () => SelectCove(cove));
        }
        Choice("Back", Back);
    }

    private void SelectCove(Cove cove)
    {
        if (cove == Career.HomeCove && Career.VisitingHideout)
        {
            charting = false;
            Page();
        }
        else if (cove == Career.HomeCove && Career.AtHideout)
        {
            var visit = Career.VisitHideout();
            openedVisit = visit.Done;
            charting = !visit.Done;
            Say(visit, "page");
        }
        else
        {
            founding = cove;
            Page();
        }
    }

    private void ConfirmCove(Cove cove)
    {
        Write(Profile(cove), 18);
        if (cove == Career.HomeCove || cove != Career.NearbyCove)
        {
            Write($"Passage · {ChartSheet.TravelTime(Career, cove.Mark)}", 17, Ui.Faded);
            Choice($"Set course for {cove.Name}", () =>
            {
                if (!Leave()) return;
                Stage.Course = cove.Mark;
                Sound.Play("stamp", 0.7f);
                Pile.CloseAll();
            });
            Choice("Back to coves", Back);
            return;
        }

        var moving = Career.HomeCove is not null;
        if (moving)
            Write("Empty the old storehouse and berths before leaving. Buildings at the old cove are left behind.", 19);
        Write($"Founding takes seven days and costs {Career.HideoutFoundingCost:N0} pesos from your own spendable fortune. You have {Career.SpendableFortune:N0} spendable.", 17, Ui.Faded);
        Choice("Keep looking", Back);
        Choice(moving ? $"Found a new hideout at {cove.Name}" : $"Claim {cove.Name}", () =>
        {
            var reply = Career.FoundHideout(cove);
            if (reply.Done)
            {
                openedVisit = true;
                founding = null;
                charting = false;
            }
            Say(reply, "stamp");
        }, Career.CannotFoundHideout(cove));
    }

    private void Show(HideoutBuilding service)
    {
        building = service;
        Page();
    }

    private void Service(HideoutBuilding service)
    {
        Write(Purpose(service), 17, Ui.Faded);
        if (good is { } cargo)
            Cargo(cargo);
        else
        {
            switch (service)
            {
                case HideoutBuilding.Dock: Dock(); break;
                case HideoutBuilding.Storehouse: Stores(); break;
                case HideoutBuilding.Tavern: Tavern(); break;
                case HideoutBuilding.Lookout: Lookout(); break;
                case HideoutBuilding.Battery: Battery(); break;
            }

            if (defending is null && Career.HideoutLevel(service) < 3)
            {
                Rule();
                var level = Career.HideoutLevel(service);
                var verb = level == 0 ? $"Build the {service.ToString().ToLowerInvariant()}" : $"Upgrade to level {level + 1}";
                Choice($"{verb} · {Career.HideoutUpgradeCost(service):N0} pesos\n{(level + 1) * 3} days · Spendable fortune {Career.SpendableFortune:N0} pesos",
                    () => Say(Career.UpgradeHideout(service), "stamp"), Career.CannotUpgradeHideout(service));
            }
        }
        Choice(defending is not null ? "Back to defence" : good is not null ? "Back to stores" : "Back to the hideout", Back);
    }

    private void Dock()
    {
        if (Career.State.Hideout.Dock == 0 && Career.State.Hideout.Berths.Count == 0) return;
        Write($"Berths in use · {Career.State.Hideout.Berths.Count} of {Career.HideoutBerths}", 17);
        Choice($"Repair the {Career.State.Flagship} · {Career.HideoutRepairCost:N0} pesos",
            () => Say(Career.RepairAtHideout(), "stamp"), Career.CannotRepairAtHideout);
        foreach (var prize in Career.State.Hideout.Berths.ToArray())
            Choice($"Bring the {prize.Name} back into the fleet", () => Say(Career.UnberthPrize(prize), "stamp"), Career.CannotUnberthPrize(prize));
        foreach (var prize in Career.State.Prizes.ToArray())
            Choice($"Berth the {prize.Name}", () => Say(Career.BerthPrize(prize), "stamp"), Career.CannotBerthPrize(prize));
    }

    private void Stores()
    {
        var hold = Career.State.Hideout;
        if (hold.Storehouse == 0 && hold.Gold == 0 && hold.Goods.Count == 0) return;
        Write($"Gold · {hold.Gold:N0} of {Career.HideoutGoldCapacity:N0} pesos\nCargo · {hold.Goods.Values.Sum():0.#} of {Career.HideoutCargoCapacity:0.#} tons", 19);
        Write("Stored gold remains part of the crew's plunder and is paid out at the next division.", 17, Ui.Faded);
        Transfers(Math.Min(Career.Company.Chest, Career.HideoutGoldCapacity - hold.Gold), hold.Gold, 100, "pesos",
            Career.StoreHideoutGold);

        foreach (var kind in Career.Goods)
        {
            var aboard = Career.Company.Cargo[kind];
            var ashore = hold.Goods.GetValueOrDefault(kind);
            if (aboard <= 0 && ashore <= 0) continue;
            Choice($"{Career.Rules.Data.Goods[kind].Name}\n{aboard:0.##} tons aboard · {ashore:0.##} ashore", () =>
            {
                good = kind;
                Page();
            });
        }
    }

    private void Cargo(Good cargo)
    {
        var hold = Career.State.Hideout;
        var aboard = Career.Company.Cargo[cargo];
        var ashore = hold.Goods.GetValueOrDefault(cargo);
        Write(Career.Rules.Data.Goods[cargo].Name, 24);
        Write($"{aboard:0.##} tons aboard · {ashore:0.##} ashore", 17);
        var ashoreFree = Math.Max(0, Career.HideoutCargoCapacity - hold.Goods.Values.Sum());
        Write($"{Career.Room:0.##} tons free aboard · {ashoreFree:0.##} ashore", 17, Ui.Faded);
        Transfers(Math.Min(aboard, ashoreFree), Math.Min(ashore, Career.Room), 1, "ton",
            amount => Career.StoreHideoutGood(cargo, amount));
    }

    private void Transfers(double deposit, double withdraw, int step, string units, Func<double, Reply> move)
    {
        void Buttons(string verb, double limit, double sign)
        {
            if (limit <= 0) return;
            var row = Row();

            void Add(double amount)
            {
                var unit = units == "ton" && amount > 1 ? "tons" : units;
                var button = row.Button($"{verb} {amount:0.##} {unit}", () => Say(move(amount * sign)), 17);
                button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            }

            if (limit > step) Add(step);
            Add(limit);
        }

        Buttons("Store", deposit, 1);
        Buttons("Take", withdraw, -1);
        if (deposit <= 0 && withdraw <= 0) Write("No room or stock to transfer.", 16, Ui.Faded);
    }

    private void Tavern()
    {
        if (Career.State.Hideout.Tavern == 0) return;
        var recruits = Career.HideoutRecruits;
        Choice(recruits == 1 ? "Sign on one hand" : $"Sign on {recruits} hands", () => Say(Career.RecruitAtHideout(recruits), "stamp"),
            recruits <= 0 ? "Nobody is ready to sign on today." : null);
        Choice("Ask for news", () => Say(Career.HearHideoutRumours(), "page"));
        Choice("Compare map fragments · Rival caches", () => Pile.Open(new RivalCachesSheet(Stage)));
    }

    private void Lookout()
    {
        if (Career.State.Hideout.Lookout == 0) return;
        var sightings = Career.HideoutLookout();
        if (sightings.Count == 0) Write("No ships reported in range.", 17, Ui.Faded);
        foreach (var sighting in sightings) Write(sighting, 18);
    }

    private void Battery()
    {
        Write(Exposure(), 17, Career.Raid is null ? Ui.Faded : Ui.Red);
        Write($"Cove defence · {Career.HideoutDefence:0.#} (with fleet here · {Career.HereDefence:0.#})", 17);
        if (Career.Raid is { } raid) Raid(raid);
        else if (Career.State.Hideout.LastRaidOutcome is { } lastRaid)
            Write($"Last raid · {lastRaid}", 17, lastRaid.Contains("drove off", StringComparison.OrdinalIgnoreCase) ? Ui.Green : Ui.Red);
        if (defending is not null) return;

        Write("Fleet guards", 22);
        var eligible = Career.HideoutGuards.Concat(Career.State.Prizes.Where(prize => Career.Skipper(prize) is not null)).ToArray();
        if (eligible.Length == 0)
            Write("Give an officer command of a prize and bring her to the cove to set a guard.", 16, Ui.Faded);
        foreach (var prize in eligible)
        {
            var command = Career.IsHideoutGuard(prize) ? $"Recall the {prize.Name}" : $"Post the {prize.Name} as guard";
            Choice(command, () => Say(Career.OrderHideoutGuard(prize), "stamp"), Career.HideoutGuardRefusal(prize));
        }
    }

    private string DaysLeft(double when) =>
        when - Career.Day < 1 ? "Less than a day to prepare" : $"{Math.Ceiling(when - Career.Day):0} days to prepare";

    private void Raid(HideoutRaid raid)
    {
        Write($"{raid.Attacker} · {DaysLeft(raid.Due)}", 20, Ui.Red);
        Write($"Reported attack strength · {raid.Strength:0.#} · Cove defence {Career.HideoutDefence:0.#} (with fleet {Career.HereDefence:0.#})", 17);
        var choices = Career.HideoutRaidChoices();

        if (defending is { } order && choices.FirstOrDefault(c => c.Key == order) is { } picked)
        {
            Write(picked.Detail, 19);
            if (Figures && picked.Workings is { } figures) Write(figures, 16, Ui.Faded);
            Choice("Reconsider", Back);
            Choice(picked.Label, () =>
            {
                defending = null;
                Say(Career.ChooseHideoutRaid(picked.Key), "stamp");
            }, picked.Closed);
            return;
        }

        foreach (var choice in choices)
        {
            var odds = choice.Odds is { } chance ? $" · {chance}" : "";
            Choice($"{choice.Label}{odds}\n{choice.Detail}", () =>
            {
                defending = choice.Key;
                Page();
            }, choice.Closed);
        }
        Rule();
    }

    private bool Leave()
    {
        if (!Career.VisitingHideout) return true;
        var reply = Career.LeaveHideout();
        if (!reply.Done) Say(reply, "page");
        return reply.Done;
    }

    private void Page()
    {
        Hush();
        RefreshPage();
    }

    public override void Back()
    {
        if (defending is not null) defending = null;
        else if (good is not null) good = null;
        else if (building is not null) building = null;
        else if (founding is not null) founding = null;
        else if (charting) charting = false;
        else
        {
            if (Leave()) base.Back();
            return;
        }

        Page();
    }
}
