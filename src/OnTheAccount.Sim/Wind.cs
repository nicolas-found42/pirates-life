namespace OnTheAccount.Sim;

/// <summary>Wind that drifts between random targets around its usual direction.</summary>
public sealed class Wind(WindTuning tuning)
{
    private double targetFrom = tuning.UsualFrom;
    private double targetStrength = (tuning.MinStrength + tuning.MaxStrength) / 2;
    private double untilShift;

    /// <summary>Direction the wind blows from, in degrees clockwise from north.</summary>
    public double From { get; private set; } = tuning.UsualFrom;

    /// <summary>1 is an ordinary sailing breeze.</summary>
    public double Strength { get; private set; } = (tuning.MinStrength + tuning.MaxStrength) / 2;

    public void Step(SimRandom random, double seconds)
    {
        untilShift -= seconds;
        if (untilShift <= 0)
        {
            untilShift = tuning.ShiftSeconds * random.Range(0.75, 1.5);
            targetFrom = tuning.UsualFrom + random.Range(-tuning.Wander, tuning.Wander);
            targetStrength = random.Range(tuning.MinStrength, tuning.MaxStrength);
        }

        var ease = 1 - Math.Exp(-seconds * 2 / tuning.ShiftSeconds);
        From += (targetFrom - From) * ease;
        Strength += (targetStrength - Strength) * ease;
    }
}
