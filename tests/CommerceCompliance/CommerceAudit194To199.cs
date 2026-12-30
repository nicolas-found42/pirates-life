using OnTheAccount.Sim;
using OnTheAccount.Tests;

internal static partial class Probe
{
    private static void Audit194To199()
    {
        RecruitDepartureReminder();
        ProvisionsThresholdAndReserve();
        MinorHavenCaptains();
        TavernTopicsAndLimits();
        TavernNewsWindow();
        TavernCourtshipAndWeakEconomy();
        TavernPersonalRecognition();
        WantedShipDirectionsAndStationary();
        SilverConvoyRangeAndBounty();
        TravelerJewelryAndFreeCityReport();
    }

    private static void RecruitDepartureReminder()
    {
        var landsman = new Career(GameData.Rules, 7, difficulty: Difficulty.Landsman);
        Require(Call(landsman, "tortuga"));
        landsman.State.Ports["tortuga"].Men = 20;
        landsman.Player.Fit(crew: landsman.BerthLimit * 2 / 3 - 1);
        var willingBefore = landsman.Willing;
        var crewBefore = landsman.Player.Crew;
        var shown = landsman.NeedsRecruitReminder;
        var cue = landsman.RecruitDepartureReminder;
        var cuePure = landsman.Willing == willingBefore && landsman.Player.Crew == crewBefore;
        Require(landsman.LeavePort());
        var departedIntact = landsman.AtSea && landsman.Player.Crew == crewBefore;

        var able = new Career(GameData.Rules, 7, difficulty: Difficulty.AbleSeaman);
        Require(Call(able, "tortuga"));
        able.State.Ports["tortuga"].Men = 20;
        able.Player.Fit(crew: able.BerthLimit * 2 / 3 - 1);
        var ableQuiet = !able.NeedsRecruitReminder;

        var atTwoThirds = new Career(GameData.Rules, 7, difficulty: Difficulty.Landsman);
        Require(Call(atTwoThirds, "tortuga"));
        atTwoThirds.State.Ports["tortuga"].Men = 20;
        atTwoThirds.Player.Fit(crew: (int)Math.Ceiling(atTwoThirds.BerthLimit * 2.0 / 3.0));
        var twoThirdsQuiet = !atTwoThirds.NeedsRecruitReminder;

        var fewWilling = new Career(GameData.Rules, 7, difficulty: Difficulty.Landsman);
        Require(Call(fewWilling, "tortuga"));
        fewWilling.Player.Fit(crew: fewWilling.BerthLimit * 2 / 3 - 1);
        while (fewWilling.Willing >= Career.RecruitReminderMinWilling)
            fewWilling.State.Ports["tortuga"].Men = Math.Max(0, fewWilling.State.Ports["tortuga"].Men - 1);
        var fourOrLessQuiet = fewWilling.Willing < Career.RecruitReminderMinWilling && !fewWilling.NeedsRecruitReminder;

        Invariant("COM-041.trade.landsman_recruit_reminder", new
        {
            shown,
            namesTavern = cue?.Contains(landsman.Rules.Data.Towns["tortuga"].Tavern, StringComparison.Ordinal) == true,
            cuePure,
            departedIntact,
            ableQuiet,
            twoThirdsQuiet,
            fourOrLessQuiet,
        }, new
        {
            shown = true,
            namesTavern = true,
            cuePure = true,
            departedIntact = true,
            ableQuiet = true,
            twoThirdsQuiet = true,
            fourOrLessQuiet = true,
        }, "Matched Landsman and Able Seaman port departures across the 5-willing and two-thirds berth boundaries.");
    }

