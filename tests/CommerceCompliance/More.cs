using OnTheAccount.Sim;

internal static partial class Probe
{
    private static void More()
    {
        OutlyingMarkets();
        BetterCompany();
        AdditionalTavern();
        CacheAndLegends();
        CourtshipRecords();
        CaptureAndExcavation();
    }

    private static void OutlyingMarkets()
    {
        var c = Start();
        var yard = Visit(c, SettlementKind.European);
        c.Company.Fortune = 8000;
        var prize = Attach(c);
        c.Player.Fit(.74, .68, guns: c.Flagship.Guns - 1);
        yard.Prosperity = SettlementProsperity.Poor;
        var poor = c.RepairAtSettlement(yard);
        yard.Prosperity = SettlementProsperity.Modest;
        var quote = c.SettlementRepairQuote(yard);
        var days = c.Day;
        var purse = c.Purse;
        Require(c.RepairAtSettlement(yard));
        Invariant("COM-032.trade.european_yard", new
        {
            poorBlocked = !poor.Done,
            repaired = c.Player.Hull == 1 && c.Player.Sails == 1,
            prizeUntouched = prize.Hull == .5 && prize.Sails == .6,
            missingGunUntouched = c.Player.Guns == c.Flagship.Guns - 1,
            matchesQuote = c.Purse == purse - quote.Cost && c.Day == days + quote.Days
        }, new { poorBlocked = true, repaired = true, prizeUntouched = true, missingGunUntouched = true, matchesQuote = true },
            "One European settlement with poor and modest prosperity, comparing actual repair effects on the flagship and tender.");
        var bid = c.SettlementPrizeBid(yard, prize);
        var chest = c.Company.Chest;
        Require(c.SellSettlementPrize(yard, prize));
        Invariant("COM-032.trade.european_prize_bid", c.Company.Chest - chest == bid && c.State.Prizes.Count == 0, true,
            "A major-damaged prize sells to the visited European yard at the previously quoted bid.");

        c = Start();
        var haven = Visit(c, SettlementKind.Haven);
        c.Company.Fortune = 2000;
        var hammocks = c.SettlementHammocksQuote(haven);
        var staple = haven.StapleStock;
        days = c.Day;
        Require(c.FitAtSettlementYard(haven));
        Invariant("COM-033.trade.haven_hammocks", new
        {
            days = c.Day - days,
            cost = 2000 - c.Company.Fortune == hammocks.Cost,
            stapleUsed = staple - haven.StapleStock,
            installed = c.Fitted(Fitting.Hammocks),
            duplicateBlocked = !c.FitAtSettlementYard(haven).Done
        }, new { days = 3, cost = true, stapleUsed = 2, installed = true, duplicateBlocked = true },
            "An actual minor-haven fitting changes the flagship and pays the quote with both funds and local stock.");

        c = Start(15);
        c.Stand(c.Rules.Chart.Places["havana"], 0);
        c.State.Standing[Nation.Spain] = -75;
        c.Company.Cargo[Good.Sugar] = 25;
        var first = c.Boatload(Good.Sugar, 1) ?? throw new InvalidOperationException("No boat quote outside closed Havana.");
        var bigger = c.Boatload(Good.Sugar, 15)!;
        var premium = (int)Math.Round(first.Pesos / c.Ask("havana", Good.Sugar).Sell * 100);
        c.Smuggle(Good.Sugar, 1);
        var after = c.Boatload(Good.Sugar, 1)!;
        c = Reload(c);
        var reloadRisk = after.Risk == c.Boatload(Good.Sugar, 1)!.Risk;
        var port = c.State.Ports["havana"];
        port.Inspection = 2000;
        chest = c.Company.Chest;
        var seized = !c.Smuggle(Good.Sugar, 1).Done;
        Invariant("COM-030.trade.smuggling_scrutiny", new
        {
            premium, biggerRisk = bigger.Risk > first.Risk, moreRisk = after.Risk > first.Risk,
            reloadRisk, seized, paidNothing = c.Company.Chest == chest, lostCargo = c.Company.Cargo[Good.Sugar] == 23,
            seizedCounts = port.Inspection == 2001
        }, new { premium = 145, biggerRisk = true, moreRisk = true, reloadRisk = true, seized = true,
            paidNothing = true, lostCargo = true, seizedCounts = true },
            "Quotes, attempted trips, a forced seizure and a reloaded inspection history at a closed harbour.");
    }

