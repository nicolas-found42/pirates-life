using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>A sheet about the career, with its purse and people along the top.</summary>
public abstract partial class CareerSheet(CareerStage stage) : Sheet
{
    protected CareerStage Stage => stage;
    protected Career Career => stage.Career;
    protected static bool Figures => Options.Now.Figures;

    protected string Standing()
    {
        var (company, food) = (Career.Company, Career.MonthsOfFood);
        return $"{Career.Date:d MMMM yyyy}.  Chest {company.Chest:N0}, your own {company.Fortune:N0} pesos.  {Career.Men:0} men.  Hold {Career.Laden:0} of {Career.Hold:0} tons.  Food for {food:0.#} months{(food < 1.5 ? " (low!)" : "")}.";
    }

    protected string PictureOf(Nation nation) => $"scenes/port_{Word(nation)}.jpg";
    protected static string Word(Nation nation) => nation switch { Nation.England => "english", Nation.France or Nation.Netherlands => "french", Nation.Spain => "spanish", _ => "pirate" };
}

public partial class PortSheet(CareerStage stage) : CareerSheet(stage)
{
    private readonly TownData town = stage.Career.Here!;

    protected override string Picture => PictureOf(town.Nation);
    protected override string Title => Career.PlaceName(Career.State.InPort!);
    protected override string Subtitle => $"{(town.Nation == Nation.Pirates ? "A pirate haven" : $"{Career.Adjective(town.Nation)} harbour")}. {town.Story}";
    protected override bool CanGoBack => false;

    // Escape has to lead somewhere, and at sea it leads to the menu.
    public override void Back() => Pile.Open(new PauseSheet(Stage));

    protected override void Fill()
    {
        Write(Standing(), 17);
        var port = Career.State.Ports[Career.State.InPort!];
        if (port.TidingsUntil > Career.Day) Write(port.Tidings + ".", 17, Ui.Green);
        Rule();
        Choice("The merchant\nBuy and sell cargo and provisions", () => Pile.Open(new MerchantSheet(Stage)));
        Choice($"{town.Tavern}\nMen looking for a ship, and talk", () => Pile.Open(new TavernSheet(Stage)));
        Choice("The shipwright\nRepairs, prizes and your flagship", () => Pile.Open(new YardSheet(Stage)), town.Yard > 0 ? null : "There is none here. You can still move your flag from the ship's papers.");
        Choice($"{Career.State.Ports[Career.State.InPort!].Governor}\n{town.Office}", () => Pile.Open(new GovernorSheet(Stage)));
        Choice("Divide the plunder\nPay off the crew and begin a new voyage", () => Pile.Open(new DivideSheet(Stage)));
        Choice("Chart", () => Pile.Open(new ChartSheet(Stage)));
        Choice("Ship's papers", () => Pile.Open(new PapersSheet(Stage)));
        var sail = Choice("Make sail", () =>
        {
            var reply = Career.LeavePort();
            if (!reply.Done)
            {
                Say(reply);
                return;
            }

            Sound.Play("sail_set");
            Pile.Close(this);
        });
        sail.AddThemeFontSizeOverride("font_size", Ui.Points(24));
        if (Career.Player.Hull < 0.5) Write("She is badly hurt. Think of the shipwright before you go.", 16, Ui.Red);
        if (Career.MonthsOfFood < 1.5) Write($"There is food for only {Career.MonthsOfFood * 30.4:0} days.", 16, Ui.Red);
        Foot.Say("Arrows and Enter, or the mouse", "D-pad  move      {A}  choose");
    }
}

public partial class MerchantSheet(CareerStage stage) : CareerSheet(stage)
{
    protected override string Picture => "scenes/merchant.jpg";
    protected override string Portrait => "merchant";
    protected override string Title => "The merchant";
    protected override string Subtitle => $"His purse holds {Career.State.Ports[Career.State.InPort!].Purse:N0} pesos.";
    protected override (float Left, float Right) Place => (0.36f, 0.975f);

