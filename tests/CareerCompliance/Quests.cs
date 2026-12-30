using OnTheAccount.Sim;
using OnTheAccount.Tests;

namespace CareerCompliance;

internal static partial class Probe
{
    private static IEnumerable<Observation> QuestCareers() =>
        RelationshipQuests().Concat(AccountQuests()).Concat(WreckQuests()).Concat(LegacySources())
            .Concat(CacheAndCoveQuests());

    private static IEnumerable<Observation> RelationshipQuests()
    {
        var c = new Career(GameData.Rules, 7);
        c.State.Peace = double.MaxValue;
        var contact = c.Rules.Data.Partners.Single(p => p.Id == "vale");
        c.Company.Fortune = 6500;
        Done(c.ChoosePartner(contact, "meet"));
        yield return new("QST-008.career.tortuga-introduction", null,
            new[] { c.PartnerStatus(contact).HasValue, c.KnownPartners.Contains(contact), c.PartnersHere.Contains(contact) },
            "Use the real introductory choice at Tortuga. Its contact becomes known in the dossier independently of a commission.",
            new[] { true, true, true });
        Done(c.ChoosePartner(contact, "private"));
        var initiallyClosed = !c.ChoosePartner(contact, "court").Done;
        Done(c.ChoosePartner(contact, "gift"));
        c.Company.Cargo[contact.FavourGood] = contact.FavourTons;
        var wrongPort = !c.ChoosePartner(contact, "favour").Done;
        Call(c, contact.Correspondent);
        Done(c.ChoosePartner(contact, "favour"));
        var cargoLeft = c.Company.Cargo[contact.FavourGood];
        Call(c, contact.Port);
        var invitation = c.PartnerChoices(contact).Single(a => a.Key == "invitation");
        var openWithTitle = Reopen(c);
        openWithTitle.With(openWithTitle.RulerOf(openWithTitle.InvitationPort(contact))).Rank = 1;
        Done(openWithTitle.ChoosePartner(contact, "court"));
        var before = c.Day;
        Done(c.ChoosePartner(contact, "invitation"));
        var interval = c.Day - before;
        Done(c.ChoosePartner(contact, "court"));
        yield return new("QST-009.career.courtship-two-entry-routes", null,
            new object[] { initiallyClosed, invitation.Closed is null, Math.Round(interval, 6),
                openWithTitle.PartnerStatus(contact)?.ToString() ?? "absent", c.PartnerStatus(contact)?.ToString() ?? "absent" },
            "Branch a prepared relationship into courtship via a recognized title or by actually arranging the private meeting. Compare courtship state and the meeting delay.",
            new object[] { true, true, 1, "Courtship", "Courtship" });
        yield return new("QST-060.career.courtship-uses-correspondent-cargo", null,
            new object[] { wrongPort, cargoLeft, c.PartnerStatus(contact)?.ToString() ?? "absent" },
            "After building confidence and giving a keepsake, the offered goods cannot be delivered at the home port but are accepted by the actual correspondent.",
            new object[] { true, 0, "Courtship" });

        Call(c, contact.Correspondent);
        Done(c.ChoosePartner(contact, "write"));
        c.Pass(Math.Ceiling(c.PartnerRecord(contact)!.LetterDue - c.Day));
        Done(c.ChoosePartner(contact, "read"));
        Call(c, contact.Port);
        c.Pass(7);
        var disputeBranches = new List<double[]>();
        foreach (var decision in new[] { "dispute-face", "dispute-negotiate", "dispute-leave" })
        {
            var branch = Reopen(c);
            var purse = branch.Purse;
            var heat = branch.State.Ports[contact.Port].Heat;
            Done(branch.ChoosePartner(contact, decision));
            disputeBranches.Add([purse - branch.Purse, branch.State.Ports[contact.Port].Heat - heat]);
        }
        yield return new("QST-012.career.dispute-terms", null, disputeBranches,
            "Reopen the same active dispute three times, exercise each real choice and compare purse and local heat deltas.",
            new[] { new[] { 0, 8 }, new[] { 90, 0 }, new[] { 0, 0 } });

        var previousGovernor = c.State.Ports[contact.Port].Governor;
        c.State.Ports[contact.Port].Governor = "The incoming harbour keeper";
        Done(c.ChoosePartner(contact, "dispute-negotiate"));
        Call(c, contact.Port);
        c = Reopen(c);
        yield return new("QST-015.career.contact-survives-new-governor", null,
            new[] { c.TrustedPartnerName == contact.Name, c.Log.Any(line =>
                line.Text.Contains(previousGovernor, StringComparison.Ordinal)
                && line.Text.Contains("The incoming harbour keeper", StringComparison.Ordinal)
                && line.Text.Contains(contact.Name, StringComparison.Ordinal)) },
            "Seed a different governor while the port contact is active, return through the harbor transition and reopen the career. The dossier records the new officeholder and retains trust.",
            new[] { true, true });

        Done(c.ChoosePartner(contact, "help"));
        Done(c.ChoosePartner(contact, "commit"));
        Done(c.ChoosePartner(contact, "expedition-lead"));
        c = Reopen(c);
        yield return new("QST-037.career.trusted-contact-city-fragment", null,
            new[] { c.LostCities.Count(city => city.Informants.Contains($"contact:{contact.Id}")),
                c.ChoosePartner(contact, "expedition-lead").Done ? 1 : 0 },
            "Resolve the contact's crisis, commit and request an expedition lead. The fragment is stored against the actual contact and cannot be collected a second time after reopening.",
            new[] { 1, 0 });

        Done(c.OpenAccount());
        c.State.Account.Hunts[Subscriber.Insurer].Witness = true;
        var trustedCost = c.Purse;
        Done(c.Pursue(Subscriber.Insurer, "proof"));
        var ordinary = new Career(GameData.Rules, 7);
        Done(ordinary.OpenAccount());
        ordinary.State.Account.Hunts[Subscriber.Insurer].Witness = true;
        var ordinaryCost = ordinary.Purse;
        Done(ordinary.Pursue(Subscriber.Insurer, "proof"));
        yield return new("QST-061.career.trusted-witness-waives-proof-price", null,
            new[] { ordinaryCost - ordinary.Purse, trustedCost - c.Purse },
            "Buy sworn proof through the actual account action at Tortuga with and without the trusted local contact.",
            new[] { 180, 0 });

        var rescue = Reopen(openWithTitle);
        var plunder = rescue.Company.Chest;
        Done(rescue.TriggerKidnapping(contact));
        var deliver = Reopen(rescue);
        rescue.Lose(rescue.MendozaVessel ?? throw new InvalidOperationException("Missing Mendoza ship."));
        deliver.Lose(deliver.MendozaVessel ?? throw new InvalidOperationException("Missing Mendoza ship."), byPlayer: true);
        yield return new("QST-038.career.mendoza-loss-credit", null,
            new object[] { rescue.WasPartnerRescued(contact), rescue.Company.Chest - plunder,
                deliver.WasPartnerRescued(contact), deliver.Company.Chest - plunder, rescue.ActiveKidnapping is null, deliver.ActiveKidnapping is null },
            "Branch the same active kidnapping across a third-party sunk hull and a player-credit sinking. The actual outcome changes the rescue flag and bounty.",
            new object[] { false, 0, true, 1500, true, true });
    }

