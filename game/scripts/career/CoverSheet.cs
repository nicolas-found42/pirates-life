using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class CoverSheet(CareerStage stage) : CareerSheet(stage)
{
    private readonly string harbour = stage.Career.ClosedHarbour!;
    private ShoreCover? guise;
    private ShoreWatch watch = ShoreWatch.Daylight;
    private bool returned;
    private ShorePassage passage;

    private static string CoverName(ShoreCover? cover) => cover switch
    {
        ShoreCover.Merchant => "merchant",
        ShoreCover.Fisherman => "fisherman",
        ShoreCover.Envoy => "envoy",
        _ => "disguise",
    };

    private string WatchName => watch == ShoreWatch.Daylight ? "daylight watch" : "night watch";
    private string RouteName => passage == ShorePassage.Quay ? "quay gate" : "back lane";

    protected override string Title => Career.ArrestAshore is not null ? "Caught by the watch"
        : Career.CoverPort is not null ? $"Ashore at {Career.PlaceName(harbour)}" : $"Off {Career.PlaceName(harbour)}";
    protected override string Subtitle => Career.ArrestAshore is not null
        ? $"Alarm raised at the {RouteName} ({WatchName}) · {CoverName(guise)} cover exposed"
        : Career.CoverPort is not null
            ? $"Admitted ashore · {CoverName(guise)} cover ({WatchName}, {RouteName})"
            : $"{Career.Of(Career.RulerOf(harbour))} · Closed harbour approach";
    protected override string? Portrait => Career.ArrestAshore is not null ? "jailer" : null;
    protected override string Picture => PictureOf(Career.RulerOf(harbour));
    protected override (float Left, float Right) Place => (.44f, .975f);
    protected override bool CanGoBack => Career.ArrestAshore is null;

    protected override void Fill()
    {
        if (Career.ArrestAshore is { } arrest) FillArrest(arrest);
        else if (Career.CoverPort is not null) FillVisit();
        else if (returned) Choice("Return to the ship", Back);
        else if (guise is { } picked) FillPlan(picked);
        else FillApproach();
        Foot.Say("Arrows and Enter  choose", "D-pad  move      {A}  choose");
    }

    private void FillApproach()
    {
        Coach("cover", "Pick a disguise, crossing time and route to slip into a closed harbour. Compare recognition risk before committing, or stay at sea.");
        Write(Career.HarbourTerms(harbour), 19);
        if (Career.AssaultAt(harbour) is { } brief)
        {
            var battery = brief.Fort > 0 ? $"Battery {brief.Fort}/100" : "Battery silent";
            var readiness = brief.EntryBlocked is { } why ? $" · {why}" : "";
            Write($"Defences: {brief.Garrison} garrison · {battery} · {brief.LandableCrew} ready (fixed min {OnTheAccount.Sim.Career.MinimumLandingHands} spare){readiness}", 17, Ui.Faded);
        }
        if (Career.ClosedHarbour is not null)
        {
            Choice("Merchant with false papers\nBuy up to three tons of provisions and reach tavern leads in The Good Intent account. The watch checks papers by day.", () => Pick(ShoreCover.Merchant));
            Choice("Fisherman\nReach tavern leads in The Good Intent account and ask the harbour pilot for news.", () => Pick(ShoreCover.Fisherman));
            Choice("Envoy\nHear the governor’s news and reach governor leads in The Good Intent account. If exposed, expect a longer jail sentence and heavier ransom.", () => Pick(ShoreCover.Envoy));
            Choice("Run cargo ashore by boat\nDeal with a buyer out of sight of the harbour watch.", () => Pile.Open(new SmugglingSheet(Stage)));
        }
        if (Stage.FortHere is { } port && port == harbour)
        {
            var summary = Career.AssaultAt(port) is { } assault
                ? $"{assault.Garrison} defenders · {(assault.Fort > 0 ? $"Battery {assault.Fort}/100 (sea bombardment or overland march)" : assault.EntryBlocked is null ? "Battery silent (ready to plan landing)" : "Battery silent (landing blocked — see survey)")} · {assault.LandableCrew}/{OnTheAccount.Sim.Career.MinimumLandingHands} hands."
                : "See landable hands, the garrison and any restrictions on an assault.";
            Choice($"Survey the harbour defences\n{summary}", () => Pile.Open(new FortSheet(Stage, port)));
        }
        Choice("Stay at sea", Back);
    }

    private void Pick(ShoreCover choice)
    {
        Sound.Play("page", .48f);
        guise = choice;
        watch = ShoreWatch.Daylight;
        passage = ShorePassage.Quay;
        Hush();
        RefreshPage();
    }

    private void FillPlan(ShoreCover picked)
    {
        Write(picked switch
        {
            ShoreCover.Merchant => "Merchant with false papers",
            ShoreCover.Fisherman => "Fisherman",
            _ => "Envoy",
        }, 24);
        Choice($"Crossing at {(watch == ShoreWatch.Daylight ? "daylight" : "night")} · Change the time", () =>
        {
            watch = watch == ShoreWatch.Daylight ? ShoreWatch.Night : ShoreWatch.Daylight;
            Refresh();
        });

        Choice(passage == ShorePassage.Quay
            ? "Pass through the quay\nA fast route in view of the guard. Switch to the back lane."
            : "Take the back lane\nLess exposure, especially at night. Costs another six hours. Switch to the quay.", () =>
        {
            passage = passage == ShorePassage.Quay ? ShorePassage.BackLane : ShorePassage.Quay;
            Refresh();
        });

        if (picked == ShoreCover.Merchant)
        {
            var tier = Career.Tier(Gear.Disguise);
            Write(tier == 0 ? "No extra disguise. The limited supply counter charges a 25% premium."
                : Career.GearEffect(Gear.Disguise, tier), 17);
        }
        if (Career.State.Profile.Specialty == Specialty.Cunning)
            Write("Cunning trims 8 percentage points from your exposure before caps.", 16, Ui.Green);

        foreach (var bribe in Enum.GetValues<ShoreBribe>())
        {
            if (Career.PlanCover(picked, watch, bribe, passage) is not { } plan) break;
            var label = bribe == ShoreBribe.None ? "Go ashore without a bribe" : $"Go ashore · Bribe the watch {(int)bribe} pesos";
            var detail = $"Risk of being recognised {plan.Exposure:P1} · {plan.Delay * 24:0} hours";
            Choice($"{label}\n{detail}", () => Enter(picked, bribe), plan.Blocked);
        }
        Choice("Choose another disguise", Back);
    }

    private void Enter(ShoreCover picked, ShoreBribe bribe)
    {
        Stage.Learn("shore-cover");
        var entry = Career.EnterUnderCover(picked, watch, bribe, passage);
        if (Career.ArrestAshore is not null) Say(entry, "watch_alarm", "watch_alarm");
        else Say(entry, "sail_reef");
        if (Career.UnderCover || Career.ArrestAshore is not null) RefreshPage();
    }

    private void FillVisit()
    {
        Write($"Passed the {WatchName} at the {RouteName} under {CoverName(guise)} cover. No alarm was raised.", 17, Ui.Green);
        if (Career.QuoteCoverProvisions() is { } purchase)
            Choice($"Buy one ton of provisions · {purchase.Cost:0} pesos\nUp to 3 t per cover visit · Supplies only",
                () => Say(Career.BuyCoverProvisions()), purchase.Blocked);
        if (Career.CanVisitUnderCover(Giver.Governor))
            Choice("See the governor", () => Say(Career.AskCoverNews(), "page"));
        if (Career.CanVisitUnderCover(Giver.Tavern))
        {
            Choice("Listen for reports in the tavern", () => Say(Career.AskCoverTavernNews(), "page"));
            TavernContacts();
        }
        if (Career.CanVisitContactsUnderCover)
            Choice("Talk to a harbour pilot", () => Say(Career.AskCoverNews(), "page"));
        Choice("The Good Intent account\nFollow leads your cover can reach", () => Pile.Open(new AccountSheet(Stage)));
        Choice("Slip back to the ship", Back);
    }

    private void FillArrest(ShoreArrest arrest)
    {
        Write($"Alarm raised · The {WatchName} exposed your {CoverName(guise)} cover at the {RouteName} and called the guard.", 19, Ui.Red);
        Write(Standing(), 17);
        Choice($"Run for the boat\n{arrest.ChanceToEscape:P0} chance to escape. If caught again, you are wounded.", () => Resolve(ArrestChoice.Run),
            arrest.TriedToRun ? "The guard bars the way." : null);
        Choice($"Wait for relief and run down the back lane\nWait six hours. {Career.EscapeChance(EscapePassage.WaitForRelief):P0} chance to reach the boat.", () => Resolve(ArrestChoice.Run, EscapePassage.WaitForRelief),
            arrest.TriedToRun ? "The guard bars the way." : null);
        Choice($"Pay {arrest.Ransom} pesos in ransom", () => Resolve(ArrestChoice.Ransom), Career.Purse < arrest.Ransom ? "Too little money aboard." : null);
        if (Career.LockpickDays is { } days)
            Choice($"Open the lock in {days} days\nYour tools let you leave without payment.", () => Resolve(ArrestChoice.PickLock));
        Choice($"Wait {arrest.JailDays} days in jail\nThe watch seizes up to {arrest.Seized} pesos. Your ship waits offshore.", () => Resolve(ArrestChoice.Wait));
    }

    private void Resolve(ArrestChoice choice, EscapePassage escape = EscapePassage.Quay)
    {
        var wasBarred = Career.ArrestAshore?.TriedToRun == true;
        var answer = Career.ResolveArrest(choice, escape);
        returned = answer.Done && Career.ArrestAshore is null && !Career.UnderCover;
        var caughtAgain = choice == ArrestChoice.Run && !wasBarred && Career.ArrestAshore?.TriedToRun == true;
        Say(answer, returned ? "sail_set" : "stamp", caughtAgain ? "encounter_loss" : "ui_refuse");
    }

    public override void Back()
    {
        if (Career.ArrestAshore is not null) return;
        if (Career.CoverPort is not null)
        {
            Career.LeaveCover();
            Sound.Play("sail_set", .6f);
            base.Back();
        }
        else if (guise is not null && !returned)
        {
            guise = null;
            Hush();
            RefreshPage();
        }
        else base.Back();
    }

    protected override Control First(List<Control> all) => all[^1];
}
