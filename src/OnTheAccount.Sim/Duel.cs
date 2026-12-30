namespace OnTheAccount.Sim;

public enum DuelEnd
{
    /// <summary>She struck her colours, or gave up as you came aboard.</summary>
    Captured,

    /// <summary>You took her by boarding.</summary>
    Boarded,
    SunkHer,

    /// <summary>The enemy ran and got clear.</summary>
    SheGotAway,

    /// <summary>The player left.</summary>
    BrokeOff,

    /// <summary>The boarding failed, and the ships drifted apart.</summary>
    ThrownBack,

    /// <summary>The player's ship was sunk.</summary>
    Sunk,

    /// <summary>The player's ship was taken by boarding.</summary>
    Overrun,
}

/// <summary>How a duel went, and why.</summary>
/// <param name="Prize">Percent of the prize's full worth that was taken.</param>
/// <param name="Reasons">The things that decided it, most important first.</param>
public sealed record DuelReport(DuelEnd End, double Seconds, int Prize, Shot MainShot, IReadOnlyList<string> Reasons)
{
    public bool Won => End is DuelEnd.Captured or DuelEnd.Boarded or DuelEnd.SunkHer;
}

/// <summary>
/// One fight between two ships in open water, from first sight to a result. When the hulls touch, a boarding
/// decides it.
/// </summary>
public sealed class Duel
{
    public const double ChaseLostBeyond = 400;

    private readonly long began;
    private readonly Tuning rawTuning;
    private readonly ShipClass mineClass, hersClass;
    private readonly BoardingTuning boardingTuning;
    private readonly ulong seed;
    private readonly double? fixedMyCrew, fixedHerCrew, fixedMyMorale, fixedHerMorale;
    private long waited;
    private double? sailsGone, sheRan;
    private bool yielded;

    public Duel(Tuning tuning, ShipClass mine, ShipClass hers, Temperament temperament, BoardingTuning boarding, ulong seed)
        : this(tuning, mine, hers, temperament, boarding, seed, null, null, null, null) { }

    private Duel(Tuning tuning, ShipClass mine, ShipClass hers, Temperament temperament, BoardingTuning boarding, ulong seed,
        double? myCrew, double? herCrew, double? myMorale, double? herMorale)
    {
        (rawTuning, mineClass, hersClass, Temperament, boardingTuning, this.seed) = (tuning, mine, hers, temperament, boarding, seed);
        (fixedMyCrew, fixedHerCrew, fixedMyMorale, fixedHerMorale) = (myCrew, herCrew, myMorale, herMorale);

        // A chase that has opened up this far is settled, so end it without a long empty sail.
        // There are no gusts in a battle either: the wind is the same for both.
        tuning = ForBattle(tuning);
        World = new World(tuning, new SeaData { Radius = 20000, Islands = [] }, seed);
        var random = new SimRandom(seed * 7919 + 13);

        // A different meeting each time: she may be upwind, downwind, crossing or running ahead.
        var bearing = random.Range(0, 360);
        var heading = bearing + random.Range(-40, 40);

        // Nobody meets the enemy with the bow stuck in the wind.
        var offWind = Angles.Wrap180(heading - World.Wind.From);
        if (Math.Abs(offWind) < 50) heading = World.Wind.From + (offWind < 0 ? -50 : 50);
        World.AddShip(mine, default, heading);

        // Merchants sail with anything from half their guns and men.
        double Aboard(double most) => most * random.Range(temperament.Manned, 1);
        hers = hers with { Crew = Math.Max(1, (int)Aboard(hers.Crew)), Guns = (int)Math.Ceiling(Aboard(hers.Guns) / 2) * 2 };
        // The two setup ticks plus the first frame (up to 0.15 s) move the practice ships
        // less than 2 m in total. Only adjust draws near the limits, keeping the same RNG sequence.
        const double minRange = 160, maxRange = 220, openingTravel = 2;
        var range = Math.Clamp(random.Range(minRange, maxRange), minRange + openingTravel, maxRange - openingTravel);
        var her = World.AddShip(hers, Vec2.FromBearing(bearing, range), World.Wind.From + random.Range(70, 290));
        Mine.UnderWay(4.8);
        her.UnderWay(3.2);
        World.AddCaptain(her, Behaviour.Trader, temperament);
        if (myCrew.HasValue) Mine.Fit(crew: myCrew.Value);
        if (herCrew.HasValue) her.Fit(crew: herCrew.Value);
        if (myMorale.HasValue) Mine.Morale = myMorale.Value;
        if (herMorale.HasValue) her.Morale = herMorale.Value;
        World.Step(new Command.CutClock(true), new Command.Engage(her.Id, WithGunfire: false));
        World.Step(new Command.CutClock(false));
        began = World.Tick;
    }

