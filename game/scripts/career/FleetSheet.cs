using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Ships, officers and their work, with helm and gunnery paused while the orders are open.</summary>
public partial class FleetSheet(CareerStage stage, int firstPage = 0) : CareerSheet(stage)
{
    private static readonly string[] Pages = ["Ships", "Officers", "Ships at work"];
    private int page = firstPage;
    private Officer? dismissing;

    protected override string Title => WorldInBattle ? "Fleet orders" : "Your fleet";
    protected override string Subtitle => $"{Career.FleetCount} of {OnTheAccount.Sim.Career.FleetCapacity} ships · {Career.State.Officers.Count} of {OnTheAccount.Sim.Career.OfficerCapacity} officers";
    protected override (float Left, float Right) Place => (0.20f, 0.80f);
    protected override bool Compact => true;

    private bool WorldInBattle => Career.World.Engagement is not null;

    public override void Turn(int by)
    {
        if (WorldInBattle) return;
        page = (page + by + Pages.Length) % Pages.Length;
        dismissing = null;
        Hush();
        Sound.Play("page", 0.6f);
        RefreshPage();
    }

    protected override void Fill()
    {
        if (WorldInBattle)
        {
            Battle();
            BoardingOrders();
            Choice("Ship's papers", () => Pile.Open(new PapersSheet(Stage)));
            Choice("Back to the battle", Back);
            Foot.Say("Arrows and Enter  give orders      Esc  back", "D-pad and {A}  give orders      {B}  back");
            return;
        }

        var tabs = Row(6);
        for (var i = 0; i < Pages.Length; i++)
        {
            var tab = i;
            var button = tabs.Button(Pages[tab], () => Turn(tab - page), 18);
            button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            if (button is InkButton ink) ink.SetTab(tab == page);
        }

        switch (page)
        {
            case 0: Ships(); break;
            case 1: Officers(); break;
            case 2: Work(); break;
        }
        Choice("Close", Back);
        Foot.Say("[tab_left] [tab_right]  turn the page      Esc  back", "[tab_left] [tab_right]  turn the page      {B}  back");
    }

    protected override Control First(List<Control> all) => WorldInBattle ? all[0] : all[page];

    private void Ships()
    {
        var flag = Career.InspectFleetCrew();
        Write(Career.State.Flagship, 23);
        Write($"{flag.ClassName} · flagship · {flag.CurrentHands} hands ({flag.FightingHands}/{flag.FightingBerths} fight · min {flag.MinCrew} · max {flag.MaxCarryingHands})", 17);
        if (flag.ReserveHands > 0)
            Write($"Reserves · {flag.ReserveHands} below deck ({flag.ReserveTons:0.##} t of {flag.BaseHold:0} t hold)", 16, Ui.Faded);
        Fittings(Career.State.Fittings);
        Choice("Rename the flagship", () => Pile.Open(new RenameShipSheet(Stage, null, AcceptNotice)));
        Write($"1 flagship · {Career.State.Prizes.Count} alongside · {Career.State.Cruises.Count} away · {Career.HideoutGuards.Count()} guarding the hideout", 16, Ui.Faded);
        BoardingOrders();
        if (Career.State.Prizes.Count == 0)
        {
            Rule();
            Write("You have no prizes sailing with you. Keep a captured ship to add her to your fleet.", 17, Ui.Faded);
        }

        foreach (var prize in Career.State.Prizes.ToArray())
        {
            Rule();
            var info = Career.InspectFleetCrew(prize);
            var ship = Career.World.Find(prize.Ship);
            var skipper = Career.Skipper(prize);
            Write(prize.Name, 23);
            Write($"{info.ClassName} · {(skipper is null ? "prize crew" : $"Captain {skipper.Name}")}", 17);
            var reserveNote = info.ReserveHands > 0 ? $" · {info.ReserveHands} reserve ({info.ReserveTons:0.##} t)" : "";
            Write($"Hull {ship?.Hull ?? prize.Hull:P0} · sails {ship?.Sails ?? prize.Sails:P0} · {ship?.Guns ?? prize.Guns} guns · {info.CurrentHands} hands ({info.FightingHands}/{info.FightingBerths} fight · min {info.MinCrew} · max {info.MaxCarryingHands}{reserveNote})", 16);
            Fittings(prize.Fittings);
            Choice($"Manage the {prize.Name}", () => Pile.Open(new FleetPrizeSheet(Stage, prize)));
        }
    }

