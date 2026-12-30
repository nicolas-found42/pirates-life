namespace OnTheAccount.Sim;

/// <summary>What a good costs in a port, and why.</summary>
/// <param name="Buy">Pesos you pay for the next ton.</param>
/// <param name="Sell">Pesos you get for the next ton.</param>
/// <param name="Usual">Pesos a ton with the usual amount in store.</param>
/// <param name="Store">Tons in store, and tons there usually are.</param>
public sealed record Quote(double Buy, double Sell, double Usual, double Store, double UsualStore, string Why);

/// <summary>What happened during a port's arrival roll call.</summary>
public sealed record RollCallSummary(string Port, double VisitDays, double InlandDays, int Deserted, int CrewAfter)
{
    public double TotalDays => VisitDays + InlandDays;
}

public sealed partial class CareerState
{
    public RollCallSummary? ArrivalRollCall { get; set; }
}

/// <summary>What there is to be done ashore.</summary>
public sealed partial class Career
{
    /// <summary>Most recent arrival roll call for the port you are currently docked in.</summary>
    public RollCallSummary? ArrivalRollCall => State.InPort is { } port && State.ArrivalRollCall?.Port == port
        ? State.ArrivalRollCall : null;

    /// <summary>Town you are in, while you are in one.</summary>
    public TownData? Here => State.InPort is { } port ? Town(port) : null;
    private Port HerePort => State.Ports[State.InPort!];

    /// <summary>The port whose harbour the flagship is in.</summary>
    public string? Offing
    {
        get
        {
            string? closest = null;
            var distance = Rules.Data.Meeting.HarbourRange;
            foreach (var (key, harbour) in Rules.Chart.Map.Harbours)
            {
                if (!IsActivePort(key)) continue;
                var range = (harbour.Anchorage() - Player.Position).Length;
                if (range >= distance) continue;
                (closest, distance) = (key, range);
            }
            return closest;
        }
    }

    private enum EntryRefusal { None, Hostile, Shut, Inactive }

    private EntryRefusal PortRefusal(string key, out Nation ruler)
    {
        var town = Rules.Data.Towns[key];
        var port = State.Ports[key];
        ruler = port.Ruler ?? town.Nation;
        if (!IsActivePort(key) && State.InPort != key) return EntryRefusal.Inactive;
        if (town.Haven || !IsCrown(ruler)) return EntryRefusal.None;
        var refusal = Hostile(ruler) ? EntryRefusal.Hostile : Shut(port, ruler) ? EntryRefusal.Shut : EntryRefusal.None;
        return refusal != EntryRefusal.None && UnderTruce(key) ? EntryRefusal.None : refusal;
    }

    /// <summary>Whether the harbour authorities will admit you when you arrive.</summary>
    internal bool PortAllowsEntry(string port) => PortRefusal(port, out _) == EntryRefusal.None;

    /// <summary>Why a port won't have you. Null when it will.</summary>
    public string? Refusal(string port) => PortRefusal(port, out var ruler) switch
    {
        EntryRefusal.Inactive => $"There is no operating harbour at {PlaceName(port)} in this era.",
        EntryRefusal.Hostile => $"The guns of {PlaceName(port)} are run out. {Of(ruler)} wants you hanged.",
        EntryRefusal.Shut => $"{PlaceName(port)} has shut its gates to you, over the ships you took off this coast. Give it a few months.",
        _ => null,
    };

    /// <summary>Why a merchant refuses service even when the harbour itself admits your ship (PORT-11).</summary>
    public string? MerchantRefusal(string port)
    {
        if (Refusal(port) is { } harbourClosed) return harbourClosed;
        var town = Rules.Data.Towns[port];
        var state = State.Ports[port];
        var ruler = state.Ruler ?? town.Nation;
        if (town.Haven || !IsCrown(ruler) || state.TreatyUntil > Day || UnderTruce(port)) return null;
        var standing = State.Standing[ruler];
        var strained = standing <= -15;
        var heated = state.Heat >= 10;
        if (!strained && !heated) return null;
        if (Tier(Gear.Disguise) >= 1) return null;
        if (RankOf(ruler) is not null) return null;
        if (HasSpecialty(Specialty.Charm) && standing > -25 && state.Heat < 15) return null;
        var exemptions = "A crown rank, trade treaty, truce, disguise, or Charm within bounds can open the counter.";
        if (strained && heated)
            return $"The merchant refuses trade while {Of(ruler)} standing is {standing:0} (refused at −15 or lower) and coastal heat at {PlaceName(port)} is {state.Heat:0} (refused at 10 or higher). {exemptions}";
        return strained
            ? $"The merchant refuses to trade while {Of(ruler)} standing is {standing:0} (refused at −15 or lower). {exemptions}"
            : $"The merchant at {PlaceName(port)} refuses your custom while coastal heat is {state.Heat:0} (refused at 10 or higher). {exemptions}";
    }

