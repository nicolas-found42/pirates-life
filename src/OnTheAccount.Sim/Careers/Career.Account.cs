namespace OnTheAccount.Sim;

/// <summary>What the captain knows, and which doors the evidence opens at this anchorage.</summary>
public sealed partial class Career
{
    private VoyageAccount Book => State.Account;
    private static readonly Subscriber[] Signatories = Enum.GetValues<Subscriber>();
    private string? AccountPort => State.InPort ?? CoverPort;
    private bool AccountQuiet => !Retired && Scene is null && Spoils is null && World.Engagement is null && struck.Count == 0 &&
        ArrestAshore is null && Player.Fate == Fate.Afloat;

    public bool Investigating => Book.Hunts.Count != 0;
    public int AccountPages => Book.Hunts.Values.Count(h => h.Verdict.HasValue);
    public string SubscriberName(Subscriber id) => id == Subscriber.Signature && !Book.Identified
        ? "The unreadable signature" : Rules.Data.Subscribers[id].Name;

    public Reply OpenAccount()
    {
        if (Investigating) return Reply.No("You already have the list.");
        if (!AccountQuiet || AccountPort is null || UnderCover && !CanVisitUnderCover(Giver.Tavern))
            return Reply.No("Ask in a tavern about the Good Intent.");
        foreach (var id in Signatories) Book.Hunts.Add(id, new());
        return AccountNews("A survivor of the Good Intent gave you the names of four Subscribers. The ink has run on the fifth.");
    }

    public string? AccountDestination(Subscriber id)
    {
        if (!Book.Hunts.TryGetValue(id, out var hunt) || hunt.Verdict is not null || hunt.Attempts >= 2 ||
            id == Subscriber.Signature && !Book.Identified) return null;
        var profile = Rules.Data.Subscribers[id];
        if (!hunt.Witness) return AccessibleAccountPort(profile.Source);
        var port = Book.Fled != id ? profile.Harbour : id switch
        {
            Subscriber.Insurer => "barbados",
            Subscriber.Banker => "eustatius",
            Subscriber.Paymaster => "guadeloupe",
            _ => "keys",
        };
        if (id == Subscriber.Insurer && hunt.Attempts > 0)
            return WherePellowWaits(PellowBasePort());
        if (id != Subscriber.Paymaster) return AccessibleAccountPort(port);
        port = AccessibleAccountPort(port);
        if (PayShip is { } ship) return IsPort(ship.To) ? ship.To : ship.From;
        return RulerOf(port) == Nation.France ? port : Capital(Nation.France);
    }

    public string AccountLead(Subscriber id)
    {
        if (!Book.Hunts.TryGetValue(id, out var hunt)) return "Seek the list of Subscribers in a tavern.";
        if (hunt.Verdict is { } decision) return decision switch
        {
            SubscriberVerdict.Expose => "Exposed in print. A witness will stand for the crew.",
            SubscriberVerdict.Blackmail => "Blackmailed. You hold the agents’ names.",
            _ => "Dead by your hand. You kept the signed page.",
        };
        if (hunt.Attempts >= 2) return "Escaped twice. This page is lost for good.";
        if (id == Subscriber.Signature && !Book.Identified)
            return AccountPages == 4 ? "Compare the four pages. Whose hand signed the fifth?" : "The four other pages may identify the last hand.";
        var place = PlaceName(AccountDestination(id)!);
        if (!hunt.Witness) return $"Question the witness at {place}.";
        var moved = hunt.WhereaboutsBought && id == Subscriber.Insurer
            ? $"The itinerary lists {string.Join(", ", PellowRoute(PellowBasePort()).Select(PlaceName))}. Allow 15 days between moves after a missed confrontation. "
            : Book.Fled == id ? "Fled after another Subscriber fell. " : "";
        return moved + (id switch
        {
            Subscriber.Insurer => hunt.Ready ? $"Serve the writ at {place}. If you miss the writ, ask for fresh whereabouts in port." : $"Challenge the policy in the counting house at {place}.",
            Subscriber.Silver => $"Silence the battery at {place}, then return to these papers at the anchorage.",
            Subscriber.Paymaster when PayShip is { } ship => $"Make the {ship.Name} strike on the way from {PlaceName(ship.From)} to {PlaceName(ship.To)}. A sinking loses the trail.",
            Subscriber.Paymaster => $"Ask for the pay ship at {place} or any French anchorage.",
            Subscriber.Banker => hunt.Ready ? $"Enter through the unguarded door in {place}." : $"Learn the watch at the counting house in {place}.",
            _ => $"Call your old captain by name in {place}.",
        });
    }

