using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>A sheet about the career, with its purse and people along the top.</summary>
public abstract partial class CareerSheet(CareerStage stage) : Sheet
{
    protected CareerStage Stage => stage;
    protected Career Career => stage.Career;
    protected static bool Figures => Options.Now.Figures;
    protected override string RunningHead => $"{Career.Date:d MMMM yyyy}";

    protected string Standing()
    {
        var (company, food) = (Career.Company, Career.MonthsOfFood);
        return $"{Career.Date:d MMMM yyyy}.  Chest {company.Chest:N0}, your own {company.Fortune:N0} pesos.  {Career.Men:0} men.  Hold {Career.Laden:0} of {Career.Hold:0} tons.  Food for {food:0.#} months{(food < 1.5 ? " (low!)" : "")}.";
    }

    /// <summary>"England, Spain and the Netherlands"</summary>
    protected static string Listed(Nation[] nations)
    {
        var names = nations.Select(Career.The).ToArray();
        return names.Length < 2 ? string.Concat(names) : $"{string.Join(", ", names[..^1])} and {names[^1]}";
    }

    /// <summary>How much you are feared, and how far you are believed.</summary>
    protected void Reputation()
    {
        var renown = Career.State.Renown;
        Gauge("Fear", renown.Fear / 100, $"{renown.Fear switch { < 15 => "Nobody has heard of you", < 35 => "A name in a few taverns", < 60 => "Captains talk about you", < 80 => "Merchants run when they know you", _ => "They frighten children with you" }}{(Figures ? $" ({renown.Fear:0} of 100)" : "")}", Ui.Red);
        Gauge("Word", renown.Word / 100, $"{renown.Word switch { < 20 => "Nobody believes you", < 40 => "They count their change", < 60 => "As good as most", < 80 => "You keep your promises", _ => "Your word is enough" }}{(Figures ? $" ({renown.Word:0} of 100)" : "")}", Ui.Green);
        Write("Ships that fear you give up sooner, if they also believe you will spare them.", 16, Ui.Faded);
    }

    /// <summary>What somebody here would like done, and what they are waiting for you to hand over.</summary>
    protected void Jobs(Giver giver)
    {
        var landing = Career.Orders.Where(m => m.Giver == giver && m is { Kind: Errand.Supply, State: Progress.Taken } && m.To == Career.State.InPort).ToArray();
        var offers = Career.Offers.Where(m => m.Giver == giver).ToArray();
        if (landing.Length + offers.Length == 0) return;
        Write(giver == Giver.Tavern ? "A quiet word in the corner" : "Work", 22);
        foreach (var mission in landing) Choice($"Land {mission.Tons:0} tons of {Career.Rules.Data.Goods[mission.Cargo!.Value].Name.ToLowerInvariant()}\nYou promised it, for {mission.Pay:N0} pesos", () => Say(Career.Land(mission)), Career.CannotLand(mission));
        foreach (var offer in offers)
        {
            var thanks = offer.For == Nation.Pirates ? "" : $", and {Career.The(offer.For)} will thank you";
            var time = $"You would have {offer.Days:0} days.";
            if (offer.Kind == Errand.Rescue)
            {
                var left = Career.Deadline(offer) - Career.Day;
                time = left < 1 ? "Less than a day to reach them." : left < 2 ? "Reach them within a day." : $"Reach them within {Math.Floor(left):0} days.";
            }
            Choice($"{offer.Title}\n{Career.MissionBrief(offer)}\n{offer.Pay:N0} pesos{thanks}. {time}", () => Say(Career.Accept(offer), "stamp"), Career.CannotTake(offer));
        }

        Rule();
    }

    /// <summary>Says on the way in that there is work to be had.</summary>
    protected string Wants(Giver giver) => Career.Offers.Count(m => m.Giver == giver) switch { 0 => "", 1 => "   ★ work for you", var many => $"   ★ {many} pieces of work" };

    protected void TavernContacts()
    {
        Choice("Ask the bartender\nWork, introductions, warrants and shipyards", () => Pile.Open(new BartenderSheet(Stage)));
        Choice("Talk to the barmaid\nPassing ships, skilled passengers and pirates", () => Pile.Open(new BarmaidSheet(Stage)));
    }

    protected void RivalTalk(RivalClueSource source)
    {
        var subjects = Career.RivalRumours(source).ToArray();
        if (subjects.Length == 0) return;

        foreach (var suspect in subjects)
            Choice($"Ask about {Career.Profile(suspect).Name}", () =>
            {
                var reply = Career.AskAboutRival(suspect, source);
                if (reply.Done) Pile.Open(new RivalsSheet(Stage, suspect));
                else Say(reply, "page");
            });

        Rule();
    }