    public Reply EnterPort()
    {
        if (!AtSea || Offing is not { } port) return Reply.No("There is no harbour here.");
        if (Bombarding is not null) return Reply.No("Break off the bombardment before dropping anchor.");
        if (Refusal(port) is { } why) return Reply.No(why);
        if (World.Engagement is { } fight)
        {
            if (fight.Opponents.Any(o => o.Fate == Fate.Afloat && (o.Position - Player.Position).Length < 120)) return Reply.No("They are too close. You would never get the anchor down.");
            if (fight.StartedBy != Player && fight.Opponents.Any(o => o.Fate == Fate.Afloat))
                State.Peace = Math.Max(State.Peace, Day + Rules.Data.Meeting.QuietDays);
            Note(LogKind.Battle, $"You run in under the guns of {PlaceName(port)}, and nobody follows.");
        }

        ClearTheSea();
        struck.Clear();
        State.InPort = port;
        HerePort.Charity = false;
        var harbour = Rules.Chart.Map.Harbours[port];
        Player.MoveTo(harbour.Anchorage(), harbour.Seaward, 0);
        Player.Helm = 0;
        Note(LogKind.Port, $"You anchor at {harbour.Name}.");
        var visitDays = Rules.Data.Trade.VisitDays;
        var inlandDays = InlandJourneyDays(port);
        Pass(visitDays + inlandDays);
        CallOnContacts(port);
        HearPartnerWarnings(port);
        HearOfWars(port);
        AskAfterQuarry();
        SettleAccounts(port);
        SettleMayorDispatches(port);
        OfficersInPort(port);
        FindWork(port);
        var crewBeforeRollCall = Player.Crew;
        Desert();
        var deserted = Math.Max(0, (int)Math.Round(crewBeforeRollCall - Player.Crew));
        State.ArrivalRollCall = new RollCallSummary(port, visitDays, inlandDays, deserted, (int)Math.Round(Player.Crew));
        return Reply.Yes(harbour.Name);
    }

    public Reply LeavePort()
    {
        if (Retired) return Reply.No("Your career has ended.");
        if (State.InPort is not { } port) return Reply.No("You are at sea.");
        if (Laden > Hold + 0.01) return Reply.No($"You have {Laden - Hold:0} tons more than your ships can carry. Sell some first.");
        if (InlandJourneyDays(port) is > 0 and var walk) Pass(walk);
        if (Retired) return Reply.No("Your career ended on the way to the landing.");
        Keep(State.Notebook, WriteReport(port, "Your own visit"));
        State.InPort = null;
        State.ArrivalRollCall = null;
        var harbour = Rules.Chart.Map.Harbours[port];
        Player.MoveTo(harbour.Anchorage(), harbour.Seaward, Flagship.Speed * 0.3);
        Player.Prepare(Player.Shot);
        State.Wake.Clear();
        State.UntilLooked = 0;
        SailInCompany(port);
        CountShares();
        return Reply.Yes($"You make sail from {harbour.Name}.");
    }

    /// <summary>Unhappy men slip away when there is a town to slip into.</summary>
    internal void Desert()
    {
        if (Company.Morale >= Rules.Data.Crew.DesertBelow || Player.Crew <= Flagship.MinCrew) return;
        var gone = Math.Min(Player.Crew - Flagship.MinCrew, Math.Ceiling(Player.Crew * luck.Range(0.06, 0.18)));
        Player.Fit(crew: Player.Crew - gone);
        Note(LogKind.Crew, $"{gone:0} {(gone == 1 ? "man" : "men")} went ashore and didn't come back. {MoraleCauses.FirstOrDefault(c => c.Points < 0).Why ?? "They are unhappy"}.");
    }

    // The merchant

    public Quote Ask(Good good) => Ask(State.InPort!, good);

