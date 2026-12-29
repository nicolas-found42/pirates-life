namespace OnTheAccount.Sim;

public enum FlotsamKind { Swimmer, Barrel }

/// <summary>Only present for the life of the engagement. The drift uses battle metres and seconds.</summary>
public sealed class Flotsam(FlotsamKind kind, Vec2 position, Vec2 drift)
{
    public const int Gold = 50;
    public FlotsamKind Kind { get; } = kind;
    public Vec2 Position { get; private set; } = position;
    public double Age { get; private set; }

    internal bool Drift(double seconds)
    {
        Position += drift * seconds;
        Age += seconds;
        return Age < 45;
    }
}

public sealed partial class Engagement
{
    // Isolate the debris rolls so they cannot change the next gun's aim or damage.
    private readonly SimRandom debris = new(seed ^ 0x5197f108UL);
    private readonly List<Flotsam> afloat = [];
    public IReadOnlyList<Flotsam> Flotsam => afloat;

    internal void Observe(List<WorldEvent> events, double windFrom, double seconds)
    {
        QuietSeconds += seconds;
        for (var i = afloat.Count - 1; i >= 0; i--)
            if (!afloat[i].Drift(seconds)) afloat.RemoveAt(i);

        foreach (var happened in events)
        {
            if (happened is WorldEvent.CannonDischarged or WorldEvent.ShotFired)
            {
                QuietSeconds = ApartFor = 0;
                continue;
            }
            if (happened is not WorldEvent.BallHit hit || hit.Ship.IsBattery || !opponents.Contains(hit.Ship)
                || opponents.Contains(hit.Ball.By)) continue;
            if (hit.Killed > 0 && debris.Chance(1.0 / 3)) Scatter(hit, FlotsamKind.Swimmer, windFrom);
            if (hit.HullLost > 0 && debris.Chance(0.5)) Scatter(hit, FlotsamKind.Barrel, windFrom);
        }
    }

    private void Scatter(WorldEvent.BallHit hit, FlotsamKind kind, double windFrom)
    {
        var incoming = hit.Ball.Velocity.Bearing;
        var bearing = incoming + 180 + debris.Range(-55, 55);
        var reach = hit.Ship.Class.Length * 0.5 + 6;
        var at = hit.Ship.Position + Vec2.FromBearing(bearing, reach);
        // Separate drops from neighbouring gunports so a ring and a cask remain distinguishable.
        for (var n = 1; n <= 5 && afloat.Exists(item => (at - item.Position).Length < 7); n++)
            at = hit.Ship.Position + Vec2.FromBearing(bearing + (n % 2 == 0 ? 1 : -1) * ((n + 1) / 2) * 22, reach);
        var drift = Vec2.FromBearing(windFrom + 180 + debris.Range(-25, 25), debris.Range(0.25, 0.7));
        afloat.Add(new Flotsam(kind, at, drift));
    }

    internal (int Men, int Barrels) Gather(Ship ship, int berths)
    {
        List<Flotsam>? swimmers = null;
        var barrels = 0;
        var bow = Vec2.FromBearing(ship.Heading);
        var beam = Vec2.FromBearing(ship.Heading + 90);
        for (var i = afloat.Count - 1; i >= 0; i--)
        {
            var item = afloat[i];
            if (item.Age < 0.5) continue;
            var delta = item.Position - ship.Position;
            if (Math.Abs(delta.X * bow.X + delta.Z * bow.Z) > ship.Class.Length * .5 + 6 ||
                Math.Abs(delta.X * beam.X + delta.Z * beam.Z) > ship.Class.Length * .15 + 6) continue;
            if (item.Kind == FlotsamKind.Swimmer)
            {
                if (berths > 0) (swimmers ??= []).Add(item);
                continue;
            }
            barrels++;
            afloat.RemoveAt(i);
        }
        if (swimmers is null) return (0, barrels);
        // With one berth left take the closest swimmer, the same one indicated at the helm.
        if (swimmers.Count > berths)
            swimmers.Sort((a, b) => (a.Position - ship.Position).Length.CompareTo((b.Position - ship.Position).Length));
        var men = Math.Min(berths, swimmers.Count);
        for (var i = 0; i < men; i++) afloat.Remove(swimmers[i]);
        return (men, barrels);
    }
}
