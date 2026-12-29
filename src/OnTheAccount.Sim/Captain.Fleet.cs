namespace OnTheAccount.Sim;

/// <summary>The captain's tactical assignment while a battle is in progress.</summary>
internal readonly record struct FleetManeuver(FleetOrder Order, Ship? Target, Disposition Temperament, int Skill, int Station, double Boarding);

public sealed partial class Captain
{
    internal FleetManeuver? Fleet { get; private set; }
    private int withdrawalTicks;
    private double fleetHeading;

    internal bool HesitatesToWithdraw => withdrawalTicks > 0;
    internal void DelayWithdrawal(int ticks) => withdrawalTicks = ticks;

    internal void SetFleet(FleetManeuver? orders)
    {
        if (Fleet?.Order != orders?.Order || Fleet?.Target != orders?.Target) (untilThought, untilSteered) = (0, 0);
        Fleet = orders;
    }

    private void FollowFleetOrder(World world, FleetManeuver orders, double seconds)
    {
        if (withdrawalTicks > 0) withdrawalTicks--;
        var enemy = orders.Target;
        if (orders.Order == FleetOrder.Withdraw)
        {
            // A withdrawing prize takes a station on the far side of the flagship.
            KeepFleetStation(world, WithdrawalStation(world.Player, enemy, orders.Station), seconds);
            return;
        }

        if (enemy is null || enemy.Fate == Fate.Sunk)
        {
            KeepFleetStation(world, Station, seconds);
            return;
        }

        var gap = (enemy.Position - Ship.Position).Length;
        if (orders.Order == FleetOrder.Screen)
        {
            var threat = enemy.Position - world.Player.Position;
            var distance = Math.Min(160 + 18 * orders.Station, threat.Length * (0.36 + 0.07 * orders.Station));
            var station = world.Player.Position + Vec2.FromBearing(threat.Bearing, distance);
            if ((station - Ship.Position).Length < 38) TryFleetFire(world, enemy, enemy.IsBattery || !Ship.CanLoad(Shot.Chain) ? Shot.Round : Shot.Chain);
            KeepFleetStation(world, station, seconds);
            return;
        }

        var board = orders.Order == FleetOrder.Board;
        if (board && Career.MayStorm(enemy, Ship, orders.Skill, orders.Boarding))
        {
            Choose(world, Goal.Board);
            var intercept = enemy.Position + Vec2.FromBearing(enemy.Heading, enemy.Speed * Math.Min(5, gap / 30));
            Steer(world, (intercept - Ship.Position).Bearing, seconds, gap);
            Ship.Sail = gap < 25 ? Sail.Reduced : Sail.Full;
            return;
        }

        Choose(world, Goal.Outgun);
        var shot = board ? (enemy.Sails > 0.55 ? Shot.Chain : Shot.Grape) : Shot.Round;
        var tuning = world.Tuning.Gunnery;
        var preferred = orders.Temperament switch
        {
            Disposition.Cautious => 140,
            Disposition.Reckless => 70,
            _ => 105,
        };
        if (!Ship.CanLoad(shot)) shot = Ship.CanLoad(Shot.Grape) ? Shot.Grape : Ship.CanLoad(Shot.Chain) ? Shot.Chain : Shot.Round;
        if (board && shot == Shot.Grape) preferred = Math.Min(preferred, 70);
        var reach = Ship.ShotRange(tuning, shot);
        Ship.Shot = gap <= reach ? shot : Shot.Round;
        untilThought -= seconds;
        if (untilThought <= 0)
        {
            untilThought = 0.37 - 0.07 * orders.Skill;
            fleetHeading = Ship.Ready && gap < 1.4 * preferred && Seamanship.WellPlaced(Ship, enemy)
                ? Seamanship.LineUp(world, Ship, enemy)
                : Seamanship.FightHeading(world, Ship, enemy, Math.Min(preferred, reach * 0.85), 0.35 * orders.Skill);
        }
        Ship.Helm = Math.Clamp(Angles.Wrap180(fleetHeading - Ship.Heading) / 20, -1, 1);
        Ship.Sail = gap < preferred && Ship.Class.ReducedTurning > 1.2 ? Sail.Reduced : Sail.Full;

        if (board && (shot == Shot.Round || gap > reach)) return; // A boarding order preserves the hull.
        TryFleetFire(world, enemy, Ship.Shot);
    }

    internal static Vec2 WithdrawalStation(Ship flagship, Ship? enemy, int slot)
    {
        var away = enemy is null ? flagship.Heading + 180 : (flagship.Position - enemy.Position).Bearing;
        return flagship.Position + Vec2.FromBearing(away, 240 + 60 * slot);
    }

    private void KeepFleetStation(World world, Vec2 station, double seconds)
    {
        var offset = station - Ship.Position;
        Steer(world, offset.Length < 18 ? world.Player.Heading : offset.Bearing, seconds, offset.Length);
        Ship.Sail = offset.Length < 55 ? Sail.Reduced : Sail.Full;
    }

    private bool TryFleetFire(World world, Ship enemy, Shot shot)
    {
        if (!Ship.CanLoad(shot) || enemy.Fate != Fate.Afloat || !Ship.Ready || (enemy.Position - Ship.Position).Length > Ship.ShotRange(world.Tuning.Gunnery, shot))
            return false;
        Ship.Shot = shot;
        return world.Bears(Ship, enemy) && world.Fire(Ship, enemy);
    }
}
