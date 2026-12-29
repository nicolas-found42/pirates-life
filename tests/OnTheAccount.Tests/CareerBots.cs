using System.Runtime.InteropServices;
using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

/// <summary>
/// A simple captain that plays a whole career with nothing but the choices a person has: helm, sail, guns, and the
/// buttons in port. It either trades honestly or takes other people's ships.
/// </summary>
public sealed class CareerBot(Career career, bool raids)
{
    private readonly List<Command> orders = [];
    private string bound = "";
    private Ship? prey;
    private long preySince;
    private string homeward = "";
    private string? unhelpfulPort;
    private double homewardSince, sailed, mustered;
    private int rounds;

    /// <summary>Nations it leaves alone, so that somewhere will still have it.</summary>
    public HashSet<Nation> Spares { get; init; } = [Nation.France];

    /// <summary>The crown it serves: it takes that nation's missions and ranks, and raids only its enemies.</summary>
    public Nation? Serves { get; init; }

    /// <summary>The flag it goes hunting under.</summary>
    public Ensign Flag { get; init; } = new(Colours.Own);
    public List<Mission> Took { get; } = [];
    public List<Nation> Captures { get; } = [];
    private bool Works => Serves is not null;

    /// <summary>Divides the plunder after this many months.</summary>
    public double VoyageMonths { get; init; } = 24;
    public bool Divides { get; init; } = true;
    public bool Eats { get; init; } = true;
    public List<string> Diary { get; } = [];
    public double Wealth => career.Company.Chest + career.Company.Fortune;

    /// <summary>Everything the career has earned, before anyone else's share of it.</summary>
    public double Earned { get; private set; }

    public void Play(double days)
    {
        var until = career.Day + days;
        while (career.Day < until && !career.FinishIfDue()) Turn();
    }

    public void Turn()
    {
        if (career.FinishIfDue()) return;
        career.AcknowledgeLoss();
        if (career.PardonPending && career.CanSave && career.Player.Fate == Fate.Afloat)
        {
            career.AnswerRoyalPardon(!raids || Serves == Nation.England || Spares.Contains(Nation.England));
            return;
        }
        if (career.Scene is FaceOff { Now: { } exchange } faceOff)
        {
            var open = exchange.Choices.Where(c => c.Closed is null).ToArray();
            var choice = open.FirstOrDefault(c => c.Key == "capture")
                ?? open.Where(c => c.Chance.HasValue).MaxBy(c => c.Chance)
                ?? open[(faceOff.Won + faceOff.Lost) % open.Length];
            career.Choose(choice.Key);
        }
        else if (career.Scene is { Now: { } step })
        {
            // Go in only with the odds, keep men back to cover a retreat, and use it when things turn sour.
            var open = step.Choices.Where(c => c.Closed is null).ToArray();
            SceneChoice? One(string key) => open.FirstOrDefault(c => c.Key == key);
            var rush = open.Where(c => c.Key is "broadside" or "bow" or "surprise").MaxBy(c => c.Chance);
            var pick = One("sheer") is { } sheer && rush!.Chance < 0.6 ? sheer
                : rush ?? One("most") ?? (One("press") is { Chance: < 0.42 } ? One("withdraw") : null)
                ?? open.Where(c => c.Chance is not null && c.Key is not ("terms" or "withdraw" or "reserve")).MaxBy(c => c.Chance) ?? open[0];
            career.Choose(pick.Key);
        }
        else if (career.Spoils is { } spoils) Plunder(spoils);
        else if (career.State.InPort is not null) Ashore();
        else Sail();
    }

    private void Plunder(Spoils spoils)
    {
        Captures.Add(spoils.Nation);
        career.TakeMen(spoils.Volunteers);
        if (career.DecidePrize(PrizeFate.Keep).Done) return;
        foreach (var good in Career.Goods.Reverse()) career.TakeCargo(good, 1000);
        career.DecidePrize(PrizeFate.Sink);
    }

    // Ashore

    private bool Fair(Nation nation) => !Spares.Contains(nation) && (Serves is not { } crown || crown == Nation.Pirates || career.Lawful(nation) || career.With(crown).Rank == 0 && career.ThoughtAtWar(crown, nation));

