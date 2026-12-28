using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

/// <summary>Simple players that fight a duel one fixed way, using only commands a person could give.</summary>
public abstract class Bot
{
    /// <summary>Stand off and pound the hull with round shot.</summary>
    public static readonly Bot Batter = new Style("batter", 150, 0.3, _ => Shot.Round);

    /// <summary>Work round to the bow or stern and fire round shot from close by.</summary>
    public static readonly Bot Rake = new Style("rake", 70, 1.6, _ => Shot.Round);

    /// <summary>Close at once and clear the deck, whatever the cost.</summary>
    public static readonly Bot Sweep = new Style("sweep", 60, 0.8, _ => Shot.Grape);

    /// <summary>The genre's old favourite: cut the sails, then clear the deck.</summary>
    public static readonly Bot ChainThenGrape = new Style("chain-grape", 130, 1.0, d => d.Hers.Sails > 0.4 ? Shot.Chain : Shot.Grape, 60);

    /// <summary>Cut the sails, then batter a ship that can't turn away.</summary>
    public static readonly Bot ChainThenRake = new Style("chain-rake", 130, 1.0, d => d.Hers.Sails > 0.4 ? Shot.Chain : Shot.Round, 70);

    public static readonly Bot[] All = [Batter, Rake, Sweep, ChainThenGrape, ChainThenRake];

    /// <summary>Called every tick, for following a fight closely.</summary>
    public Action<Duel>? Watch { get; set; }

    public abstract string Name { get; }
    protected abstract void Think(Duel duel, double sinceFired, List<Command> orders);

    public DuelReport Fight(Duel duel, double limit = 480)
    {
        List<Command> orders = [];
        var lastFired = 0.0;
        while (duel.Report is null && duel.Seconds < limit)
        {
            orders.Clear();
            Think(duel, duel.Seconds - lastFired, orders);
            duel.Step([.. orders]);
            if (duel.World.Events.OfType<WorldEvent.BroadsideFired>().Any(e => e.By == duel.Mine)) lastFired = duel.Seconds;
            Watch?.Invoke(duel);
        }

        return duel.Report ?? new DuelReport(DuelEnd.BrokeOff, duel.Seconds, 0, Shot.Round, ["Ran out of time."]);
    }

    private sealed class Style(string name, double range, double guile, Func<Duel, Shot> choose, double? thenRange = null) : Bot
    {
        public override string Name => name;

        protected override void Think(Duel duel, double sinceFired, List<Command> orders)
        {
            var (me, her) = (duel.Mine, duel.Hers);
            var tuning = duel.World.Tuning.Gunnery;
            var gap = (her.Position - me.Position).Length;
            var shot = choose(duel);
            var wanted = thenRange is { } then && shot != Shot.Chain ? then : range;

            // After a while stuck behind her, swing out of the chase to give her a broadside.
            var impatient = sinceFired > 14;

            // People steer a few times a second, not sixty.
            if (duel.World.Tick % 15 == 0)
            {
                var toHer = (her.Position - me.Position).Bearing;
                var ready = me.Battery(Side.Port).Ready ? 65 : me.Battery(Side.Starboard).Ready ? -65 : 0;
                var heading = impatient && ready != 0 && gap < tuning.Shots[me.Battery(ready > 0 ? Side.Port : Side.Starboard).Loaded].Range * 0.85
                    ? toHer + ready
                    : Seamanship.FightHeading(duel.World, me, her, wanted, guile);
                orders.Add(new Command.SetHelm(0, Angles.Wrap180(heading - me.Heading) / 12));
            }

            if (me.NextShot != shot) orders.Add(new Command.LoadShot(0, shot));
            foreach (var side in Enum.GetValues<Side>())
            {
                var battery = me.Battery(side);
                var reach = Math.Min(impatient ? 1000 : wanted * 1.5, tuning.Shots[battery.Loaded].Range * 0.85);
                if (battery.Ready && gap < reach && duel.World.Bears(me, her, side)) orders.Add(new Command.Fire());
            }
        }
    }
}
