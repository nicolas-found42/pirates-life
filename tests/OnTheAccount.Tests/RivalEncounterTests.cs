using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class RivalEncounterTests
{
    [Theory]
    [InlineData("capture", RivalStatus.Captured)]
    [InlineData("death", RivalStatus.Lost)]
    public void A_named_captain_gets_a_face_off_before_the_prize_and_cannot_return_after_a_final_result(string choice, RivalStatus status)
    {
        var (career, rival, vessel, ship) = WinFaceOff();
        Assert.Null(career.Spoils);
        Assert.Equal(120, vessel.Gold);
        career.Choose(choice);
        Assert.Equal(status, rival.Status);
        Assert.Null(career.RivalOf(vessel));
        Assert.Equal(choice == "capture", rival.Encounters.Captive);
        Assert.Equal(choice == "death", rival.Encounters.Killed);
        Assert.Equal(status, career.RivalIntel(rival)!.ReportedStatus);
        Assert.NotNull(career.Spoils);
        Assert.True(career.DecidePrize(PrizeFate.LetGo).Done);
        Assert.Equal(Fate.Afloat, ship.Fate);
        Assert.Null(career.RivalOf(vessel));

        var loaded = Career.Load(GameData.Rules, career.Save(), "rival outcome");
        var record = loaded.State.Rivals.Single(r => r.Id == rival.Id);
        Assert.Equal(status, record.Status);
        Assert.Equal(rival.Encounters.Captive, record.Encounters.Captive);
        Assert.Equal(rival.Encounters.Killed, record.Encounters.Killed);
        Assert.Equal(rival.Encounters.LastApproach, record.Encounters.LastApproach);
    }

    [Fact]
    public void A_deal_keeps_the_captain_and_cargo_at_sea_and_repeated_boards_cannot_farm_the_prize()
    {
        var (career, rival, vessel, ship) = WinFaceOff();
        vessel.Cargo[Good.Sugar] = 11;
        var chest = career.Company.Chest;
        var word = career.State.Renown.Word;
        career.Choose("deal");
        Assert.True(rival.Encounters.Allied);
        Assert.True(rival.Encounters.Dealt);
        Assert.Equal(RivalStatus.Active, rival.Status);
        Assert.Equal(Fate.Afloat, ship.Fate);
        Assert.Null(career.Spoils);
        Assert.Equal(chest, career.Company.Chest);
        Assert.Equal(11, vessel.Cargo[Good.Sugar]);
        Assert.True(career.State.Renown.Word > word);

        career.Take(ship);
        Assert.Null(career.Scene);
        Assert.Null(career.Spoils);
        Assert.Equal(chest, career.Company.Chest);
        Assert.Equal(120, vessel.Gold);
    }

    [Fact]
    public void An_unconditional_release_preserves_ship_cargo_and_standing_without_striking_a_deal()
    {
        var (career, rival, vessel, ship) = WinFaceOff();
        vessel.Cargo[Good.Sugar] = 11;
        var chest = career.Company.Chest;
        var word = career.State.Renown.Word;

        career.Choose("release");

        Assert.Equal(rival, career.RivalOf(vessel));
        Assert.Equal(RivalStatus.Active, rival.Status);
        Assert.False(rival.Encounters.Allied);
        Assert.False(rival.Encounters.Dealt);
        Assert.False(rival.Encounters.Captive);
        Assert.Equal(career.Day + 7, rival.Encounters.CanFaceAfter);
        Assert.Equal(Fate.Afloat, ship.Fate);
        Assert.Equal(word, career.State.Renown.Word);
        Assert.Equal(11, vessel.Cargo[Good.Sugar]);
        Assert.Null(career.Spoils);
        career.Take(ship);
        Assert.Null(career.Scene);
        Assert.Null(career.Spoils);
        Assert.Equal(chest, career.Company.Chest);
        Assert.Equal(120, vessel.Gold);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Two_distinct_witnesses_expose_approach_odds_on_the_same_rivals_deck(bool briefed)
    {
        var (career, rival, vessel) = HarbourCaptain();
        if (briefed)
        {
            Assert.True(career.AskAboutRival(rival, RivalClueSource.Tavern).Done);
            Assert.True(career.AskAboutRival(rival, RivalClueSource.Contacts).Done);
        }
        Assert.True(career.LeavePort().Done);
        TrafficTests.Lay(career, vessel, new Vec2(-900, 0), new Vec2(120, 0), "tortuga");
        career.Take(career.World.Find(vessel.Ship)!);
        var choices = Assert.IsType<FaceOff>(career.Scene).Now!.Choices;
        Assert.All(choices, x => Assert.Equal(briefed, x.Chance.HasValue));
        Assert.Equal(briefed, choices.Any(x => x.Detail.Contains("accounts you heard point to this opening")));
    }

    [Fact]
    public void Asking_two_local_sources_reveals_temperament_and_records_only_heard_stories()
    {
        var (career, rival, _) = HarbourCaptain();
        Assert.Null(career.RivalIntel(rival));
        Assert.Empty(career.RivalStories(rival));

        Assert.Contains(rival, career.RivalRumours(RivalClueSource.Tavern));
        Assert.True(career.AskAboutRival(rival, RivalClueSource.Tavern).Done);
        Assert.Null(career.RivalIntel(rival)!.Temperament);
        Assert.NotEmpty(career.RivalStories(rival));
        Assert.True(career.AskAboutRival(rival, RivalClueSource.Tavern).Done);
        Assert.Null(career.RivalIntel(rival)!.Temperament);
        Assert.True(career.AskAboutRival(rival, RivalClueSource.Contacts).Done);
        Assert.NotNull(career.RivalIntel(rival)!.Temperament);

        var known = career.RivalIntel(rival)!;
        career.Pass(1);
        career.State.RivalChronicle.Add(new RivalChronicle(rival.Id, career.Day, "A later unseen event."));
        Assert.DoesNotContain(career.RivalStories(rival), row => row.Text.Contains("later unseen"));
        Assert.Equal(known.Day, career.RivalIntel(rival)!.Day);
    }

    [Fact]
    public void News_of_a_loss_carries_the_new_witness_and_date_but_no_new_position()
    {
        var (career, rival, ship) = HarbourCaptain();
        Assert.True(career.AskAboutRival(rival, RivalClueSource.Tavern).Done);
        var last = career.RivalIntel(rival)!;
        career.Lose(ship);
        career.Pass(5);
        Assert.Equal(RivalStatus.Active, career.RivalIntel(rival)!.ReportedStatus);
        Assert.True(career.AskAboutRival(rival, RivalClueSource.Contacts).Done);
        var loss = career.RivalIntel(rival)!;
        Assert.Equal(RivalStatus.Lost, loss.ReportedStatus);
        Assert.Equal(career.Day, loss.Day);
        Assert.Equal(last.At, loss.At);
        Assert.Contains("pilots", loss.Source);

        career.Pass(1);
        Assert.True(career.AskAboutRival(rival, RivalClueSource.Tavern).Done);
        Assert.Equal(loss.Day, career.RivalIntel(rival)!.Day);
        Assert.Equal(loss.Source, career.RivalIntel(rival)!.Source);
    }

    [Fact]
    public void A_replacement_keeps_the_actual_ship_name_after_loss_and_reload()
    {
        var career = NationTests.Start(19);
        var first = career.State.Rivals.First(r => !career.Profile(r).History);
        career.Lose(career.RivalShip(first)!);
        career.Pass(145);
        var replacement = career.State.Rivals.First(r => r.Alias is not null && r.Status == RivalStatus.Active);
        var ship = career.RivalShip(replacement)!;
        var name = ship.Name;
        Assert.Equal(name, career.Profile(replacement).Ship);
        career.Lose(ship);
        Assert.Equal(name, career.Profile(replacement).Ship);
        var loaded = Career.Load(GameData.Rules, career.Save(), "former captains");
        Assert.Equal(name, loaded.Profile(loaded.State.Rivals.Single(r => r.Id == replacement.Id)).Ship);
    }

    [Fact]
    public void A_port_agreement_recruits_a_real_vessel_and_betrayal_ends_it()
    {
        var (career, rival, vessel) = HarbourCaptain();
        var before = career.Purse;
        Assert.True(career.ChooseRival(rival, "befriend").Done);
        Assert.Equal(before - 180, career.Purse, 6);
        Assert.True(rival.Encounters.Allied);
        Assert.False(career.ChooseRival(rival, "befriend").Done);
        Assert.True(career.ChooseRival(rival, "recruit").Done);
        Assert.Same(vessel, career.ConsortShip);
        Assert.False(career.ChooseRival(rival, "recruit").Done);

        var word = career.State.Renown.Word;
        Assert.True(career.ChooseRival(rival, "betray").Done);
        Assert.Null(career.ConsortShip);
        Assert.False(rival.Encounters.Allied);
        Assert.True(rival.Encounters.Betrayed);
        Assert.True(rival.ToPlayer.Grudge >= 46);
        Assert.True(career.State.Renown.Word < word);
        Assert.False(career.ChooseRival(rival, "befriend").Done);
    }

    [Fact]
    public void A_recruited_rival_joins_against_another_pirate_without_breaking_the_pact()
    {
        var (career, rival, ally) = HarbourCaptain();
        Assert.True(career.ChooseRival(rival, "befriend").Done);
        Assert.True(career.ChooseRival(rival, "recruit").Done);
        var enemy = career.State.Vessels.First(v => v != ally && v.Nation == Nation.Pirates);
        career.LeavePort();
        var at = new Vec2(-900, 0);
        TrafficTests.Lay(career, ally, at, new Vec2(-100, 0), "tortuga");
        TrafficTests.Lay(career, enemy, at, new Vec2(150, 0), "tortuga");
        var consort = career.World.Find(ally.Ship)!;
        var opponent = career.World.Find(enemy.Ship)!;
        for (var i = 0; i < 120 && career.World.Engagement?.Allies.Contains(consort) != true; i++)
        {
            consort.MoveTo(career.Player.Position - new Vec2(100, 0), 90, 5);
            opponent.MoveTo(career.Player.Position + new Vec2(150, 0), 90, 5);
            career.Step(new Command.CutClock(true), new Command.Engage(opponent.Id, false));
        }

        Assert.NotNull(career.World.Engagement);
        Assert.Contains(consort, career.World.Engagement.Allies);
        Assert.Contains(opponent, career.World.Engagement.Opponents);
        Assert.True(rival.Encounters.Allied);
        Assert.Same(ally, career.ConsortShip);
    }

    private static (Career Career, Rival Rival, Vessel Vessel) HarbourCaptain()
    {
        var career = NationTests.Start(1);
        var here = career.State.InPort!;
        var rival = career.State.Rivals.First(r => career.RivalShip(r) is { } v && v.From == here);
        var ship = career.RivalShip(rival)!;
        Assert.True(ship.Lying);
        return (career, rival, ship);
    }

    private static (Career Career, Rival Rival, Vessel Vessel, Ship Ship) WinFaceOff()
    {
        for (ulong seed = 1; seed <= 24; seed++)
        {
            var career = NationTests.Start(seed);
            var rival = career.State.Rivals[0];
            var vessel = career.RivalShip(rival)!;
            career.LeavePort();
            TrafficTests.Lay(career, vessel, new Vec2(-900, 0), new Vec2(120, 0), "tortuga");
            var ship = career.World.Find(vessel.Ship)!;
            vessel.Gold = 120;
            ship.Fit(crew: ship.Class.MinCrew);
            career.Take(ship);
            var scene = Assert.IsType<FaceOff>(career.Scene);
            while (scene.Won < 2 && scene.Lost < 2)
                career.Choose((scene.Won + scene.Lost) % 2 == 0 ? "bargain" : "bluff");
            if (scene.Won == 2) return (career, rival, vessel, ship);
        }

        throw new InvalidOperationException("No face-off won in the supplied seeds.");
    }
}
