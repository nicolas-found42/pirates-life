using System.Text.Json.Nodes;
using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class HistoryTests
{
    [Fact]
    public void Port_Royal_warns_captains_then_takes_damage_and_accepts_relief_once()
    {
        var career = NationTests.Start();
        Assert.True(NationTests.Call(career, "portRoyal").Done);
        var day = new DateOnly(1692, 6, 7);
        Jump(career, day.AddDays(-4));
        career.Pass(1);
        Assert.Contains(career.HistoryReports, report => report.Title == "Tremors in Jamaica" && report.Rumour);
        Assert.True(career.TavernReport()?.Rumour);
        Assert.DoesNotContain(career.HistoryReports, report => report.Relief);
        var market = career.State.Ports["portRoyal"];
        var population = market.Population;
        var stock = market.Stores[Good.Provisions];

        career.Pass(3);
        Assert.InRange(market.Population, 1, population / 2);
        Assert.True(market.Stores[Good.Provisions] < stock * .75);
        Assert.Contains(career.TreasureCourses, h => h.Title == "The sunken quay");
        var portReport = Assert.Single(career.HistoryReports, report => report.Relief);
        Assert.Equal(day, portReport.Date);
        Assert.Equal(portReport, career.TavernReport());

        career.Company.Cargo[Good.Provisions] = 14;
        var purse = career.Purse;
        Assert.True(career.BringEarthquakeRelief().Done);
        Assert.Equal(4, career.Company.Cargo[Good.Provisions]);
        Assert.Equal(purse + 400, career.Purse);
        Assert.False(career.BringEarthquakeRelief().Done);
        var loaded = Career.Load(career.Rules, career.Save(), "Relief for Port Royal");
        Assert.Equal(market.Population, loaded.State.Ports["portRoyal"].Population);
        Assert.False(loaded.BringEarthquakeRelief().Done);
        Assert.Contains(loaded.TreasureCourses, h => h.Title == "The sunken quay");
    }

    [Fact]
    public void The_fleet_wreck_cannot_be_repriced_as_a_rival_cache()
    {
        var career = NationTests.Start();
        Jump(career, new DateOnly(1715, 7, 30));
        career.Pass(1);
        var file = JsonNode.Parse(career.Save())!;
        file["career"]!["fleetWreck"]!["cacheTitle"] = "A rival’s cache";
        Assert.Throws<DataFileException>(() => Career.Load(career.Rules, file.ToJsonString(), "Mixed chart"));
    }

    [Fact]
    public void Florida_salvage_race_pays_the_remaining_silver_after_reload()
    {
        var career = NationTests.Start();
        var day = new DateOnly(1715, 7, 31);
        Jump(career, day.AddDays(-8));
        career.Pass(1);
        Assert.Contains(career.HistoryReports, h => h.Title == "Silver ships leaving Havana");
        Assert.Null(career.TavernReport());
        Assert.Null(career.State.FleetWreck);
        career.Pass(7);
        var wreck = Assert.IsType<TreasureHunt>(career.State.FleetWreck);
        Assert.Contains(wreck, career.TreasureCourses);
        Jump(career, day.AddDays(31));
        Assert.True(career.LeavePort().Done);
        career.Player.MoveTo(career.Rules.Chart.Aim(wreck.Mark), 0, 0);
        career.World.Weather!.Restore(new WeatherState(.32, 1000, null));
        Assert.True(career.TakeWreckBearings(wreck).Done);

        var loaded = Career.Load(career.Rules, career.Save(), "Fleet salvage");
        var recovered = Assert.IsType<TreasureHunt>(loaded.State.FleetWreck);
        Assert.NotEqual(recovered.Mark, recovered.Reference);
        var marks = loaded.Rules.Chart.Marks;
        Assert.Equal((marks[recovered.Mark].Spot() - marks[recovered.Reference].Spot()).Bearing, recovered.ShownBearing);
        Assert.Equal(wreck.ShownBearing, recovered.ShownBearing);
        var clue = loaded.WreckClue(recovered);
        foreach (var station in loaded.SalvageSites(recovered).ToArray())
            Assert.True(loaded.SoundWreck(recovered, station.Site).Done);
        var match = Assert.Single(loaded.SalvageSites(recovered), s => s.Fathoms == clue.Fathoms && s.Bottom == clue.Trace &&
            (s.Bearing - clue.First + 360) % 360 <= (clue.Last - clue.First + 360) % 360);
        var chest = loaded.Company.Chest;
        Assert.True(loaded.DiveWreck(recovered, match.Site).Done);
        Assert.Equal(chest + 11000, loaded.Company.Chest);
        Assert.Equal(11000, loaded.TreasureValue(recovered));
        Assert.False(loaded.DiveWreck(recovered, match.Site).Done);
        Assert.DoesNotContain(recovered, loaded.TreasureCourses);
        var after = Career.Load(loaded.Rules, loaded.Save(), "Silver landed");
        Assert.True(after.State.FleetWreck!.Solved);
        Assert.Equal(11000, after.TreasureValue(after.State.FleetWreck));
    }

    [Fact]
    public void Salvage_crews_clear_the_fleet_bank_before_late_arrivals()
    {
        var career = NationTests.Start();
        var day = new DateOnly(1715, 7, 31);
        Jump(career, day.AddDays(-1));
        career.Pass(1);
        var wreck = Assert.IsType<TreasureHunt>(career.State.FleetWreck);
        Jump(career, day.AddDays(360));
        Assert.DoesNotContain(wreck, career.TreasureCourses);
        Assert.Contains("cleared the bank", career.WreckWindow(wreck));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Royal_pardon_records_the_answer_and_changes_English_orders(bool accept)
    {
        var career = NationTests.Start();
        var date = new DateOnly(1717, 9, 5);
        Jump(career, date.AddDays(-31));
        career.Pass(1);
        Assert.Contains(career.HistoryReports, report => report.Title == "Talk of a royal pardon");
        Assert.False(career.PardonPending);
        career.Pass(30);
        Assert.True(career.PardonPending);
        Assert.True(career.AnswerRoyalPardon(accept).Done);
        Assert.False(career.PardonPending);

        var loaded = Career.Load(career.Rules, career.Save(), "The answer");
        Assert.Equal(accept ? RoyalPardonAnswer.Accepted : RoyalPardonAnswer.Refused, loaded.State.RoyalPardon);
        Assert.Equal(accept, loaded.HasPardon(Nation.England));
        Assert.Equal(!accept, loaded.Hostile(Nation.England));
        Assert.False(loaded.AnswerRoyalPardon(!accept).Done);
        if (!accept) Assert.NotNull(loaded.With(Nation.England).Seen);
        loaded.Company.Chest = 100;
        Assert.True(loaded.Retire().Done);
        Assert.Contains(loaded.Epilogue!.Lines, line => line.Contains(accept ? "signed the king’s pardon" : "refused the king’s pardon"));
    }

    [Fact]
    public void An_allied_captain_can_take_the_pardon_and_hunt_a_captain_who_refuses()
    {
        var career = NationTests.Start();
        var date = new DateOnly(1717, 9, 5);
        Jump(career, date.AddDays(-1));
        career.Pass(1);
        var ally = career.State.Rivals.First(r => r.Status == RivalStatus.Active && r.Patron is null && career.RivalShip(r) is not null);
        ally.Encounters.Allied = true;
        ally.ToPlayer.Respect = 90;
        Assert.False(career.RivalWantsPlayer(ally));

        Assert.True(career.AnswerRoyalPardon(accept: false).Done);
        Assert.False(ally.Encounters.Allied);
        Assert.Equal(Nation.England, ally.Patron);
        Assert.Equal(RivalGoal.Hunt, ally.Goal);
        Assert.True(career.RivalWantsPlayer(ally));
    }

    [Fact]
    public void A_stage_seven_save_opens_current_salvage_without_replaying_historical_damage()
    {
        var career = NationTests.Start();
        Jump(career, new DateOnly(1715, 8, 12));
        var population = career.State.Ports["portRoyal"].Population;
        var json = JsonNode.Parse(career.Save())!.AsObject();
        json["version"] = 7;
        var oldCareer = json["career"]!.AsObject();
        oldCareer.Remove("portRoyalReliefDelivered");
        oldCareer.Remove("royalPardon");
        oldCareer.Remove("earthquakeWreck");
        oldCareer.Remove("fleetWreck");

        var loaded = Career.Load(career.Rules, json.ToJsonString(), "A late Stage 7 career");
        Assert.Equal(population, loaded.State.Ports["portRoyal"].Population);
        var recovered = Assert.IsType<TreasureHunt>(loaded.State.FleetWreck);
        Assert.Contains(recovered, loaded.TreasureCourses);
        Assert.Null(loaded.State.EarthquakeWreck);
        Assert.False(loaded.PardonPending);
    }

    [Fact]
    public void The_fifth_of_September_is_the_last_full_day_to_surrender()
    {
        var career = NationTests.Start();
        Jump(career, new DateOnly(1718, 9, 5));
        Assert.True(career.PardonPending);
        var lastDay = Career.Load(career.Rules, career.Save(), "Last day");
        Assert.True(lastDay.AnswerRoyalPardon(true).Done);
        career.Pass(1);
        Assert.False(career.PardonPending);
        Assert.Equal(RoyalPardonAnswer.Expired, career.State.RoyalPardon);
        Assert.False(career.AnswerRoyalPardon(true).Done);
    }

    private static void Jump(Career career, DateOnly date)
    {
        var day = date.DayNumber - new DateOnly(career.Rules.Data.Start.Year, 3, 1).DayNumber;
        career.World.Skip(day - career.Day);
        career.State.Calendar = day;
        career.State.Moved = day;
    }
}
