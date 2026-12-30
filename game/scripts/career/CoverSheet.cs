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
        Coach("cover", "Pick a cover for the doors you need, compare watch, back lane and bribe before committing, and use [Exit] Slip back to the ship once ashore.");
        Write(Career.HarbourTerms(harbour), 19);
        if (Career.AssaultAt(harbour) is { } brief)
        {
            var battery = brief.Fort > 0 ? $"Battery {brief.Fort}/100" : "Battery silent";
            var readiness = brief.EntryBlocked is { } why ? $" · {why}" : "";
            Write($"Defences: {brief.Garrison} garrison · {battery} · {brief.LandableCrew} ready (fixed min {OnTheAccount.Sim.Career.MinimumLandingHands} spare){readiness}", 17, Ui.Faded);
        }
        if (Career.ClosedHarbour is not null)
        {
            Write("Compare all three covers across daylight (6h) and night (12h) before committing. Night helps merchants and fishermen, but draws extra suspicion for an envoy.", 16, Ui.Faded);
            Choice(GuiseSummary(ShoreCover.Merchant, "Merchant with false papers",
                "[Open] Merchant (up to 3 t provisions), Tavern · [Closed] Governor, Pilot. Night cuts risk."), () => Pick(ShoreCover.Merchant));
            Choice(GuiseSummary(ShoreCover.Fisherman, "Fisherman",
                "[Open] Tavern, Harbour pilot & contacts · [Closed] Governor, Merchant. Night cuts risk."), () => Pick(ShoreCover.Fisherman));
            Choice(GuiseSummary(ShoreCover.Envoy, "Envoy",
                "[Open] Governor (war news & leads) · [Closed] Tavern, Merchant. Night raises risk; discovery costs −8 standing, 420-peso ransom and 56 days jail."), () => Pick(ShoreCover.Envoy));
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

    private string GuiseSummary(ShoreCover option, string title, string summary)
    {
        var day = Career.PlanCover(option, ShoreWatch.Daylight, ShoreBribe.None);
        var night = Career.PlanCover(option, ShoreWatch.Night, ShoreBribe.None);
        if (day is null || night is null) return $"{title}\n{summary}";
        return $"{title}\n{summary} Day {day.Exposure:P0} ({day.Delay * 24:0}h) · Night {night.Exposure:P0} ({night.Delay * 24:0}h).";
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
        Coach("cover", "Committing rolls exposure once immediately. Every destination below is marked [Open] or [Closed] in plain text, and [Exit] brings you straight back aboard.");
        Write(picked switch
        {
            ShoreCover.Merchant => "Merchant with false papers",
            ShoreCover.Fisherman => "Fisherman",
            _ => "Envoy",
        }, 24);
        Write(Standing(), 16, Ui.Faded);

        var dayPreview = Career.PlanCover(picked, ShoreWatch.Daylight, ShoreBribe.None, passage);
        var nightPreview = Career.PlanCover(picked, ShoreWatch.Night, ShoreBribe.None, passage);
        if (dayPreview is not null && nightPreview is not null)
        {
            Write($"Watch comparison ({(passage == ShorePassage.BackLane ? "back lane" : "quay")}, no bribe) · Daylight {dayPreview.Exposure:P1} ({dayPreview.Delay * 24:0}h) · Night {nightPreview.Exposure:P1} ({nightPreview.Delay * 24:0}h)", 17);
            Write(picked switch
            {
                ShoreCover.Merchant => "Night lowers merchant exposure (−17 pts before caps) at double the base watch time (12h vs 6h).",
                ShoreCover.Fisherman => "Night lowers fisherman exposure (−4 pts before caps) at double the base watch time (12h vs 6h).",
                _ => "Night raises envoy exposure (+17 pts before caps) — official callers draw suspicion after dark.",
            }, 16, picked == ShoreCover.Envoy ? Ui.Red : Ui.Faded);
        }

        var guidance = Career.DescribeCover(picked, watch, ShoreBribe.None, passage);
        if (guidance is not null)
        {
            Write(guidance.WatchSummary, 16, guidance.RiskBand is "HIGH" or "SEVERE" ? Ui.Red : Ui.Ink);
            Write(guidance.RoutePreview, 16, Ui.Soft);
            var doors = string.Join(" · ", guidance.Doors.Select(d => $"{(d.Open ? "[Open]" : "[Closed]")} {d.Place}"));
            Write($"Destinations: {doors}", 16, Ui.Ink);
            Write($"{guidance.CommitRule} {guidance.DiscoveryRule}", 15, Ui.Faded);
            Write(guidance.ExitHint, 15, Ui.Faded);
        }
        Choice($"Crossing at {(watch == ShoreWatch.Daylight ? "daylight" : "night")} · Change the time", () =>
        {
            watch = watch == ShoreWatch.Daylight ? ShoreWatch.Night : ShoreWatch.Daylight;
            Refresh();
        });

        var lanePreview = watch == ShoreWatch.Night ? "−11 pts at night" : "−6 pts by day";
        Choice(passage == ShorePassage.Quay
            ? $"Pass through the quay\nFastest route in view of the guard. Switch to the back lane ({lanePreview}, +6 hours)."
            : $"Take the back lane ({lanePreview}, +6 hours)\nLower exposure than the quay (−6 pts day / −11 pts night). Switch back to the quay.", () =>
        {
            passage = passage == ShorePassage.Quay ? ShorePassage.BackLane : ShorePassage.Quay;
            Refresh();
        });

        var tier = Career.Tier(Gear.Disguise);
        if (picked == ShoreCover.Merchant)
        {
            Write(tier == 0 ? "No extra disguise. Supplies carry a +25% premium (no exposure discount)."
                : Career.GearEffect(Gear.Disguise, tier), 17, tier > 0 ? Ui.Green : Ui.Ink);
        }
        else if (tier > 0)
        {
            Write("Your merchant disguise only lowers exposure and supply premiums under Merchant cover.", 16, Ui.Faded);
        }
        if (Career.State.Profile.Specialty == Specialty.Cunning)
            Write("Cunning trims 8 percentage points from your exposure before caps.", 16, Ui.Green);

        foreach (var bribe in Enum.GetValues<ShoreBribe>())
        {
            if (Career.PlanCover(picked, watch, bribe, passage) is not { } plan) break;
            var reduction = Career.CoverBribeReduction(bribe);
            var label = bribe == ShoreBribe.None
                ? "Go ashore without a bribe"
                : $"Go ashore · Bribe the watch {(int)bribe} pesos (−{reduction * 100:0} pts)";
            var band = plan.Exposure switch { < .20 => "LOW", < .40 => "MODERATE", < .60 => "HIGH", _ => "SEVERE" };
            var chargeNote = bribe == ShoreBribe.None ? "" : " · Paid once up front";
            var detail = $"Risk [{band}] {plan.Exposure:P1} · {plan.Delay * 24:0} hours{chargeNote} · Commits immediately";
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
        Write(Standing(), 17);
        if (Career.CoverGuise is { } activeGuise)
        {
            var doors = string.Join(" · ", OnTheAccount.Sim.Career.CoverDoors(activeGuise)
                .Select(d => $"{(d.Open ? "[Open]" : "[Closed]")} {d.Place}"));
            Write($"Active cover: {activeGuise} · {doors}", 16, Ui.Ink);
            Write("To leave: choose [Exit] Slip back to the ship (or press Esc) to clear cover and return straight aboard.", 15, Ui.Faded);
        }
        if (Career.QuoteCoverProvisions() is { } purchase)
        {
            var stock = Career.State.Ports[harbour].Stores[Good.Provisions];
            var premium = Career.CoverProvisionsPremium;
            var discountNote = Career.Tier(Gear.Disguise) > 0
                ? $"+{premium * 100:0}% premium (disguise discount applied)"
                : "+25% cover premium";
            Choice($"[Open] Buy one ton of provisions · {purchase.Cost:0} pesos\n{Career.CoverProvisionsBought} of 3 t bought · {discountNote} · Hold free {Career.Room:0.#} t · Port stock {stock:0.#} t",
                () => Say(Career.BuyCoverProvisions()), purchase.Blocked);
        }
        if (Career.CanVisitUnderCover(Giver.Governor))
            Choice("[Open] See the governor", () => Say(Career.AskCoverNews(), "page"));
        if (Career.CanVisitUnderCover(Giver.Tavern))
        {
            Choice("[Open] Listen for reports in the tavern", () => Say(Career.AskCoverTavernNews(), "page"));
            TavernContacts();
        }
        if (Career.CanVisitContactsUnderCover)
            Choice("[Open] Talk to a harbour pilot", () => Say(Career.AskCoverNews(), "page"));
        Choice("The Good Intent account\nFollow leads your cover can reach", () => Pile.Open(new AccountSheet(Stage)));
        Choice("[Exit] Slip back to the ship\nClears cover immediately and returns you to your vessel.", Back);
    }

    private void FillArrest(ShoreArrest arrest)
    {
        Write($"Alarm raised · The {WatchName} exposed your {CoverName(guise)} cover at the {RouteName} and called the guard.", 19, Ui.Red);
        Write(Standing(), 17);
        var quayChance = Career.EscapeChance(EscapePassage.Quay);
        var reliefChance = Career.EscapeChance(EscapePassage.WaitForRelief);
        Write("Harbour arrest — your ship and crew remain waiting offshore. Unlike confinement after losing your ship, you have one chance to slip back to the boat intact.", 17, Ui.Faded);
        var penalties = new List<string>();
        if (Career.CoverGuise == ShoreCover.Envoy) penalties.Add("Envoy cover (−20 pts; heavier ransom & sentence)");
        if (arrest.Wounded)
            penalties.Add(Career.WoundDays > 0 ? $"Wounded (−16 pts; {Career.WoundDays} d to heal)" : "Wounded at arrest (−16 pts)");
        if (penalties.Count > 0)
            Write($"Active penalties · {string.Join(" · ", penalties)}. Chances clamp between 5% and 95%.", 16, Ui.Red);
        else
            Write("Waiting 6 hours for relief adds +14 pts (clamped 5%–95%). A failed run wounds you and closes both escape routes.", 16, Ui.Faded);

        Choice($"Run for the boat\n{quayChance:P0} chance to reunite with your crew immediately. If caught again, you are wounded and retries close.", () => Resolve(ArrestChoice.Run),
            arrest.TriedToRun ? "The guard bars the way." : null);
        Choice($"Wait for relief and run down the back lane\nWait six hours (+14 pts). {reliefChance:P0} chance to reach the boat and reunite with your crew.", () => Resolve(ArrestChoice.Run, EscapePassage.WaitForRelief),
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
