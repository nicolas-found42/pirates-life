using OnTheAccount.Sim;

internal static partial class Probe
{
    private static void FleetAndTown()
    {
        var c = Start();
        var prize = Attach(c);
        var officer = Hire(c, Job.Carpenter);
        Require(c.Assign(prize, officer));
        var withCaptain = c.QuotePrizeDisposal(prize, sale: true);
        var unchanged = c.Save();
        var commandedBlocked = !c.SellPrize(prize).Done && unchanged == c.Save();
        Require(c.Assign(prize, null));
        c.Company.Cargo[Good.Sugar] = c.Hold - c.Company.Cargo[Good.Provisions] - 1;
        var loaded = c.QuotePrizeDisposal(prize, sale: true);
        var overflowBlocked = !c.SellPrize(prize).Done;
        c.Company.Cargo[Good.Sugar] = 0;
        var quote = c.QuotePrizeDisposal(prize, sale: true);
        var cargo = c.Laden;
        var chest = c.Company.Chest;
        var crew = c.Player.Crew;
        Require(c.SellPrize(prize));
        Invariant("COM-011.trade.prize_sale", new
        {
            commanded = withCaptain.Closed is not null && commandedBlocked,
            overflow = loaded.Excess > .01 && overflowBlocked,
            cargoPreserved = c.Laden == cargo,
            cashMatches = Math.Abs(c.Company.Chest - chest - quote.Payout) < 1e-8,
            crewMatches = c.Player.Crew == crew + quote.Returned && quote.Returned + quote.Discharged == 12,
            removed = Reload(c).State.Prizes.Count == 0
        }, new { commanded = true, overflow = true, cargoPreserved = true, cashMatches = true, crewMatches = true, removed = true },
            "Real sale rejected with an assigned officer and cargo overflow. After both blockers clear, transaction matches the quote and persists.");

        c = Start();
        prize = Attach(c);
        c.Player.Fit(crew: c.Player.Class.MinCrew + 2);
        Require(c.LeavePort());
        c.Step();
        var ship = c.World.Find(prize.Ship)!;
        ship.MoveTo(c.Player.Position + new Vec2(181, 0), 0, 0);
        var state = c.Save();
        var farScuttle = !c.ScuttlePrize(prize).Done && state == c.Save();
        var farTransfer = !c.ShiftFlag(prize).Done && state == c.Save();
        ship.MoveTo(c.Player.Position + new Vec2(179, 0), 0, 0);
        int fleet = c.FleetCount;
        double men = c.Men;
        Require(c.ShiftFlag(prize));
        Invariant("COM-010.trade.flag_range", new
        {
            farTransfer,
            nearTransfer = c.State.Flagship == "Dryad",
            fleetIntact = c.FleetCount == fleet,
            crewIntact = c.Men == men
        }, new { farTransfer = true, nearTransfer = true, fleetIntact = true, crewIntact = true },
            "Flag transfer attempted at 181 m and 179 m. Blocked save unchanged, valid exchange preserves men and fleet.");
        var previous = c.State.Prizes.Single();
        c.Step();
        c.World.Find(previous.Ship)!.MoveTo(c.Player.Position + new Vec2(179, 0), 0, 0);
        Require(c.ScuttlePrize(previous));
        Invariant("COM-009.trade.scuttle_range", farScuttle && Reload(c).FleetCount == 1, true,
            "At-sea scuttle is blocked at 181 m. A subsequent valid scuttle at 179 m leaves just one vessel after reload.");

        c = Start();
        var before = c.Save();
        var invalid = !c.RenameFleetVessel(null, "Test\nVessel").Done && before == c.Save();
        var name = "Lady Jane's Pride, Western Star!";
        Require(c.RenameFleetVessel(null, name));
        Invariant("COM-068.trade.persist_name", new { chars = name.Length, invalid, kept = Reload(c).State.Flagship == name },
            new { chars = 32, invalid = true, kept = true }, "Real rename validates a control character and saves a 32-character punctuated name.");

        c = Start();
        c.Company.Cargo[Good.Tobacco] = .05;
        c.State.Notebook["antigua"] = new Report("antigua", "Arriving sloop", (int)c.Day, 1000, 0, 0, 250,
            "Council", "", new Dictionary<Good, int> { [Good.Tobacco] = 500, [Good.Cloth] = 1000 });
        var recommendation = c.CargoBuyer();
        c.State.Notebook["antigua"] = c.State.Notebook["antigua"] with { Day = (int)c.Day - 91 };
        Invariant("COM-079.trade.small_trade_lead", new
        {
            destination = recommendation?.Port ?? "absent",
            namedCargo = recommendation?.Text.Contains("tobacco", StringComparison.OrdinalIgnoreCase) == true,
            staleExcluded = c.CargoBuyer() is null
        }, new { destination = "antigua", namedCargo = true, staleExcluded = true },
            "A 0.05 t stack receives a fresh above-threshold recommendation, then its stale report is ignored.");

        c = Start();
        var settlement = Visit(c, SettlementKind.European);
        var goodCount = Enum.GetValues<Good>().Count(good => c.QuoteSettlement(settlement, good).Stock > 0);
        Invariant("COM-031.trade.small_counter_stock", goodCount, 3,
            "Live European small settlement quote for all nine commodities, counting stocked lines.");
    }
}