    /// <summary>Creates a reproducible practice exercise with optional explicit crews and morale.</summary>
    public static Duel Practice(Tuning tuning, ShipClass mine, ShipClass hers, Temperament temperament, BoardingTuning boarding, ulong seed,
        double? myCrew = null, double? herCrew = null, double? myMorale = null, double? herMorale = null) =>
        new(tuning, mine, hers, temperament, boarding, seed, myCrew, herCrew, myMorale, herMorale);

    public ulong Seed => seed;

    /// <summary>Repeats this exact opening geometry, wind, speeds and specified crews for another attempt, optionally applying updated tuning/classes.</summary>
    public Duel Restart(Tuning? tuning = null, ShipClass? mine = null, ShipClass? hers = null) =>
        new(tuning ?? rawTuning, mine ?? mineClass, hers ?? hersClass, Temperament, boardingTuning, seed, fixedMyCrew, fixedHerCrew, fixedMyMorale, fixedHerMorale);

    /// <summary>Starts a fresh randomized exercise using a new seed.</summary>
    public Duel Next(ulong nextSeed) => new(rawTuning, mineClass, hersClass, Temperament, boardingTuning, nextSeed, fixedMyCrew, fixedHerCrew, fixedMyMorale, fixedHerMorale);

    /// <summary>What a battle changes in the ordinary numbers.</summary>
    public static Tuning ForBattle(Tuning tuning) => tuning with
    {
        Engagement = tuning.Engagement with { EscapeRange = Math.Min(tuning.Engagement.EscapeRange, ChaseLostBeyond), EscapeSeconds = Math.Min(tuning.Engagement.EscapeSeconds, 2) },
        Wind = tuning.Wind with { GustBoost = 0 },
    };

    public World World { get; }
    public Temperament Temperament { get; }
    public Ship Mine => World.Ships[0];
    public Ship Hers => World.Ships[1];

    /// <summary>How long the ships have fought. Time spent on choices in a boarding is not counted.</summary>
    public double Seconds => (World.Tick - began - waited) * World.TickSeconds;
    public DuelReport? Report { get; private set; }

    /// <summary>The fight on deck, once the ships have touched. The world waits for it.</summary>
    public Boarding? Boarding { get; private set; }

    /// <summary>Makes a choice in the boarding.</summary>
    public void Choose(string choice)
    {
        if (Boarding is null || Report is not null) return;
        Boarding.Choose(choice);
        if (Boarding.Result is not null) Report = Judge();
    }

    public void Step(params ReadOnlySpan<Command> commands)
    {
        if (Report is not null)
        {
            // Stay at battle pace while the result sinks in.
            World.Step([new Command.SetClock(ClockSpeed.Engagement), .. commands]);
            return;
        }

        if (Boarding is not null)
        {
            World.Step(new Command.SetClock(ClockSpeed.Paused));
            waited++;
            return;
        }

        World.Step(commands);
        if (Hers.Sails < 0.4) sailsGone ??= Seconds;
        if (World.Captains[0].Goal == Goal.Flee) sheRan ??= Seconds;
        if (World.Engagement is null) Report = Judge();
        else if (Hers.Fate == Fate.Afloat && World.Events.Any(e => e is WorldEvent.ShipsTouched)) Touch();
    }

    private void Touch()
    {
        var odds = Mine.FightingCrew * Mine.Morale / (Hers.FightingCrew * Hers.Morale);
        if (new SimRandom(seed * 104729 + 3).Range(0, 1) < 1 - World.Tuning.Gunnery.YieldWhenOutnumbered / odds)
        {
            yielded = true;
            World.Strike(Hers);
            return; // she is within reach, so the next tick ends it
        }

        BoardingSide Side(Ship ship) => new()
        {
            // A good crew of 4 counts in full, and a merchant's 1 fights a good deal worse.
            Crew = Math.Max(1, (int)ship.Crew), Morale = 0.5 + ship.Morale / 8, Officers = 1, Condition = 0.7 + 0.3 * ship.Hull, Guns = Math.Min(60, ship.Broadside),
        };
        Boarding = new Boarding(new BoardingSituation
        {
            Name = $"Alongside the {Hers.Class.Called}",
            Story = $"The hulls grind together. You have {Mine.Crew:0} men, and {Hers.Crew:0} wait at her rail.",
            Yours = Side(Mine), Theirs = Side(Hers), Hidden = false, Suspicion = 1, Fear = 0.4, Trust = 0.5,
        }, boardingTuning, seed);
    }

