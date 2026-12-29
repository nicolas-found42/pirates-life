using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class PartnerSheet(CareerStage stage, PartnerProfile? initial = null) : CareerSheet(stage)
{
    private PartnerProfile? shown = initial;
    private string? confirm;
    protected override string Title => shown?.Name ?? "Shore contacts";
    protected override string Subtitle => shown is { } person
        ? $"{person.Work} · {Career.PlaceName(person.Port)}"
        : "Conversations, favours and letters between ports";
    protected override (float Left, float Right) Place => (.25f, .89f);

    protected override void Fill()
    {
        if (shown is { } contact) Dossier(contact);
        else
        {
            var contacts = Career.PartnersHere.Concat(Career.KnownPartners).Distinct().ToArray();
            if (contacts.Length == 0)
                Write("Ask about local contacts in port. Anyone you meet will be entered here.", 18, Ui.Faded);
            foreach (var profile in contacts)
                Choice($"{profile.Name} · {profile.Work}\n{Career.PlaceName(profile.Port)} · {Status(Career.PartnerStatus(profile))}",
                    () => Show(profile));
        }
        Choice("Close", () => base.Back());
        Foot.Say("Arrows and Enter  choose      Esc  back", "D-pad and {A}  choose      {B}  back");
    }

    private void Dossier(PartnerProfile contact)
    {
        var state = Career.PartnerRecord(contact);
        var status = Career.PartnerStatus(contact);
        var here = Career.State.InPort == contact.Port;
        Write(Status(status), 21);
        if (state is null)
        {
            Write(here ? $"{contact.Name} works ashore in {Career.PlaceName(contact.Port)}." :
                $"Go to {Career.PlaceName(contact.Port)} to ask for an introduction.", 18);
        }
        else
        {
            Write(contact.Goal, 18);
            if (status == Relationship.Acquaintance) Write(contact.Confidence, 18);
            if (state.Memory is { } memory)
            {
                var memoryText = memory == Confidence.Kept ? contact.KeepLabel : contact.ShareLabel;
                Write($"Your last advice · {memoryText}", 16, Ui.Faded);
            }
            if (status == Relationship.Confidant)
            {
                if (!state.Favour) Write(contact.Favour, 18);
                if (!state.Gift) Write($"A useful gift · {contact.Gift} ({contact.GiftPrice} pesos)", 17);
                if (state.Favour && state.Gift && !here)
                    Write($"Return to {Career.PlaceName(contact.Port)} to speak about courtship.", 17, Ui.Green);
            }
            if (status is Relationship.Courtship or Relationship.Crisis)
            {
                if (state.LetterPort is null)
                    Write($"Write to {contact.Name} through the contacts in {Career.PlaceName(contact.Correspondent)}.", 18);
                else if (!state.LetterRead)
                {
                    var days = Math.Max(0, Math.Ceiling(state.LetterDue - Career.Day));
                    Write(days == 0 ? $"A reply is waiting in {Career.PlaceName(state.LetterPort)}."
                        : $"The reply is expected in {days:0} days at {Career.PlaceName(state.LetterPort)}.", 18);
                }
                else
                {
                    Write(state.Helped ? contact.Answer : contact.Letter, 18);
                    if (status == Relationship.Crisis && !state.Helped)
                    {
                        Write(contact.Crisis, 18);
                        var days = Math.Max(0, Math.Ceiling(state.CrisisStarts + OnTheAccount.Sim.Career.PartnerCrisisDays - Career.Day));
                        Write(days == 0 ? "They have already made their own arrangements."
                            : $"Speak to them in {Career.PlaceName(contact.Port)} within {days:0} days.", 17, Ui.Red);
                    }
                }
            }
            if (state.Betrayed)
                Write($"They have asked their contacts in {Career.PlaceName(contact.Correspondent)} to watch for you.", 17, Ui.Red);
        }

        Rule();
        var choices = Career.PartnerChoices(contact);
        if (confirm is { } key && choices.FirstOrDefault(action => action.Key == key) is { } pending)
        {
            Write(key switch
            {
                "marry" => "You may marry only once in this career.",
                "jewelry" => "They will keep the jewelry. This takes the place of a purchased gift.",
                "betray" => "They will hear what you did, leave you and put their contacts on your trail.",
                _ => "This ends the relationship.",
            }, 19, Ui.Red);
            Choice("Back to the conversation", Cancel);
            Choice(pending.Text, () => Act(contact, key), pending.Closed);
            return;
        }

        foreach (var source in choices)
            Choice(source.Text, () =>
            {
                if (source.Key is "marry" or "leave" or "betray" or "jewelry")
                {
                    confirm = source.Key;
                    Hush();
                    RefreshPage();
                }
                else Act(contact, source.Key);
            }, source.Closed);
        Choice("Other contacts", () => Show(null));
    }

    private void Act(PartnerProfile profile, string key)
    {
        confirm = null;
        Say(Career.ChoosePartner(profile, key), "page");
    }

    private void Cancel()
    {
        confirm = null;
        Hush();
        RefreshPage();
    }

    private static string Status(Relationship? status) => status switch
    {
        null => "Awaiting an introduction",
        Relationship.Partners => "Partners",
        Relationship.Friends => "Friends",
        Relationship.Crisis => "Their work is in trouble",
        _ => status.Value.ToString(),
    };

    private void Show(PartnerProfile? profile)
    {
        shown = profile;
        confirm = null;
        Hush();
        RefreshPage();
    }

    public override void Back()
    {
        if (confirm is not null) Cancel();
        else if (shown is null) base.Back();
        else Show(null);
    }
}