    /// <summary>Leaves a ship alone that is too much for it.</summary>
    private bool Manages(Mission offer) => offer.Kind is not (Errand.Hunt or Errand.Intercept) || career.ShipOf(offer) is { } her
        && her.Crew * 0.6 < Might(career.Player) * 1.1 && her.Guns < career.Player.Guns * 1.3;

    private void Report()
    {
        while (career.Here!.Nation == Serves && Serves != Nation.Pirates && career.AcceptHonour().Done) { }
        foreach (var mission in career.Orders.Where(m => m.Kind == Errand.Supply && career.CannotLand(m) is null).ToArray()) career.Land(mission);
    }

    private void TakeWork()
    {
        if (Errands.Any()) return;
        var offers = career.Offers.Where(o => o.For == Serves && !(o.Against is { } a && Spares.Contains(a))).ToArray();
        if (career.Player.Crew >= career.Flagship.Crew * 0.4)
            foreach (var offer in offers.Where(o => o.Kind is Errand.Hunt or Errand.Intercept or Errand.Escort or Errand.Blockade or Errand.Rescue or Errand.Envoy))
                if (Manages(offer) && career.Accept(offer).Done)
                {
                    Took.Add(offer);
                    return;
                }

        // The same patron may have freight even when there is no fight this crew can take on.
        foreach (var offer in offers.Where(o => o.Kind == Errand.Freight))
            if (career.Accept(offer).Done)
            {
                Took.Add(offer);
                return;
            }
    }

    private double Promised(Good good) => Errands.Where(m => m.Kind == Errand.Freight && m.Cargo == good).Sum(m => m.Tons);

    private void Ashore()
    {
        if (Works) Report();
        var before = Wealth;
        var here = career.State.InPort!;
        var home = career.Rules.Data.Towns[here].Yard > 0;
        foreach (var good in Career.Goods.Where(g => g != Good.Provisions))
            if (raids || career.SellPrice(here, good) > 0.8 * career.Rules.Data.Goods[good].Price)
            {
                var promised = Promised(good);
                if (promised == 0) career.Sell(good, 1000);
                else if (career.Company.Cargo[good] > promised) career.Sell(good, career.Company.Cargo[good] - promised);
            }
        var spare = Math.Floor(career.Company.Cargo[Good.Provisions] - Promised(Good.Provisions) - career.EatenAMonth * 6);
        if (spare >= 1 && career.SellPrice(here, Good.Provisions) > 0.8 * career.Rules.Data.Goods[Good.Provisions].Price)
            career.Sell(Good.Provisions, spare);
        if (home) foreach (var prize in career.State.Prizes.ToArray()) career.SellPrize(prize);
        Earned += Wealth - before;
        if (home && career.RepairCost > career.Flagship.Price * 0.05) career.Repair();
        if (Divides && career.MonthsOut >= VoyageMonths && career.Forecast().Chest > 500)
        {
            Diary.Add($"{career.Date}: divided {career.Company.Chest:0} after {career.MonthsOut:0} months, morale {career.Company.Morale:0}, each {career.EachHas:0} against {career.EachExpects:0}");
            career.Divide();
        }

        while (raids && career.Company.Morale < 45 && career.Company.Fortune > 300 && career.StandDrinks().Done) { }
        var wanted = raids ? career.Flagship.Crew : 16;
        if (career.Player.Crew < wanted) career.Recruit(wanted - (int)career.Player.Crew);
        if (Works) TakeWork();
        var months = raids ? 7 : 5;
        var food = months * career.EatenAMonth + Promised(Good.Provisions);
        if (Eats && career.Company.Cargo[Good.Provisions] < food) career.Buy(Good.Provisions, Math.Ceiling(food - career.Company.Cargo[Good.Provisions]));
        // A privateer can only order specialist ammunition after fitting the ship.
        if (raids && Works && home)
        {
            if (!career.Player.CanLoad(Shot.Chain)) career.FitShip(Fitting.ChainShot);
            if (!career.Player.CanLoad(Shot.Grape)) career.FitShip(Fitting.GrapeShot);
        }
        bound = raids ? "" : BestTrade(here);
        prey = null;
        (homeward, sailed, mustered) = ("", career.Day, career.Player.Crew);
        if (raids && career.State.Flag != Flag) career.Hoist(Flag);
        if (!career.LeavePort().Done)
        {
            foreach (var good in Career.Goods)
            {
                var spareCargo = career.Company.Cargo[good] - Promised(good);
                if (spareCargo > 0) career.Sell(good, Math.Min(5, spareCargo));
            }
            // An empty treasury or a trade refusal can leave the captain stuck
            // repeating the same visit without advancing the calendar.
            if (career.Retired) return;
            if (career.Laden > career.Hold + .01) career.JettisonExcessCargo();
            var departure = career.LeavePort();
            Assert.True(departure.Done || career.Retired, departure.Text);
        }
        unhelpfulPort = raids && Tired ? here : null;
    }