    protected string PictureOf(Nation nation) => $"scenes/port_{Word(nation)}.jpg";
    protected static string Word(Nation nation) => nation switch { Nation.England => "english", Nation.France or Nation.Netherlands => "french", Nation.Spain => "spanish", _ => "pirate" };
}

public partial class PortSheet(CareerStage stage) : CareerSheet(stage)
{
    private TownData Town => Career.Here!;

    protected override string Picture => PictureOf(Town.Nation);
    protected override string Title => Career.PlaceName(Career.State.InPort!);
    protected override string Subtitle => $"{(Town.Nation == Nation.Pirates ? "A pirate haven" : $"{Career.Adjective(Town.Nation)} harbour")}. {Town.Story}";
    protected override string RunningHead => $"{Career.PlaceName(Career.State.InPort!)}  ·  {Career.Date:d MMMM yyyy}";
    protected override bool CanGoBack => false;

    private string? Honour() => !Town.Haven && Career.Crowns.Contains(Town.Nation) && Career.WhyNoHonour(Town.Nation) is null ? $"   ★ {Career.NextRank(Town.Nation)!.Title}" : null;

    // Escape has to lead somewhere, and at sea it leads to the menu.
    public override void Back() => Pile.Open(new PauseSheet(Stage));

    protected override void Fill()
    {
        var company = Career.Company;
        var months = Career.MonthsOfFood;
        Write($"{Career.Date:d MMMM yyyy}.   Chest {company.Chest:N0}, your own {company.Fortune:N0} pesos.", 18, Ui.Soft);
        Write($"{Career.Men:0} men.   Hold {Career.Laden:0} of {Career.Hold:0} tons.   Food for {months:0.#} months{(months < 1.5 ? "  ·  low!" : "")}.", 18, Ui.Soft);
        var port = Career.State.Ports[Career.State.InPort!];
        if (port.MalariaUntil > Career.Day) Write("Malaria outbreak in the town — vital medicines needed.", 17, Ui.Red);
        if (port.TidingsUntil > Career.Day) Write(port.Tidings + ".", 18, Ui.Green);
        Section("Ashore");
        if (Career.HasCrewStashHere)
            Choice("Reunite with crew's saved property\nLoyal hands hid gold, fittings, cargo or a ship while you were imprisoned",
                () => Say(Career.RecoverCrewStash(), "stamp"));
        var merchantClosed = Career.MerchantRefusal(Career.State.InPort!) is not null ? " · counter refused" : "";
        Choice($"The merchant{merchantClosed}{Wants(Giver.Merchant)}\nBuy and sell cargo, provisions and cannon", () => Pile.Open(new MerchantSheet(Stage)));
        var tavern = Career.Candidates.Any() ? "Crew and officers looking for a ship" : "Men looking for a ship, and talk";
        Choice($"{Town.Tavern}{Wants(Giver.Tavern)}\n{tavern}", () => Pile.Open(new TavernSheet(Stage)));
        Choice("The shipwright\nRepairs, fittings and prizes", () => Pile.Open(new YardSheet(Stage)), Town.Yard > 0 ? null : "There is none here. You can still move your flag from the ship's papers.");
        Choice($"{Career.State.Ports[Career.State.InPort!].Governor}{(Honour() ?? Wants(Giver.Governor))}\n{Town.Office}", () => Pile.Open(new GovernorSheet(Stage)));
        Section("Ship & crew");
        Choice("Divide the plunder\nPay the crew and start afresh", () => Pile.Open(new DivideSheet(Stage)));
        Choice("Fleet\nOfficers, prizes and orders", () => Pile.Open(new FleetSheet(Stage)));
        Choice("Ship’s papers", () => Pile.Open(new PapersSheet(Stage)));
        if (Career.Laden > Career.Hold + 0.01)
            Choice($"Jettison {Career.Laden - Career.Hold:0.#} t of excess cargo\nClears hold space so you can make sail",
                () => Say(Career.JettisonExcessCargo(), "page"));
        Section("Charts & chronicle");
        Choice("Chart", () => Pile.Open(new ChartSheet(Stage)));
        Choice("Contacts and leads\nStory, treasure and hideout", () => Pile.Open(new ContactsSheet(Stage)));
        Choice("Captain’s record\nFame and difficulty", () => Pile.Open(new LegacySheet(Stage)));
        Choice("Caribbean chronicle\nNews and relief", () => Pile.Open(new HistorySheet(Stage)));
        Choice("Pirate-o-pedia\nEncyclopedia of ports, ships, goods and seamanship", () => Pile.Open(new EncyclopediaSheet()));
        if (Career.Player.Hull < 0.5) Write("She is badly hurt. Think of the shipwright before you go.", 17, Ui.Red);
        if (Career.MonthsOfFood < 1.5) Write($"There is food for only {Career.MonthsOfFood * 30.4:0} days.", 17, Ui.Red);

        var sail = Footer.Button("Make sail", () =>
        {
            var reply = Career.LeavePort();
            if (!reply.Done)
            {
                Say(reply);
                return;
            }

            Sound.PlayDepartureCue(Career.State.Prizes.Count > 0);
            Pile.Close(this);
        }, 26);
        sail.CustomMinimumSize = new Vector2(0, 72);
        if (sail is InkButton ink)
        {
            ink.Prominent = true;
            ink.Caption = "Put to sea  →";
            ink.Alignment = HorizontalAlignment.Left;
        }
    }
}

