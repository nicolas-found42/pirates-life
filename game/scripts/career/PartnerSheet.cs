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
            {
                var tag = Career.IsPartnerKidnapped(profile) ? "Kidnapped by Colonel Mendoza!"
                    : Status(Career.PartnerStatus(profile));
                Choice($"{profile.Name} · {profile.Work}\n{Career.PlaceName(profile.Port)} · {tag}",
                    () => Show(profile));
            }
        }
        Choice("Close", () => base.Back());
        Foot.Say("Arrows and Enter  choose      Esc  back", "D-pad and {A}  choose      {B}  back");
    }

    private void Dossier(PartnerProfile contact)
    {
        var state = Career.PartnerRecord(contact);
        var status = Career.PartnerStatus(contact);
        var here = Career.State.InPort == contact.Port;
        if (here)
            Coach("courtship", "The first decision is an introduction. Remember what they tell you before choosing how to answer.");
        var kidnapped = Career.IsPartnerKidnapped(contact);
        Write(kidnapped ? "Kidnapped by Colonel Mendoza" : Status(status), 21, kidnapped ? Ui.Red : Ui.Ink);
        if (kidnapped && Career.ActiveKidnapping is { } abduction)
        {
            Write($"{abduction.CaptorName} carried {contact.Name} off aboard the {abduction.VesselName}!", 19, Ui.Red);
            if (Career.RescueShorePort is { } refuge)
            {
                Write($"The captive is held in the bonded store at {Career.PlaceName(refuge)} through {Career.ReportDay(abduction.ShoreUntil):d MMMM}.", 18);
                Choice("Chart the shore lead", () => Pile.Open(new ChartSheet(Stage, destination: refuge)));
                if (Career.State.InPort == refuge)
                {
                    Choice("Secure both doors with six spare hands", () => Rescue(false), Career.CannotRescueAshore(false));
                    Choice("Pay the watch to open the rear gate · 180 pesos", () => Rescue(true), Career.CannotRescueAshore(true));
                }
            }
            else if (abduction.LeadGiven)
            {
                Write($"Governor’s sailing lead: {Career.PlaceName(abduction.FromPort)} → {Career.PlaceName(abduction.ToPort)}. Intercept the {abduction.VesselName} at sea to bring {contact.Name} home.", 18);
                Choice("Chart Colonel Mendoza’s reported route", () => Pile.Open(new ChartSheet(Stage, destination: abduction.ToPort)));
            }
            else
            {
                Write($"Call on the governor of {Career.PlaceName(contact.Port)} to learn where {abduction.CaptorName} is bound.", 18);
            }
            Rule();
            Choice("Other contacts", () => Show(null));
            return;
        }
        if (Career.WasPartnerRescued(contact))
            Write($"{contact.Name} is safely back at {Career.PlaceName(contact.Port)}.", 17, Ui.Green);
        if (state is null)
        {
            Write(here ? $"{contact.Name} works ashore in {Career.PlaceName(contact.Port)}." :
                $"Go to {Career.PlaceName(contact.Port)} to ask for an introduction.", 18);
            Write(Career.Rules.Data.Towns[contact.Port].Haven || Career.Rules.Data.Towns[contact.Port].Independent
                ? $"The local community can introduce you. Their correspondent works in {Career.PlaceName(contact.Correspondent)}."
                : $"Return after keeping a local contract, earning a title or making a second visit. Their correspondent works in {Career.PlaceName(contact.Correspondent)}.", 17, Ui.Faded);
        }
        else
        {
            Write(contact.Goal, 18);
            Write($"Correspondent in {Career.PlaceName(contact.Correspondent)} · Works under {Career.State.Ports[contact.Port].Governor} at home.", 17, Ui.Faded);
            if (state.LastRehearsal is { } last)
            {
                var tally = last.Mode == OnTheAccount.Sim.Career.ConversationRehearsalMode
                    ? $"{last.Score} of {last.MaxScore} cues met"
                    : $"{last.Score} points";
                var rewardNote = last.AwardedReport
                    ? $"Report on {Career.PlaceName(contact.Correspondent)} logged"
                    : "Feedback only";
                Write($"Last rehearsal ({last.Mode}) · {last.Grade} ({tally}) · {rewardNote}.", 16,
                    last.Grade == RehearsalGrade.Perfect ? Ui.Green : Ui.Faded);
            }
            if (Career.Knows(contact.Correspondent) is { } report && report.Source == contact.Name)
                Write($"Correspondent report in chart · {Career.PlaceName(contact.Correspondent)} ({Career.ReportDay(report.Day):d MMM yyyy}).", 16, Ui.Green);
            if (status == Relationship.Acquaintance) Write(contact.Confidence, 18);
            if (state.Memory is { } memory)
            {
                var memoryText = memory == Confidence.Kept ? contact.KeepLabel : contact.ShareLabel;
                Write($"Your last advice · {memoryText}", 16, Ui.Faded);
            }
            if (status == Relationship.Confidant)
            {
                Write(state.Memory == contact.Preference
                    ? "Confidence · Aligned with their terms."
                    : "Confidence · Unresolved — reconcile before courtship.", 16, state.Memory == contact.Preference ? Ui.Green : Ui.Red);
                if (!state.Favour)
                {
                    Write(contact.Favour, 18);
                    Write($"Cargo favour · {contact.FavourTons} t {Career.Rules.Data.Goods[contact.FavourGood].Name.ToLowerInvariant()} to {Career.PlaceName(contact.Correspondent)}.", 16, Ui.Faded);
                }
                if (!state.Gift)
                {
                    Write(Career.PartnerGiftHint(contact), 17);
                    if (contact.Preference == Confidence.Shared)
                        Write("They would also accept very fine jewelry. Ask travelling merchants in taverns about their next offer.", 16, Ui.Faded);
                }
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
                        : $"The reply is expected in {days:0} days ({Career.ReportDay(state.LetterDue):d MMM yyyy}) at {Career.PlaceName(state.LetterPort)}.", 18);
                }
                else
                {
                    Write(state.Helped ? contact.Answer : contact.Letter, 18);
                    if (status == Relationship.Courtship && Career.Day < state.CrisisStarts)
                    {
                        var until = Math.Max(0, Math.Ceiling(state.CrisisStarts - Career.Day));
                        Write($"The matter comes to a head in {until:0} days ({Career.ReportDay(state.CrisisStarts):d MMM yyyy}) at {Career.PlaceName(contact.Port)}.", 17, Ui.Faded);
                    }
                    if (status == Relationship.Crisis && !state.Helped)
                    {
                        Write(contact.Crisis, 18);
                        var deadline = state.CrisisStarts + OnTheAccount.Sim.Career.PartnerCrisisDays;
                        var days = Math.Max(0, Math.Ceiling(deadline - Career.Day));
                        Write(days == 0 ? "They have already made their own arrangements."
                            : $"Speak to them in {Career.PlaceName(contact.Port)} within {days:0} days (by {Career.ReportDay(deadline):d MMM yyyy}).", 17, Ui.Red);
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

        if (choices.Any(a => a.Key == "private"))
        {
            Write("Take your time. Your contact will remember the answer you give here.", 17, Ui.Faded);
            Choice("Practise your answer first\nTry both replies without making a decision or spending time.",
                () => Pile.Open(new ConfidencePracticeSheet(contact)));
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
        if (Career.CanRehearseWith(contact))
        {
            Choice("Practise an introduction together\nOptional untimed in-career rehearsal with this contact · finishing takes six hours.",
                () => Pile.Open(new SocialPracticeSheet(Stage, contact)));
            Choice("Practise reception steps (timed)\nOptional 3/4 or 4/4 rhythm practice with visual cues and fair scoring. Six hours; never changes relationship.",
                () => Pile.Open(new DancePracticeSheet(Stage, contact)));
        }
        if (status == Relationship.Married && Career.WeddingCeremony is { } wedding && wedding.PartnerId == contact.Id)
            Choice("Replay wedding ceremony\nRevisit your vows and officiant’s blessing",
                () => Pile.Open(new WeddingCeremonySheet(Stage, wedding, replay: true)));
        if (Career.Ceremonies.LastOrDefault(c => c.Kind == CeremonyKind.Rescue && c.PartnerId == contact.Id) is { } rescueCeremony)
            Choice("Replay hostage rescue reunion",
                () => Pile.Open(new CeremonySheet(Stage, rescueCeremony, replay: true)));
        Choice("Other contacts", () => Show(null));
    }

    private void Rescue(bool payTheWatch)
    {
        var rescue = Career.RescueAshore(payTheWatch);
        if (rescue.Done)
        {
            Stage.SaveNow();
            if (Career.LatestCeremony is { Kind: CeremonyKind.Rescue } ceremony)
            {
                Career.AcknowledgeCeremony();
                RefreshPage();
                Pile.Open(new CeremonySheet(Stage, ceremony));
                return;
            }
        }
        Say(rescue, "stamp");
    }

    private void Act(PartnerProfile profile, string key)
    {
        confirm = null;
        Stage.Learn("shore-courtship");
        var reply = Career.ChoosePartner(profile, key);
        if (reply.Done && key == "marry" && Career.LatestCeremony is { Kind: CeremonyKind.Wedding } wedding)
        {
            Career.AcknowledgeCeremony();
            Stage.SaveNow();
            RefreshPage();
            Pile.Open(new WeddingCeremonySheet(Stage, wedding));
            return;
        }
        var cue = key switch
        {
            "private" or "public" or "invitation" or "court" => "tavern_offer",
            "leave" or "betray" or "dispute-leave" => "tavern_decline",
            "gift" or "jewelry" or "commit" or "friend" or "help" or "reconcile" => "encounter_gain",
            "read" => "tavern_whisper",
            _ => "page",
        };
        Say(reply, cue, "tavern_decline");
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
