using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class WindowSizingTests
{
    [Theory]
    [InlineData(1280, 720)]
    [InlineData(3024, 1964)]
    public void OfferedSizesAreExactWhenTheyFit(int width, int height)
    {
        Assert.Equal((width, height), WindowSizing.Fit(width, height, 1440, 900, width, height));
    }

    [Fact]
    public void MovingToSmallerDisplayAndBackRetainsThePreferredSize()
    {
        const int width = 3024;
        const int height = 1964;
        Assert.Equal((3024, 1964), WindowSizing.Fit(width, height, 1440, 900, 3456, 2160));
        Assert.Equal((1154, 750), WindowSizing.Fit(width, height, 1440, 900, 1366, 750));
        Assert.Equal((1200, 779), WindowSizing.Fit(width, height, 1440, 900, 1200, 1920));
        Assert.Equal((3024, 1964), WindowSizing.Fit(width, height, 1440, 900, 3456, 2160));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1280, 0)]
    [InlineData(-1, 720)]
    public void AutomaticAndInvalidPreferencesUseTheFallbackSize(int width, int height)
    {
        Assert.Equal((1440, 900), WindowSizing.Fit(width, height, 1440, 900, 1920, 1040));
        Assert.Equal((1200, 750), WindowSizing.Fit(width, height, 1440, 900, 1366, 750));
    }

    [Fact]
    public void ReportedWorkingAreaCanBeUnavailable()
    {
        Assert.Equal((1280, 720), WindowSizing.Fit(1280, 720, 1440, 900, 0, 0));
        Assert.Equal((1440, 900), WindowSizing.Fit(0, 0, 0, 0, 0, 0));
    }
}
