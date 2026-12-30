using OnTheAccount.Sim;
using OnTheAccount.Tests;

internal static partial class Support
{
    private static void PoliticalDetails()
    {
        PirateDeeds();
        RivalPolitics();
        RivalPrizeCash();
        AssaultStanding();
        RankedContractPay();
        GovernorAudience();
    }

    private static PirateStanding PlayerRow(Career career) => career.TopTenPirates().Single(row => row.IsPlayer);

    private static void PirateDeeds()
    {
        var career = Start(1);
        career.Company.Fortune = 5_000;
        career.Company.Chest = 1_000;
        career.State.Deeds.Plunder = 9_000;
        career.With(Nation.England).Rank = 2;
        career.With(Nation.France).Rank = 3;
        career.State.Treasures[0].Solved = true;
        career.State.RivalCaches[0].Hunt.Solved = true;
        var before = PlayerRow(career);
        career.State.LostCities[0].Discovered = true;
        var after = PlayerRow(career);
        Check("PLT-035.detail.player_board_columns", new
        {
            heldRanks = before.RanksHeld, currentGold = before.Gold, careerPlunder = before.CareerPlunder,
            treasure = before.TreasuresFound, excludesCity = after.TreasuresFound == before.TreasuresFound
        }, new { heldRanks = 5, currentGold = 6000d, careerPlunder = (double?)9000, treasure = 2, excludesCity = true },
            "Use the live Top Ten player row with 5,000 personal and 1,000 undivided pesos, two held titles, recovered treasure plus rival cache, and a marked Lost City.");

        career = Start(1);
        var projected = Start(1);
        projected.State.Rivals.Clear();
        var opening = projected.TopTenPirates().First(row => !row.IsPlayer && row.Status is null);
        Check("PLT-055.detail.projected_deeds", new
        {
            opening.Prizes, opening.CitiesSacked, opening.TreasuresFound
        }, new { Prizes = 1, CitiesSacked = 0, TreasuresFound = 1 },
            "Open the live Top Ten in a new-game fixture before any rivals sign on and read a projected row.");

        var rival = career.State.Rivals.First();
        var hull = career.RivalShip(rival)!;
        var prey = career.State.Vessels.First(vessel => vessel.Trade == Trade.Merchant && vessel.Nation == Nation.Spain);
        GameData.RemoveTraffic(career, vessel => vessel != hull && vessel != prey);
        const string town = "baracoa";
        var at = new Vec2(-900, 0);
        var initial = career.TopTenPirates().Single(entry => entry.RivalId == rival.Id);
        hull.Prey = prey.Id;
        rival.ReviewOn = career.Day + 60;
        foreach (var vessel in new[] { hull, prey })
        {
            vessel.Lying = false;
            vessel.To = town;
            vessel.Position = at;
            vessel.Way = career.Rules.Chart.RouteFrom(at, town);
            vessel.Along = 0;
        }
        for (var day = 0; day < 20 && rival.Prizes == 0; day++)
        {
            hull.Position = prey.Position = at;
            hull.Along = prey.Along = 0;
            career.Pass(1);
        }
        var afterCapture = career.TopTenPirates().Single(entry => entry.RivalId == rival.Id);
        var market = career.State.Ports[town];
        market.Garrison = market.Fort = 0;
        hull.Dispatch = new Dispatch(town, Consignment.PirateRaid, null);
        hull.Along = 100000;
        career.Pass(.2);
        career.EndRival(rival, RivalStatus.Retired);
        var afterRetirement = Reload(career).TopTenPirates().Single(entry => entry.RivalId == rival.Id);
        Check("PLT-036.detail.live_deeds", new
        {
            capture = afterCapture.Prizes - initial.Prizes,
            townBeforeArrival = afterCapture.CitiesSacked - initial.CitiesSacked,
            townAfterArrival = afterRetirement.CitiesSacked - initial.CitiesSacked,
            preservedCapture = afterRetirement.Prizes - initial.Prizes
        }, new { capture = 1, townBeforeArrival = 0, townAfterArrival = 1, preservedCapture = 1 },
            "Advance a real rival and Spanish merchant into NPC capture range, deliver the pirate raid to weakened Baracoa, retire the rival, and reload.");
    }