    private void BoardingOrders()
    {
        var currentEffect = Career.DeckPreparation switch
        {
            BoardingPreparation.Quick => "Active: Quick — offers one rail exchange; ×1.42 on a right rush (×1.25 unprepared, ×0.83 misread).",
            BoardingPreparation.Guarded => "Active: Guarded — offers one rail exchange; ×1.42 and defender resolve ×0.9 on a right brace (×1.25 unprepared, ×0.83 misread).",
            _ => "Active: Standard — usual commitment and reserve orders with no separate rail exchange.",
        };
        var next = Career.DeckPreparation switch
        {
            BoardingPreparation.Standard => BoardingPreparation.Quick,
            BoardingPreparation.Quick => BoardingPreparation.Guarded,
            _ => BoardingPreparation.Standard,
        };
        var detail = next switch
        {
            BoardingPreparation.Quick => "Switch to quick: light party set to rush an opening (×1.42 right rush).",
            BoardingPreparation.Guarded => "Switch to guarded: leads set to brace and blunt an opposing rush (×1.42, resolve ×0.9).",
            _ => "Switch to standard: usual company commitment and reserve orders.",
        };
        Write($"{currentEffect} Locks in once grapples bite; personal combat gear in your sea chest applies in face-offs.", 16, Ui.Faded);
        Choice($"Boarding preparation · {Career.DeckPreparation}\n{detail}",
            () => Say(Career.PrepareBoarding(next), "stamp"));
    }

    private void Fittings(IReadOnlyList<Fitting> fittings)
    {
        if (fittings.Count > 0) Write(string.Join(" · ", fittings.Select(Career.FittingName)), 16, Ui.Green);
    }

    private void Battle()
    {
        var ships = Career.State.Prizes.Where(p => Career.Skipper(p) is not null).ToArray();
        if (ships.Length == 0)
        {
            Write("Give an officer command of a prize in port. Ships with a captain can take orders in battle.", 18, Ui.Faded);
            return;
        }

        if (ships.Length > 1) Write("Choose a ship to give her a new order.", 17, Ui.Faded);
        foreach (var prize in ships)
        {
            var officer = Career.Skipper(prize)!;
            if (ships.Length == 1)
            {
                Write($"{prize.Name} · Capt. {officer.Name}", 22);
                Write(Career.PrizeOrder(prize), 17, Ui.Green);
                FleetOrdersSheet.Commands(Career, Stage.Target, prize, Choice, Say);
                return;
            }
            Choice($"{prize.Name} · {officer.Name}\n{Career.PrizeOrder(prize)}", () => Pile.Open(new FleetOrdersSheet(Stage, prize)));
        }
    }

    private void Officers()
    {
        if (Career.State.OfficerDispute is not null)
        {
            Write(Career.OfficerConflict(), 18, Ui.Red);
            foreach (var choice in Career.DisputeChoices())
                Choice(choice.Title, () => Say(Career.ResolveOfficerDispute(choice.Key), "stamp"), choice.Closed);
            Rule();
        }

        if (Career.State.Officers.Count == 0)
            Write("Ask at the tavern for officers. Their skills matter aboard the flagship, and each can captain a prize.", 18, Ui.Faded);
        else
            Write($"Roster {Career.State.Officers.Count}/{OnTheAccount.Sim.Career.OfficerCapacity} places · detached captains keep their slot while pausing flagship bonuses. Warnings start below {Career.Rules.Data.Officers.WarnBelow:0} loyalty ({Career.Rules.Data.Officers.WarningDays:0} days to recover to {Career.Rules.Data.Officers.ReassuredAt:0}); {Career.OfficerPromiseRewardSummary}", 16, Ui.Faded);

        foreach (var officer in Career.State.Officers.ToArray())
        {
            Write(officer.Name, 23);
            var report = Career.OfficerReport(officer);
            Write($"{OfficerTitle(officer.Job)} · {report}", 17, Career.HasOfficerWarning(officer) ? Ui.Red : Ui.Ink);
            var aboard = Career.IsAboard(officer);
            Write($"{(aboard ? "Active on the flagship" : "Away on command (keeps slot; flagship bonus paused)")} · {OfficerBenefit(officer.Job)}", 16, aboard ? Ui.Green : Ui.Faded);
            var effect = Career.SpecialistEffect(officer);
            if (effect.Length > 0) Write(effect, 16, aboard ? Ui.Green : Ui.Faded);
            Write(Career.OfficerGoal(officer), 17);
            if (Career.OfficerDestination(officer) is { } destination && destination != Career.State.InPort)
                Course(destination);
            foreach (var choice in Career.OfficerChoices(officer))
                Choice(choice.Title, () => Say(Career.ChooseOfficer(officer, choice.Key), "stamp"), choice.Closed);

            if (Career.State.InPort is not null && Career.CommandOf(officer) is null)
                Choice(dismissing == officer ? $"Yes, dismiss {officer.Name}" : $"Dismiss {officer.Name}", () =>
                {
                    if (dismissing != officer)
                    {
                        dismissing = officer;
                        Refresh();
                    }
                    else
                    {
                        dismissing = null;
                        Say(Career.DismissOfficer(officer), "stamp");
                    }
                }, Career.CannotDismissOfficer(officer));
            Rule();
        }

        if (Career.State.InPort is not null) Jobs(Giver.Officer);
    }

