namespace OnTheAccount.Sim;

public sealed record RecruitmentQuote(int Deck, int Reserves, double RoomAfter, double FoodDaysAfter)
{
    public int Total => Deck + Reserves;
    public double ReserveTons => Reserves * Career.TonsPerReserve;
}

public sealed partial class Career
{
    public RecruitmentQuote PlanRecruitment(int requested)
    {
        var take = Math.Max(0, Math.Min(requested, Math.Min(Willing, Berths)));
        var deck = Math.Min(take, Math.Max(0, (int)Math.Floor(BerthLimit - Player.Crew)));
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
                .Where(p => p.Key != Good.Provisions && Company.Cargo[p.Key] >= .05)
                .Select(p => (Report: r, Good: p.Key, Price: p.Value, Usual: Rules.Data.Goods[p.Key].Price)))
            .Where(p => p.Price > p.Usual * 1.15)
            .OrderByDescending(p => p.Price / p.Usual)
            .ThenBy(p => Metres(from, p.Report.Origin)).FirstOrDefault();
        if (best.Report is null) return null;
        var name = Rules.Data.Goods[best.Good].Name.ToLowerInvariant();
        return new($"You carry {Company.Cargo[best.Good]:0.##} t of {name}. The {ReportDate(best.Report):d MMM yyyy} letter from {PlaceName(best.Report.Origin)} reports about {best.Price} pesos per ton at its market. Ask for a new bid when you arrive.", best.Report.Origin);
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
