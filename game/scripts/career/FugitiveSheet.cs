using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class FugitiveSheet(CareerStage stage) : CareerSheet(stage)
{
    private Fugitive? opened;
    private FugitiveWitness? trusted;
    private FugitiveExit? first;
    private FugitiveExit? second;

    protected override string Title => opened is { } f ? Career.FugitiveName(f) : "Fugitives";
    protected override string Subtitle => opened is { } f ? $"{Career.PlaceName(Career.FugitivePort(f))} · {Status(f)}" : "Warrants, witnesses and pursuits";
    protected override (float Left, float Right) Place => (0.33f, 0.965f);

    protected override void Fill()
    {
        if (opened is { } f)
        {
            CaseFile(f);
            Choice("All warrants", () => Open(null));
        }
        else
        {
            var leads = Career.FugitiveLeads.ToArray();
            var known = Career.FugitiveCasesKnown.ToArray();
            if (leads.Length + known.Length == 0)
                Write("No warrants here. Ask around when your ship calls at another harbour.", 18);
            foreach (var lead in leads)
                Choice($"Read the warrant for {lead.Name}\n{lead.Charge}", () =>
                {
                    var answer = Career.OpenFugitiveCase(lead.Id);
                    if (answer.Done) Open(Career.FugitiveCasesKnown.Single(fugitive => fugitive.Id == lead.Id));
                    Say(answer, "page");
                });
            foreach (var knownCase in known)
                Choice($"{Career.FugitiveName(knownCase)}\n{Career.PlaceName(knownCase.Status == FugitiveStatus.Investigating ? Career.FugitiveHidingPort(knownCase) : Career.FugitivePort(knownCase))} · {Status(knownCase)}", () => Open(knownCase));
            Choice("Close", Back);
        }

        Foot.Say("Arrows and Enter  choose      Esc  back", "D-pad and {A}  choose      {B}  back");
    }

    private void CaseFile(Fugitive f)
    {
        Write(Career.FugitiveCharge(f), 19);
        if (f.Status == FugitiveStatus.Investigating)
        {
            var date = Career.FugitiveWarrantExpires(f);
            var hiding = Career.FugitiveHidingPort(f);
            var daysLeft = Math.Max(0, Math.Ceiling(f.Opened + OnTheAccount.Sim.Career.FugitiveWarrantDays - Career.Day));
            var spare = Career.FugitiveSpareHands;
            Write($"Issued at {Career.PlaceName(Career.FugitivePort(f))} · Latest sighting at {Career.PlaceName(hiding)}. {Career.FugitiveBounty(f)} pesos on delivery. Expires {date:d MMM yyyy} ({daysLeft:0} days left).", 17);
            if (!Career.CanInvestigate(f))
                Choice($"Plot course to {Career.PlaceName(hiding)}", () => Pile.Open(new ChartSheet(Stage, destination: hiding)));
            else
                Write($"Hear all three witnesses and compare their accounts. Spare hands aboard: {spare} of 4 needed (above your {Career.Flagship.MinCrew} sailing crew).", 16, spare >= 4 ? Ui.Faded : Ui.Red);
        }
        if (f.Status == FugitiveStatus.Caught)
        {
            Write(Career.FugitiveAccount(f), 19);
            var issuer = Career.FugitivePort(f);
            var credit = Career.FugitiveSupplyCredit(f);
            var moved = Career.FugitiveHidingPort(f) != issuer;
            var duty = FleetSheet.OfficerTitle(Career.FugitiveJob(f));
            Write(Career.FugitiveCaseNextLead(f), 17, Career.State.InPort == issuer ? Ui.Green : Ui.Ink);
            if (Career.State.InPort != issuer)
                Choice($"Plot course to {Career.PlaceName(issuer)}", () => Pile.Open(new ChartSheet(Stage, destination: issuer)));
            Write($"Compare settlements · Delivery: {Career.FugitiveBounty(f)} pesos to chest at {Career.PlaceName(issuer)} · Release: +3 Word ({Career.State.Renown.Word:0.#} → {Career.FugitiveReleaseWordAfter:0.#}) & one-use credit up to {credit} t ({(moved ? "moved" : "local")} case, capped by stock & hold) · Recruit: {duty} ({Career.FreeOfficerPlaces} of {OnTheAccount.Sim.Career.OfficerCapacity} places free).", 16, Ui.Faded);
        }
        if (f.Status is FugitiveStatus.Escaped or FugitiveStatus.Lost or FugitiveStatus.HandedIn or FugitiveStatus.Recruited or FugitiveStatus.Released)
            Write(Career.FugitiveCaseNextLead(f), 17, f.Status is FugitiveStatus.Escaped or FugitiveStatus.Lost ? Ui.Red : Ui.Faded);
        if (Career.FugitiveShip(f) is { } quarry)
        {
            Write($"The {quarry.Name} (sloop · {quarry.Guns} guns · {quarry.Sails:P0} sails) fled from {Career.PlaceName(quarry.From)} towards {Career.PlaceName(quarry.To)}. Take her before she reaches shelter.", 19);
            Choice($"Show {Career.PlaceName(quarry.To)} on the chart", () => Pile.Open(new ChartSheet(Stage, destination: quarry.To)));
            if (Career.State.InPort is not null) Write("Return to the harbour menu and make sail to pursue her.", 17, Ui.Faded);
        }

        if (f.Heard.Count > 0 || Career.CanInvestigate(f))
        {
            Rule();
            var heard = Career.FugitiveClues(f).ToDictionary(c => c.Witness);
            foreach (var witness in Enum.GetValues<FugitiveWitness>())
            {
                if (heard.TryGetValue(witness, out var clue))
                {
                    var exits = string.Join(" / ", OnTheAccount.Sim.Career.FugitiveClueExits(clue).Select(OnTheAccount.Sim.Career.ExitName));
                    Write($"{clue.Name} ({clue.Place} · {exits}) · {clue.Testimony}", 17);
                }
                else if (Career.CanInvestigate(f)) Choice($"Speak to {Career.FugitiveWitnessName(witness).ToLowerInvariant()}", () =>
                    Say(Career.QuestionFugitiveWitness(f, witness), "page"));
            }
            if (heard.Count == 3 && Career.CanInvestigate(f)) Watch(f, heard);
            if (f.Status == FugitiveStatus.Investigating && !Career.CanInvestigate(f))
                Write($"Go back to {Career.PlaceName(Career.FugitiveHidingPort(f))} to question the witnesses or set the watch.", 17, Ui.Faded);
        }

        var choices = Career.FugitiveChoices(f).ToArray();
        if (choices.Length > 0) Rule();
        foreach (var choice in choices)
            Choice(choice.Label, () => Say(Career.ResolveFugitive(f, choice.Key), "stamp"), choice.Closed);
    }

    private void Watch(Fugitive f, IReadOnlyDictionary<FugitiveWitness, FugitiveClue> heard)
    {
        Rule();
        if (trusted is not { } witness)
        {
            Write("Whose hiding place will you search?", 20);
            foreach (var clue in heard.Values)
            {
                var exits = string.Join(", ", OnTheAccount.Sim.Career.FugitiveClueExits(clue).Select(OnTheAccount.Sim.Career.ExitName));
                Choice($"{clue.Place} · {clue.Name}\nMentions {exits}", () => { trusted = clue.Witness; RefreshPage(); });
            }
            return;
        }

        Write($"Search {heard[witness].Place}.", 20);
        if (first is not { } one || second is not { } two)
        {
            Write(first is { } exit ? $"First crew at the {Career.ExitName(exit).ToLowerInvariant()}. Where should the second go?"
                : "Where should the first crew stand watch?", 17);
            foreach (var guard in Enum.GetValues<FugitiveExit>().Where(e => e != first))
                Choice(Career.ExitName(guard), () =>
                {
                    if (first is null) first = guard;
                    else second = guard;
                    RefreshPage();
                });
        }
        else
        {
            var shortHanded = Career.FugitiveSpareHands < 4
                ? "You need four hands beyond your sailing crew to watch both exits."
                : null;
            Write($"Watch the {Career.ExitName(one).ToLowerInvariant()} and the {Career.ExitName(two).ToLowerInvariant()}.", 17);
            Choice("Set both watches and search", () => Say(Career.SearchForFugitive(f, witness, one, two), "stamp"), shortHanded);
        }
        Choice("Change the plan", () => Open(f));
    }

    protected override Control First(List<Control> all)
    {
        if (first.HasValue && second.HasValue)
            return all.FirstOrDefault(c => c is Button b && b.Text.StartsWith("Set both watches", StringComparison.Ordinal)) ?? base.First(all);
        return base.First(all);
    }

    private void Open(Fugitive? f)
    {
        (opened, trusted, first, second) = (f, null, null, null);
        Hush();
        RefreshPage();
    }

    private static string Status(Fugitive f) => f.Status switch
    {
        FugitiveStatus.Investigating => "Warrant open",
        FugitiveStatus.Fled => "Fled by sea",
        FugitiveStatus.Caught => "In your custody",
        FugitiveStatus.HandedIn => "Handed in",
        FugitiveStatus.Released => "Released",
        FugitiveStatus.Recruited => "Signed on",
        FugitiveStatus.Escaped => "Escaped",
        _ => "Lost at sea",
    };
}