    /// <summary>The voyage that pays best for each day it takes, buying the goods for it.</summary>
    private string BestTrade(string here)
    {
        var chart = career.Rules.Chart;
        var market = career.State.Ports[here];
        var origin = chart.Places[here];
        var room = career.Room;
        var purse = career.Purse;
        Span<(double Tons, double Buy)> offers = stackalloc (double, double)[Career.Goods.Length];
        foreach (var g in Career.Goods)
        {
            var stock = market.Stores[g];
            var buy = career.BuyPrice(here, g);
            offers[(int)g] = (Math.Min(Math.Min(room, stock * 0.6), purse / buy), buy);
        }

        var (best, place, good) = (0.0, "", Good.Provisions);
        foreach (var to in chart.Map.Harbours.Keys)
        {
            if (to == here || !career.PortAllowsEntry(to)) continue;
            var days = 15 + (chart.Places[to] - origin).Length / 60;
            foreach (var g in Career.Goods)
            {
                var (tons, buy) = offers[(int)g];
                var gain = tons * (0.88 * career.SellPrice(to, g) - 1.1 * buy);
                if (gain / days > best) (best, place, good) = (gain / days, to, g);
            }
        }

        if (place == "") return chart.Map.Harbours.Keys.Where(k => k != here && career.PortAllowsEntry(k)).OrderBy(k => (k.Length * 7 + (int)career.Day) % 11).First();
        var before = Wealth;
        var bid = career.SellPrice(place, good) * 0.95;
        for (var i = 0; i < 200 && career.BuyPrice(here, good) < bid; i++)
            if (!career.Buy(good, 1).Done) break;
        Earned += Wealth - before;
        return place;
    }

    // At sea

    private void Sail()
    {
        orders.Clear();
        var (world, me) = (career.World, career.Player);
        if (world.Engagement is { } fight && fight.Opponents.Where(o => o.Fate != Fate.Sunk).MinBy(o => (o.Position - me.Position).Length) is { } her) Fight(me, her);
        else Cruise(me);
        career.Step(CollectionsMarshal.AsSpan(orders));
    }

    private IEnumerable<Mission> Errands => career.Orders.Where(m => m.State == Progress.Taken);

    /// <summary>Makes for wherever a mission leads. False when it is on the spot and there is nothing to do but look about.</summary>
    private bool Pursue(Ship me, Mission job)
    {
        var (world, chart) = (career.World, career.Rules.Chart);
        if (job.To == career.Offing && job.Kind is Errand.Envoy or Errand.Freight && career.EnterPort().Done) return true;
        var mark = career.Mark(job);
        var gap = (mark - me.Position).Length;
        if (job.Kind == Errand.Blockade && gap < 260 || gap < 60) return Loiter(me);
        if (gap < 700 && chart.Open(me.Position, mark)) Steer(me, Seamanship.BestHeading(world, me, (mark - me.Position).Bearing, reach: gap));
        else
            Steer(me, Seamanship.Pilot(world, chart, me, job.To));

        if (me.Sail != Sim.Sail.Full) orders.Add(new Command.SetSail(me.Id, Sim.Sail.Full));
        return true;
    }