    private static void ProvisionsThresholdAndReserve()
    {
        var c = Start();
        c.Player.Fit(crew: 40);
        c.Company.Cargo[Good.Provisions] = 1.49;
        var belowBase = c.LowFoodWarning;
        c.Company.Cargo[Good.Provisions] = 1.5;
        var atBase = c.LowFoodWarning;
        var cooper = Hire(c, Job.Cooper);
        cooper.Skill = 3;
        c.Company.Cargo[Good.Provisions] = 1.22;
        var belowCooper = c.LowFoodWarning;
        c.Company.Cargo[Good.Provisions] = 1.23;
        var atCooper = c.LowFoodWarning;
        Invariant("COM-050.trade.low_food_threshold", new { belowBase, atBase, belowCooper, atCooper },
            new { belowBase = true, atBase = false, belowCooper = true, atCooper = false },
            "Low-food warning threshold at 1.5 months for 40 hands without a cooper and with a skill-three cooper.");

        var market = Start();
        market.Player.Fit(crew: 40);
        market.State.Ports[market.State.InPort!].Purse = 5000;
        market.Company.Cargo[Good.Provisions] = 5;
        market.Company.Cargo[Good.Sugar] = 4;
        var mixedExcludesFood = market.QuoteCargoSale([Good.Provisions, Good.Sugar]).All(sale => sale.Good != Good.Provisions);
        var surplusQuote = market.QuoteProvisionsSurplus();
        Require(market.SellProvisionsSurplus());
        var leftBase = Math.Round(market.Company.Cargo[Good.Provisions], 6);
        var chestAfterBase = market.Company.Chest;
        var blockedAtReserve = !market.SellProvisionsSurplus().Done && market.Company.Chest == chestAfterBase;

        var withCooper = Start();
        withCooper.Player.Fit(crew: 40);
        withCooper.State.Ports[withCooper.State.InPort!].Purse = 5000;
        Hire(withCooper, Job.Cooper).Skill = 3;
        withCooper.Company.Cargo[Good.Provisions] = 3;
        Require(withCooper.SellProvisionsSurplus());
        var leftCooper = Math.Round(withCooper.Company.Cargo[Good.Provisions], 6);

        Invariant("COM-073.trade.provisions_surplus_sale", new
        {
            mixedExcludesFood,
            quotedSurplus = Math.Round(surplusQuote.Tons, 6),
            leftBase,
            blockedAtReserve,
            leftCooper,
        }, new
        {
            mixedExcludesFood = true,
            quotedSurplus = 4.0,
            leftBase = 1.0,
            blockedAtReserve = true,
            leftCooper = 0.82,
        }, "One-month provisions reserve sale leaves exact EatenAMonth for 40 hands (skill 0 and skill 3 cooper) and stays outside mixed cargo sales.");
    }

    private static void MinorHavenCaptains()
    {
        var c = Start();
        var haven = Visit(c, SettlementKind.Haven);
        var home = c.MajorHavenFor(haven) ?? throw new InvalidOperationException("Minor haven had no major home.");
        var active = c.State.Rivals.Where(r => r.Status == RivalStatus.Active && c.RivalShip(r) is not null).Take(2).ToArray();
        if (active.Length < 2) throw new InvalidOperationException("Expected at least two active rivals for COM-066.");
        var present = active[0];
        var away = active[1];
        present.Home = home;
        away.Home = home;
        var presentShip = c.RivalShip(present)!;
        presentShip.Lying = true;
        presentShip.MinorHavenCall = haven.Mark;
        presentShip.To = "baracoa";
        var awayShip = c.RivalShip(away)!;
        awayShip.Lying = false;
        awayShip.MinorHavenCall = null;

        var contacts = c.HavenContacts(haven).Select(r => r.Id).ToHashSet();
        var seated = c.SettlementRivals(haven).Select(r => r.Id).ToHashSet();
        var talkPresent = c.HearSettlementRival(haven, present);
        var talkAway = c.HearSettlementRival(haven, away);
        Invariant("COM-066.trade.haven_present_vs_away_captain", new
        {
            bothAffiliated = contacts.Contains(present.Id) && contacts.Contains(away.Id),
            onlyPresentInTavern = seated.Contains(present.Id) && !seated.Contains(away.Id),
            presentAllowed = talkPresent.Done && talkPresent.Text.Contains(c.PlaceName("baracoa"), StringComparison.Ordinal),
            awayBlocked = !talkAway.Done,
        }, new
        {
            bothAffiliated = true,
            onlyPresentInTavern = true,
            presentAllowed = true,
            awayBlocked = true,
        }, "Minor haven with two affiliated captains: direct passage talk opens only for the ship actually lying at that anchorage.");
    }

