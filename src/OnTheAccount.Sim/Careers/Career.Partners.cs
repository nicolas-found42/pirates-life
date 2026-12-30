namespace OnTheAccount.Sim;

public sealed partial class Career
{
    public const int PartnerCrisisDays = 120;

    public IEnumerable<PartnerProfile> PartnersHere => Rules.Data.Partners.Where(contact => contact.Port == State.InPort);
    public IEnumerable<PartnerProfile> KnownPartners => Rules.Data.Partners.Where(profile => PartnerRecord(profile) is not null);
    public Partner? PartnerRecord(PartnerProfile profile) => State.Partners.Find(record => record.Id == profile.Id);
    public Relationship? PartnerStatus(PartnerProfile profile)
    {
        var record = PartnerRecord(profile);
        return record is { Relationship: Relationship.Courtship, LetterRead: true } && Day >= record.CrisisStarts
            ? Relationship.Crisis : record?.Relationship;
    }

    public double PartnerGiftCost(PartnerProfile contact) => Math.Ceiling(contact.GiftPrice * SpecialtyBonus(Specialty.Charm, .8));

    public string PartnerGiftHint(PartnerProfile contact)
    {
        var cost = PartnerGiftCost(contact);
        return $"A useful gift · {contact.Gift} ({cost:0} pesos){(cost < contact.GiftPrice ? " · Charm discount" : "")}";
    }

    private static bool Committed(Partner record) => record.Relationship is Relationship.Partners or Relationship.Married;

    private bool Trusted(PartnerProfile profile, Partner record) =>
        record.Memory == profile.Preference && record.Relationship is not (Relationship.Estranged or Relationship.Acquaintance) &&
        (!record.LetterRead || Day < record.CrisisStarts + PartnerCrisisDays || record.Helped || record.Relationship == Relationship.Friends);

    public string? TrustedPartnerName => PartnersHere.FirstOrDefault(p => PartnerRecord(p) is { } record && Trusted(p, record))?.Name;

    public string PartnerEpilogue
    {
        get
        {
            if (State.Partners.FirstOrDefault(Committed) is { } current)
            {
                var profile = Rules.Data.Partners.Single(p => p.Id == current.Id);
                return current.Relationship == Relationship.Married
                    ? $"You and {profile.Name} stayed married. {profile.Goal}"
                    : $"You and {profile.Name} kept your partnership. {profile.Goal}";
            }
            var departed = State.Partners.LastOrDefault(p => p.Relationship == Relationship.Estranged);
            return departed is null ? "" : $"You and {Rules.Data.Partners.Single(p => p.Id == departed.Id).Name} went your separate ways.";
        }
    }