public partial class MerchantSheet(CareerStage stage) : CareerSheet(stage)
{
    protected override string Picture => "scenes/merchant.jpg";
    protected override string Portrait => "merchant";
    protected override string Title => "The merchant";
    protected override string Subtitle => $"His purse holds {Career.State.Ports[Career.State.InPort!].Purse:N0} pesos.{(Wants(Giver.Merchant) == "" ? "" : "  ·  He has work for you, below the goods.")}";
    protected override (float Left, float Right) Place => (0.33f, 0.985f);

    protected override void Fill()
    {
        Write(Standing(), 17);
        var merchantRefused = Career.MerchantRefusal(Career.State.InPort!);
        if (merchantRefused is not null) Write(merchantRefused, 17, Ui.Red);
        if (Career.CanRequestPortCharity)
            Choice("Ask for charity provisions · 3 tons so your crew does not starve", () => Say(Career.Buy(Good.Provisions, 1), "stamp"));
        if (Career.WelcomeHere is { } welcome) Write(welcome, 17, Ui.Green);
        foreach (var good in Career.Goods)
        {
            var quote = Career.Ask(good);
            var held = Career.Company.Cargo[good];
            Hairline();
            var row = Row();
            var name = row.Text(Career.Rules.Data.Goods[good].Name, 21);
            name.CustomMinimumSize = new Vector2(142, 0) * Ui.Scale;
            var you = row.Text($"You have {held:0.#} t", 17, Ui.Soft);
            you.CustomMinimumSize = new Vector2(106, 0) * Ui.Scale;
            var ratio = quote.Buy / quote.Usual;
            if (ratio > 1.25) row.Glyph("up", 13f);
            else if (ratio < 0.8) row.Glyph("down", 13f);
            row.Text($"Buy {quote.Buy:0}, sell {quote.Sell:0}", 18, ratio > 1.25 ? Ui.Red : ratio < 0.8 ? Ui.Green : Ui.Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
            if (Ui.Scale > 1.2f)
            {
                row = Row();
                row.Alignment = BoxContainer.AlignmentMode.End;
            }

            var surplus = good == Good.Provisions ? held - Career.EatenAMonth : held;
            var tradeOpen = merchantRefused is null;
            var canCharity = good == Good.Provisions && Career.CanRequestPortCharity;
            Order(row, good == Good.Provisions ? "Spare" : "Sell all", tradeOpen && surplus >= .05, () => Career.Sell(good, surplus));
            Order(row, "−10", tradeOpen && held >= 0.5, () => Career.Sell(good, 10));
            Order(row, "−1", tradeOpen && held >= 0.5, () => Career.Sell(good, 1));
            Order(row, "+1", canCharity || tradeOpen && quote.Store >= 1, () => Career.Buy(good, 1));
            Order(row, "+10", tradeOpen && quote.Store >= 1, () => Career.Buy(good, 10));
            Write(Figures ? $"{quote.Why} {quote.Store:0} t in store, usually {quote.UsualStore:0}. Usual price {quote.Usual:0}." : quote.Why, 15, Ui.Faded);
        }

        Rule();
        var cannon = Career.QuoteCannon();
        Write($"Cannon · {Career.Player.Guns} of {Career.Flagship.Guns} mounted · {cannon.Stock} in stock", 22);
        Choice($"Buy one cannon · {cannon.Buy:0} pesos", () => Say(Career.BuyCannon()), cannon.CannotBuy);
        Choice($"Sell one cannon · {cannon.Sell:0} pesos", () => Say(Career.SellCannon()), cannon.CannotSell);

        Rule();
        Jobs(Giver.Merchant);
        Choice("Done", Back);
        Foot.Say("Prices in pesos a ton. Spare keeps a month of food aboard.      Esc  back", "Prices in pesos a ton. Spare keeps a month of food aboard.      {B}  back");
    }

    private void Order(Node row, string text, bool open, Func<Reply> act)
    {
        var button = row.Button(text, () => Say(act()), 17);
        button.Disabled = !open;
        if (button is InkButton ink) ink.SetCompact(72 * Ui.Scale);
        else
        {
            button.CustomMinimumSize = new Vector2(72, 0) * Ui.Scale;
            button.Alignment = HorizontalAlignment.Center;
        }
    }

    // The first thing under the thumb is buying food.
    protected override Control First(List<Control> all) => all.OfType<Button>().FirstOrDefault(b => b.Text == "+1") ?? all[0];
}

public partial class TavernSheet(CareerStage stage) : CareerSheet(stage)
{
    protected override string Picture => "scenes/tavern.jpg";
    protected override string Portrait => "tavern_contact";
    protected override string Title => Career.Here!.Tavern;
    protected override string Subtitle => Career.Willing == 0 ? "Nobody here will sign with you now." : $"{Career.Willing} men here would sail with you.";