    /// <summary>The same checks drive the menu and validate the command when the player commits.</summary>
    public IReadOnlyList<SceneChoice> AccountChoices(Subscriber id)
    {
        if (!AccountQuiet || !Book.Hunts.TryGetValue(id, out var hunt) || hunt.Attempts >= 2 || hunt.Verdict.HasValue) return [];
        if (id == Subscriber.Signature && !Book.Identified)
            return AccountPages < 4 ? [] :
            [
                new("tailor", "The tailor", "Only the tailor knew the measure of the glove."),
                new("captain", "My captain", "The master drew the pay. He knew the signal and wore that glove."),
                new("hangman", "The hangman", "He could have arranged the whole escape."),
            ];

        var target = AccountDestination(id)!;
        var at = AccountPort == target;
        var go = $"Put in at {PlaceName(target)}.";
        if (!hunt.Witness)
            return [new("witness", "Question the witness", "Learn what the Subscriber fears.",
                Closed: !at ? go : UnderCover && !CanVisitUnderCover(Giver.Tavern) ? "A merchant or fisherman can reach the tavern." : null)];


        var actions = new List<SceneChoice>();
        var contacts = State.InPort is not null || CanVisitContactsUnderCover;
        if (!hunt.Proof)
        {
            var price = ProofPrice;
            if (Book.Offer == id)
                actions.Add(new("offer", "Take the offered deposition", "Their agent supplies sworn proof for silence. Break your word to pursue the hunt. Lose 8 Word.",
                    Closed: contacts ? null : "Speak to a contact ashore."));
            actions.Add(new("proof", price == 0 ? "Ask your contact to vouch for the witness" : $"Obtain sworn proof · {price} pesos",
                "A strong opening is certain. In a rematch follow it with an even move to win outright.",
                Closed: !contacts ? "Ask a contact in any open port or enter as a fisherman." : Purse < price ? "You cannot pay the scrivener." : null));
        }

        if (id is Subscriber.Insurer or Subscriber.Banker && !hunt.WitnessSafeguarded)
        {
            var witnessPort = Rules.Data.Subscribers[id].Source;
            actions.Add(new("safeguard", id == Subscriber.Insurer ? "Take the clerk’s signed copy to safety" : "Help the lookout leave the quay",
                id == Subscriber.Insurer ? "One day to have a duplicate entered in safe keeping." : "Escort the lookout to the old quay. One day.",
                Closed: State.InPort == witnessPort ? null : $"Meet the witness again at {PlaceName(witnessPort)}."));
        }
        if (id == Subscriber.Insurer && hunt.Attempts > 0 && contacts && !hunt.WhereaboutsBought)
            actions.Add(new("whereabouts", "Buy the agent’s itinerary · 120 pesos", "The posted departures give a fresh trail. You can still check the landings and follow the journal for free.",
                Closed: Purse < 120 ? "You do not have 120 pesos to spend." : null));

        string? blocked = !at ? go : null;
        switch (id)
        {
            case Subscriber.Insurer:
                if (UnderCover && !CanVisitUnderCover(Giver.Merchant)) blocked = "Enter as a merchant to visit the counting house.";
                if (!hunt.Ready)
                {
                    actions.Add(new("policy", "Present the policy", "It says the ship never sailed.", Closed: blocked));
                    actions.Add(new("receipt", "Present the signed receipt", "Pay for the homeward voyage, in the clerk’s own hand.", Closed: blocked));
                    return actions;
                }
                break;
            case Subscriber.Silver:
                blocked = (AccountPort ?? Offing) != target ? $"Reach the anchorage at {PlaceName(target)}." :
                    State.Ports[target].Fort > 0 ? "The guns still cover the magazine. Survey the harbour to attack." :
                    UnderCover && !CanVisitUnderCover(Giver.Governor) ? "Only an envoy can pass the sentries." : null;
                break;
            case Subscriber.Paymaster:
                if (PayShip is null)
                {
                    var port = AccountPort ?? Offing;
                    actions.Add(new("dispatch", "Find the next pay ship", "She sails at once. Get alongside and take her intact.",
                        Closed: port is null ? "Reach a French anchorage." : UnderCover && !CanVisitUnderCover(Giver.Governor)
                            ? "Ask the governor as an envoy, or hail the pilot from sea." : CannotDispatchPayShip(port)));
                }
                return actions;
            case Subscriber.Banker:
                if (!contacts) blocked = "Ask a local contact or enter as a fisherman.";
                if (!hunt.Ready)
                {
                    actions.Add(new("watch", "Watch the lamps for two days", "Find the interval when the lookout is away.", Closed: blocked));
                    actions.Add(new("introduce", "Have a contact distract the lookout", "A confidant here or a successful fugitive hunt can get you straight in.",
                        Closed: blocked ?? (TrustedPartnerName is not null || HasCaughtFugitive ? null : "You need someone who knows the watch.")));
                    return actions;
                }
                break;
        }

        if (id == Subscriber.Signature && Book.FinalApproach is null)
        {
            actions.Add(new("front", "Wait for the gate watch to change", "Costs two days and no pesos. You keep your purse and stores.", Closed: blocked));
            actions.Add(new("landing", "Buy a boatman’s passage past the guard · 120 pesos", "Costs half a day and 120 pesos. You approach through the service landing.",
                Closed: blocked ?? (Purse < 120 ? "The boatman insists on payment up front." : null)));
        }

        actions.Add(new("confront", $"Confront {SubscriberName(id)}", hunt.Attempts == 0
            ? "Win two exchanges to take the page. You can face them twice."
            : "Last chance. If they escape you will never recover this page.",
            Closed: blocked ?? (id == Subscriber.Signature && Book.FinalApproach is null ? "Choose how to get past the defenders first." : null)));
        return actions;
    }