    internal static string OfficerTitle(Job job) => job == Job.MasterGunner ? "Master gunner" : job.ToString();

    internal static string OfficerBenefit(Job job) => job switch
    {
        Job.Quartermaster => "Steadier morale and better terms at division",
        Job.Navigator => "Faster passages, better estimates and storm warnings",
        Job.MasterGunner => "Faster reloading",
        Job.Boatswain => "Stronger boardings and faster sail changes",
        Job.Carpenter => "Hull repairs at sea",
        Job.Cooper => "Provisions last longer",
        Job.Cook => "Better morale when the crew is fed at sea",
        Job.Sailmaker => "Sail repairs at sea",
        Job.Surgeon => "Fewer casualties and faster recovery",
        _ => throw new ArgumentOutOfRangeException(nameof(job)),
    };

    private void Work()
    {
        if (Career.State.Cruises.Count == 0)
            Write("No ship of yours is out on her own. Give an officer a prize, then send her out from port.", 18, Ui.Faded);

        foreach (var cruise in Career.State.Cruises.OrderBy(c => c.Phase == CruisePhase.Distress ? 0 : 1).ToArray())
        {
            var officer = Career.Skipper(cruise.Prize);
            var colour = cruise.Phase == CruisePhase.Distress ? Ui.Red : Ui.Ink;
            Write($"{cruise.Prize.Name} · {TaskName(cruise.Task)}", 22, colour);
            Write(officer is null ? Career.CruiseReport(cruise) : $"{officer.Name}. {Career.CruiseReport(cruise)}", 17, colour);
            if (cruise.Phase == CruisePhase.Distress)
                Choice($"Go to the aid of the {cruise.Prize.Name}", () => Say(Career.AidCruise(cruise), "stamp"), Career.CannotAid(cruise));
            if (cruise.Phase is CruisePhase.Outbound or CruisePhase.Working)
                Choice($"Recall the {cruise.Prize.Name}", () => Say(Career.RecallCruise(cruise), "stamp"), Career.CannotRecall(cruise));
            if (cruise.Phase is CruisePhase.Homeward or CruisePhase.Waiting)
                Choice($"Bring the {cruise.Prize.Name} back into your fleet", () => Say(Career.RejoinCruise(cruise), "stamp"), Career.CannotRejoin(cruise));
            if (cruise.Phase == CruisePhase.Distress)
                Choice("Find her on the chart", () => Pile.Open(new ChartSheet(Stage)));
            else if (Career.State.InPort != cruise.Port) Course(cruise.Port);
            Rule();
        }

        if (Career.State.InPort is null) return;
        var ships = Career.State.Prizes.Where(p => Career.Skipper(p) is not null).ToArray();
        if (ships.Length == 0) return;
        Write("Send a ship", 22);
        foreach (var prize in ships)
            Choice($"Send the {prize.Name}", () => Pile.Open(new FleetCruiseSheet(Stage, prize)), Career.CannotDispatch(prize));
    }

    private void Course(string port) =>
        Choice($"Set a course for {Career.PlaceName(port)}", () =>
        {
            Stage.Course = port;
            Say(Reply.Yes($"Course set for {Career.PlaceName(port)}."), "stamp");
        }, Stage.Course == port ? "It is your course already." : null);

    internal static string TaskName(CruiseTask task) => task switch
    {
        CruiseTask.Trade => "Trade run",
        CruiseTask.Raid => "Raid",
        CruiseTask.Scout => "Scout",
        CruiseTask.Guard => "Guard a route",
        _ => task.ToString(),
    };
}

