using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Dated reports from the ports and the terms of the royal proclamation.</summary>
public partial class HistorySheet(CareerStage stage, bool silverConvoy = false, string? reportTitle = null) : CareerSheet(stage)
{
    private bool? accepting;
    private bool answered;
    private int? selectedReport;
    private bool readingConvoy = silverConvoy;
    private string? initialReportTitle = reportTitle;

    private bool MayAnswer => Career.PardonPending && Career.CanSave && Career.Player.Fate == Fate.Afloat;
    protected override string Title => MayAnswer || answered ? "The royal pardon"
        : readingConvoy ? "Silver convoy report" : "Caribbean chronicle";
    protected override string Subtitle => MayAnswer
        ? $"The king’s proclamation · {Career.Date:d MMMM yyyy}"
        : $"{Career.Date:d MMMM yyyy}";
    protected override string Picture => "scenes/chart_paper.jpg";
    protected override (float Left, float Right) Place => (0.36f, 0.975f);
    protected override bool CanGoBack => !MayAnswer;

    protected override void Fill()
    {
        if (MayAnswer)
        {
            Pardon();
            return;
        }

        Foot.Say("Esc  back", "{B}  back");
        if (answered)
        {
            Write(Career.State.RoyalPardon == RoyalPardonAnswer.Accepted
                ? "You signed the proclamation. English hunters have been called off."
                : "You refused the proclamation. English captains now have orders to hunt you.", 21);
            Choice("Continue", Back);
            return;
        }

        if (readingConvoy)
        {
            ReadConvoy();
            return;
        }

        if (Career.SilverConvoyLead is { } lead)
        {
            Choice($"Silver convoy report\n{Observed(lead)}", () =>
            {
                readingConvoy = true;
                Hush();
                RefreshPage();
            });
            Rule();
        }

        Write(Career.SilverSeasonReport(), 17, Ui.Faded);
        var sickPorts = Career.MalariaPorts.ToArray();
        if (sickPorts.Length > 0)
        {
            Write("Active malaria outbreaks", 20, Ui.Red);
            foreach (var sick in sickPorts.Take(3))
            {
                Write($"{Career.PlaceName(sick)} — vital medicines urgently needed.", 17, Ui.Red);
                if (Career.State.InPort is not null && Career.State.InPort != sick)
                    Choice($"Dispatch vital medicines to {Career.PlaceName(sick)} · 120 pesos",
                        () => Say(Career.DispatchMedicine(sick), "stamp"), Career.CannotDispatchMedicine(sick));
            }
            Rule();
        }

        var reports = Career.HistoryReports;
        if (initialReportTitle is { } cited)
        {
            initialReportTitle = null;
            if (Career.HistoryReportIndex(cited) is > 0 and var found)
                selectedReport = found;
        }
        if (selectedReport is int index && index < reports.Count)
        {
            Report(reports[index]);
            Choice("Back to the chronicle", Back);
            return;
        }

        if (reports.Count == 0)
            Write("There are no reports yet.", 19, Ui.Faded);
        else
        {
            Report(reports[0]);

            if (reports.Count > 1)
            {
                Rule();
                Write("Earlier reports", 22);
                for (var i = 1; i < reports.Count; i++)
                {
                    var page = i;
                    var report = reports[page];
                    Choice($"{report.Title}\n{ReportDate(report)}", () =>
                    {
                        selectedReport = page;
                        Hush();
                        RefreshPage();
                    });
                }
            }
        }
        Choice("Back", Back);
    }

    private string Observed(SilverConvoyLead lead)
    {
        var days = Math.Max(0, Career.Date.DayNumber - lead.Observed.DayNumber);
        var age = days switch { 0 => "today", 1 => "yesterday", _ => $"{days} days ago" };
        return $"Reported {lead.Observed:d MMM yyyy} · {age}{(Career.SilverLeadStale(lead) ? " · stale" : "")}";
    }

