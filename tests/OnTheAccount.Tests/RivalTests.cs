using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class RivalTests(ITestOutputHelper output)
{
    [Fact]
    public void Ten_named_captains_start_on_existing_hulls_and_take_distinct_routes()
    {
        var career = NationTests.Start(41);
        Assert.Equal(10, career.State.Rivals.Count);
        Assert.All(career.State.Rivals, rival =>
        {
            var vessel = Assert.IsType<Vessel>(career.RivalShip(rival));
            Assert.Same(rival, career.RivalOf(vessel));
            Assert.Equal(Trade.Pirate, vessel.Trade);
            Assert.Equal(career.Profile(rival).Ship, vessel.Name);
            Assert.True(career.Rules.Data.Towns[vessel.From].Haven);
        });
        var before = career.State.Rivals.ToDictionary(r => r.Id, r => career.RivalShip(r)!.Position);
        career.Pass(54);
        var away = career.State.Rivals.Where(r => career.RivalShip(r) is { Lying: false }).ToArray();
        Assert.NotEmpty(away);
        Assert.Contains(away, r => before.TryGetValue(r.Id, out var start) && (start - career.RivalShip(r)!.Position).Length > 250);
        Assert.True(career.State.Rivals.Select(r => r.Goal).Distinct().Count() >= 3);
    }

    [Fact]
    public void An_actual_vacancy_brings_in_a_new_captain_once_the_time_is_right()
    {
        var career = NationTests.Start(19);
        Assert.DoesNotContain(career.State.Rivals, r => r.Id == "every");
        var lost = career.State.Rivals.First(r => !career.Profile(r).History);
        var ship = Assert.IsType<Vessel>(career.RivalShip(lost));
        career.Lose(ship);
        Assert.Equal(RivalStatus.Lost, lost.Status);
        Assert.Null(lost.Vessel);
        Assert.DoesNotContain(ship, career.State.Vessels);
        career.Pass(145);
        Assert.Contains(career.State.Rivals, r => r.ProfileKey is not null && r.Status == RivalStatus.Active);
        var arrive = new DateOnly(career.Rules.Data.Rivals.Cast["every"].Year, 3, 1);
        career.Pass(arrive.DayNumber - career.Date.DayNumber + 180);
        var newcomer = Assert.Single(career.State.Rivals, r => r.Id == "every");
        Assert.True(newcomer.Started > lost.Started);
        Assert.Equal("Henry Every", career.Profile(newcomer).Name);
        Assert.Same(lost, Assert.Single(career.State.Rivals, r => r.Id == lost.Id));
    }

    [Fact]
    public void A_rival_hunting_you_will_heave_to_after_making_common_cause()
    {
        var career = NationTests.Start(41);
        var rival = Assert.Single(career.State.Rivals, r => r.Id == "de-graaf");
        var ship = Assert.IsType<Vessel>(career.RivalShip(rival));
        career.State.Vessels.RemoveAll(v => v != ship);
        Assert.True(career.LeavePort().Done);
        career.State.Peace = 0;
        rival.Goal = RivalGoal.Hunt;
        rival.ToPlayer.Grudge = 100;
        var at = GameData.Chart.Clear(new Vec2(0, 0));
        TrafficTests.Lay(career, ship, at, new Vec2(750, 0), "tortuga");
        var helm = Assert.Single(career.World.Captains, c => c.Ship.Id == ship.Ship);
        Assert.Equal(Behaviour.Raider, helm.Behaviour);

        rival.Encounters.Allied = true;
        career.State.UntilLooked = 0;
        career.Step();
        Assert.Equal(Behaviour.Trader, helm.Behaviour);
    }

    [Theory, InlineData(11ul), InlineData(29ul)]
    public void The_same_world_replays_independent_rival_careers_for_32_years(ulong seed)
    {
        var career = NationTests.Start(seed);
        var from = career.Date;
        var midway = from.AddYears(16);
        var until = from.AddYears(32);
        // The in-game chronicle prunes old reports. Observe both halves of the career.
        var evidence = new HashSet<RivalChronicle>();
        while (career.Date < midway)
        {
            career.Pass(Math.Min(365, midway.DayNumber - career.Date.DayNumber));
            evidence.UnionWith(career.State.RivalChronicle);
        }
        var snapshot = career.Save();
        var restored = Career.Load(career.Rules, snapshot, "the rivals' chart");
        Assert.Equal(snapshot, restored.Save());

        var goals = new HashSet<RivalGoal>();
        var least = 10;
        var months = 0;
        var lastYear = career.Date.Year;
        while (career.Date < until)
        {
            var days = Math.Min(30, until.DayNumber - career.Date.DayNumber);
            career.Pass(days);
            restored.Pass(days);
            evidence.UnionWith(career.State.RivalChronicle);
            var active = career.State.Rivals.Where(r => career.RivalShip(r) is not null).ToArray();
            least = Math.Min(least, active.Length);
            if (career.Date.Year > lastYear)
            {
                lastYear = career.Date.Year;
                Assert.True(active.Length >= 5);
            }
            goals.UnionWith(active.Select(r => r.Goal));
            months++;
        }
        Assert.Equal(until, career.Date);
        Assert.Equal(career.Save(), restored.Save());
        var ledger = career.State.Rivals;
        output.WriteLine($"Seed {seed}, {months} replayed months, minimum {least} active captains, {ledger.Count} total careers. Goals: {string.Join(", ", goals.Order())}.");
        output.WriteLine($"{ledger.Sum(r => r.Prizes)} prizes, {ledger.Sum(r => r.Refits)} refits, {ledger.Sum(r => r.Hires)} hires, {ledger.Count(r => r.Status == RivalStatus.Captured)} captures, {ledger.Count(r => r.Status == RivalStatus.Lost)} losses, {ledger.Count(r => r.Status == RivalStatus.Retired)} retirements.");
        foreach (var note in evidence.Where(e => e.Text.Contains("quarrelled") || e.Text.Contains("stand by") || e.Text.Contains("took the ") || e.Text.Contains("left the sea")).TakeLast(8))
            output.WriteLine($"{from.AddDays((int)note.Day):yyyy-MM-dd} {note.Text}");
        Assert.True(ledger.Count > 16);
        Assert.True(ledger.Count(r => r.Status == RivalStatus.Lost || r.Status == RivalStatus.Captured) >= 2);
        Assert.True(ledger.Sum(r => r.Prizes) > 10);
        Assert.True(ledger.Sum(r => r.Refits) > 10);
        Assert.True(ledger.Sum(r => r.Hires) > 40);
        Assert.Contains(evidence, e => e.Text.Contains("quarrelled"));
        Assert.Contains(evidence, e => e.Text.Contains("stand by"));
        foreach (var historical in career.Rules.Data.Rivals.Cast.Where(entry => entry.Value.History))
        {
            var arrived = Assert.Single(ledger, r => r.Id == historical.Key);
            Assert.True(from.AddDays((int)arrived.Started).Year >= historical.Value.Year);
        }
        Assert.True(goals.Count >= 5, string.Join(", ", goals));
    }
}
