using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class RivalHuntTests
{
    [Fact]
    public void A_monthly_hunt_follows_a_seen_position_after_the_player_moves_unseen()
    {
        var (career, rival, ship) = RivalAtStart();
        Assert.True(career.ChooseRival(rival, "befriend").Done);
        Assert.True(career.ChooseRival(rival, "betray").Done);
        Assert.True(rival.ToPlayer.Grudge >= 26);
        Assert.Null(rival.PlayerOff);

        career.LeavePort();
        TrafficTests.Lay(career, ship, new Vec2(-900, 0), new Vec2(120, 0), "tortuga");
        career.Pass(1);
        Assert.NotNull(rival.PlayerOff);
        var memory = rival.LastSeenPlayer;
        var knownPort = rival.PlayerOff;
        var distantPort = career.Rules.Chart.Map.Harbours.Keys.Where(k => k != knownPort && career.Refusal(k) is null)
            .MaxBy(k => (career.Rules.Chart.Aim(k) - career.Rules.Chart.Aim(knownPort!)).Length)!;
        Assert.True(NationTests.Call(career, distantPort).Done);
        Assert.Equal(knownPort, rival.PlayerOff);
        Assert.Equal(memory, rival.LastSeenPlayer);

        ParkForReview(career, rival, ship);
        career.State.RivalLuck = HighDraw();
        career.Pass(1);
        Assert.Equal(RivalGoal.Hunt, rival.Goal);
        Assert.Equal(knownPort, rival.PlayerOff);
        Assert.Contains(career.State.RivalChronicle, e => e.RivalId == rival.Id &&
            e.Text.Contains("asking after your ship") && e.Text.Contains(career.PlaceName(knownPort!)));

        // The same rival makes the same departure if the player is still at the old
        // harbour. Neither the live player coordinates nor the current berth are a lead.
        var replay = Career.Load(career.Rules, career.Save(), "hunt replay");
        replay.State.InPort = knownPort;
        replay.Player.MoveTo(replay.Rules.Chart.Aim(knownPort!), 0, 0);
        var replayShip = replay.RivalShip(replay.State.Rivals.Single(r => r.Id == rival.Id))!;
        ship.SailsOn = career.Day;
        replayShip.SailsOn = replay.Day;
        career.Pass(1);
        replay.Pass(1);
        Assert.False(ship.Lying);
        Assert.False(replayShip.Lying);
        Assert.NotEqual(distantPort, ship.To);
        Assert.Equal(ship.To, replayShip.To);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public void A_monthly_hunt_needs_a_current_lead_and_a_grudge(bool sawPlayer, bool angry)
    {
        var (career, rival, ship) = RivalAtStart();
        if (sawPlayer)
        {
            career.LeavePort();
            TrafficTests.Lay(career, ship, new Vec2(-900, 0), new Vec2(120, 0), "tortuga");
            career.Pass(1);
            Assert.NotNull(rival.PlayerOff);
            Assert.True(NationTests.Call(career, "tortuga").Done);
            if (angry)
            {
                ParkForReview(career, rival, ship);
                rival.ReviewOn = career.Day + 500;
                career.Pass(181);
                Assert.True(career.Day - rival.LastSeenPlayer >= 180);
            }
        }
        else Assert.Null(rival.PlayerOff);

        rival.ToPlayer.Grudge = angry ? 100 : 0;
        rival.ToPlayer.Respect = 0;
        ParkForReview(career, rival, ship);
        career.State.RivalLuck = HighDraw();
        career.Pass(1);
        Assert.NotEqual(RivalGoal.Hunt, rival.Goal);
        Assert.DoesNotContain(career.State.RivalChronicle, e => e.RivalId == rival.Id && e.Text.Contains("asking after your ship"));
    }

    [Fact]
    public void Two_rivals_surrender_in_one_tick_and_each_face_off_is_processed_once()
    {
        var (career, first, firstVessel) = RivalAtStart();
        var second = career.State.Rivals.First(r => r != first);
        var secondVessel = career.RivalShip(second)!;
        career.LeavePort();
        var at = new Vec2(-900, 0);
        TrafficTests.Lay(career, firstVessel, at, new Vec2(-150, 0), "tortuga");
        TrafficTests.Lay(career, secondVessel, at, new Vec2(150, 0), "tortuga");
        var one = career.World.Find(firstVessel.Ship)!;
        var two = career.World.Find(secondVessel.Ship)!;
        one.MoveTo(career.Player.Position - new Vec2(48, 0), 0, 0);
        two.MoveTo(career.Player.Position + new Vec2(48, 0), 0, 0);
        one.Fit(sails: 0);
        two.Fit(sails: 0);
        career.Step(new Command.CutClock(true), new Command.Engage(one.Id, false), new Command.Engage(two.Id, false));

        Assert.Contains(career.World.Events, e => e is WorldEvent.ShipStruck s && s.Ship == one);
        Assert.Contains(career.World.Events, e => e is WorldEvent.ShipStruck s && s.Ship == two);
        Assert.Contains(career.World.Events, e => e is WorldEvent.EngagementEnded);
        Assert.False(career.CanSave);
        ResolveExpected(career, first);

        career.Step();
        ResolveExpected(career, second);

        career.Step();
        Assert.Null(career.Scene);
        Assert.Null(career.Spoils);
        Assert.True(career.CanSave);
        Assert.NotNull(first.Encounters.LastApproach);
        Assert.NotNull(second.Encounters.LastApproach);
        Assert.Equal(new[] { first, second }.Count(r => r.Status == RivalStatus.Captured), career.State.Deeds.Prizes);
    }

    [Fact]
    public void A_recruited_ally_cannot_be_attacked_or_recruited_twice_for_rewards()
    {
        var (career, rival, ship) = RivalAtStart();
        Assert.True(career.ChooseRival(rival, "befriend").Done);
        Assert.True(career.ChooseRival(rival, "recruit").Done);
        var (chest, word, fortune, due) = (career.Company.Chest, career.State.Renown.Word, rival.Fortune, career.State.Consort!.Until);
        Assert.False(career.ChooseRival(rival, "befriend").Done);
        Assert.False(career.ChooseRival(rival, "recruit").Done);
        Assert.Equal(due, career.State.Consort.Until);

        career.LeavePort();
        TrafficTests.Lay(career, ship, new Vec2(-900, 0), new Vec2(120, 0), "tortuga");
        var ally = career.World.Find(ship.Ship)!;
        Assert.Equal(Behaviour.Follower, career.World.Captains.Single(c => c.Ship == ally).Behaviour);
        career.Step(new Command.CutClock(true), new Command.Engage(ally.Id, false), new Command.Engage(ally.Id, true));

        Assert.Null(career.World.Engagement);
        Assert.Null(career.Spoils);
        Assert.Null(career.Scene);
        Assert.True(rival.Encounters.Allied);
        Assert.False(rival.Encounters.Betrayed);
        Assert.Same(ship, career.ConsortShip);
        Assert.Equal(chest, career.Company.Chest);
        Assert.Equal(word, career.State.Renown.Word);
        Assert.Equal(fortune, rival.Fortune);
    }

    private static void ResolveExpected(Career career, Rival rival)
    {
        var scene = Assert.IsType<FaceOff>(career.Scene);
        Assert.Contains(career.Profile(rival).Name, scene.Title);
        Assert.Null(career.Spoils);
        var approaches = new[] { "bluff", "bargain", "strike" };
        while (scene.Won < 2 && scene.Lost < 2) career.Choose(approaches[scene.Won + scene.Lost]);
        if (scene.Won == 2)
        {
            career.Choose("capture");
            var prize = Assert.IsType<Spoils>(career.Spoils);
            career.Step();
            Assert.Null(career.Scene);
            Assert.Same(prize, career.Spoils);
            Assert.True(career.DecidePrize(PrizeFate.LetGo).Done);
            Assert.Equal(RivalStatus.Captured, rival.Status);
        }
        else Assert.Equal(RivalStatus.Active, rival.Status);
    }

    private static (Career Career, Rival Rival, Vessel Ship) RivalAtStart()
    {
        var career = NationTests.Start(1);
        var rival = career.State.Rivals.First(r => career.RivalShip(r) is { } v && v.From == career.State.InPort);
        return (career, rival, career.RivalShip(rival)!);
    }

    private static void ParkForReview(Career career, Rival rival, Vessel ship)
    {
        foreach (var captain in career.State.Rivals)
            captain.ReviewOn = captain == rival ? career.Day : career.Day + 500;
        foreach (var vessel in career.State.Vessels) vessel.SailsOn = career.Day + 500;

        // Isolate the planning decision from feuds and other ships' travel rolls.
        var refuge = career.Rules.Chart.Map.Harbours.Keys.Where(p => career.Rules.Data.Towns[p].Haven && p != rival.PlayerOff)
            .MaxBy(p => (career.Rules.Chart.Aim(p) - ship.Position).Length)!;
        foreach (var other in career.State.Rivals.Where(r => r != rival))
            if (career.RivalShip(other) is { } peer)
                (peer.Lying, peer.Position) = (true, career.Rules.Chart.Aim("veracruz"));
        (ship.Lying, ship.From, ship.To, ship.Position) = (true, refuge, refuge, career.Rules.Chart.Aim(refuge));
    }

    private static ulong HighDraw() =>
        Enumerable.Range(0, 1000).Select(i => (ulong)i).First(i => new SimRandom(i).NextDouble() > .99);
}