    public IReadOnlyList<PartnerAction> PartnerChoices(PartnerProfile contact)
    {
        if (Retired || !Rules.Data.Partners.Contains(contact) || Scene is not null || Spoils is not null || World.Engagement is not null) return [];
        var here = State.InPort == contact.Port;
        var record = PartnerRecord(contact);
        if (record is null)
        {
            if (!here) return [];
            var introductionPort = State.Ports[contact.Port];
            var localReason = Town(contact.Port).Haven || Town(contact.Port).Independent ? "a local host"
                : RankOf(RulerOf(contact.Port)) is not null ? "your crown rank"
                : State.Missions.Any(m => (m.From == contact.Port || m.To == contact.Port) && m.State == Progress.Done) ? "a completed local contract"
                : introductionPort.Visits >= 2 ? "a previous visit"
                : null;
            var formal = introductionPort.Garrison >= 150;
            var hat = Tier(Gear.Hat);
            var shoes = Tier(Gear.Shoes);
            var courtesy = (formal ? 0 : 1) + shoes;
            var welcomeReason = localReason ?? (hat >= (formal ? 2 : 1) ? GearName(Gear.Hat, hat)
                : courtesy >= 2 ? GearName(Gear.Shoes, shoes) : null);
            var normal = "Ask a local contact to introduce you";
            var publicWelcome = $"Join the public welcome · {(formal ? "formal" : "ordinary")} dress · {courtesy} of 2 courtesy";
            return
            [
                new("meet", localReason is null ? normal : $"{normal} · {localReason}",
                    localReason is not null ? null : "Return, complete a local contract, or earn rank. You can also try the public welcome below."),
                new("public-meet", welcomeReason is null ? publicWelcome : $"{publicWelcome} · admitted through {welcomeReason}",
                    welcomeReason is not null ? null : "Wear suitable headwear or finer shoes, hold local rank, keep a contract here, or return on another visit."),
            ];
        }
        if (record.Relationship == Relationship.Estranged) return [];
        if (IsPartnerKidnapped(contact)) return [];

        var actions = new List<PartnerAction>();
        var status = PartnerStatus(contact);
        if (status == Relationship.Acquaintance && here)
        {
            actions.Add(new("private", contact.KeepLabel));
            actions.Add(new("public", contact.ShareLabel));
        }
        if (status == Relationship.Confidant)
        {
            if (State.InPort == contact.Correspondent && !record.Favour)
                actions.Add(new("favour", contact.Favour, Company.Cargo[contact.FavourGood] >= contact.FavourTons ? null : "Bring the cargo before you offer it."));
            if (here && !record.Gift)
            {
                actions.Add(new("gift", $"Give {contact.Gift.ToLowerInvariant()} · {PartnerGiftCost(contact):0} pesos",
                    Purse >= PartnerGiftCost(contact) ? null : "You do not have enough money."));
                var jewelry = Tier(Gear.Jewelry);
                if (jewelry > 0)
                {
                    var word = jewelry == 2 ? $" · Word {State.Renown.Word:0.#} → {WordAfter(2):0.#}" : "";
                    actions.Add(new("jewelry",
                        $"Offer your {GearName(Gear.Jewelry, jewelry).ToLowerInvariant()} · leaves your chest · gift fulfilled{word}",
                        contact.Preference == Confidence.Shared && jewelry == 1
                            ? "This contact asks for very fine jewelry or their own gift listed above." : null));
                }
            }
            if (here && record.Memory != contact.Preference)
                actions.Add(new("reconcile", "Listen and agree to handle the matter on their terms"));
            if (here && record.Memory == contact.Preference && record.Favour && record.Gift)
                actions.Add(new("court", "Ask if they would like to court", CourtInvitationRefusal(contact, record)));
            if (here && NeedsWorkInvitation(contact) && record.Memory == contact.Preference && record.Favour &&
                !HasInvitationRank(contact) && !record.WorkInvitation)
                actions.Add(new("invitation", "Arrange a private meeting through a work contact · 1 day"));
        }
        if (status == Relationship.Courtship && State.InPort == contact.Correspondent && record.LetterPort is null)
            actions.Add(new("write", $"Post a letter to {contact.Name}"));
        if (State.InPort is { } port && port == record.LetterPort && !record.LetterRead)
            actions.Add(new("read", $"Ask for {contact.Name}'s reply", Day < record.LetterDue ? $"Expected in {Math.Ceiling(record.LetterDue - Day)} days." : null));

        if (status == Relationship.Crisis && here)
        {
            if (record.Helped)
            {
                var unavailable = State.Partners.Any(Committed) ? "They want you to settle your existing commitment first." : null;
                actions.Add(new("commit", "Ask to become partners", unavailable));
                actions.Add(new("marry", "Ask to marry", unavailable ?? MarriageRefusal()));
            }
            else
            {
                var rescued = State.RescuedPartners.Contains(contact.Id);
                var blocked = Day >= record.CrisisStarts + PartnerCrisisDays ? "The chance to help has passed."
                    : !rescued && Purse < contact.HelpPrice ? "You do not have enough money." : null;
                actions.Add(new("help", rescued ? $"Stand by {contact.Name} after the rescue · free" : $"{contact.Help} · {contact.HelpPrice} pesos", blocked));
            }
            actions.Add(new("friend", Day >= record.CrisisStarts + PartnerCrisisDays && !record.Helped
                ? "Hear what they decided and part as friends" : "Tell them you can stay only as a friend"));
        }
        if (status == Relationship.Partners && here) actions.Add(new("marry", "Ask to marry", MarriageRefusal()));
        if (here && Trusted(contact, record))
        {
            var waiting = Day < record.NextHelp ? $"Ask again in {Math.Ceiling(record.NextHelp - Day)} days." : null;
            actions.Add(new("news", $"Ask what has reached them from {PlaceName(contact.Correspondent)}", waiting));
            if (record.LetterRead && !record.DisputeHeard && Day >= record.CrisisStarts)
            {
                actions.Add(new("dispute-face", "Challenge their rival in front of the harbour clerk"));
                actions.Add(new("dispute-negotiate", "Negotiate compensation · 90 pesos", Purse < 90 ? "The clerk needs the full amount." : null));
                actions.Add(new("dispute-leave", "Let them settle the dispute themselves"));
            }
            if (Committed(record) && !record.ExpeditionLeadGiven && NextLostCityForInformant($"contact:{contact.Id}") is not null)
                actions.Add(new("expedition-lead", "Ask about a ruin chart in their correspondence"));
            if (Committed(record) && State.Ports[contact.Correspondent].Heat > 0)
                actions.Add(new("mediation", $"Ask them to speak for you in {PlaceName(contact.Correspondent)}",
                    Hostile(RulerOf(contact.Correspondent)) ? "The crown's orders are stronger than a personal recommendation." : waiting));
        }
        if (here && WasPartnerRescued(contact) && !State.PartnerReunions.Contains(contact.Id))
            actions.Add(new("reunion", $"Meet {contact.Name} and hear what they learned during the rescue"));
        if (here && Committed(record))
        {
            actions.Add(new("leave", "Tell them you are leaving for good"));
            actions.Add(new("betray", "Sell their confidence to an agent · gain 250 pesos\nThey will withdraw their help and warn the authorities."));
        }

        return actions;
    }

