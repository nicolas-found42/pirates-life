using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class EquipmentClosureTests
{
    [Fact]
    public void A_whole_nominal_speed_keeps_the_si_unit()
    {
        var rules = GameData.Rules;
        var ships = rules.Ships.ToDictionary();
        ships["war_canoe"] = ships["war_canoe"] with { Speed = 24 };
        var fixture = new CareerRules(rules.Data, rules.Tuning, rules.Weather, ships, rules.Temperaments, rules.Boarding, rules.Chart);
        var article = EncyclopediaBook.Build(fixture).Find("ship:war_canoe")!;
        Assert.Contains(article.Paragraphs, text => text.Contains("Nominal speed: 24 m/s"));
    }

    [Fact]
    public void Pistol_and_sword_leave_a_negotiated_deal_unchanged()
    {
        var chance = new FaceOffSituation("A rival", FaceOffTemperament.Desperate, true, .24);
        var outcomes = Enumerable.Range(1, 80).Select(seed =>
        {
            var ordinary = Negotiate(chance, (ulong)seed);
            var equipped = Negotiate(chance with { SwordTier = 2, PistolTier = 2, JacketTier = 2 }, (ulong)seed);
            Assert.Equal(ordinary, equipped);
            return equipped;
        }).ToArray();
        Assert.Contains(outcomes, ending => ending.End == FaceOffEnd.Deal);

        static FaceOffResult Negotiate(FaceOffSituation situation, ulong seed)
        {
            var face = new FaceOff(situation, seed);
            while (face.Result is null)
                face.Choose(face.Now!.Choices.Any(c => c.Key == "deal" && c.Closed is null) ? "deal" : "bargain");
            return face.Result;
        }
    }

    [Theory]
    [InlineData(80, Gear.Shoes, 1, true)]
    [InlineData(150, Gear.Shoes, 1, false)]
    [InlineData(150, Gear.Shoes, 2, true)]
    [InlineData(80, Gear.Hat, 1, true)]
    [InlineData(150, Gear.Hat, 1, false)]
    [InlineData(150, Gear.Hat, 2, true)]
    public void Public_welcome_distinguishes_both_tiers_and_only_opens_an_introduction(int garrison, Gear gear, int tier, bool eligible)
    {
        var career = NationTests.Start();
        var contact = career.Rules.Data.Partners.First(p => career.IsActivePort(p.Port)
            && career.Rules.Data.Towns[p.Port] is { Haven: false, Independent: false });
        Assert.True(NationTests.Call(career, contact.Port).Done);
        career.State.Ports[contact.Port].Visits = 1;
        career.State.Ports[contact.Port].Garrison = garrison;
        Assert.NotNull(Choice("meet").Closed);
        Assert.NotNull(Choice("public-meet").Closed);

        career.State.Equipment[gear] = tier;
        Assert.Equal(eligible, Choice("public-meet").Closed is null);
        Assert.Contains(garrison >= 150 ? "formal dress" : "ordinary dress", Choice("public-meet").Text);
        if (eligible)
        {
            Assert.Contains(Career.GearName(gear, tier), Choice("public-meet").Text);
            Assert.True(career.ChoosePartner(contact, "public-meet").Done);
            var record = Assert.IsType<Partner>(career.PartnerRecord(contact));
            Assert.Equal(Relationship.Acquaintance, record.Relationship);
            Assert.False(record.Favour);
            Assert.False(record.Gift);
            Assert.Null(record.Memory);
        }
        else
        {
            career.State.Ports[contact.Port].Visits = 2;
            Assert.Null(Choice("meet").Closed);
            Assert.Contains("previous visit", Choice("meet").Text);
        }

        PartnerAction Choice(string key) => career.PartnerChoices(contact).Single(a => a.Key == key);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 2)]
    public void Contact_consumes_the_previewed_keepsake_only_once(int tier, int wordGain)
    {
        var career = NationTests.Start();
        var contact = career.Rules.Data.Partners.First(p => p.Preference == Confidence.Kept && career.IsActivePort(p.Port));
        Assert.True(NationTests.Call(career, contact.Port).Done);
        career.State.Ports[contact.Port].Visits = 2;
        Assert.True(career.ChoosePartner(contact, "meet").Done);
        Assert.True(career.ChoosePartner(contact, "private").Done);
        career.State.Equipment[Gear.Jewelry] = tier;
        var choices = career.PartnerChoices(contact);
        Assert.Contains(choices, c => c.Key == "gift");
        var jewelry = choices.Single(c => c.Key == "jewelry");
        Assert.Contains(Career.GearName(Gear.Jewelry, tier).ToLowerInvariant(), jewelry.Text);
        Assert.Contains("leaves your chest", jewelry.Text);
        Assert.Contains("gift fulfilled", jewelry.Text);
        var before = career.State.Renown.Word;
        var expected = before + wordGain * (1.3 - before / 100);
        Assert.Equal(wordGain > 0, jewelry.Text.Contains($"Word {before:0.#} → {expected:0.#}"));
        Assert.True(career.ChoosePartner(contact, jewelry.Key).Done);
        Assert.Equal(0, career.Tier(Gear.Jewelry));
        Assert.Equal(expected, career.State.Renown.Word, 6);
        Assert.False(career.ChoosePartner(contact, jewelry.Key).Done);
        Assert.Equal(expected, career.State.Renown.Word, 6);
    }

    [Theory]
    [InlineData(0, 180, 220, 150)]
    [InlineData(1, 90, 110, 0)]
    [InlineData(2, 0, 0, 0)]
    public void Mission_quote_and_indigenous_clues_respect_both_equipment_tiers(int tier, int intercede, int amnesty, int clue)
    {
        var missionCareer = NationTests.Start();
        missionCareer.State.Equipment[Gear.Relic] = tier;
        Assert.Equal(intercede, missionCareer.AbbotIntercedeCost);
        Assert.Equal(amnesty, missionCareer.AmnestyVoyageCost);
        var mission = Visit(missionCareer, SettlementKind.Mission);
        Assert.Equal(clue, missionCareer.LostCityInformantCost(true));
        var before = missionCareer.Purse;
        Assert.True(missionCareer.AskSettlementForLostCity(mission).Done);
        Assert.Equal(before - clue, missionCareer.Purse, 6);
        Assert.Equal(tier, missionCareer.Tier(Gear.Relic));

        var villageCareer = NationTests.Start();
        villageCareer.State.Equipment[Gear.Artifact] = tier;
        var village = Visit(villageCareer, SettlementKind.Village);
        var quote = villageCareer.QuoteSettlement(village, Good.Provisions).Sell;
        var matched = NationTests.Start();
        var matchedVillage = Visit(matched, SettlementKind.Village);
        var baseQuote = matched.QuoteSettlement(matchedVillage, Good.Provisions).Sell;
        Assert.True(quote >= baseQuote);
        Assert.Equal(clue, villageCareer.LostCityInformantCost(false));
        before = villageCareer.Purse;
        Assert.True(villageCareer.AskSettlementForLostCity(village).Done);
        Assert.Equal(before - clue, villageCareer.Purse, 6);
        Assert.Equal(tier, villageCareer.Tier(Gear.Artifact));

        var port = NationTests.Start();
        var landing = port.Rules.Data.Towns.First(pair => pair.Value.Independent && port.IsActivePort(pair.Key)).Key;
        Assert.True(NationTests.Call(port, landing).Done);
        port.State.Equipment[Gear.Artifact] = tier;
        before = port.Purse;
        Assert.True(port.AskIndependentPortForLostCity().Done);
        Assert.Equal(before - clue, port.Purse, 6);
        Assert.Equal(tier, port.Tier(Gear.Artifact));
    }

    [Fact]
    public void Music_helps_low_shares_without_masking_hunger_or_grief()
    {
        var career = NationTests.Start();
        career.Company.Began = -90;

        career.Company.Grief = 13;
        career.Company.Hungry = 1;
        var baseCauses = career.MoraleCauses.ToDictionary(x => x.Why, x => x.Points);
        var shortfall = -baseCauses.Single(x => x.Key.StartsWith("Each man has only")).Value;
        Assert.True(shortfall > 0);
        for (var tier = 1; tier <= 2; tier++)
        {
            career.State.Equipment[Gear.Instrument] = tier;
            var causes = career.MoraleCauses.ToDictionary(x => x.Why, x => x.Points);
            Assert.Equal(baseCauses["They are hungry"], causes["They are hungry"]);
            Assert.Equal(baseCauses["They mourn lost shipmates"], causes["They mourn lost shipmates"]);
            var added = causes.Single(x => !baseCauses.ContainsKey(x.Key));
            Assert.Equal(shortfall * .15 * tier, added.Value, 6);
        }
    }

    [Theory]
    [InlineData(false, 30, 24, 20)]
    [InlineData(true, 20, 16, 14)]
    public void Wound_days_compound_with_an_aboard_surgeon(bool surgeon, int plain, int basic, int improved)
    {
        var career = NationTests.Start();
        if (surgeon)
            career.State.Officers.Add(new Officer { Id = "gear-audit", Name = "Surgeon", Job = Job.Surgeon, Temperament = Disposition.Cautious });
        career.State.Wound = 30;
        Assert.Equal(plain, career.WoundDays);
        career.State.Equipment[Gear.Medicine] = 1;
        Assert.Equal(basic, career.WoundDays);
        career.State.Equipment[Gear.Medicine] = 2;
        Assert.Equal(improved, career.WoundDays);
    }

    [Theory]
    [InlineData(false, 1, 48, "Open the cell lock")]
    [InlineData(false, 2, 36, "Open the cell lock")]
    [InlineData(true, 1, 48, "Flash your signal mirror")]
    [InlineData(true, 2, 36, "Raise your signal flare")]
    public void Retained_tools_match_the_escape_preview_and_persist_after_the_outcome(bool sunk, int tier, int days, string label)
    {
        var item = sunk ? Gear.Signal : Gear.Lockpicks;
        var choice = sunk ? "fire" : "escape";
        for (ulong seed = 1; seed <= 24; seed++)
        {
            var start = new Career(GameData.Rules, seed, difficulty: Difficulty.Landsman);
            Assert.True(start.LeavePort().Done);
            start.State.Equipment[item] = tier;
            var career = Career.Load(start.Rules, start.Save(), "Before the loss");
            var rival = career.State.Vessels.First(v => v is { Trade: Trade.Warship, Nation: Nation.Spain });
            TrafficTests.Lay(career, rival, new Vec2(300, -300), new Vec2(80, 0));
            career.Defeated(career.World.Find(rival.Ship), sunk);
            Assert.False(career.CanSave);
            var state = career.Scene!.Now!;
            var offer = state.Choices.Single(option => option.Key == choice);
            Assert.Equal(label, offer.Label);
            var expectedChance = career.Rules.Data.Loss.EscapeChance + tier * .13 - Career.PressureFor(Difficulty.Landsman);
            Assert.Equal(expectedChance, offer.Chance!.Value, 6);
            Assert.Contains($"{days} days", offer.Detail);
            Assert.Contains(state.Choices, option => option.Key == "wait" && option.Closed is null);
            if (sunk) Assert.Contains(state.Choices, option => option.Key == "boat" && option.Closed is null);
            career.Choose(choice);
            if (!career.CanSave) continue;

            Assert.Equal(days, career.Loss!.Days);
            var reloaded = Career.Load(career.Rules, career.Save(), "After the escape");
            Assert.Equal(tier, reloaded.Tier(item));
            Assert.Equal(career.Date, reloaded.Date);
            return;
        }
        Assert.Fail("No successful first attempt occurred across the test seeds.");
    }

    private static Settlement Visit(Career career, SettlementKind kind)
    {
        Assert.True(career.LeavePort().Done);
        var site = career.Settlements.First(s => s.Kind == kind);
        career.Stand(career.Rules.Chart.Aim(site.Mark), 0);
        Assert.True(career.VisitSettlement(site).Done);
        return site;
    }
}