    private static void BetterCompany()
    {
        var c = Start();
        var port = c.State.Ports[c.State.InPort!];
        port.Men = 40;
        var willing = c.Willing;
        port.Wealth = 5;
        port.Population = 500;
        var poor = c.Willing;
        port.Wealth = 150;
        port.Population = 8000;
        Invariant("COM-034.trade.fixed_pool", willing == poor && poor == c.Willing && willing > 0, true,
            "Live recruitment willingness at a fixed pool while town population and wealth change.");
        var prior = port.Men;
        var heads = c.Player.Crew;
        Require(c.Recruit(10));
        Invariant("COM-036.trade.partial_offer", new
        {
            hired = c.Player.Crew - heads,
            poolRemaining = port.Men > 0 && port.Men < prior,
            willingRemaining = c.Willing > 0 && c.Willing < willing
        }, new { hired = 10, poolRemaining = true, willingRemaining = true },
            "The captain accepts ten people from a larger offer and can still see later volunteers.");

        c = Start();
        c.Player.Fit(crew: 40);
        Require(c.LeavePort());
        c.Company.Cargo[Good.Provisions] = 0;
        c.Company.Morale = 95;
        c.Company.Chest = 50_000;
        c.Pass(30);
        var first = c.Player.Crew;
        c.Pass(1);
        var later = c.Player.Crew;
        c.Company.Cargo[Good.Provisions] = 10;
        c.Pass(1);
        var fedHunger = c.Company.Hungry;
        Require(Call(c, "tortuga"));
        Invariant("COM-051.trade.hunger_boundary", new
        {
            crewAfterThirty = first,
            crewAfterThirtyOne = later,
            fedHunger,
            ashoreRecovery = c.Company.Hungry < fedHunger
        }, new { crewAfterThirty = 40, crewAfterThirtyOne = 39, fedHunger = 30, ashoreRecovery = true },
            "The first 31 unfed days at sea, followed by a fed day and a visit to port.");

        var losses = new List<double>();
        foreach (var stocks in new[] { 3, 30 })
        {
            c = Start();
            c.Player.Fit(crew: 40);
            Require(c.LeavePort());
            c.Company.Cargo[Good.Provisions] = stocks;
            c.Pass(30);
            losses.Add(Math.Round(stocks - c.Company.Cargo[Good.Provisions], 8));
        }
        Invariant("COM-049.trade.no_stock_based_loss", losses, new[] { .98684211, .98684211 },
            "Thirty actual days underway with completely matched crews and stores of three or thirty tons.");

        c = Start();
        var cook = Hire(c, Job.Cook);
        cook.Skill = 2;
        double cookPoints() => c.MoraleCauses.Where(cause => cause.Why.Contains(cook.Name)).Sum(cause => cause.Points);
        var docked = cookPoints();
        Require(c.LeavePort());
        var fed = cookPoints();
        c.Company.Cargo[Good.Provisions] = 0;
        var hungry = cookPoints();
        Invariant("COM-063.trade.cook_when_fed", new[] { docked, fed, hungry }, new[] { 0, 6, 0 },
            "Actual morale causes with a skill-two cook at port, fed at sea and without stores.");

        c = Start();
        Require(c.LeavePort());
        var navigator = Hire(c, Job.Navigator);
        navigator.Skill = 2;
        const int radius = 400;
        var boundary = c.LookoutRange * 1.5;
        c.World.Weather!.Brew(c.Player.Position + new Vec2(radius + boundary + 1, 0), radius, 60);
        var outside = c.NavigatorWarning is null;
        c.World.Weather.Brew(c.Player.Position + new Vec2(radius + boundary - 1, 0), radius, 60);
        var visible = c.NavigatorWarning;
        Invariant("COM-060.trade.navigator_bearing", outside && visible?.Contains("bearing 090°") == true, true,
            "Skill-two navigator warning just outside and inside the live range, with the storm directly east.");

        c = Start();
        c.Company.Chest = 0;
        c.Company.Morale = 60;
        c.Company.Began = c.Day - 600;
        var oldTarget = c.MoraleTarget;
        c.Company.Chest = 2000;
        var afterPrizeTarget = c.MoraleTarget;
        var initial = c.Company.Morale;
        c.Pass(1);
        Invariant("COM-043.trade.plunder_morale_adjustment",
            afterPrizeTarget > oldTarget && Math.Abs(c.Company.Morale - initial) < Math.Abs(afterPrizeTarget - initial)
                && c.Company.Morale != afterPrizeTarget, true,
            "Matched career then a large chest increase, followed by one day of real target settlement at port.");

        var mood = new[] { 9, 10, 24, 25, 44, 45, 74, 75 }.Select(value =>
        {
            c.Company.Morale = value;
            return c.Mood.ToString();
        }).ToArray();
        Invariant("COM-044.trade.mood_boundaries", mood,
            new[] { "Mutinous", "Unhappy", "Unhappy", "Restless", "Restless", "Content", "Content", "Eager" },
            "Live mood classification at each lower and upper bound of the five current mood bands.");
    }

