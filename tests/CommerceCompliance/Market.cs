using OnTheAccount.Sim;

internal static partial class Probe
{
    private static void Market()
    {
        CargoMarket();
        RepairMarket();
        TradeAccess();
        CrewFollowThrough();
    }

    private static void CargoMarket()
    {
        var c = Start();
        var port = c.State.Ports[c.State.InPort!];
        c.Company.Chest = 10_000;
        port.Stores[Good.Sugar] = 12;
        var first = c.QuoteCargo(Good.Sugar, 1, buying: true);
        var lots = c.QuoteCargo(Good.Sugar, 5, buying: true);
        var before = c.Save();
        var purse = c.Purse;
        var stock = port.Stores[Good.Sugar];
        var aboard = c.Company.Cargo[Good.Sugar];
        bool quoteUnchanged = before == c.Save();
        Require(c.Buy(Good.Sugar, 5));
        Invariant("COM-024.trade.buy_lot", new
        {
            tons = lots.Tons,
            rising = lots.Pesos > first.Pesos * lots.Tons,
            debited = Math.Abs(purse - c.Purse - lots.Pesos) < 1e-8,
            stockMoved = stock - port.Stores[Good.Sugar],
            cargoMoved = c.Company.Cargo[Good.Sugar] - aboard,
            quoteUnchanged
        }, new { tons = 5, rising = true, debited = true, stockMoved = 5, cargoMoved = 5, quoteUnchanged = true },
            "Actual one- and five-ton quotes at 12 t of merchant stock, followed by purchase and comparison with settled stock and purse.");
        Check("COM-071.trade.buyback_ratio", c.QuoteCargo(Good.Sugar, 1, buying: false).Pesos
            / c.QuoteCargo(Good.Sugar, 1, buying: true).Pesos, 1d,
            "PC common price array. Live quotes for inverse purchase and sale at a settled stock level.", .88, 1e-8);

        c.Company.Cargo[Good.Sugar] = 6;
        c.Company.Cargo[Good.Tobacco] = 4;
        c.Company.Cargo[Good.Cloth] = 4;
        port.Purse = c.QuoteCargo(Good.Sugar, 2, buying: false).Pesos + .05;
        var plan = c.QuoteCargoSale([Good.Sugar, Good.Tobacco, Good.Provisions]);
        var chest = c.Company.Chest;
        var startingFood = c.Company.Cargo[Good.Provisions];
        Require(c.SellCargo([Good.Sugar, Good.Tobacco, Good.Provisions]));
        var loaded = Reload(c);
        Invariant("COM-027.trade.mixed_sale", new
        {
            sold = plan.Select(sale => sale.Lot.Tons).ToArray(),
            leftovers = new[] { c.Company.Cargo[Good.Sugar], c.Company.Cargo[Good.Tobacco], c.Company.Cargo[Good.Cloth] },
            creditMatchesQuote = Math.Abs(c.Company.Chest - chest - plan.Sum(row => row.Lot.Pesos)) < 1e-8,
            foodPreserved = c.Company.Cargo[Good.Provisions] == startingFood
        }, new { sold = new[] { 2, 0 }, leftovers = new[] { 4, 4, 4 }, creditMatchesQuote = true, foodPreserved = true },
            "Limited-purse mixed sale with one excluded line and provisions, actual final inventory and cash credit.");
        Invariant("COM-026.trade.purse_persistence", loaded.State.Ports[c.State.InPort!].Purse, .05,
            "Merchant purse after partial sale and save/reload.", 1e-8);

        c = Start();
        port = c.State.Ports[c.State.InPort!];
        var sugar = c.Ask(Good.Sugar);
        port.Stores[Good.Sugar] = sugar.UsualStore;
        var normal = c.Ask(Good.Sugar).Buy;
        port.Stores[Good.Sugar] = sugar.UsualStore / 2;
        var half = c.Ask(Good.Sugar).Buy;
        port.Stores[Good.Sugar] = sugar.UsualStore / 2;
        port.RaidUntil[Good.Sugar] = c.Day + 5;
        var raided = c.Ask(Good.Sugar).Buy;
        port.TreatyUntil = c.Day + 5;
        var treaty = c.Ask(Good.Sugar).Buy;
        Invariant("COM-022.trade.stock_shock_treaty", new[] { half / normal, raided / half, treaty / raided }
            .Select(value => Math.Round(value, 6)).ToArray(), new[] { 1.515717, 1.18, .96 },
            "Live sugar quote with controlled stock, followed by raid and treaty changes.");
        c.Pass(1);
        Invariant("COM-025.trade.stock_persists", c.Ask(Good.Sugar).Store > 0
            && c.Ask(Good.Sugar).Store != sugar.UsualStore / 2, true,
            "A partially stocked market advances one day through the simulation and carries its stock into the next quote.");

        c = Start();
        port = c.State.Ports[c.State.InPort!];
        c.Player.Fit(guns: 0);
        port.CannonStock = 2;
        port.CannonStockDay = (int)c.Day;
        c.Company.Fortune = 2000;
        var hold = c.Hold;
        var room = c.Room;
        var guns = c.Player.Guns;
        var quote = c.QuoteCannon();
        purse = c.Purse;
        Require(c.BuyCannon());
        Invariant("COM-028.trade.cannon_trade", new
        {
            guns = c.Player.Guns - guns,
            stock = c.QuoteCannon().Stock,
            paid = Math.Abs(purse - c.Purse - quote.Buy) < 1e-8,
            bidCapped = c.QuoteCannon().Sell <= 22
        }, new { guns = 1, stock = 1, paid = true, bidCapped = true },
            "Live cannon purchase from two in stock, separate ship mounts and trader funds.");
        Check("COM-020.trade.cannon_hold_delta", c.Hold - hold, -1d, "PC cannon use one ton each. Live purchase with spare mounts.",
            0d, 1e-8, "tons");
        Invariant("COM-020.trade.cannon_free_room", c.Room - room, 0d, "Free cargo space before and after a cannon purchase.", 1e-8);
        Check("COM-021.trade.categories", Enum.GetValues<Good>().Length, 5,
            "Five PC commodity entries exclude cannon. Live type count plus individual purchase/sale checks for sugar and separate cannon market.",
            9, unit: "commodity categories");
    }

