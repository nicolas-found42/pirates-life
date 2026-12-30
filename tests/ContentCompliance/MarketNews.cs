using OnTheAccount.Sim;

// SYT-048 controls. Stage only the approach. Let the ordinary arrival, loss,
// daily economy and reporting code determine what a docked captain can read.
internal static class MarketNews
{
    private const string Target = "havana";
    private const string Other = "santiago";
    private const string Ship = "Control Courier";

    private static string Approach(CareerRules rules)
    {
        var career = new Career(rules, 21);
        if (!career.LeavePort().Done) throw new InvalidOperationException("Cannot leave the starting port.");
        career.Stand(rules.Chart.Places[Target], 0);
        if (!career.EnterPort().Done) throw new InvalidOperationException("Cannot enter Havana.");
        var carrier = career.State.Vessels.First(v => v.Nation == career.RulerOf(Target) && v.Trade == Trade.Warship);
        foreach (var rival in career.State.Rivals)
            if (career.RivalShip(rival) is { } ship && ship != carrier)
                career.EndRival(rival, RivalStatus.Retired);
        career.State.Vessels.RemoveAll(v => v != carrier);
        career.State.Replacements.Clear();
        carrier.Name = Ship;
        carrier.From = Other;
        carrier.To = Target;
        carrier.Position = rules.Chart.Aim(Target);
        carrier.Way = [carrier.Position];
        carrier.Along = 0;
        carrier.Lying = false;
        carrier.Cargo.Clear();
        carrier.Dispatch = new Dispatch(Target, Consignment.Governor, null,
            Recipient: career.RulerOf(Target), GovernorNominee: "Governor Álvarez");
        return career.Save();
    }

    private static object Market(Career career, string place)
    {
        var port = career.State.Ports[place];
        return new
        {
            port.Population, Wealth = Math.Round(port.Wealth, 2), Purse = Math.Round(port.Purse, 2),
            port.Governor, port.SugarBonus, port.Deliveries, port.Tidings, port.TidingsUntil,
            Due = port.Expected.Select(item => item.Day).ToArray(),
            Quotes = Career.Goods.ToDictionary(g => g.ToString(), g =>
            {
                var ask = career.Ask(place, g);
                return new { Buy = Math.Round(ask.Buy, 2), Sell = Math.Round(ask.Sell, 2), Stock = Math.Round(ask.Store, 2) };
            }),
        };
    }

    private static object Read(Career career)
    {
        var saved = career.Save();
        var report = career.Knows(Target) ?? throw new InvalidOperationException("No docked report.");
        var local = Market(career, Target);
        var other = Market(career, Other);
        var journal = career.Log.Where(m => m.Text.Contains(Ship, StringComparison.Ordinal))
            .Select(m => new { m.Day, Kind = m.Kind.ToString(), m.Text }).ToArray();
        _ = career.Rumours();
        _ = career.TavernReport();
        return new
        {
            career.Day, Local = local, Other = other, Journal = journal, Report = report,
            Unchanged = saved == career.Save(),
        };
    }

    internal static object Measure(CareerRules rules, string output)
    {
        var saved = Approach(rules);
        var branches = new Dictionary<string, object>();
        foreach (var name in new[] { "neutral", "governor", "loss", "seedling" })
        {
            var career = Career.Load(rules, saved, "Market news");
            var carrier = career.State.Vessels.Single();
            if (name == "neutral") carrier.Dispatch = new Dispatch(Target, Consignment.None, null);
            if (name == "seedling")
                carrier.Dispatch = new Dispatch(Target, Consignment.Seedlings, null, Recipient: career.RulerOf(Target));
            if (name == "loss")
            {
                career.Lose(carrier);
                career.State.Replacements.Clear();
            }
            var start = Read(career);
            career.Pass(.5);
            var arrival = career.Save();
            if (name != "loss") File.WriteAllText(Path.ChangeExtension(output, $".{name}.career"), arrival);
            var first = Read(career);
            var repeat = Read(career);
            var loaded = Career.Load(rules, arrival, "Market reload");
            var reload = Read(loaded);
            career.Pass(2);
            loaded.Pass(2);
            branches.Add(name, new { Start = start, First = first, Repeat = repeat, Reload = reload,
                AfterDue = Read(career), LoadedAfterDue = Read(loaded) });
        }
        return branches;
    }
}
