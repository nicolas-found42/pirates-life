namespace OnTheAccount.Sim;

public sealed partial class Ship
{
    /// <summary>A battery fights as part of an engagement but has no ship, sails or prize to take.</summary>
    public BatteryPlan? Battery { get; internal init; }
    public bool IsBattery => Battery is not null;

    private bool HitBattery(Ball ball, SimRandom random)
    {
        ball.By.Tally.Hits++;
        if (ball.Shot != Shot.Round) return false;
        var masonry = Math.Min(Hull, (0.8 + random.NextDouble()) / Class.Hull * ball.Powder);
        Hull = Math.Max(0, Hull - masonry);
        ball.By.Tally.Hull += masonry;
        return false;
    }
}
