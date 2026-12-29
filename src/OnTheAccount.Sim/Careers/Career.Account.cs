namespace OnTheAccount.Sim;

/// <summary>What the captain knows, and which doors the evidence opens at this anchorage.</summary>
public sealed partial class Career
{
    private VoyageAccount Book => State.Account;
    private static readonly Subscriber[] Signatories = Enum.GetValues<Subscriber>();
    private string? AccountPort => State.InPort ?? CoverPort;
    private bool AccountQuiet => Scene is null && Spoils is null && World.Engagement is null && struck.Count == 0 &&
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
        if (!hunt.Witness) return profile.Source;
        var port = Book.Fled != id ? profile.Harbour : id switch
        {
            Subscriber.Insurer => "barbados",
            Subscriber.Banker => "eustatius",
            Subscriber.Paymaster => "guadeloupe",
            _ => "keys",
        };
        if (id != Subscriber.Paymaster) return port;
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
        var moved = Book.Fled == id ? "Fled after another Subscriber fell. " : "";
        return moved + (id switch
        {
            Subscriber.Insurer => hunt.Ready ? $"Serve the writ at {place}." : $"Challenge the policy in the counting house at {place}.",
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

        actions.Add(new("confront", $"Confront {SubscriberName(id)}", hunt.Attempts == 0
            ? "Win two exchanges to take the page. You can face them twice."
            : "Last chance. If they escape you will never recover this page.", Closed: blocked));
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
            case "confront":
                if (UnderCover) LeaveCover();
                BeginSubscriberFaceOff(id);
                return Reply.Yes($"You face {SubscriberName(id)}.");
            default: throw new InvalidOperationException("Unknown lead.");
        }
    }

    private Reply AccountNews(string text)
    {
        Note(LogKind.Name, text);
        return Reply.Yes(text);
    }
}