    protected override void Fill()
    {
        Write(Standing(), 17);
        Choice("Meet a travelling merchant\nEquipment for your sea chest", () => Pile.Open(new EquipmentSheet(Stage, trading: true)));
        TavernContacts();
        var (room, willing) = (Career.Berths, Career.Willing);
        var most = Math.Min(room, willing);
        var onDeck = Math.Min(most, Math.Max(0, (int)Math.Floor(Career.BerthLimit - Career.Player.Crew)));
        var closed = room == 0 ? "Your ship has all the men she can hold." : willing == 0 ? "Pay a crew well, and word gets round." : null;
        if (onDeck > 0 || closed is not null)
            Choice($"Sign on {onDeck} men\n{Career.BerthLimit} places on deck", () => Say(Career.Recruit(onDeck), "stamp"), closed);
        if (onDeck > 10) Choice("Sign on 10 men", () => Say(Career.Recruit(10), "stamp"));
        if (most > onDeck)
            Choice($"Sign on {most} men, including {most - onDeck} reserves\nReserves stay below during a fight and take {(most - onDeck) * OnTheAccount.Sim.Career.TonsPerReserve:0.#} tons of cargo space.",
                () => Say(Career.Recruit(most), "stamp"));
        Choice($"Stand the crew a night's drinking, {Career.DrinksCost:N0} pesos\nOut of your spendable purse. It lifts a gloomy crew for a while", () => Say(Career.StandDrinks(), "coins"),
            Career.SpendableFortune < Career.DrinksCost ? $"You have only {Career.SpendableFortune:N0} spendable pesos." : null);
        Choice("Meet a chart dealer\nMap fragments and rival caches", () => Pile.Open(new RivalCachesSheet(Stage)));
        Rule();
        Jobs(Giver.Tavern);
        var candidates = Career.Candidates.ToArray();
        if (candidates.Length > 0)
        {
            Write("Officers looking for a ship", 22);
            foreach (var officer in candidates)
                Choice($"Sign {officer.Name}, {FleetSheet.OfficerTitle(officer.Job).ToLowerInvariant()}\n{Career.OfficerFee(officer):N0} pesos. {FleetSheet.OfficerBenefit(officer.Job)}. {Career.OfficerReport(officer)}", () => Say(Career.RecruitOfficer(officer), "stamp"), Career.CannotRecruit(officer));
            Rule();
        }
        Write("What people are saying", 22);
        if (Career.CannotAskAboutSilverConvoy is null)
            Choice("Ask which way the silver fleet sailed", () =>
            {
                var answer = Career.AskAboutSilverConvoy();
                if (!answer.Done)
                {
                    Say(answer);
                    return;
                }
                Stage.SaveNow();
                Pile.Open(new HistorySheet(Stage, silverConvoy: true));
            });
        if (Career.TavernReport() is { } report)
            Choice($"{(report.Rumour ? "Local rumour" : "News from the quay")} · {report.Title}\nRead the chronicle",
                () => Pile.Open(new HistorySheet(Stage)));
        foreach (var rumour in Career.Rumours()) Write($"“{rumour}”", 17);
        Choice("Rivals\nRead the reports you have gathered", () => Pile.Open(new RivalsSheet(Stage)));
        foreach (var port in FortSheet.PlansNear(Stage))
            Choice($"Harbour plans for {Career.PlaceName(port)}", () => Pile.Open(new FortSheet(Stage, port)));
        Rule();
        Choice("Done", Back);
        Foot.Say("Esc  back", "{B}  back");
    }
}

public partial class YardSheet(CareerStage stage) : CareerSheet(stage)
{
    protected override string Picture => "scenes/shipwright.jpg";
    protected override string Portrait => "shipwright";
    protected override string Title => "The shipwright";
    protected override string Subtitle => $"The {Career.State.Flagship}, {Career.Flagship.Called}: hull {Career.Player.Hull:P0}, sails {Career.Player.Sails:P0}, {Career.Player.Guns} of {Career.Flagship.Guns} guns.";