public partial class FleetPrizeSheet(CareerStage stage, Prize prize) : CareerSheet(stage)
{
    protected override string Title => prize.Name;
    protected override string Subtitle => Career.Rules.Ships[prize.Kind].Name;
    protected override (float Left, float Right) Place => (0.22f, 0.78f);

    protected override void Fill()
    {
        if (!Career.State.Prizes.Contains(prize))
        {
            Choice("Back", Back);
            return;
        }

        var skipper = Career.Skipper(prize);
        if (skipper is null)
        {
            Write("Choose a captain", 22);
            foreach (var officer in Career.State.Officers.Where(Career.IsAboard).ToArray())
                Choice($"Give command to {officer.Name}\n{FleetSheet.OfficerTitle(officer.Job)} leaves the flagship (keeps roster slot; pauses flagship bonus)", () => Say(Career.Assign(prize, officer), "stamp"), Career.CannotAssign(prize, officer));
            if (!Career.State.Officers.Any(Career.IsAboard))
                Write("No officer is free to take command. Look for officers in the tavern.", 17, Ui.Faded);
        }
        else
        {
            Write($"{skipper.Name} commands her. The flagship is sailing without its {FleetSheet.OfficerTitle(skipper.Job).ToLowerInvariant()}.", 18);
            Choice($"Return {skipper.Name} to the flagship", () => Say(Career.Assign(prize, null), "stamp"), Career.CannotAssign(prize, null));
            Choice($"Send the {prize.Name} to work", () => Pile.Open(new FleetCruiseSheet(Stage, prize)), Career.CannotDispatch(prize));
            Choice("Choose her battle order", () => Pile.Open(new FleetOrdersSheet(Stage, prize)));
        }
        Crew();
        Rule();
        Write(prize.Fittings.Count > 0
            ? $"Fittings on the {prize.Name} · {string.Join(" · ", prize.Fittings.Select(Career.FittingName))}. Fittings stay with each hull."
            : $"No fittings on the {prize.Name}. Fittings stay with each hull when shifting your flag.", 16, prize.Fittings.Count > 0 ? Ui.Green : Ui.Faded);
        Choice($"Rename the {prize.Name}", () => Pile.Open(new RenameShipSheet(Stage, prize, AcceptNotice)));
        Choice($"Move your flag to the {prize.Name}", () =>
        {
            var reply = Career.ShiftFlag(prize);
            if (reply.Done) Stage.SaveNow();
            Say(reply, "stamp");
        }, Career.CannotShiftFlag(prize));
        if (Career.Here is { Yard: > 0 })
            Choice($"Review sale of the {prize.Name}", () => Pile.Open(new PrizeDisposalSheet(Stage, prize, sale: true, AcceptNotice)));
        if (Career.AtSea)
            Choice($"Review scuttling the {prize.Name}", () => Pile.Open(new PrizeDisposalSheet(Stage, prize, sale: false, AcceptNotice)));

        Choice("Back", Back);
        Foot.Say("Esc  back", "{B}  back");
    }

    private void Crew()
    {
        var info = Career.InspectFleetCrew(prize);
        var flag = Career.InspectFleetCrew();
        var prizeReserveText = info.ReserveHands > 0 ? $" · {info.ReserveHands} reserve ({info.ReserveTons:0.##} t)" : "";
        var flagReserveText = flag.ReserveHands > 0 ? $" · {flag.ReserveHands} reserve ({flag.ReserveTons:0.##} t)" : "";
        Write($"{info.Name} · {info.CurrentHands} hands ({info.FightingHands}/{info.FightingBerths} fight · min {info.MinCrew} · max {info.MaxCarryingHands}{prizeReserveText})", 18);
        Write($"{flag.Name} · {flag.CurrentHands} hands ({flag.FightingHands}/{flag.FightingBerths} fight · min {flag.MinCrew} · max {flag.MaxCarryingHands}{flagReserveText}) · {Career.Room:0.##} t free hold", 16, Ui.Faded);
        if (Career.Here is null) return;
        var current = info.CurrentHands;
        var fill = Career.TransferableHands(prize, toPrize: true);
        var take = Math.Min(10, fill);
        var give = Math.Min(10, Career.TransferableHands(prize, toPrize: false));
        Choice($"Transfer {Math.Max(0, take)} men to her", () => Say(Career.SetPrizeCrew(prize, current + take), "stamp"),
            take > 0 ? null : "There is no room or the flagship needs her crew.");
        Choice($"Bring {Math.Max(0, give)} men back to the flagship", () => Say(Career.SetPrizeCrew(prize, current - give), "stamp"),
            give > 0 ? null : "There is no room or she needs her crew.");
        if (fill > take)
            Choice($"Transfer all {fill} she can take", () => Say(Career.SetPrizeCrew(prize, current + fill), "stamp"));
    }
}

