using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class ContactsSheet(CareerStage stage) : CareerSheet(stage)
{
    protected override string Title => "Contacts and leads";
    protected override string Subtitle => Career.State.InPort is { } port ? Career.PlaceName(port) : "From the ship’s papers";
    protected override string? Picture => Career.Here is null ? null : "scenes/tavern.jpg";
    protected override (float Left, float Right) Place => (.43f, .975f);

    protected override void Fill()
    {
        var book = Career.State.Account;
        var account = !Career.Investigating ? "Who sold out the crew?" : book.Ending != AccountEnding.Unfinished ?
            book.Ending.ToString() : $"{Career.AccountPages} of five pages recovered";
        Choice($"The Good Intent\n{account}", () => Pile.Open(new AccountSheet(Stage)));
        Rule();
        var contacts = Career.PartnersHere.Select(person => person.Name).ToArray();
        var meeting = Career.ActiveKidnapping is { } kidnap
            ? $"URGENT: {kidnap.CaptorName} kidnapped {Career.Rules.Data.Partners.Single(p => p.Id == kidnap.PartnerId).Name}!"
            : contacts.Length == 0 ? "Letters, favours and confidences" : $"In town · {string.Join(", ", contacts)}";
        Choice($"Shore contacts\n{meeting}", () => Pile.Open(new PartnerSheet(Stage)));
        var warrant = Career.FugitiveLeads.FirstOrDefault();
        var pursuit = Career.FugitivePursuit;
        var news = pursuit is not null ? $"Follow the {pursuit.Name} to {Career.PlaceName(pursuit.To)}"
            : warrant is not null ? $"Warrant for {warrant.Name}" : "Witnesses, warrants and the people you caught";
        Choice($"Fugitives\n{news}", () => Pile.Open(new FugitiveSheet(Stage)));
        Rule();
        Choice($"Treasure and legends\n{Career.State.Treasures.Count(h => h.Solved)} sites searched · {Career.LostCities.Count(c => c.Discovered)} of {Career.LostCities.Count} lost cities · {Career.State.LegendsSolved.Count} of 4 mysteries answered", () => Pile.Open(new TreasureSheet(Stage)));
        var warning = Career.Raid is { } raid ? $"Boats from {raid.Attacker} approach your base" :
            Career.HomeCove?.Name ?? "Compare four coves and choose a base";
        Choice($"Hideout\n{warning}", () => Pile.Open(new HideoutSheet(Stage)));
        Choice("Back", Back);
        Foot.Say("Arrows and Enter  choose      Esc  back", "D-pad  move      {A}  choose      {B}  back");
    }
}

public partial class AccountSheet(CareerStage stage, Subscriber? opened = null) : CareerSheet(stage)
{
    private Subscriber? page = opened;
    private AccountEnding? confirm;
    private VoyageAccount Book => Career.State.Account;
    protected override string Title => page is { } id ? Career.SubscriberName(id) : "The Good Intent";
    protected override string Subtitle => !Career.Investigating ? "The voyage of 1689" :
        page is { } id && (id != Subscriber.Signature || Book.Identified) ? Career.Rules.Data.Subscribers[id].Office :
        $"The Subscribers     ·     {Career.AccountPages} of 5 pages     ·     {Career.Date:d MMM yyyy}";
    protected override string? Picture => Career.Here is null && !Career.UnderCover ? null : "scenes/governor.jpg";
    protected override (float Left, float Right) Place => (.36f, .975f);

    protected override void Fill()
    {
        if (!Career.Investigating)
        {
            Write("Five investors paid for the Good Intent’s last voyage. You missed the sailing with fever. When the wind changed at court, the five swore that the commission was forged.", 21);
            Write("They kept the profits. Your shipmates went to the gallows.", 21, Ui.Red);
            Rule();
            Write("Each Subscriber holds one page of the account that could clear the crew. A sailor in the tavern can name four of them.");
            Choice("Ask for the list of Subscribers", () => Act(Career.OpenAccount()),
                Career.Here is null && !Career.CanVisitUnderCover(Giver.Tavern) ? "Ask in a tavern ashore." : null);
            Choice("Leave the past alone", Back);
        }
        else if (page is { } id) Hunt(id);
        else if (confirm is { } ending) Confirm(ending);
        else Index();
        Foot.Say("Arrows and Enter  choose      Esc  back", "D-pad  move      {A}  choose      {B}  back");
    }