    protected override void Fill()
    {
        Write(Standing(), 17);
        foreach (var good in Career.Goods)
        {
            var quote = Career.Ask(good);
            var held = Career.Company.Cargo[good];
            Rule();
            var row = Row();
            var name = row.Text(Career.Rules.Data.Goods[good].Name, 22);
            name.CustomMinimumSize = new Vector2(165, 0) * Ui.Scale;
            var you = row.Text($"You have {held:0.#} t", 17);
            you.CustomMinimumSize = new Vector2(130, 0) * Ui.Scale;
            // An arrow as well as a colour says whether it is dear here.
            var ratio = quote.Buy / quote.Usual;
            row.Text($"{(ratio > 1.25 ? "▲" : ratio < 0.8 ? "▼" : "")} Buy {quote.Buy:0}, sell {quote.Sell:0}", 19, ratio > 1.25 ? Ui.Red : ratio < 0.8 ? Ui.Green : Ui.Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
            if (Ui.Scale > 1.2f)
            {
                row = Row();
                row.Alignment = BoxContainer.AlignmentMode.End;
            }

            var surplus = good == Good.Provisions ? held - Career.EatenAMonth : held;
            Order(row, good == Good.Provisions ? "Spare" : "Sell all", surplus >= .05, () => Career.Sell(good, surplus));
            Order(row, "−10", held >= 0.5, () => Career.Sell(good, 10));
            Order(row, "−1", held >= 0.5, () => Career.Sell(good, 1));
            Order(row, "+1", quote.Store >= 1, () => Career.Buy(good, 1));
            Order(row, "+10", quote.Store >= 1, () => Career.Buy(good, 10));
            Write(Figures ? $"{quote.Why} {quote.Store:0} t in store, usually {quote.UsualStore:0}. Usual price {quote.Usual:0}." : quote.Why, 15, Ui.Faded);
        }

        Rule();
        Choice("Done", Back);
        Foot.Say("Prices in pesos a ton. Spare keeps a month of food aboard.      Esc  back", "Prices in pesos a ton. Spare keeps a month of food aboard.      {B}  back");
    }

    private void Order(Node row, string text, bool open, Func<Reply> act)
    {
        var button = row.Button(text, () => Say(act()), 17);
        button.Disabled = !open;
        button.CustomMinimumSize = new Vector2(58, 0) * Ui.Scale;
        button.Alignment = HorizontalAlignment.Center;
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
        var (room, willing) = (Career.Berths, Career.Willing);
        var most = Math.Min(room, willing);
        var closed = room == 0 ? "Your ship has all the men she can hold." : willing == 0 ? "Pay a crew well, and word gets round." : null;
        Choice($"Sign on {most} men\nRoom for {room} more aboard", () => Say(Career.Recruit(most), "stamp"), closed);
        if (closed is null && most > 10) Choice("Sign on 10 men", () => Say(Career.Recruit(10), "stamp"));
        Choice($"Stand the crew a night's drinking, {Career.DrinksCost:N0} pesos\nOut of your own purse. It lifts a gloomy crew for a while", () => Say(Career.StandDrinks(), "coins"),
            Career.Company.Fortune < Career.DrinksCost ? $"You have only {Career.Company.Fortune:N0} pesos of your own." : null);
        Rule();
        Write("What people are saying", 22);
        foreach (var rumour in Career.Rumours()) Write($"“{rumour}”", 17);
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
        Choice($"Put her right for {cost:N0} pesos\nAbout {Career.RepairDays:0} days. With less money he does what it will buy", () => Say(Career.Repair(), "stamp"), cost < 1 ? "She is sound from truck to keel." : null);
        Rule();
        if (Career.State.Prizes.Count == 0) Write("Bring in a captured ship and he will buy her, or fit her out as your flagship.", 17, Ui.Faded);
        foreach (var prize in Career.State.Prizes.ToArray()) Offer(this, Career, prize, Choice, Say);
        Rule();
        Choice("Done", Back);
        Foot.Say("Esc  back", "{B}  back");
    }

    /// <summary>What can be done with a prize ashore.</summary>
    internal static void Offer(Sheet sheet, Career career, Prize prize, Func<string, Action, string?, Button> choice, Action<Reply, string> say)
    {
        var kind = career.Rules.Ships[prize.Kind];
        var what = $"{kind.Name}, hull {prize.Hull:P0}, sails {prize.Sails:P0}, {prize.Guns} guns, holds {kind.Hold:0} t and {kind.Crew} men";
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
        if (Career.Day < port.TreatyUntil) Write($"Trade treaty in force for another {Math.Ceiling(port.TreatyUntil - Career.Day)} days.", 17, Ui.Green);
        Rule();
        if (Town.Independent)
        {
            Write(Town.Story, 19);
            Write("No crown speaks for this community. Bring cloth and tools to trade.", 17);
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
        Rule();
        foreach (var (nation, standing) in Career.State.Standing) NationLine(nation, standing);
        Rule();
        var any = false;
        foreach (var nation in Career.State.Standing.Keys)
            if (Career.Fine(nation) is > 0 and var fine)
            {
                any = true;
                Choice($"Settle with {Career.Of(nation)} for {fine:N0} pesos\nThey will let bygones be bygones", () => Say(Career.PayFine(nation), "stamp"), fine > Career.Purse ? $"You have only {Career.Purse:N0} pesos, chest and all." : null);
            }

        if (!any) Write("There is nothing here to settle.", 17, Ui.Faded);
        Choice("Done", Back);
        Foot.Say("Esc  back", "{B}  back");
    }

    private void NationLine(Nation nation, double standing) => Gauge(Career.Of(nation), (standing + 100) / 200,
        $"{Capital(CareerHud.Opinion(standing, Career))}{(Figures ? $" ({standing:0} of 100)" : "")}", Flags.Stripe(nation), Flags.Of(nation));

    public static string Capital(string text) => char.ToUpperInvariant(text[0]) + text[1..];
}

public partial class DivideSheet(CareerStage stage) : CareerSheet(stage)
{
    private bool sure, done;

    protected override string Picture => "scenes/divide.jpg";
    protected override string Portrait => "quartermaster";
    protected override string Title => done ? "The plunder is divided" : "Divide the plunder";
    protected override string Subtitle => done ? "Four months ashore, and a new voyage before you." : $"{Career.MonthsOut:0.#} months since the last division.";

    protected override void Fill()
    {
        if (done)
        {
            Write($"{Career.Date:d MMMM yyyy}. The {Career.State.Flagship} is refitted, {Career.Player.Crew:0} men have stayed, and {Career.Company.Fortune:N0} pesos are your own.", 20);
            Choice("Go on", Back);
            return;
        }

        var share = Career.Forecast();
        Write($"In the chest: {share.Chest:N0} pesos.{(share.Extra >= 1 ? $" Prizes and cargo would fetch {share.Extra:N0} more." : "")}", 19);
        Write($"Your quarter: {share.Yours:N0} pesos.", 19);
        Write($"Each man's share: {share.Each:N0} pesos. They hope for {share.Expected:N0}.", 19, share.Each >= share.Expected ? Ui.Green : Ui.Red);
        Write($"About {share.Staying:0} of {Career.Men:0} men would stay with you.", 19);
        Write(share.Repute switch { < 0.75 => "Men will think twice before they sign with you again.", < 1.05 => "It is what men expect. Nobody will talk about it.", _ => "Word will get round that you pay. Recruiting will be easier." }, 19);
        if (Figures) Write($"{Career.Company.Shares:0} shares, one for the most men there have been this voyage. Recruiting ×{share.Repute:0.0#}.", 16, Ui.Faded);
        Rule();
        Write($"It takes {Career.Rules.Data.Crew.DivideDays:0} days. Prizes and cargo are sold, the crew scatters, and the flagship is refitted.", 17);
        Choice(sure ? "Yes, divide it\nThere is no going back" : "Divide the plunder", () =>
        {
            if (!sure)
            {
                sure = true;
                Refresh();
                return;
            }

            var reply = Career.Divide();
            done = reply.Done;
            Sound.Play("sting_divide");
            Say(reply);
        }, share.Chest + share.Extra < 1 ? "There is nothing to divide." : null);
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
