using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Visit menu for dynamic minor coastal communities: missions, settlements, villages, and havens.</summary>
public partial class SettlementSheet(CareerStage stage, Settlement settlement) : CareerSheet(stage)
{
    protected override string Picture => settlement.Kind switch
    {
        SettlementKind.Mission => "scenes/port_french.jpg",
        SettlementKind.Haven => "scenes/port_pirate.jpg",
        SettlementKind.Village => "scenes/expedition.jpg",
        _ => PictureOf(settlement.Nation),
    };

    protected override string? Portrait => settlement.Kind switch
    {
        SettlementKind.Haven => "tavern_contact",
        SettlementKind.European => settlement.Nation == Nation.Netherlands ? null : $"governor_{Word(settlement.Nation)}",
        _ => null,
    };

    protected override string Title => settlement.Name;

    protected override string Subtitle => settlement.Kind switch
    {
        SettlementKind.Mission => $"Jesuit mission · {settlement.Leader} · Purse {settlement.Purse:N0} pesos",
        SettlementKind.European => $"{Career.Adjective(settlement.Nation)} settlement ({settlement.Prosperity.ToString().ToLowerInvariant()}) · {settlement.Leader} · Purse {settlement.Purse:N0} pesos",
        SettlementKind.Village => $"Indigenous village · {settlement.Leader} · Purse {settlement.Purse:N0} pesos",
        SettlementKind.Haven => $"Pirate haven · {settlement.Leader} · Purse {settlement.Purse:N0} pesos",
        _ => settlement.Leader,
    };

    private bool leaderHeard;

    private string LeaderCue => settlement.Kind switch
    {
        SettlementKind.Village => "chief_reply",
        SettlementKind.Mission => "abbot_reply",
        SettlementKind.Haven => "haven_reply",
        _ => "stamp",
    };

    protected override bool CanGoBack => false;

    public override void Back()
    {
        if (Career.VisitingSettlement == settlement)
        {
            var reply = Career.LeaveSettlement();
            if (!reply.Done)
            {
                Say(reply);
                return;
            }
            Stage.Learn("shore-settlements");
            Sound.Play("sail_set");
        }
        Pile.Close(this);
    }

