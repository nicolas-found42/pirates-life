namespace OnTheAccount.Sim;

public enum DuelEnd
{
    /// <summary>The enemy struck her colours.</summary>
    Captured,
    SunkHer,

    /// <summary>The enemy ran and got clear.</summary>
    SheGotAway,

    /// <summary>The player left.</summary>
    BrokeOff,

    /// <summary>The player's ship was sunk.</summary>
    Sunk,

    /// <summary>The player's crew would fight no more.</summary>
    Overrun,
}

/// <summary>How a duel went, and why.</summary>
/// <param name="Prize">Percent of the prize's full worth that was taken.</param>
/// <param name="Reasons">The things that decided it, most important first.</param>
public sealed record DuelReport(DuelEnd End, double Seconds, int Prize, Shot MainShot, IReadOnlyList<string> Reasons)
{
    public bool Won => End is DuelEnd.Captured or DuelEnd.SunkHer;
}

/// <summary>One fight between two ships in open water, from first sight to a result.</summary>
public sealed class Duel
{
    public const double ChaseLostBeyond = 450;

    private readonly long began;
    private double? sailsGone, sheRan;

    public Duel(Tuning tuning, ShipClass mine, ShipClass hers, Temperament temperament, ulong seed)
    {
        Temperament = temperament;

        // A chase that has opened up this far is settled, so end it without a long empty sail.
        tuning = tuning with { Engagement = tuning.Engagement with { EscapeRange = Math.Min(tuning.Engagement.EscapeRange, ChaseLostBeyond) } };
        World = new World(tuning, new SeaData { Radius = 20000, Islands = [] }, seed);
        var random = new SimRandom(seed * 7919 + 13);

        // A different meeting each time: she may be upwind, downwind, crossing or running ahead.
        var bearing = random.Range(0, 360);
        var heading = bearing + random.Range(-40, 40);

        // Nobody meets the enemy with the bow stuck in the wind.
        var offWind = Angles.Wrap180(heading - World.Wind.From);
        if (Math.Abs(offWind) < 50) heading = World.Wind.From + (offWind < 0 ? -50 : 50);
        World.AddShip(mine, default, heading);
        var her = World.AddShip(hers, Vec2.FromBearing(bearing, random.Range(200, 260)), World.Wind.From + random.Range(70, 290));
        foreach (var ship in World.Ships) ship.UnderWay(World.Wind.From, World.Wind.Strength);
        World.AddCaptain(her, Behaviour.Trader, temperament);
        World.Step(new Command.CutClock(true), new Command.Engage(her.Id, WithGunfire: false));
        World.Step(new Command.CutClock(false));
        began = World.Tick;
    }

    public World World { get; }
    public Temperament Temperament { get; }
    public Ship Mine => World.Ships[0];
    public Ship Hers => World.Ships[1];
    public double Seconds => (World.Tick - began) * World.TickSeconds;
    public DuelReport? Report { get; private set; }

    public void Step(params ReadOnlySpan<Command> commands)
    {
        if (Report is not null)
        {
            // Stay at battle pace while the result sinks in.
            World.Step([new Command.SetClock(ClockSpeed.Engagement), .. commands]);
            return;
        }

        World.Step(commands);
        if (Hers.Sails < 0.4) sailsGone ??= Seconds;
        if (World.Captains[0].Goal == Goal.Flee) sheRan ??= Seconds;
        if (World.Engagement is null) Report = Judge();
    }

    private DuelReport Judge()
    {
        var end = Mine.Fate == Fate.Sunk ? DuelEnd.Sunk
            : Mine.Fate == Fate.Struck ? DuelEnd.Overrun
            : Hers.Fate == Fate.Sunk ? DuelEnd.SunkHer
            : Hers.Fate == Fate.Struck ? DuelEnd.Captured
            : World.Captains[0].Goal == Goal.Flee ? DuelEnd.SheGotAway
            : DuelEnd.BrokeOff;

        // A sound prize is worth the most. A sunk one leaves only what floats.
        var prize = end switch
        {
            DuelEnd.Captured => (int)Math.Round(100 * (0.35 + 0.5 * Hers.Hull + 0.15 * Hers.Sails)),
            DuelEnd.SunkHer => 10,
            _ => 0,
        };
        return new DuelReport(end, Seconds, prize, Mine.Tally.Fired.MaxBy(f => f.Value).Key, Explain(end));
    }