    private static void TavernTopicsAndLimits()
    {
        var c = Start();
        Require(Call(c, "antigua"));
        c.State.Ports["antigua"].Heat = 6;
        c.State.Standing[Nation.England] = 10;
        c.Company.Fortune = 5000;
        Require(c.AcceptHonour());

        var serviceBefore = c.BartenderService();
        var courtshipBefore = c.BartenderCourtship();
        var fittingBefore = c.BartenderFitting(Fitting.CleanHull);
        var gearBefore = c.GearOffers().ToArray();
        var willingBefore = c.Willing;
        var guardActive = c.GuardInterceptsTavern;
        var recognitionBefore = c.PendingTavernRecognition();

        Require(c.SettleTavernGuard("leave"));
        var recognized = c.AcknowledgeTavernRecognition();
        var reloaded = Reload(c);

        Invariant("COM-076.trade.repeat_visits_and_independent_flags", new
        {
            guardActive,
            guardSettled = !reloaded.GuardInterceptsTavern && !reloaded.SettleTavernGuard("leave").Done,
            recognitionConsumed = recognitionBefore is not null && recognized == recognitionBefore && reloaded.PendingTavernRecognition() is null,
            servicePreserved = reloaded.BartenderService() == serviceBefore && serviceBefore is not null,
            courtshipPreserved = reloaded.BartenderCourtship() == courtshipBefore && courtshipBefore is not null,
            fittingPreserved = reloaded.BartenderFitting(Fitting.CleanHull) == fittingBefore && fittingBefore is not null,
            gearPreserved = reloaded.GearOffers().SequenceEqual(gearBefore) && gearBefore.Length == 4,
            willingPreserved = reloaded.Willing == willingBefore && willingBefore > 0,
        }, new
        {
            guardActive = true,
            guardSettled = true,
            recognitionConsumed = true,
            servicePreserved = true,
            courtshipPreserved = true,
            fittingPreserved = true,
            gearPreserved = true,
            willingPreserved = true,
        }, "One-time watch and recognition flags settle independently and survive reload without exhausting bartender, traveler or recruiting offers.");

        var topicCareer = Start();
        Require(Call(topicCareer, "tortuga"));
        topicCareer.Company.Cargo[Good.Tobacco] = 4;
        topicCareer.State.Notebook["antigua"] = new Report("antigua", "Packet sloop", (int)topicCareer.Day, 1000, 0, 0, 250,
            "Governor", "", new Dictionary<Good, int> { [Good.Tobacco] = 500 });
        var beforeSave = topicCareer.Save();
        var service = topicCareer.BartenderService();
        var buyer = topicCareer.CargoBuyer();
        var intro = topicCareer.BartenderCourtship();
        var wanted = topicCareer.BartenderWanted();
        var allFittings = Enum.GetValues<Fitting>().Select(topicCareer.BartenderFitting).ToArray();
        var repeatMatch = service == topicCareer.BartenderService()
            && buyer == topicCareer.CargoBuyer()
            && intro == topicCareer.BartenderCourtship()
            && wanted == topicCareer.BartenderWanted()
            && allFittings.SequenceEqual(Enum.GetValues<Fitting>().Select(topicCareer.BartenderFitting));
        Invariant("COM-078.trade.direct_topic_queries", new
        {
            allTopicsAvailable = service is not null && buyer is not null && intro is not null && wanted is not null,
            allElevenFittings = allFittings.Length == 11 && allFittings.All(a => a is not null),
            repeatMatch,
            pure = topicCareer.Save() == beforeSave,
        }, new
        {
            allTopicsAvailable = true,
            allElevenFittings = true,
            repeatMatch = true,
            pure = true,
        }, "Directly query all bartender subjects and all eleven ship fittings twice in one visit without exhausting topics or mutating the save.");
    }