    protected override void Fill()
    {
        Write(Standing(), 17);
        var cost = Career.RepairCost;
        Choice($"Put her right{(cost < 1 ? ", at the crown's expense" : $" for {cost:N0} pesos")}\nAbout {Career.RepairDays:0} days. {(cost < 1 ? "Your rank pays for it" : "With less money he does what it will buy")}", () => Say(Career.Repair(), "stamp"), cost < 1 && Career.RepairDays < 1 ? "She is sound from truck to keel." : null);
        Rule();
        if (Career.FittingOffers.Any()) Choice($"Fit out the {Career.State.Flagship}", () => Pile.Open(new FittingsSheet(Stage)));
        if (Career.State.Prizes.Count == 0) Write("Bring in a captured ship and he will buy her, or fit her out as your flagship.", 17, Ui.Faded);
        foreach (var prize in Career.State.Prizes.ToArray())
        {
            Offer(Career, prize, Choice, Say);
            if (Career.FittingOffers.Any()) Choice($"Fit out the {prize.Name}", () => Pile.Open(new FittingsSheet(Stage, prize)));
        }
        Rule();
        Choice("Done", Back);
        Foot.Say("Esc  back", "{B}  back");
    }

    /// <summary>What can be done with a prize ashore.</summary>
    internal static void Offer(Career career, Prize prize, Func<string, Action, string?, Button> choice, Action<Reply, string> say)
    {
        var kind = career.Rules.Ships[prize.Kind];
        var what = $"{kind.Name}, hull {prize.Hull:P0}, sails {prize.Sails:P0}, {prize.Guns} guns, holds {kind.Hold:0} t and {career.Capacity(prize.Kind, prize.Fittings)} men";
        if (career.Here is { Yard: > 0 }) choice($"Sell the {prize.Name} for {career.Fetches(prize):N0} pesos\n{what}", () => say(career.SellPrize(prize), "coins"), career.CannotSell(prize));
        if (career.State.InPort is not null) choice($"Move your flag to the {prize.Name}\n{what}", () => say(career.ShiftFlag(prize), "stamp"), null);
    }
}

public partial class GovernorSheet(CareerStage stage) : CareerSheet(stage)
{
    private TownData Town => Career.Here!;

    protected override string Picture => "scenes/governor.jpg";
    protected override string? Portrait => Town.Independent || Town.Nation == Nation.Netherlands ? null : $"governor_{Word(Town.Nation)}";
    protected override string Title => Career.State.Ports[Career.State.InPort!].Governor;
    protected override string Subtitle => Town.Office;