    private static void AdditionalTavern()
    {
        var c = Start();
        Require(Call(c, "antigua"));
        var port = c.State.Ports["antigua"];
        port.Heat = 5;
        var below = c.GuardInterceptsTavern;
        port.Heat = 6;
        var above = c.GuardInterceptsTavern;
        var bartenderWorks = c.CanConsultBartender && c.BartenderService() is not null;
        Require(c.SettleTavernGuard("leave"));
        Invariant("COM-086.trade.watch_heat_threshold", new[] { below, above, Reload(c).GuardInterceptsTavern }, new[] { false, true, false },
            "Matched harbour and willing recruits below and at the heat threshold. Dismiss the watch and save.");
        Invariant("COM-088.trade.tavern_while_watch_present", bartenderWorks, true,
            "Bartender answers a local service question while the watch interruption is active.");
        var report = c.Knows("antigua") ?? throw new InvalidOperationException("Missing current harbour report.");
        var original = c.Day;
        c.Pass(91);
        Invariant("COM-075.trade.market_report_age", new
        {
            namedSource = report.Source == "Your own visit",
            fullPriceList = report.Prices.Count,
            passed = c.Day - original == 91,
            stale = c.Stale(report)
        }, new { namedSource = true, fullPriceList = 9, passed = true, stale = true },
            "Capture the live market report on arrival, then let it age on the game calendar.");
        Require(Call(c, "portRoyal"));
        var local = c.FittingOffers.First();
        var advice = c.BartenderFitting(local);
        Invariant("COM-080.trade.local_yard_advice", advice?.Port ?? "absent", "portRoyal",
            "A local fitting the yard actually stocks can lead to the nearby business from the bartender.");
    }