    private int ProofPrice => TrustedPartnerName is not null ? 0 : HasCaughtFugitive ? 90 : 180;

    public Reply Pursue(Subscriber id, string key)
    {
        var choice = AccountChoices(id).FirstOrDefault(c => c.Key == key);
        if (choice is null) return Reply.No("That lead is not open.");
        if (choice.Closed is { } reason) return Reply.No(reason);
        var hunt = Book.Hunts[id];
        switch (key)
        {
            case "captain":
                Book.Identified = true;
                return AccountNews($"The fifth Subscriber is {SubscriberName(id)}, the captain you thought hanged with the crew.");
            case "tailor": return Reply.No("The tailor cut the cloth. Who wore it, gave the signal and drew the master’s pay?");
            case "hangman": return Reply.No("The hangman could open the door. He could not give the ship’s private signal.");
            case "witness":
                hunt.Witness = true;
                return AccountNews($"{SubscriberName(id)} · {Rules.Data.Subscribers[id].Testimony}");
            case "proof":
                Spend(ProofPrice);
                hunt.Proof = true;
                if (Book.Offer == id) Book.Offer = null;
                return AccountNews($"A sworn statement backs your first strong move against {SubscriberName(id)}.");
            case "offer":
                Book.Offer = null;
                Book.TookOffer = true;
                hunt.Proof = true;
                GiveWord(-8, "You used a confidential deposition against its author");
                return AccountNews($"You took the agent’s statement. {SubscriberName(id)} expects silence.");
            case "policy": return Reply.No("Pellow’s agent agrees. A policy is no proof the ship sailed. What did the clerk sign?");
            case "receipt":
                hunt.Ready = true;
                return AccountNews("The clerk recognises the receipt. Pellow must answer in person.");
            case "watch":
            case "introduce":
                if (key == "watch") Pass(2);
                hunt.Ready = true;
                return AccountNews("The lamp is dark. The side door of the counting house is unguarded.");
            case "dispatch": return DispatchPayShip((AccountPort ?? Offing)!);
            case "safeguard":
                hunt.WitnessSafeguarded = true;
                Pass(1);
                return AccountNews(WitnessOutcome(id));
            case "whereabouts":
                Spend(120);
                hunt.WhereaboutsBought = true;
                return AccountNews($"The agent’s last entry names {PlaceName(AccountDestination(id)!)}. Check the account papers for any later move.");
            case "front":
            case "landing":
                if (key == "landing") Spend(120);
                Book.FinalApproach = key;
                Pass(key == "front" ? 2 : .5);
                return AccountNews(key == "front" ? "The new watch takes your writ inside. You are clear to enter the refuge."
                    : "The boatman leaves you just beneath the service gate. You are clear to enter the refuge.");
            case "confront":
                if (UnderCover) LeaveCover();
                BeginSubscriberFaceOff(id);
                return Reply.Yes($"You face {SubscriberName(id)}.");
            default: throw new InvalidOperationException("Unknown lead.");
        }
    }