    public Quote Ask(string key, Good good)
    {
        var town = Rules.Data.Towns[key];
        var port = State.Ports[key];
        var store = town.Stores[good];
        var stock = port.Stores[good];
        var price = BuyPrice(port, town, good, stock);
        var full = stock / store.Usual;
        var plenty = full switch { < 0.35 => "Almost none left", < 0.7 => "Running short", < 1.35 => "About the usual store", < 2 => "Plenty in store", _ => "More than they can use" };
        var landing = port.Landings.GetValueOrDefault(good);
        var news = landing is null ? store.Makes > store.Uses ? "It is made here" : "No ship has brought any lately"
            : Day - landing.Day > 90 ? $"Nothing has come in for {(Day - landing.Day) / 30.4:0} months"
            : $"The {landing.Ship} landed {landing.Tons:0} tons {Math.Max(1, Day - landing.Day):0} days ago";
        if (port.StormUntil > Day && good == Good.Provisions) news += ". Storm damage";
        var raidUntil = port.RaidUntil.GetValueOrDefault(good);
        if (raidUntil > Day) news += IsEarthquakeFoodDisruption(key, good, raidUntil) ? ". Earthquake food disruption" : ". Raided shipping";
        if (HistoricalTradeWeight(key) < 0.999) news += $". Harbour rebuilding ({HistoricalTradeWeight(key):P0} normal traffic)";
        if (port.TreatyUntil > Day) news += ". Lower duties under treaty";
        if (good == Good.Munitions && AtWar(key)) news += ". Wartime demand";
        return new Quote(price, Bid(port, town, good, stock + 1), Rules.Data.Goods[good].Price, stock, store.Usual, $"{plenty}. {news}.");
    }

    /// <summary>The amount paid for landing one ton at the current stock level.</summary>
    internal double SellPrice(string key, Good good)
    {
        var port = State.Ports[key];
        return Bid(port, Rules.Data.Towns[key], good, port.Stores[good] + 1);
    }

    /// <summary>Everything you can spend: the chest first, then spendable personal fortune (protected retirement savings are untouchable).</summary>
    public double Purse => Company.Chest + SpendableFortune;

    private void Spend(double pesos)
    {
        var chest = Math.Min(pesos, Company.Chest);
        Company.Chest -= chest;
        Company.Fortune = Math.Max(Company.ProtectedSavings, Company.Fortune - (pesos - chest));
    }

    internal double BuyPrice(string key, Good good)
    {
        var port = State.Ports[key];
        return BuyPrice(port, Rules.Data.Towns[key], good, port.Stores[good]);
    }

    private double BuyPrice(Port port, TownData town, Good good, double stock)
    {
        var ruler = port.Ruler ?? town.Nation;
        var price = PriceAt(port, ruler, good, town.Stores[good].Usual, stock);
        // Charm bargains away part of the merchant's margin, even with a treaty and a rank.
        return HasSpecialty(Specialty.Charm) ? price * (1 - (1 - BidShare(port, town, ruler)) * .25) : price;
    }

    public bool PortCharityEligible => State.InPort is { } port
        && (Company.Cargo[Good.Provisions] < 2 || State.Ports[port].Charity)
        && Purse < BuyPrice(port, Good.Provisions);

    public string? PortCharityRefusal => State.InPort is not { } port ? "You are at sea."
        : State.Ports[port].Charity ? "The merchant has already granted emergency provisions on this visit."
        : Company.Cargo[Good.Provisions] >= 2 ? "Emergency provisions apply only below 2 tons when you cannot afford a ton."
        : Purse >= BuyPrice(port, Good.Provisions) ? "You can afford ordinary provisions."
        : Room < 3 - 1e-9 ? $"Free at least 3 tons in the hold before taking emergency provisions (only {Room:0.##} t free)."
        : null;

    public bool CanRequestPortCharity => PortCharityRefusal is null;

    private Reply TryPortCharity(Port port)
    {
        if (port.Charity)
            return Reply.No("The merchant has already granted emergency provisions on this visit.");
        if (Room < 3 - 1e-9)
            return Reply.No($"Free at least 3 tons in the hold before taking emergency provisions (only {Room:0.##} t free).");
        port.Charity = true;
        Company.Cargo[Good.Provisions] += 3;
        return Reply.Yes($"The merchant looks at your men, sighs, and has three tons rolled down to the boat. You now carry {Company.Cargo[Good.Provisions]:0.##} tons of provisions.");
    }

