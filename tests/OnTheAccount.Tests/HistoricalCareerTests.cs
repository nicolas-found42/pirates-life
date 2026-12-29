using System.Text.Json.Nodes;
using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class HistoricalCareerTests
{
    [Fact]
    public void Historical_eras_change_opening_year_wars_port_rulers_and_scale()
    {
        var england = new CaptainProfile(Gender.Man, 0, Nation.England, Specialty.Navigation);
        var era1600 = new Career(GameData.Rules, seed: 11, profile: england, startYear: 1600);
        var era1660 = new Career(GameData.Rules, seed: 11, profile: england, startYear: 1660);
        var era1690 = new Career(GameData.Rules, seed: 11, profile: england, startYear: 1690);

        Assert.Equal(new DateOnly(1600, 3, 1), era1600.Date);
        Assert.Equal(new DateOnly(1660, 3, 1), era1660.Date);
        Assert.Equal(new DateOnly(1690, 3, 1), era1690.Date);
        Assert.Equal(20, era1600.Age);
        Assert.Equal(20, era1660.Age);

        // 1600: Spain rules Port Royal & Curaçao and is at war with England & Netherlands (France at peace).
        Assert.Equal(Nation.Spain, era1600.RulerOf("portRoyal"));
        Assert.Equal(Nation.Spain, era1600.RulerOf("curacao"));
        Assert.True(era1600.AtWar(Nation.England, Nation.Spain));
        Assert.False(era1600.AtWar(Nation.England, Nation.France));

        // 1660: Port Royal is English, Curaçao is Dutch, and England/France fight Spain.
        Assert.Equal(Nation.England, era1660.RulerOf("portRoyal"));
        Assert.Equal(Nation.Netherlands, era1660.RulerOf("curacao"));
        Assert.True(era1660.AtWar(Nation.England, Nation.Spain));
        Assert.True(era1660.AtWar(Nation.England, Nation.Netherlands));

        // 1690: Nine Years' War — France vs England/Spain/Netherlands.
        Assert.True(era1690.AtWar(Nation.England, Nation.France));
        Assert.False(era1690.AtWar(Nation.England, Nation.Spain));

        // Frontier scale reduces 1600 colonial populations relative to 1690.
        Assert.True(era1600.State.Ports["havana"].Population < era1690.State.Ports["havana"].Population);

        // Home port selection respects 1600 sovereignty (Dutch captain uses Saba while Curaçao and Eustatius are inactive).
        var dutch = new CaptainProfile(Gender.Woman, 1, Nation.Netherlands, Specialty.Charm);
        var dutch1600 = new Career(GameData.Rules, seed: 13, profile: dutch, homePort: true, startYear: 1600);
        Assert.Equal("saba", dutch1600.State.InPort);
        Assert.False(dutch1600.IsActivePort("eustatius"));
        Assert.Equal(Nation.Netherlands, dutch1600.RulerOf("eustatius"));

        // Save/load preserves StartYear and date cleanly; unsupported era throws.
        var saved = era1600.Save();
        var loaded = Career.Load(GameData.Rules, saved, "1600 save");
        Assert.Equal(saved, loaded.Save());
        Assert.Equal(1600, loaded.StartYear);
        Assert.Equal(new DateOnly(1600, 3, 1), loaded.Date);
        Assert.Throws<ArgumentException>(() => new Career(GameData.Rules, seed: 11, startYear: 1750));
    }

    [Fact]
    public void Starting_resources_vary_by_nationality_era_and_lowest_difficulty_bonus()
    {
        var eng1660 = Career.StartingKitFor(GameData.Rules, Nation.England, 1660, Difficulty.AbleSeaman);
        var spain1660 = Career.StartingKitFor(GameData.Rules, Nation.Spain, 1660, Difficulty.AbleSeaman);
        var dutch1660 = Career.StartingKitFor(GameData.Rules, Nation.Netherlands, 1660, Difficulty.AbleSeaman);
        var eng1600 = Career.StartingKitFor(GameData.Rules, Nation.England, 1600, Difficulty.AbleSeaman);
        var eng1660Landsman = Career.StartingKitFor(GameData.Rules, Nation.England, 1660, Difficulty.Landsman);

        // Across nations in the same era (1660), ship/crew/guns/gold differ.
        Assert.NotEqual(eng1660.Ship, spain1660.Ship);
        Assert.NotEqual(eng1660.Fortune, dutch1660.Fortune);

        // Changing only the era for the same nation changes ship/crew/guns/gold.
        Assert.True(eng1660.Crew > eng1600.Crew);
        Assert.True(eng1660.Guns > eng1600.Guns);
        Assert.True(eng1660.Fortune > eng1600.Fortune);

        // Lowest difficulty (Landsman) adds exactly 500 pesos.
        Assert.Equal(eng1660.Fortune + Career.LandsmanGoldBonus, eng1660Landsman.Fortune);

        // Actual constructed Career reflects the kit on the player ship & company purse.
        var profile = new CaptainProfile(Gender.Man, 0, Nation.England, Specialty.Gunnery);
        var career = new Career(GameData.Rules, seed: 17, profile: profile, difficulty: Difficulty.Landsman, startYear: 1660);
        Assert.Equal(eng1660Landsman.Ship, career.Player.Kind);
        Assert.Equal(eng1660Landsman.Crew, career.Player.Crew);
        Assert.Equal(eng1660Landsman.Guns, career.Player.Guns);
        Assert.Equal(eng1660Landsman.Fortune, career.Company.Fortune);
    }

    [Fact]
    public void Promotions_award_land_in_50_acre_units_and_grant_rank_discounts_on_fittings()
    {
        var career = NationTests.Start(seed: 21);
        Assert.True(NationTests.Call(career, "portRoyal").Done);
        career.Company.Fortune = 50000;
        career.State.Standing[Nation.England] = 100;

        var baseCost = career.FittingCost(Fitting.CleanHull);
        Assert.True(baseCost > 0);
        Assert.Equal(0, career.TotalLandAcres);

        // Rank 1 (Privateer): letter of marque, 0 acres, full fitting cost.
        Assert.True(career.AcceptHonour().Done);
        Assert.Equal(1, career.With(Nation.England).Rank);
        Assert.Equal(0, career.TotalLandAcres);
        Assert.Equal(baseCost, career.FittingCost(Fitting.CleanHull));

        // Rank 2 (Captain): +50 acres.
        Assert.True(career.AcceptHonour().Done);
        Assert.Equal(50, career.With(Nation.England).LandAcres);
        Assert.Equal(0, career.TotalLandAcres % 50);

        // Rank 3 (Commodore): +100 acres (150 total).
        Assert.True(career.AcceptHonour().Done);
        Assert.Equal(150, career.With(Nation.England).LandAcres);

        // Rank 4 (Knight): +150 acres (300 total), 25% fitting discount.
        Assert.True(career.AcceptHonour().Done);
        Assert.Equal(300, career.With(Nation.England).LandAcres);
        var knightCost = career.FittingCost(Fitting.CleanHull);
        Assert.True(knightCost < baseCost && knightCost > 0);

        // Rank 5 (Vice-Admiral): +250 acres (550 total), 50% fitting discount.
        Assert.True(career.AcceptHonour().Done);
        Assert.Equal(550, career.With(Nation.England).LandAcres);
        var admiralCost = career.FittingCost(Fitting.CleanHull);
        Assert.True(admiralCost < knightCost && admiralCost > 0);

        // Rank 6 (Lieutenant-Governor / top rank): +500 acres (1050 total), fittings FREE (0 pesos)!
        Assert.True(career.AcceptHonour().Done);
        Assert.Equal(1050, career.With(Nation.England).LandAcres);
        Assert.Equal(0, career.FittingCost(Fitting.CleanHull));

        // Can install fitting at top rank even with 0 spendable fortune.
        career.Company.Fortune = 0;
        var fit = career.FitShip(Fitting.CleanHull);
        Assert.True(fit.Done, fit.Text);
        Assert.Contains("crown’s expense", fit.Text);
        Assert.True(career.Fitted(Fitting.CleanHull));

        // Reducing rank and re-promoting does NOT double-award land grants.
        career.With(Nation.England).Rank = 4;
        Assert.True(career.AcceptHonour().Done);
        Assert.Equal(1050, career.With(Nation.England).LandAcres);
    }

    [Fact]
    public void Division_locks_protected_retirement_savings_and_land_increases_retirement_score()
    {
        var c = NationTests.Start(seed: 27);
        c.Company.Fortune = 400;
        c.Company.Chest = 8000;
        var share = c.Forecast().Yours; // 2000 pesos
        var expectedProtected = c.ProtectedDivisionGain(share); // 1500 pesos (75%)
        Assert.Equal(1500, expectedProtected);
        Assert.True(c.Divide().Done);

        Assert.Equal(expectedProtected, c.ProtectedSavings);
        Assert.Equal(400 + share, c.Company.Fortune);
        Assert.Equal(400 + share - expectedProtected, c.SpendableFortune);
        Assert.Equal(c.SpendableFortune, c.Purse);

        // Spend down spendable fortune on goods; protected savings (1500) remain untouchable for both goods and fittings.
        Assert.True(NationTests.Call(c, "portRoyal").Done);
        c.Buy(Good.Luxuries, 20);
        Assert.True(c.Company.Fortune >= c.ProtectedSavings);
        Assert.True(c.SpendableFortune < c.FittingCost(Fitting.CleanHull));
        Assert.True(c.Company.Fortune > c.FittingCost(Fitting.CleanHull));
        Assert.False(c.FitShip(Fitting.CleanHull).Done);

        // END-06: Compare retirement scores at equal savings/fortune with 0 acres vs 500 acres.
        var noLand = NationTests.Start(seed: 31);
        var withLand = NationTests.Start(seed: 31);
        noLand.Company.Fortune = 5000;
        noLand.Company.Chest = 2000;
        withLand.Company.Fortune = 5000;
        withLand.Company.Chest = 2000;
        withLand.With(Nation.England).LandAcres = 500;
        Assert.True(noLand.Retire().Done);
        Assert.True(withLand.Retire().Done);

        Assert.True(withLand.Epilogue!.Score > noLand.Epilogue!.Score);
        Assert.Equal(500, withLand.Epilogue.LandAcres);
        Assert.True(withLand.Epilogue.ProtectedSavings > 0);
        Assert.Contains(withLand.Epilogue.Lines, l => l.Contains("500 acres"));
        Assert.Contains(withLand.Epilogue.Lines, l => l.Contains("protected retirement savings"));
    }

    [Fact]
    public void Every_ending_names_explicit_residence_city_and_companions_and_validation_rejects_bad_data()
    {
        var portRoyalCareer = NationTests.Start(seed: 37);
        Assert.True(NationTests.Call(portRoyalCareer, "portRoyal").Done);
        portRoyalCareer.Company.Chest = 1600;
        Assert.True(portRoyalCareer.Retire().Done);

        var tortugaCareer = NationTests.Start(seed: 37);
        tortugaCareer.Company.Chest = 1600;
        Assert.True(tortugaCareer.Retire().Done);

        Assert.Equal("Port Royal", portRoyalCareer.Epilogue!.Residence);
        Assert.Equal("Tortuga", tortugaCareer.Epilogue!.Residence);
        Assert.NotEqual(portRoyalCareer.Epilogue.Residence, tortugaCareer.Epilogue.Residence);
        Assert.NotEmpty(portRoyalCareer.Epilogue.Companions!);
        Assert.NotEmpty(tortugaCareer.Epilogue.Companions!);
        Assert.Contains(portRoyalCareer.Epilogue.Lines, l => l.Contains("took up residence in Port Royal"));

        // A married captain retiring away from their spouse's home port keeps one consistent residence across header and narrative.
        var marriedAway = NationTests.Start(seed: 39);
        var vale = marriedAway.Rules.Data.Partners.Single(p => p.Id == "vale"); // Tortuga
        marriedAway.State.Partners.Add(new Partner { Id = vale.Id, Relationship = Relationship.Married, Helped = true });
        marriedAway.State.MarriedOnce = vale.Id;
        Assert.True(NationTests.Call(marriedAway, "portRoyal").Done);
        marriedAway.Company.Chest = 1600;
        Assert.True(marriedAway.Retire().Done);
        Assert.Equal("Port Royal", marriedAway.Epilogue!.Residence);
        Assert.Contains(marriedAway.Epilogue.Lines, l => l.Contains("You settled in Port Royal with your spouse, Mara Vale."));
        Assert.DoesNotContain(marriedAway.Epilogue.Lines, l => l.Contains("You settled in Tortuga"));

        // Save/load preserves ending Residence, Companions, LandAcres, ProtectedSavings.
        var saved = portRoyalCareer.Save();
        var loaded = Career.Load(GameData.Rules, saved, "Retirement residence");
        Assert.Equal(saved, loaded.Save());
        Assert.Equal("Port Royal", loaded.Epilogue!.Residence);

        // Tampering with ProtectedSavings > Fortune or non-50-acre land grant is rejected on load.
        var badSavings = NationTests.Start(seed: 41);
        badSavings.Company.ProtectedSavings = badSavings.Company.Fortune + 50;
        Assert.Throws<DataFileException>(() => Career.Load(GameData.Rules, badSavings.Save(), "Bad protected savings"));

        var badAcres = NationTests.Start(seed: 41);
        badAcres.With(Nation.England).LandAcres = 35; // Not a multiple of 50
        Assert.Throws<DataFileException>(() => Career.Load(GameData.Rules, badAcres.Save(), "Bad land grant"));
    }
}
