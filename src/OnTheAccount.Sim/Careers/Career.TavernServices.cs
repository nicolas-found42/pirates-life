namespace OnTheAccount.Sim;

public sealed record RecruitingFactor(string Label, double Multiplier);

public sealed record RecruitmentQuote(int Deck, int Reserves, double RoomAfter, double FoodDaysAfter)
{
    public int Total => Deck + Reserves;
    public double ReserveTons => Reserves * Career.TonsPerReserve;
}

public sealed record LocalSaleCue(double TradeTons, double FundedTons, double FundedPesos, string Text);

public sealed partial class Career
{
    public const int RecruitReminderMinWilling = 5;

    /// <summary>Current multipliers turning the authored local pool into willing hands.</summary>
    public IReadOnlyList<RecruitingFactor> RecruitingFactors()
    {
        if (State.InPort is not { } key) return [];
        var town = Town(key);
        List<RecruitingFactor> factors =
        [
            new("Pay reputation", Company.Repute),
            new("Crew morale", 0.6 + Company.Morale / 175),
        ];
        if (HasSpecialty(Specialty.Charm)) factors.Add(new("Charm specialty", 1.2));
        if (State.Standing.TryGetValue(town.Nation, out var standing))
            factors.Add(new($"{Of(town.Nation)} standing", 0.8 + standing / 100 * 0.5));
        if (RankHere is { Recruits: > 1 } rank)
            factors.Add(new($"{rank.Title} rank", rank.Recruits));
        var (fear, word) = (State.Renown.Fear - 20, State.Renown.Word - 50);
        factors.Add(town.Haven
            ? new("Fear & word", 1 + fear / 160 + word / 400)
            : new("Word", 1 + word / 200));
        return factors;
    }

    /// <summary>True on Landsman when the flagship is below two thirds of fighting berths and five or more hands are willing.</summary>
    public bool NeedsRecruitReminder => State.InPort is not null
        && State.Difficulty == Difficulty.Landsman
        && Willing >= RecruitReminderMinWilling
        && Player.Crew * 3 < BerthLimit * 2;

    /// <summary>Last-chance Landsman reminder shown before making sail short-handed.</summary>
    public string? RecruitDepartureReminder => !NeedsRecruitReminder ? null
        : $"Only {Player.Crew:0} of {BerthLimit} fighting berths are manned (below two thirds), and {Willing} willing hands wait at {Here!.Tavern}. Visit the tavern before making sail, or depart as you are.";

    public RecruitmentQuote PlanRecruitment(int requested)
    {
        var take = Math.Max(0, Math.Min(requested, Math.Min(Willing, Berths)));
        var deck = Math.Min(take, Math.Max(0, (int)Math.Floor(BerthLimit - Player.Crew + 1e-9)));
        var reserves = take - deck;
        var daily = (Men + take) / Rules.Data.Crew.MenPerTon *
            (1 - (Aboard(Job.Cooper)?.Skill ?? 0) * OfficerRules.CooperSavingPerSkill) / 30.4;
        return new(deck, reserves, Math.Max(0, Room - reserves * TonsPerReserve),
            Company.Cargo[Good.Provisions] / Math.Max(.001, daily));
    }

    public TavernAdvice? CargoBuyer()
    {
        if (BartenderPort is not { } from) return null;
        var best = State.Notebook.Values
            .Where(r => r.Origin != from && IsActivePort(r.Origin) && !Stale(r) &&
                !r.Approximate && MerchantRefusal(r.Origin) is null)
            .SelectMany(r => r.Prices
                .Where(p => p.Key != Good.Provisions && Company.Cargo[p.Key] >= .05 - 1e-9)
                .Select(p => (Report: r, Good: p.Key, Price: p.Value, Usual: Rules.Data.Goods[p.Key].Price)))
            .Where(p => p.Price * 100 > p.Usual * 115)
            .OrderByDescending(p => (decimal)p.Price / (decimal)p.Usual)
            .ThenBy(p => Metres(from, p.Report.Origin)).FirstOrDefault();
        if (best.Report is null) return null;
        var name = Rules.Data.Goods[best.Good].Name.ToLowerInvariant();
        return new($"You carry {Company.Cargo[best.Good]:0.##} t of {name}. The {ReportDate(best.Report):d MMM yyyy} letter from {PlaceName(best.Report.Origin)} reports about {best.Price} pesos per ton at its market. Ask for a new bid when you arrive.", best.Report.Origin);
    }

    /// <summary>Total non-provision trade goods currently carried across the fleet.</summary>
    public double TradeCargoTons => Goods.Where(g => g != Good.Provisions).Sum(g => Company.Cargo[g]);

    /// <summary>Non-blocking local-sale reminder for Landsman captains departing with over 99 t of trade goods when a local buyer can pay.</summary>
    public LocalSaleCue? DepartureTradeReminder()
    {
        if (State.InPort is not { } port || State.Difficulty != Difficulty.Landsman) return null;
        if (TradeCargoTons <= 99 + 1e-9 || MerchantRefusal(port) is not null) return null;
        var plan = QuoteCargoSale(Goods);
        var fundedTons = plan.Sum(s => s.Lot.Tons);
        if (fundedTons <= 0) return null;
        var fundedPesos = plan.Sum(s => s.Lot.Pesos);
        return new(TradeCargoTons, fundedTons, fundedPesos,
            $"You carry {TradeCargoTons:0.#} t of trade goods. The merchant here in {PlaceName(port)} can buy {fundedTons:0.#} t now for {fundedPesos:0.00} pesos before you make sail.");
    }

    /// <summary>Chart header displaying date, age in days, source, approximate status and stale warning.</summary>
    public string FormatReportHeader(Report report)
    {
        var ageDays = Math.Max(0, (int)Math.Floor(Day) - report.Day);
        var age = ageDays == 0 ? "today" : ageDays == 1 ? "1 day old" : $"{ageDays} days old";
        var approx = report.Approximate ? " · approx." : "";
        var stale = Stale(report) ? " · OLD NEWS" : "";
        return $"{ReportDate(report):d MMM yyyy} ({age}) · {report.Source}{approx}{stale}";
    }

    public bool GuardInterceptsTavern => State.InPort is { } key && CanSave && Here is { Haven: false, Independent: false } &&
        IsCrown(RulerOf(key)) && HerePort.Heat >= 6 && !HerePort.TavernGuardSettled && Willing > 0;

    public Reply SettleTavernGuard(string response)
    {
        if (!GuardInterceptsTavern) return Reply.No("The watch has gone.");
        if (response is not ("leave" or "papers" or "testimony")) return Reply.No("Choose how to answer the watch.");
        HerePort.TavernGuardSettled = true;
        if (response == "leave")
        {
            const string note = "You step aside and the watch leaves without questioning the barmaid.";
            Note(LogKind.Crew, note);
            return Reply.Yes(note);
        }

        var credible = response == "papers" ? RankHere is not null : State.Renown.Word >= 55;
        if (!credible)
        {
            HerePort.Heat += 2;
            const string note = "The watch dismisses your claim and tightens its patrol on the quay. The barmaid can still speak.";
            Note(LogKind.Crew, note);
            return Reply.No(note);
        }

        var before = Willing;
        HerePort.Men += Math.Max(8, 5 / Math.Max(.1, RecruitingAppeal));
        var result = $"The watch relents. {Willing - before} more hands now offer to sign with you.";
        Note(LogKind.Crew, result);
        return Reply.Yes(result);
    }
}
