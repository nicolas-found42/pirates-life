using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class WorldTests
{
    private static (double Day, double From, double Strength) Run(ulong seed, int pauseAt)
    {
        var world = new World(GameData.Tuning, GameData.EmptySea, seed);
        for (var i = 0; i < 60 * 300; i++)
        {
            if (i == pauseAt) world.Step(new Command.SetClock(ClockSpeed.Paused));
            else if (i == pauseAt + 600) world.Step(new Command.SetClock(ClockSpeed.Engagement));
            else world.Step();
        }

        return (world.Day, world.Wind.From, world.Wind.Strength);
    }

    [Fact]
    public void Same_seed_and_commands_give_identical_results() => Assert.Equal(Run(7, 5000), Run(7, 5000));

    [Fact]
    public void Seed_and_commands_both_matter()
    {
        Assert.NotEqual(Run(7, 5000), Run(8, 5000));
        Assert.NotEqual(Run(7, 5000), Run(7, 6000));
    }
}