    private static IEnumerable<Observation> AccountQuests()
    {
        var c = new Career(GameData.Rules, 7);
        Done(c.OpenAccount());
        for (var i = 0; i < 4; i++) StageAccountPage(c, (Subscriber)i, SubscriberVerdict.Expose);
        var hidden = c.AccountDestination(Subscriber.Signature) is null;
        var evidence = c.SignatureRefugeEvidence().ToArray();
        Done(c.Pursue(Subscriber.Signature, "captain"));
        var witnessPort = c.AccountDestination(Subscriber.Signature);
        if (witnessPort is null) throw new InvalidOperationException("The signed evidence did not surface a port.");
        Call(c, witnessPort);
        Done(c.Pursue(Subscriber.Signature, "witness"));
        yield return new("QST-005.career.signed-evidence-reveals-refuge", null,
            new object[] { hidden, evidence.Length, c.State.Account.Identified, c.AccountDestination(Subscriber.Signature) is not null },
            "Open the inquiry, stage four validated witness outcomes and identify the signer through the real account action. Follow the newly revealed route and hear the next witness.",
            new object[] { true, 2, true, true });

        var prices = new List<double>();
        for (var backing = 0; backing <= 3; backing++)
        {
            foreach (var remedy in new[] { AccountEnding.Pardon, AccountEnding.Blackmail })
            {
                var branch = new Career(GameData.Rules, 7);
                branch.Company.Fortune = 6000;
                Done(branch.OpenAccount());
                branch.State.Account.Identified = true;
                foreach (var id in Enum.GetValues<Subscriber>())
                {
                    var supporting = remedy == AccountEnding.Pardon ? SubscriberVerdict.Expose : SubscriberVerdict.Blackmail;
                    StageAccountPage(branch, id, (int)id < backing ? supporting : SubscriberVerdict.Settle);
                }
                var purse = branch.Purse;
                Done(branch.SettleAccount(remedy));
                prices.Add(branch.Purse - purse);
            }
        }
        yield return new("QST-006.career.account-petition-and-network-payments", null, prices,
            "Complete matched valid accounts with zero to three supporting outcomes. Measure actual debits and deposits when committing the petition and the blackmail network.",
            new[] { -750, 750, -500, 1000, -250, 1250, 0, 1500 });

        var destinations = new HashSet<string>();
        var charges = new HashSet<string>();
        var bounties = new HashSet<int>();
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var branch = new Career(GameData.Rules, seed);
            var offer = branch.FugitiveLeads.Single();
            Done(branch.OpenFugitiveCase(offer.Id));
            var opened = branch.FugitiveCasesKnown.Single();
            destinations.Add(branch.FugitiveHidingPort(opened));
            charges.Add(branch.FugitiveCharge(opened));
            bounties.Add(branch.FugitiveBounty(opened));
        }
        yield return new("QST-019.career.warrants-vary-by-seed", null, new object[] { destinations.Count > 1, charges.Count, bounties.Max() - bounties.Min() },
            "Open the real Tortuga warrant in 12 fixed seeds, compare hiding ports and stated charges and measure the extra bounty on a moved case.",
            new object[] { true, 2, 170 });
    }

    private static IEnumerable<Observation> WreckQuests()
    {
        var c = new Career(GameData.Rules, 23);
        var chart = c.State.Treasures.Single(t => t.Id == 1);
        Done(c.MatchTreasure(chart, chart.Mark));
        Done(c.LeavePort());
        c.World.Weather!.Restore(new WeatherState(.32, 1000, null));
        c.Stand(c.Rules.Chart.Aim(chart.Mark), 0);
        var closedBeforeBearings = !c.SoundWreck(chart, DiveSite.One).Done;
        var before = c.Day;
        var site = SurveyKnownWreck(c, chart);
        var surveyDays = c.Day - before;
        var casts = c.SalvageSites(chart).ToArray();
        c.Player.Fit(crew: c.Flagship.MinCrew + 3);
        var blocked = !c.DiveWreck(chart, site).Done;
        c.Player.Fit(crew: c.Flagship.MinCrew + 4);
        var purse = c.Purse;
        before = c.Day;
        Done(c.DiveWreck(chart, site));
        yield return new("QST-034.career.wreck-survey-and-recovery", null,
            new object[] { closedBeforeBearings, casts.Length, (casts[1].Bearing - casts[0].Bearing + 360) % 360,
                Math.Round(surveyDays, 4), blocked, Math.Round(c.Day - before, 4), c.Purse - purse, c.DiveWreck(chart, site).Done },
            "Take bearings, cast at four stations, identify the matching bed and dive with four free hands. Measure actual timing, payout and rejection of an immediate repeat.",
            new object[] { true, 4, 18, 1.25, true, .5, 2600, false });

        var historic = new Career(GameData.Rules, 7);
        var date = new DateOnly(1715, 7, 31);
        StageDate(historic, date.AddDays(-1));
        var noWreck = historic.State.FleetWreck is null;
        historic.Pass(1);
        var wreck = historic.State.FleetWreck ?? throw new InvalidOperationException("The dated fleet wreck did not activate.");
        var initial = historic.TreasureValue(wreck);
        StageDate(historic, date.AddDays(31));
        var later = historic.TreasureValue(wreck);
        var tooLate = Reopen(historic);
        StageDate(tooLate, date.AddDays(360));
        var unavailable = tooLate.TreasureCourses.All(h => h.Id != wreck.Id);
        Done(historic.LeavePort());
        historic.World.Weather!.Restore(new WeatherState(.32, 1000, null));
        historic.Stand(historic.Rules.Chart.Aim(wreck.Mark), 0);
        var correct = SurveyKnownWreck(historic, wreck);
        var beforeGold = historic.Company.Chest;
        Done(historic.DiveWreck(wreck, correct));
        historic = Reopen(historic);
        yield return new("QST-035.career.dated-wreck-salvage-amount", null,
            new object[] { noWreck, initial, later, unavailable, historic.Company.Chest - beforeGold,
                historic.State.FleetWreck?.SalvagedPesos ?? -1 },
            "Trigger the actual July 1715 event, compare initial and delayed value, check the expiry window and recover the delayed reward through the real dive and save.",
            new object[] { true, 12000, 11000, true, 11000, 11000 });
    }

    private static DiveSite SurveyKnownWreck(Career c, TreasureHunt chart)
    {
        Done(c.TakeWreckBearings(chart));
        foreach (var station in c.SalvageSites(chart).ToArray()) Done(c.SoundWreck(chart, station.Site));
        var clue = c.WreckClue(chart);
        return c.SalvageSites(chart).Single(s => s.Fathoms == clue.Fathoms && s.Bottom == clue.Trace
            && (s.Bearing - clue.First + 360) % 360 <= (clue.Last - clue.First + 360) % 360).Site;
    }

    private static void StageDate(Career c, DateOnly day)
    {
        var elapsed = day.DayNumber - Career.OpeningDate(c.StartYear).DayNumber;
        c.World.Skip(elapsed - c.Day);
        c.State.Calendar = (long)c.Day;
        c.State.Moved = c.Day;
    }

    private static IEnumerable<Observation> LegacySources()
    {
        var c = Start(home: true);
        c.State.Standing[Nation.England] = 25;
        Done(c.AcceptHonour());
        Done(c.AcceptHonour());
        var rankFirst = FameOf(c, "Rank");
        var wealthFirst = FameOf(c, "Wealth");
        Call(c, "havana");
        c.State.Standing[Nation.Spain] = 25;
        Done(c.AcceptHonour());
        Done(c.AcceptHonour());
        yield return new("CAR-024.career.second-crown-estate", null,
            new object[] { rankFirst, FameOf(c, "Rank"), c.TotalLandAcres, FameOf(c, "Wealth") > wealthFirst,
                c.AchievementRecaps().Count(line => line.Category == "Rank & Estate") },
            "Accept Captain from England and then Spain. The second commission does not increase the highest-rank score, but its land and recap are added to the estate.",
            new object[] { 5, 5, 100, true, 2 });

        c = new Career(GameData.Rules, 7);
        Done(c.OpenAccount());
        StageAccountPage(c, Subscriber.Insurer, SubscriberVerdict.Expose);
        var first = FameOf(c, "Main story");
        foreach (var id in Enum.GetValues<Subscriber>()) StageAccountPage(c, id, SubscriberVerdict.Expose);
        c.State.Account.Identified = true;
        Done(c.SettleAccount(AccountEnding.Pardon));
        c.Company.Fortune = 6000;
        Done(c.LeavePort());
        var cove = Career.Coves[0];
        c.Stand(c.Rules.Chart.Aim(cove.Mark), 0);
        Done(c.FoundHideout(cove));
        yield return new("CAR-026.career.story-and-cove-fame", null,
            new[] { first, FameOf(c, "Main story"), FameOf(c, "Hideout") },
            "Measure verified inquiry progress after one page and the final verdict, then independently gain hideout fame by founding the cove.",
            new[] { 3.33, 20, .63 });

        c = new Career(GameData.Rules, 7);
        var historical = c.Rules.Data.Rivals.Cast.Where(row => row.Value.History).Take(6).ToArray();
        var awards = new List<double>();
        foreach (var (id, profile) in historical)
        {
            var record = c.State.Rivals.FirstOrDefault(rival => rival.Id == id);
            if (record is null) c.State.Rivals.Add(record = new Rival { Id = id, Home = profile.Home, Status = RivalStatus.Retired });
            record.Encounters.Dealt = true;
            awards.Add(FameOf(c, "Rivals"));
        }
        yield return new("CAR-025.career.distinct-rival-fame-cap", null, awards,
            "Stage six distinct historical deal outcomes in the real career ledger, then read earned fame after each through the gameplay career view.",
            new[] { 3, 6, 9, 12, 15, 15 });
        var name = historical[0].Value.Name;
        c.Company.Chest = 1000;
        Done(c.Retire());
        yield return new("CAR-046.career.ending-remembers-named-rival", null,
            EndingOf(c).Lines.Any(line => line.Contains(name, StringComparison.Ordinal) && line.Contains("remembered", StringComparison.Ordinal)),
            "Retire with recorded historical deal outcomes and confirm the real narrative names the first remembered rival.",
            true);
    }

    private static double FameOf(Career career, string label) =>
        Math.Round(career.Fame.Single(line => line.Source == label).Earned, 2, MidpointRounding.AwayFromZero);

    private static IEnumerable<Observation> CacheAndCoveQuests()
    {
        var c = new Career(GameData.Rules, 7);
        c.Company.Fortune = 6000;
        var cache = c.RivalCaches[0];
        var states = new List<int>();
        states.Add(c.CachePieces(cache).Count(piece => piece.Clue is not null));
        for (var index = 0; index < cache.Sources.Length; index++)
        {
            if (c.State.InPort != cache.Sources[index]) Call(c, cache.Sources[index]);
            Done(c.ReadCacheFragment(cache, index));
            states.Add(c.CachePieces(cache).Count(piece => piece.Clue is not null));
        }
        c = Reopen(c);
        cache = c.RivalCaches[0];
        var pieces = c.CachePieces(cache);
        yield return new("QST-023.career.cache-fragments-reveal-real-clues", null,
            new object[] { states, pieces.Select(piece => piece.Title).ToArray(),
                pieces.All(piece => !string.IsNullOrWhiteSpace(piece.Clue)),
                pieces[3].Clue?.Contains($"{cache.Hunt.ShownBearing:000}°", StringComparison.Ordinal) == true },
            "Read the four real fragments in their named taverns and reopen. The count grows one at a time and all revealed clues retain their original chart geometry.",
            new object[] { new[] { 0, 1, 2, 3, 4 },
                new[] { "The coastline", "The distance", "The landmark", "The bearing" }, true, true });
        var aliasNames = new HashSet<string>(StringComparer.Ordinal);
        var locations = new HashSet<string>();
        for (ulong seed = 1; seed <= 8; seed++)
        {
            var seeded = new Career(GameData.Rules, seed);
            var seededCache = seeded.RivalCaches[0];
            locations.Add(seededCache.Hunt.Mark);
            var reference = seededCache.Hunt.Reference;
            aliasNames.Add(seeded.CacheLandmarkName(seededCache, reference).Split(" (", StringSplitOptions.None)[0]);
        }
        yield return new("QST-028.career.seed-varies-site-and-alias", null,
            new[] { locations.Count > 1, aliasNames.Count > 1,
                c.CacheLandmarkName(cache, cache.Hunt.Reference).Contains(c.PlaceName(cache.Hunt.Reference), StringComparison.Ordinal) },
            "Compare actual cache sites and clue aliases selected by eight seeds. After reopening, the reference alias still identifies the authored chart landmark.",
            new[] { true, true, true });

        c = Offshore();
        var cove = Career.Coves[0];
        var at = c.Rules.Chart.Aim(cove.Mark);
        c.Player.MoveTo(at, 0, 0);
        Done(c.FoundHideout(cove));
        c.State.Hideout.Storehouse = 2;
        c.State.Hideout.Lookout = 2;
        c.State.Hideout.Gold = 1000;
        c.State.Hideout.Goods[Good.Logwood] = 12;
        c.State.Hideout.Exposure = 80;
        c.State.Standing[Nation.Spain] = -100;
        var attacker = c.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Warship, Ship: < 0, Prey: null });
        attacker.Position = c.Player.Position;
        attacker.Lying = false;
        attacker.Along = 0;
        attacker.Guns = 22;
        attacker.Crew = 60;
        attacker.Hull = 1;
        attacker.Sails = .25;
        attacker.Way = c.Rules.Chart.RouteFrom(attacker.Position, attacker.To);
        c.Pass(1);
        var raid = c.Raid ?? throw new InvalidOperationException("The staged hostile patrol did not threaten the cove.");
        Done(c.LeaveHideout());
        Call(c, "tortuga");
        c = Reopen(c);
        var persisted = c.Raid == raid;
        var defendedFromElsewhere = c.ChooseHideoutRaid("defend").Done;
        while (c.Day < raid.Due) c.Pass(.5);
        yield return new("QST-039.career.unattended-cove-raid", null,
            new object[] { persisted, defendedFromElsewhere, c.Raid is null,
                c.State.Hideout.Gold, c.State.Hideout.Goods[Good.Logwood], c.State.Hideout.Storehouse },
            "A real Spanish patrol discovers a highly exposed cove. Sail away and reopen with the raid pending, then let its real timer resolve the undefended result.",
            new object[] { true, false, true, 550, 6, 1 });
    }
}