    private static Rival NamedRival(Career career)
    {
        const string id = "rackham";
        var profile = career.Rules.Data.Rivals.Cast[id];
        var vessel = career.State.Vessels.First(vessel => vessel.Trade == Trade.Pirate);
        career.State.Rivals.RemoveAll(rival => rival.Vessel == vessel.Id || rival.Id == id);
        vessel.Kind = profile.Kind;
        vessel.Name = profile.Ship;
        (vessel.Guns, vessel.Crew) = (career.Rules.Ships[profile.Kind].Guns, career.Rules.Ships[profile.Kind].Crew);
        vessel.From = vessel.To = profile.Home;
        vessel.Position = career.Rules.Chart.Places[profile.Home];
        vessel.Lying = true;
        vessel.SailsOn = career.Day + 90;
        vessel.Way = [];
        vessel.Along = 0;
        var rival = new Rival { Id = id, Home = profile.Home, Vessel = vessel.Id, Fortune = 9_000 };
        career.State.Rivals.Add(rival);
        return rival;
    }

    private static void RivalPolitics()
    {
        var career = Start(1);
        var rival = NamedRival(career);
        Require(Call(career, rival.Home));
        career.Company.Fortune = 500;
        var beforeRank = career.PlayerPirateRank;
        var choices = career.RivalChoices(rival).ToArray();
        var relationship = (rival.ToPlayer.Respect, rival.ToPlayer.Grudge);
        career.Company.Fortune += 1_000_000;
        Check("PLT-040.detail.rank_and_parley", new
        {
            overtook = career.PlayerPirateRank < beforeRank && career.PlayerPirateRank < career.RivalNotorietyRank(rival),
            sameParley = choices.SequenceEqual(career.RivalChoices(rival)),
            sameRelationship = relationship == (rival.ToPlayer.Respect, rival.ToPlayer.Grudge)
        }, new { overtook = true, sameParley = true, sameRelationship = true },
            "Overtake a famous captain on the real board while their ship lies in its home port and compare eligibility and attitude at parley.");
        Require(career.ChooseRival(rival, "befriend"));
        var settled = career.NineRivalsProgress().Single(slot => slot.Id == rival.Id);
        Check("PLT-037.detail.alliance_credit", new
        {
            settled.Defeated, stillAtSea = career.RivalShip(rival) is not null,
            rankSurvives = settled.TopTenRank is not null, alliance = settled.StatusText.Contains("Allied", StringComparison.Ordinal)
        }, new { Defeated = true, stillAtSea = true, rankSurvives = true, alliance = true },
            "Accept the normal paid friendship action and inspect the rival checklist and still-active hull.");

        career = Start(1);
        var haven = career.Settlements.First(h => h.Kind == SettlementKind.Haven &&
            career.State.Rivals.Any(r => r.Home == career.MajorHavenFor(h)));
        Require(career.LeavePort());
        career.Player.MoveTo(career.Rules.Chart.Aim(haven.Mark), 0, 0);
        Require(career.VisitSettlement(haven));
        var contact = career.HavenContacts(haven).First();
        var notice = career.AskAboutRival(contact, RivalClueSource.Tavern);
        Check("PLT-038.detail.haven_report", new
        {
            majorHome = career.State.Ports.ContainsKey(contact.Home) && contact.Home == career.MajorHavenFor(haven),
            minorIsNotHome = contact.Home != haven.Mark,
            leaderGivesReport = notice.Done && career.RivalIntel(contact)?.Source == haven.Leader
        }, new { majorHome = true, minorIsNotHome = true, leaderGivesReport = true },
            "Visit a working minor pirate anchorage, ask its leader about a listed captain, and compare the witness with the captain's fixed major home.");

        career = Start(1);
        rival = career.RivalRumours(RivalClueSource.Tavern).First();
        var vessel = career.RivalShip(rival)!;
        vessel.Gold = 376;
        Require(career.AskAboutRival(rival, RivalClueSource.Tavern));
        var saved = Reload(career);
        var intel = saved.RivalIntel(saved.State.Rivals.Single(r => r.Id == rival.Id))!;
        Check("PLT-056.detail.tavern_intel_fields", new
        {
            intel.HasSighting, gold = intel.EstimatedGold, source = !string.IsNullOrWhiteSpace(intel.Source),
            reportsFittings = System.Text.Json.JsonSerializer.Serialize(intel).Contains("Fitting", StringComparison.OrdinalIgnoreCase)
        }, new { HasSighting = true, gold = (int?)400, source = true, reportsFittings = false },
            "Ask for an actual nearby live rival report at the tavern and inspect its saved sighting payload and aboard gold estimate.");
    }

