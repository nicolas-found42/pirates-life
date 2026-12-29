using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class BartenderSheet(CareerStage stage) : CareerSheet(stage)
{
    protected override string Picture => "scenes/tavern.jpg";
    protected override string Title => "The bartender";
    protected override string Subtitle => "Word from the quays and the shipyards";
    protected override (float Left, float Right) Place => (.34f, .96f);

    public override void _Ready()
    {
        base._Ready();
        var topRank = Career.State.Service.Values.Select(s => s.Rank).DefaultIfEmpty(0).Max();
        Sound.PlayPortReaction(PortReaction.BartenderGreeting, topRank);
    }

    protected override void Fill()
    {
        var topRank = Career.State.Service.Values.Select(s => s.Rank).DefaultIfEmpty(0).Max();
        Write(topRank switch
        {
            >= 5 => "“My word, Your Excellency! Pull up a stool — finest rum on the house.”",
            >= 3 => "“Good evening, Captain! A respected name like yours opens every door on this quay.”",
            >= 1 => "“Evening, Captain. Care for word from the harbour?”",
            _ => "“Keep your voice low and your purse ready, friend. Here’s what’s moving.”",
        }, 18, Ui.Soft);
        Rule();
        Advice("Local business", Career.BartenderService());
        Advice("Introductions", Career.BartenderCourtship());
        Advice("Wanted ashore", Career.BartenderWanted());
        Rule();
        Write("Where can I improve my ship?", 22);
        foreach (var kind in Enum.GetValues<Fitting>())
            Advice(Career.FittingName(kind), Career.BartenderFitting(kind));
        Choice("Done", Back);
        Foot.Say("Enter  chart     Esc  back", "{A}  chart     {B}  back");
    }

    private void Advice(string topic, TavernAdvice? advice)
    {
        if (advice is null) return;
        if (advice.Port is { } port && port != Career.State.InPort)
            Choice($"{topic}  ·  Chart {Career.PlaceName(port)}\n{advice.Text}", () => Pile.Open(new ChartSheet(Stage, destination: port)));
        else
        {
            Write(topic, 19, Ui.Red);
            Write(advice.Text, 18);
        }
    }
}

public partial class BarmaidSheet(CareerStage stage) : CareerSheet(stage)
{
    protected override string Picture => "scenes/tavern.jpg";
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
        Sound.PlayPortReaction(PortReaction.BarmaidWhisper);
    }

    protected override void Fill()
    {
        var leads = Career.BarmaidLeads();
        if (leads.Count == 0) Write("No word of a ship nearby. Try again after the next boats come in.", 20);
        else Write("Choose a report to enter it in the log and mark the passage on your chart. A fresh report replaces the previous one on that subject.", 17);
        foreach (var lead in leads.OrderByDescending(tip => tip.Kind == BarmaidLeadKind.Specialist))
        {
            var action = Career.State.TavernReports.Contains(lead) ? "View on chart" : "Mark passage";
            Choice($"{Subject(lead.Kind)}  ·  {action}\n{Career.BarmaidLeadText(lead)}", () => Mark(lead));
        }
        if (leads.Any(lead => lead.Kind == BarmaidLeadKind.Specialist))
            Write("Take the ship intact to invite the specialist aboard. You have six officer places, each for a different trade.", 17, Ui.Faded);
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

    private void Mark(BarmaidLead lead)
    {
        if (!Career.State.TavernReports.Contains(lead))
        {
            var reply = Career.RecordTavernLead(lead);
            if (!reply.Done)
            {
                Say(reply);
                return;
            }
            Stage.SaveNow();
        }
        Pile.Open(new ChartSheet(Stage, sighting: lead));
    }
}
