using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

/// <summary>Battles where they really happen: near coasts, in the dark and with other ships about.</summary>
public class FightTests
{
    /// <summary>How long a hunter stays in touch with a sloop that runs from her on one course.</summary>
    private static double Hunted(double hour, Vec2 at, double course, string hunter = "brigantine", double apart = 130, double limit = 300)
    {
        var tuning = GameData.Rules.Tuning with { Wind = GameData.Tuning.Wind with { Gusts = 0 } };
        var world = new World(tuning, SeaData.Of(GameData.Chart), 5, GameData.Weather with { ClearSeconds = 3600 });
        world.AddShip(GameData.Ships["sloop"], at, course, "sloop");
        var her = world.AddShip(GameData.Ships[hunter], at + Vec2.FromBearing(course + 180, apart), course, hunter);
        world.AddCaptain(her, Behaviour.Raider, GameData.Temperaments["hunter"]);
        world.Weather!.SetHour(hour);
        world.Step(new Command.HoldWind(90, 1), new Command.CutClock(true), new Command.Engage(her.Id, false));
        while (world.Engagement is not null && world.Tick < limit * World.TicksPerSecond)
            world.Step(new Command.SetHelm(0, Angles.Wrap180(course - world.Player.Heading) / 20));
        return world.Tick * World.TickSeconds;
    }

    [Fact]
    public void Darkness_helps_you_lose_a_pursuer()
    {
        // The sloop is a little faster across the wind, so it is only a matter of how far she has to get.
        var open = new Vec2(-900, -100);
        var (day, night) = (Hunted(0.3, open, 180, apart: 160), Hunted(0.75, open, 180, apart: 160));
        Assert.True(night < day * 0.6, $"{night:0} s at night against {day:0} s by day");
    }

    [Fact]
    public void Shallows_help_you_lose_a_deeper_pursuer()
    {
        // Straight across a bank, against the same course in open water beside it.
        var bank = GameData.Chart.Map.Banks.First(b => b.Name == "Campeche Bank");
        double Run(double aside) => Hunted(0.3, new Vec2(bank.X + aside, bank.Z + bank.Radius - 58), 0, "merchantman", 65);
        var (across, beside) = (Run(0), Run(260));
        Assert.True(across < beside - 10, $"{across:0} s across the bank against {beside:0} s beside it");
    }

    [Fact]
    public void A_ship_with_no_hope_surrenders()
    {
        var world = new World(GameData.Rules.Tuning, GameData.EmptySea, 5);
        world.AddShip(GameData.Ships["brigantine"], default, 0, "brigantine");
        var her = world.AddShip(GameData.Ships["sloop"], new Vec2(90, 0), 0, "sloop");
        her.Fit(sails: 0.3, crew: 10, guns: 2);
        world.AddCaptain(her, Behaviour.Trader, GameData.Temperaments["proud"]);
        world.Step(new Command.CutClock(true), new Command.Engage(her.Id, false));
        for (var i = 0; i < 10 && her.Fate == Fate.Afloat; i++) world.Step();
        Assert.Equal(Fate.Struck, her.Fate);
    }