    private static void TavernNewsWindow()
    {
        var c = Start();
        Require(Call(c, "portRoyal"));
        c.State.Notebook.Clear();
        var prices = Career.Goods.ToDictionary(g => g, g => (int)Math.Round(c.Rules.Data.Goods[g].Price));
        string[] origins = ["tortuga", "havana", "baracoa", "antigua", "curacao", "cartagena"];
        for (var i = 0; i < origins.Length; i++)
            c.State.Notebook[origins[i]] = new Report(origins[i], $"Letter {i + 1}", i, 1000, 0, 0, 200, "Gov", "", prices);
        c.State.Notebook["portRoyal"] = new Report("portRoyal", "Local packet", 10, 1000, 0, 0, 200, "Gov", "", prices);
        c.State.Notebook["santiago"] = new Report("santiago", "Your own visit", 10, 1000, 0, 0, 200, "Gov", "", prices);
        var letters = c.Rumours();

        var quake = new DateOnly(1692, 6, 7);
        var thirtyDays = quake.AddDays(30);
        var daysToThirty = thirtyDays.DayNumber - c.Date.DayNumber;
        c.World.Skip(daysToThirty);
        c.State.Calendar = (int)c.Day;
        c.State.Moved = c.Day;
        var atPortRoyalDay30 = c.TavernReport();
        c.State.InPort = "tortuga";
        var atOtherPortDay30 = c.TavernReport();
        c.State.InPort = "portRoyal";
        c.World.Skip(1);
        c.State.Calendar = (int)c.Day;
        c.State.Moved = c.Day;
        var atPortRoyalDay31 = c.TavernReport();

        Invariant("COM-077.trade.letters_and_historical_report_window", new
        {
            letterCount = letters.Count,
            excludesCurrentAndOwnVisit = letters.All(l => !l.Contains("Port Royal", StringComparison.Ordinal) && !l.Contains("Santiago", StringComparison.Ordinal)),
            mostRecentFirst = letters[0].Contains("Letter 6", StringComparison.Ordinal) && letters[3].Contains("Letter 3", StringComparison.Ordinal),
            localReportDay30 = atPortRoyalDay30?.Title == "Port Royal earthquake",
            otherPortExcluded = atOtherPortDay30 is null,
            expiredDay31 = atPortRoyalDay31 is null,
        }, new
        {
            letterCount = 4,
            excludesCurrentAndOwnVisit = true,
            mostRecentFirst = true,
            localReportDay30 = true,
            otherPortExcluded = true,
            expiredDay31 = true,
        }, "Four most recent outside letters exclude current harbour and own visits; location-filtered historical report stays live at 30 days and expires at 31.");
    }