    private DuelReport Judge()
    {
        var end = Mine.Fate == Fate.Sunk ? DuelEnd.Sunk
            : Hers.Fate == Fate.Sunk ? DuelEnd.SunkHer
            : Hers.Fate == Fate.Struck && (Hers.Position - Mine.Position).Length <= ChaseLostBeyond / 2 ? DuelEnd.Captured
            : Boarding?.Result is { } boarded ? boarded.Won ? DuelEnd.Boarded : boarded.End == BoardingEnd.ShipLost ? DuelEnd.Overrun : DuelEnd.ThrownBack
            : World.Captains[0].Goal == Goal.Flee ? DuelEnd.SheGotAway
            : DuelEnd.BrokeOff;

        // A sound prize is worth the most. A sunk one leaves only what floats.
        var worth = 0.35 + 0.5 * Hers.Hull + 0.15 * Hers.Sails;
        var prize = end switch
        {
            DuelEnd.Captured => (int)Math.Round(100 * worth),
            DuelEnd.Boarded => (int)Math.Round(Boarding!.Result!.Prize * worth), // terms leave her crew a share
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
                Say(true, 10, yielded ? $"She gave up as you came alongside, with {Hers.Crew:0} men against your {Mine.Crew:0}."
                    : Hers.Dismasted ? "She struck because you had shot away all her sails."
                    : "She struck because she could neither beat you nor get away.");
                break;
            case DuelEnd.Boarded:
                Say(true, 10, $"You took her deck and lost {Boarding!.Result!.YourLosses} men. She had {Hers.Crew:0} when you came alongside.");
                break;
            case DuelEnd.ThrownBack: Say(true, 10, $"Your boarders did not take her. She still had {Hers.Crew:0} men when you came alongside. Grape shot thins them first."); break;
            case DuelEnd.SunkHer: Say(true, 10, "You kept firing into her hull until she sank, and most of the prize went with her."); break;
            case DuelEnd.SheGotAway: Say(true, 10, Hers.Sails > 0.6 ? "She outran you with most of her sails still whole. Chain shot would have slowed her." : "She got clear before you could finish her."); break;
            case DuelEnd.BrokeOff: Say(true, 10, "You left before it was decided."); break;
            case DuelEnd.Sunk: Say(true, 10, $"Her guns broke your hull. She hit you {her.Hits} times."); break;
            case DuelEnd.Overrun: Say(true, 10, $"She took your ship in the boarding, with {Hers.Crew:0} men against your {Mine.Crew:0}."); break;
        }

        var won = end is DuelEnd.Captured or DuelEnd.Boarded or DuelEnd.SunkHer;
        var raked = (double)my.RakingHits / Math.Max(1, my.Hits);
        var rakedMe = (double)her.RakingHits / Math.Max(1, her.Hits);
        var rakingCounts = World.Tuning.Gunnery.RakeBonus > 1;
        Say(rakingCounts && won && raked > 0.25, 3 + raked * 4, $"You raked her: {Percent(raked)} of your hits ran the length of the ship.");
        Say(rakingCounts && rakedMe > 0.25, won ? 2 : 4 + rakedMe * 4, $"She raked you: {Percent(rakedMe)} of her hits came over your bow or stern.");
        var closeCounts = World.Tuning.Gunnery.CloseBonus > 1;
        Say(closeCounts && won && my.CloseHits > my.Hits * 0.5 && my.Hits > 8, 3, "You held your fire until you were close, where every ball does more.");
        Say(closeCounts && my.CloseHits < my.Hits * 0.15 && my.Balls > 12, won ? 1 : 4, "You fought at long range, where each ball does least.");
        Say(my.Balls > 8 && my.Accuracy < 0.35, won ? 1.5 : 4.5, $"Only {Percent(my.Accuracy)} of your shots hit. Your guns fire nearly straight out, so line your side up with where she will be.");
        Say(!won && sailsGone is not null, 3, $"You had her sails in ribbons by {Clock(sailsGone ?? 0)}. That was the moment to close in with grape and board.");
        Say(won && sailsGone is not null, 4, $"Her sails were in ribbons by {Clock(sailsGone ?? 0)}, so she could neither run nor turn well.");
        Say(sheRan is not null && won && sailsGone is null, 2, $"She turned to run at {Clock(sheRan ?? 0)}, but you kept up.");
        Say(Mine.Sails < 0.45, won ? 1 : 4, "Your own sails were cut up, which cost you the speed to choose your position.");
        Say(won && her.Balls > 0 && her.Balls < my.Balls * 0.7, 3.5, $"You kept out of her guns. She fired {her.Balls} shots to your {my.Balls}.");
        Say(her.Balls > my.Balls * 1.5, won ? 1 : 4, $"She fired {her.Balls} shots to your {my.Balls}. You spent too long in front of her guns.");
        Say(won && end != DuelEnd.SunkHer && my.Crew >= 8, 5, $"Your guns cost her {my.Crew:0} of her {Hers.Class.Crew} men before the end.");
        Say(!won && my.Broadsides < Seconds / 25, 3.5, $"You fired only {my.Broadsides} broadsides in {Clock(Seconds)}. Keep a loaded side towards her.");
        return [.. found.OrderByDescending(f => f.Weight).Take(3).Select(f => f.Why)];
    }
}