    [Fact]
    public void Enemy_captains_keep_to_the_same_rules_as_you()
    {
        // The same ship can't be made to outrun, outturn or outload what a player could do with her.
        var mine = new World(GameData.Rules.Tuning with { Wind = GameData.Tuning.Wind with { Gusts = 0 } }, GameData.EmptySea, 5);
        mine.AddShip(GameData.Ships["sloop"], default, 90, "sloop").UnderWay(GameData.Ships["sloop"].Speed);
        mine.Step(new Command.HoldWind(0, 1), new Command.CutClock(true), new Command.SetHelm(0, 1), new Command.SetSail(0, Sail.Reduced), new Command.SetClock(ClockSpeed.Engagement));
        var hardest = 0.0;
        for (var i = 0; i < 15 * World.TicksPerSecond; i++)
        {
            mine.Step();
            hardest = Math.Max(hardest, mine.Player.TurnSpeed);
        }

        var world = new World(GameData.Rules.Tuning with { Wind = GameData.Tuning.Wind with { Gusts = 0 } }, GameData.EmptySea, 5);
        world.AddShip(GameData.Ships["sloop"], default, 90, "sloop");
        var her = world.AddShip(GameData.Ships["sloop"], new Vec2(150, 0), 90, "sloop");
        world.AddCaptain(her, Behaviour.Raider, GameData.Temperaments["hunter"]);
        world.Step(new Command.HoldWind(0, 1), new Command.CutClock(true), new Command.Engage(her.Id, false));
        var (fastest, turning, shots, last) = (0.0, 0.0, new List<long>(), 0.0);
        for (var i = 0; i < 90 * World.TicksPerSecond && world.Engagement is not null; i++)
        {
            world.Step();
            fastest = Math.Max(fastest, her.Speed);
            turning = Math.Max(turning, Math.Abs(her.TurnSpeed));
            if (world.Events.Any(e => e is WorldEvent.BroadsideFired f && f.By == her)) shots.Add(world.Tick);
            last = her.Loaded;
        }

        Assert.True(fastest <= GameData.Ships["sloop"].Speed * 1.001, $"{fastest}");
        Assert.True(turning <= hardest * 1.03, $"{turning} against {hardest}");
        Assert.True(shots.Count > 2);
        for (var i = 1; i < shots.Count; i++) Assert.True((shots[i] - shots[i - 1]) * World.TickSeconds >= GameData.Tuning.Gunnery.SecondsToLoad * 0.9);
    }

    [Fact]
    public void No_single_tactic_wins_nearly_always()
    {
        const int fights = 16;
        var results = (from bot in Bot.All
                       from ship in (string[])["merchantman", "brigantine"]
                       from temper in GameData.Temperaments
                       select (bot, ship, temper)).AsParallel()
            .Select(m => (m.bot, m.temper.Key, Wins: Enumerable.Range(1, fights).Count(s =>
                m.bot.Fight(new Duel(GameData.Tuning, GameData.Ships["sloop"], GameData.Ships[m.ship], m.temper.Value, GameData.Boardings.Tuning, (ulong)s)).Won) / (double)fights)).ToArray();
        foreach (var bot in results.GroupBy(r => r.bot))
        {
            var seen = string.Join(", ", bot.Select(r => $"{r.Key} {r.Wins:0%}"));
            Assert.True(bot.Average(r => r.Wins) < 0.8, $"{bot.Key.Name} beats everyone: {seen}");
            Assert.True(bot.Min(r => r.Wins) < 0.5, $"{bot.Key.Name} has no bad match: {seen}");
        }

        // Every sort of captain can be beaten somehow, and they don't all fall to the same thing.
        var best = results.GroupBy(r => r.Key).Select(g => g.GroupBy(r => r.bot.Name).MaxBy(b => b.Average(r => r.Wins))!).ToArray();
        Assert.All(best, b => Assert.True(b.Average(r => r.Wins) >= 0.45));
        Assert.True(best.Select(b => b.Key).Distinct().Count() > 1);
    }

