using System.Reflection;
using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class CaptainsLogAuditTests
{
    [Theory]
    [InlineData(79, 79, 1, 1)]
    [InlineData(80, 80, 1, 1)]
    [InlineData(81, 81, 1, 2)]
    [InlineData(400, 400, 1, 321)]
    [InlineData(401, 301, 101, 322)]
    public void Journal_retains_events_separately_from_its_reading_window(int latest, int stored, int oldestStored, int oldestVisible)
    {
        var career = WithContract();
        career.State.Log.Clear();
        var note = typeof(Career).GetMethod("Note", BindingFlags.Instance | BindingFlags.NonPublic)!;
        for (var i = 1; i <= latest; i++)
        {
            var marker = i == 1 ? " · accept the contract" : i == 40 ? " · mid-voyage landmark" : i == latest ? " · latest sighting" : "";
            note.Invoke(career, [LogKind.Sea, $"Milestone {i:D3}{marker}", null]);
        }

        Assert.Equal(stored, career.Log.Count);
        Assert.StartsWith($"Milestone {oldestStored:D3}", career.Log[0].Text);
        Assert.StartsWith($"Milestone {oldestVisible:D3}", career.Log.Reverse().Take(80).Last().Text);
        var saved = career.Save();
        var loaded = Career.Load(career.Rules, saved, "Journal boundary");
        Assert.Equal(career.Log, loaded.Log);
        Assert.StartsWith($"Milestone {latest:D3}", loaded.Log[^1].Text);

        var order = Assert.Single(loaded.Orders, m => m.State == Progress.Taken);
        Assert.False(string.IsNullOrWhiteSpace(loaded.MissionBrief(order)));
        Assert.True(loaded.Deadline(order) > loaded.Day);
    }

    private static Career WithContract()
    {
        var career = NationTests.Start();
        foreach (var (key, town) in career.Rules.Data.Towns)
        {
            if (!career.IsActivePort(key)) continue;
            foreach (var crown in Career.Crowns)
                career.State.Standing[crown] = town.Nation == crown ? 30 : 0;
            if (!NationTests.Call(career, key).Done) continue;
            var offer = career.Offers.FirstOrDefault(m => career.CannotTake(m) is null);
            if (offer is null) continue;
            Assert.True(career.Accept(offer).Done);
            Assert.True(career.LeavePort().Done);
            return career;
        }
        throw new InvalidOperationException("Expected an active commission on this chart.");
    }
}
