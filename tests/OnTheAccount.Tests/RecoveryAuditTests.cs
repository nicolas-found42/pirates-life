using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class RecoveryAuditTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), $"recovery-{Guid.NewGuid():N}");

    [Fact]
    public void Same_day_entries_retain_their_own_captain_and_last_event()
    {
        var game = new Career(GameData.Rules, 7, captain: "Inés de Soto");
        var saves = new SaveFolder(directory);
        var first = $"Inés de Soto - {game.Date:d MMMM yyyy}";
        foreach (var note in new[] { "Signed on", "Sold the cloth", "Bought provisions" })
        {
            game.State.Log.Add(new LogLine(0, LogKind.Trade, note));
            var slot = saves.NewSlot(first);
            saves.Write(slot, game.Save());
            Assert.Equal($"Inés de Soto · {game.Date:d MMM yyyy} · {note}", saves.Describe(slot, 1560));
        }
        Assert.Equal(3, saves.All.Count);
        Assert.EndsWith("Signed on", saves.Describe(first, 1560));
        Assert.EndsWith("Sold the cloth", saves.Describe(first + " - 2", 1560));
        Assert.EndsWith("Bought provisions", saves.Describe(first + " - 3", 1560));
        Assert.All(saves.All, s => Assert.False(s.HasPrevious));
    }

    [Fact]
    public void Interrupted_then_damaged_latest_preserves_other_captain_and_recoverable_previous()
    {
        var saves = new SaveFolder(directory);
        var a = new Career(GameData.Rules, 84, singleSave: true, captain: "René");
        var b = new Career(GameData.Rules, 17, captain: "Renée");
        var original = a.Save();
        saves.Write("René", original);
        saves.Write("Renée", b.Save());
        File.WriteAllText(Path.Combine(directory, "René.career.unfinished"), "{");
        Assert.Equal(2, saves.All.Count);
        Assert.Equal(original, saves.Read("René"));
        a.State.Log.Add(new LogLine(0, LogKind.Battle, "Escaped"));
        saves.Write("René", a.Save());
        Assert.EndsWith("Escaped", saves.Describe("René", 1560));
        File.WriteAllText(Path.Combine(directory, "René.career"), "{");
        Assert.Contains("Cannot read", saves.Describe("René", 1560));
        Assert.True(Career.Load(GameData.Rules, saves.Read("René", previous: true), "René").State.SingleSave);
        Assert.Equal(original, saves.Read("René", previous: true));
        Assert.Equal(b.Save(), saves.Read("Renée"));
    }

    public void Dispose()
    {
        if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
    }
}