    private List<string> Explain(DuelEnd end)
    {
        var (my, her) = (Mine.Tally, Hers.Tally);
        List<(double Weight, string Why)> found = [];
        void Say(bool when, double weight, string why) { if (when) found.Add((weight, why)); }
        static string Percent(double share) => $"{share * 100:0}%";
        static string Clock(double seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";

        switch (end)
        {
            case DuelEnd.Captured:
                Say(true, 10, Hers.Hull <= Temperament.StrikeAtHull ? $"She struck because her hull was down to {Percent(Hers.Hull)}."
                    : $"She struck because only {Hers.Crew:0} of her {Hers.Class.Crew} men were left.");
                break;
            case DuelEnd.SunkHer: Say(true, 10, "You kept firing into her hull until she sank, and most of the prize went with her."); break;
            case DuelEnd.SheGotAway: Say(true, 10, Hers.Sails > 0.6 ? "She outran you with most of her sails still whole. Chain shot would have slowed her." : "She got clear before you could finish her."); break;
            case DuelEnd.BrokeOff: Say(true, 10, "You left before it was decided."); break;
            case DuelEnd.Sunk: Say(true, 10, $"Her guns broke your hull. She hit you {her.Hits} times."); break;
            case DuelEnd.Overrun: Say(true, 10, $"You lost {her.Crew:0} of your {Mine.Class.Crew} men, and the rest would not fight."); break;
        }

        var won = end is DuelEnd.Captured or DuelEnd.SunkHer;
        var raked = (double)my.RakingHits / Math.Max(1, my.Hits);
        var rakedMe = (double)her.RakingHits / Math.Max(1, her.Hits);
        Say(won && raked > 0.25, 3 + raked * 4, $"You raked her: {Percent(raked)} of your hits ran the length of the ship.");
        Say(rakedMe > 0.25, won ? 2 : 4 + rakedMe * 4, $"She raked you: {Percent(rakedMe)} of her hits came over your bow or stern.");
        Say(won && my.CloseHits > my.Hits * 0.5 && my.Hits > 8, 3, "You held your fire until you were close, where every ball does more.");
        Say(my.CloseHits < my.Hits * 0.15 && my.Balls > 12, won ? 1 : 4, "You fought at long range, where each ball does least.");
        Say(my.Balls > 8 && my.Accuracy < 0.45, won ? 1.5 : 4.5, $"Only {Percent(my.Accuracy)} of your shots hit. Holding a steady course while firing helps.");
        Say(!won && sailsGone is not null, 3, $"You had her sails in ribbons by {Clock(sailsGone ?? 0)}. That was the moment to close in and finish it.");
        Say(won && sailsGone is not null, 4, $"Her sails were in ribbons by {Clock(sailsGone ?? 0)}, so she could neither run nor turn well.");
        Say(sheRan is not null && won && sailsGone is null, 2, $"She turned to run at {Clock(sheRan ?? 0)}, but you kept up.");
        Say(Mine.Sails < 0.45, won ? 1 : 4, "Your own sails were cut up, which cost you the speed to choose your position.");
        Say(won && her.Balls > 0 && her.Balls < my.Balls * 0.7, 3.5, $"You kept out of her guns. She fired {her.Balls} shots to your {my.Balls}.");
        Say(her.Balls > my.Balls * 1.5, won ? 1 : 4, $"She fired {her.Balls} shots to your {my.Balls}. You spent too long in front of her guns.");
        Say(!won && my.Broadsides < Seconds / 25, 3.5, $"You fired only {my.Broadsides} broadsides in {Clock(Seconds)}. Keep a loaded side towards her.");
        return [.. found.OrderByDescending(f => f.Weight).Take(3).Select(f => f.Why)];
    }
}
