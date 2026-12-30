using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class RivalCruiseTests
{
    private static Career AtTortuga()
    {
        var career = new Career(GameData.Rules, 2);
        // Hold the pirate fleet at Tortuga and open berths for the historical arrivals.
        career.World.Skip(new DateOnly(1704, 1, 1).DayNumber - career.Date.DayNumber - 1);
        career.State.Calendar = (long)career.Day;
        career.State.Moved = career.Day;
        foreach (var rival in career.State.Rivals.Where(r => !career.Profile(r).History))
            career.EndRival(rival, RivalStatus.Retired);
        foreach (var ship in career.State.Vessels.Where(v => v.Trade == Trade.Pirate))
        {
            ship.From = ship.To = "tortuga";
            ship.Position = career.Rules.Chart.Aim("tortuga");
            ship.SailsOn = career.Day + 180;
        }
        career.Pass(1);
        career.Company.Fortune = 2000;
        return career;
    }

    private static Rival Morgan(Career c) => c.State.Rivals.Single(r => r.Id == "morgan");
    private static RivalProgressSlot Slot(Career c) => c.NineRivalsProgress().Single(s => s.Id == "morgan");
    private static Career Reload(Career c) => Career.Load(c.Rules, c.Save(), "Cruise record");

    [Fact]
    public void A_joint_cruise_has_its_own_story_and_expiry_but_keeps_the_original_alliance_credit()
    {
        var career = AtTortuga();
        var rival = Morgan(career);
        Assert.False(career.ChooseRival(rival, "recruit").Done);
        Assert.False(Slot(career).Defeated);
        Assert.Contains("180 pesos for an alliance", career.RivalChoices(rival).Single(a => a.Key == "befriend").Title);
        Assert.True(career.ChooseRival(rival, "befriend").Done);
        var first = career.State.Fame.RivalMilestones[rival.Id];
        Assert.Equal("Allied with you", first.Settlement);
        Assert.Null(career.ConsortShip);
        Assert.DoesNotContain("cruise", Slot(career).StatusText);
        Assert.DoesNotContain(career.State.RivalChronicle, e => e.RivalId == rival.Id && e.Text.Contains("joint cruise"));

        career.Pass(1);
        var signed = career.Day;
        Assert.Contains("60-day joint cruise", career.RivalChoices(rival).Single(a => a.Key == "recruit").Title);
        var answer = career.ChooseRival(rival, "recruit");
        Assert.True(answer.Done);
        Assert.False(career.ChooseRival(rival, "recruit").Done);
        career = Reload(career);
        rival = Morgan(career);
        Assert.Equal(RivalStatus.Active, rival.Status);
        Assert.Equal(rival.Vessel, career.State.Consort!.Vessel);
        Assert.Equal(signed + 60, career.State.Consort.Until);
        Assert.Equal(first, career.State.Fame.RivalMilestones[rival.Id]);
        Assert.Equal(1, career.PiratesDefeatedCount);
        Assert.Equal(3, career.State.Fame.Rivals.Earned, 8);
        var story = Assert.Single(career.State.RivalChronicle, e => e.RivalId == rival.Id && e.Text.Contains("60-day joint cruise"));
        Assert.Equal(answer.Text, story.Text);
        Assert.Single(career.Log, e => e.Kind == LogKind.Name && e.Text == story.Text);
        Assert.Equal(signed, story.Day);
        Assert.Contains(career.ConsortShip!.Name, story.Text);
        Assert.True(career.AskAboutRival(rival, RivalClueSource.Tavern).Done);
        Assert.Contains(story, career.RivalStories(rival));
        career.Pass(59);
        Assert.Contains($"60-day joint cruise until {career.ReportDay(signed + 60):d MMM yyyy}", Slot(career).StatusText);
        Assert.Contains(Slot(career).StatusText, career.RivalCredit(rival));

        career.Pass(1);
        career = Reload(career);
        rival = Morgan(career);
        Assert.Null(career.ConsortShip);
        Assert.True(rival.Encounters.Allied);
        Assert.Contains("Signed for a 60-day joint cruise", Slot(career).StatusText);
        Assert.DoesNotContain("until", career.RivalCredit(rival));
        Assert.Equal(first, Assert.Single(career.State.Fame.RivalMilestones).Value);
        Assert.Equal(1, career.PiratesDefeatedCount);
        Assert.Equal(3, career.State.Fame.Rivals.Earned, 8);
    }

    [Fact]
    public void Betrayal_ends_the_cruise_without_erasing_its_history_or_reopening_the_slot()
    {
        var career = AtTortuga();
        var rival = Morgan(career);
        Assert.True(career.ChooseRival(rival, "befriend").Done);
        Assert.True(career.ChooseRival(rival, "recruit").Done);
        Assert.True(career.ChooseRival(rival, "betray").Done);
        career = Reload(career);
        Assert.Null(career.ConsortShip);
        Assert.False(Morgan(career).Encounters.Allied);
        Assert.Contains("Pact broken", Slot(career).StatusText);
        Assert.DoesNotContain("until", Slot(career).StatusText);
        Assert.False(Slot(career).StillReachable);
        Assert.Equal(1, career.PiratesDefeatedCount);
        Assert.Equal(3, career.State.Fame.Rivals.Earned, 8);
        var recap = Assert.Single(career.AchievementRecaps(), a => a.Category == "Rivals");
        Assert.Contains("Allied", recap.Detail);
        Assert.Contains("60-day joint cruise", recap.Detail);
    }

    [Fact]
    public void Retirement_preserves_the_signed_cruise_and_closes_parley_even_if_the_ships_are_still_in_port()
    {
        var career = AtTortuga();
        var rival = Morgan(career);
        Assert.True(career.ChooseRival(rival, "befriend").Done);
        Assert.True(career.ChooseRival(rival, "recruit").Done);
        Assert.Contains(career.RivalChoices(rival), a => a is { Key: "betray", Closed: null });
        career.Company.Chest = 420;
        Assert.True(career.Retire().Done);
        career = Reload(career);
        rival = Morgan(career);
        Assert.True(career.Retired);
        var saved = career.Save();
        Assert.False(career.ChooseRival(rival, "betray").Done);
        Assert.False(career.AskAboutRival(rival, RivalClueSource.Tavern).Done);
        Assert.Empty(career.RivalChoices(rival));
        Assert.Equal(saved, career.Save());
        Assert.Contains("Signed for a 60-day joint cruise", career.RivalCredit(rival));
        Assert.DoesNotContain("until", Slot(career).StatusText);
        var slots = career.NineRivalsProgress();
        Assert.Equal("Still active at retirement", slots.Single(s => s.Id == "kidd").StatusText);
        Assert.Equal("Had yet to sail at retirement", slots.Single(s => s.Id == "roberts").StatusText);
        Assert.All(slots, s => Assert.False(s.StillReachable));
        var recap = Assert.Single(career.AchievementRecaps(), a => a.Category == "Rivals");
        Assert.Contains("60-day joint cruise", recap.Detail);
        Assert.Equal(career.State.Fame.RivalMilestones[rival.Id].Date, recap.Date);
        Assert.Equal(1, career.PiratesDefeatedCount);
        Assert.Equal(3, career.State.Fame.Rivals.Earned, 8);
    }

    [Theory]
    [InlineData(RivalStatus.Recruited, true)]
    [InlineData(RivalStatus.Retired, false)]
    public void A_legacy_recruit_and_an_uncredited_retirement_are_neither_active_cruises_nor_open_slots(RivalStatus status, bool credited)
    {
        var career = AtTortuga();
        // Recruited is a terminal saved state. The playable cruise never sets it.
        career.EndRival(Morgan(career), status);
        career = Reload(Reload(career));
        Assert.Null(career.ConsortShip);
        Assert.Null(career.RivalShip(Morgan(career)));
        var slot = Slot(career);
        Assert.Equal(credited ? "Recruited · Gave up command" : "Retired", slot.StatusText);
        Assert.DoesNotContain("cruise", slot.StatusText);
        Assert.False(slot.StillReachable);
        Assert.Equal(credited, slot.EarnedFameCredit);
        Assert.Equal(credited ? 1 : 0, career.PiratesDefeatedCount);
        Assert.Equal(credited ? 3 : 0, career.State.Fame.Rivals.Earned, 8);
        Assert.Equal(credited ? 1 : 0, career.AchievementRecaps().Count(a => a.Category == "Rivals"));
    }
}
