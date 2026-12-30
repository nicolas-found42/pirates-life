using OnTheAccount.Sim;

internal static partial class Probe
{
    private static void Story()
    {
        AccountWitnesses();
        FugitiveCases();
        LostCity();
        Rescue();
    }

    private static void AccountWitnesses()
    {
        var c = Start(23);
        var optional = !c.Investigating;
        Require(c.OpenAccount());
        Invariant("QST-001.trade.open_account", new
        {
            optional,
            opened = c.Investigating,
            dossiers = c.State.Account.Hunts.Count,
            repeatRejected = !c.OpenAccount().Done
        }, new { optional = true, opened = true, dossiers = 5, repeatRejected = true },
            "New live career opens Good Intent investigation by requesting the dossier in port.");
        foreach (var subscriber in new[] { Subscriber.Insurer, Subscriber.Banker })
        {
            Require(Call(c, c.AccountDestination(subscriber)!));
            Require(c.Pursue(subscriber, "witness"));
            Require(c.Pursue(subscriber, "safeguard"));
            if (c.Pursue(subscriber, "safeguard").Done)
                throw new InvalidOperationException("The same witness could be safeguarded twice.");
            c = Reload(c);
        }
        var outcomes = c.AccountWitnessOutcomes.ToArray();
        Invariant("QST-002.trade.saved_witness_outcomes", new { distinct = outcomes.Distinct().Count(), verdicts = c.AccountPages },
            new { distinct = 2, verdicts = 0 }, "Both actual witness safeguards completed, reloaded and counted independently of verdicts.");
        c.Company.Chest += 500;
        Require(c.Retire());
        c = Reload(c);
        Invariant("QST-007.trade.unfinished_retirement", new
        {
            ending = c.State.Account.Ending.ToString(),
            recorded = outcomes.Count(outcome => c.Epilogue!.Lines.Contains(outcome))
        }, new { ending = "Unfinished", recorded = 2 }, "Retire with two witnesses secured and no verdict; reopen the retirement save.");
    }

    private static void FugitiveCases()
    {
        var (c, fugitive) = Investigate(7);
        c = Reload(c);
        fugitive = c.FugitiveCasesKnown.Single();
        var duplicateBlocked = !c.SearchForFugitive(fugitive, FugitiveWitness.WharfClerk,
            FugitiveExit.FishSteps, FugitiveExit.FishSteps).Done;
        var (witness, exits) = Corroborate(c, fugitive);
        Require(c.SearchForFugitive(fugitive, witness, exits[0], exits[1]));
        Invariant("QST-020.trade.witness_arrest", new
        {
            duplicateBlocked,
            caught = c.HasCaughtFugitive,
            status = fugitive.Status.ToString()
        }, new { duplicateBlocked = true, caught = true, status = "Caught" },
            "Question all witnesses in the hiding town, reload, reject duplicated exits, and act on independently corroborating clues.");

        Require(Call(c, c.FugitivePort(fugitive)));
        var bounty = c.FugitiveBounty(fugitive);
        var chest = c.Company.Chest;
        Require(c.ResolveFugitive(fugitive, "hand-in"));
        Invariant("QST-022.trade.bounty_settlement", new
        {
            matched = Math.Abs(c.Company.Chest - chest - bounty) < 1e-8,
            repeatRejected = !c.ResolveFugitive(fugitive, "hand-in").Done
        }, new { matched = true, repeatRejected = true }, "Return a caught fugitive and compare actual paid bounty against the live case quote.");

        (c, fugitive) = Enumerable.Range(1, 29).Select(seed => Investigate((ulong)seed))
            .First(entry => entry.Fugitive.PaidWitness is not null);
        (_, exits) = Corroborate(c, fugitive);
        Require(c.SearchForFugitive(fugitive, fugitive.PaidWitness!.Value, exits[0], exits[1]));
        var original = c.FugitivePursuits.Single();
        c = Reload(c);
        var vessel = c.FugitivePursuits.Single();
        Require(c.LeavePort());
        var at = c.Rules.Chart.Clear(vessel.Position + new Vec2(-65, 0));
        var hull = Lay(c, vessel, at, new Vec2(65, 0));
        c.Take(hull);
        fugitive = c.FugitiveCasesKnown.Single();
        Require(c.ResolveFugitive(fugitive, "recruit"));
        Invariant("QST-021.trade.sea_pursuit", new
        {
            sameVessel = vessel.Id == original.Id,
            c.HasCaughtFugitive,
            pursuitEnded = !c.FugitivePursuits.Any(),
            recruited = Reload(c).State.Officers.Single().Id == fugitive.Id
        }, new { sameVessel = true, HasCaughtFugitive = true, pursuitEnded = true, recruited = true },
            "Following a paid witness opens a real fugitive pursuit; encounter capture changes that same case and the recruited fugitive survives reload.");
    }