    private static void RepairMarket()
    {
        var c = Start();
        var prize = Attach(c);
        var full = c.QuoteYardWork(prize, replaceGuns: false, affordable: false);
        c.Company.Chest = 0;
        c.Company.Fortune = full.Labour / 2;
        var half = c.QuoteYardWork(prize, replaceGuns: false);
        Require(c.RepairVessel(prize, replaceGuns: false));
        Invariant("COM-013.trade.partial_repair", new
        {
            partialHull = Math.Round(prize.Hull, 4),
            partialSails = Math.Round(prize.Sails, 4),
            broke = c.Purse == 0,
            matchesTime = c.Day == half.Days
        }, new { partialHull = .75, partialSails = .8, broke = true, matchesTime = true },
            "Named prize repairs on a half-funded labour quote. Measured game-time and purse settlement.");
        c.Company.Fortune = 20_000;
        c.Player.Fit(hull: 1, sails: 1, guns: c.Flagship.Guns - 2);
        var work = c.QuoteYardWork();
        var before = c.Purse;
        Require(c.RepairVessel(null, replaceGuns: true));
        Invariant("COM-014.trade.yard_rearm", new
        {
            work.Guns,
            work.Days,
            full = c.Player.Guns == c.Flagship.Guns,
            priceMatched = Math.Abs(before - c.Purse - work.Total) < 1e-8
        }, new { Guns = 2, Days = 1, full = true, priceMatched = true },
            "A sound flagship orders two missing guns at the yard and pays the quote.");
        var old = c.Player.Hull;
        c.Player.Fit(hull: .6, sails: 1);
        var hull = c.QuoteYardWork(replaceGuns: false, affordable: false).Labour;
        c.Player.Fit(hull: old, sails: .6);
        var rig = c.QuoteYardWork(replaceGuns: false, affordable: false).Labour;
        Invariant("COM-012.trade.condition_quote", hull > rig && rig > 0, true,
            "Equal 40% damage to structure or rig, live yard quote for the same hull and rank.");

        Require(Call(c, "portRoyal"));
        var fitting = c.FittingOffers.First(fitting => c.CannotFit(fitting) is null);
        c.Company.Chest = 0;
        c.Company.Fortune = c.FittingCost(fitting);
        Require(c.FitShip(fitting));
        Invariant("COM-018.trade.exact_fitting_money", c.Fitted(fitting) && c.Purse == 0, true,
            "Actual fitting work order accepted with exactly the quoted personal funds.");
        Check("COM-017.trade.yard_fittings", c.FittingOffers.Count(), 1,
            "PC yard has one local upgrade index. Actual Port Royal offers.", 6);
    }

    private static Prize Attach(Career c)
    {
        var prize = new Prize { Name = "Dryad", Kind = "brigantine", Hull = .5, Sails = .6, Guns = 8, Ship = -1, Crew = 12 };
        c.State.Prizes.Add(prize);
        return prize;
    }

