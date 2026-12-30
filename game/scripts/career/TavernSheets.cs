using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class BartenderSheet(CareerStage stage) : CareerSheet(stage)
{
    private string? recognition;
    private bool checkedRecognition;

    protected override string Picture => "scenes/tavern.jpg";
    protected override string Portrait => "tavern_contact";
    protected override string Title => "The bartender";
    protected override string Subtitle => "Word from the quays and the shipyards";
    protected override (float Left, float Right) Place => (.34f, .96f);

    public override void _Ready()
    {
        base._Ready();
        var topRank = Career.State.Service.Values.Select(s => s.Rank).DefaultIfEmpty(0).Max();
        Sound.Greet("tavern_keeper", topRank switch { >= 5 => .76f, >= 3 => .65f, >= 1 => .57f, _ => .43f },
            topRank switch { >= 5 => 1.12f, >= 3 => 1.06f, >= 1 => 1f, _ => .9f });
    }

    protected override void Fill()
    {
        if (!checkedRecognition)
        {
            checkedRecognition = true;
            recognition = Career.AcknowledgeTavernRecognition();
            if (recognition is not null && Career.CanSave) Stage.SaveNow();
        }
        var topRank = Career.State.Service.Values.Select(s => s.Rank).DefaultIfEmpty(0).Max();
        Write(topRank switch
        {
            >= 5 => "“My word, Your Excellency! Pull up a stool — finest rum on the house.”",
            >= 3 => "“Good evening, Captain! A respected name like yours opens every door on this quay.”",
            >= 1 => "“Evening, Captain. Care for word from the harbour?”",
            _ => "“Keep your voice low and your purse ready, friend. Here’s what’s moving.”",
        }, 18, Ui.Soft);
        if (recognition is not null) Write(recognition, 17, Ui.Green);
        Rule();
        if (Career.GuardInterceptsTavern)
        {
            Write("The quay watch is eyeing the tavern over your coastal heat. Ordinary bartender advice stays open here; deal with the watch in the barmaid's corner.", 16, Ui.Red);
            Choice("Answer the quay watch at the barmaid's corner", () => Pile.Open(new BarmaidSheet(Stage)));
            Rule();
        }
        Advice("Local business", Career.BartenderService());
        Advice("A buyer for your cargo", Career.CargoBuyer());
        Advice("Introductions", Career.BartenderCourtship());
        foreach (var wanted in Career.BartenderWantedLeads())
            Advice("Wanted ashore", wanted);
        Advice("Regional word", Career.BartenderRegionalOpportunity());
        Rule();
        Write("Where can I improve my ship?", 22);
        Write("Every fitting can be asked after, including upgrades already aboard your flagship for fitting out a prize.", 16, Ui.Faded);
        foreach (var kind in Enum.GetValues<Fitting>())
            Advice(Career.FittingName(kind), Career.BartenderFitting(kind));
        Choice("Done", Back);
        Foot.Say("Enter  chart     Esc  back", "{A}  chart     {B}  back");
    }

    private void Advice(string topic, TavernAdvice? advice)
    {
        if (advice is null) return;
        if (advice.Port is { } port && port != Career.State.InPort)
        {
            var closed = Career.Rules.Data.Towns.ContainsKey(port) && Career.Refusal(port) is not null;
            var heading = closed
                ? $"{topic}  ·  {Career.PlaceName(port)} (harbour closed)"
                : $"{topic}  ·  Chart {Career.PlaceName(port)}";
            Choice($"{heading}\n{advice.Text}", () => Pile.Open(new ChartSheet(Stage, destination: port)));
        }
        else
        {
            Write($"{topic}  ·  Local note", 18, Ui.Soft);
            Write(advice.Text, 18);
        }
    }
}

public partial class BarmaidSheet(CareerStage stage) : CareerSheet(stage)
{
    protected override string Picture => "scenes/tavern.jpg";
    protected override string Portrait => "career_woman_1";
    protected override string Title => "The barmaid";
    protected override string Subtitle => $"{Career.Date:d MMMM yyyy}  ·  News from passing crews";
    protected override (float Left, float Right) Place => (.34f, .96f);

    internal static string Subject(BarmaidLeadKind kind) => kind switch
    {
        BarmaidLeadKind.Specialist => "Skilled passenger",
        BarmaidLeadKind.Transport => "Transport",
        BarmaidLeadKind.Cargo => "Rich cargo",
        _ => "Pirate sighting",
    };

