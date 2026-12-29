using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class CareerRollTests
{
    [Fact]
    public void Independent_runs_keep_distinct_records_when_names_and_seeds_match()
    {
        WithRoll((roll, _) =>
        {
            var first = NationTests.Start();
            first.AssignCareerRecord();
            var identity = first.State.RecordId;
            first.AssignCareerRecord();
            Assert.Equal(identity, first.State.RecordId);
            roll.Record(first);
            Assert.Empty(roll.Top());

            Retire(first, 3500);
            var reopened = Career.Load(first.Rules, first.Save(), "copy of the first career");
            var second = NationTests.Start();
            second.AssignCareerRecord();
            Assert.NotEqual(identity, second.State.RecordId);
            Retire(second, 30_000);
            Parallel.Invoke(() => roll.Record(first), () => roll.Record(reopened), () => roll.Record(second));

            var records = roll.Top();
            Assert.Equal(2, records.Count);
            Assert.Equal(second.Epilogue!.Score, records[0].Score);
            Assert.Equal(second.Epilogue.Occupation, records[0].Occupation);
            Assert.Equal(first.Epilogue!.Score, records[1].Score);
            Assert.Equal(first.Epilogue.Date, records[1].Date);
            Assert.Equal(first.Epilogue.Score, records[1].Fame.Sum(line => line.Earned));
            Assert.Equal(identity, reopened.State.RecordId);
            Assert.Single(roll.Top(count: 1));
        });
    }

    [Fact]
    public void Copied_old_completed_saves_leave_one_record_and_bad_records_are_skipped()
    {
        WithRoll((roll, path) =>
        {
            var career = NationTests.Start();
            Retire(career, 1400);
            Assert.Null(career.State.RecordId);
            career.State.Epilogue = career.Epilogue! with { Occupation = null };
            var copy = Career.Load(career.Rules, career.Save(), "earlier completed save");
            copy.AssignCareerRecord();
            Assert.Null(copy.State.RecordId);

            roll.Record(career);
            roll.Record(copy);
            File.WriteAllText(Path.Combine(path, "broken.retired"), "{");
            File.WriteAllText(Path.Combine(path, "stopped.part"), "{");
            var good = Assert.Single(roll.Top());
            var invalid = good with { Fame = [null!, null!, null!, null!, null!, null!, null!] };
            File.WriteAllText(Path.Combine(path, "damaged.retired"), DataFile.Write(invalid));

            var record = Assert.Single(new CareerRoll(path).Top());
            Assert.Equal(career.State.Captain, record.Captain);
            Assert.Null(record.Occupation);
        });
    }

    [Fact]
    public void Life_ashore_reflects_what_the_captain_did()
    {
        var treasureHunter = NationTests.Start();
        foreach (var chart in treasureHunter.State.Treasures) chart.Solved = true;
        Retire(treasureHunter, 0);
        Assert.Equal("Chartmaker", treasureHunter.Epilogue?.Occupation);

        var wealthyCaptain = NationTests.Start();
        Retire(wealthyCaptain, 20_000);
        Assert.Equal("Quayside merchant", wealthyCaptain.Epilogue?.Occupation);

        var youngCaptain = NationTests.Start();
        Retire(youngCaptain, 0);
        Assert.Equal("Ferry hand", youngCaptain.Epilogue?.Occupation);
    }

    private static void Retire(Career career, double fortune)
    {
        career.Company.Fortune += fortune;
        career.Company.Chest = 900;
        Assert.True(career.Retire().Done);
    }

    private static void WithRoll(Action<CareerRoll, string> action)
    {
        var path = Path.Combine(Path.GetTempPath(), "pirates-retirement-" + Guid.NewGuid().ToString("N"));
        try { action(new CareerRoll(path), path); }
        finally { if (Directory.Exists(path)) Directory.Delete(path, recursive: true); }
    }
}
