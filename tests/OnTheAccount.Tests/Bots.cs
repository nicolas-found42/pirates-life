using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

/// <summary>Simple players that fight a duel one fixed way, using only commands a person could give.</summary>
public sealed class Bot(string name, Func<Duel, Shot> choose, Func<Duel, double> range, double guile, Func<Duel, bool> board)
{
    /// <summary>Lie close alongside and pound her with round shot until something gives.</summary>
    public static readonly Bot Batter = new("batter", _ => Shot.Round, _ => 60, 0, _ => false);

    /// <summary>Work round to the bow or stern and fire round shot from there.</summary>
    public static readonly Bot Rake = new("rake", _ => Shot.Round, _ => 70, 1.6, _ => false);

    /// <summary>Shoot her sails away and nothing else, then go and collect her.</summary>
    public static readonly Bot Dismast = new("dismast", _ => Shot.Chain, _ => 100, 1, _ => false);

    /// <summary>The favourite of 2004: cut her sails, thin her crew, then board.</summary>
    public static readonly Bot Classic = new("classic", d => d.Hers.Sails > 0.5 ? Shot.Chain : Shot.Grape,
        d => d.Hers.Sails > 0.5 ? 100 : 60, 1, d => d.Hers.Sails < 0.6 && d.Mine.Crew * d.Mine.Morale > d.Hers.Crew * d.Hers.Morale * 4);

    /// <summary>Lay her aboard at once, without firing.</summary>
    public static readonly Bot Ram = new("ram", _ => Shot.Grape, _ => 50, 0, _ => true);

    public static readonly Bot[] All = [Batter, Rake, Dismast, Classic, Ram];

    public string Name => name;

    /// <param name="watch">Called after every tick, for following a fight closely.</param>
    public DuelReport Fight(Duel duel, double limit = 480, Action<Duel>? watch = null, bool stopAtBoarding = false)
    {
        List<Command> orders = [];
        while (duel.Report is null && duel.Seconds < limit)
        {
            if (duel.Boarding?.Now is { } step)
            {
                if (stopAtBoarding) break;
                // Everyone over the rail, every time.
                duel.Choose(step.Choices.First(c => c.Key is "broadside" or "all" or "press").Key);
                continue;
            }

            orders.Clear();
            Think(duel, orders);
            duel.Step([.. orders]);
            watch?.Invoke(duel);
        }

        return duel.Report ?? new DuelReport(DuelEnd.BrokeOff, duel.Seconds, 0, Shot.Round, ["Ran out of time."]);
    }

    private void Think(Duel duel, List<Command> orders)
    {
        var (me, her) = (duel.Mine, duel.Hers);
        var tuning = duel.World.Tuning.Gunnery;
        var gap = (her.Position - me.Position).Length;
        var shot = choose(duel);

        // People steer a few times a second, not sixty.
        if (duel.World.Tick % 15 == 0)
        {
            var meet = her.Position + Vec2.FromBearing(her.Heading, her.Speed * Math.Min(6, gap / me.Class.Speed));
            var heading = her.Fate == Fate.Struck || board(duel)
                ? Seamanship.BestHeading(duel.World, me, (meet - me.Position).Bearing)
                : me.Ready && Seamanship.WellPlaced(me, her) && gap < Math.Min(range(duel) * 1.4, tuning.Shots[shot].Range * 0.85) ? Seamanship.LineUp(duel.World, me, her)
                : Seamanship.FightHeading(duel.World, me, her, range(duel), guile);
            orders.Add(new Command.SetHelm(0, Angles.Wrap180(heading - me.Heading) / 20));
        }

        if (me.Shot != shot) orders.Add(new Command.LoadShot(0, shot));
        if (her.Fate == Fate.Afloat && me.Ready && gap < tuning.Shots[shot].Range * 0.9 && duel.World.Bears(me, her)) orders.Add(new Command.Fire());
    }
}