    private static void TradeAccess()
    {
        var canTrade = new List<bool>();
        var charity = new List<int>();
        foreach (var heat in new[] { 9, 10 })
        {
            var c = Start();
            Require(Call(c, "antigua"));
            var port = c.State.Ports["antigua"];
            port.Heat = heat;
            canTrade.Add(c.MerchantRefusal("antigua") is null);
            c.Company.Chest = c.Company.Fortune = 0;
            c.Company.Cargo[Good.Provisions] = 1;
            Require(c.Buy(Good.Provisions, 1));
            charity.Add((int)c.Company.Cargo[Good.Provisions] - 1);
            charity.Add(c.Buy(Good.Provisions, 1).Done ? 1 : 0);
            port.TreatyUntil = c.Day + 20;
            canTrade.Add(c.MerchantRefusal("antigua") is null);
        }
        Invariant("COM-029.trade.heat_and_treaty", canTrade, new[] { true, true, false, true },
            "Merchant checks immediately below and at the heat threshold, then with an active treaty.");
        Check("COM-072.trade.emergency_provisions", charity, new[] { 0, 0, 0, 0 },
            "PC inspected ordinary purchase and refusal branches did not grant emergency stocks. Actual food gain and second request result.",
            new[] { 3, 0, 3, 0 }, unit: "tons granted and repeat success flags");

        var cases = Enumerable.Range(0, 2).Select(index =>
        {
            var c = Start();
            Require(Call(c, "antigua"));
            var port = c.State.Ports["antigua"];
            port.Heat = 6;
            c.State.Renown.Word = index == 0 ? 54 : 55;
            bool interrupted = c.GuardInterceptsTavern;
            var prior = port.Men;
            var done = c.SettleTavernGuard("testimony").Done;
            return new { interrupted, done, heat = port.Heat, poolIncreased = port.Men > prior, persists = !Reload(c).GuardInterceptsTavern };
        }).ToArray();
        Invariant("COM-087.trade.watch_word", cases, new[]
        {
            new { interrupted = true, done = false, heat = 8d, poolIncreased = false, persists = true },
            new { interrupted = true, done = true, heat = 6d, poolIncreased = true, persists = true }
        }, "Tavern watch testimony at Word 54/55 after real arrival and reload.");
    }

    private static void CrewFollowThrough()
    {
        var c = Start();
        c.Company.Cargo[Good.Provisions] = c.Hold;
        var available = c.PlanRecruitment(int.MaxValue);
        var deck = c.Player.Crew;
        Require(c.Recruit(available.Total));
        Invariant("COM-037.trade.full_hold_recruit", new
        {
            matched = c.Player.Crew - deck == available.Deck,
            reserves = c.ReserveCrew,
            room = c.Room
        }, new { matched = true, reserves = 0, room = 0 },
            "Full commodity hold still accepts open deck berths with no reserves.");
        var draw = new List<double>();
        foreach (var skill in new[] { 0, 3 })
        {
            c = Start();
            c.Player.Fit(crew: 40);
            if (skill > 0) Hire(c, Job.Cooper).Skill = skill;
            Require(c.LeavePort());
            c.Company.Cargo[Good.Provisions] = 10;
            c.Pass(1);
            draw.Add(Math.Round((10 - c.Company.Cargo[Good.Provisions]) * 30.4, 8));
        }
        Check("COM-048.trade.rations_40_hands", draw, new[] { 2d, 1.3 },
            "Original 40-hand monthly draw, no cooper or cooper flag; current monthly-equivalent draw from one actual day at sea with no cooper or skill three.",
            new[] { 1d, .82 }, unit: "tons per month");

        c = Start();
        c.Player.Fit(crew: 40);
        c.Company.Fortune = 1000;
        c.Company.Morale = 40;
        c.Company.Pride = 0;
        Require(c.StandDrinks());
        Invariant("COM-052.trade.drinks", new
        {
            paid = 1000 - c.Company.Fortune,
            morale = c.Company.Morale,
            pride = c.Company.Pride
        }, new { paid = 160, morale = 44, pride = 5 }, "Real tavern drinks for 40 hands paid from personal fortune.");

        c = Start();
        var officer = Hire(c, Job.Quartermaster);
        officer.Loyalty = 7;
        officer.WarnedUntil = 90;
        Attach(c);
        c.Player.Fit(crew: 50);
        c.Company.Chest = 2000;
        Require(c.LeavePort());
        c.Company.Morale = 5;
        c.Company.Grief = 40;
        c.Company.Began = c.Day - 1500;
        c.Pass(2);
        var threatenedPrize = c.Scene?.Now?.Story.Contains("Dryad", StringComparison.Ordinal) == true;
        c.Choose("go");
        var back = Reload(c);
        Invariant("COM-047.trade.mutiny_departure", new
        {
            threatenedPrize,
            chest = back.Company.Chest,
            crew = back.Player.Crew,
            prizes = back.State.Prizes.Count,
            morale = back.Company.Morale
        }, new { threatenedPrize = true, chest = 1000, crew = 25, prizes = 0, morale = 38 },
            "Actual mutiny scene, letting the group leave, and reloaded aftermath.");
    }

    private static Officer Hire(Career career, Job job)
    {
        var (id, entry) = career.Rules.Data.Officers.Roster.First(pair => pair.Value.Job == job);
        var officer = new Officer { Id = id, Name = entry.Name, Job = job, Temperament = entry.Temperament };
        career.State.Officers.Add(officer);
        return officer;
    }
}
