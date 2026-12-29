using System.IO.Compression;
using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class CareerBoundaryTests
{
    [Theory]
    [InlineData(Nation.England, "barbados")]
    [InlineData(Nation.Spain, "havana")]
    [InlineData(Nation.France, "martinique")]
    [InlineData(Nation.Netherlands, "curacao")]
    public void A_home_start_opens_local_work_and_a_nearby_chart_without_a_free_commission(Nation nation, string home)
    {
        var profile = new CaptainProfile(Gender.Woman, 1, nation, Specialty.Navigation);
        var career = new Career(GameData.Rules, 7, profile: profile, homePort: true);
        Assert.Equal(home, career.State.InPort);
        Assert.Equal(nation, career.RulerOf(home));
        Assert.Equal(0, career.With(nation).Rank);
        Assert.Equal(career.Rules.Chart.Map.Harbours[home].Anchorage(), career.Player.Position);
        Assert.NotEmpty(career.Offers);
        var cache = career.RivalCaches[0];
        Assert.Equal(home, cache.Sources[0]);
        Assert.True(career.ReadCacheFragment(cache, 0).Done);
        var saved = career.Save();
        var copy = Career.Load(GameData.Rules, saved, home);
        Assert.Equal(saved, copy.Save());
        Assert.True(copy.LeavePort().Done);
        Assert.Equal(home, copy.Offing);
        Assert.Equal("tortuga", new Career(GameData.Rules, 7, profile: profile).State.InPort);
    }

    [Fact]
    public void Advice_follows_how_the_crew_fared_and_respects_both_difficulty_limits()
    {
        var career = NationTests.Start();
        Assert.Null(career.SuggestedDifficulty(career.Forecast()));
        var pay = career.Forecast() with { Chest = 2000, Expected = 50 };
        Assert.Equal(Difficulty.SeaDog, career.SuggestedDifficulty(pay with { Each = 75 }));
        Assert.Null(career.SuggestedDifficulty(pay with { Each = 50 }));
        Assert.Equal(Difficulty.Landsman, career.SuggestedDifficulty(pay with { Each = 10 }));
        Assert.True(career.ChangeDifficulty(Difficulty.Landsman).Done);
        Assert.Null(career.SuggestedDifficulty(pay with { Each = 10 }));
        Assert.True(career.ChangeDifficulty(Difficulty.Terror).Done);
        Assert.Null(career.SuggestedDifficulty(pay with { Each = 75 }));
    }

    [Fact]
    public void Origin_is_a_starting_tie_and_profile_and_single_save_survive_a_reload()
    {
        var profile = new CaptainProfile(Gender.Woman, 2, Nation.Netherlands, Specialty.Cunning);
        var career = new Career(GameData.Rules, 8, true, "Lena", profile, Difficulty.SeaDog);
        Assert.Equal(5, career.State.Standing[profile.Nation]);
        Assert.Equal(0, career.With(profile.Nation).Rank);
        Assert.Equal(0, career.State.Standing[Nation.England]);
        career.State.Standing[profile.Nation] = -10;
        var copy = Career.Load(GameData.Rules, career.Save(), "Lena");
        Assert.True(copy.State.SingleSave);
        Assert.Equal("Lena", copy.State.Captain);
        Assert.Equal(profile, copy.State.Profile);
        Assert.Equal(-10, copy.State.Standing[profile.Nation]);
        Assert.Equal(1.25, copy.FameMultiplier);
        Assert.False(copy.ChangeDifficulty((Difficulty)45).Done);
        Assert.Throws<ArgumentException>(() => new Career(GameData.Rules, 8, profile: profile with { Portrait = 3 }));
        Assert.Throws<DataFileException>(() => Career.Load(GameData.Rules,
            copy.Save().Replace("\"portrait\":2", "\"portrait\":9"), "Missing portrait"));
    }

    [Fact]
    public void A_stage_seven_storehouse_and_recovered_cache_give_credit_only_once()
    {
        var old = Previous();
        Assert.Equal(7, old.Version);
        var migrated = Career.Load(GameData.Rules, DataFile.Write(old), "Pilot's Cut");
        Assert.Equal(Specialty.None, migrated.State.Profile.Specialty);
        Assert.Equal(Difficulty.AbleSeaman, migrated.State.Difficulty);
        Assert.Equal("Pilot's Cut", migrated.HomeCove?.Name);
        Assert.Equal(170, migrated.Company.Fortune);
        Assert.True(migrated.State.Fame.Treasure.Earned > 0);
        Assert.Equal(1.25, migrated.State.Fame.Hideout.Earned);
        var prior = migrated.Fame.Sum(line => line.Earned);
        Assert.True(migrated.ChangeDifficulty(Difficulty.Terror).Done);
        var saved = migrated.Save();
        var replay = Career.Load(GameData.Rules, saved, "Pilot's Cut");
        Assert.Equal(prior, replay.Fame.Sum(line => line.Earned));
        Assert.Equal(saved, replay.Save());
        Assert.Equal(8, SaveFile.Read(saved, "Pilot's Cut").Version);
    }

    [Fact]
    public void A_career_already_past_the_deadline_keeps_its_saved_date_and_ends_once()
    {
        var old = Previous();
        var day = Career.LastDay.AddDays(12).DayNumber - new DateOnly(1690, 3, 1).DayNumber;
        old.Career.Calendar = day;
        var late = old with { World = old.World with { Day = day } };
        var career = Career.Load(GameData.Rules, DataFile.Write(late), "Old salt");
        Assert.False(career.LoadedWithEnding);
        Assert.Equal(Career.LastDay.AddDays(12), career.Epilogue?.Date);
        var saved = career.Save();
        new CareerBot(career, raids: false).Play(365);
        Assert.Equal(saved, career.Save());
        var reopened = Career.Load(GameData.Rules, saved, "Old salt");
        Assert.True(reopened.LoadedWithEnding);
        Assert.Equal(saved, reopened.Save());
    }

    [Fact]
    public void Division_credits_the_old_multiplier_even_if_the_captain_raises_difficulty_and_retires()
    {
        var c = new Career(GameData.Rules, 19, difficulty: Difficulty.Landsman);
        c.Company.Chest = 60000;
        var share = c.Forecast().Yours;
        Assert.True(c.Divide().Done);
        Assert.True(c.ChangeDifficulty(Difficulty.Terror).Done);
        Assert.True(c.Retire().Done);
        Assert.Equal(1, c.State.Deeds.Voyages);
        Assert.Equal(share / 30000 * 20 * .75, c.State.Fame.Wealth.Earned, 8);
        Assert.Equal(c.Fame.Sum(line => line.Earned), c.Epilogue!.Score);
    }

    [Fact]
    public void A_fight_can_finish_across_the_final_tick_before_the_record_is_sealed()
    {
        var c = NationTests.Start();
        c.LeavePort();
        TrafficTests.Lay(c, c.State.Vessels[0], new Vec2(300, -300), new Vec2(80, 0));
        c.Step(new Command.Engage(c.State.Vessels[0].Ship, false));
        Assert.NotNull(c.World.Engagement);
        c.World.Skip(c.World.DayLimit - c.Day - .0000001);
        c.State.Calendar = (long)c.Day;
        c.State.Moved = c.Day;
        c.Step();
        Assert.False(c.FinishIfDue());
        Assert.False(c.CanSave);
        Assert.False(c.ChangeDifficulty(Difficulty.Terror).Done);
        Assert.Equal(Career.LastDay, c.Date);
        c.World.EndEngagement();
        c.Step();
        Assert.True(c.Retired);
        Assert.True(c.CanSave);
        var tick = c.World.Tick;
        c.Step();
        Assert.Equal(tick, c.World.Tick);
    }

    private static SaveFile Previous()
    {
        using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "saves", "stage-7.career.gz"));
        using var compressed = new GZipStream(file, CompressionMode.Decompress);
        using var reader = new StreamReader(compressed);
        return SaveFile.Read(reader.ReadToEnd(), "Stage 7");
    }
}
