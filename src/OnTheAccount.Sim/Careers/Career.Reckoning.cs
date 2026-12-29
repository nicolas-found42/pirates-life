namespace OnTheAccount.Sim;

public sealed partial class Career
{
    private Subscriber? facingSubscriber;
    public Subscriber? FacingSubscriber => facingSubscriber;

    private bool FacePaymaster(Ship ship)
    {
        if (VesselOf(ship) is not { } vessel) return false;
        if (ReturningCharter(vessel))
        {
            LetRivalSail(ship, vessel);
            return true;
        }
        if (vessel != PayShip ||
            Book.Hunts.GetValueOrDefault(Subscriber.Paymaster) is not { Witness: true, Attempts: < 2, Verdict: null }) return false;
        // The crew surrender their pass to the pay cabin, not a repeatable ship prize.
        ReleaseSubscriberShip(vessel);
        LetRivalSail(ship, vessel);
        if (ReturningCharter(vessel))
        {
            var captain = World.Captains.First(c => c.Ship == ship);
            captain.SafeConduct = true;
            captain.Behaviour = Behaviour.Trader;
            if (ship.Sails < .3) ship.Fit(sails: .3);
            Note(LogKind.Battle, $"The {vessel.Name} leaves under safe conduct. You have the paymaster’s cabin.");
        }
        BeginSubscriberFaceOff(Subscriber.Paymaster);
        return true;
    }

    private void BeginSubscriberFaceOff(Subscriber id)
    {
        var hunt = Book.Hunts[id];
        hunt.Attempts++;
        facingSubscriber = id;
        var advantage = (State.Renown.Word - 50) / 650 - (WoundDays > 0 ? .1 : 0);
        Scene = new FaceOff(new(SubscriberName(id), Rules.Data.Subscribers[id].Temperament, true, advantage,
            hunt.LastMove, hunt.Repetitions, Subscriber: true, Proof: hunt.Proof, LastChance: hunt.Attempts == 2,
            BluffBonus: HasSpecialty(Specialty.Cunning) ? .10 : 0, DifficultyPressure: DifficultyPressure,
            SwordTier: Tier(Gear.Sword), PistolTier: Tier(Gear.Pistol), ArmorTier: Tier(Gear.Armor), JacketTier: Tier(Gear.Jacket)), luck.NextULong());
    }

    private bool FinishSubscriberFaceOff(IScene scene)
    {
        if (facingSubscriber is not { } id || scene is not FaceOff { Result: { } fight }) return false;
        facingSubscriber = null;
        var hunt = Book.Hunts[id];
        var name = SubscriberName(id);
        (hunt.LastMove, hunt.Repetitions) = (fight.LastApproach, fight.Repetitions);
        if (fight.Wounded && WoundDays == 0) WoundCaptain($"facing {name}");
        if (fight.End == FaceOffEnd.Escape)
        {
            hunt.Ready = false;
            AccountNews($"{name} escaped. {(hunt.Attempts == 2 ? "The page is lost. Your career continues." : "One chance remains. Seek sworn proof before facing them again.")}");
            return true;
        }

        switch (fight.End)
        {
            case FaceOffEnd.Expose:
                hunt.Verdict = SubscriberVerdict.Expose;
                GiveWord(6, $"You exposed {name} in print");
                break;
            case FaceOffEnd.Blackmail:
                hunt.Verdict = SubscriberVerdict.Blackmail;
                Company.Fortune += 400;
                GiveWord(-6, $"You took 400 pesos from {name} for silence");
                break;
            case FaceOffEnd.Settle:
                hunt.Verdict = SubscriberVerdict.Settle;
                SpreadFear(12, $"You killed {name}");
                GiveWord(-8, "You settled the matter by force");
                break;
            default: throw new InvalidOperationException("Missing Subscriber verdict.");
        }

        if (Book.Offer == id) Book.Offer = null;
        AccountNews($"{name} · {AccountLead(id)} Page {AccountPages} of five.");
        ReactToVerdict();
        return true;
    }

