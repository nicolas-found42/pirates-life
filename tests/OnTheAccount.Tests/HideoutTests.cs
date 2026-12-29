using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class HideoutTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Nearby_merchants_keep_sailing_while_the_crew_builds_at_the_cove(bool founding)
    {
        var career = founding ? NationTests.Start() : Established();
        Assert.True(founding ? career.LeavePort().Done : career.LeaveHideout().Done);
        var cove = Career.Coves[0];
        var (merchant, hull) = MerchantOff(career, cove);
        var start = hull.Position;

        if (founding) Assert.True(career.FoundHideout(cove).Done);
        else
        {
            Assert.True(career.VisitHideout().Done);
            Assert.True(career.UpgradeHideout(HideoutBuilding.Dock).Done);
        }

        Assert.NotEqual(start, merchant.Position);
        Assert.Equal(-1, merchant.Ship);
        Assert.Null(career.World.Find(hull.Id));
        var restored = Career.Load(career.Rules, career.Save(), "Trade off the cove");
        Assert.Equal(merchant.Position, restored.State.Vessels.Single(v => v.Id == merchant.Id).Position);
    }

    [Fact]
    public void A_short_visit_restores_the_same_nearby_merchant_on_the_first_sailing_tick()
    {
        var career = Established();
        Assert.True(career.LeaveHideout().Done);
        var (merchant, hull) = MerchantOff(career, career.HomeCove!);
        hull.Fit(hull: .75);

        Assert.True(career.VisitHideout().Done);
        Assert.Null(career.World.Find(hull.Id));
        Assert.True(career.LeaveHideout().Done);
        career.Step();
        var returned = Assert.IsType<Ship>(career.World.Find(merchant.Ship));
        Assert.Same(merchant, career.VesselOf(returned));
        Assert.Equal(.75, returned.Hull);
    }

    [Fact]
    public void Founding_and_building_take_personal_money_and_need_a_real_anchorage()
    {
        var career = NationTests.Start();
        var cove = Career.Coves[0];
        Assert.False(career.FoundHideout(cove).Done);
        Assert.True(career.LeavePort().Done);
        foreach (var candidate in Career.Coves)
        {
            var anchorage = GameData.Chart.Aim(candidate.Mark);
            Assert.True(GameData.Chart.FromShoal(anchorage) >= 40);
            career.Player.MoveTo(anchorage, 0, 0);
            Assert.Equal(candidate, career.NearbyCove);
        }

        SailTo(career, cove);
        career.Company.Fortune = Career.HideoutFoundingCost;
        career.Company.Chest = 2000;
        var began = career.Day;
        Assert.True(career.FoundHideout(cove).Done);
        Assert.Equal(began + 7, career.Day);
        Assert.Equal(0, career.Company.Fortune);
        Assert.Equal(2000, career.Company.Chest);
        Assert.Null(career.State.InPort);
        Assert.True(career.VisitingHideout);
        Assert.False(career.AtSea);
        var dock = HideoutBuilding.Dock;
        Assert.False(career.UpgradeHideout(dock).Done);
        career.Company.Fortune = career.HideoutUpgradeCost(dock);
        Assert.True(career.UpgradeHideout(dock).Done);
        Assert.Equal(1, career.HideoutLevel(dock));
        Assert.Equal(began + 10, career.Day);
        Assert.Equal(0, career.Company.Fortune);
    }

    [Fact]
    public void A_complete_hideout_costs_30980_personal_pesos_and_97_days()
    {
        var career = NationTests.Start();
        career.Company.Fortune = 50000;
        Assert.True(career.LeavePort().Done);
        var began = career.Day;
        var cove = Career.Coves[0];
        SailTo(career, cove);
        Assert.True(career.FoundHideout(cove).Done);
        foreach (var building in Enum.GetValues<HideoutBuilding>())
        {
            for (int level = 1; level <= 3; level++)
            {
                Assert.True(career.UpgradeHideout(building).Done);
                Assert.Equal(level, career.HideoutLevel(building));
            }
            Assert.False(career.UpgradeHideout(building).Done);
        }

        var replay = Career.Load(career.Rules, career.Save(), "A complete hideout");
        Assert.Equal(began + 97, replay.Day);
        Assert.Equal(50000 - 30980, replay.Company.Fortune);
        Assert.Equal(3, replay.HideoutBerths);
        Assert.Equal(48, replay.HideoutCargoCapacity);
        Assert.Equal(12000, replay.HideoutGoldCapacity);
        Assert.All(Enum.GetValues<HideoutBuilding>(), building => Assert.Equal(3, replay.HideoutLevel(building)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Deposited_plunder_counts_and_is_paid_once_from_either_anchorage(bool divideAtCove)
    {
        var career = Established();
        Assert.True(career.UpgradeHideout(HideoutBuilding.Storehouse).Done);
        career.Company.Chest = 2800;
        var perMan = career.EachHas;
        Assert.True(career.StoreHideoutGold(2200).Done);
        Assert.Equal(perMan, career.EachHas);
        Assert.Equal(600, career.Company.Chest);
        Assert.Equal(2200, career.State.Hideout.Gold);
        Assert.True(career.StoreHideoutGold(-200).Done);
        Assert.Equal(perMan, career.EachHas);
        Assert.Equal(2800, career.Forecast().Chest);
        Assert.False(career.StoreHideoutGold(900).Done);

        var replay = Career.Load(career.Rules, career.Save(), "stored plunder");
        Assert.Equal(career.Save(), replay.Save());
        Assert.False(replay.VisitingHideout);
        if (divideAtCove) Assert.True(replay.VisitHideout().Done);
        else Assert.True(NationTests.Call(replay, "tortuga").Done);
        var fortune = replay.Company.Fortune;
        var share = replay.Forecast();
        Assert.True(replay.Divide().Done);
        Assert.Equal(fortune + share.Yours, replay.Company.Fortune);
        Assert.Equal(0, replay.Company.Chest);
        Assert.Equal(0, replay.State.Hideout.Gold);
        Assert.False(replay.Divide().Done);
    }

    [Fact]
    public void Trading_storage_and_berths_can_be_recovered_after_a_building_is_damaged()
    {
        var career = Established();
        Assert.True(career.UpgradeHideout(HideoutBuilding.Storehouse).Done);
        Assert.True(career.UpgradeHideout(HideoutBuilding.Dock).Done);
        career.Company.Chest = 400;
        career.Company.Cargo[Good.Sugar] = 5;
        Assert.True(career.StoreHideoutGold(400).Done);
        Assert.True(career.StoreHideoutGood(Good.Sugar, 5).Done);
        var prize = new Prize
        {
            Name = "Isabel", Kind = career.Player.Kind, Ship = -1,
            Crew = career.Flagship.MinCrew, Hull = .7, Sails = .6, Guns = 5,
        };
        career.State.Prizes.Add(prize);
        Assert.True(career.BerthPrize(prize).Done);
        Assert.Empty(career.State.Prizes);
        Assert.DoesNotContain(career.World.Ships, ship => ship.Id == prize.Ship);
        Assert.True(career.Divide().Done);
        Assert.Single(career.State.Hideout.Berths);
        career.State.Hideout.Dock = 0;
        career.State.Hideout.Storehouse = 0;
        var replay = Career.Load(career.Rules, career.Save(), "damaged dock");
        Assert.True(replay.VisitHideout().Done);
        Assert.Equal(0, replay.HideoutCargoCapacity);
        Assert.False(replay.StoreHideoutGood(Good.Sugar, 1).Done);
        Assert.True(replay.StoreHideoutGood(Good.Sugar, -5).Done);
        Assert.Equal(5, replay.Company.Cargo[Good.Sugar]);
        replay.Player.Fit(crew: 2 * replay.Flagship.MinCrew);
        var saved = Assert.Single(replay.State.Hideout.Berths);
        Assert.True(replay.UnberthPrize(saved).Done);
        Assert.Same(saved, Assert.Single(replay.State.Prizes));
        Assert.Empty(replay.State.Hideout.Berths);
        Assert.Equal(replay.Flagship.MinCrew, replay.Player.Crew);
        Assert.Equal(.7, saved.Hull);
        Assert.False(replay.UnberthPrize(saved).Done);
    }

    [Fact]
    public void Dividing_at_the_cove_removes_an_ordinary_prize_from_the_nearby_water()
    {
        var career = Established();
        Assert.True(career.LeaveHideout().Done);
        var prize = new Prize
        {
            Name = "Alicia", Kind = career.Player.Kind, Ship = -1,
            Crew = career.Flagship.MinCrew, Hull = 1, Sails = 1, Guns = 4,
        };
        career.State.Prizes.Add(prize);
        career.Step();
        Assert.True(prize.Ship >= 0);
        var ship = Assert.IsType<Ship>(career.World.Find(prize.Ship));
        Assert.True(career.VisitHideout().Done);

        Assert.True(career.Divide().Done);
        Assert.Empty(career.State.Prizes);
        Assert.DoesNotContain(ship, career.World.Ships);
        Assert.Null(career.World.Find(ship.Id));
        var save = career.Save();
        Assert.Equal(save, Career.Load(career.Rules, save, "second voyage").Save());
    }

    [Fact]
    public void Dock_and_tavern_provide_real_services_and_a_new_cove_starts_with_no_buildings()
    {
        var career = Established();
        Assert.True(career.UpgradeHideout(HideoutBuilding.Dock).Done);
        Assert.True(career.UpgradeHideout(HideoutBuilding.Tavern).Done);
        Assert.True(career.UpgradeHideout(HideoutBuilding.Tavern).Done);
        Assert.True(career.UpgradeHideout(HideoutBuilding.Tavern).Done);
        Assert.False(career.UpgradeHideout(HideoutBuilding.Tavern).Done);
        career.Player.Fit(.72, .51);
        Assert.True(career.RepairAtHideout().Done);
        Assert.Equal(1, career.Player.Hull);
        Assert.Equal(1, career.Player.Sails);
        var crew = (int)career.Player.Crew;
        var willing = career.HideoutRecruits;
        Assert.True(willing > 0);
        Assert.True(career.RecruitAtHideout(willing).Done);
        Assert.Equal(crew + willing, career.Player.Crew);
        Assert.False(career.RecruitAtHideout(1).Done);
        Assert.True(career.HearHideoutRumours().Done);
        Assert.Contains(career.State.Notebook.Values, report => report.Source.Contains(career.HomeCove!.Name));
        Assert.False(career.HearHideoutRumours().Done);

        Assert.True(career.LeaveHideout().Done);
        var destination = Career.Coves[1];
        SailTo(career, destination);
        Assert.True(career.FoundHideout(destination).Done);
        Assert.Equal(destination, career.HomeCove);
        Assert.Equal(0, career.HideoutLevel(HideoutBuilding.Dock));
        Assert.Equal(0, career.HideoutLevel(HideoutBuilding.Tavern));
    }

    private static Career Established()
    {
        var career = NationTests.Start();
        career.Company.Fortune = 100000;
        Assert.True(career.LeavePort().Done);
        SailTo(career, Career.Coves[0]);
        Assert.True(career.FoundHideout(Career.Coves[0]).Done);
        return career;
    }

    private static void SailTo(Career career, Cove cove)
    {
        career.Player.MoveTo(GameData.Chart.Aim(cove.Mark), 0, 0);
    }

    private static (Vessel, Ship) MerchantOff(Career career, Cove cove)
    {
        var at = career.Rules.Chart.Aim(cove.Mark);
        var merchant = career.State.Vessels.First(v => v.Trade == Trade.Merchant && v.Ship < 0);
        TrafficTests.Lay(career, merchant, at, career.Rules.Chart.Seaward(at) * 150, "portRoyal");
        return (merchant, Assert.IsType<Ship>(career.World.Find(merchant.Ship)));
    }
}