    private static void CacheAndLegends()
    {
        var c = Start();
        var cache = c.RivalCaches[0];
        var hunt = cache.Hunt;
        var rival = c.State.Rivals.Single(r => r.Id == cache.Rival);
        var basic = c.CachePieces(cache)[0].Price;
        var prePurchase = c.Purse;
        Require(c.ReadCacheFragment(cache, 0));
        var duplicate = !c.ReadCacheFragment(cache, 0).Done;
        Invariant("QST-024.trade.chart_purchase", new
        {
            debit = prePurchase - c.Purse == basic,
            duplicate,
            clueCount = c.CachePieces(cache).Count(piece => piece.Clue is not null)
        }, new { debit = true, duplicate = true, clueCount = 1 },
            "Actual first cache piece purchasable at its tavern source, with one debit and one revealed clue.");
        var other = hunt.Options.First(mark => mark != hunt.Mark);
        var rejected = !c.MatchTreasure(hunt, other).Done;
        Require(c.MatchTreasure(hunt, hunt.Mark));
        Require(c.LeavePort());
        c.Stand(c.Rules.Chart.Aim(hunt.Mark), 0);
        var gold = c.Company.Chest;
        var priorGrudge = rival.ToPlayer.Grudge;
        for (var leg = 0; leg < Career.ExpeditionLegs; leg++)
        {
            foreach (var route in c.ExpeditionRoutes(hunt).ToArray())
            {
                Require(c.FollowExpedition(hunt, route.Index));
                if (hunt.Expedition.Leg > leg) break;
            }
        }
        var restored = Reload(c);
        var recovered = restored.RivalCaches.Single(candidate => candidate.Rival == cache.Rival);
        Invariant("QST-025.trade.cache_payout", c.Company.Chest - gold == hunt.Reward + c.CacheStakes(cache)
            && restored.Company.Chest == c.Company.Chest && !restored.RecoverTreasure(recovered.Hunt).Done, true,
            "Actual three-leg cache expedition posts the site's value plus the owner's reserve once, including after reload.");
        Invariant("QST-026.trade.cache_grudge", rival.ToPlayer.Grudge - priorGrudge, 30,
            "Compare the same active non-allied pirate before and after a successful cache recovery, before cap.");
        Invariant("QST-027.trade.expedition_approach", new
        {
            rejected = rejected && recovered.Rejected.Contains(other),
            legs = recovered.Hunt.Expedition.Leg,
            solved = recovered.Hunt.Solved
        }, new { rejected = true, legs = 3, solved = true },
            "Incorrect matched site is rejected persistently. Correct approach anchors the three-leg expedition.");
        Invariant("QST-033.trade.independent_legends", new
        {
            open = restored.LegendsAvailable,
            charts = restored.State.Treasures.Count(h => h.Legend >= 0 && restored.HasChart(h)),
            accountOpened = restored.Investigating,
            citiesSolved = restored.LostCities.Count(city => city.Discovered)
        }, new { open = true, charts = 4, accountOpened = false, citiesSolved = 0 },
            "Digging up a rival cache opens four legend charts independently of the Good Intent account and lost cities.");
    }

