namespace OnTheAccount.Sim;

public sealed record EngagementTuning
{
    /// <summary>A ship this close can commit to a chase, which starts an engagement.</summary>
    [Limits(50, 3000)] public required double CommitRange { get; init; }

    /// <summary>A ship this close can start an engagement by opening fire.</summary>
    [Limits(50, 3000)] public required double FireRange { get; init; }

    /// <summary>The engagement ends once every opponent has been this far away for long enough.</summary>
    [Limits(100, 5000)] public required double EscapeRange { get; init; }
    [Limits(0, 120)] public required double EscapeSeconds { get; init; }

    /// <summary>A ship that has struck is taken once the player comes this close.</summary>
    [Limits(1, 1000)] public required double TakeRange { get; init; }

    /// <summary>Seconds for the clock to ease between travel and battle pace.</summary>
    [Limits(0, 10)] public required double EaseSeconds { get; init; }

    /// <summary>Seconds after an engagement before anyone may start another.</summary>
    [Limits(0, 120)] public required double RestSeconds { get; init; }

    /// <summary>A pursuer who has not gained for this long gives up.</summary>
    [Limits(1, 600)] public required double PatienceSeconds { get; init; }
}

/// <summary>A battle or close chase between the player and one or more opponents.</summary>
public sealed partial class Engagement(Ship startedBy, bool withGunfire, ulong seed = 0)
{
    public const int MostAllies = 3;

    private readonly List<Ship> opponents = [], allies = [];

    public Ship StartedBy { get; } = startedBy;
    public bool WithGunfire { get; } = withGunfire;
    public IReadOnlyList<Ship> Opponents => opponents;

    /// <summary>Ships that joined on the player's side.</summary>
    public IReadOnlyList<Ship> Allies => allies;

    /// <summary>Seconds that every opponent has been out of reach.</summary>
    public double ApartFor { get; private set; }

    public double QuietSeconds { get; private set; }

    /// <summary>In a minute without a shot the lookout loses two fifths of her reach.</summary>
    public double EscapeDistance(EngagementTuning tuning, double clearness) =>
        tuning.EscapeRange * clearness * (1 - 0.4 * Math.Min(1, QuietSeconds / 60));

    internal void Join(Ship ship)
    {
        if (!opponents.Contains(ship)) opponents.Add(ship);
    }

    internal bool Help(Ship ship)
    {
        if (allies.Count >= MostAllies || allies.Contains(ship) || opponents.Contains(ship)) return false;
        allies.Add(ship);
        return true;
    }

    internal void Leave(Ship ship)
    {
        opponents.Remove(ship);
        allies.Remove(ship);
    }

    /// <param name="clearness">Share of ordinary sight. The less there is, the sooner a ship is lost to view.</param>
    /// <returns>True when the engagement is over.</returns>
    internal bool Step(Ship player, EngagementTuning tuning, double clearness, double seconds)
    {
        if (player.Fate != Fate.Afloat) return true;
        var escape = EscapeDistance(tuning, clearness);
        var anyLeft = false;
        foreach (var opponent in opponents)
        {
            if (opponent.Fate is not (Fate.Afloat or Fate.Struck)) continue;
            var distance = (opponent.Position - player.Position).Length;
            if (opponent.Fate == Fate.Struck && !(distance > tuning.TakeRange)) continue;
            anyLeft = true;
            if (distance > Math.Max(escape, opponent.Battery?.Range + 45 ?? 0)) continue;
            ApartFor = 0;
            return false;
        }
        if (!anyLeft) return true;
        ApartFor += seconds;
        return ApartFor >= tuning.EscapeSeconds;
    }
}

/// <summary>Something that happened during a tick, for the display to show.</summary>
public abstract record WorldEvent
{
    public sealed record EngagementStarted(Engagement Engagement) : WorldEvent;
    public sealed record EngagementEnded(Engagement Engagement) : WorldEvent;

    /// <summary>A single shot across the water that starts a fight.</summary>
    public sealed record ShotFired(Ship By, Ship At) : WorldEvent;
    public sealed record BroadsideFired(Ship By, Side Side, Shot Shot) : WorldEvent;
    public sealed record CannonDischarged(Ship By, Side Side, Shot Shot, Vec2 Position) : WorldEvent;
    public sealed record BallHit(Ball Ball, Ship Ship, bool Raking, double Killed, double HullLost, int GunsLost = 0) : WorldEvent;
    public sealed record Recovered(FlotsamKind Kind, int Count) : WorldEvent;
    public sealed record BallSplashed(Ball Ball) : WorldEvent;
    public sealed record GoalChanged(Captain Captain, Goal Goal) : WorldEvent;
    public sealed record RockStruck(Ship Ship, LandmarkData Rock, double HullLost) : WorldEvent;
    public sealed record ShipsTouched(Ship One, Ship Other) : WorldEvent;
    public sealed record ShipStruck(Ship Ship) : WorldEvent;
    public sealed record ShipSunk(Ship Ship, bool WasOpponent) : WorldEvent;

    /// <summary>A ship that was running reached the guns of a friendly fort.</summary>
    public sealed record ReachedShelter(Ship Ship, Vec2 Anchorage) : WorldEvent;
    public sealed record JoinedFight(Ship Ship, bool AgainstYou) : WorldEvent;
}
