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

        Write(Standing(), 17);
        if (Career.WelcomeAtSettlement(settlement) is { } welcome) Write(welcome, 17, Ui.Green);
        Rule();

        // Community-specific services
        if (settlement.Kind == SettlementKind.Mission)
        {
            Write("The Abbot", 22);
            if (settlement.HasHolyRelic)
                Write(settlement.RelicInTransit ? "This mission’s holy relic is currently at sea in transit." : "This mission safeguards a holy relic.", 17, Ui.Green);
            Choice("Ask the brothers to tend your crew\nLifts morale and halves remaining wound recovery",
                () => Say(Career.TendAtSettlement(), "page"));
            if (Career.GetCivicEscortOffer(settlement) is { } missionEscort)
                Choice($"{missionEscort.Summary} · {missionEscort.Pay} pesos\nNamed civic escort voyage tracked in Ship's papers",
                    () => Say(Career.AcceptCivicEscort(settlement), "stamp"), Career.CannotAcceptCivicEscort(settlement));
            foreach (var nation in Career.Crowns)
            {
                if (Career.State.Standing[nation] >= 0 && Career.State.Ports[Career.NearestCrownHarbourTo(settlement.Mark, nation)].Heat <= 0)
                    continue;
                var cost = Career.AbbotIntercedeCost;
                var label = cost == 0 ? $"Ask {settlement.Leader} to intercede with {Career.The(nation)} (free)"
                    : $"Ask {settlement.Leader} to intercede with {Career.The(nation)} · {cost} pesos";
                Choice($"{label}\nRaises standing and clears local harbour heat",
                    () => Say(Career.AbbotIntercede(nation), "stamp"), Career.CannotAbbotIntercede(nation));
                var priestCost = Career.AmnestyVoyageCost;
                var priestLabel = priestCost == 0 ? $"Dispatch an amnesty priest to {Career.The(nation)} (free)"
                    : $"Dispatch an amnesty priest to {Career.The(nation)} · {priestCost} pesos";
                Choice($"{priestLabel}\nA Jesuit priest sails on a real ship to restore standing on arrival",
                    () => Say(Career.DispatchAmnestyPriest(nation), "stamp"), Career.CannotDispatchAmnestyPriest(nation));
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
                () => Say(Career.AskSettlementForLostCity(settlement), "stamp"), Career.CannotAskSettlementLostCity(settlement));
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
            if (Career.GetCivicEscortOffer(settlement) is { } civicEscort)
                Choice($"{civicEscort.Summary} · {civicEscort.Pay} pesos\nNamed civic escort voyage tracked in Ship's papers",
                    () => Say(Career.AcceptCivicEscort(settlement), "stamp"), Career.CannotAcceptCivicEscort(settlement));
            var seedlingPort = Career.SeedlingTargets(settlement).FirstOrDefault();
            if (seedlingPort is not null)
                Choice($"Send sugar seedlings to {Career.PlaceName(seedlingPort)} · 80 pesos\nExpands local sugar production and prosperity on delivery",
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
            Choice("Seek herbalists for your crew\nLifts morale and halves remaining wound recovery",
                () => Say(Career.TendAtSettlement(), "page"));
            var villageLcCost = Career.LostCityInformantCost(mission: false);
            var villageLcLabel = villageLcCost == 0
                ? $"Ask {settlement.Leader} about lost cities (free with native artifact)"
                : $"Ask {settlement.Leader} about lost cities · {villageLcCost} pesos";
            Choice($"{villageLcLabel}\nSupplies a map piece toward one of the four Lost Cities",
                () => Say(Career.AskSettlementForLostCity(settlement), "stamp"), Career.CannotAskSettlementLostCity(settlement));
            Rule();
        }
        else if (settlement.Kind == SettlementKind.Haven)
        {
            Write($"The Haven · {settlement.Leader}", 22);
            if (settlement.Recruits > 0)
                Choice($"Sign on up to {Math.Min(settlement.Recruits, Career.Berths)} hands",
                    () => Say(Career.RecruitAtSettlement(settlement.Recruits), "stamp"),
                    Career.Berths == 0 ? "Your ship has all the men she can hold." : null);
            var origin = Career.Rules.Chart.Marks[settlement.Mark].Spot();
            foreach (var target in Career.HavenRaidTargets(origin).Take(2))
            {
                var cost = Career.HavenRaidCost(target);
                Choice($"Ask {settlement.Leader} to raid {Career.PlaceName(target)} · {cost} pesos\nDispatches an independent pirate raider to strike the city",
                    () => Say(Career.CommissionHavenRaid(target), "stamp"), Career.CannotCommissionHavenRaid(target));
            }
            Rule();
        }

        // Trade counter (provisions + local staple)
        Write("Local trade", 22);
        if (Career.SettlementTradeRefusal(settlement) is { } refused)
            Write(refused, 17, Ui.Red);
        if (Career.CanRequestSettlementCharity(settlement))
            Choice("Ask for charity provisions · 2 tons so your crew does not starve", () => Say(Career.BuyAtSettlement(Good.Provisions, 1), "stamp"));

        foreach (var good in new[] { Good.Provisions, settlement.Staple }.Distinct())
        {
            var quote = Career.QuoteSettlement(settlement, good);
            var held = Career.Company.Cargo[good];
            var name = Career.Rules.Data.Goods[good].Name;
            Write($"{name} · You have {held:0.#} t · {quote.Stock:0} t here · Buy {quote.Buy:0}, sell {quote.Sell:0}", 17);
            var row = Row();
            var canCharity = good == Good.Provisions && Career.CanRequestSettlementCharity(settlement);
            AddTrade(row, "+1", canCharity || quote.Refusal is null && quote.Stock >= 1, () => Career.BuyAtSettlement(good, 1));
            AddTrade(row, "+5", quote.Refusal is null && quote.Stock >= 1, () => Career.BuyAtSettlement(good, 5));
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

    private void AddTrade(Node row, string text, bool open, Func<Reply> act)
    {
        var button = row.Button(text, () => Say(act()), 17);
        button.Disabled = !open;
        button.CustomMinimumSize = new Vector2(58, 0) * Ui.Scale;
        button.Alignment = HorizontalAlignment.Center;
    }
}
