using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class DataFileTests
{
    [Theory]
    [InlineData("\"travelSecondsPerDay\": 2.5", "\"travelSecondsPerDay\": 0", "clock.travelSecondsPerDay")] // out of range
    [InlineData("\"travelSecondsPerDay\": 2.5", "\"travelSecondsPerDay\": \"fast\"", "clock.travelSecondsPerDay")] // wrong type
    [InlineData("\"usualFrom\"", "\"usualFrum\"", "usualFrum")] // unknown
    [InlineData("\"wander\": 30,", "", "wander")] // missing
    public void Broken_file_names_the_file_and_field(string find, string replace, string field)
    {
        var good = File.ReadAllText(GameData.PathTo("tuning.json"));
        Assert.Contains(find, good);

        var error = Assert.Throws<DataFileException>(
            () => DataFile.Parse<Tuning>(good.Replace(find, replace), "tuning.json"));

        Assert.StartsWith("tuning.json:", error.Message);
        Assert.Contains(field, error.Message);
    }
}