    protected override void Fill()
    {
        var port = Career.State.Ports[Career.State.InPort!];
        Write($"{port.Population:N0} people   ·   Wealth {port.Wealth:N0} pesos", 19);
        if (!Town.Independent) Write($"Garrison {port.Garrison}   ·   Fort {port.Fort}/100", 18);
        if (Career.Day < port.TidingsUntil) Write(port.Tidings + ".", 17, Ui.Green);
        if (Career.Day < port.MalariaUntil) Write("Malaria outbreak — population and trade suffer until vital medicines arrive.", 17, Ui.Red);
        if (port.SugarBonus > 0.01) Write($"Expanded sugar plantations (+{port.SugarBonus:0.##} t/day).", 17, Ui.Green);
        if (port.HasHolyRelic) Write("The parish guards a delivered holy relic.", 17, Ui.Green);
        if (Career.Day < port.TreatyUntil) Write($"Trade treaty in force for another {Math.Ceiling(port.TreatyUntil - Career.Day)} days.", 17, Ui.Green);
        Rule();
        if (Career.WelcomeHere is { } welcome) Write(welcome, 17, Ui.Green);
        if (Career.CanAskGovernorKidnappingLead() && Career.ActiveKidnapping is { } kidnap)
        {
            var victim = Career.Rules.Data.Partners.Single(p => p.Id == kidnap.PartnerId);
            Write($"Urgent · {kidnap.CaptorName} abducted {victim.Name} aboard the {kidnap.VesselName}!", 19, Ui.Red);
            Choice(kidnap.LeadGiven
                    ? $"Ask for latest sailing lead on {kidnap.CaptorName}\nLast reported: {Career.PlaceName(kidnap.FromPort)} → {Career.PlaceName(kidnap.ToPort)}"
                    : $"Ask for {kidnap.CaptorName}’s sailing lead\nLearn which ports the {kidnap.VesselName} is sailing between",
                () =>
                {
                    var reply = Career.AskGovernorKidnappingLead();
                    if (reply.Done) Stage.SaveNow();
                    Say(reply, "stamp");
                });
            if (kidnap.LeadGiven)
                Choice("Plot interception on chart", () => Pile.Open(new ChartSheet(Stage)));
            Rule();
        }
        if (Town.Independent)
        {
            Write(Town.Story, 19);
            Write("No crown speaks for this community. Bring cloth and tools to trade.", 17);
            var lcCost = Career.LostCityInformantCost(mission: false);
            var lcLabel = lcCost == 0
                ? $"Ask {Career.State.Ports[Career.State.InPort!].Governor} about lost cities (free with artifact)"
                : $"Ask {Career.State.Ports[Career.State.InPort!].Governor} about lost cities · {lcCost} pesos";
            Choice($"{lcLabel}\nSupplies a map piece toward one of the four Lost Cities",
                () => Say(Career.AskIndependentPortForLostCity(), "stamp"), Career.CannotAskIndependentPortLostCity());
            Choice("Done", Back);
            return;
        }
        Write(Town.Haven ? "“I speak to people who speak to governors. For a consideration, a quarrel can be forgotten.”"
            : Career.State.Standing[Town.Nation] switch
            {
                < -10 => "“There are complaints about you on this desk, Captain. They could be lost, for a price.”",
                < 15 => "“Another captain. Keep the peace in my harbour and we shall get on.”",
                _ => "“Always a pleasure, Captain. Our enemies have been speaking ill of you, which speaks well of you.”",
            }, 20);
        if (!Town.Haven) Service();
        else
        {
            Rule();
            Write("Commission a pirate raid", 22);
            var herePos = Career.Rules.Chart.Places[Career.State.InPort!];
            foreach (var target in Career.HavenRaidTargets(herePos).Take(3))
            {
                var cost = Career.HavenRaidCost(target);
                Choice($"Send raiders against {Career.PlaceName(target)} · {cost} pesos\nDispatches an independent pirate ship to weaken the city’s garrison and treasury",
                    () => Say(Career.CommissionHavenRaid(target), "stamp"), Career.CannotCommissionHavenRaid(target));
            }
        }
        Rule();
        Jobs(Giver.Governor);
        RivalTalk(RivalClueSource.Contacts);
        foreach (var (nation, standing) in Career.State.Standing)
        {
            NationLine(nation, standing);
            Amends(nation);
        }

        Rule();
        Choice("Done", Back);
        Foot.Say("Esc  back", "{B}  back");
    }

    /// <summary>Your place in this nation's service, and what it lets you ask for.</summary>
    private void Service()
    {
        var nation = Town.Nation;
        var (foes, friends) = Career.ReportedRelations(nation);
        Write($"{Career.Of(nation)} is {(foes.Length == 0 ? "at peace" : $"at war with {Listed(foes)}")}{(friends.Length == 0 ? "" : $", and allied with {Listed(friends)}")}.", 18);
        if (Career.RankOf(nation) is { } rank) Write($"You are {rank.Title} of {Career.The(nation)}. {rank.Benefit}.", 18, Ui.Green);
        var crownAcres = Career.With(nation).LandAcres;
        if (crownAcres > 0 || Career.TotalLandAcres > 0)
            Write($"Landed estate · {crownAcres:N0} acres from {Career.The(nation)} ({Career.TotalLandAcres:N0} acres total · worth {Career.LandEstateValue:N0} pesos)", 17, Ui.Green);
        if (Career.State.Divided is { } divided && (divided.A == nation || divided.B == nation))
        {
            var rival = divided.A == nation ? divided.B : divided.A;
            Choice($"Declare for {Career.The(nation)}\nIt is at war with {Career.The(rival)}, and both count on you. You have {divided.Until - Career.Day:0} days to choose, and the other will reduce you to {Career.Rules.Data.Service.Ranks[Career.Rules.Data.Service.Capped - 1].Title}", () => Say(Career.DeclareFor(nation), "stamp"));
        }

        if (Career.NextRank(nation) is { } next)
        {
            var price = Career.LetterPrice(nation);
            var nextAcres = Career.LandGrantForRank(Career.With(nation).Rank + 1);
            var grantText = nextAcres > 0 && Career.With(nation).Rank + 1 > Career.With(nation).HighestRank ? $" (+{nextAcres} acres land grant)" : "";
            Choice($"{(Career.With(nation).Rank == 0 ? "Take a letter of marque" : $"Be made {next.Title}")}{(price > 0 ? $" for {price:N0} pesos" : "")}{grantText}\n{next.Benefit}", () =>
            {
                var reply = Career.AcceptHonour();
                var newRank = Career.With(nation).Rank;
                if (reply.Done)
                {
                    Sound.PlayPortReaction(newRank <= 2 ? PortReaction.GovernorPromotionLow : newRank <= 4 ? PortReaction.GovernorPromotionMid : PortReaction.GovernorPromotionHigh, newRank);
                }
                if (reply.Done && Career.LatestCeremony is { Kind: CeremonyKind.Promotion } promo)
                {
                    Career.AcknowledgeCeremony();
                    Stage.SaveNow();
                    Refresh();
                    Pile.Open(new PromotionCeremonySheet(Stage, promo));
                    return;
                }
                Say(reply, "sting_victory");
            }, Career.WhyNoHonour(nation) ?? (price > Career.Purse ? $"It costs {price:N0} pesos, and you have {Career.Purse:N0}." : null));
        }

        if (Career.PromotionCeremonies.Any())
            Choice($"Replay promotion ceremonies · {Career.PromotionCeremonies.Count()} recorded",
                () => Pile.Open(new CeremonyReplaySheet(Stage, CeremonyKind.Promotion)));

        if (Career.With(nation).Rank >= Career.Rules.Data.Service.Exclusive)
        {
            var spare = Career.NoSupport is null ? Career.Spare(nation) : null;
            Choice($"Ask for a warship{(spare is { } offer ? $": the {offer.Ship.Name}, {Career.Sort(offer.Ship)}" : "")}\nShe sails with you for {Career.Rules.Data.Service.SupportDays:0} days{(spare is { Days: > 0 } far ? $", and needs {far.Days} days to get here" : "")}", () => Say(Career.CallSupport(), "stamp"), Career.NoSupport);
        }

        if (Career.With(nation).Rank >= Career.Rules.Data.Service.Ranks.Length) Choice("Name a governor\nChoose who runs one of its towns", () => Pile.Open(new NamingSheet(Stage)), Career.NoNaming(Career.State.InPort!));
    }