    private static void TavernCourtshipAndWeakEconomy()
    {
        var c = Start();
        Require(Call(c, "antigua"));
        var unmetAdvice = c.BartenderCourtship();

        var closedCareer = Start();
        Require(Call(closedCareer, "tortuga"));
        foreach (var contact in closedCareer.Rules.Data.Partners.Where(p => closedCareer.Town(p.Port).Haven))
            closedCareer.State.Partners.Add(new Partner { Id = contact.Id, Relationship = Relationship.Acquaintance });
        foreach (var nation in Career.Crowns) closedCareer.State.Standing[nation] = -100;
        var unavailableAdvice = closedCareer.BartenderCourtship();

        var committed = Start();
        Require(Call(committed, "tortuga"));
        var partner = committed.Rules.Data.Partners.First(p => !committed.Town(p.Port).Haven && committed.IsActivePort(p.Port));
        committed.State.Partners.Add(new Partner { Id = partner.Id, Relationship = Relationship.Partners });
        var openPartnerAdvice = committed.BartenderCourtship();
        committed.State.Standing[committed.RulerOf(partner.Port)] = -100;
        var closedPartnerAdvice = committed.BartenderCourtship();

        Invariant("COM-081.trade.introduction_priority_and_access", new
        {
            unmetSuggestsOpenPort = unmetAdvice?.Port is { } p && c.Refusal(p) is null,
            unavailableExplained = unavailableAdvice?.Port is null && unavailableAdvice?.Text.Contains("open", StringComparison.OrdinalIgnoreCase) == true,
            committedPrioritized = openPartnerAdvice?.Port == partner.Port && openPartnerAdvice.Text.Contains(partner.Name, StringComparison.Ordinal),
            closedPartnerExplained = closedPartnerAdvice?.Port == partner.Port && closedPartnerAdvice.Text.Contains("closed", StringComparison.OrdinalIgnoreCase),
        }, new
        {
            unmetSuggestsOpenPort = true,
            unavailableExplained = true,
            committedPrioritized = true,
            closedPartnerExplained = true,
        }, "Introductions distinguish committed partners (with closed-harbour access guidance), nearest open unmet contacts, and unavailable closed-port contacts.");

        var econ = Start();
        Require(Call(econ, "portRoyal"));
        econ.State.Missions.RemoveAll(m => m.State == Progress.Offered);
        econ.State.Ports["portRoyal"].Men = 0;
        econ.Player.Fit(1, 1, guns: econ.Flagship.Guns);
        econ.State.Ports["portRoyal"].Wealth = 60;
        var atSixty = econ.BartenderService()!;
        econ.State.Ports["portRoyal"].Wealth = 59;
        var belowSixty = econ.BartenderService()!;
        econ.State.Ports["portRoyal"].Wealth = 50;
        econ.State.Ports["portRoyal"].Men = 20;
        var priorityPreserved = econ.BartenderService()!;

        Invariant("COM-082.trade.weak_economy_governor_hint", new
        {
            ordinaryAtSixty = atSixty.Text.Contains("provisions", StringComparison.OrdinalIgnoreCase) && !atSixty.Text.Contains("governor", StringComparison.OrdinalIgnoreCase),
            governorHintBelowSixty = belowSixty.Text.Contains("governor", StringComparison.OrdinalIgnoreCase) && belowSixty.Text.Contains("provisions", StringComparison.OrdinalIgnoreCase),
            higherPriorityKept = priorityPreserved.Text.Contains("hands", StringComparison.OrdinalIgnoreCase),
        }, new
        {
            ordinaryAtSixty = true,
            governorHintBelowSixty = true,
            higherPriorityKept = true,
        }, "Major crown town local advice adds a governor-related hint below 60 wealth when no higher-priority service applies, preserving priority advice.");
    }

    private static void TavernPersonalRecognition()
    {
        var c = Start();
        Require(Call(c, "portRoyal"));
        var quietStart = c.PendingTavernRecognition() is null;
        c.State.Standing[Nation.England] = 10;
        c.Company.Fortune = 5000;
        Require(c.AcceptHonour());
        var promoSeen = c.PendingTavernRecognition();
        var promoAck = c.AcknowledgeTavernRecognition();
        var afterPromo = Reload(c);
        var noPromoRepeat = afterPromo.PendingTavernRecognition() is null;

        afterPromo.Company.Fortune = 500_000;
        var topTenSeen = afterPromo.PendingTavernRecognition();
        var topTenAck = afterPromo.AcknowledgeTavernRecognition();
        var afterTopTen = Reload(afterPromo);
        var noTopTenRepeat = afterTopTen.PendingTavernRecognition() is null;
        var serviceStillOpen = afterTopTen.BartenderService() is not null;

        Invariant("COM-095.trade.one_time_milestone_recognition", new
        {
            quietStart,
            promoRecognized = promoSeen is not null && promoAck == promoSeen && promoAck.Contains("Privateer", StringComparison.Ordinal),
            noPromoRepeat,
            topTenRecognized = topTenSeen is not null && topTenAck == topTenSeen && topTenAck.Contains("Top Ten", StringComparison.Ordinal),
            noTopTenRepeat,
            serviceStillOpen,
        }, new
        {
            quietStart = true,
            promoRecognized = true,
            noPromoRepeat = true,
            topTenRecognized = true,
            noTopTenRepeat = true,
            serviceStillOpen = true,
        }, "Promotion and Top Ten rank improvement each fire one-time tavern recognition, persist as consumed across reload, and preserve service advice.");
    }

