using System.IO.Compression;
using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class CareerBoundaryTests
{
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
        Assert.Equal(Career.LastDay.AddDays(12), career.Epilogue?.Date);
        var saved = career.Save();
        new CareerBot(career, raids: false).Play(365);
        Assert.Equal(saved, career.Save());
        Assert.Equal(saved, Career.Load(GameData.Rules, saved, "Old salt").Save());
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
