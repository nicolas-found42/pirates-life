using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class HideoutRaidTests
{
    [Fact]
    public void Threat_names_a_real_ship_and_lookout_buys_six_days_to_act()
    {
        var baseline = ClaimCove();
        var improved = ClaimCove();
        baseline.State.Hideout.Exposure = improved.State.Hideout.Exposure = 72;
        improved.State.Hideout.Lookout = 2;
        var ordinary = SendPatrol(baseline);
        var watched = SendPatrol(improved);

        baseline.Pass(1);
        improved.Pass(1);
        var first = Assert.IsType<HideoutRaid>(baseline.Raid);
        var second = Assert.IsType<HideoutRaid>(improved.Raid);
        Assert.Equal(ordinary.Id, first.Vessel);
        Assert.Equal(watched.Id, second.Vessel);
        Assert.Equal(first.Due + 6, second.Due);
        Assert.Contains(improved.HideoutLookout(), report => report.Contains($"Expect the {watched.Name} to raid"));
        Assert.Empty(baseline.HideoutLookout());
    }

    [Fact]
    public void An_unattended_raid_loots_the_cove_and_damages_a_building_after_reload()
    {
        var career = ClaimCove();
        career.State.Hideout.Storehouse = 2;
        career.State.Hideout.Lookout = 2;
        career.State.Hideout.Gold = 1000;
        career.State.Hideout.Goods[Good.Logwood] = 12;
        career.State.Hideout.Exposure = 80;
        SendPatrol(career);
        career.Pass(1);
        var raid = Assert.IsType<HideoutRaid>(career.Raid);
        Assert.True(raid.Strength > career.HideoutDefence);
        Glad(career.LeaveHideout());
        Glad(NationTests.Call(career, "tortuga"));
        var saved = career.Save();
        var restored = Career.Load(career.Rules, saved, "A cove without defenders");
        Assert.Equal(raid, restored.Raid);
        Assert.False(restored.ChooseHideoutRaid("defend").Done);
        while (restored.Day < raid.Due) restored.Pass(.5);
        Assert.Null(restored.Raid);
        Assert.Equal(1, restored.State.Hideout.Storehouse);
        Assert.Equal(550, restored.State.Hideout.Gold);
        Assert.Equal(6, restored.State.Hideout.Goods[Good.Logwood]);
        Assert.Equal("tortuga", restored.State.InPort);
        Assert.Contains(restored.Log, l => l.Text.Contains("broke through"));

        Glad(restored.LeavePort());
        restored.Player.MoveTo(restored.Rules.Chart.Aim(restored.HomeCove!.Mark), 0, 0);
        Glad(restored.VisitHideout());
        restored.Company.Fortune = restored.HideoutUpgradeCost(HideoutBuilding.Storehouse);
        Glad(restored.UpgradeHideout(HideoutBuilding.Storehouse));
        Assert.Equal(2, restored.State.Hideout.Storehouse);
        Assert.Equal(0, restored.Company.Fortune);
        Assert.Equal(550, restored.State.Hideout.Gold);
        Assert.Equal(6, restored.State.Hideout.Goods[Good.Logwood]);
    }

    [Fact]
    public void The_flagship_can_defend_or_save_half_the_stores_and_each_resolves_once()
    {
        var defend = ClaimCove();
        var evacuate = ClaimCove();
        foreach (var career in new[] { defend, evacuate })
        {
            career.State.Hideout.Storehouse = 2;
            career.State.Hideout.Gold = 1000;
            career.State.Hideout.Goods[Good.Logwood] = 12;
            career.State.Hideout.Exposure = 80;
            // Add a battle-ready flagship so it can tip the balance against the patrol.
            career.Player.Fit(crew: career.BerthLimit);
            SendPatrol(career).Guns = 15;
            career.Pass(1);
            Assert.NotNull(career.Raid);
        }

        Glad(defend.ChooseHideoutRaid("defend"));
        Assert.Contains(defend.Log, l => l.Text.Contains("drove off"));
        Assert.True(defend.Player.Hull < 1);
        Assert.Equal(1000, defend.State.Hideout.Gold);
        Assert.False(defend.ChooseHideoutRaid("defend").Done);

        var gold = evacuate.Company.Chest;
        var hull = evacuate.Player.Hull;
        Glad(evacuate.ChooseHideoutRaid("evacuate"));
        Assert.Equal(gold + 500, evacuate.Company.Chest);
        Assert.Equal(6, evacuate.Company.Cargo[Good.Logwood]);
        Assert.Equal(275, evacuate.State.Hideout.Gold);
        Assert.Equal(hull, evacuate.Player.Hull);
        Assert.False(evacuate.ChooseHideoutRaid("evacuate").Done);
    }

    [Fact]
    public void An_officer_and_ship_stay_to_defend_the_cove_when_you_sail()
    {
        var career = NationTests.Start();
        career.Company.Fortune += 10000;
        var officer = OfficerTests.Hire(career, Job.Boatswain);
        var prize = new Prize
        {
            Name = "Cove Sloop", Kind = career.Player.Kind, Crew = career.Rules.Ships[career.Player.Kind].Crew,
            Guns = career.Player.Guns, Hull = 1, Sails = 1, Ship = -1,
        };
        career.State.Prizes.Add(prize);
        Glad(career.Assign(prize, officer));
        ClaimCove(career);
        var fleetCount = career.FleetCount;
        Glad(career.OrderHideoutGuard(prize));
        Assert.Equal(fleetCount, career.FleetCount);
        Assert.Same(prize, Assert.Single(career.HideoutGuards));
        Assert.Same(prize, career.CommandOf(officer));
        Assert.Empty(career.State.Prizes);
        Assert.Null(career.Aboard(Job.Boatswain));

        career.State.Hideout.Battery = 3;
        career.State.Hideout.Gold = 1000;
        career.State.Hideout.Exposure = 80;
        SendPatrol(career);
        career.Pass(1);
        var raid = Assert.IsType<HideoutRaid>(career.Raid);
        Assert.True(career.HideoutDefence > raid.Strength);
        Glad(career.LeaveHideout());
        var saved = career.Save();
        var restored = Career.Load(career.Rules, saved, "Guarding the hideout");
        Assert.Equal(saved, restored.Save());
        restored.Pass(raid.Due - restored.Day);
        Assert.Null(restored.Raid);
        Assert.Equal(1000, restored.State.Hideout.Gold);
        Assert.Contains(restored.Log, l => l.Text.Contains("drove off"));
        var guard = Assert.Single(restored.HideoutGuards);
        Assert.True(guard.Hull < 1);
        Assert.False(restored.OrderHideoutGuard(guard).Done);
        Glad(restored.VisitHideout());
        Glad(restored.OrderHideoutGuard(guard));
        Assert.Empty(restored.HideoutGuards);
        Assert.Same(guard, Assert.Single(restored.State.Prizes));
        Assert.Equal(fleetCount, restored.FleetCount);
    }

    private static Career ClaimCove(Career? career = null)
    {
        career ??= NationTests.Start();
        if (career.State.InPort is not null) Glad(career.LeavePort());
        var cove = Career.Coves.First();
        career.Player.MoveTo(career.Rules.Chart.Aim(cove.Mark), 0, 0);
        Glad(career.FoundHideout(cove));
        return career;
    }

    private static Vessel SendPatrol(Career career)
    {
        career.State.Standing[Nation.Spain] = -100;
        var attacker = career.State.Vessels.First(v => v.Trade == Trade.Warship && v.Nation == Nation.Spain && v.Ship < 0 && v.Prey is null);
        var chart = career.Rules.Chart;
        var at = career.Player.Position;
        attacker.Position = at;
        attacker.Lying = false;
        attacker.Along = 0;
        attacker.Guns = 22;
        attacker.Crew = 60;
        attacker.Hull = 1;
        attacker.Sails = .25;
        attacker.Way = chart.RouteFrom(at, attacker.To);
        return attacker;
    }

    private static void Glad(Reply reply) => Assert.True(reply.Done, reply.Text);
}