    private static void RivalPrizeCash()
    {
        for (ulong seed = 1; seed <= 25; seed++)
        {
            (double Gold, double Held, double Fortune, bool RivalPrize)? Take(double hold)
            {
                var career = Start(seed);
                var rival = NamedRival(career);
                var vessel = career.RivalShip(rival)!;
                vessel.Gold = hold;
                Require(career.LeavePort());
                var ship = BringAlongside(career, vessel);
                career.Take(ship, .75);
                if (career.Scene is not FaceOff scene) return null;
                string[] approaches = ["bluff", "bargain", "strike"];
                while (scene.Won < 2 && scene.Lost < 2) career.Choose(approaches[scene.Won + scene.Lost]);
                if (scene.Won < 2) return null;
                career.Choose("capture");
                var spoils = career.Spoils!;
                return (spoils.Gold, spoils.Held, rival.Fortune, spoils.RivalPrize);
            }
            if (Take(0) is not { } empty || Take(400) is not { } rich) continue;
            Check("PLT-044.detail.named_hold_spoils", new
            {
                empty = empty.Gold, share = rich.Gold, reserved = rich.Held,
                keptShoreFortune = empty.Fortune == 9000 && rich.Fortune == 9000,
                rivalPrize = empty.RivalPrize && rich.RivalPrize
            }, new { empty = 0d, share = 300d, reserved = 100d, keptShoreFortune = true, rivalPrize = true },
                "Win the same named rival face-off and take the captain alive with a 75% contract share, at zero or 400 onboard pesos with matching shore wealth.");
            return;
        }
        throw new InvalidOperationException("No paired victorious rival face-offs.");
    }

    private static void AssaultStanding()
    {
        const string port = "baracoa";
        var cases = new List<object>();
        foreach (var term in new[] { "plunder", "ransom", "ruler-France", "withdraw" })
        {
            var career = Start();
            Require(career.LeavePort());
            career.Player.MoveTo(GameData.Chart.Places[port], 0, 0);
            var town = career.State.Ports[port];
            town.Fort = 0;
            town.Garrison = 5;
            var prior = career.State.Standing[Nation.Spain];
            var france = career.State.Standing[Nation.France];
            Require(career.BeginAssault(port));
            foreach (var part in new[] { "walls-", "treasury-" })
                career.Choose(career.Scene!.Now!.Choices.Last(choice => choice.Key.StartsWith(part, StringComparison.Ordinal)).Key);
            career.Choose("land");
            var opening = Math.Round(prior - career.State.Standing[Nation.Spain], 1);
            if (term == "withdraw")
            {
                career.Choose("withdraw");
                career.Choose("return");
            }
            else
            {
                career.Choose(career.Scene!.Now!.Choices.MaxBy(choice => choice.Chance)!.Key);
                career.Choose(term);
            }
            cases.Add(new
            {
                term, opening, totalLoss = Math.Round(prior - career.State.Standing[Nation.Spain], 1),
                frenchGain = Math.Round(career.State.Standing[Nation.France] - france, 1),
                frenchTown = career.RulerOf(port) == Nation.France
            });
        }
        Check("PLT-060.detail.victory_terms_standing", cases, new[]
        {
            new { term = "plunder", opening = 7.5, totalLoss = 19.4, frenchGain = 6.7, frenchTown = false },
            new { term = "ransom", opening = 7.5, totalLoss = 14.3, frenchGain = 4.9, frenchTown = false },
            new { term = "ruler-France", opening = 7.5, totalLoss = 25.4, frenchGain = 16.2, frenchTown = true },
            new { term = "withdraw", opening = 7.5, totalLoss = 7.5, frenchGain = 2.6, frenchTown = false }
        }, "Land against an unfortified five-hand Baracoa and compare actual standing at landing and after plunder, ransom, installation, or withdrawal. The completed scenes advance the calendar and include ordinary enemy gratitude and standing recovery.");
    }