    private void ReadConvoy()
    {
        if (Career.SilverConvoyLead is { } lead)
        {
            Write(Observed(lead), 16, Ui.Faded);
            Write(lead.Source, 20);
            Write($"Reported from {Career.PlaceName(lead.From)} · next stop {Career.PlaceName(lead.To)}", 22);
            Write($"{lead.Ships} {(lead.Ships == 1 ? "ship" : "ships")} reported on this passage.", 19);
            if (lead.SeenAt is { } at)
            {
                var chart = Career.Rules.Chart;
                var nearest = Career.ActivePorts.MinBy(port => (at - chart.Aim(port)).Length);
                if (nearest is not null)
                {
                    var offset = at - chart.Aim(nearest);
                    var position = offset.Length < 100 ? $"off {Career.PlaceName(nearest)}"
                        : $"{offset.Length:N0} m on {offset.Bearing:000}° from {Career.PlaceName(nearest)}";
                    Write($"Last confirmed · {lead.Vessel} {position}", 17);
                }
            }
            if (lead.Changed) Write("The convoy or its course has changed. Seek a fresh sighting or follow the surviving ships.", 17, Ui.Faded);
            Write("This is the course the witness reported. The convoy may have sailed on.", 17, Ui.Faded);
            var destination = lead.RedirectedTo ?? lead.To;
            if (lead.RedirectedTo is not null)
                Write($"Revised course · {Career.PlaceName(destination)}", 17, Ui.Green);
            Choice($"Plot for {Career.PlaceName(destination)} · {ChartSheet.TravelTime(Career, destination)}",
                () => Pile.Open(new ChartSheet(Stage, destination: destination)),
                Career.State.InPort == destination ? "You are already here. Watch the approaches." : null);
        }
        else Write("No witness has reported the convoy’s course.", 19, Ui.Faded);
        Rule();
        Choice("Back to the chronicle", Back);
    }

    private static string ReportDate(HistoryReport report) =>
        $"{report.Date:d MMMM yyyy}{(report.Rumour ? " · Unconfirmed report" : "")}";

    private void Report(HistoryReport report)
    {
        Write(ReportDate(report), 16, Ui.Faded);
        Write(report.Title, 24);
        Write(report.Text, 19);

        if (report.Relief)
            Choice($"Land 10 tons of provisions for relief · 400 pesos\nEarns ruler favour during the 180-day window (through {Career.PortRoyalReliefDeadline:d MMM yyyy})", BringRelief, Career.CannotBringEarthquakeRelief);
        if (report.Wreck is { } wreck)
            Choice(wreck.Solved ? "Read the recovered wreck’s chart" : "Open the wreck chart",
                () => Pile.Open(new FieldChartSheet(Stage, wreck)));

        // A relief delivery and its nearby wreck are two separate destinations.
        if (report.Place is { } place && Career.State.InPort != place && (report.Relief || report.Wreck is null))
            Choice($"Find {Career.PlaceName(place)} on the chart",
                () => Pile.Open(new ChartSheet(Stage, destination: place)));
    }

    private void Pardon()
    {
        if (accepting is not { } accept)
        {
            var remaining = Math.Max(0, Career.RoyalPardonDeadline.DayNumber - Career.Date.DayNumber + 1);
            Write("England offers a pardon to pirates who give up attacking its ships.", 22);
            Write($"Open through {Career.RoyalPardonDeadline:d MMMM yyyy} ({remaining} {(remaining == 1 ? "day" : "days")} remaining).", 17, Ui.Faded);
            Write("Accepting restores English standing and binds you to leave English ships alone. Refusing keeps you outside the pardon and gives England a reason to send another captain after you.", 19);
            Rule();
            Choice("Read the terms of acceptance", () => Review(true));
            Choice("Consider refusing the pardon", () => Review(false));
            Foot.Say("Arrows and Enter  choose", "D-pad and {A}  choose");
            return;
        }

        Write(accept ? "Sign the promise?" : "Refuse the king’s pardon?", 25);
        Write(accept
            ? "You will give your word to leave English ships alone. Breaking that promise brings back the pursuit and costs you the trust of other captains."
            : "The proclamation will pass you by. England can commission a pirate captain who knows these waters to hunt you.", 20);
        Rule();
        Choice("Go back to the offer", Back);
        Choice(accept ? "Sign and accept" : "Refuse the pardon", () => Answer(accept));
        Foot.Say("Enter  choose     Esc  review the offer", "{A}  choose     {B}  review the offer");
    }

    public override void Back()
    {
        if (MayAnswer && accepting is not null)
        {
            accepting = null;
            Hush();
            RefreshPage();
            return;
        }
        if (!MayAnswer && (readingConvoy || selectedReport is not null))
        {
            readingConvoy = false;
            selectedReport = null;
            Hush();
            RefreshPage();
            return;
        }
        base.Back();
    }

    private void Review(bool accept)
    {
        accepting = accept;
        Hush();
        RefreshPage();
    }

    private void Answer(bool accept)
    {
        var answer = Career.AnswerRoyalPardon(accept);
        if (answer.Done)
        {
            accepting = null;
            readingConvoy = false;
            selectedReport = null;
            answered = true;
            Stage.SaveNow();
        }
        Say(answer, "stamp");
    }

    private void BringRelief()
    {
        var result = Career.BringEarthquakeRelief();
        if (result.Done) Stage.SaveNow();
        Say(result, "stamp");
    }
}