    protected override void Fill()
    {
        if (Career.VisitingSettlement != settlement)
        {
            var reply = Career.VisitSettlement(settlement);
            if (!reply.Done)
            {
                Write(reply.Text, 18, Ui.Red);
                Choice("Return to ship", () => Pile.Close(this));
                return;
            }
        }

        if (!leaderHeard)
        {
            leaderHeard = true;
            Sound.Greet(LeaderCue, .46f);
        }
        HarbourSeal(settlement.Nation);
        Write(Standing(), 17);
        Coach("settlements", "Small landings have local services and trades. Return to your ship before plotting the next leg.");
        if (Career.WelcomeAtSettlement(settlement) is { } welcome) Write(welcome, 17, Ui.Green);
        var localGear = settlement.Kind switch
        {
            SettlementKind.Village => Gear.Artifact,
            SettlementKind.Mission => Gear.Relic,
            _ => (Gear?)null,
        };
        if (localGear is { } item)
        {
            var tier = Career.Tier(item);
            Write(tier > 0 ? Career.GearEffect(item, tier) : "Your sea chest has no local introduction. Standard prices and gifts apply.", 16, Ui.Faded);
        }
        Rule();

        // Community-specific services
        if (settlement.Kind == SettlementKind.Mission)
        {
            Write("The Abbot", 22);
            if (settlement.HasHolyRelic)
                Write(settlement.RelicInTransit ? "This mission’s holy relic is currently at sea in transit." : "This mission safeguards a holy relic.", 17, Ui.Green);
            Choice("Ask the brothers to tend your crew\nLifts morale (+4, up to 100) and halves remaining wound days · once per day",
                () => Say(Career.TendAtSettlement(), LeaderCue), Career.CannotTendAtSettlement(settlement));
            AddCivicEscorts();
            foreach (var nation in Career.Crowns)
            {
                var nearest = Career.NearestCrownHarbourTo(settlement.Mark, nation);
                if (Career.State.Standing[nation] < 0 || Career.State.Ports[nearest].Heat > 0)
                {
                    var cost = Career.AbbotIntercedeCost;
                    var label = cost == 0 ? $"Ask {settlement.Leader} to intercede with {Career.The(nation)} (free)"
                        : $"Ask {settlement.Leader} to intercede with {Career.The(nation)} · {cost} pesos";
                    Choice($"{label}\nLetter takes one day and clears heat at {Career.PlaceName(nearest)}",
                        () => Say(Career.AbbotIntercede(nation), LeaderCue), Career.CannotAbbotIntercede(nation));
                }
                if (!Career.NeedsChurchAmnesty(nation))
                    continue;
                var priestCost = Career.AmnestyVoyageCost;
                var priestLabel = priestCost == 0 ? $"Dispatch an amnesty priest to {Career.The(nation)} (free)"
                    : $"Dispatch an amnesty priest to {Career.The(nation)} · {priestCost} pesos";
                Choice($"{priestLabel}\nVoyage to {Career.PlaceName(nearest)}. Arrival clears crown-wide heat. A lost vessel grants no amnesty.",
                    () => Say(Career.DispatchAmnestyPriest(nation), LeaderCue), Career.CannotDispatchAmnestyPriest(nation));
            }
            if (settlement.HasHolyRelic && !settlement.RelicInTransit)
            {
                var relicTarget = Career.HolyRelicDestinations(settlement).FirstOrDefault();
                if (relicTarget is not null)
                    Choice($"Send holy relic to {relicTarget.Name}\nDispatches a relic vessel; arrival blesses the destination",
                        () => Say(Career.DispatchHolyRelic(settlement, relicTarget), "stamp"), Career.CannotDispatchHolyRelic(settlement, relicTarget));
            }
            foreach (var sick in Career.MalariaPorts.Take(2))
                Choice($"Send vital medicines to {Career.PlaceName(sick)} · 120 pesos\nDispatches a medicine vessel to cure the malaria outbreak",
                    () => Say(Career.DispatchMedicine(sick), "stamp"), Career.CannotDispatchMedicine(sick));
            var missionLcCost = Career.LostCityInformantCost(mission: true);
            var missionLcLabel = missionLcCost == 0
                ? $"Ask {settlement.Leader} about lost cities (free with holy relic)"
                : $"Ask {settlement.Leader} about lost cities · {missionLcCost} pesos";
            Choice($"{missionLcLabel}\nSupplies a map piece toward one of the four Lost Cities",
                () => Say(Career.AskSettlementForLostCity(settlement), LeaderCue), Career.CannotAskSettlementLostCity(settlement));
            Rule();
        }
        else if (settlement.Kind == SettlementKind.European)
        {
            Write($"The Mayor · {settlement.Leader}", 22);
            if (settlement.Job is { Completed: false } job)
            {
                var title = job.Kind switch
                {
                    SettlementJobKind.MayorDispatch when job.Accepted => $"Mayor's dispatches for {Career.PlaceName(job.TargetPort)} (aboard)",
                    SettlementJobKind.MayorDispatch => $"Carry civic dispatches to {Career.PlaceName(job.TargetPort)} · {job.Pay} pesos",
                    _ => $"Deliver {job.Tons} t of {Career.Rules.Data.Goods[job.Cargo!.Value].Name.ToLowerInvariant()} · {job.Pay} pesos",
                };
                Choice($"{title}\nImproves local prosperity and crown standing",
                    () => Say(Career.ActOnMayorJob(), "stamp"), Career.CannotActOnMayorJob());
            }
            AddCivicEscorts();
            foreach (var target in Career.SettlementReinforcementTargets(settlement))
                Choice($"Commission a naval reinforcement for {Career.PlaceName(target)} · 180 pesos\nBolsters garrison and readiness, then patrols the harbour for 180 days",
                    () => Say(Career.DispatchReinforcement(settlement, target), "stamp"),
                    Career.Purse < 180 ? "The passage costs 180 pesos." : null);
            foreach (var seedlingPort in Career.SeedlingTargets(settlement))
                Choice($"Send sugar seedlings to {Career.PlaceName(seedlingPort)} · 80 pesos\nExpands local sugar production (+0.45 t/day) and prosperity on delivery",
                    () => Say(Career.DispatchSeedlings(settlement, seedlingPort), "stamp"), Career.CannotDispatchSeedlings(settlement, seedlingPort));
            if (settlement.Recruits > 0)
                Choice($"Sign on up to {Math.Min(settlement.Recruits, Career.Berths)} local hands",
                    () => Say(Career.RecruitAtSettlement(settlement.Recruits), "stamp"),
                    Career.Berths == 0 ? "Your ship has all the men she can hold." : null);
            Rule();
        }
        else if (settlement.Kind == SettlementKind.Village)
        {
            Write($"The Chief · {settlement.Leader}", 22);
            Choice("Seek herbalists for your crew\nLifts morale (+4, up to 100) and halves remaining wound days · once per day",
                () => Say(Career.TendAtSettlement(), LeaderCue), Career.CannotTendAtSettlement(settlement));
            foreach (var sick in Career.MalariaPorts.Take(2))
                Choice($"Send a healer and medicines to {Career.PlaceName(sick)} · 120 pesos\nDispatches a medicine vessel to cure the malaria outbreak",
                    () => Say(Career.DispatchMedicine(sick), "stamp"), Career.CannotDispatchMedicine(sick));
            foreach (var target in Career.HavenRaidTargets(Career.Rules.Chart.Aim(settlement.Mark)).Take(2))
                Choice($"Outfit a village war party against {Career.PlaceName(target)} · {Career.VillageRaidCost} pesos\n{Career.RaidBrief(target, villageCanoe: true)}",
                    () => Say(Career.CommissionVillageRaid(settlement, target), LeaderCue),
                    Career.CannotCommissionVillageRaid(settlement, target));
            var villageLcCost = Career.LostCityInformantCost(mission: false);
            var villageLcLabel = villageLcCost == 0
                ? $"Ask {settlement.Leader} about lost cities (free with native artifact)"
                : $"Ask {settlement.Leader} about lost cities · {villageLcCost} pesos";
            Choice($"{villageLcLabel}\nSupplies a map piece toward one of the four Lost Cities",
                () => Say(Career.AskSettlementForLostCity(settlement), LeaderCue), Career.CannotAskSettlementLostCity(settlement));
            Rule();
        }
        else if (settlement.Kind == SettlementKind.Haven)
        {
            Write($"The Haven · {settlement.Leader}", 22);
            if (Career.MajorHavenFor(settlement) is { } home)
                Choice($"Chart the nearby pirate port · {Career.PlaceName(home)}", () => Pile.Open(new ChartSheet(Stage, destination: home)));
            var presentRivals = Career.SettlementRivals(settlement).Select(r => r.Id).ToHashSet();
            foreach (var rival in Career.HavenContacts(settlement).Take(4))
            {
                var locationNote = presentRivals.Contains(rival.Id)
                    ? $"Ship lying in this anchorage · speak directly in the local tavern"
                    : $"Away from this anchorage · general word from {Career.PlaceName(rival.Home)}";
                Choice($"Ask after {Career.Profile(rival).Name} \n{locationNote}",
                    () =>
                    {
                        var news = Career.AskAboutRival(rival, RivalClueSource.Tavern);
                        if (news.Done) Pile.Open(new RivalsSheet(Stage, rival));
                        else Say(news, "page");
                    });
            }
            if (settlement.Recruits > 0)
                Choice($"Sign on up to {Math.Min(settlement.Recruits, Career.Berths)} hands",
                    () => Say(Career.RecruitAtSettlement(settlement.Recruits), LeaderCue),
                    Career.Berths == 0 ? "Your ship has all the men she can hold." : null);
            var origin = Career.Rules.Chart.Aim(settlement.Mark);
            foreach (var target in Career.HavenRaidTargets(origin).Take(2))
            {
                var cost = Career.HavenRaidCost(target);
                Choice($"Ask {settlement.Leader} to raid {Career.PlaceName(target)} · {cost} pesos\n{Career.RaidBrief(target, villageCanoe: false)}",
                    () => Say(Career.CommissionHavenRaid(target), LeaderCue), Career.CannotCommissionHavenRaid(target));
            }
            Rule();
        }

        if (settlement.Kind is SettlementKind.European or SettlementKind.Haven)
        {
            Choice("Local tavern\nRecruit, ask about nearby shipping or meet the travelling merchant",
                () => Pile.Open(new MinorTavernSheet(Stage, settlement)));
            Choice("Shore carpenter\nRepair hull and rigging or sell a prize",
                () => Pile.Open(new MinorYardSheet(Stage, settlement)),
                Career.HasSettlementYard(settlement) ? null : "A European settlement needs at least modest prosperity to open a yard and buy prizes.");
            if (Career.HasSettlementCannon(settlement))
            {
                var (ask, bid, blocked) = Career.SettlementCannonQuote(settlement);
                var stock = Career.MinorCannonStock(settlement);
                Write($"Mounted cannon · {stock} on the quay · {Career.Player.Guns} aboard", 18);
                Choice($"Buy and mount one cannon · {ask} pesos", () => Say(Career.TradeSettlementCannon(settlement, true)),
                    blocked ?? (stock == 0 ? "The rack is empty." : Career.Player.Guns >= Career.Flagship.Guns ? "All gunports are filled." : null));
                Choice($"Sell one mounted cannon · {bid} pesos", () => Say(Career.TradeSettlementCannon(settlement, false)), blocked);
            }
        }

        // Trade counter
        Write("Local trade", 22);
        var stapleName = Career.Rules.Data.Goods[settlement.Staple].Name.ToLowerInvariant();
        Write($"Limited stop · provisions, local staple ({stapleName}) and one specialty good; thin stock raises prices and purse is {settlement.Purse:N0} pesos.", 16, Ui.Faded);
        if (Career.SettlementTradeRefusal(settlement) is { } refused)
            Write(refused, 17, Ui.Red);
        if (Career.CanRequestSettlementCharity(settlement))
            Choice("Ask for charity provisions · 2 tons so your crew does not starve", () => Say(Career.BuyAtSettlement(Good.Provisions, 1), LeaderCue));
        else if (Career.Day < settlement.CharityUntil && Career.Company.Cargo[Good.Provisions] < 2)
        {
            var foodQuote = Career.QuoteSettlement(settlement, Good.Provisions);
            if (Career.Purse < foodQuote.Buy && (foodQuote.Refusal is not null || settlement.Kind == SettlementKind.Mission))
                Write($"Charity provisions · Next grant available {Career.ReportDay(settlement.CharityUntil):d MMM yyyy} ({Math.Ceiling(settlement.CharityUntil - Career.Day):0} days).", 16, Ui.Faded);
        }

        foreach (var good in Career.SettlementGoods(settlement))
        {
            var quote = Career.QuoteSettlement(settlement, good);
            var sellable = (int)Math.Floor(quote.Stock);
            var held = Career.Company.Cargo[good];
            var name = Career.Rules.Data.Goods[good].Name;
            var role = good == Good.Provisions ? "provisions" : good == settlement.Staple ? "staple" : "specialty";
            Write($"{name} ({role}) · You have {held:0.#} t · {sellable} t available · Buy {quote.Buy:0}, sell {quote.Sell:0}", 17);
            var row = Row();
            var canCharity = good == Good.Provisions && Career.CanRequestSettlementCharity(settlement);
            AddTrade(row, "+1", canCharity || quote.Refusal is null && sellable >= 1, () => Career.BuyAtSettlement(good, 1));
            AddTrade(row, "+5", quote.Refusal is null && sellable >= 1, () => Career.BuyAtSettlement(good, 5));
            AddTrade(row, "−1", quote.Refusal is null && held >= 1, () => Career.SellAtSettlement(good, 1));
            AddTrade(row, "−5", quote.Refusal is null && held >= 1, () => Career.SellAtSettlement(good, 5));
        }

        Rule();
        if (Career.Laden > Career.Hold + 0.01)
            Choice($"Jettison {Career.Laden - Career.Hold:0.#} t of excess cargo\nClears hold space so you can return to sea",
                () => Say(Career.JettisonExcessCargo(), "page"));
        Choice("Ask for harbour news\nUpdates your chart with the nearest port", () => Say(Career.AskSettlementNews(), "page"));
        if (settlement.Kind is SettlementKind.European or SettlementKind.Haven)
            Choice("Divide the plunder · Pay the crew ashore", () => Pile.Open(new DivideSheet(Stage)));
        var sail = Choice("Return to the ship", Back);
        sail.AddThemeFontSizeOverride("font_size", Ui.Points(22));
        Foot.Say("Esc  return to ship", "{B}  return to ship");
    }

    private void AddCivicEscorts()
    {
        if (Career.Day < settlement.CivicEscortUntil)
        {
            Write($"Civic escorts · Next charter available {Career.ReportDay(settlement.CivicEscortUntil):d MMM yyyy} ({Math.Ceiling(settlement.CivicEscortUntil - Career.Day):0} days).", 16, Ui.Faded);
            return;
        }
        foreach (var offer in Career.CivicEscortOffers(settlement))
            Choice($"Escort {offer.Summary} · {offer.Pay} pesos\nOrders will appear in the ship’s papers",
                () => Say(Career.AcceptCivicEscort(settlement, offer.ToPort), "stamp"),
                Career.CannotAcceptCivicEscort(settlement, offer.ToPort));
    }

    private void AddTrade(Node row, string text, bool open, Func<Reply> act)
    {
        var button = row.Button(text, () => Say(act(), LeaderCue), 17);
        button.Disabled = !open;
        button.CustomMinimumSize = new Vector2(58, 0) * Ui.Scale;
        button.Alignment = HorizontalAlignment.Center;
    }
}