    private static void WantedShipDirectionsAndStationary()
    {
        static (Career Career, string Id, Vessel Ship) SeedFled(string from, string to, double ageDays)
        {
            var c = Start();
            Require(Call(c, "tortuga"));
            c.Pass(5);
            var id = c.Rules.Data.Fugitives.Keys.First();
            var dossier = c.Rules.Data.Fugitives[id];
            var kind = c.Rules.Ships["sloop"];
            var path = c.Rules.Chart.RouteFrom(c.Rules.Chart.Places[from], to);
            var vessel = new Vessel
            {
                Id = c.State.NextVessel++, Name = dossier.Ship, Kind = "sloop", Nation = Nation.Pirates, Trade = Trade.Merchant, Temper = "cautious",
                From = from, To = to, Position = path[0], Way = path, Along = 40, Cargo = [], Gold = 0,
                Crew = kind.MinCrew + 5, Guns = 2, Hull = 1, Sails = .8, SailsOn = Math.Max(0, c.Day - ageDays), Lying = false, Ship = -1,
            };
            c.State.Vessels.Add(vessel);
            c.State.Fugitives[id] = new Fugitive
            {
                Id = id, Opened = Math.Max(0, c.Day - ageDays - 1), HidingPlace = 0, EscapeExit = FugitiveExit.NorthGate,
                PaidWitness = null, Status = FugitiveStatus.Fled, Vessel = vessel.Id, HidingPort = from,
                Heard = [FugitiveWitness.Lamplighter, FugitiveWitness.Hawker, FugitiveWitness.WharfClerk],
            };
            return (c, id, vessel);
        }

        var inbound = SeedFled("baracoa", "tortuga", 2);
        var inboundLead = inbound.Career.BartenderWantedLeads().Single(a => a.Text.Contains(inbound.Ship.Name, StringComparison.Ordinal));
        Invariant("COM-083.trade.inbound_wanted_ship", new
        {
            inboundWorded = inboundLead.Text.Contains("inbound here", StringComparison.OrdinalIgnoreCase),
            namesOrigin = inboundLead.Text.Contains("Baracoa", StringComparison.Ordinal),
            elapsedTwoDays = inboundLead.Text.Contains("2 days ago", StringComparison.Ordinal),
            matchesDestination = inboundLead.Port == "tortuga" && inbound.Career.FugitivePursuits.Single().To == "tortuga",
        }, new
        {
            inboundWorded = true,
            namesOrigin = true,
            elapsedTwoDays = true,
            matchesDestination = true,
        }, "Fleeing fugitive bound for the current harbour reports inbound approach, origin port and elapsed days.");

        var departed = SeedFled("tortuga", "baracoa", 2);
        var departedLead = departed.Career.BartenderWantedLeads().Single(a => a.Text.Contains(departed.Ship.Name, StringComparison.Ordinal));
        Invariant("COM-084.trade.departed_wanted_ship", new
        {
            sailedFromHere = departedLead.Text.Contains("sailed from here 2 days ago", StringComparison.OrdinalIgnoreCase),
            namesDestination = departedLead.Text.Contains("Baracoa", StringComparison.Ordinal),
            hasDirection = departedLead.Text.Contains("heading ", StringComparison.OrdinalIgnoreCase),
            matchesRoute = departedLead.Port == "baracoa" && departed.Career.FugitivePursuits.Single().From == "tortuga",
        }, new
        {
            sailedFromHere = true,
            namesDestination = true,
            hasDirection = true,
            matchesRoute = true,
        }, "Fleeing fugitive who sailed from the current harbour two days ago reports elapsed days, compass direction and destination.");

        var distant = Start();
        Require(Call(distant, "tortuga"));
        var invId = distant.Rules.Data.Fugitives.Keys.First();
        distant.State.Fugitives[invId] = new Fugitive
        {
            Id = invId, Opened = distant.Day, HidingPlace = 0, EscapeExit = FugitiveExit.NorthGate,
            PaidWitness = null, Status = FugitiveStatus.Investigating, HidingPort = "portRoyal",
        };
        var invLead = distant.BartenderWantedLeads().Single(a => a.Port == "portRoyal");
        var here = distant.Rules.Chart.Places["tortuga"];
        foreach (var rival in distant.State.Rivals.Where(r => r.Status == RivalStatus.Active).Take(6))
            if (distant.RivalShip(rival) is { } rShip) rShip.Position = here + new Vec2(100, 0);
        var rivalCount = distant.RivalRumours(RivalClueSource.Tavern).Count();
        Invariant("COM-085.trade.stationary_investigation_and_rival_rumors", new
        {
            stationaryNamed = invLead.Text.Contains("stationary ashore", StringComparison.OrdinalIgnoreCase) && invLead.Text.Contains("Port Royal", StringComparison.Ordinal),
            namesWitnesses = invLead.Text.Contains("witnesses", StringComparison.OrdinalIgnoreCase),
            rivalCapFour = rivalCount == 4,
        }, new
        {
            stationaryNamed = true,
            namesWitnesses = true,
            rivalCapFour = true,
        }, "Active investigation names its stationary distant hiding port while tavern rival rumors remain a separate list capped at four.");
    }