    public override void _Ready()
    {
        base._Ready();
        Sound.Greet("tavern_whisper", Career.BarmaidLeads().Count > 0 ? .62f : .36f);
    }

    protected override void Fill()
    {
        var leads = Career.BarmaidLeads();
        Write(leads.Count == 0
            ? "“Quiet night, Captain — no ships’ gossip yet. Try again after the next boats come in.”"
            : "“Keep it quiet, Captain — here is what the passing crews let slip.”", 18, Ui.Soft);
        if (leads.Count == 0) Write("No word of a ship nearby. Try again after the next boats come in.", 17, Ui.Faded);
        else Write("Choose a report to enter it in the log and mark the passage on your chart. A fresh report replaces the previous one on that subject.", 17);
        foreach (var lead in leads.OrderByDescending(tip => tip.Kind == BarmaidLeadKind.Specialist))
        {
            var action = Career.State.TavernReports.Contains(lead) ? "Recorded · View on chart" : "New lead · Mark passage";
            Choice($"{Subject(lead.Kind)}  ·  {action}\n{Career.BarmaidLeadText(lead)}", () => Mark(lead));
        }
        if (leads.Any(lead => lead.Kind == BarmaidLeadKind.Specialist))
            Write("Take the ship intact to invite the specialist aboard. You have six officer places, each for a different trade.", 17, Ui.Faded);
        foreach (var lead in Career.State.TavernReports.Where(lead => !Career.IsBarmaidLeadCurrent(lead)))
            Write($"Out of date · {lead.Ship} · Last sighting {Career.ReportDay(lead.Day):d MMM yyyy}. Ask for a fresh report before giving chase.", 16, Ui.Faded);
        if (Career.TavernBountyWarning() is { } bounty)
        {
            Write(bounty, 17, Ui.Red);
            Choice("Open Nations in Ship’s papers\nReview hostile bounties, hunter sightings and amends",
                () => Pile.Open(PapersSheet.NationsPage(Stage)));
        }
        if (Career.GuardInterceptsTavern)
        {
            Section("The quay watch interrupts");
            Write("The officer has heard talk of your recent visits. He wants a guarantee from somebody who will answer for your crew.", 18);
            var rankTitle = Career.State.InPort is { } pk ? Career.RankOf(Career.RulerOf(pk))?.Title : null;
            Choice($"Produce your crown papers\n{(rankTitle is not null ? $"You hold {rankTitle} here — persuades the watch and raises recruits." : "Requires a crown rank with this nation — fails and adds +2 harbour heat.")}", () => AnswerWatch("papers"));
            var word = Career.State.Renown.Word;
            var wordShown = Math.Floor(word * 10) / 10;
            Choice($"Ask the room to vouch for your word\nRequires Word ≥ 55 (yours is {wordShown:0.#} — {(word >= 55 ? "meets requirement" : "short of 55")}); otherwise +2 harbour heat.", () => AnswerWatch("testimony"));
            Choice("Make room for the watch and let them pass\nNo heat penalty; no extra recruits, and the barmaid remains available.", () => AnswerWatch("leave"));
        }
        if (!Career.UnderCover)
        {
            Rule();
            Choice("Wait for the morning boats\nOne day passes in port. Deadlines still run.", () =>
            {
                var reply = Career.WaitForTavernNews();
                if (reply.Done) Stage.SaveNow();
                Say(reply, "page");
            });
            RivalTalk(RivalClueSource.Tavern);
        }
        Choice("Done", Back);
        Foot.Say("Enter  choose     Esc  back", "{A}  choose     {B}  back");
    }

    private void AnswerWatch(string choice)
    {
        var answer = Career.SettleTavernGuard(choice);
        Stage.SaveNow();
        Say(answer, "stamp");
    }

    private void Mark(BarmaidLead lead)
    {
        if (!Career.IsBarmaidLeadCurrent(lead))
        {
            Say(Reply.No("That report is out of date. Ask for a fresh sighting."));
            return;
        }

        if (!Career.State.TavernReports.Contains(lead))
        {
            var reply = Career.RecordTavernLead(lead);
            if (!reply.Done)
            {
                Say(reply);
                return;
            }
            Stage.SaveNow();
            Sound.Play("tavern_whisper", .76f, .94f);
        }
        Pile.Open(new ChartSheet(Stage, sighting: lead));
    }
}
