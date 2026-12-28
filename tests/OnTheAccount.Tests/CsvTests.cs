using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class CsvTests
{
    [Fact]
    public void Awkward_values_stay_in_their_own_column() =>
        Assert.Equal("\"All guns, few hands\",bow all,\"she said \"\"no\"\"\",12.35,True,3", Csv.Row("All guns, few hands", "bow all", "she said \"no\"", 12.345678, true, 3));
}