    private static void SilverConvoyRangeAndBounty()
    {
        var c = Start();
        Require(Call(c, "santiago"));
        var origin = c.Rules.Chart.Places["santiago"];
        var merchants = c.State.Vessels.Where(v => v.Nation == Nation.Spain && v.Trade == Trade.Merchant).Take(2).ToArray();
        var escort = c.State.Vessels.First(v => v.Nation == Nation.Spain && v.Trade == Trade.Warship);
        var group = merchants.Append(escort).ToArray();
        c.State.SilverConvoy = new SilverConvoy
        {
            Year = c.Date.Year, GatheringPort = "santiago", DeparturePort = "havana",
            Transports = merchants.Select(v => v.Id).ToList(), Escort = escort.Id,
            Leg = SilverConvoyLeg.Coasting, Stops = ["santiago", "havana"], StopIndex = 1,
        };
        c.State.LastSilverConvoyYear = c.Date.Year;
        foreach (var vessel in group)
        {
            vessel.From = "santiago";
            vessel.To = "havana";
            vessel.Lying = false;
            vessel.Way = [origin, c.Rules.Chart.Places["havana"]];
            vessel.Position = origin + new Vec2(2301, 0);
        }
        var blockedOutside = c.CannotAskAboutSilverConvoy is not null && !c.AskAboutSilverConvoy().Done && c.SilverConvoyLead is null;

        group[0].Position = origin + new Vec2(2299, 0);
        var openInside = c.CannotAskAboutSilverConvoy is null;
        Require(c.AskAboutSilverConvoy());
        var lead = c.SilverConvoyLead;
        Invariant("COM-093.trade.silver_convoy_range_boundary", new
        {
            blockedOutside,
            openInside,
            routeMatches = lead?.From == "santiago" && lead.To == "havana",
            shipCountMatches = lead?.Ships == 3,
        }, new
        {
            blockedOutside = true,
            openInside = true,
            routeMatches = true,
            shipCountMatches = true,
        }, "Explicit silver convoy lead is unavailable at 2301 m and records matching route and ship count at 2299 m.");

        var bountyCareer = Start();
        Require(Call(bountyCareer, "tortuga"));
        foreach (var vessel in bountyCareer.State.Vessels) vessel.Lying = true;
        var neutralQuiet = bountyCareer.Bounty(Nation.Spain) == 0 && bountyCareer.TavernBountyWarning() is null;
        bountyCareer.State.Standing[Nation.Spain] = -60;
        bountyCareer.State.Standing[Nation.France] = -80;
        var spainBounty = bountyCareer.Bounty(Nation.Spain);
        var franceBounty = bountyCareer.Bounty(Nation.France);
        var warning = bountyCareer.TavernBountyWarning();
        Invariant("COM-094.trade.hostile_bounty_discovery", new
        {
            neutralQuiet,
            bountiesActive = spainBounty > 0 && franceBounty > spainBounty,
            warningNamesWorst = warning is not null && warning.Contains("France", StringComparison.Ordinal)
                && warning.Contains($"{franceBounty:N0}", StringComparison.Ordinal)
                && warning.Contains("Ship’s papers", StringComparison.Ordinal),
            barmaidStillVesselOnly = bountyCareer.BarmaidLeads().Count == 0,
        }, new
        {
            neutralQuiet = true,
            bountiesActive = true,
            warningNamesWorst = true,
            barmaidStillVesselOnly = true,
        }, "Hostile bounties remain readable in records and the tavern warns of the highest hostile bounty while keeping barmaid leads vessel-only.");
    }