    private static (Career Career, Fugitive Fugitive) Investigate(ulong seed)
    {
        var c = Start(seed);
        Require(c.OpenFugitiveCase(c.FugitiveLeads.Single().Id));
        var warrant = c.FugitiveCasesKnown.Single();
        Require(Call(c, c.FugitiveHidingPort(warrant)));
        foreach (var witness in Enum.GetValues<FugitiveWitness>())
            Require(c.QuestionFugitiveWitness(warrant, witness));
        return (c, warrant);
    }

    private static (FugitiveWitness Witness, FugitiveExit[] Exits) Corroborate(Career c, Fugitive warrant)
    {
        var claims = c.FugitiveClues(warrant).GroupBy(clue => clue.Place).Single(group => group.Count() >= 2);
        var exits = Enum.GetValues<FugitiveExit>().Where(exit =>
            claims.Any(clue => clue.Testimony.Contains(Career.ExitName(exit), StringComparison.OrdinalIgnoreCase))).ToArray();
        if (exits.Length != 2) throw new InvalidDataException("Expected two named exits from corroborated testimony.");
        return (claims.First().Witness, exits);
    }

    private static void LostCity()
    {
        var c = Start(19);
        c.Company.Fortune = 4000;
        var city = c.LostCities[0];
        var catalogue = c.LostCities.Select(entry => entry.Name).ToArray();
        Invariant("QST-062.trade.catalog", catalogue, new[] { "Cíbola", "El Dorado", "The Lost Aztec City", "The Lost Incan City" },
            "Named cities generated during the real seeded career setup.");
        var first = Visit(c, SettlementKind.Village);
        var before = c.Purse;
        Require(c.AskSettlementForLostCity(first));
        var firstCost = before - c.Purse;
        Require(c.LeaveSettlement());
        var otherVillage = c.Settlements.First(site => site.Kind == SettlementKind.Village && site != first);
        c.Stand(c.Rules.Chart.Aim(otherVillage.Mark), 0);
        Require(c.VisitSettlement(otherVillage));
        c.State.Equipment[Gear.Artifact] = 1;
        Require(c.AskSettlementForLostCity(otherVillage));
        Require(c.LeaveSettlement());
        var partial = c.CitySearchSites(city).ToArray();
        var wrong = partial.First(mark => mark != city.Mark);
        c.Stand(c.Rules.Chart.Aim(wrong), 0);
        Require(c.SearchCityApproach(city, wrong, followRidge: true));
        c = Reload(c);
        city = c.LostCities[0];
        Invariant("QST-030.trade.partial_search", new
        {
            pieces = city.Pieces.Count,
            plausible = partial.Length,
            ruledOut = city.SearchedApproaches.Contains(wrong),
            repeatRejected = !c.SearchCityApproach(city, wrong, followRidge: true).Done
        }, new { pieces = 2, plausible = 7, ruledOut = true, repeatRejected = true },
            "Two earned fragments reveal plausible landings. A failed ridge search marks the landing and survives save/reload.");

        var mission = c.Settlements.First(s => s.Kind == SettlementKind.Mission);
        c.Stand(c.Rules.Chart.Aim(mission.Mark), 0);
        Require(c.VisitSettlement(mission));
        c.State.Equipment[Gear.Relic] = 1;
        before = c.Purse;
        Require(c.AskSettlementForLostCity(mission));
        var missionCost = before - c.Purse;
        Require(c.LeaveSettlement());
        Require(Call(c, "kalinago"));
        Require(c.AskIndependentPortForLostCity());
        Invariant("QST-029.trade.informant_routes", new
        {
            firstCost,
            missionCost,
            pieces = city.Pieces.Count,
            informants = c.LostCityPieces(city).Select(p => p.Informant).Distinct().Count()
        }, new { firstCost = 150, missionCost = 0, pieces = 4, informants = 4 },
            "Actual acquisition at two chiefs, a mission and Kalinago, with distinct saved informant records.");

        Require(c.LeavePort());
        c.Stand(c.Rules.Chart.Aim(city.Mark), 0);
        var chest = c.Company.Chest;
        Require(c.SearchCityApproach(city, city.Mark, followRidge: true));
        var payout = c.Company.Chest - chest;
        Invariant("QST-031.trade.discovery_record", new
        {
            found = Reload(c).LostCities[0].Discovered,
            ceremony = c.Ceremonies.Any(record => record.Kind == CeremonyKind.LostCity && record.Title.Contains(city.Name))
        }, new { found = true, ceremony = true }, "Actual ridge discovery updates world, chest and durable ceremony records.");
        Invariant("QST-032.trade.cibola_payout", payout, 12000, "Actual amount credited to the chest on Cíbola discovery.");
    }