    public Reply Buy(Good good, double tons)
    {
        if (State.InPort is not { } key) return Reply.No("You are at sea.");
        var port = HerePort;
        if (MerchantRefusal(key) is { } refused)
        {
            if (good == Good.Provisions && Purse < BuyPrice(key, good) && (Company.Cargo[good] < 2 || port.Charity))
                return TryPortCharity(port);
            return Reply.No(refused);
        }
        var lot = QuoteCargo(good, tons, buying: true);
        if (lot.Tons > 0)
        {
            Spend(lot.Pesos);
            port.Purse += lot.Pesos;
            port.Stores[good] -= lot.Tons;
            Company.Cargo[good] += lot.Tons;
            port.Drawn[good] = Day;
            foreach (var mission in Asked(good).Where(m => m.To == key)) mission.Drawn += lot.Tons;
            return Reply.Yes($"{lot.Tons:0.##} tons of {Rules.Data.Goods[good].Name.ToLowerInvariant()} for {lot.Pesos:0.00} pesos.");
        }
        if (good == Good.Provisions && Purse < BuyPrice(key, good) && (Company.Cargo[good] < 2 || port.Charity))
            return TryPortCharity(port);

        return Reply.No(Room < 1 - 1e-9 ? "Your hold is full." : port.Stores[good] < 1 - 1e-9 ? "There is none left." : "You can't pay for it.");
    }

    /// <summary>Work that asks for this good to be brought somewhere.</summary>
    private IEnumerable<Mission> Asked(Good good) =>
        State.Missions.Where(m => m is { Kind: Errand.Supply, State: Progress.Offered or Progress.Taken } && m.Cargo == good);

    /// <summary>Cargo has left the hold for good. What came from the town that wants it counts as the first to go.</summary>
    private void Gone(Good good, double tons)
    {
        foreach (var mission in Asked(good)) mission.Drawn = Math.Max(0, Math.Min(mission.Drawn - tons, Company.Cargo[good]));
    }

    // Bid at stock after landing, the exact inverse of removing the same ton.
    // Even the narrower treaty spread must leave buying back unprofitable.
    private double Bid(string key, Good good, double stock) => Bid(State.Ports[key], Rules.Data.Towns[key], good, stock);

    private double Bid(Port port, TownData town, Good good, double stock)
    {
        var ruler = port.Ruler ?? town.Nation;
        return PriceAt(port, ruler, good, town.Stores[good].Usual, stock) * BidShare(port, town, ruler);
    }

    private double BidShare(Port port, TownData town, Nation ruler)
    {
        var pays = Rules.Data.Trade.Pays;
        if (port.TreatyUntil > Day) pays += (1 - pays) * .6;
        if (!town.Haven && RankOf(ruler) is { } rank) pays += (1 - pays) * rank.Trade;
        return pays + (1 - pays) * Welcome(town);
    }

    public Reply Sell(Good good, double tons)
    {
        var lot = QuoteCargo(good, tons, buying: false);
        if (lot.Tons <= 0) return Reply.No(lot.Limit ?? "Choose something to sell.");
        ApplySale(good, lot);
        return Reply.Yes($"{lot.Tons:0.##} tons of {Rules.Data.Goods[good].Name.ToLowerInvariant()} for {lot.Pesos:0.00} pesos.");
    }

    /// <summary>Puts cargo that no longer fits over the side, cheapest first.</summary>
    private IReadOnlyList<(Good Good, double Tons)> TrimCargo()
    {
        var shed = CargoToShed(Laden - Hold);
        foreach (var (good, tons) in shed)
        {
            Company.Cargo[good] -= tons;
            Gone(good, tons);
        }
        return shed;
    }

    // The tavern

    /// <summary>Men here who would sail with you. Your name for paying a crew matters most.</summary>
    public int Willing
    {
        get
        {
            if (State.InPort is not { } key) return 0;
            var nation = Town(key).Nation;
            var liked = State.Standing.TryGetValue(nation, out var standing) ? 0.8 + standing / 100 * 0.5 : 1;
            // Honest men like a captain who keeps his word, and the havens like one with a name.
            var (fear, word) = (State.Renown.Fear - 20, State.Renown.Word - 50);
            liked *= (RankHere?.Recruits ?? 1) * (Town(key).Haven ? 1 + fear / 160 + word / 400 : 1 + word / 200);
            return (int)Math.Max(0, HerePort.Men * RecruitingAppeal * liked);
        }
    }

