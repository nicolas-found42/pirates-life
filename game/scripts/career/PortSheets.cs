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
        var company = Career.Company;
        var food = Career.FoodMonthsText;
        return $"{Career.Date:d MMMM yyyy}.  Chest {company.Chest:N0}, your own {company.Fortune:N0} pesos.  {Career.Men:0} men.  Hold {Career.Laden:0.##} of {Career.Hold:0.##} tons.  Food for {food} {(food == "1" ? "month" : "months")}{(Career.LowFoodWarning ? " (low!)" : "")}.";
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
        Gauge("Word", renown.Word / 100, $"{renown.Word switch { < 20 => "Nobody believes you", < 40 => "They count their change", < 60 => "As good as most", < 80 => "You keep your promises", _ => "Your word is enough" }}{(Figures ? $" ({renown.Word:0.#} of 100)" : "")}", Ui.Green);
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
            if (giver == Giver.Governor && this is GovernorSheet)
                Choice($"Review {offer.Title}\n{Career.PlaceName(Career.Destination(offer))} · {offer.Pay:N0} pesos. {time}",
                    () => Pile.Open(new AudienceOfferSheet(Stage, offer)), Career.CannotTake(offer));
            else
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

    protected void HarbourSeal(Nation nation)
    {
        var row = Row(10);
        row.AddChild(new TextureRect
        {
            Texture = Flags.Of(nation), CustomMinimumSize = new Vector2(Ui.Points(36), Ui.Points(23)),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        var seal = row.Text(HarbourOffice(nation), 16, Ui.Soft);
        seal.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        seal.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }

    protected string PictureOf(Nation nation) => nation == Nation.Netherlands ? "scenes/chart_paper.jpg" : $"scenes/port_{Word(nation)}.jpg";

    protected static string HarbourOffice(Nation nation) => nation switch
    {
        Nation.England => "English fort and customs house",
        Nation.France => "French chapel and quayside",
        Nation.Spain => "Spanish presidio and mission bell",
        Nation.Netherlands => "Dutch merchant council and mill quay",
        Nation.Kalinago or Nation.Miskitu => "Independent council",
        _ => "Free anchorage and haven",
    };
    protected static string Word(Nation nation) => nation switch { Nation.England => "english", Nation.France or Nation.Netherlands => "french", Nation.Spain => "spanish", _ => "pirate" };
}

public partial class PortSheet(CareerStage stage) : CareerSheet(stage)
{
    private bool confirmShortHanded;
    private TownData Town => Career.Here!;

    protected override string Picture => PictureOf(Town.Nation);
    protected override string Title => Career.PlaceName(Career.State.InPort!);
    protected override string Subtitle => Town.Tavern;
    protected override string RunningHead => $"{Career.PlaceName(Career.State.InPort!)}  ·  {Career.Date:d MMMM yyyy}";
    protected override bool CanGoBack => false;

    private string? Honour() => !Town.Haven && Career.Crowns.Contains(Town.Nation) && Career.WhyNoHonour(Town.Nation) is null ? $"   ★ {Career.NextRank(Town.Nation)!.Title}" : null;

    // Escape has to lead somewhere, and at sea it leads to the menu.
    public override void Back() => Pile.Open(new PauseSheet(Stage));

    private void ServiceRow(params (string Name, Action Open, bool Disabled)[] services)
    {
        var row = Row(5);
        foreach (var service in services)
        {
            var button = row.Button(service.Name, service.Open, 17);
            button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.Disabled = service.Disabled;
        }
    }

    protected override void Fill()
    {
        HarbourSeal(Town.Nation);
        var company = Career.Company;
        var months = Career.FoodMonthsText;
        Write($"Chest {company.Chest:N0} · Your purse {company.Fortune:N0} pesos · {Career.Men:0} hands · {Career.Laden:0.##}/{Career.Hold:0.##} t · {months} {(months == "1" ? "month's" : "months'")} food{(Career.LowFoodWarning ? " (low)" : "")}", 18, Ui.Soft);
        var key = Career.State.InPort!;
        var port = Career.State.Ports[key];
        var restriction = Career.MerchantRefusal(key);
        var noDivision = Career.CannotDivide(Career.Forecast());
        Section("Port services");
        ServiceRow((restriction is null ? "Merchant" : "Merchant\nCounter closed", () => Pile.Open(new MerchantSheet(Stage)), false),
            ($"Tavern · {Career.Willing} willing", () => Pile.Open(new TavernSheet(Stage)), false),
            (Town.Independent ? "Council" : Town.Haven ? "Haven keeper" : "Governor", () => Pile.Open(new GovernorSheet(Stage)), false));
        ServiceRow((Town.Yard <= 0 ? "Shipwright\nNo yard" : "Shipwright", () => Pile.Open(new YardSheet(Stage)), Town.Yard <= 0),
            (noDivision is null ? "Divide" : "Divide\nNo plunder yet", () => Pile.Open(new DivideSheet(Stage)), false),
            ("Ship’s papers", () => Pile.Open(new PapersSheet(Stage)), false));
        if (restriction is not null) Write(Career.MerchantTerms(key), 16, Ui.Red);
        if (Town.Yard <= 0) Write("There is no working yard here.", 16, Ui.Faded);
        else if (Career.InlandJourneyDays(key) > 0) Write("Arrange yard service at the coastal landing.", 16, Ui.Faded);
        if (noDivision is { } division) Write(division, 16, Ui.Faded);
        if (Career.ArrivalRollCall is { } rollCall)
        {
            var inland = rollCall.InlandDays > 0 ? $" (including {rollCall.InlandDays:0.#} d inland)" : "";
            if (rollCall.Deserted > 0)
                Write($"Arrival roll call after {rollCall.TotalDays:0.#} d{inland} · {rollCall.Deserted} {(rollCall.Deserted == 1 ? "hand" : "hands")} deserted before shore leave ({rollCall.CrewAfter} left aboard the {Career.State.Flagship}).", 16, Ui.Red);
            else if (Career.DesertionWarning)
                Write($"Arrival roll call after {rollCall.TotalDays:0.#} d{inland} settled with no desertions, but morale stays below {Career.Rules.Data.Crew.DesertBelow:0}.", 16, Ui.Red);
        }
        if (Career.DesertionWarning)
        {
            var warning = Career.Aboard(Job.Quartermaster) is { } quartermaster
                ? $"{quartermaster.Name} helps morale recover. Raise morale before your next harbour’s arrival roll call."
                : $"Morale is below {Career.Rules.Data.Crew.DesertBelow:0} — men may desert at your next harbour’s arrival roll call. Check the crew ledger before sailing.";
            Write(warning, 16, Ui.Red);
        }
        if (Honour() is { } honour) Write($"The governor will see you{honour}", 17, Ui.Green);
        if (Career.CargoBuyer() is { Port: { } destination } buyer)
            Choice($"Outside buyer lead · Chart {Career.PlaceName(destination)}\n{buyer.Text}",
                () => Pile.Open(new ChartSheet(Stage, destination: destination)));
        if (Career.DepartureTradeReminder() is { } localSale)
            Choice($"Local buyer here · Open merchant\n{localSale.Text}",
                () => Pile.Open(new MerchantSheet(Stage)));
        if (port.MalariaUntil > Career.Day) Write("Malaria outbreak in the town — vital medicines needed.", 17, Ui.Red);
        if (port.TidingsUntil > Career.Day) Write(port.Tidings + ".", 18, Ui.Green);
        var assessment = Career.AssessPort(key);
        Write($"{assessment.SettlementClass} · {assessment.WealthLabel} · {assessment.ArrivalNote}", 17, Ui.Ink);
        if (key == "portRoyal" && Career.PortRoyalReliefOpen)
            Choice($"Port Royal earthquake relief · 400 pesos\nLand 10 tons of provisions through {Career.PortRoyalReliefDeadline:d MMM yyyy} in the chronicle",
                () => Pile.Open(new HistorySheet(Stage)));
        Write(Town.Story, 17, Ui.Faded);
        if (Career.HasCrewStashHere)
            Choice("Reunite with crew's saved property\nLoyal hands hid gold, fittings, cargo or a ship while you were imprisoned",
                () => Say(Career.RecoverCrewStash(), "stamp"));
        Section("Ship & crew");
        Choice("Fleet\nOfficers, prizes and orders", () => Pile.Open(new FleetSheet(Stage)));
        if (Career.Laden > Career.Hold + 0.01)
            Choice($"Jettison {Career.Laden - Career.Hold:0.#} t of excess cargo\nClears hold space so you can make sail",
                () => Say(Career.JettisonExcessCargo(), "page"));
        Section("Charts & chronicle");
        Choice("Chart", () => Pile.Open(new ChartSheet(Stage)));
        Choice("Contacts and leads\nStory, treasure and hideout", () => Pile.Open(new ContactsSheet(Stage)));
        Choice("Captain’s record\nFame and difficulty", () => Pile.Open(new LegacySheet(Stage)));
        Choice("Caribbean chronicle\nNews and relief", () => Pile.Open(new HistorySheet(Stage)));
        Choice("Pirate-o-pedia\nEncyclopedia of ports, ships, goods and seamanship", () => Pile.Open(new EncyclopediaSheet(career: Career)));
        if (Career.Player.Hull < 0.5) Write("She is badly hurt. Think of the shipwright before you go.", 17, Ui.Red);
        if (Career.PortLowFoodWarning is { } lowFood) Write(lowFood, 17, Ui.Red);
        if (!Career.NeedsRecruitReminder) confirmShortHanded = false;
        if (Career.RecruitDepartureReminder is { } recruitCue)
        {
            Write(recruitCue, 17, Ui.Red);
            Choice($"Sign waiting hands at {Town.Tavern} · {Career.Willing} willing", () => Pile.Open(new TavernSheet(Stage)));
        }

        var sail = Footer.Button(confirmShortHanded ? "Make sail short-handed anyway" : "Make sail", () =>
        {
            if (Career.NeedsRecruitReminder && !confirmShortHanded)
            {
                confirmShortHanded = true;
                Refresh();
                return;
            }
            var reply = Career.LeavePort();
            if (!reply.Done)
            {
                Say(reply);
                return;
            }

            Pile.Close(this);
            Sound.PlayDepartureCue(Career.State.Prizes.Count > 0);
        }, 26);
        sail.CustomMinimumSize = new Vector2(0, 72);
        if (sail is InkButton ink)
        {
            ink.Prominent = true;
            ink.Caption = confirmShortHanded ? "Put to sea short-handed  →" : "Put to sea  →";
            ink.Alignment = HorizontalAlignment.Left;
        }
    }
}

public partial class MerchantSheet(CareerStage stage) : CareerSheet(stage)
{
    private Good selected = Good.Provisions;
    private Good? compare;

    protected override string Picture => "scenes/merchant.jpg";
    protected override string Portrait => "merchant";
    protected override string Title => "The merchant";
    protected override string Subtitle => $"Your purse {Career.Purse:N0} · Merchant {Career.State.Ports[Career.State.InPort!].Purse:N0} pesos · {Career.Room:0.##} t free";
    protected override (float Left, float Right) Place => (0.29f, 0.98f);

    public override void Turn(int by)
    {
        var list = Career.Goods;
        var next = (Array.IndexOf(list, selected) + by % list.Length + list.Length) % list.Length;
        Select(list[next], by < 0 ? 0.92f : 1.08f);
    }

    private void Select(Good good, float pitch = 1f)
    {
        if (selected != good)
        {
            compare = selected;
            Sound.Play("ui_adjust", .7f, pitch);
        }
        selected = good;
        Hush();
        RefreshPage();
    }

    protected override void Fill()
    {
        var harbour = Career.State.InPort!;
        var quote = Career.Ask(selected);
        var held = Career.Company.Cargo[selected];
        var name = Career.Rules.Data.Goods[selected].Name;
        var refusal = Career.MerchantRefusal(harbour);
        var holdInfo = Career.InspectMerchantHold();
        Write(Career.MerchantTerms(harbour), 16, refusal is null ? Ui.Green : Ui.Red);
        Write($"Hold · {holdInfo.LadenTons:0.##} t cargo · {holdInfo.ReserveHands} reserves ({holdInfo.ReserveTons:0.##} t) · {holdInfo.FreeHoldTons:0.##} t free of {holdInfo.BaseHoldTons:0.##} t", 16, Ui.Faded);
        Write(Career.MerchantSpreadSummary(harbour), 16, Ui.Faded);
        if (Career.LocalMerchantMarginReduction > 0)
            Write($"Rank waives {Career.LocalMerchantMarginReduction:P0} of the merchant's remaining margin. Sales still stop at the merchant's live purse.", 16, Ui.Green);
        if (Career.State.Profile.Specialty == Specialty.Charm)
            Write("Charm lowers the merchant’s remaining buying margin by 25%.", 16, Ui.Green);
        Section(name);
        var switcher = Row(8);
        switcher.Button("Previous good", () => Turn(-1), 16).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        switcher.Button("Next good", () => Turn(1), 16).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Write($"In your hold {held:0.##} t · At the merchant {quote.Store:0.##} t", 19);
        Write($"Next full ton · Buy {quote.Buy:0.00} · Sell {quote.Sell:0.00} pesos", 17);
        if (compare is { } previous && previous != selected)
        {
            var other = Career.Ask(previous);
            Write($"{Career.Rules.Data.Goods[previous].Name} · aboard {Career.Company.Cargo[previous]:0.##} t, ashore {other.Store:0.##} t · buy {other.Buy:0.00}, sell {other.Sell:0.00}", 16, Ui.Faded);
        }
        Write(quote.Why, 16, Ui.Faded);
        Lot("Buy one ton", selected, 1, true);
        Lot("Buy up to ten tons", selected, 10, true);
        Lot("Sell one ton", selected, 1, false);
        Lot("Sell up to ten tons", selected, 10, false);
        if (selected == Good.Provisions)
        {
            var surplusLot = Career.QuoteProvisionsSurplus();
            var title = "Sell provisions above a month's ration";
            if (surplusLot.Tons > 0) title += $" · {surplusLot.Tons:0.##} t for {surplusLot.Pesos:0.00} pesos";
            if (surplusLot.Tons > 0 && surplusLot.Limit is not null) title += $"\n{surplusLot.Limit}";
            Choice(title, () => Say(Career.SellProvisionsSurplus()), surplusLot.Tons > 0 ? null : surplusLot.Limit ?? "Nothing available in this lot.");
        }
        else
            Lot("Sell this cargo", selected, held, false);
        if (Career.PortCharityEligible)
            Choice("Ask for emergency provisions · 3 tons\nOnce per visit below 2 t when unable to buy a ton",
                () => Say(Career.Buy(Good.Provisions, 1), "stamp"), Career.PortCharityRefusal);
        Choice("Prepare a mixed sale\nChoose which cargoes to include", () => Pile.Open(new CargoSaleSheet(Stage)),
            refusal ?? (Career.Goods.Any(g => g != Good.Provisions && Career.Company.Cargo[g] >= .05 - 1e-9) ? null : "No trade cargo aboard."));

        Section("Commodity list");
        foreach (var good in Career.Goods)
        {
            var detail = Career.Ask(good);
            Choice($"{(selected == good ? "▶ " : "")}{Career.Rules.Data.Goods[good].Name} · aboard {Career.Company.Cargo[good]:0.#} t · ashore {detail.Store:0.#} t\nBuy {detail.Buy:0.00} / Sell {detail.Sell:0.00}", () =>
            {
                Select(good);
            });
        }

        Section("Cannon");
        var cannon = Career.QuoteCannon();
        Write($"{Career.Player.Guns} of {Career.Flagship.Guns} gunports mounted · {cannon.Stock} cannon in stock", 18);
        Write("Mounted cannon use gunports. Cargo and spare hands use hold space.", 16, Ui.Faded);
        Choice($"Buy one cannon · {cannon.Buy:0} pesos", () => Say(Career.BuyCannon()), cannon.CannotBuy);
        Choice($"Sell one cannon · {cannon.Sell:0} pesos", () => Say(Career.SellCannon()), cannon.CannotSell);
        Jobs(Giver.Merchant);
        Choice("Done", Back);
        Foot.Say("[tab_left] [tab_right]  commodities     Enter  trade     Esc  back", "[tab_left] [tab_right]  commodities     {A}  trade     {B}  back");
    }

    private void Lot(string title, Good good, double requested, bool buying)
    {
        var lot = Career.QuoteCargo(good, requested, buying);
        var why = lot.Limit;
        if (lot.Tons > 0)
        {
            title += $" · {lot.Tons:0.##} t for {lot.Pesos:0.00} pesos";
            var next = Career.QuoteNextTonAfter(good, requested, buying);
            var detail = next is { } rate ? $"Next ton after: {rate:0.00} pesos" : null;
            if (detail is not null && why is not null) title += $"\n{detail} · {why}";
            else if (detail is not null) title += $"\n{detail}";
            else if (why is not null) title += $"\n{why}";
        }
        else
            why ??= "Nothing available in this lot.";
        Choice(title, () => Say(buying ? Career.Buy(good, requested) : Career.Sell(good, requested)), lot.Tons > 0 ? null : why);
    }
}

public partial class TavernSheet(CareerStage stage) : CareerSheet(stage)
{
    protected override string Picture => "scenes/tavern.jpg";
    protected override string Portrait => "tavern_contact";
    protected override string Title => Career.Here!.Tavern;
    protected override string Subtitle => Career.Willing == 0
        ? "Nobody here will sign with you now."
        : $"{Career.Willing} {(Career.Willing == 1 ? "man" : "men")} here would sail with you.";

    private void Recruit(RecruitmentQuote plan, string title, string? closed = null) =>
        Choice($"{title} · {plan.Total} {(plan.Total == 1 ? "hand" : "hands")}\n{plan.Deck} fight, {plan.Reserves} in reserve. {plan.ReserveTons:0.##} t for reserves, {plan.RoomAfter:0.##} t free and food for {plan.FoodDaysAfter:0} days afterwards.",
            () => Say(Career.Recruit(plan.Total), "stamp"), closed);

    protected override void Fill()
    {
        Write(Standing(), 17);
        Choice("Meet the traveler\nGear for sale, chart fragments and local introductions", () => Pile.Open(new TavernTravelerSheet(Stage)));
        TavernContacts();
        var deck = Math.Min(Career.Willing, Math.Max(0, (int)Math.Floor(Career.BerthLimit - Career.Player.Crew + 1e-9)));
        var plan = Career.PlanRecruitment(int.MaxValue);
        Section("Signing hands");
        Write($"{Career.Willing} willing from {Career.State.Ports[Career.State.InPort!].Men:0} in the local pool. Top Ten ordinal and private savings do not buy recruits; career age does not reduce turnout.", 17);
        var factors = Career.RecruitingFactors();
        if (factors.Count > 0)
            Write("Turnout factors · " + string.Join(" · ", factors.Select(f => $"{f.Label} ×{f.Multiplier:0.##}")), 16, Ui.Faded);
        Recruit(Career.PlanRecruitment(deck), "Deck crew", deck > 0 ? null :
            Career.Willing == 0 ? "Nobody will sign with you right now." : "The fighting berths are full.");
        if (deck > 10) Recruit(Career.PlanRecruitment(10), "Ten hands on deck");
        if (plan.Reserves > 0) Recruit(plan, plan.Deck > 0 ? "Deck crew and reserves" : "Reserves below deck");
        else if (Career.Willing > deck)
            Write("No more reserve berths available. Make room in the hold or free a berth.", 16, Ui.Faded);
        Choice($"Stand the crew a night's drinking, {Career.DrinksCost:N0} pesos\nOut of your spendable purse (+4 morale, +5 pride). Lifts a gloomy crew for a while", () => Say(Career.StandDrinks(), "coins"),
            Career.CannotStandDrinks);
        Choice("Meet a chart dealer\nMap fragments and rival caches", () => Pile.Open(new RivalCachesSheet(Stage)));
        Rule();
        Jobs(Giver.Tavern);
        var candidates = Career.Candidates.ToArray();
        if (candidates.Length > 0)
        {
            Write("Officers looking for a ship", 22);
            Write($"Roster {Career.State.Officers.Count}/{OnTheAccount.Sim.Career.OfficerCapacity} places · one per job · bonuses apply only while aboard the flagship.", 16, Ui.Faded);
            foreach (var officer in candidates)
            {
                var effect = Career.SpecialistEffect(officer);
                var detail = effect.Length > 0 ? effect : FleetSheet.OfficerBenefit(officer.Job) + ".";
                Choice($"Sign {officer.Name}, {FleetSheet.OfficerTitle(officer.Job).ToLowerInvariant()} (skill {officer.Skill}/3, {officer.Temperament})\n{Career.OfficerFee(officer):N0} pesos. {detail} {Career.OfficerReport(officer)}",
                    () => Say(Career.RecruitOfficer(officer), "stamp"), Career.CannotRecruit(officer));
            }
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
        else
            Choice("Ask which way the silver fleet sailed", () => Say(Career.AskAboutSilverConvoy()), Career.CannotAskAboutSilverConvoy);
        if (Career.TavernReport() is { } report)
        {
            Write($"Historical news from this harbour · {report.Date:d MMM yyyy}", 17, Ui.Green);
            Choice($"{(report.Rumour ? "Local rumour" : "News from the quay")} · {report.Title}\nOpen this report in the Caribbean chronicle",
                () => Pile.Open(new HistorySheet(Stage, reportTitle: report.Title)));
        }
        Write("Dated letters from outside ports (up to four recent)", 16, Ui.Faded);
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
    private Prize? selected;

    protected override string Picture => "scenes/shipwright.jpg";
    protected override string Portrait => "shipwright";
    protected override string Title => "The shipwright";
    protected override string Subtitle => $"Available for the yard · {Career.Purse:N0} pesos";

    public override void Turn(int by)
    {
        Prize?[] ships = [null, .. Career.State.Prizes];
        var current = Array.IndexOf(ships, selected);
        Select(ships[(Math.Max(0, current) + by % ships.Length + ships.Length) % ships.Length], by < 0 ? 0.92f : 1.08f);
    }

    private void Select(Prize? prize, float pitch = 1f)
    {
        if (selected != prize) Sound.Play("ui_adjust", .65f, pitch);
        selected = prize;
        Hush();
        RefreshPage();
    }

    protected override void Fill()
    {
        if (selected is not null && !Career.State.Prizes.Contains(selected)) selected = null;
        var prize = selected;
        var kind = prize?.Kind ?? Career.Player.Kind;
        var ship = Career.Rules.Ships[kind];
        var name = prize?.Name ?? Career.State.Flagship;
        var fittings = prize?.Fittings ?? Career.State.Fittings;
        var hull = prize?.Hull ?? Career.Player.Hull;
        var sails = prize?.Sails ?? Career.Player.Sails;

        Section($"{name} · {ship.Name}");
        if (Career.State.Prizes.Count > 0)
        {
            var row = Row(8);
            row.Button("Previous hull", () => Turn(-1), 16).SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.Button("Next hull", () => Turn(1), 16).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }
        Body.AddChild(ShipyardInspection.Picture(kind, ship, hull, sails, Livery.Yours with { Flag = Flags.Of(Career.State.Flag) }));
        var crewInfo = Career.InspectFleetCrew(prize);
        Write($"Hull {hull:P0} · Rig {sails:P0} · {prize?.Guns ?? Career.Player.Guns}/{ship.Guns} mounted cannon", 18);
        Write($"Base hold {ship.Hold:0.##} t · {crewInfo.CurrentHands} hands ({crewInfo.FightingHands}/{crewInfo.FightingBerths} fighting berths · min {crewInfo.MinCrew} · {crewInfo.MaxCarryingHands} with reserves)", 16);
        Write(fittings.Count == 0 ? "No fittings installed." : string.Join(" · ", fittings.Select(Career.FittingName)), 16, Ui.Green);
        var quote = Career.QuoteYardWork(prize);
        var full = Career.QuoteYardWork(prize, affordable: false);
        Write($"Full service · {full.Labour:0.##} pesos labor and {full.GunPrice * full.Guns:0.##} for {full.Guns} guns · {full.Days:0} days", 17);
        if (Career.YardRank is { Repairs: < 1 } rank)
            Write($"{rank.Title} pays {rank.Repairs:P0} of usual repair labor. Replacement guns are billed separately.", 16, Ui.Green);
        Choice($"Review work on the {name} · {quote.Total:0.##} pesos, {quote.Days:0} days",
            () => Pile.Open(new YardRepairSheet(Stage, prize, guns: true, AcceptNotice)), quote.Closed);
        var rig = Career.QuoteYardWork(prize, replaceGuns: false);
        if (full.Guns > 0)
            Choice($"Review labor only · {rig.Total:0.##} pesos, {rig.Days:0} days",
                () => Pile.Open(new YardRepairSheet(Stage, prize, guns: false, AcceptNotice)), rig.Closed);
        if (Career.FittingOffers.Any())
            Choice($"Fit out the {name}", () => Pile.Open(new FittingsSheet(Stage, prize)));
        else
            Write("The yard has no fittings in stock. A fitting discount does not change what the yard carries.", 16, Ui.Faded);
        if (prize is not null)
        {
            Choice($"Review the sale of the {name}", () => Pile.Open(new PrizeDisposalSheet(Stage, prize, sale: true, AcceptNotice)));
            Choice($"Move your flag to the {name}", () => Say(Career.ShiftFlag(prize), "stamp"), Career.CannotShiftFlag(prize));
        }
        else
        {
            Write(Career.State.Prizes.Count > 0
                ? "Your flagship cannot be sold while your flag flies aboard her. Select a prize and move your flag there first to sell this hull."
                : "Your flagship cannot be sold while she is your only ship.", 16, Ui.Faded);
        }
        Section("Choose a hull");
        Inspect(Career.State.Flagship, null);
        foreach (var other in Career.State.Prizes) Inspect(other.Name, other);
        Choice("Done", Back);
        Foot.Say("[tab_left] [tab_right]  hulls     Esc  back", "[tab_left] [tab_right]  hulls     {B}  back");
    }

    private void Inspect(string name, Prize? prize) =>
        Choice($"{(selected == prize ? "▶ " : "")}{name}", () => Select(prize));
}

public partial class GovernorSheet(CareerStage stage) : CareerSheet(stage)
{
    private bool audienceOpened;
    private IReadOnlyList<ServiceNote> visitRecap = [];
    private string[] newlyReportedRelations = [];

    private TownData Town => Career.Here!;

    protected override string Picture => "scenes/governor.jpg";
    protected override string? Portrait => Town.Independent || Town.Nation == Nation.Netherlands ? null : $"governor_{Word(Town.Nation)}";
    protected override string Title => Career.State.Ports[Career.State.InPort!].Governor;
    protected override string Subtitle => $"{Town.Office} · {HarbourOffice(Town.Nation)}";

    protected override void Fill()
    {
        HarbourSeal(Town.Nation);
        var key = Career.State.InPort!;
        var port = Career.State.Ports[key];
        var assessment = Career.AssessPort(key);
        var powerLabel = Town.Independent ? $"Independent community · {Career.Of(Town.Nation)}"
            : Town.Haven ? "Free anchorage · Pirate haven"
            : $"Ruling power · {Career.Of(Town.Nation)}";
        Write($"{powerLabel} · {Career.PlaceName(key)}", 17, Ui.Soft);
        Write($"{port.Population:N0} people   ·   Wealth {port.Wealth:N0} pesos", 19);
        if (!Town.Independent) Write($"Garrison {port.Garrison}   ·   Fort {port.Fort}/100   ·   Readiness {Career.DefenceReadiness(key):P0}", 18);
        Write($"Merchant purse {port.Purse:N0} pesos   ·   Recruit pool {port.Men:0}", 17, Ui.Soft);
        if (port.Leaning != Leaning.None) Write($"Governor’s policy · {Career.LeaningSummary(port.Leaning)}.", 17, Ui.Green);
        Write($"{assessment.SettlementClass} · {assessment.Inhabitants} inhabitants · {assessment.WealthLabel} economy", 17, Ui.Soft);
        Write(assessment.Drivers + ".", 16, Ui.Faded);
        if (Career.Day < port.TidingsUntil) Write(port.Tidings + ".", 17, Ui.Green);
        if (Career.Day < port.MalariaUntil) Write("Malaria outbreak — population and trade suffer until vital medicines arrive.", 17, Ui.Red);
        if (Career.Day < port.StormUntil) Write($"Storm damage on the quays — provisions disrupted for another {Math.Ceiling(port.StormUntil - Career.Day):0} days.", 17, Ui.Red);
        if (Career.PortTradeWeight(key) < 0.999) Write($"Harbour rebuilding — merchant traffic at {Career.PortTradeWeight(key):P0} of normal.", 17, Ui.Faded);
        if (port.SugarBonus > 0.01) Write($"Expanded sugar plantations (+{port.SugarBonus:0.##} t/day).", 17, Ui.Green);
        if (port.HasHolyRelic) Write("The parish guards a delivered holy relic.", 17, Ui.Green);
        if (Career.Day < port.TreatyUntil) Write($"Trade treaty in force for another {Math.Ceiling(port.TreatyUntil - Career.Day)} days (lowers port duties and spread; does not create a defense pact).", 17, Ui.Green);
        Rule();
        if (Career.WelcomeHere is { } welcome) Write(welcome, 17, Ui.Green);
        if (Town.Independent)
        {
            var artifactTier = Career.Tier(Gear.Artifact);
            Write(artifactTier > 0 ? Career.GearEffect(Gear.Artifact, artifactTier)
                : "Standard prices and gifts apply without a local artifact in your sea chest.", 16, Ui.Faded);
        }
        if (Career.CanAskGovernorKidnappingLead() && Career.ActiveKidnapping is { } kidnap)
        {
            var victim = Career.Rules.Data.Partners.Single(p => p.Id == kidnap.PartnerId);
            Write($"Urgent · {kidnap.CaptorName} abducted {victim.Name} aboard the {kidnap.VesselName}!", 19, Ui.Red);
            if (Career.RescueShorePort is { } shore)
                Choice($"Rescue dossier · {Career.PlaceName(shore)}\nThe bonded store holds the captive until {Career.ReportDay(kidnap.ShoreUntil):d MMMM}.",
                    () => Pile.Open(new PartnerSheet(Stage, victim)));
            Choice(kidnap.LeadGiven
                    ? $"Ask for latest sailing lead on {kidnap.CaptorName}\nLast reported: {Career.PlaceName(kidnap.FromPort)} → {Career.PlaceName(kidnap.ToPort)}"
                    : $"Ask for {kidnap.CaptorName}’s sailing lead\nLearn which ports the {kidnap.VesselName} is sailing between",
                () =>
                {
                    var reply = Career.AskGovernorKidnappingLead();
                    if (reply.Done) Stage.SaveNow();
                    Say(reply, "audience_rescue");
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
                Choice($"Send raiders against {Career.PlaceName(target)} · {cost} pesos\n{Career.RaidBrief(target, villageCanoe: false)}",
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
        if (!audienceOpened)
        {
            audienceOpened = true;
            visitRecap = Career.ConsumeAudienceRecap(nation);
            newlyReportedRelations = Career.ReadGovernorRelations(nation, acknowledge: true).NewlyReported;
        }
        var (_, knownRelations, allianceNote) = Career.ReadGovernorRelations(nation, acknowledge: false);
        foreach (var fresh in newlyReportedRelations) Write(fresh, 18, Ui.Green);
        Write(knownRelations, 18);
        if (allianceNote is not null) Write(allianceNote, 16, Ui.Faded);
        if (visitRecap.Count > 0)
        {
            Write("Recent record before this crown", 17);
            foreach (var note in visitRecap.TakeLast(4))
                Write(Career.FormatAudienceNote(nation, note), 16, note.Favorable ? Ui.Green : Ui.Red);
        }
        if (Career.RankOf(nation) is { } rank) Write($"You are {rank.Title} of {Career.The(nation)}. {rank.Benefit}.", 18, Ui.Green);
        if (Career.ServiceCapNotice(nation) is { } capNotice) Write(capNotice, 16, Ui.Red);
        Write(Career.HarbourTerms(Career.State.InPort!), 16, Ui.Faded);
        Choice("Ranks, fees and privileges", () => Pile.Open(new CrownRanksSheet(Stage, nation)));
        if (Career.CanPracticeFencing)
            Choice("Bout with the fencing master\nThe governor offers a safe practice bout while you recover from your wound", () =>
            {
                var reply = Career.BeginFencingPractice();
                if (reply.Done && Career.Scene is not null)
                {
                    Pile.CloseAll();
                    return;
                }
                Say(reply);
            });
        if (Career.With(nation).Rank > 0)
        {
            if (Career.CommissionTarget(nation) is { } target)
                Choice($"Chart {Career.PlaceName(target)}\n{Career.Of(nation)} reports war with {Career.The(Career.RulerOf(target))}. A lawful privateering target under this commission.", () => Pile.Open(new ChartSheet(Stage, destination: target)));
            else Write("No reported enemy harbour is available under this commission and your current promises.", 16, Ui.Faded);
            if (Career.CommissionMerchantLead(nation) is { } lead)
                Write($"Live privateer lead · The {lead.Name} ({Career.Sort(lead)}) was reported off {Career.Nearest(lead.Position)}, bound for {Career.PlaceName(lead.To)}.", 16, Ui.Green);
        }
        var crownAcres = Career.With(nation).LandAcres;
        if (crownAcres > 0 || Career.TotalLandAcres > 0)
            Write($"Landed estate · {crownAcres:N0} acres from {Career.The(nation)} ({Career.TotalLandAcres:N0} acres total · worth {Career.LandEstateValue:N0} pesos)", 17, Ui.Green);
        if (Career.State.Divided is { } divided && (divided.A == nation || divided.B == nation))
        {
            var rival = divided.A == nation ? divided.B : divided.A;
            Choice($"Declare for {Career.The(nation)}\nIt is at war with {Career.The(rival)}, and both count on you. You have {divided.Until - Career.Day:0} days to choose, and the other will reduce you to {Career.Rules.Data.Service.Ranks[Career.Rules.Data.Service.Capped - 1].Title}", () => Say(Career.DeclareFor(nation), "audience_war"));
        }

        if (Career.NextRank(nation) is { } next)
        {
            var price = Career.LetterPrice(nation);
            var nextAcres = Career.LandGrantForRank(Career.With(nation).Rank + 1);
            var grantText = nextAcres > 0 && Career.With(nation).Rank + 1 > Career.With(nation).HighestRank ? $" (+{nextAcres} acres land grant)" : "";
            Choice($"{(Career.With(nation).Rank == 0 ? "Take a letter of marque" : $"Be made {next.Title}")}{(Career.With(nation).Rank == 0 ? $" · {price:N0} pesos" : "")}{grantText}\n{next.Benefit}", () =>
            {
                var reply = Career.AcceptHonour();
                var newRank = Career.With(nation).Rank;
                var cue = newRank == 1 ? "audience_letter" : "encounter_gain";
                if (reply.Done && Career.LatestCeremony is { Kind: CeremonyKind.Promotion } promo)
                {
                    Career.AcknowledgeCeremony();
                    Stage.SaveNow();
                    Refresh();
                    Sound.Play(cue, newRank >= 5 ? .9f : .72f, newRank >= 5 ? 1.14f : newRank >= 3 ? 1.04f : .94f);
                    Pile.Open(new PromotionCeremonySheet(Stage, promo));
                    return;
                }
                Say(reply, cue);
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
            Choice($"Settle with {Career.The(nation)} for {fine:N0} pesos\nStanding becomes {Career.Rules.Data.Standing.AfterFine:0}. Heat in its ports drops to at most {Career.Rules.Data.Hunters.Shut * .5:0}. Prior fines: {Career.With(nation).Fines}.", () => Say(Career.PayFine(nation), "stamp"), fine > Career.Purse ? $"You have only {Career.Purse:N0} pesos, chest and all." : null);
        if (Career.Hostile(nation) && (Town.Nation == nation || Town.Haven))
            Choice($"Take a pardon from {Career.The(nation)}\nIt costs nothing but your promise to leave its ships alone for a year. Nobody forgives breaking one", () => Say(Career.AcceptPardon(nation), "audience_peace"), Career.NoPardon(nation));
        if (Career.State.Standing[nation] < -10 && Town.Nation != nation && !Town.Haven)
        {
            var price = Career.EnvoyPrice(nation);
            Choice($"Send an envoy to {Career.The(nation)} for {price:N0} pesos\nHe can win back some goodwill, if his ship gets there", () => Say(Career.SendEnvoy(nation), "audience_letter"), Career.NoEnvoy(nation) ?? (price > Career.Purse ? $"You have only {Career.Purse:N0} pesos." : null));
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
    private Career.Division? paid;
    private double shareCount;
    private string? equipmentResult;

    private static string CaptainGearName(Gear kind, int tier) => OnTheAccount.Sim.Career.GearName(kind, tier);

    protected override string Picture => "scenes/divide.jpg";
    protected override string Portrait => "quartermaster";
    protected override string Title => done ? "The plunder is divided" : "Divide the plunder";
    protected override string Subtitle => done ? "Four months ashore, and a new voyage before you." : $"{Career.MonthsOut:0.#} months since the last division.";

    protected override void Fill()
    {
        if (done)
        {
            Section("The signed accounts");
            if (paid is { } settlement)
            {
                Write($"Captain {Career.State.Captain} · {settlement.Yours:N0} pesos", 22, Ui.Green);
                Write($"Company and families · {shareCount:0} shares at {settlement.Each:N0} pesos each", 19);
                Write($"Amount set aside for the company · {settlement.Chest + settlement.Extra - settlement.Yours:N0} pesos", 17, Ui.Faded);
            }
            if (!string.IsNullOrEmpty(equipmentResult)) Write(equipmentResult, 17);
            Section("The next voyage");
            Write("Crown standings and harbour restrictions have carried through the time ashore.", 17, Ui.Faded);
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
        Section($"The reckoning at {Career.DivisionPlace ?? "sea"}");
        Write($"Undivided gold: {share.Chest:N0} pesos.{(stored > 0 ? $" Includes {stored:N0} from the hideout." : "")}{(share.Extra >= 1 ? $" Uncommanded prizes and cargo would fetch {share.Extra:N0} more." : "")}", 19);
        var protectedShare = Career.ProtectedDivisionGain(share.Yours);
        Write($"Captain’s share · {Career.Rules.Data.Crew.CaptainShare:P0} of the proceeds · {share.Yours:N0} pesos", 20, Ui.Green);
        Write($"Spendable · {Career.SpendableFortune:N0} → {Career.SpendableFortune + share.Yours - protectedShare:N0} pesos", 18);
        Write($"Protected · {Career.ProtectedSavings:N0} → {Career.ProtectedSavings + protectedShare:N0} pesos", 18);
        Write(Career.ProtectedDivisionExplanation(share.Yours), 16, Ui.Faded);
        Write($"Each man's share: {share.Each:N0} pesos. They hope for {share.Expected:N0}.", 19, share.Each >= share.Expected ? Ui.Green : Ui.Red);
        Write($"About {share.Staying:0} of {Career.Men:0} men would stay with you.", 19);
        Write(share.Repute switch { < 0.75 => "Men will think twice before they sign with you again.", < 1.05 => "It is what men expect. Nobody will talk about it.", _ => "Word will get round that you pay. Recruiting will be easier." }, 19);
        Write($"{Career.Company.Shares:0} shares based on peak company size. Recruiting ×{share.Repute:0.0#}.", 16, Ui.Faded);
        Section("Vessels and cargo");
        Write("Uncommanded prizes sell at yard value and trade cargo at 60% of Worth before any Quartermaster brokerage. Commanded ships, hideout vessels and provisions stay with you.", 16, Ui.Faded);
        foreach (var line in Career.DivisionAssets())
            Write($"{line.Name} · {line.Disposition}{(line.Proceeds > 0 ? $" · {line.Proceeds:N0} pesos" : "")}", 17);
        Section("Time ashore");
        var refitDays = Career.Rules.Data.Crew.DivideDays;
        Write("Crown standings and harbour heat continue to change at their usual rates during the refit.", 17, Ui.Faded);
        var reachesDeadline = Career.RefitReachesDeadline;
        Write(reachesDeadline
            ? $"A {refitDays:0}-day refit reaches your career deadline on {Career.NextVoyageDate:d MMMM yyyy}."
            : $"Refit for {refitDays:0} days. Sail again on {Career.NextVoyageDate:d MMMM yyyy} with a repaired flagship and at least three tons of provisions.", 17);
        Write(Career.DeadlineSettlementRule, 16, Ui.Faded);
        if (Career.State.Equipment.Count > 0)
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
            paid = share;
            shareCount = Career.Company.Shares;
            var had = Career.State.Equipment.Select(item => CaptainGearName(item.Key, item.Value)).ToArray();
            var reply = Career.Divide();
            var lost = had.Except(Career.State.Equipment.Select(item => CaptainGearName(item.Key, item.Value))).ToArray();
            if (had.Length > 0)
                equipmentResult = $"Sea chest · Kept {string.Join(", ", had.Except(lost).DefaultIfEmpty("none"))}. Lost {string.Join(", ", lost.DefaultIfEmpty("none"))}.";
            done = reply.Done;
            if (done) Stage.SaveNow();
            if (Career.FinishIfDue()) return;
            if (done) Sound.Play("sting_divide");
            Say(reply);
        }, Career.CannotDivide(share));
        Choice("Retire today · Settle the company without a refit", () => Pile.Open(new RetirementSheet(Stage)), Career.CannotRetire());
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
        var port = Career.State.Ports[harbour];
        Write($"Buyer purse {port.Purse:N0} pesos · Customs scrutiny {port.Inspection:0.#} t watched from recent runs.", 16, Ui.Faded);
        var any = false;
        foreach (var good in Career.Goods)
        {
            var previous = 0.0;
            foreach (var limit in new[] { 1, 5, 10, 15 })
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