    [Fact]
    public void Sinking_the_last_opponent_by_gunfire_counts_once_after_the_fight_ends()
    {
        var career = new Career(GameData.Rules, 7);
        career.LeavePort();
        var merchant = career.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant, Kind: "sloop" });
        career.State.Vessels.RemoveAll(v => v != merchant);
        TrafficTests.Lay(career, merchant, new Vec2(-900, 0), new Vec2(0, 90));
        var ship = career.World.Find(merchant.Ship)!;
        // Rake the target from astern, well inside the range of round shot.
        ship.MoveTo(career.Player.Position + new Vec2(0, 90), 180, 0);
        ship.Fit(hull: 0.001);
        // Make a hit lethal so this case measures sinking bookkeeping, independent of damage selection.
        var tuning = career.Rules.Tuning;
        var guns = tuning.Gunnery;
        var hullShot = guns.Shots[Shot.Round] with { Nothing = 0, Sails = 0, Guns = 0, Crew = 0 };
        career.Step(new Command.SetTuning(tuning with { Gunnery = guns with { Shots = new(guns.Shots) { [Shot.Round] = hullShot } } }));
        career.Step(new Command.CutClock(true), new Command.Engage(ship.Id, false));
        var standing = career.State.Standing[Nation.Spain];
        var pride = career.Company.Pride;
        for (var i = 0; i < 5 * World.TicksPerSecond && career.World.Engagement is not null; i++) career.Step(new Command.Fire());

        Assert.Equal(Fate.Sunk, ship.Fate);
        Assert.Null(career.World.Engagement);
        Assert.Equal(1, career.State.Deeds.Sunk);
        Assert.Equal(standing - career.Rules.Data.Standing.Sink, career.State.Standing[Nation.Spain]);
        Assert.Equal(pride + career.Rules.Data.Crew.Victory * 0.4, career.Company.Pride);
        career.Step();
        Assert.Equal(1, career.State.Deeds.Sunk);
    }

    [Fact]
    public void A_running_merchant_unloads_at_her_refuge_instead_of_her_original_destination()
    {
        var career = new Career(GameData.Rules, 7);
        career.LeavePort();
        career.State.Peace = double.MaxValue;
        var merchant = career.State.Vessels.First(v => v is { Nation: Nation.Spain, Trade: Trade.Merchant, Kind: "sloop" });
        career.State.Vessels.RemoveAll(v => v != merchant);
        var harbour = career.Rules.Chart.Places["santiago"];
        TrafficTests.Lay(career, merchant, harbour + new Vec2(40, 420), new Vec2(-60, -120), "baracoa");
        merchant.Cargo.Clear();
        merchant.Cargo[Good.Sugar] = 10;
        var refuge = career.State.Ports["santiago"];
        var destination = career.State.Ports["baracoa"];
        var (inSantiago, inBaracoa) = (refuge.Stores[Good.Sugar], destination.Stores[Good.Sugar]);
        var her = career.World.Find(merchant.Ship)!;
        her.Fit(guns: 2, crew: 12);
        career.Step(new Command.HoldWind(90, 1), new Command.Engage(her.Id, false));
        for (var i = 0; i < 60 * World.TicksPerSecond && !merchant.Lying; i++) career.Step(new Command.SetHelm(career.Player.Id, 0));
        Assert.Contains(career.Log, l => l.Text.Contains("reached the guns of Santiago"));
        Assert.True(merchant.Lying);
        Assert.Equal(("santiago", "santiago", harbour), (merchant.From, merchant.To, merchant.Position));
        Assert.Empty(merchant.Cargo);
        Assert.Equal(inSantiago + 10, refuge.Stores[Good.Sugar]);
        Assert.Equal(merchant.Name, refuge.Landings[Good.Sugar].Ship);
        Assert.Equal(inBaracoa, destination.Stores[Good.Sugar]);
        Assert.Null(career.World.Engagement);
    }

    [Fact]
    public void Her_countrymen_come_to_help_and_merchants_keep_clear()
    {
        var career = new Career(GameData.Rules, 7);
        career.LeavePort();
        career.State.Peace = double.MaxValue;
        career.State.Vessels.RemoveAll(v => v.Nation != Nation.England);
        var warship = career.State.Vessels.First(v => v.Trade == Trade.Warship);
        var merchants = career.State.Vessels.Where(v => v.Trade == Trade.Merchant).Take(2).ToArray();
        career.State.Vessels.RemoveAll(v => v != warship && !merchants.Contains(v));
        var at = new Vec2(-900, 0);
        TrafficTests.Lay(career, merchants[0], at, new Vec2(120, 0));
        TrafficTests.Lay(career, merchants[1], at, new Vec2(-250, 60));
        TrafficTests.Lay(career, warship, at, new Vec2(150, 260));
        career.Step(new Command.Engage(merchants[0].Ship, false));
        for (var i = 0; i < 60; i++) career.Step();
        Assert.Contains(career.World.Find(warship.Ship)!, career.World.Engagement!.Opponents);
        Assert.Contains(career.Log, l => l.Text.Contains("answers the"));
        Assert.True(career.World.Captains.First(c => c.Ship.Id == merchants[1].Ship).KeepingClear);
    }

    [Fact]
    public void Withdrawing_from_a_boarding_sets_the_ships_apart_with_time_to_think()
    {
        var career = Alongside(40, 38);
        career.Choose("broadside");
        career.Choose("third");
        while (career.Scene?.Now is { } now && now.Choices.Any(c => c.Key == "withdraw")) career.Choose("withdraw");
        if (career.Loss is not null || career.Spoils is not null) return; // the first rush can settle it
        var her = career.World.Engagement!.Opponents[0];
        Assert.True((her.Position - career.Player.Position).Length > 45);
        for (var i = 0; i < 6 * World.TicksPerSecond; i++) career.Step();
        Assert.Null(career.Scene);
    }

    [Fact]
    public void Damage_and_losses_show_in_the_odds_of_a_boarding()
    {
        double Odds(double crew, double hull)
        {
            var scene = Alongside(40, crew, hull).Scene!;
            return scene.Now!.Choices.First(c => c.Key == "broadside").Chance!.Value;
        }

        Assert.True(Odds(38, 1) < Odds(20, 1));
        Assert.True(Odds(38, 1) < Odds(38, 0.2));
    }

    [Fact]
    public void Reserves_stay_below_and_do_not_change_the_odds_at_the_rail()
    {
        var rating = GameData.Ships["sloop"].Crew;
        var ordinary = Alongside(rating, rating);
        var surplus = Alongside(rating + 8, rating + 12);
        var expected = ordinary.Scene!.Now!;
        var observed = surplus.Scene!.Now!;
        Assert.Contains("8 of your hands stay below", observed.Story);
        Assert.Equal(expected.Choices.Select(c => c.Chance), observed.Choices.Select(c => c.Chance));
    }

    [Fact]
    public void Enemies_can_board_you()
    {
        for (ulong seed = 1; seed < 30; seed++)
        {
            var scene = new Repel("Fancy", Side(30), Side(45), GameData.Boardings.Tuning, seed);
            while (scene.Now is { } now) scene.Choose(now.Choices[(int)seed % 3].Key);
            Assert.NotNull(scene.Result);
            Assert.InRange(scene.Result.YourLosses, 0, 29);
        }

        static BoardingSide Side(int crew) => new() { Crew = crew, Morale = 1, Officers = 1, Condition = 1, Guns = 0 };
        // Better odds for the stronger side.
        int Held(int mine, int theirs) => Enumerable.Range(1, 200).Count(s =>
        {
            var scene = new Repel("Fancy", Side(mine), Side(theirs), GameData.Boardings.Tuning, (ulong)s);
            while (scene.Now is not null) scene.Choose("hold");
            return scene.Result!.End == RepelEnd.ThrownBack;
        });
        Assert.True(Held(60, 40) > Held(40, 40) && Held(40, 40) > Held(25, 40));
    }

    /// <summary>A career with a boarding just opened against a merchant with this many men.</summary>
    private static Career Alongside(double mine, double hers, double hull = 1)
    {
        var career = new Career(GameData.Rules, 7);
        career.LeavePort();
        career.State.Peace = double.MaxValue;
        var prey = career.State.Vessels.First(v => v is { Trade: Trade.Merchant, Kind: "sloop" });
        career.State.Vessels.RemoveAll(v => v != prey);
        prey.Temper = "proud";
        TrafficTests.Lay(career, prey, new Vec2(-900, 0), new Vec2(60, 0));
        var her = career.World.Find(prey.Ship)!;
        career.Player.Fit(crew: mine);
        // Match morale so this checks boarding odds without a random surrender at contact.
        her.Morale = career.Player.Morale;
        her.Fit(hull: hull, crew: hers, guns: 12);
        career.Step(new Command.CutClock(true), new Command.Engage(her.Id, false));
        her.MoveTo(career.Player.Position + new Vec2(5, 0), career.Player.Heading, 5);
        for (var i = 0; i < 200 && career.Scene is null; i++) career.Step();
        Assert.True(career.Scene is Boarding, $"{career.Scene?.Title} {career.Spoils is not null} {her.Fate} {(her.Position - career.Player.Position).Length:0} m, {career.World.Engagement is not null}\n{string.Join('\n', career.Log.Select(l => l.Text))}");
        return career;
    }
}