public partial class FleetOrdersSheet(CareerStage stage, Prize prize) : CareerSheet(stage)
{
    protected override string Title => prize.Name;
    protected override string Subtitle => Career.PrizeOrder(prize);
    protected override (float Left, float Right) Place => (0.25f, 0.75f);

    protected override void Fill()
    {
        Commands(Career, Stage.Target, prize, Choice, Say);
        Choice("Back", Back);
        Foot.Say("Esc  back", "{B}  back");
    }

    internal static void Commands(Career career, Ship? selected, Prize prize,
        Func<string, Action, string?, Button> choice, Action<Reply, string> say)
    {
        var foes = career.World.Engagement?.Opponents.Where(s => s.Fate != Fate.Sunk).ToArray() ?? [];
        var target = selected is not null && foes.Contains(selected) ? selected : null;
        foreach (var (order, label, explanation) in new (FleetOrder, string, string)[]
        {
            (FleetOrder.Attack, "Attack", "Engage the enemy with her guns"),
            (FleetOrder.Screen, "Screen", "Stay between the enemy and your flagship"),
            (FleetOrder.Board, "Board", "Close with a weakened enemy to take her"),
            (FleetOrder.Withdraw, "Withdraw", "Break away and wait beyond the fight"),
        })
        {
            var aimed = order is FleetOrder.Attack or FleetOrder.Board;
            var main = aimed ? target : null;
            var current = prize.Order == order && (!aimed || prize.Target == main?.Id);
            var action = $"{(current ? "▶ " : "")}{label}{(main is not null ? $" the {career.NameOf(main)}" : "")}\n{explanation}";
            choice(action, () => say(career.OrderPrize(prize, order, main), "stamp"), career.CannotOrder(prize, order, main));
            if (!aimed || foes.Length < 2) continue;
            foreach (var foe in foes.Where(s => s != main))
                choice($"{(prize.Order == order && prize.Target == foe.Id ? "▶ " : "")}{label} the {career.NameOf(foe)}", () => say(career.OrderPrize(prize, order, foe), "stamp"), career.CannotOrder(prize, order, foe));
        }
    }
}

public partial class FleetCruiseSheet(CareerStage stage, Prize prize) : CareerSheet(stage)
{
    private CruiseTask? task;
    private bool dispatched;

    protected override string Title => task is { } work ? FleetSheet.TaskName(work) : $"Send the {prize.Name}";
    protected override string Subtitle => Career.Skipper(prize) is { } officer ? $"{officer.Name} · {FleetSheet.OfficerTitle(officer.Job)}" : "";
    protected override (float Left, float Right) Place => (0.22f, 0.78f);

    protected override void Fill()
    {
        if (dispatched)
        {
            Write($"The {prize.Name} has her orders. Follow her passage on the chart or under Ships at work.", 17);
            Choice("Ships at work", () => Pile.Open(new FleetSheet(Stage, 2)));
        }
        else if (Career.CannotDispatch(prize) is { } why)
        {
            Write(why, 17, Ui.Faded);
        }
        else if (task is { } work)
        {
            Write("Choose a destination", 21);
            Write(Career.CruiseBrief(work), 17);
            foreach (var port in Career.CruiseDestinations(work))
                Choice(Career.PlaceName(port), () =>
                {
                    var reply = Career.DispatchPrize(prize, work, port);
                    dispatched = reply.Done;
                    Say(reply, "stamp");
                });
            Choice("Choose different work", () =>
            {
                task = null;
                Hush();
                Refresh();
            });
        }
        else
        {
            Write("She will sail on her own. Her hold and crew leave your fleet until she rejoins.", 17, Ui.Faded);
            foreach (var option in Enum.GetValues<CruiseTask>())
                Choice($"{FleetSheet.TaskName(option)}\n{Career.CruiseBrief(option)}", () =>
                {
                    task = option;
                    Hush();
                    Refresh();
                }, Career.CruiseDestinations(option).Any() ? null : "There is no suitable destination from here.");
        }
        Choice("Back", Back);
        Foot.Say("Esc  back", "{B}  back");
    }
}
