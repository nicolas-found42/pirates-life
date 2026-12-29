using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

// The transport uses the real OS scheduler. Keep its short production timeouts
// independent of the full-career tests that otherwise occupy the whole pool.
[CollectionDefinition("Career document transport", DisableParallelization = true)]
public sealed class CareerDocumentTransportCollection;

[Collection("Career document transport")]
public sealed class CareerDocumentsTests
{
    [Fact]
    public void Opening_same_captain_documents_creates_distinct_persistent_save_names()
    {
        var current = new Career(GameData.Rules, 19, captain: "Élise de la Côte");
        current.AssignCareerRecord();
        var source = current.Save();
        var file = Career.Load(GameData.Rules, source, "Élise de la Côte.career");
        file.AssignImportedCareer();
        Assert.Equal(current.State.Captain, file.State.Captain);
        Assert.NotEqual(current.SaveNamespace, file.SaveNamespace);
        Assert.NotEqual(current.State.RecordId, file.State.RecordId);
        Assert.Equal(source, current.Save());
        var after = Career.Load(GameData.Rules, file.Save(), file.SaveNamespace);
        Assert.Equal(file.SaveNamespace, after.SaveNamespace);
        Assert.Equal(file.State.RecordId, after.State.RecordId);
    }

    [Fact]
    public async Task The_inbox_preserves_an_existing_accented_path_with_spaces()
    {
        var dir = Directory.CreateTempSubdirectory("on-the-account-docs");
        try
        {
            var path = Path.Combine(dir.FullName, "Élise de la Côte.career");
            var game = new Career(GameData.Rules, 42, captain: "Élise de la Côte");
            File.WriteAllText(path, game.Save());
            var inbox = new CareerFileInbox("ota-" + Guid.NewGuid().ToString("N")[..10]);
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var received = inbox.Receive(stop.Token);
            Assert.False(await inbox.ForwardAsync(Path.Combine(dir.FullName, "No existing file.career"), stop.Token));
            Assert.False(await inbox.ForwardAsync(Path.ChangeExtension(path, ".json"), stop.Token));
            Assert.True(await inbox.ForwardAsync(path, stop.Token));
            Assert.Equal(path, await received);
            Assert.Equal(game.Save(), File.ReadAllText(path));
        }
        finally { dir.Delete(recursive: true); }
    }
}