    private void ReactToVerdict()
    {
        // In any order of play there is a mobile signatory left after the first two.
        var pending = Signatories.Where(id => Book.Hunts[id] is { Verdict: null, Attempts: < 2 }).ToArray();
        switch (AccountPages)
        {
            case 1:
                HireAccountHunter();
                break;
            case 2:
                var fugitive = pending.Where(id => id is Subscriber.Insurer or Subscriber.Banker ||
                    id == Subscriber.Paymaster && PayShip is null).Cast<Subscriber?>().FirstOrDefault();
                if (fugitive is not { } moved) break;
                Book.Fled = moved;
                Book.Hunts[moved].Ready = false;
                AccountNews($"{SubscriberName(moved)} has fled. {AccountLead(moved)}");
                break;
            case 3:
                var offer = pending.Where(id => id != Subscriber.Signature && !Book.Hunts[id].Proof).Cast<Subscriber?>().FirstOrDefault();
                if (offer is not { } sender) break;
                Book.Offer = sender;
                AccountNews($"{SubscriberName(sender)} offers a deposition for your silence. Hear the witness, then speak to a contact.");
                break;
            case 4:
                AccountNews("Four pages fit together. Compare them to identify the fifth hand.");
                break;
            case 5:
                AccountNews("You have the whole account. Choose what becomes of it in any open port.");
                break;
        }
    }

    private int VerdictCount(SubscriberVerdict verdict) => Book.Hunts.Values.Count(h => h.Verdict == verdict);
    public bool RoyalAmnesty => Date >= new DateOnly(1717, 9, 1);
    public int PetitionCost => RoyalAmnesty ? 0 : 250 * Math.Max(0, 3 - VerdictCount(SubscriberVerdict.Expose));
    public int NetworkProceeds => 1500 - 250 * Math.Max(0, 3 - VerdictCount(SubscriberVerdict.Blackmail));

    public string? CannotSettleAccount(AccountEnding end)
    {
        if (!Enum.IsDefined(end) || end == AccountEnding.Unfinished) return "Choose what to do with the account.";
        if (Book.Ending != AccountEnding.Unfinished) return "The matter is settled.";
        if (AccountPages != Signatories.Length) return "You need all five pages.";
        if (State.InPort is null || !AccountQuiet) return "Take the book to an open port.";
        if (end == AccountEnding.Pardon && Purse < PetitionCost) return $"The petition needs {PetitionCost} pesos. From September 1717 it is free.";
        return null;
    }

    public Reply SettleAccount(AccountEnding end)
    {
        if (CannotSettleAccount(end) is { } blocked) return Reply.No(blocked);
        Book.Ending = end;
        if (AccountHunter is { } hunter) ReleaseSubscriberShip(hunter);
        State.SubscriberHuntUntil = 0;
        switch (end)
        {
            case AccountEnding.Revenge:
                Hoist(new Ensign(Colours.Black));
                With(Nation.England).PardonUntil = 0;
                Lower(Nation.England, Math.Max(0, State.Standing[Nation.England] - Rules.Data.Standing.Hostile + 10),
                    "You burned the partners’ bonds and ruined every surviving Subscriber");
                SpreadFear(20, "You raised the black flag for the Good Intent");
                break;
            case AccountEnding.Blackmail:
                Company.Fortune += NetworkProceeds;
                Book.NextDividend = Day + 90;
                GiveWord(-15, "You took over the Subscribers’ protection racket");
                break;
            case AccountEnding.Pardon:
                Spend(PetitionCost);
                Hoist(new Ensign(Colours.Own));
                foreach (var nation in Crowns)
                    if (State.Standing[nation] < 0) Settle(nation, 0, "The courts accepted the Good Intent’s lawful commission");
                var service = With(Nation.England);
                service.PardonUntil = Math.Max(service.PardonUntil, Day + Rules.Data.Amends.PardonDays);
                service.NextPardon = Math.Max(service.NextPardon, Day + Rules.Data.Amends.PardonAgain);
                GiveWord(20, "You cleared the crew and promised to spare English ships");
                break;
        }
        return AccountNews(AccountEpilogue);
    }