    private string? MarriageRefusal() => State.MarriedOnce is null ? null : "You have already married in this career.";

    public Reply ChoosePartner(PartnerProfile contact, string key)
    {
        var choice = PartnerChoices(contact).FirstOrDefault(item => item.Key == key);
        if (choice is null) return Reply.No("That choice is unavailable here.");
        if (choice.Closed is { } why) return Reply.No(why);

        if (key is "meet" or "public-meet")
        {
            State.Partners.Add(new Partner { Id = contact.Id, Relationship = Relationship.Acquaintance, LastGovernor = State.Ports[contact.Port].Governor });
            return RememberPartner(contact, key == "public-meet"
                ? $"The steward makes the introduction at the public welcome. {contact.Goal}"
                : contact.Goal);
        }

        var record = PartnerRecord(contact)!;
        switch (key)
        {
            case "private":
            case "public":
                record.Memory = key == "private" ? Confidence.Kept : Confidence.Shared;
                record.Relationship = Relationship.Confidant;
                return RememberPartner(contact, record.Memory == contact.Preference
                    ? "They are glad to have found someone who understands what is at stake."
                    : "They disagree with your advice. They will remember what you suggested.");
            case "reconcile":
                record.Memory = contact.Preference;
                return RememberPartner(contact, "They accept your change of heart. This time you let them choose how to proceed.");
            case "favour":
                Company.Cargo[contact.FavourGood] -= contact.FavourTons;
                Gone(contact.FavourGood, contact.FavourTons);
                record.Favour = true;
                GiveWord(2, $"You delivered what you promised {contact.Name}");
                return RememberPartner(contact, "The delivery was accepted. Their correspondent will tell them what you brought.");
            case "gift":
                Spend(PartnerGiftCost(contact));
                record.Gift = true;
                return RememberPartner(contact, $"{contact.Gift} will go to work straight away.");
            case "jewelry":
                var jewelry = Tier(Gear.Jewelry);
                var keepsake = GearName(Gear.Jewelry, jewelry);
                State.Equipment.Remove(Gear.Jewelry);
                record.Gift = true;
                if (jewelry == 2) GiveWord(2, $"You gave {contact.Name} a fine keepsake");
                return RememberPartner(contact, $"They accept your {keepsake.ToLowerInvariant()} and promise to keep it safe.");
            case "invitation":
                record.WorkInvitation = true;
                Pass(1);
                return RememberPartner(contact, "Their correspondent arranges a private meeting. They decide what to do with it.");
            case "dispute-face":
            case "dispute-negotiate":
            case "dispute-leave":
                return ResolvePartnerDispute(contact, record, key);
            case "expedition-lead":
                record.ExpeditionLeadGiven = true;
                return GrantLostCityPiece($"contact:{contact.Id}", $"{contact.Name}’s correspondence", mission: true, gift: true);
            case "court":
                record.Relationship = Relationship.Courtship;
                var reward = contact.RewardGear is { } gear ? GrantGear(gear) : "";
                var invitation = $"They would like that. Next time you are in {PlaceName(contact.Correspondent)}, write to them from there.";
                return RememberPartner(contact, string.IsNullOrEmpty(reward) ? invitation : $"{invitation} {reward}");
            case "write":
                record.LetterPort = State.InPort;
                var distance = (Rules.Chart.Aim(contact.Port) - Rules.Chart.Aim(contact.Correspondent)).Length;
                record.LetterDue = Day + Math.Clamp(4 + 2 * distance / 140, 6, 85);
                return RememberPartner(contact, "The packet has your letter. The reply will be held here.");
            case "read":
                record.LetterRead = true;
                record.CrisisStarts = Day + 7;
                return RememberPartner(contact, contact.Letter);
            case "help":
                if (!State.RescuedPartners.Contains(contact.Id)) Spend(contact.HelpPrice);
                record.Helped = true;
                GiveWord(3, $"You stood by {contact.Name}");
                return RememberPartner(contact, contact.Answer);
            case "commit":
            case "marry":
                record.Relationship = key == "marry" ? Relationship.Married : Relationship.Partners;
                if (key == "marry")
                {
                    State.MarriedOnce = contact.Id;
                    RecordWeddingCeremony(contact);
                }
                return RememberPartner(contact, key == "marry"
                    ? "They say yes. You agree what can be shared and what each of you will keep doing for yourselves."
                    : "They say yes. You each have work to do, and a place to come back to.");
            case "friend":
                record.Relationship = Relationship.Friends;
                return RememberPartner(contact, record.Helped
                    ? "They will always be glad to see you in port."
                    : "They make their own arrangements. You may visit as a friend.");
            case "news":
                record.NextHelp = Day + 21;
                Keep(State.Notebook, WriteReport(contact.Correspondent, contact.Name));
                return RememberPartner(contact, $"You enter their news of {PlaceName(contact.Correspondent)} in the chart.");
            case "reunion":
                return ReuniteAfterRescue(contact, record);
            case "mediation":
                record.NextHelp = Day + 50;
                var port = State.Ports[contact.Correspondent];
                port.Heat = Math.Max(0, port.Heat - 45);
                return RememberPartner(contact, $"Their letter persuades the watch at {PlaceName(contact.Correspondent)} to ease its scrutiny.");
            case "leave":
                record.Relationship = Relationship.Estranged;
                return RememberPartner(contact, "They will go on with their work, and ask you to let them go.");
            case "betray":
                record.Relationship = Relationship.Estranged;
                record.Betrayed = true;
                Company.Fortune += 250;
                GiveWord(-11, $"You sold {contact.Name}'s private papers");
                State.Ports[contact.Correspondent].Heat += 45;
                return RememberPartner(contact, $"They have told their contacts in {PlaceName(contact.Correspondent)} what you did. The watch will look for you there.");
            default:
                throw new InvalidOperationException("Unknown relationship choice.");
        }
    }

