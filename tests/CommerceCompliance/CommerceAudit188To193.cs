using OnTheAccount.Sim;

internal static partial class Probe
{
    private static void CommerceAudit188To193()
    {
        FleetComparisonFields();
        MerchantInventoryAndLotQuotes();
        DepartureTradeLeads();
    }

    private static void FleetComparisonFields()
    {
        var c = Start();
        var prize = Attach(c);
        c.Player.Fit(crew: c.BerthLimit + 5); // 5 reserves occupying 2.5 t of flagship hold
        var beforeFlag = c.InspectFleetCrew();
        var beforePrize = c.InspectFleetCrew(prize);
        var roomBefore = c.Room;
        var saved = c.Save();
        var blockedMin = !c.SetPrizeCrew(prize, beforePrize.MinCrew - 1).Done && saved == c.Save();
        Require(c.SetPrizeCrew(prize, beforePrize.CurrentHands + 10));
        var loaded = Reload(c);
        var afterFlag = loaded.InspectFleetCrew();
        var afterPrize = loaded.InspectFleetCrew(loaded.State.Prizes.Single());

        Invariant("COM-106.trade.fleet_comparison_fields", new
        {
            flagHandsAndLimits = beforeFlag.CurrentHands == beforeFlag.FightingBerths + 5
                && beforeFlag.FightingHands == beforeFlag.FightingBerths
                && beforeFlag.ReserveHands == 5
                && Math.Abs(beforeFlag.ReserveTons - 2.5) < 1e-8
                && beforeFlag.MaxCarryingHands > beforeFlag.FightingBerths,
            prizeShowsBerthLimit = beforePrize.CurrentHands == 12
                && beforePrize.FightingHands == 12
                && beforePrize.FightingBerths == c.Capacity(prize.Kind, prize.Fittings)
                && beforePrize.FightingBerths > beforePrize.CurrentHands
                && beforePrize.MinCrew == c.Rules.Ships[prize.Kind].MinCrew,
            blockedMin,
            transferredAndFreedReserves = afterFlag.CurrentHands == beforeFlag.CurrentHands - 10
                && afterFlag.ReserveHands == 0
                && afterPrize.CurrentHands == beforePrize.CurrentHands + 10
                && Math.Abs(loaded.Room - roomBefore - 2.5) < 1e-8,
        }, new
        {
            flagHandsAndLimits = true,
            prizeShowsBerthLimit = true,
            blockedMin = true,
            transferredAndFreedReserves = true,
        }, "Compare flagship and prize hands, fighting hands, fighting berths, min crew and carrying limits before and after a port crew transfer with reserve crew aboard, including a blocked transfer control.");
    }

    private static void MerchantInventoryAndLotQuotes()
    {
        var c = Start();
        var harbour = c.State.InPort!;
        var port = c.State.Ports[harbour];
        c.Company.Chest = 10_000;
        c.Player.Fit(crew: c.BerthLimit + 5, guns: c.Flagship.Guns - 2);
        port.CannonStock = 5;
        port.CannonStockDay = (int)c.Day;
        c.Company.Cargo[Good.Provisions] = 6;
        c.Company.Cargo[Good.Sugar] = 4;
        var beforeHold = c.InspectMerchantHold();
        Require(c.BuyCannon());
        var afterHold = c.InspectMerchantHold();
        var fullMounts = Start();
        fullMounts.Player.Fit(guns: fullMounts.Flagship.Guns);
        var savedFull = fullMounts.Save();
        var fullMountBlocked = !fullMounts.BuyCannon().Done && savedFull == fullMounts.Save();

        Invariant("COM-105.trade.merchant_inventory_comparison", new
        {
            nineGoodsDistinct = Career.Goods.Length == 9 && Career.Goods.Select(g => c.Ask(g)).Count() == 9,
            reservesTracked = beforeHold.ReserveHands == 5 && Math.Abs(beforeHold.ReserveTons - 2.5) < 1e-8,
            cannonLeavesCargoRoomUnchanged = Math.Abs(afterHold.FreeHoldTons - beforeHold.FreeHoldTons) < 1e-8
                && Math.Abs(afterHold.LadenTons - beforeHold.LadenTons) < 1e-8,
            mountsAndStockUpdated = afterHold.MountedGuns == beforeHold.MountedGuns + 1
                && afterHold.CannonStock == beforeHold.CannonStock - 1,
            fullMountBlocked,
        }, new
        {
            nineGoodsDistinct = true,
            reservesTracked = true,
            cannonLeavesCargoRoomUnchanged = true,
            mountsAndStockUpdated = true,
            fullMountBlocked = true,
        }, "Compare nine individual commodities, reserve crew hold consumption (5 reserves = 2.5 t), free hold, gunports and separate cannon stock across a cannon purchase and a full-mount refusal.");

        c = Start();
        harbour = c.State.InPort!;
        port = c.State.Ports[harbour];
        c.Company.Chest = 20_000;
        port.Purse = 20_000;
        port.Stores[Good.Sugar] = 20;
        var beforeBuySave = c.Save();
        var buyOne = c.QuoteCargo(Good.Sugar, 1, buying: true);
        var buyTen = c.QuoteCargo(Good.Sugar, 10, buying: true);
        var nextBuyAfterTen = c.QuoteNextTonAfter(Good.Sugar, 10, buying: true);
        var buyQuotePure = beforeBuySave == c.Save();
        var purseBefore = c.Purse;
        var boughtTen = c.Buy(Good.Sugar, 10).Done;
        var actualNextBuy = c.Ask(Good.Sugar).Buy;
        var buySettledExact = boughtTen && Math.Abs(purseBefore - c.Purse - buyTen.Pesos) < 1e-8
            && nextBuyAfterTen is { } nb && Math.Abs(actualNextBuy - nb) < 1e-8;

        var sellOne = c.QuoteCargo(Good.Sugar, 1, buying: false);
        var sellTen = c.QuoteCargo(Good.Sugar, 10, buying: false);
        var nextSellAfterTen = c.QuoteNextTonAfter(Good.Sugar, 10, buying: false);
        var chestBefore = c.Company.Chest;
        var soldTen = c.Sell(Good.Sugar, 10).Done;
        var actualNextSell = c.Ask(Good.Sugar).Sell;
        var sellSettledExact = soldTen && Math.Abs(c.Company.Chest - chestBefore - sellTen.Pesos) < 1e-8
            && nextSellAfterTen is { } ns && Math.Abs(actualNextSell - ns) < 1e-8;

        c.Company.Cargo[Good.Sugar] = 2.05;
        var fracQuote = c.QuoteCargo(Good.Sugar, 2.05, buying: false);
        var fracSold = c.Sell(Good.Sugar, 2.05).Done;
        var spreadExplained = c.MerchantSpreadSummary(harbour).Contains("spread", StringComparison.OrdinalIgnoreCase);

        Invariant("COM-074.trade.lot_quotes_and_next_ton", new
        {
            buyQuotePure,
            buyLotsQuoted = buyOne.Tons == 1 && buyTen.Tons == 10 && buyTen.Pesos > buyOne.Pesos * 10,
            buySettledExact,
            sellLotsQuoted = sellOne.Tons == 1 && sellTen.Tons == 10 && sellTen.Pesos < sellOne.Pesos * 10,
            sellSettledExact,
            fractionalRemainderCleared = fracSold && Math.Abs(fracQuote.Tons - 2.05) < 1e-8 && c.Company.Cargo[Good.Sugar] < 1e-9,
            spreadExplained,
        }, new
        {
            buyQuotePure = true,
            buyLotsQuoted = true,
            buySettledExact = true,
            sellLotsQuoted = true,
            sellSettledExact = true,
            fractionalRemainderCleared = true,
            spreadExplained = true,
        }, "Quote and settle 1-ton and 10-ton buy/sell lots, check post-lot next-ton ask/bid prices, verify pure quotes before confirmation, clear a 2.05 t remainder, and expose the bid spread.");
    }

