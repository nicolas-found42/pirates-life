using System.Text.Json;
using System.Text.Json.Nodes;
using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class AdventureRelationshipsTests
{
    [Fact]
    public void Local_informants_supply_lost_city_map_fragments_and_landing_discovers_the_ruins()
    {
        var career = NationTests.Start(seed: 19);
        career.Company.Fortune = 4000;

        Assert.Equal(Career.LostCityCount, career.LostCities.Count);
        var city = career.LostCities[0];
        Assert.Equal("Cíbola", city.Name);
        Assert.Empty(city.Pieces);
        Assert.False(city.Complete);

        // Distinct ashore marks that do not collide with treasures, caches, or settlements.
        var reserved = career.State.Treasures.Select(h => h.Mark)
            .Concat(career.State.RivalCaches.Select(c => c.Hunt.Mark))
            .Concat(career.State.Settlements.Select(s => s.Mark))
            .ToHashSet();
        Assert.All(career.LostCities, c => Assert.DoesNotContain(c.Mark, reserved));
        Assert.Equal(4, career.LostCities.Select(c => c.Mark).Distinct().Count());

        // Gather 2 fragments from indigenous village chiefs (one free with Artifact, one paid 150 pesos).
        var villages = career.Settlements.Where(s => s.Kind == SettlementKind.Village).Take(2).ToArray();
        Assert.Equal(2, villages.Length);

        VisitSettlementDirect(career, villages[0]);
        var fortuneBefore = career.Company.Fortune;
        var p1 = career.AskSettlementForLostCity(villages[0]);
        Assert.True(p1.Done, p1.Text);
        Assert.Equal(fortuneBefore - Career.LostCityInformantPrice, career.Company.Fortune);
        Assert.Single(city.Pieces);

        // Asking the same village chief again moves to the next city rather than giving another piece of the first city.
        var otherCity = career.NextLostCityForInformant(villages[0].Mark);
        Assert.NotNull(otherCity);
        Assert.NotEqual(city.Id, otherCity!.Id);
        Assert.True(career.LeaveSettlement().Done);

        // Carrying a Native Artifact makes a village chief's fragment free.
        career.State.Equipment[Gear.Artifact] = 1;
        VisitSettlementDirect(career, villages[1]);
        fortuneBefore = career.Company.Fortune;
        var p2 = career.AskSettlementForLostCity(villages[1]);
        Assert.True(p2.Done, p2.Text);
        Assert.Equal(fortuneBefore, career.Company.Fortune);
        Assert.Equal(2, city.Pieces.Count);
        Assert.True(career.LeaveSettlement().Done);

        // Carrying a Holy Relic makes a Jesuit Mission Abbot's fragment free.
        var mission = career.Settlements.First(s => s.Kind == SettlementKind.Mission);
        career.State.Equipment[Gear.Relic] = 1;
        VisitSettlementDirect(career, mission);
        fortuneBefore = career.Company.Fortune;
        var p3 = career.AskSettlementForLostCity(mission);
        Assert.True(p3.Done, p3.Text);
        Assert.Equal(fortuneBefore, career.Company.Fortune);
        Assert.Equal(3, city.Pieces.Count);
        Assert.True(career.LeaveSettlement().Done);

        // Fourth fragment from an independent indigenous port chief (Kalinago) completes the map!
        Assert.True(NationTests.Call(career, "kalinago").Done);
        var p4 = career.AskIndependentPortForLostCity();
        Assert.True(p4.Done, p4.Text);
        Assert.True(city.Complete);
        Assert.Contains(city, career.LostCityCourses);
        Assert.All(career.LostCityPieces(city), piece =>
        {
            Assert.NotNull(piece.Clue);
            Assert.NotNull(piece.Informant);
            Assert.DoesNotContain("port:", piece.Informant!);
        });

        // Sail to the charted approach and discover the lost city.
        career.Stand(career.Rules.Chart.Aim(city.Mark), 0);
        Assert.True(career.AtLostCity(city));
        var chestBefore = career.Company.Chest;
        var found = career.DiscoverLostCity(city);
        Assert.True(found.Done, found.Text);
        Assert.True(city.Discovered);
        Assert.Equal(chestBefore + city.Reward, career.Company.Chest);
        Assert.Contains(career.Ceremonies, c => c.Kind == CeremonyKind.LostCity && c.Title.Contains(city.Name));

        // Round-trip save & load preserves full lost-city state.
        var saved = career.Save();
        var loaded = Career.Load(GameData.Rules, saved, "Lost city save");
        Assert.Equal(saved, loaded.Save());
        Assert.True(loaded.LostCities[0].Discovered);
    }

    [Fact]
    public void Colonel_Mendoza_stays_at_sea_across_port_arrivals_and_early_rescue_frees_later_crisis_cost()
    {
        var career = NationTests.Start(seed: 29);
        var contact = ReachCourtship(career, "reid");
        Assert.True(career.TriggerKidnapping(contact).Done);
        var mendoza = Assert.IsType<Vessel>(career.MendozaVessel);
        var firstTo = mendoza.To;

        // An arrival opens a timed shore trail, and leaving it alone restarts the voyage.
        for (var i = 0; i < 60 && !mendoza.Lying; i++) career.Pass(1);
        Assert.Equal(firstTo, career.RescueShorePort);
        Assert.True(mendoza.Lying);
        var loadedAshore = Career.Load(GameData.Rules, career.Save(), "Timed shore rescue");
        Assert.True(NationTests.Call(loadedAshore, firstTo).Done);
        loadedAshore.Company.Fortune += Career.RescueWatchCost;
        Assert.True(loadedAshore.RescueAshore(true).Done);
        Assert.False(loadedAshore.RescueAshore(true).Done);
        Assert.True(loadedAshore.WasPartnerRescued(contact));
        Assert.True(NationTests.Call(loadedAshore, contact.Port).Done);
        Assert.True(loadedAshore.ChoosePartner(contact, "reunion").Done);
        Assert.Single(loadedAshore.LostCities.First().Pieces);
        Assert.False(loadedAshore.ChoosePartner(contact, "reunion").Done);
        career.Pass(36);
        Assert.NotNull(career.ActiveKidnapping);
        Assert.False(mendoza.Lying);
        Assert.NotEqual(firstTo, mendoza.To);

        // Defeating Mendoza by gunfire also rescues the sweetheart.
        career.Lose(mendoza, byPlayer: true);
        Assert.Null(career.ActiveKidnapping);
        Assert.True(career.WasPartnerRescued(contact));

        // Later when the crisis arrives, standing by the rescued sweetheart is free even with 0 pesos.
        Assert.True(NationTests.Call(career, contact.Correspondent).Done);
        Assert.True(career.ChoosePartner(contact, "write").Done);
        career.Pass(Math.Ceiling(career.PartnerRecord(contact)!.LetterDue - career.Day));
        Assert.True(career.ChoosePartner(contact, "read").Done);
        Assert.True(NationTests.Call(career, contact.Port).Done);
        career.Pass(7);
        career.Company.Fortune = 0;
        career.Company.Chest = 0;
        var help = career.ChoosePartner(contact, "help");
        Assert.True(help.Done, help.Text);
        Assert.True(career.PartnerRecord(contact)!.Helped);
    }

    [Fact]
    public void A_rescue_ship_lost_without_player_credit_ends_the_case_without_a_bounty()
    {
        var career = NationTests.Start(seed: 29);
        var contact = ReachCourtship(career, "reid");
        Assert.True(career.TriggerKidnapping(contact).Done);
        var vessel = Assert.IsType<Vessel>(career.MendozaVessel);
        career.Stand(vessel.Position + new Vec2(20, 0), 0);
        var chest = career.Company.Chest;
        career.Lose(vessel);
        Assert.Null(career.ActiveKidnapping);
        Assert.False(career.WasPartnerRescued(contact));
        Assert.Equal(chest, career.Company.Chest);
        Assert.DoesNotContain(career.Ceremonies, c => c.Kind == CeremonyKind.Rescue);
        Assert.Null(Career.Load(GameData.Rules, career.Save(), "Rescue without player credit").ActiveKidnapping);
    }

    [Fact]
    public void Colonel_Mendoza_kidnaps_sweetheart_governor_gives_lead_and_interception_rescues_her()
    {
        var career = NationTests.Start(seed: 23);
        var contact = ReachCrisis(career, "reid"); // Alba Reid in Port Royal (England)

        var abducted = career.TriggerKidnapping(contact);
        Assert.True(abducted.Done, abducted.Text);
        Assert.True(career.IsPartnerKidnapped(contact));
        Assert.Empty(career.PartnerChoices(contact)); // Cannot perform shore actions while kidnapped

        var kidnap = Assert.IsType<KidnappingCase>(career.ActiveKidnapping);
        Assert.Equal(Career.MendozaName, kidnap.CaptorName);
        Assert.False(kidnap.LeadGiven);
        var mendoza = Assert.IsType<Vessel>(career.MendozaVessel);
        Assert.False(mendoza.Lying);
        Assert.True(career.IsMendozaShip(mendoza));

        // Governor of sweetheart's port provides sailing lead.
        Assert.True(career.CanAskGovernorKidnappingLead());
        var lead = career.AskGovernorKidnappingLead();
        Assert.True(lead.Done, lead.Text);
        Assert.True(kidnap.LeadGiven);
        Assert.Contains(Career.MendozaName, lead.Text);
        Assert.Contains(career.PlaceName(kidnap.FromPort), lead.Text);
        Assert.Contains(career.PlaceName(kidnap.ToPort), lead.Text);

        // Save/load preserves active kidnapping and Mendoza vessel cleanly.
        var loaded = Career.Load(GameData.Rules, career.Save(), "Active kidnapping");
        Assert.True(loaded.IsPartnerKidnapped(contact));
        var loadedMendoza = Assert.IsType<Vessel>(loaded.MendozaVessel);

        // Hold a Dutch commission while the Netherlands and Spain are at peace (and not allied);
        // capturing Mendoza must not incur a commission-breach penalty.
        loaded.PactOf(Nation.France, Nation.Netherlands)!.Crown = false;
        loaded.With(Nation.Netherlands).Rank = 1;
        loaded.State.Standing[Nation.Netherlands] = 20;
        Assert.False(loaded.AtWar(Nation.Netherlands, Nation.Spain));
        Assert.False(loaded.Allied(Nation.Netherlands, Nation.Spain));

        // Sail out and intercept Mendoza's vessel; taking her rescues the sweetheart.
        loaded.Stand(loadedMendoza.Position + new Vec2(20, 0), 0);
        loaded.Step(); // Brings Mendoza onto the nearby sea
        Assert.True(loadedMendoza.Ship >= 0);
        var mendozaShip = loaded.World.Find(loadedMendoza.Ship)!;
        var chestBefore = loaded.Company.Chest;
        var standingBefore = loaded.State.Standing[Nation.England];
        var dutchBefore = loaded.State.Standing[Nation.Netherlands];

        loaded.Take(mendozaShip);

        Assert.Null(loaded.ActiveKidnapping);
        Assert.True(loaded.WasPartnerRescued(contact));
        Assert.True(loaded.PartnerRecord(contact)!.Helped);
        Assert.True(loaded.Company.Chest >= chestBefore + Career.MendozaRescueReward);
        Assert.True(loaded.State.Standing[Nation.England] > standingBefore);
        Assert.Equal(dutchBefore, loaded.State.Standing[Nation.Netherlands]);
        Assert.Contains(loaded.Ceremonies, c => c.Kind == CeremonyKind.Rescue && c.PartnerId == contact.Id);

        // Settle prize and verify reunion persists and unlocks marriage.
        Assert.True(loaded.DecidePrize(PrizeFate.Sink).Done);
        var rescuedChest = loaded.Company.Chest;
        Assert.True(NationTests.Call(loaded, kidnap.ToPort).Done);
        Assert.False(loaded.RescueAshore(true).Done);
        Assert.Equal(rescuedChest, loaded.Company.Chest);
        Assert.Single(loaded.Ceremonies, c => c.Kind == CeremonyKind.Rescue);
        Assert.True(NationTests.Call(loaded, contact.Port).Done);
        var reloaded = Career.Load(GameData.Rules, loaded.Save(), "After Mendoza rescue");
        Assert.True(reloaded.WasPartnerRescued(contact));
        Assert.Contains(reloaded.PartnerChoices(contact), choice => choice.Key == "marry" && choice.Closed is null);
        Assert.True(reloaded.ChoosePartner(contact, "reunion").Done);
        Assert.Single(reloaded.LostCities.First().Pieces);
        Assert.False(reloaded.ChoosePartner(contact, "reunion").Done);
    }

    [Fact]
    public void Wedding_and_promotion_record_dedicated_ceremonies_with_officiants_for_replay()
    {
        var career = NationTests.Start(seed: 31);
        career.Company.Fortune = 8000;

        // Promotion ceremony (ART-03)
        Assert.True(NationTests.Call(career, "portRoyal").Done);
        career.State.Standing[Nation.England] = GameData.Rules.Data.Service.Ranks[0].Standing;
        var promoReply = career.AcceptHonour();
        Assert.True(promoReply.Done, promoReply.Text);

        var promo = Assert.IsType<CeremonyRecord>(career.LatestCeremony);
        Assert.Equal(CeremonyKind.Promotion, promo.Kind);
        Assert.Equal(Nation.England, promo.Nation);
        Assert.Equal(1, promo.Rank);
        Assert.Equal(career.State.Ports["portRoyal"].Governor, promo.Officiant);
        Assert.NotEmpty(promo.Lines);
        Assert.Single(career.PromotionCeremonies);
        career.AcknowledgeCeremony();
        Assert.Null(career.LatestCeremony);

        // Wedding ceremony with named officiant (LOVE-05)
        var contact = ReachCrisis(career, "vale");
        Assert.True(career.ChoosePartner(contact, "help").Done);
        var marryReply = career.ChoosePartner(contact, "marry");
        Assert.True(marryReply.Done, marryReply.Text);

        var wedding = Assert.IsType<CeremonyRecord>(career.LatestCeremony);
        Assert.Equal(CeremonyKind.Wedding, wedding.Kind);
        Assert.Equal(contact.Id, wedding.PartnerId);
        Assert.False(string.IsNullOrWhiteSpace(wedding.Officiant));
        Assert.Contains(contact.Name, wedding.Title);
        Assert.Contains(wedding.Officiant, string.Join(" ", wedding.Lines));
        Assert.Equal(wedding, career.WeddingCeremony);

        // Both ceremonies survive save & reload for replay.
        var saved = career.Save();
        var loaded = Career.Load(GameData.Rules, saved, "Ceremonies save");
        Assert.Single(loaded.PromotionCeremonies);
        Assert.NotNull(loaded.WeddingCeremony);
        Assert.Equal(wedding.Officiant, loaded.WeddingCeremony!.Officiant);

        loaded.State.Ports[contact.Port].Governor = "The newly appointed governor";
        Assert.True(loaded.ChoosePartner(contact, "betray").Done);
        loaded.Company.Chest = 500;
        Assert.True(loaded.Retire().Done);
        var retirement = Career.Load(GameData.Rules, loaded.Save(), "Record retained after retirement");
        Assert.True(retirement.Retired);
        var replay = Assert.Single(retirement.Ceremonies, c => c.Kind == CeremonyKind.Wedding);
        Assert.Equal(wedding.CaptainName, replay.CaptainName);
        Assert.Equal(wedding.PartnerId, replay.PartnerId);
        Assert.Equal(wedding.Place, replay.Place);
        Assert.Equal(wedding.Day, replay.Day);
        Assert.Equal(wedding.Officiant, replay.Officiant);
        Assert.Equal(wedding.Lines, replay.Lines);
    }

    [Fact]
    public void Legacy_pre_stage15_saves_upgrade_cleanly_and_invalid_adventure_records_are_rejected()
    {
        var career = NationTests.Start(seed: 41);
        var json = career.Save();

        // Simulate a pre-Stage-15 save missing lostCities / ceremonies / kidnapping / rescuedPartners.
        var root = JsonNode.Parse(json)!.AsObject();
        var state = root["career"]!.AsObject();
        state.Remove("lostCities");
        state.Remove("ceremonies");
        state.Remove("nextCeremony");
        state.Remove("kidnapping");
        state.Remove("rescuedPartners");

        var upgraded = Career.Load(GameData.Rules, root.ToJsonString(), "Legacy pre-stage-15 save");
        Assert.Equal(Career.LostCityCount, upgraded.LostCities.Count);
        Assert.Empty(upgraded.Ceremonies);

        // Tamper with kidnapping record (active kidnapping pointing to missing vessel) -> rejected.
        var bad = NationTests.Start(seed: 43);
        var contact = ReachCrisis(bad, "reid");
        Assert.True(bad.TriggerKidnapping(contact).Done);
        bad.State.Kidnapping!.VesselId = 999999;
        Assert.Throws<DataFileException>(() => Career.Load(GameData.Rules, bad.Save(), "Missing Mendoza ship"));

        // Tamper with lost-city record (discovered without all 4 pieces) -> rejected.
        var badCity = NationTests.Start(seed: 47);
        badCity.State.LostCities[0].Discovered = true;
        Assert.Throws<DataFileException>(() => Career.Load(GameData.Rules, badCity.Save(), "Incomplete discovered lost city"));
    }

    private static void VisitSettlementDirect(Career career, Settlement settlement)
    {
        if (career.VisitingSettlement is not null) Assert.True(career.LeaveSettlement().Done);
        career.Stand(career.Rules.Chart.Aim(settlement.Mark), 0);
        var visit = career.VisitSettlement(settlement);
        Assert.True(visit.Done, visit.Text);
    }

    private static PartnerProfile ReachCourtship(Career career, string id)
    {
        var p = career.Rules.Data.Partners.Single(x => x.Id == id);
        if (career.State.InPort != p.Port) Assert.True(NationTests.Call(career, p.Port).Done);
        if (!career.Town(p.Port).Haven && career.State.Ports[p.Port].Visits < 2)
            career.State.Ports[p.Port].Visits = 2;
        career.Company.Fortune = 6500;
        Assert.True(career.ChoosePartner(p, "meet").Done);
        Assert.True(career.ChoosePartner(p, p.Preference == Confidence.Kept ? "private" : "public").Done);
        Assert.True(career.ChoosePartner(p, "gift").Done);
        var toCorr = NationTests.Call(career, p.Correspondent);
        Assert.True(toCorr.Done, toCorr.Text);
        career.Company.Cargo[p.FavourGood] = p.FavourTons;
        var fav = career.ChoosePartner(p, "favour");
        Assert.True(fav.Done, fav.Text);
        var back = NationTests.Call(career, p.Port);
        Assert.True(back.Done, back.Text);
        if (career.PartnerChoices(p).Any(choice => choice.Key == "invitation" && choice.Closed is null))
            Assert.True(career.ChoosePartner(p, "invitation").Done);
        var court = career.ChoosePartner(p, "court");
        Assert.True(court.Done, court.Text);
        return p;
    }

    private static PartnerProfile ReachCrisis(Career career, string id)
    {
        var p = ReachCourtship(career, id);
        Assert.True(NationTests.Call(career, p.Correspondent).Done);
        Assert.True(career.ChoosePartner(p, "write").Done);
        career.Pass(Math.Ceiling(career.PartnerRecord(p)!.LetterDue - career.Day));
        Assert.True(career.ChoosePartner(p, "read").Done);
        Assert.True(NationTests.Call(career, p.Port).Done);
        career.Pass(7);
        return p;
    }
}