    private Reply RememberPartner(PartnerProfile contact, string spoken)
    {
        Note(LogKind.Name, $"{contact.Name}. {spoken}");
        return Reply.Yes(spoken);
    }

    private void HearPartnerWarnings(string port)
    {
        foreach (var contact in KnownPartners)
        {
            var record = PartnerRecord(contact)!;
            if (contact.Port != port) continue;
            var governor = State.Ports[port].Governor;
            if (record.LastGovernor is { } previous && previous != governor)
                Note(LogKind.Name, $"{governor} replaced {previous} at {PlaceName(port)}. {contact.Name} still works here as {contact.Work.ToLowerInvariant()} and remembers your dealings.");
            record.LastGovernor = governor;
            if (!Trusted(contact, record)) continue;
            var news = Refusal(contact.Correspondent);
            if (news is null && !Blockaded(contact.Correspondent)) continue;
            Note(LogKind.Port, $"{contact.Name} warns you about {PlaceName(contact.Correspondent)}. {news ?? "The harbour is under blockade."}");
        }
    }

    private void ValidatePartners()
    {
        var people = new HashSet<string>();
        foreach (var record in State.Partners)
        {
            var profile = Rules.Data.Partners.FirstOrDefault(p => p.Id == record.Id);
            if (profile is null || !people.Add(record.Id) || !Enum.IsDefined(record.Relationship) || record.Relationship == Relationship.Crisis ||
                (record.Relationship == Relationship.Acquaintance) != (record.Memory is null) ||
                record.Memory is { } memory && !Enum.IsDefined(memory) ||
                record.Relationship == Relationship.Acquaintance && (record.Favour || record.Gift || record.LetterPort is not null) ||
                record.Relationship is Relationship.Courtship or Relationship.Friends or Relationship.Partners or Relationship.Married or Relationship.Estranged
                    && (record.Memory != profile.Preference || !record.Favour || !record.Gift) ||
                record.LetterPort is not null && record.Relationship == Relationship.Confidant ||
                !record.LetterRead && record.CrisisStarts != 0 ||
                record.LetterPort is null && record.LetterDue != 0 ||
                record.LetterPort is { } address && address != profile.Correspondent ||
                record.LetterRead && (record.LetterPort is null || record.CrisisStarts < record.LetterDue + 7 || record.CrisisStarts > Day + 7) ||
                record.Helped && (!record.LetterRead || Day < record.CrisisStarts) ||
                Committed(record) && !record.Helped ||
                record.Betrayed && (!record.Helped || record.Relationship != Relationship.Estranged) ||
                !double.IsFinite(record.NextHelp) || !double.IsFinite(record.LetterDue) || !double.IsFinite(record.CrisisStarts) ||
                record.NextHelp < 0 || record.LetterDue < 0 || record.CrisisStarts < 0 ||
                record.LastRehearsal is { } rehearsal && (string.IsNullOrWhiteSpace(rehearsal.Mode) ||
                    rehearsal.Score < 0 || rehearsal.MaxScore < 1 || !Enum.IsDefined(rehearsal.Grade) ||
                    !double.IsFinite(rehearsal.Day) || rehearsal.Day < 0 || rehearsal.Day > Day))
                throw new InvalidDataException("The records of your shore contacts are inconsistent.");
        }
        if (State.Partners.Count(Committed) > 1 ||
            State.MarriedOnce is { } spouse && !State.Partners.Any(record => record.Id == spouse &&
                record.Helped && record.Relationship is Relationship.Married or Relationship.Estranged) ||
            State.Partners.Any(record => record.Relationship == Relationship.Married && record.Id != State.MarriedOnce))
            throw new InvalidDataException("The shore partnerships are inconsistent.");
    }
}
