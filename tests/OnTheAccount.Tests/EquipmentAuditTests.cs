using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class EquipmentAuditTests
{
    [Fact]
    public void Every_hull_lists_nominal_meters_per_second_and_same_family_links()
    {
        var rules = GameData.Rules;
        var book = EncyclopediaBook.Build(rules);
        foreach (var (key, ship) in rules.Ships)
        {
            var article = book.Find($"ship:{key}")!;
            Assert.Contains(article.Paragraphs, text => text.Contains($"Nominal speed: {ship.Speed:0.#} m/s"));
            Assert.DoesNotContain(article.Paragraphs, text => text.Contains(" kt"));
            Assert.Contains(article.Paragraphs, text => text.Contains("ordinary breeze"));
            var family = EncyclopediaBook.ShipFamily(key);
            Assert.Equal(2, article.Links.Where(link => link.StartsWith("ship:"))
                .Count(link => EncyclopediaBook.ShipFamily(link[5..]) == family));
        }
    }

    [Fact]
    public void Book_teaches_both_tiers_and_all_actual_ship_specializations()
    {
        var book = EncyclopediaBook.Build(GameData.Rules);
        Assert.Equal(Enum.GetValues<Gear>().Length * 2 + 1, book.InCategory("Personal Gear").Count());
        Assert.Equal(Enum.GetValues<Fitting>().Length, book.InCategory("Fittings").Count());
        Assert.Equal(Enum.GetValues<Job>().Length, book.InCategory("Specialists").Count());
        foreach (var kind in Enum.GetValues<Gear>())
            for (var tier = 1; tier <= 2; tier++)
            {
                var page = book.Find($"gear:{kind.ToString().ToLowerInvariant()}:{tier}")!;
                Assert.Equal(Career.GearName(kind, tier), page.Title);
                Assert.Contains(Career.GearEffect(kind, tier), page.Paragraphs);
            }
    }

    [Theory]
    [InlineData("boarding")]
    [InlineData("cover")]
    [InlineData("assault")]
    [InlineData("shore")]
    public void Encounter_guides_link_each_outcome_and_back_to_the_original_guide(string flow)
    {
        var book = EncyclopediaBook.Build(GameData.Rules);
        var guide = Assert.IsType<EncyclopediaArticle>(book.Find($"guide:{flow}"));
        foreach (var outcome in new[] { "success", "withdrawal", "failure" })
        {
            var id = $"{guide.Id}-{outcome}";
            Assert.Contains(id, guide.Links);
            var detail = Assert.IsType<EncyclopediaArticle>(book.Find(id));
            Assert.Equal(guide.Category, detail.Category);
            Assert.Contains(guide.Id, detail.Links);
        }
    }

    [Fact]
    public void Minor_tavern_charges_the_advertised_price_and_rejects_a_repeated_purchase()
    {
        var career = NationTests.Start();
        career.Company.Fortune = 50_000;
        Assert.True(career.LeavePort().Done);
        var settlement = career.Settlements.First(s => s.Kind == SettlementKind.European);
        career.Player.MoveTo(career.Rules.Chart.Aim(settlement.Mark), 0, 0);
        Assert.True(career.VisitSettlement(settlement).Done);

        var current = career.GearOffers().ToArray();
        Assert.NotEmpty(current);
        Assert.Equal(current, career.GearOffers().ToArray());
        var basic = current[0];
        Assert.Equal(Career.GearPrice(basic.Kind, 1) * 11 / 10, basic.Price);
        Assert.True(career.BuyGear(basic).Done);
        var finer = career.GearOffers().Single(item => item.Kind == basic.Kind);
        var before = career.Purse;
        Assert.True(career.BuyGear(finer).Done);
        var loaded = Career.Load(career.Rules, career.Save(), "After purchasing");
        Assert.Equal(2, loaded.Tier(finer.Kind));
        Assert.False(loaded.BuyGear(finer).Done);
        Assert.False(loaded.BuyGear(basic).Done);
        Assert.Equal(before - finer.Price, loaded.Purse);
    }

    [Fact]
    public void The_personal_pistol_advantage_applies_to_only_the_first_strike()
    {
        var start = new FaceOffSituation("A rival", FaceOffTemperament.Proud, true, 0, SwordTier: 1, PistolTier: 2, ArmorTier: 1, JacketTier: 2);
        var blank = new FaceOff(start with { SwordTier = 0, PistolTier = 0, ArmorTier = 0, JacketTier = 0 }, 10);
        var equipped = new FaceOff(start, 10);
        Assert.Equal(.19, (Strike(equipped).Chance - Strike(blank).Chance)!.Value, 6);
        Assert.Contains("Armor", Strike(equipped).Detail);
        Assert.Equal(equipped.Now!.Choices.Single(c => c.Key == "bargain").Chance, blank.Now!.Choices.Single(c => c.Key == "bargain").Chance);
        equipped.Choose("bargain");
        blank.Choose("bargain");
        Assert.DoesNotContain("pistol", Strike(equipped).Detail, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Jacket", Strike(equipped).Detail);
        Assert.Equal(.13, (Strike(equipped).Chance - Strike(blank).Chance)!.Value, 6);

        static SceneChoice Strike(FaceOff face) => face.Now!.Choices.Single(c => c.Key == "strike");
    }

    [Fact]
    public void Armor_can_prevent_a_captains_wound_without_changing_the_exchange_outcome()
    {
        var target = new FaceOffSituation("A rival", FaceOffTemperament.Vain, true, -.1, DifficultyPressure: .1);
        var wounds = new int[3];
        for (ulong seed = 1; seed <= 100; seed++)
        {
            var endings = Enumerable.Range(0, 3).Select(tier => Run(target with { ArmorTier = tier }, seed)).ToArray();
            Assert.All(endings, ending => Assert.Equal((endings[0].Won, endings[0].Lost), (ending.Won, ending.Lost)));
            for (var tier = 0; tier < endings.Length; tier++) if (endings[tier].Wounded) wounds[tier]++;
        }
        Assert.True(wounds[0] > wounds[1] && wounds[1] > wounds[2]);

        static FaceOffResult Run(FaceOffSituation situation, ulong seed)
        {
            var face = new FaceOff(situation, seed);
            while (face.Result is null) face.Choose(face.Won == 2 ? "deal" : "strike");
            return face.Result;
        }
    }

    [Fact]
    public void Rutter_tiers_reveal_distinct_communities_without_claiming_a_visit()
    {
        var career = NationTests.Start();
        foreach (var kind in Enum.GetValues<SettlementKind>())
        {
            var settlement = career.Settlements.First(site => site.Kind == kind
                && (career.Rules.Chart.Marks[site.Mark].Spot() - career.Player.Position).Length > career.Sight
                && (career.Rules.Chart.Aim(site.Mark) - career.Player.Position).Length > career.Sight);
            career.State.Equipment.Remove(Gear.Rutter);
            Assert.False(career.HasSettlementOnChart(settlement));
            career.State.Equipment[Gear.Rutter] = 1;
            Assert.Equal(kind == SettlementKind.European, career.HasSettlementOnChart(settlement));
            career.State.Equipment[Gear.Rutter] = 2;
            Assert.True(career.HasSettlementOnChart(settlement));
            Assert.False(settlement.Discovered);
        }
    }

    [Theory]
    [InlineData(0, 1.0)]
    [InlineData(1, 1.2)]
    [InlineData(2, 1.4)]
    public void Telescope_modifies_sight_before_local_clarity(int tier, double bonus)
    {
        var career = NationTests.Start();
        career.State.Equipment[Gear.Spyglass] = tier;
        Assert.Equal(career.Rules.Weather.Sight * bonus, career.LookoutRange, 6);
        Assert.Equal(career.LookoutRange * career.World.Clearness, career.Sight, 6);
    }

    [Fact]
    public void Storm_instruments_move_the_harm_boundary_and_weather_still_limits_sight()
    {
        var career = NationTests.Start();
        var weather = career.World.Weather!;
        var at = career.Player.Position;
        weather.SetHour(.3);
        career.State.Equipment[Gear.Spyglass] = 2;
        var clearSight = career.Sight;
        const double radius = 400;
        weather.Brew(at, radius, 60);
        var edge = weather.Tuning.StormCore;
        var edgePoint = at + new Vec2((edge - .03) * radius, 0);
        var nextPoint = at + new Vec2((edge - .08) * radius, 0);
        Assert.True(weather.HarmAt(edgePoint, 0) > 0);
        Assert.Equal(0, weather.HarmAt(edgePoint, .05));
        Assert.True(weather.HarmAt(nextPoint, .05) > 0);
        Assert.Equal(0, weather.HarmAt(nextPoint, .10));
        Assert.True(weather.HarmAt(at, .10) > 0);
        Assert.True(career.Sight < clearSight);
        weather.Restore(new WeatherState(.3, weather.Tuning.ClearSeconds, null));
        Assert.Equal(clearSight, career.Sight, 6);
    }

    [Fact]
    public void Medicine_keeps_age_and_wound_recovery_separate()
    {
        var career = NationTests.Start();
        career.State.Wound = 30;
        var first = career.WoundRecoveryRate;
        var age = career.Age;
        career.State.Equipment[Gear.Medicine] = 1;
        Assert.Equal(1.25 * first, career.WoundRecoveryRate, 6);
        career.State.Equipment[Gear.Medicine] = 2;
        Assert.Equal(1.50 * first, career.WoundRecoveryRate, 6);
        Assert.True(career.WoundDays < 30);
        Assert.Equal(age, career.Age);
    }
}
