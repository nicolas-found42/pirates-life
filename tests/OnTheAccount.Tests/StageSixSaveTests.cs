using System.IO.Compression;
using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class StageSixSaveTests
{
    [Fact]
    public void A_stage_five_career_keeps_its_rumours_and_conquest_and_can_sail_after_conversion()
    {
        // Written by the Stage 5 build after hearing two Tortuga witnesses and taking Baracoa.
        using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "saves", "stage-5.career.gz"));
        using var compressed = new GZipStream(file, CompressionMode.Decompress);
        using var reader = new StreamReader(compressed);
        var json = reader.ReadToEnd();
        var original = SaveFile.Read(json, "Avery Reed");
        Assert.Equal(5, original.Version);

        var career = Career.Load(GameData.Rules, json, "Avery Reed");
        Assert.Equal("Avery Reed", career.State.Captain);
        Assert.Equal("baracoa", career.State.InPort);
        Assert.Equal(Nation.France, career.RulerOf("baracoa"));
        Assert.Equal(Nation.France, career.Here!.Nation);
        Assert.Equal(new Ensign(Colours.Nation, Nation.France), career.State.Flag);
        Assert.Equal(2d, career.Company.Cargo[Good.Sugar]);
        Assert.Equal(original.Career.Vessels.Select(v => v.Id), career.State.Vessels.Select(v => v.Id));
        Assert.Equal(original.Career.RivalChronicle, career.State.RivalChronicle);

        var rival = Assert.Single(career.State.Rivals, r => r.Id == "bastien-noel");
        var intel = Assert.IsType<RivalIntel>(career.RivalIntel(rival));
        Assert.Equal("The harbour pilots at Tortuga", intel.Source);
        Assert.Equal(FaceOffTemperament.Desperate, intel.Temperament);
        Assert.Equal(RivalStatus.Active, intel.ReportedStatus);
        Assert.True(career.Day > intel.Day);

        var converted = career.Save();
        Assert.Equal(Career.SaveVersion, SaveFile.Read(converted, "Converted career").Version);
        Assert.NotEqual(original.Version, Career.SaveVersion);
        var replay = Career.Load(GameData.Rules, converted, "Converted career");
        Assert.Equal(converted, replay.Save());

        foreach (var voyage in new[] { career, replay })
        {
            Assert.True(voyage.Buy(Good.Provisions, 1).Done);
            Assert.True(voyage.LeavePort().Done);
            Assert.True(voyage.Hoist(new Ensign(Colours.Own)).Done);
            for (var i = 0; i < 500; i++) voyage.Step();
            Assert.True(voyage.AtSea);
            Assert.True(voyage.CanSave);
        }

        Assert.Equal(career.Save(), replay.Save());
    }
}