    private static void DepartureTradeLeads()
    {
        var c = Start();
        c.State.Difficulty = Difficulty.Landsman;
        // Add a trade galleon prize so the fleet can carry over 99 t without overloading.
        c.State.Prizes.Add(new Prize { Name = "Loaded Hull", Kind = "trade_galleon", Hull = 1, Sails = 1, Guns = 10, Ship = -1, Crew = 16 });
        var here = c.State.InPort!;
        c.State.Ports[here].Purse = 10_000;
        c.Company.Cargo[Good.Provisions] = 2;
        c.Company.Cargo[Good.Sugar] = 100;
        var fullPrices = Career.Goods.ToDictionary(g => g, g => (int)Math.Round(c.Rules.Data.Goods[g].Price));
        fullPrices[Good.Sugar] = 60;
        c.State.Notebook["antigua"] = new Report("antigua", "Arriving sloop", (int)c.Day, 1000, 0, 0, 250,
            "Council", "", fullPrices);
        var outside = c.CargoBuyer();
        var localCue = c.DepartureTradeReminder();

        // Single-variable controls: <= 99 t, non-Landsman, unfunded merchant, refused merchant.
        c.Company.Cargo[Good.Sugar] = 99;
        var atNinetyNine = c.DepartureTradeReminder();
        c.Company.Cargo[Good.Sugar] = 100;
        c.State.Difficulty = Difficulty.AbleSeaman;
        var onAbleSeaman = c.DepartureTradeReminder();
        c.State.Difficulty = Difficulty.Landsman;
        c.State.Ports[here].Purse = 0;
        var unfunded = c.DepartureTradeReminder();
        c.State.Ports[here].Purse = 10_000;
        // Overload check vs normal departure with 100 t.
        var canDepartLoaded = Reload(c).LeavePort().Done;
        c.Company.Cargo[Good.Sugar] = c.Hold + 5;
        var overloadBlocked = !c.LeavePort().Done;

        Invariant("COM-042.trade.departure_trade_leads", new
        {
            outsideDistinctFromHere = outside?.Port == "antigua" && outside.Port != here,
            landsmanReminderActive = localCue is { TradeTons: 100, FundedTons: > 0, FundedPesos: > 0 },
            atNinetyNineNull = atNinetyNine is null,
            onAbleSeamanNull = onAbleSeaman is null,
            unfundedNull = unfunded is null,
            canDepartLoaded,
            overloadBlocked,
        }, new
        {
            outsideDistinctFromHere = true,
            landsmanReminderActive = true,
            atNinetyNineNull = true,
            onAbleSeamanNull = true,
            unfundedNull = true,
            canDepartLoaded = true,
            overloadBlocked = true,
        }, "Compare the outside port buyer lead with the Landsman >99 t local funded sale reminder across threshold, difficulty, local purse and overload controls.");
    }
}