    /// <summary>What can be done here about a nation that is angry with you.</summary>
    private void Amends(Nation nation)
    {
        if (Career.Fine(nation) is > 0 and var fine)
            Choice($"Settle with {Career.The(nation)} for {fine:N0} pesos\nThey will let bygones be bygones", () => Say(Career.PayFine(nation), "stamp"), fine > Career.Purse ? $"You have only {Career.Purse:N0} pesos, chest and all." : null);
        if (Career.Hostile(nation) && (Town.Nation == nation || Town.Haven))
            Choice($"Take a pardon from {Career.The(nation)}\nIt costs nothing but your promise to leave its ships alone for a year. Nobody forgives breaking one", () => Say(Career.AcceptPardon(nation), "stamp"), Career.NoPardon(nation));
        if (Career.State.Standing[nation] < -10 && Town.Nation != nation && !Town.Haven)
        {
            var price = Career.EnvoyPrice(nation);
            Choice($"Send an envoy to {Career.The(nation)} for {price:N0} pesos\nHe can win back some goodwill, if his ship gets there", () => Say(Career.SendEnvoy(nation), "stamp"), Career.NoEnvoy(nation) ?? (price > Career.Purse ? $"You have only {Career.Purse:N0} pesos." : null));
        }
    }

    private void NationLine(Nation nation, double standing) => Gauge(Career.Of(nation), (standing + 100) / 200,
        $"{Capital(CareerHud.Opinion(standing, Career))}{(Figures ? $" ({standing:0} of 100)" : "")}", Flags.Stripe(nation), Flags.Of(nation));

    public static string Capital(string text) => char.ToUpperInvariant(text[0]) + text[1..];
}

public partial class DivideSheet(CareerStage stage) : CareerSheet(stage)
{
    private bool sure, done;
    private Difficulty? advice;
    private Difficulty departureDifficulty;

    protected override string Picture => "scenes/divide.jpg";
    protected override string Portrait => "quartermaster";
    protected override string Title => done ? "The plunder is divided" : "Divide the plunder";
    protected override string Subtitle => done ? "Four months ashore, and a new voyage before you." : $"{Career.MonthsOut:0.#} months since the last division.";