    /// <summary>The waters it knows best: those off its own capital, or off the greatest haven.</summary>
    private Vec2 Base => career.Rules.Chart.Places[Serves is { } crown && crown != Nation.Pirates ? career.Capital(crown) : "tortuga"];

    private bool Loiter(Ship me)
    {
        if (me.Sail != Sim.Sail.Reduced) orders.Add(new Command.SetSail(me.Id, Sim.Sail.Reduced));
        orders.Add(new Command.SetHelm(me.Id, 0.6));
        return true;
    }

    private bool Tired => Works && career.Orders.Any(m => m.State == Progress.Done || m is { Kind: Errand.Rescue, Along: > 0 }) || Works && career.Day - sailed > 120 && !Errands.Any() || career.MonthsOfFood < (Works ? 3 : 1.6) || career.Player.Hull < 0.6 || career.Player.Sails < 0.6 || career.Player.Crew < Math.Min(career.Flagship.Crew * 0.25, Works ? mustered * 0.7 : 1000)
        || career.State.Prizes.Count >= 2 || career.Room < 15 || Divides && career.MonthsOut > VoyageMonths && career.Company.Chest > 500;

    /// <summary>What a crew is worth hand to hand.</summary>
    private static double Might(Ship ship) => ship.Crew * (0.5 + ship.Morale / 8);

    private void Cruise(Ship me)
    {
        var world = career.World;
        if (world.Tick % 10 != 0) return;
        // Deliver the entrusted cargo before filling the rest of the hold with prizes.
        if (raids && Errands.FirstOrDefault(m => m.Kind == Errand.Freight) is { } freight &&
            career.Player.Hull >= 0.6 && career.Player.Sails >= 0.6 && career.MonthsOfFood >= 1 && Pursue(me, freight)) return;
        if (raids && !Tired)
        {
            if (prey is null || career.VesselOf(prey) is null || world.Tick - preySince > 60 * 60)
            {
                prey = world.Ships.Where(s => career.VesselOf(s) is { } v && (v.Trade == Trade.Merchant && Fair(v.Nation) || Errands.Any(m => m.Vessel == v.Id && m.Kind != Errand.Escort) || v.Prey is not null && Errands.Any(m => m.Vessel == v.Prey)) && Might(s) < Might(me) * 1.2 && s.Guns < me.Guns * 1.4 && (s.Position - me.Position).Length < 800)
                    .MinBy(s => (s.Position - me.Position).Length);
                preySince = world.Tick;
            }

            if (prey is not null)
            {
                var gap = (prey.Position - me.Position).Length;
                if (gap < career.Rules.Tuning.Engagement.CommitRange * world.Clearness * 0.7) orders.Add(new Command.Engage(prey.Id, WithGunfire: false));
                Steer(me, Seamanship.BestHeading(world, me, (prey.Position + Vec2.FromBearing(prey.Heading, prey.Speed * Math.Min(8, gap / 30)) - me.Position).Bearing));
                return;
            }

            if (Errands.FirstOrDefault() is { } job && Pursue(me, job)) return;

            // Nothing in sight, so work along the passage where everyone has to pass.
            if (Works)
            {
                // Work the lanes outside the nearest ports that are fair game.
                var lanes = career.Rules.Data.Towns.Where(t => !t.Value.Haven && Career.Crowns.Contains(career.RulerOf(t.Key)) && Fair(career.RulerOf(t.Key))).Select(t => t.Key)
                    .OrderBy(k => (career.Rules.Chart.Places[k] - Base).Length).Take(4).ToArray();
                if (lanes.Length == 0) lanes = ["santiago", "portRoyal"];
                if (bound == "" || !career.Rules.Chart.Places.ContainsKey(bound) || (career.Rules.Chart.Places[bound] - me.Position).Length < 300) bound = lanes[rounds++ % lanes.Length];
            }
            else if (bound == "" || (career.Rules.Chart.Places[bound] - me.Position).Length < 90) bound = bound == "atlantic" ? "santiago" : bound == "santiago" ? "main" : "atlantic";
        }
        else if (raids)
        {
            prey = null;
            // If the latest call left us unfit to raid, commit to a different harbour
            // for supplies. The nearest one is still where we just cast off.
            if (Works || unhelpfulPort is not null)
            {
                if (homeward == "" || !career.PortAllowsEntry(homeward) || career.Day - homewardSince > 60)
                {
                    var tried = homeward;
                    var open = career.Rules.Chart.Map.Harbours.Keys.Where(k => k != tried && k != unhelpfulPort && career.PortAllowsEntry(k) && career.Rules.Data.Towns[k].Yard > 0).ToArray();
                    var own = Works && tried == "" ? open.Where(k => career.RulerOf(k) == Serves).ToArray() : [];
                    homeward = (own.Length > 0 ? own : open).MinBy(k => career.Rules.Chart.StillToSail(k, me.Position))
                        ?? career.Rules.Chart.Map.Harbours.Keys.Where(k => k != unhelpfulPort && career.PortAllowsEntry(k))
                            .MinBy(k => career.Rules.Chart.StillToSail(k, me.Position)) ?? "";
                    homewardSince = career.Day;
                }

                bound = homeward;
            }
            else bound = career.Rules.Chart.Map.Harbours.Keys.Where(k => career.PortAllowsEntry(k) && career.Rules.Data.Towns[k].Yard > 0).MinBy(k => career.Rules.Chart.StillToSail(k, me.Position))!;
        }

        if (bound == "") bound = career.Rules.Chart.Map.Harbours.Keys.Where(k => career.PortAllowsEntry(k)).MinBy(k => career.Rules.Chart.StillToSail(k, me.Position))!;
        if (bound == career.Offing && career.EnterPort().Done) return;
        Steer(me, Seamanship.Pilot(world, career.Rules.Chart, me, bound));
        var sail = world.Weather!.HarmAt(me.Position) > 0.1 ? Sim.Sail.Reduced : Sim.Sail.Full;
        if (me.Sail != sail) orders.Add(new Command.SetSail(me.Id, sail));
    }

