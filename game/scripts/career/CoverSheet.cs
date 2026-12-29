using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class CoverSheet(CareerStage stage) : CareerSheet(stage)
{
    private readonly string harbour = stage.Career.ClosedHarbour!;
    private ShoreCover? guise;
    private ShoreWatch watch = ShoreWatch.Daylight;
    private bool returned;

    protected override string Title => Career.ArrestAshore is not null ? "Caught by the watch"
        : Career.CoverPort is not null ? $"Ashore at {Career.PlaceName(harbour)}" : $"Off {Career.PlaceName(harbour)}";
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
        Write(Career.Refusal(harbour) ?? "The harbour has reopened.", 19);
        if (Career.ClosedHarbour is not null)
        {
            Choice("Merchant with false papers\nBuy a few provisions and visit the tavern. The watch checks papers by day.", () => Pick(ShoreCover.Merchant));
            Choice("Fisherman\nSpeak to the tavern and harbour contacts. Your boat carries no trade cargo.", () => Pick(ShoreCover.Fisherman));
            Choice("Envoy\nReach the governor. If exposed, expect a longer jail sentence and heavier ransom.", () => Pick(ShoreCover.Envoy));
            Choice("Run cargo ashore by boat\nDeal with a buyer out of sight of the harbour watch.", () => Pile.Open(new SmugglingSheet(Stage)));
        }
        Choice("Stay at sea", Back);
    }

    private void Pick(ShoreCover choice)
    {
        guise = choice;
        watch = ShoreWatch.Daylight;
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

        if (picked == ShoreCover.Merchant && Career.Tier(Gear.Disguise) > 0)
            Write("Your disguise makes it harder for the watch to recognise you and reduces the merchant’s surcharge.", 17);

        foreach (var bribe in Enum.GetValues<ShoreBribe>())
        {
            if (Career.PlanCover(picked, watch, bribe) is not { } plan) break;
            var label = bribe == ShoreBribe.None ? "Go ashore without a bribe" : $"Go ashore · Bribe the watch {(int)bribe} pesos";
            var detail = $"Risk of being recognised {plan.Exposure:P1} · {plan.Delay * 24:0} hours";
            Choice($"{label}\n{detail}", () => Enter(picked, bribe), plan.Blocked);
        }
        Choice("Choose another disguise", Back);
    }

    private void Enter(ShoreCover picked, ShoreBribe bribe)
    {
        Say(Career.EnterUnderCover(picked, watch, bribe), "page");
        if (Career.UnderCover) RefreshPage();
    }

    private void FillVisit()
    {
        if (Career.QuoteCoverProvisions() is { } purchase)
            Choice($"Buy one ton of provisions · {purchase.Cost:0} pesos", () => Say(Career.BuyCoverProvisions()), purchase.Blocked);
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
        Write(Standing(), 17);
        Choice($"Run for the boat\n{arrest.ChanceToEscape:P0} chance to escape. If caught again, you are wounded.", () => Resolve(ArrestChoice.Run),
            arrest.TriedToRun ? "The guard bars the way." : null);
        Choice($"Pay {arrest.Ransom} pesos in ransom", () => Resolve(ArrestChoice.Ransom), Career.Purse < arrest.Ransom ? "Too little money aboard." : null);
        if (Career.LockpickDays is { } days)
            Choice($"Open the lock in {days} days\nYour tools let you leave without payment.", () => Resolve(ArrestChoice.PickLock));
        Choice($"Wait {arrest.JailDays} days in jail\nThe watch seizes up to {arrest.Seized} pesos. Your ship waits offshore.", () => Resolve(ArrestChoice.Wait));
    }

    private void Resolve(ArrestChoice choice)
    {
        var answer = Career.ResolveArrest(choice);
        returned = !Career.UnderCover;
        Say(answer, "page");
    }

    public override void Back()
    {
        if (Career.ArrestAshore is not null) return;
        if (Career.CoverPort is not null)
        {
            Career.LeaveCover();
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