    private static void GovernorAudience()
    {
        var awards = new List<object>();
        foreach (var closePorts in new[] { false, true })
        {
            const Nation patron = Nation.England;
            var career = Start();
            var pact = career.PactOf(patron, Nation.France)!;
            pact.Crown = pact.Heard = true;
            career.State.Standing[patron] = career.Rules.Data.Service.Ranks[0].Standing - 1;
            if (closePorts)
                foreach (var port in career.State.Ports.Keys.Where(port => career.RulerOf(port) == patron))
                    career.State.Ports[port].Heat = 300;
            var vessel = career.State.Vessels.First(vessel => vessel is { Trade: Trade.Merchant, Nation: Nation.France, Dispatch: null });
            Require(career.LeavePort());
            var ship = BringAlongside(career, vessel);
            career.Take(ship);
            var recommendation = career.GovernorRecommendation(patron);
            awards.Add(new
            {
                specific = recommendation is { } recommendedPort && career.Log.Any(log =>
                    log.Text.Contains(career.PlaceName(recommendedPort), StringComparison.Ordinal)
                    && log.Text.Contains(career.State.Ports[recommendedPort].Governor, StringComparison.Ordinal)),
                fallback = career.Log.Any(log => log.Text.Contains("open harbour", StringComparison.Ordinal)),
                rank = career.With(patron).Rank,
            });
        }
        Check("PLT-046.detail.prize_governor_recommendation", awards, new[]
        {
            new { specific = true, fallback = false, rank = 0 },
            new { specific = false, fallback = true, rank = 0 }
        }, "Take an ordinary French merchant prize that raises English standing through the initial rank threshold and compare the journal with accessible English ports or every one shut.");

        var audience = Start();
        Require(Call(audience, "antigua"));
        audience.State.Standing[Nation.England] = 20;
        var mayAdvance = audience.WhyNoHonour(Nation.England) is null;
        var departure = audience.LeavePort();
        Check("PLT-047.detail.eligible_departure", new
        {
            mayAdvance, sailed = departure.Done && audience.AtSea,
            commissioned = audience.With(Nation.England).Rank > 0,
            audienceOpened = audience.Scene is not null,
        }, new { mayAdvance = true, sailed = true, commissioned = false, audienceOpened = false },
            "Begin in Antigua eligible for English promotion and take the normal departure action before visiting the governor.");

        Require(Call(audience, "antigua"));
        Require(audience.AcceptHonour());
        var ceremony = Reload(audience).PromotionCeremonies.Single();
        Check("PLT-045.detail.investiture_record", new
        {
            english = ceremony.Nation == Nation.England,
            ceremony.Rank, captain = ceremony.CaptainName == audience.State.Captain,
        }, new { english = true, Rank = (int?)1, captain = true },
            "Accept a first English commission and reload the recorded investiture to read its captain, crown and title level. Portrait layers require rendered evidence.");
    }

    private static void RankedContractPay()
    {
        for (ulong seed = 1; seed <= 30; seed++)
        {
            Mission? Offer(int rank, Leaning leaning)
            {
                var career = Start(seed);
                career.With(Nation.England).Rank = rank;
                foreach (var ship in career.State.Vessels) ship.Gold = 0;
                career.State.Ports["antigua"].Leaning = leaning;
                if (!Call(career, "antigua").Done) return null;
                return career.Offers.FirstOrDefault(mission => mission is { Giver: Giver.Governor, Kind: Errand.Escort, For: Nation.England });
            }
            var junior = Offer(2, Leaning.None);
            var senior = Offer(6, Leaning.None);
            var friendly = Offer(6, Leaning.Friend);
            if (junior is null || senior is null || friendly is null || senior.Vessel != junior.Vessel
                || friendly.Vessel != junior.Vessel || senior.To != junior.To || friendly.To != junior.To) continue;
            Check("PLT-062.detail.matched_escort_pay", new
            {
                multiplier = Math.Abs(senior.Pay - junior.Pay * (1.80 / 1.15)) <= 13,
                friendlyGovernor = Math.Abs(friendly.Pay - senior.Pay * 1.25) <= 12,
                nearestTen = new[] { junior, senior, friendly }.All(mission => mission.Pay % 10 == 0)
            }, new { multiplier = true, friendlyGovernor = true, nearestTen = true },
                "Compare live English escort offers on the same seeded route with an empty hold, rank two or six, and neutral or friendly Antigua governors, accounting for rounding.");
            return;
        }
        throw new InvalidOperationException("No matched Antigua escort offers for rank pay comparison.");
    }
}