    public double RecruitingAppeal => Company.Repute * (0.6 + Company.Morale / 175) * SpecialtyBonus(Specialty.Charm, 1.2);

    public Reply Recruit(int men)
    {
        men = Math.Min(men, Math.Min(Willing, Berths));
        if (men <= 0) return Reply.No(Berths == 0 ? "There is no room for more men." : "Nobody here will sign with you now.");
        HerePort.Men = Math.Max(0, HerePort.Men - men / Math.Max(0.2, Willing / Math.Max(1, HerePort.Men)));
        Player.Fit(crew: Player.Crew + men);
        CountShares();
        return Reply.Yes(men == 1 ? "1 man signs on." : $"{men} men sign on.");
    }

    public double DrinksCost => Math.Round(Men * Rules.Data.Crew.DrinksPerMan);

    public string? CannotStandDrinks => State.InPort is null
        ? "There is no tavern out here."
        : SpendableFortune < DrinksCost
            ? $"It would cost {DrinksCost:0} pesos of your own, and you have {SpendableFortune:0} spendable."
            : Company.Pride >= Rules.Data.Crew.MostVictory - 1
                ? "They are as merry as they are going to get — crew pride is already near its cap."
                : null;

    /// <summary>A night ashore at your own cost. It lifts a gloomy crew for a while, but never stands in for plunder.</summary>
    public Reply StandDrinks()
    {
        if (CannotStandDrinks is { } why) return Reply.No(why);
        Company.Fortune -= DrinksCost;
        Company.Morale = Math.Min(100, Company.Morale + 4);
        Cheer(5);
        Note(LogKind.Crew, $"Crew: better. You stood them a night at {Here!.Tavern} for {DrinksCost:0} pesos of your own.", $"morale {FormatMorale(Company.Morale)}");
        SetSpirits();
        return Reply.Yes("They drink your health until dawn.");
    }

    // The shipwright

    public double RepairCost => QuoteYardWork(affordable: false).Total;
    public double RepairDays => Math.Ceiling(Rules.Data.Yard.Days * Math.Max(1 - Player.Hull, .6 * (1 - Player.Sails)) + MissingGuns * .2);

    public Reply Repair() => RepairVessel(null, replaceGuns: true);

    public double Fetches(Prize prize) => Here is null && !VisitingHideout && VisitingSettlement is null ? 0
        : Math.Round(Rules.Ships[prize.Kind].Price * Rules.Data.Yard.Pays * (0.35 + 0.5 * prize.Hull + 0.15 * prize.Sails));

    /// <summary>What stops a prize being sold. Null when nothing does.</summary>
    public string? CannotSell(Prize prize) => QuotePrizeDisposal(prize, sale: true).Closed;

    public Reply SellPrize(Prize prize)
    {
        var quote = QuotePrizeDisposal(prize, sale: true);
        if (quote.Closed is { } why) return Reply.No(why);
        var price = quote.Payout;
        State.Prizes.Remove(prize);
        Company.Chest += price;
        State.Deeds.Plunder += price;
        Player.Fit(crew: Player.Crew + quote.Returned);
        CountShares();
        Note(LogKind.Port, $"You sold the {prize.Name} at {PlaceName(State.InPort!)} for {price:0} pesos.");
        return Reply.Yes($"{price:0} pesos for the {prize.Name}.");
    }

    /// <summary>A prize crew comes back aboard, as far as there is room. The rest are paid off.</summary>
    private void MenBack(int men) => Player.Fit(crew: Player.Crew + Math.Min(men, Berths));

    /// <summary>Moves your flag to a prize. The old flagship follows in her place.</summary>
    public Reply ShiftFlag(Prize prize)
    {
        if (CannotShiftFlag(prize) is { } why) return Reply.No(why);
        var old = Player;
        var next = Rules.Ships[prize.Kind];
        var crew = old.Crew - old.Class.MinCrew + PrizeCrew(prize);
        var ship = World.Find(prize.Ship);
        if (ship is null)
        {
            ship = World.AddShip(next, old.Position, old.Heading, prize.Kind);
            ship.Fit(prize.Hull, prize.Sails, crew, prize.Guns);
        }
        else
        {
            ship.Fit(crew: crew);
        }
        World.TakeCommand(ship, keepOld: false);
        World.Remove(old); // Clear references to the hull before it rejoins as a follower.
        var place = State.Prizes.IndexOf(prize);
        var previous = new Prize { Name = State.Flagship, Kind = old.Kind, Hull = old.Hull, Sails = old.Sails, Guns = old.Guns,
            Ship = -1, Captain = prize.Captain, Crew = old.Class.MinCrew };
        previous.Fittings.AddRange(State.Fittings);
        State.Prizes[place] = previous;
        State.Fittings.Clear();
        State.Fittings.AddRange(prize.Fittings);
        State.Flagship = prize.Name;
        State.Wake.Clear();
        CountShares();
        EquipFleet();
        SetSpirits();
        return Reply.Yes($"You move aboard the {prize.Name}.");
    }