    private static void CourtshipRecords()
    {
        var c = Start(29);
        var contact = c.Rules.Data.Partners.Single(p => p.Id == "vale");
        Require(Call(c, contact.Port));
        var beforeCourtship = !c.TriggerKidnapping(contact).Done;
        c.State.Ports[contact.Port].Visits = Math.Max(2, c.State.Ports[contact.Port].Visits);
        c.Company.Fortune = 6500;
        Require(c.ChoosePartner(contact, "meet"));
        Require(c.ChoosePartner(contact, contact.Preference == Confidence.Kept ? "private" : "public"));
        Require(c.ChoosePartner(contact, "gift"));
        var giftCareer = Start(29);
        var giftContact = giftCareer.Rules.Data.Partners.Single(p => p.Id == "reid");
        Require(Call(giftCareer, giftContact.Port));
        giftCareer.State.Ports[giftContact.Port].Visits = Math.Max(2, giftCareer.State.Ports[giftContact.Port].Visits);
        giftCareer.Company.Fortune = 6500;
        Require(giftCareer.ChoosePartner(giftContact, "meet"));
        Require(giftCareer.ChoosePartner(giftContact, "public"));
        giftCareer.State.Equipment[Gear.Jewelry] = 1;
        var ringBlocked = !giftCareer.ChoosePartner(giftContact, "jewelry").Done && giftCareer.Tier(Gear.Jewelry) == 1;
        Require(giftCareer.ChoosePartner(giftContact, "gift"));
        Invariant("QST-011.trade.keepsake_alternative", ringBlocked && giftCareer.PartnerRecord(giftContact)!.Gift, true,
            "A public-confidence contact refuses a basic ring but accepts her separate purchased gift.");

        Require(Call(c, contact.Correspondent));
        c.Company.Cargo[contact.FavourGood] = contact.FavourTons;
        Require(c.ChoosePartner(contact, "favour"));
        Require(Call(c, contact.Port));
        if (c.PartnerChoices(contact).Any(choice => choice.Key == "invitation" && choice.Closed is null))
            Require(c.ChoosePartner(contact, "invitation"));
        var beforeGear = c.State.Equipment.Values.Sum();
        Require(c.ChoosePartner(contact, "court"));
        Invariant("QST-010.trade.courtship_gear", c.State.Equipment.Values.Sum() - beforeGear, 1,
            "Complete the authored gift, appropriate confidence route and cargo favour, then accept the actual equipment grant.");
        var kidnap = Reload(c);
        Require(kidnap.TriggerKidnapping(contact));
        Invariant("QST-059.trade.courting_eligibility", new
        {
            beforeCourtship,
            afterCourtship = kidnap.IsPartnerKidnapped(contact),
            duplicateBlocked = !kidnap.TriggerKidnapping(contact).Done
        }, new { beforeCourtship = true, afterCourtship = true, duplicateBlocked = true },
            "A live abduction is rejected before courtship, available afterwards, and limited to one pending case.");

        Require(Call(c, contact.Correspondent));
        Require(c.ChoosePartner(contact, "write"));
        var relation = c.PartnerRecord(contact)!;
        var delay = relation.LetterDue - c.Day;
        var readEarly = c.ChoosePartner(contact, "read").Done;
        c.Pass(Math.Ceiling(delay));
        Require(c.ChoosePartner(contact, "read"));
        var crisis = relation.CrisisStarts - c.Day;
        Invariant("QST-013.trade.letter_and_crisis_clock", new { delayWithinLimits = delay is >= 6 and <= 85, readEarly, crisis },
            new { delayWithinLimits = true, readEarly = false, crisis = 7 },
            "Send a real letter from the correspondent, try early reading, and start the crisis timer at the actual delivery.");
        Require(Call(c, contact.Port));
        if (c.Day < relation.CrisisStarts) c.Pass(Math.Ceiling(relation.CrisisStarts - c.Day));
        Require(c.ChoosePartner(contact, "help"));
        Require(c.ChoosePartner(contact, "marry"));
        var wedding = c.WeddingCeremony ?? throw new InvalidOperationException("Marriage did not produce an archived ceremony.");
        c.AcknowledgeCeremony();
        var replay = Reload(c);
        Invariant("QST-018.trade.saved_wedding",
            replay.WeddingCeremony == wedding || (replay.WeddingCeremony?.Officiant == wedding.Officiant
                && replay.WeddingCeremony?.PartnerId == contact.Id && replay.WeddingCeremony?.CaptainName == wedding.CaptainName),
            true, "Live marriage produces a dated record with named captain, officiant and partner, accessible after acknowledgement and reload.");
        var gold = replay.Company.Chest + replay.Company.Fortune;
        var heat = replay.State.Ports[contact.Correspondent].Heat;
        var word = replay.State.Renown.Word;
        Require(replay.ChoosePartner(contact, "betray"));
        Invariant("QST-014.trade.betrayal_aftermath", new
        {
            pesos = replay.Company.Chest + replay.Company.Fortune - gold,
            heat = replay.State.Ports[contact.Correspondent].Heat - heat,
            wordFell = replay.State.Renown.Word < word,
            betrayed = Reload(replay).PartnerRecord(contact)?.Betrayed == true
        }, new { pesos = 250, heat = 45, wordFell = true, betrayed = true },
            "Betray the now-married partner through the normal option. Verify immediate cash, reputation at the correspondent's port and persistent status.");
    }
    private static void CaptureAndExcavation()
    {
        var c = Start();
        var cove = Career.Coves[0];
        var blockedAshore = !c.FoundHideout(cove).Done;
        Require(c.LeavePort());
        c.Stand(c.Rules.Chart.Aim(cove.Mark), 0);
        c.Company.Fortune = 600;
        var startup = c.Day;
        Require(c.FoundHideout(cove));
        var founded = c.Day - startup;
        var spent = c.Company.Fortune == 0;
        c.Company.Fortune = c.HideoutUpgradeCost(HideoutBuilding.Dock);
        Require(c.UpgradeHideout(HideoutBuilding.Dock));
        var restored = Reload(c);
        Invariant("QST-036.trade.found_and_upgrade", new
        {
            blockedAshore, founded, spent, berth = restored.HideoutBerths,
            persisted = restored.HomeCove?.Mark == cove.Mark
        }, new { blockedAshore = true, founded = 7, spent = true, berth = 1, persisted = true },
            "An actual cove founding and dock construction require sailing to its anchorage, personal expense and game time.");

        c = Start();
        var date = c.Date;
        Require(c.WaitForTavernNews());
        Invariant("COM-097.trade.wait_tavern_calendar", c.Date.DayNumber - date.DayNumber, 1,
            "Use the real tavern Wait action and observe the game calendar.");
        var report = c.BarmaidLeads().SingleOrDefault(lead => lead.Kind == BarmaidLeadKind.Specialist);
        for (var day = 0; day < 29 && report is null; day++)
        {
            Require(c.WaitForTavernNews());
            report = c.BarmaidLeads().SingleOrDefault(lead => lead.Kind == BarmaidLeadKind.Specialist);
        }
        if (report is null) throw new InvalidOperationException("The tavern fixture found no specialist report.");
        Require(c.RecordTavernLead(report));
        c = Reload(c);
        Require(c.LeavePort());
        var ship = c.State.Vessels.Single(vessel => vessel.Id == report.VesselId);
        c.Take(Lay(c, ship, new Vec2(-900, 0), new Vec2(100, 0)));
        var identified = c.PrizeSpecialist?.Id == report.Passenger;
        var optional = c.State.Officers.All(officer => officer.Id != report.Passenger);
        Require(c.SignSpecialist());
        Require(c.DecidePrize(PrizeFate.LetGo));
        Invariant("COM-054.trade.passenger_invitation", new
        {
            identified, optional, hired = Reload(c).State.Officers.Any(officer => officer.Id == report.Passenger)
        }, new { identified = true, optional = true, hired = true },
            "Follow an actual tavern passenger report into a boarding. Invite the named passenger and release the prize before reloading.");

        c = Start();
        Require(c.LeavePort());
        ship = c.State.Vessels.First(vessel => vessel is { Trade: Trade.Merchant, Nation: Nation.Spain });
        c.Take(Lay(c, ship, new Vec2(-900, 0), new Vec2(100, 0)));
        c.Player.Fit(crew: c.Flagship.MinCrew + c.Spoils!.Ship.Class.MinCrew - 1);
        var shortBlocked = !c.DecidePrize(PrizeFate.Keep).Done;
        c.Player.Fit(crew: c.Flagship.MinCrew + c.Spoils!.Ship.Class.MinCrew);
        var exactAllowed = c.CannotKeep is null;
        var word = c.State.Renown.Word;
        var standing = c.State.Standing[ship.Nation];
        Require(c.DecidePrize(PrizeFate.LetGo));
        Invariant("COM-002.trade.short_handed_capture", new { shortBlocked, exactAllowed }, new { shortBlocked = true, exactAllowed = true },
            "Attempt to keep an actual prize one hand below the combined minimum, then verify the choice at exact staffing.");
        Invariant("COM-007.trade.release_hull", new
        {
            sparedAfloat = c.State.Vessels.Any(vessel => vessel.Id == ship.Id && vessel.Spared),
            wordImproved = c.State.Renown.Word > word,
            standingImproved = c.State.Standing[ship.Nation] > standing,
            prizeNotKept = c.State.Prizes.Count == 0
        }, new { sparedAfloat = true, wordImproved = true, standingImproved = true, prizeNotKept = true },
            "Actually release the captured vessel and compare retained fleet, target state, Word and crown standing.");
    }
}