    protected override void Fill()
    {
        if (done)
        {
            Write($"{Career.Date:d MMMM yyyy}. The {Career.State.Flagship} is refitted, {Career.Player.Crew:0} men have stayed, and {Career.Company.Fortune:N0} pesos are your own ({Career.ProtectedSavings:N0} protected for retirement, {Career.SpendableFortune:N0} spendable).", 20);
            Rule();
            Choice($"Begin another voyage on {DifficultySheet.NameOf(Career.State.Difficulty)}", Back);
            Choice("Change difficulty", () => Pile.Open(new DifficultySheet(Stage)));
            Choice("Retire from the sea", () => Pile.Open(new RetirementSheet(Stage)), Career.CannotRetire());
            if (advice is { } suggested && Career.State.Difficulty == departureDifficulty)
            {
                Rule();
                Write(suggested > Career.State.Difficulty
                    ? "The crew earned well above expectations. They want a tougher voyage."
                    : "The last haul fell short. The crew would welcome an easier passage.", 17, Ui.Faded);
                Choice($"Take their advice · {DifficultySheet.NameOf(suggested)}\nFuture fame ×{Career.MultiplierFor(suggested):0.##}", () =>
                {
                    var reply = Career.ChangeDifficulty(suggested);
                    if (reply.Done) Stage.SaveNow();
                    Say(reply, "stamp");
                });
            }
            Foot.Say("Esc  keep sailing", "{B}  keep sailing");
            return;
        }

        var share = Career.Forecast();
        var stored = Career.State.Hideout.Gold;
        Write($"Undivided gold: {share.Chest:N0} pesos.{(stored > 0 ? $" Includes {stored:N0} from the hideout." : "")}{(share.Extra >= 1 ? $" Uncommanded prizes and cargo would fetch {share.Extra:N0} more." : "")}", 19);
        var protectedShare = Career.ProtectedDivisionGain(share.Yours);
        Write($"Your quarter: {share.Yours:N0} pesos ({protectedShare:N0} locked into protected retirement savings, {share.Yours - protectedShare:N0} spendable).", 19);
        Write($"Each man's share: {share.Each:N0} pesos. They hope for {share.Expected:N0}.", 19, share.Each >= share.Expected ? Ui.Green : Ui.Red);
        Write($"About {share.Staying:0} of {Career.Men:0} men would stay with you.", 19);
        Write(share.Repute switch { < 0.75 => "Men will think twice before they sign with you again.", < 1.05 => "It is what men expect. Nobody will talk about it.", _ => "Word will get round that you pay. Recruiting will be easier." }, 19);
        if (Figures) Write($"{Career.Company.Shares:0} shares, one for the most men there have been this voyage. Recruiting ×{share.Repute:0.0#}.", 16, Ui.Faded);
        Rule();
        Write($"Uncommanded prizes and cargo are sold. Officers, their ships and prizes berthed at the hideout stay. Refitting for another voyage takes {Career.Rules.Data.Crew.DivideDays:0} days. You can retire today instead.", 17);
        if (Career.State.Equipment.Count > 0 && Career.GearLossChance(true) > 0)
            Write($"Each item in your sea chest has a {Career.GearLossChance(true):P0} chance of going missing during refit.", 17, Ui.Red);
        Choice(sure ? "Yes, divide it\nThere is no going back" : "Divide the plunder", () =>
        {
            if (!sure)
            {
                sure = true;
                Refresh();
                return;
            }

            departureDifficulty = Career.State.Difficulty;
            advice = Career.SuggestedDifficulty(share);
            var reply = Career.Divide();
            done = reply.Done;
            if (Career.FinishIfDue()) return;
            if (done) Sound.Play("sting_divide");
            Say(reply);
        }, share.Chest + share.Extra < 1 ? "There is nothing to divide." : null);
        Choice("Retire from the sea", () => Pile.Open(new RetirementSheet(Stage)), Career.CannotRetire());
        Choice("Not yet", Back);
        Foot.Say("Esc  back", "{B}  back");
    }
}

public partial class SmugglingSheet(CareerStage stage) : CareerSheet(stage)
{
    protected override string Picture => "scenes/merchant.jpg";
    private readonly string harbour = stage.Career.ClosedHarbour!;
    protected override string Title => $"Off {Career.PlaceName(harbour)}";
    protected override string Subtitle => $"A buyer offers {Career.Rules.Data.Trade.BoatPremium - 1:P0} above the merchant’s rate. Each run takes six hours. Recent sales alert customs. Seizure costs cargo and standing.";

    protected override void Fill()
    {
        Write(Standing(), 17);
        var any = false;
        foreach (var good in Career.Goods)
        {
            var previous = 0.0;
            foreach (var limit in new[] { 1, 5, 15 })
            {
                if (Career.Boatload(good, limit) is not { } offer || offer.Tons <= previous) continue;
                previous = offer.Tons;
                any = true;
                Choice($"{Career.Rules.Data.Goods[good].Name}   ·   {offer.Tons:0.#} t for {offer.Pesos:0} pesos\nRisk of seizure {offer.Risk:P0}",
                    () => Say(Career.Smuggle(good, limit)));
            }
        }
        if (!any) Write(Career.ClosedHarbour is null ? "The harbour has reopened." : "No more cargo that the buyer can afford.", 18);
        Choice("Stay at sea", Back);
    }

    // A stray confirmation should never put cargo at risk.
    protected override Control First(List<Control> all) => all[^1];
}
