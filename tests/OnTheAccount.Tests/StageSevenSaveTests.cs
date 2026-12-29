using System.IO.Compression;
using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class StageSevenSaveTests
{
    [Fact]
    public void A_stage_six_career_keeps_story_contacts_and_warrants_and_can_follow_a_new_chart()
    {
        // The Stage 6 build wrote this fixture after Pellow's exposure, a visit with
        // Mara Vale and the first interview for Theo Brandt's warrant.
        const string name = "Emery Stone";
        using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "saves", "stage-6.career.gz"));
        using var compressed = new GZipStream(file, CompressionMode.Decompress);
        using var reader = new StreamReader(compressed);
        var json = reader.ReadToEnd();
        var original = SaveFile.Read(json, name);
        Assert.Equal(6, original.Version);

        var career = Career.Load(GameData.Rules, json, name);
        Assert.Equal(name, career.State.Captain);
        Assert.Equal("tortuga", career.State.InPort);
        Assert.Equal(original.World.Day, career.Day);
        Assert.Equal(original.Career.Company.Cargo[Good.Provisions], career.Company.Cargo[Good.Provisions]);
        Assert.Equal(original.Career.Company.Fortune, career.Company.Fortune);
        Assert.Equal(1, career.AccountPages);
        Assert.Equal(AccountEnding.Unfinished, career.State.Account.Ending);
        Assert.Equal(SubscriberVerdict.Expose, career.State.Account.Hunts[Subscriber.Insurer].Verdict);

        var contact = Assert.Single(career.State.Partners);
        Assert.Equal("vale", contact.Id);
        Assert.Equal(Confidence.Kept, contact.Memory);
        Assert.Equal(Relationship.Confidant, contact.Relationship);
        Assert.True(contact.Gift);

        var warrant = Assert.Single(career.FugitiveCasesKnown);
        Assert.Equal("Theo Brandt", career.FugitiveName(warrant));
        Assert.Equal(FugitiveStatus.Investigating, warrant.Status);
        Assert.Equal(FugitiveWitness.Lamplighter, Assert.Single(warrant.Heard));

        // Loading the same historical save independently should seed the same leads.
        Assert.True(career.State.Treasures.Count >= 10);
        Assert.Null(career.State.Hideout.Mark);
        var migrated = career.Save();
        Assert.Equal(Career.SaveVersion, SaveFile.Read(migrated, name).Version);
        Assert.Equal(migrated, Career.Load(GameData.Rules, json, name).Save());

        var replay = Career.Load(GameData.Rules, migrated, name);
        Assert.Equal(migrated, replay.Save());

        foreach (var voyage in new[] { career, replay })
        {
            var lead = voyage.State.Treasures[0];
            Assert.True(voyage.MatchTreasure(lead, lead.Mark).Done);
            Assert.True(lead.Matched);

            var openWarrant = Assert.Single(voyage.FugitiveCasesKnown);
            Assert.True(voyage.QuestionFugitiveWitness(openWarrant, FugitiveWitness.Hawker).Done);
            Assert.Equal(2, openWarrant.Heard.Count);
            Assert.True(voyage.LeavePort().Done);
            for (var tick = 0; tick < 500; tick++) voyage.Step();
            Assert.True(voyage.AtSea);
            Assert.True(voyage.CanSave);
        }

        var travelled = career.Save();
        Assert.Equal(travelled, replay.Save());
        Assert.True(Career.Load(GameData.Rules, travelled, name).State.Treasures[0].Matched);
    }
}