    private static void Rescue()
    {
        var c = Start(29);
        var contact = c.Rules.Data.Partners.Single(p => p.Id == "reid");
        Require(Call(c, contact.Port));
        c.State.Ports[contact.Port].Visits = Math.Max(2, c.State.Ports[contact.Port].Visits);
        c.Company.Fortune = 6500;
        Require(c.ChoosePartner(contact, "meet"));
        Require(c.ChoosePartner(contact, contact.Preference == Confidence.Kept ? "private" : "public"));
        Require(c.ChoosePartner(contact, "gift"));
        Require(Call(c, contact.Correspondent));
        c.Company.Cargo[contact.FavourGood] = contact.FavourTons;
        Require(c.ChoosePartner(contact, "favour"));
        Require(Call(c, contact.Port));
        if (c.PartnerChoices(contact).Any(choice => choice.Key == "invitation" && choice.Closed is null))
            Require(c.ChoosePartner(contact, "invitation"));
        Require(c.ChoosePartner(contact, "court"));
        Require(c.TriggerKidnapping(contact));
        var ship = c.MendozaVessel ?? throw new InvalidOperationException("Mendoza's pursuit has no vessel.");
        for (var day = 0; day < 60 && !ship.Lying; day++) c.Pass(1);
        var address = c.RescueShorePort ?? throw new InvalidOperationException("Mendoza did not open the shore rescue.");
        var landed = Reload(c);
        Require(Call(landed, address));
        var before = landed.Company.Fortune;
        var expected = landed.Company.Chest;
        Require(landed.RescueAshore(true));
        Invariant("QST-016.trade.shore_rescue", new
        {
            paid = before - landed.Company.Fortune,
            prize = landed.Company.Chest - expected,
            rescued = landed.WasPartnerRescued(contact),
            repeatRejected = !landed.RescueAshore(true).Done
        }, new { paid = 180, prize = 1500, rescued = true, repeatRejected = true },
            "Mendoza's live ship arrives, shore opportunity survives save/reload, and the watch settles one paid rescue.");
        Require(Call(landed, contact.Port));
        Require(landed.ChoosePartner(contact, "reunion"));
        Invariant("QST-017.trade.reunion_fragment", new
        {
            pieces = Reload(landed).LostCities.First().Pieces.Count,
            repeatRejected = !landed.ChoosePartner(contact, "reunion").Done
        }, new { pieces = 1, repeatRejected = true }, "Live reunion at the rescued partner's home and one-time grant persisted in saves.");
    }
}