    private void Index()
    {
        if (Book.Ending != AccountEnding.Unfinished)
        {
            Write(Book.Ending.ToString(), 24);
            Write(Career.AccountEpilogue, 19, Ui.Green);
            if (Career.PartnerEpilogue.Length > 0) Write(Career.PartnerEpilogue, 17);
            if (Book.Ending == AccountEnding.Blackmail)
                Choice("Collect 250 pesos from the agents\nEach collection costs 2 Word.", () => Say(Career.CollectDividend()),
                    Career.Here is null ? "Ask in an open port." : Career.Day < Book.NextDividend ?
                    $"Due in {Math.Ceiling(Book.NextDividend - Career.Day):0} days." : null);
            Rule();
        }
        else if (Career.AccountPages == 5)
        {
            Write("All five pages fit. The book can clear the crew, ruin the Subscribers or put you in their place.", 20);
            foreach (var end in new[] { AccountEnding.Revenge, AccountEnding.Blackmail, AccountEnding.Pardon })
                Choice(EndingText(end), () => { confirm = end; ChangePage(); }, Career.CannotSettleAccount(end));
            Rule();
        }
        else if (Book.Hunts.Values.Any(h => h is { Attempts: 2, Verdict: null }))
            Write($"{Career.AccountEpilogue} Your ship and crew are still yours.", 18, Ui.Red);
        else
            Write("Read each lead and follow it on the chart. The first four hunts can be taken in any order.", 17, Ui.Faded);

        foreach (var outcome in Career.AccountWitnessOutcomes) Write(outcome, 16, Ui.Faded);
        foreach (var subject in Enum.GetValues<Subscriber>())
            Choice($"{Career.SubscriberName(subject)}\n{Career.AccountLead(subject)}", () => { page = subject; ChangePage(); });
        Choice("Close", Back);
    }

    private string EndingText(AccountEnding ending) => ending switch
    {
        AccountEnding.Revenge => "Revenge\nRuin the survivors, raise the black flag and make an enemy of England.",
        AccountEnding.Blackmail => $"Blackmail\nInherit the network. Take {Career.NetworkProceeds} pesos now and collect from the agents every 90 days. Lose 15 Word.",
        _ => "Pardon\nClear the crew and restore your standing where it is negative. Spare English ships. " +
            (Career.RoyalAmnesty ? "The 1717 amnesty covers the cost." : $"Petition costs {Career.PetitionCost} pesos. Free from September 1717."),
    };

    private void Confirm(AccountEnding ending)
    {
        Write(EndingText(ending), 21);
        Write("You cannot change this decision. You can keep sailing after the account is settled.", 18, Ui.Red);
        Choice("Keep the book for now", Back);
        Choice($"Choose {ending}", () =>
        {
            var reply = Career.SettleAccount(ending);
            if (!reply.Done) Say(reply);
            else { confirm = null; ChangePage(); }
        });
    }

    private void Hunt(Subscriber id)
    {
        var hunt = Book.Hunts[id];
        var profile = Career.Rules.Data.Subscribers[id];
        var closed = hunt.Attempts >= 2 && hunt.Verdict is null;
        Write(Career.AccountLead(id), 20, hunt.Verdict is not null ? Ui.Green : closed ? Ui.Red : Ui.Ink);
        if (closed)
            Write("This dossier is closed. Your ship and the rest of the inquiry remain open.", 17, Ui.Faded);
        if (id == Subscriber.Signature && !Book.Identified)
        {
            foreach (var (other, record) in Book.Hunts.Where(p => p.Value.Verdict is not null))
                Write($"{Career.SubscriberName(other)} · {Career.Rules.Data.Subscribers[other].Page}", 17);
        }
        else
        {
            Write(hunt.Witness ? profile.Testimony : profile.Rumour, 18);
            if (hunt.Witness)
                Write($"{profile.Temperament}   ·   {hunt.Attempts} of 2 encounters" + (hunt.Proof ? "   ·   Sworn proof" : ""), 17, Ui.Faded);
            if (hunt.Verdict is not null) { Rule(); Write(profile.Page, 19); }
        }

        if (id == Subscriber.Signature && hunt.Verdict is null)
        {
            Section("Evidence at the refuge");
            foreach (var clue in Career.SignatureRefugeEvidence()) Write(clue, 17);
        }
        Rule();
        foreach (var choice in Career.AccountChoices(id))
            Choice($"{choice.Label}\n{choice.Detail}", () => Act(Career.Pursue(id, choice.Key)), choice.Closed);
        if (Career.AccountDestination(id) is { } destination)
            Choice($"Show {Career.PlaceName(destination)} on the chart", () => Pile.Open(new ChartSheet(Stage, destination: destination)));
        Choice("All Subscribers", Back);
    }

    private void Act(Reply reply)
    {
        if (Career.Scene is not null)
        {
            Pile.CloseAll();
            return;
        }
        if (reply.Done) ChangePage();
        Say(reply, "page");
    }

    private void ChangePage()
    {
        Hush();
        RefreshPage();
    }

    public override void Back()
    {
        if (page is null && confirm is null) { base.Back(); return; }
        page = null;
        confirm = null;
        ChangePage();
    }
}