    private void Steer(Ship me, double heading) => orders.Add(new Command.SetHelm(me.Id, Angles.Wrap180(heading - me.Heading) / 20));

    private void Fight(Ship me, Ship her)
    {
        var world = career.World;
        var gap = (her.Position - me.Position).Length;
        if (!raids)
        {
            // Run for it, into port if there is one.
            if (career.Offing is { } port && career.PortAllowsEntry(port) && career.EnterPort().Done) return;
            if (world.Tick % 10 == 0) Steer(me, Seamanship.BestHeading(world, me, (me.Position - her.Position).Bearing, 0.9));
            if (me.Ready && world.Bears(me, her) && gap < 110) orders.Add(new Command.Fire());
            if (me.Shot != Shot.Chain && me.CanLoad(Shot.Chain)) orders.Add(new Command.LoadShot(me.Id, Shot.Chain));
            return;
        }

        var tuning = world.Tuning.Gunnery;
        var shot = her.Sails > 0.5 ? Shot.Chain : Shot.Grape;
        if (!me.CanLoad(shot)) shot = Shot.Round;
        var range = shot == Shot.Grape ? 60 : 100;
        var board = her.Fate == Fate.Struck || her.Sails < 0.6 && Might(me) > Might(her) * 1.4;
        if (world.Tick % 15 == 0)
        {
            var meet = her.Position + Vec2.FromBearing(her.Heading, her.Speed * Math.Min(6, gap / me.Class.Speed));
            Steer(me, board ? Seamanship.BestHeading(world, me, (meet - me.Position).Bearing)
                : me.Ready && Seamanship.WellPlaced(me, her) && gap < Math.Min(range * 1.4, tuning.Shots[shot].Range * 0.85) ? Seamanship.LineUp(world, me, her)
                : Seamanship.FightHeading(world, me, her, range, 1));
        }

        if (me.Shot != shot) orders.Add(new Command.LoadShot(me.Id, shot));
        if (her.Fate == Fate.Afloat && me.Ready && gap < tuning.Shots[shot].Range * 0.9 && world.Bears(me, her)) orders.Add(new Command.Fire());
    }
}
