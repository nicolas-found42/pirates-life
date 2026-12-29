using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class ConquestTests
{
    [Fact]
    public void A_new_government_ends_the_old_blockade_but_keeps_trade_and_earned_pay()
    {
        const string port = "baracoa";
        var career = NationTests.Start(7);
        var untouched = NationTests.Start(7);
        var town = career.State.Ports[port];
        career.LeavePort();
        career.Player.MoveTo(GameData.Chart.Places[port], 0, 0);
        town.Garrison = 5;
        town.Fort = 0;
        town.TreatyUntil = 110;
        town.Leaning = Leaning.Soldier;
        Mission Promise(Errand kind, Progress state)
        {
            var job = new Mission
            {
                Id = career.State.NextMission++, Kind = kind, Giver = Giver.Governor,
                For = Nation.France, Against = Nation.Spain, From = "petitGoave", To = port,
                Title = kind.ToString(), Story = "", State = state, Until = 120, Days = 120,
                Pay = 900, Standing = 3, Cargo = kind == Errand.Freight ? Good.Tobacco : null,
            };
            career.State.Missions.Add(job);
            return job;
        }
        var blockade = Promise(Errand.Blockade, Progress.Taken);
        var freight = Promise(Errand.Freight, Progress.Taken);
        var earned = Promise(Errand.Blockade, Progress.Done);
        Assert.True(career.BeginAssault(port).Done);
        foreach (var key in new[] { "walls-", "treasury-" })
            career.Choose(career.Scene!.Now!.Choices.Last(c => c.Key.StartsWith(key, StringComparison.Ordinal)).Key);
        career.Choose("land");
        career.Choose(career.Scene!.Now!.Choices.MaxBy(c => c.Chance)!.Key);
        career.Choose("ruler-France");

        Assert.Equal(Progress.Failed, blockade.State);
        Assert.Equal(Progress.Taken, freight.State);
        Assert.Equal(Progress.Done, earned.State);
        Assert.Equal(port, career.Destination(earned));
        Assert.Equal(Nation.France, career.Town(port).Nation);
        Assert.Contains("French", town.Governor);
        Assert.Equal(Leaning.None, town.Leaning);
        Assert.Equal(0, town.TreatyUntil);
        Assert.Equal(town.Governor, career.Knows(port)!.Governor);
        Assert.Equal(Nation.Spain, untouched.RulerOf(port));
        Assert.Equal(Nation.Spain, GameData.Rules.Data.Towns[port].Nation);
        var loaded = Career.Load(GameData.Rules, career.Save(), "Handed to France");
        Assert.True(loaded.EnterPort().Done);
        Assert.Equal(Nation.France, loaded.Here!.Nation);
        Assert.DoesNotContain(loaded.State.Missions, m => m.Id == earned.Id);
        Assert.True(loaded.Company.Chest >= earned.Pay);
    }

    [Fact]
    public void Every_crown_keeps_a_working_harbour_for_orders_and_rewards()
    {
        var career = NationTests.Start();
        foreach (var port in career.State.Ports.Keys.Where(k => career.RulerOf(k) == Nation.Spain && k != "baracoa").ToArray())
            career.State.Ports[port].Ruler = Nation.France;
        var saved = Career.Load(career.Rules, career.Save(), "One port left");
        Assert.Equal("baracoa", saved.Capital(Nation.Spain));
        Assert.False(saved.CanChangeRuler("baracoa"));
        Assert.NotNull(saved.AssaultAt("baracoa"));
        Assert.False(saved.CanChangeRuler("tortuga"));
        saved.State.Ports["baracoa"].Ruler = Nation.France;
        Assert.Throws<DataFileException>(() => Career.Load(saved.Rules, saved.Save(), "No port left"));
    }

    [Theory]
    [InlineData("ruler")]
    [InlineData("orphan")]
    [InlineData("two-captains")]
    [InlineData("replacement-number")]
    [InlineData("escaped-crew")]
    [InlineData("negative-haul")]
    [InlineData("defence")]
    [InlineData("invented-clue")]
    public void Invalid_rival_and_town_records_cannot_replace_a_career(string damage)
    {
        var career = NationTests.Start();
        var state = career.State;
        switch (damage)
        {
            case "ruler": state.Ports["tortuga"].Ruler = Nation.England; break;
            case "orphan": state.Rivals[0].Vessel = state.NextVessel + 3; break;
            case "two-captains": state.Rivals[0].Vessel = state.Rivals[1].Vessel; break;
            case "replacement-number": state.NextRival = 0; break;
            case "escaped-crew": state.Rivals[0].EscapedHands = 5; break;
            case "negative-haul": state.Rivals[0].GreatHaul = -1; break;
            case "defence": state.Ports["portRoyal"].DefenceLoss = .51; break;
            case "invented-clue": state.Rivals[0].Encounters.Clues.Add(RivalClueSource.Sighted); break;
        }
        Assert.Throws<DataFileException>(() => Career.Load(career.Rules, career.Save(), damage));
    }
}