    private static void TravelerJewelryAndFreeCityReport()
    {
        var plain = Start();
        var courting = Start();
        var contact = plain.Rules.Data.Partners.First(p => plain.IsActivePort(p.Port));
        Require(Call(plain, contact.Port));
        Require(Call(courting, contact.Port));
        courting.State.Partners.Add(new Partner { Id = contact.Id, Relationship = Relationship.Courtship });
        var plainOffers = plain.GearOffers().Select(o => (o.Kind, o.Tier, o.Price)).ToArray();
        var courtingOffers = courting.GearOffers().Select(o => (o.Kind, o.Tier, o.Price)).ToArray();
        var jewelryEventuallyAppears = false;
        for (var m = 0; m < 17; m++)
        {
            if (plain.GearOffers().Any(o => o.Kind == Gear.Jewelry))
            {
                jewelryEventuallyAppears = true;
                break;
            }
            NextMonth(plain);
        }
        Invariant("COM-099.trade.deterministic_rotation_no_courtship_override", new
        {
            identicalStock = plainOffers.SequenceEqual(courtingOffers) && plainOffers.Length == 4,
            jewelryEventuallyAppears,
        }, new
        {
            identicalStock = true,
            jewelryEventuallyAppears = true,
        }, "Matched town and month with and without active courtship produce identical deterministic equipment stock while Jewelry appears on schedule.");

        var c = Start();
        Require(Call(c, "tortuga"));
        c.State.Notebook.Clear();
        var target = c.TravelerCityReportPort() ?? throw new InvalidOperationException("No unreported remote port offered.");
        var purseBefore = c.Purse;
        var reply = c.AcceptTravelerCityReport();
        var reloaded = Reload(c);
        var repeatBlocked = reloaded.TravelerCityReportPort() is null && !reloaded.AcceptTravelerCityReport().Done;

        var minor = Start();
        var site = Visit(minor, SettlementKind.European);
        minor.State.Notebook.Clear();
        var nearest = minor.NearestHarbourTo(site.Mark);
        var minorPurse = minor.Purse;
        var minorNews = minor.AskSettlementNews();
        Invariant("COM-103.trade.traveler_free_city_report", new
        {
            offeredRemote = target != "tortuga" && reply.Done,
            freeCharge = c.Purse == purseBefore,
            markedOnlyTarget = c.State.Notebook.Keys.SequenceEqual([target]),
            repeatBlocked,
            minorNamesNearestAndFree = minorNews.Done && minorNews.Text.Contains(minor.PlaceName(nearest), StringComparison.Ordinal)
                && minor.Purse == minorPurse && minor.State.Notebook.ContainsKey(nearest),
        }, new
        {
            offeredRemote = true,
            freeCharge = true,
            markedOnlyTarget = true,
            repeatBlocked = true,
            minorNamesNearestAndFree = true,
        }, "Traveler shares one free remote city report per market-month marking only that city at zero gold, and minor taverns share free nearest-harbour news.");
    }
}