    public Reply CollectDividend()
    {
        if (Book.Ending != AccountEnding.Blackmail || !AccountQuiet || State.InPort is null || Day < Book.NextDividend)
            return Reply.No("No payment is due here.");
        Book.NextDividend = Day + 90;
        Company.Fortune += 250;
        GiveWord(-2, "You collected 250 pesos from the agents");
        return Reply.Yes("Your agents paid you 250 pesos. They will call again in 90 days.");
    }

    public string AccountEpilogue => Book.Ending switch
    {
        AccountEnding.Revenge => "The surviving Subscribers were ruined. England put a price on your head. You sailed under black for those who hanged.",
        AccountEnding.Blackmail => $"The agents sent {NetworkProceeds} pesos to your door. Your name now stands at the head of the very account you set out to expose.",
        AccountEnding.Pardon => "The clerk read out every name from the Good Intent. All were cleared, the dead and the living. For the first time you could sign your own name beneath theirs.",
        _ when !Investigating => "You left the Good Intent’s account unopened.",
        _ when AccountPages == 5 => "You hold all five pages. The fate of the account remains undecided.",
        _ => $"You recovered {AccountPages} of five pages. Still missing from the account: {string.Join(", ", Signatories.Where(id => Book.Hunts[id].Verdict is null).Select(SubscriberName))}.",
    };

    private void ValidateAccount()
    {
        if (!Enum.IsDefined(Book.Ending) || !double.IsFinite(Book.NextDividend) || Book.NextDividend < 0 ||
            (Book.Ending == AccountEnding.Blackmail) != (Book.NextDividend > 0) ||
            Investigating && !Book.Hunts.Keys.ToHashSet().SetEquals(Signatories) ||
            Book.Fled is { } fled && (fled is not (Subscriber.Insurer or Subscriber.Paymaster or Subscriber.Banker) || AccountPages < 2) ||
            Book.Offer is { } offered && (AccountPages != 3 || Book.TookOffer || offered == Subscriber.Signature ||
                Book.Hunts.GetValueOrDefault(offered) is not { Verdict: null, Proof: false }) ||
            Book.TookOffer && AccountPages < 3 || Book.Identified && AccountPages < 4 ||
            Book.FinalApproach is { } approach && (!Book.Identified || approach is not ("front" or "landing")) ||
            Book.Ending != AccountEnding.Unfinished && AccountPages != 5)
            throw new InvalidDataException("The pages and verdicts of the account do not agree.");

        foreach (var (id, hunt) in Book.Hunts)
            if (hunt.Attempts is < 0 or > 2 || hunt.Repetitions is < 0 or > 3 ||
                hunt.LastMove is { } last && !Enum.IsDefined(last) ||
                (hunt.Attempts > 0) != hunt.LastMove.HasValue || (hunt.Attempts > 0) != (hunt.Repetitions > 0) ||
                hunt.Verdict is { } verdict && (!Enum.IsDefined(verdict) || hunt.Attempts == 0) ||
                !hunt.Witness && (hunt.Proof || hunt.Ready || hunt.Attempts != 0) ||
                hunt.Ready && id is not (Subscriber.Insurer or Subscriber.Banker) ||
                hunt.WitnessSafeguarded && (!hunt.Witness || id is not (Subscriber.Insurer or Subscriber.Banker)) ||
                hunt.WhereaboutsBought && (id != Subscriber.Insurer || hunt.Attempts == 0) ||
                id == Subscriber.Signature && hunt.Witness && !Book.Identified)
                throw new InvalidDataException("A Subscriber has inconsistent evidence or encounters.");
    }
}