    private string WherePellowWaits(string harbour)
    {
        var route = PellowRoute(harbour);
        return route.Length == 0 ? harbour : route[(int)(Day / 15) % route.Length];
    }

    private string AccessibleAccountPort(string usual) => IsActivePort(usual) ? usual
        : ActivePorts.MinBy(open => (Rules.Chart.Aim(open) - Rules.Chart.Aim(usual)).Length) ?? usual;

    public IEnumerable<string> SignatureRefugeEvidence()
    {
        var refuge = AccessibleAccountPort(Rules.Data.Subscribers[Subscriber.Signature].Harbour);
        if (Book.Hunts.GetValueOrDefault(Subscriber.Insurer)?.Verdict is not null)
            yield return $"The return receipt identifies the former master as the passenger. The underwriter carried his passage as far as {PlaceName(refuge)}.";
        if (Book.Hunts.GetValueOrDefault(Subscriber.Banker)?.Verdict is not null)
            yield return $"The pension's remittance names a holding house in {PlaceName(refuge)}. The agent sends it by boat to the service landing.";
    }

    private string PellowBasePort() => AccessibleAccountPort(
        Book.Fled == Subscriber.Insurer ? "barbados" : Rules.Data.Subscribers[Subscriber.Insurer].Harbour);

    private string[] PellowRoute(string harbour) => new[] { harbour, "antigua", "barbados" }.Distinct().Where(IsActivePort).ToArray();
    public IEnumerable<string> AccountWitnessOutcomes => Book.Hunts
        .Where(x => x.Value.WitnessSafeguarded).Select(x => WitnessOutcome(x.Key));

    public IEnumerable<string> AccountUnresolvedWitnessOutcomes
    {
        get
        {
            if (!Investigating) yield break;
            foreach (var id in new[] { Subscriber.Insurer, Subscriber.Banker })
            {
                if (!Book.Hunts.TryGetValue(id, out var hunt) || hunt.WitnessSafeguarded) continue;
                yield return id == Subscriber.Insurer
                    ? hunt.Witness
                        ? "Mara Bell, the insurer’s clerk, was left without safe keeping for her signed copy of the receipt."
                        : $"The insurer’s witness at {PlaceName(AccessibleAccountPort(Rules.Data.Subscribers[id].Source))} was never questioned or brought to safe keeping."
                    : hunt.Witness
                        ? "The counting-house lookout was left on the quay without safe passage back to his family."
                        : $"The counting-house lookout at {PlaceName(AccessibleAccountPort(Rules.Data.Subscribers[id].Source))} was never questioned or helped off the quay.";
            }
        }
    }

    public string? AccountDossierSummary => !Investigating ? null
        : "Good Intent dossiers: " + string.Join(", ", Signatories.Select(id =>
            $"{SubscriberName(id)} ({DossierOutcomeLabel(Book.Hunts[id])})")) + ".";

    private static string DossierOutcomeLabel(SubscriberHunt hunt) => hunt.Verdict switch
    {
        SubscriberVerdict.Expose => "exposed",
        SubscriberVerdict.Blackmail => "blackmailed",
        SubscriberVerdict.Settle => "settled",
        _ when hunt.Attempts >= 2 => "escaped twice — case closed",
        _ => "unfinished",
    };

    private static string WitnessOutcome(Subscriber id) => id == Subscriber.Insurer
        ? "Mara Bell, the clerk who copied the return receipt, went into safe keeping with her signed copy."
        : "The counting-house lookout went back to his family before the agents learned he had helped you.";

    private Reply AccountNews(string text)
    {
        Note(LogKind.Name, text);
        return Reply.Yes(text);
    }
}