    // Dividing the plunder

    /// <summary>What a division would bring now, before deciding on it.</summary>
    /// <param name="Extra">Pesos from selling the prizes and the cargo.</param>
    public sealed record Division(double Chest, double Extra, double Yours, double Each, double Expected, double Staying, double Repute);

    public double UndividedGold => Company.Chest + State.Hideout.Gold;

    public Division Forecast()
    {
        var crew = Rules.Data.Crew;
        var extra = DivisionSaleValue();
        var all = UndividedGold + extra;
        var each = all * (1 - crew.CaptainShare) / Math.Max(1, Company.Shares);
        var pleased = each / Math.Max(20, EachExpects);
        var stay = crew.FewestStay + (crew.MostStay - crew.FewestStay) * Math.Clamp(pleased / 1.5, 0, 1);
        var keeping = State.Prizes.Where(p => p.Captain is not null).Sum(PrizeCrew);
        var staying = keeping + Math.Clamp(Math.Round((Men - keeping) * stay), Flagship.MinCrew, BerthLimit);
        return new Division(UndividedGold, extra, all * crew.CaptainShare, each, EachExpects, staying, Math.Clamp(0.55 + 0.45 * pleased, 0.55, 1.6));
    }

    // The last accounting pays the same share as an ordinary division. Only
    // a company ashore can sell its cargo and uncommanded prizes.
    private void PayCompany(double captainShare, bool ashore)
    {
        var protectedGain = ProtectedDivisionGain(captainShare);
        Company.Fortune += captainShare;
        Company.ProtectedSavings += protectedGain;
        Company.Chest = 0;
        State.Hideout.Gold = 0;
        State.Deeds.Voyages++;
        if (!ashore) return;
        foreach (var prize in State.Prizes.Where(p => p.Captain is null)) Stow(prize);
        State.Prizes.RemoveAll(p => p.Captain is null);
        State.Wake.Clear();
        foreach (var good in Goods.Where(g => g != Good.Provisions)) Company.Cargo[good] = 0;
    }

    public Reply Divide()
    {
        var share = Forecast();
        if (CannotDivide(share) is { } why) return Reply.No(why);
        var name = DivisionPlace!;
        var equipment = EquipmentManifest();
        var (men, months) = (Men, MonthsOut);
        PayCompany(share.Yours, ashore: true);
        var lostGear = LoseGear(divided: true);
        Company.Repute = share.Repute;
        Player.Fit(1, 1, share.Staying - State.Prizes.Sum(PrizeCrew));
        OfficersDivided(share.Each / Math.Max(20, share.Expected));
        TrimCargo();
        Note(LogKind.Crew, $"You divided {share.Chest + share.Extra:0} pesos after {months:0} months. Each of {Company.Shares:0} shares came to {share.Each:0}, against {share.Expected:0} hoped for. "
            + $"{share.Staying:0} of {men:0} men stay with you.", $"your share {share.Yours:0}; recruiting ×{share.Repute:0.0#}");
        var gear = ReportEquipment(equipment, lostGear);
        if (gear.Length != 0) Note(LogKind.Crew, gear);
        Pass(Rules.Data.Crew.DivideDays);
        if (FinishIfDue()) return Reply.Yes(Epilogue!.Title);
        Company.Cargo[Good.Provisions] = Math.Max(Company.Cargo[Good.Provisions], 3);
        NewVoyage(Rules.Data.Crew.Content + 20);
        var lossNote = lostGear.Length == 0 ? "" : $" Lost from your chest — {string.Join(", ", lostGear)}.";
        return Reply.Yes($"{share.Yours:0} pesos are yours, and the {State.Flagship} is refitted at {name}.{lossNote}");
    }
}
