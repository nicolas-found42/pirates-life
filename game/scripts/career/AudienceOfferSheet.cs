using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class AudienceOfferSheet(CareerStage stage, Mission offer) : CareerSheet(stage)
{
    public override void _EnterTree()
    {
        if (offer.State != Progress.Offered || Career.CannotTake(offer) is not null) return;
        if (offer.Kind == Errand.Rescue) Sound.Greet("audience_rescue", .66f);
        else if (offer.Decree is { } decree) Sound.Greet(decree.War ? "audience_war" : "audience_peace", .56f);
        else if (offer.Kind == Errand.Envoy) Sound.Greet("audience_letter", .56f);
    }

    protected override string Picture => "scenes/governor.jpg";
    protected override string? Portrait => Career.Here is { } town && !town.Independent && town.Nation != Nation.Netherlands
        ? $"governor_{Word(town.Nation)}" : null;
    protected override string Title => offer.Title;
    protected override string Subtitle => Career.State.InPort is { } key
        ? $"{Career.State.Ports[key].Governor} · {Career.PlaceName(key)}"
        : "";

    protected override void Fill()
    {
        if (Career.Here is { } town) HarbourSeal(town.Nation);
        var accepted = offer.State == Progress.Taken;
        var why = accepted ? null : Career.CannotTake(offer);
        var destination = Career.Destination(offer);
        var place = Career.PlaceName(destination);
        if (Career.State.InPort is { } portKey)
            Write($"Authority · {Career.State.Ports[portKey].Governor} · For {Career.Of(offer.For)}", 17, Ui.Soft);
        Write(Career.MissionBrief(offer), 19);
        Write($"Assignment · {place} · {offer.Pay:N0} pesos · by {Career.ReportDay(Career.Deadline(offer)):d MMM yyyy}", 18);
        if (why is not null) Write(why, 17, Ui.Red);
        if (why is null)
            Choice($"Inspect the approach to {place}", () => Pile.Open(new ChartSheet(Stage, destination: destination)));

        if (accepted)
            Write("Entered in your orders with this deadline. You can reopen the chart from your ship's papers.", 17, Ui.Green);
        else
            Choice("Accept and enter the assignment in your orders", () =>
            {
                var answer = Career.Accept(offer);
                if (answer.Done) Stage.SaveNow();
                Say(answer, "stamp");
            }, why);
        Choice(accepted ? "Return to the audience" : "Leave the offer on the table", Back);
    }
}
