using OnTheAccount.Sim;

internal static partial class Probe
{
    private static void FinalCommerce()
    {
        FleetCommand();
        SeaFleet();
        CaptureSettlement();
        YardPrices();
        CrewChoices();
        MarketAndCompanyEdges();
    }

    private static Prize Commission(Career c, string name, Job job, string kind = "sloop")
    {
        var type = c.Rules.Ships[kind];
        var prize = new Prize { Name = name, Kind = kind, Hull = 1, Sails = 1, Guns = type.Guns, Ship = -1, Crew = type.Crew / 2 };
        c.State.Prizes.Add(prize);
        var officer = Hire(c, job);
        officer.Loyalty = 100;
        Require(c.Assign(prize, officer));
        return prize;
    }

    private static void FleetCommand()
    {
        var c = Start(3);
        Require(Call(c, "portRoyal"));
        c.Company.Fortune = 5000;
        var trading = Commission(c, "Sea Lark", Job.Navigator);
        var guarding = Commission(c, "Coast Keeper", Job.Carpenter);
        for (var i = 0; i < 3; i++) Attach(c).Name = $"Reserve {i}";
        var destination = c.CruiseDestinations(CruiseTask.Trade).First();
        Require(c.DispatchPrize(trading, CruiseTask.Trade, destination));
        var cruise = c.State.Cruises.Single();
        var posted = c.FleetCount == 6 && c.Aboard(Job.Navigator) is null;
        var early = !c.RejoinCruise(cruise).Done;
        var position = cruise.Position;
        c.Pass(2);
        var moved = cruise.Position != position;

        Require(c.LeavePort());
        var cove = Career.Coves[0];
        c.Stand(c.Rules.Chart.Aim(cove.Mark), 0);
        Require(c.FoundHideout(cove));
        Require(c.OrderHideoutGuard(guarding));
        bool counted = c.FleetCount == 6 && c.State.Cruises.Count == 1 && c.HideoutGuards.Count() == 1;
        Require(c.LeaveHideout());
        var prey = c.State.Vessels.First(vessel => vessel.Nation == Nation.Spain && vessel.Trade == Trade.Merchant);
        var hull = Lay(c, prey, new Vec2(400, -1000), new Vec2(155, 0));
        c.Player.Fit(crew: c.Flagship.MinCrew + hull.Class.MinCrew + 20);
        c.Take(hull);
        var captureExposure = c.HideoutExposure;
        var blocked = !c.DecidePrize(PrizeFate.Keep).Done;
        Require(c.DecidePrize(PrizeFate.LetGo));
        Check("COM-001.trade.detached_commands_count", new { counted, blocked, stillSix = c.FleetCount == 6 },
            new { counted = true, blocked = true, stillSix = true },
            "Travel with three prizes, a dispatched trading ship and a hideout guard. Attempt to add a seventh hull with spare crew.");
        Invariant("COM-007.trade.release_exposes_cove", Math.Round(c.HideoutExposure - captureExposure, 8),
            Math.Round(10 * (1.35 - cove.Secrecy * .15), 8), "Release a real captured ship with an established cove. Measure additional exposure after the capture itself.");
        for (int days = 0; days < 365 && cruise.Phase != CruisePhase.Waiting; days++) c.Pass(1);
        Require(Call(c, cruise.Port));
        var chest = c.Company.Chest;
        var fees = cruise.Earnings;
        Require(c.RejoinCruise(cruise));
        Invariant("COM-006.trade.trade_cruise_returns", new
        {
            posted, early, moved,
            paidAfterRejoining = c.Company.Chest == chest + fees && fees > 0,
            sameCommand = c.State.Prizes.Contains(trading),
            noDoubleCollection = !c.RejoinCruise(cruise).Done
        }, new { posted = true, early = true, moved = true, paidAfterRejoining = true, sameCommand = true, noDoubleCollection = true },
            "Actually dispatch a trade cruise, observe movement and wait until return, then rejoin the commanded ship for one payout.");
    }

    private static void SeaFleet()
    {
        var c = Start();
        var prize = Commission(c, "Firing tender", Job.Boatswain);
        var uncommanded = Attach(c);
        Require(c.LeavePort());
        var at = new Vec2(400, -1000);
        var vessel = c.State.Vessels.First(v => v.Nation == Nation.Spain && v.Trade == Trade.Merchant);
        var enemy = Lay(c, vessel, at, new Vec2(155, 0));
        var follower = c.World.Find(prize.Ship)!;
        follower.MoveTo(at + new Vec2(-90, 30), 0, 0);
        c.Step(new Command.Engage(enemy.Id, true), new Command.CutClock(true));
        Require(c.OrderPrize(prize, FleetOrder.Attack, enemy));
        var commanded = c.World.Engagement?.Allies.Contains(follower) == true;
        var refused = !c.OrderPrize(uncommanded, FleetOrder.Attack, enemy).Done;
        follower.MoveTo(enemy.Position + new Vec2(-85, 0), 0, 0);
        follower.Prepare(Shot.Round);
        enemy.UnderWay(0);
        c.Step();
        Invariant("COM-005.trade.escort_attack_order", new
        {
            commanded, refused,
            fired = c.World.Events.Any(e => e is WorldEvent.BroadsideFired shot && shot.By == follower),
            target = prize.Target == enemy.Id
        }, new { commanded = true, refused = true, fired = true, target = true },
            "Nearby officer-led escort joins battle, accepts an attack target and fires a broadside. Uncommanded escort cannot take the order.");

        c = Start();
        prize = Attach(c);
        Require(c.LeavePort());
        var target = new Vec2(1200, 3000);
        c.Stand(target, 0);
        c.State.Wake.Clear();
        c.State.Wake.Add(target);
        c.Step(new Command.CutClock(true), new Command.HoldWind(0, 0));
        var atDistance = new[] { 69, 71 }.Select(distance =>
        {
            var normal = Reload(c);
            var motionOnly = Reload(c);
            foreach (var run in new[] { normal, motionOnly })
            {
                var ship = run.World.Find(prize.Ship)!;
                ship.Fit(sails: 0);
                ship.MoveTo(target + new Vec2(distance, 0), 0, 0);
            }
            var calm = new Command.HoldWind(0, 0);
            normal.Step(calm);
            motionOnly.World.Step([calm]);
            return motionOnly.World.Find(prize.Ship)!.Position.X - normal.World.Find(prize.Ship)!.Position.X;
        }).ToArray();
        Invariant("COM-004.trade.tow_across_threshold", new { inside = Math.Abs(atDistance[0]) < 1e-8, outside = atDistance[1] > 1e-8 },
            new { inside = true, outside = true },
            "Dismasted prize at 69 m or 71 m from a fixed station in calm water. Compare a game tick with a matched world-only tick to isolate towing from ordinary hull motion.");
    }

    private static (Career Career, Vessel Vessel, Ship Hull) TakeFixture(string kind = "brigantine", bool damaged = false)
    {
        var c = Start();
        Require(c.LeavePort());
        var vessel = c.State.Vessels.First(v => v.Nation == Nation.Spain && v.Trade == Trade.Merchant);
        vessel.Kind = kind;
        vessel.Cargo.Clear();
        vessel.Cargo[Good.Sugar] = 10;
        vessel.Cargo[Good.Tobacco] = 6;
        vessel.Gold = 145;
        var hull = Lay(c, vessel, new Vec2(400, -1000), new Vec2(155, 0));
        if (damaged) hull.Fit(hull: .5, sails: .5);
        c.Take(hull);
        return (c, vessel, hull);
    }

    private static void CaptureSettlement()
    {
        var minima = new List<int>();
        foreach (var damaged in new[] { false, true })
        {
            var (c, _, hull) = TakeFixture("ship_of_the_line", damaged);
            var needed = hull.Class.MinCrew;
            c.Player.Fit(crew: c.Flagship.MinCrew + needed - 1);
            var below = !c.DecidePrize(PrizeFate.Keep).Done;
            c.Player.Fit(crew: c.Flagship.MinCrew + needed);
            Require(c.DecidePrize(PrizeFate.Keep));
            minima.Add(below ? (int)(c.Men - c.Player.Crew) : -1);
        }
        Check("COM-003.trade.damaged_prize_staffing", minima, new[] { 24, 40 },
            "Capture a sound ship of the line and one with 50% hull and rig damage. The PC bound uses the audited staffing rule at difficulty index zero.",
            new[] { 16, 16 });

        var sink = TakeFixture();
        var red = TakeFixture();
        red.Career.State.Flag = new Ensign(Colours.Red);
        var ordinaryFear = sink.Career.State.Renown.Fear;
        var redFear = red.Career.State.Renown.Fear;
        Require(sink.Career.DecidePrize(PrizeFate.Sink));
        Require(red.Career.DecidePrize(PrizeFate.NoQuarter));
        Invariant("COM-008.trade.no_quarter_reputation", new
        {
            moreFear = red.Career.State.Renown.Fear - redFear > sink.Career.State.Renown.Fear - ordinaryFear,
            lowerWord = red.Career.State.Renown.Word < sink.Career.State.Renown.Word,
            lowerStanding = red.Career.State.Standing[Nation.Spain] < sink.Career.State.Standing[Nation.Spain],
            bothLost = !red.Career.State.Vessels.Contains(red.Vessel) && !sink.Career.State.Vessels.Contains(sink.Vessel)
        }, new { moreFear = true, lowerWord = true, lowerStanding = true, bothLost = true },
            "Matched captures resolved by ordinary scuttling or No Quarter, comparing the actual fate and reputational consequences.");

        var mixed = TakeFixture();
        var m = mixed.Career;
        m.Company.Cargo[Good.Provisions] = m.Hold - 8;
        Require(m.TakeCargo(Good.Sugar, 10));
        var filled = m.Room == 0;
        var otherBlocked = !m.TakeCargo(Good.Tobacco, 6).Done;
        Require(m.TakeCargo(Good.Sugar, -3));
        Require(m.TakeCargo(Good.Tobacco, 6));
        Invariant("COM-069.trade.mixed_prize_hold_limit", new
        {
            filled, otherBlocked, sugar = m.Company.Cargo[Good.Sugar],
            tobacco = m.Company.Cargo[Good.Tobacco], full = m.Room == 0
        }, new { filled = true, otherBlocked = true, sugar = 5, tobacco = 3, full = true },
            "Transfer real mixed prize cargo at the hold limit. Put three tons back and use the freed space for another commodity.");
        var kept = TakeFixture();
        var captain = kept.Career;
        var gold = captain.Spoils!.Gold;
        var immediate = captain.Company.Chest;
        var startSugar = captain.Company.Cargo[Good.Sugar];
        Require(captain.TakeCargo(Good.Sugar, 3));
        Require(captain.DecidePrize(PrizeFate.Keep));
        Invariant("COM-069.trade.keep_remaining_stores", captain.Company.Cargo[Good.Sugar] - startSugar, 10d,
            "A kept hull transfers its remaining sugar once, including three tons already moved manually.");
        Invariant("COM-104.trade.immediate_settlement", gold == 145 && immediate == gold, true,
            "An actual capture immediately records a 145-peso award and it is present in the chest before the hull decision.");
    }

    private static void YardPrices()
    {
        var c = Start();
        Require(Call(c, "portRoyal"));
        var p = Attach(c);
        p.Hull = p.Sails = 1;
        var pristine = c.Fetches(p);
        p.Fittings.Add(Fitting.Hammocks);
        var fitted = c.Fetches(p);
        p.Hull = .5;
        p.Sails = .6;
        var damaged = c.Fetches(p);
        var chest = c.Company.Chest;
        Require(c.SellPrize(p));
        Invariant("COM-015.trade.resale_condition", new { pristine, fitted, damaged, paid = c.Company.Chest - chest },
            new { pristine = 990, fitted = 990, damaged = 683, paid = 683 },
            "Same brigantine quoted sound, fitted and damaged, followed by an actual sale at the damaged value.");

        c = Start();
        Require(Call(c, "portRoyal"));
        Require(Call(c, "portDePaix"));
        c.Company.Fortune = 5000;
        var choices = new[] { Fitting.ChainShot, Fitting.StrongFrames };
        var quoted = choices.Select(kind => c.FittingCost(kind)).ToArray();
        var elapsed = new List<double>();
        foreach (var kind in choices)
        {
            var day = c.Day;
            Require(c.FitShip(kind));
            elapsed.Add(c.Day - day);
        }
        Invariant("COM-016.trade.fitting_cost_and_time", new
        {
            structuralCostsMore = quoted[1] > quoted[0] && quoted[0] > 0,
            elapsed,
            settled = c.Company.Fortune == 5000 - quoted.Sum()
        }, new { structuralCostsMore = true, elapsed = new[] { 1, 5 }, settled = true },
            "Buy chain shot and strong frames from the same yard. Verify order differences and measure paid personal fortune and game days.");

        c = Start();
        Require(Call(c, "portRoyal"));
        var oldFlag = c.State.Flagship;
        p = Attach(c);
        var initial = !c.State.Prizes.Any(prize => prize.Name == oldFlag);
        Require(c.ShiftFlag(p));
        var old = c.State.Prizes.Single(prize => prize.Name == oldFlag);
        Require(c.SellPrize(old));
        Invariant("COM-067.trade.sell_former_flagship", initial && c.State.Flagship != oldFlag && c.State.Prizes.Count == 0,
            true, "The active flagship has no prize slot. Shift the flag at the yard and sell the former flagship through the ordinary prize sale.");
    }

    private static void CrewChoices()
    {
        var c = Start();
        var p = Attach(c);
        var prior = c.Men;
        var initial = c.Player.Crew;
        var rejectsMin = !c.SetPrizeCrew(p, c.Rules.Ships[p.Kind].MinCrew - 1).Done;
        Require(c.SetPrizeCrew(p, (int)c.PrizeCrew(p) + 5));
        var loaded = Reload(c);
        Invariant("COM-038.trade.manual_hands_transfer", new
        {
            rejectsMin,
            sameCompany = c.Men == prior,
            removeFive = c.Player.Crew == initial - 5,
            prizeCrew = loaded.PrizeCrew(loaded.State.Prizes.Single())
        }, new { rejectsMin = true, sameCompany = true, removeFive = true, prizeCrew = 17 },
            "Transfer five real hands in port after rejecting a below-minimum assignment and reopen the fleet from its save.");

        c = Start();
        var willing = c.Willing;
        c.World.Skip(3650);
        c.State.Calendar = (int)c.Day;
        c.State.Moved = c.Day;
        Invariant("COM-035.trade.career_age_turnout", c.Willing == willing && willing > 0, true,
            "Compare actual recruiting readiness with all input state matched, after jumping the calendar ahead by ten years.");

        c = Start();
        c.Player.Fit(crew: 12);
        c.Company.Morale = 10;
        c.Company.Grief = 40;
        var had = c.Player.Crew;
        Require(c.LeavePort());
        var leftWith = c.Player.Crew;
        Require(Call(c, "tortuga"));
        var returned = c.Player.Crew;
        Invariant("COM-045.trade.small_crew_desertion", returned < had && returned >= c.Flagship.MinCrew, true,
            "Low-morale twelve-hand flagship visits a major port and suffers real desertion above the sailing minimum.");
        Invariant("COM-108.trade.arrival_roll_call", leftWith == had && returned < leftWith, true,
            "Read the crew immediately after departing and immediately after arrival finishes its roll call.");

        c = Start();
        var boatswain = Hire(c, Job.Boatswain);
        boatswain.Skill = 2;
        p = Attach(c);
        Require(c.LeavePort());
        c.Step();
        var effects = c.Player.Effects;
        var boarding = c.BoardingFactor;
        Require(Call(c, "tortuga"));
        Require(c.Assign(p, boatswain));
        Require(c.LeavePort());
        c.Step();
        Invariant("COM-064.trade.boatswain_aboard_only", new[]
        {
            Math.Round(boarding / c.BoardingFactor, 6), Math.Round(effects.SailWork / c.Player.Effects.SailWork, 6)
        }, new[] { 1.12, 1.2 }, "Observe the skill-two boatswain's boarding and actual installed sail-work effects aboard and after assignment away.");
    }

    private static void MarketAndCompanyEdges()
    {
        {
            var c = Start();
            var rates = new[] { "portRoyal", "havana" }.Select(port =>
            {
                var store = c.Rules.Data.Towns[port].Stores[Good.Sugar];
                c.State.Ports[port].Stores[Good.Sugar] = store.Usual * .7;
                c.State.Ports[port].RaidUntil[Good.Sugar] = 0;
                return c.Ask(port, Good.Sugar).Buy;
            }).ToArray();
            Invariant("COM-023.trade.equal_relative_supply", rates[1] - rates[0], 0d,
                "Two different crown towns at the same relative sugar stock and no raid or treaty modifiers.", 1e-8);
        }

        {
            var c = Start();
            c.Company.Fortune = 6000;
            var commanded = Commission(c, "On orders", Job.Navigator);
            foreach (var job in new[] { Job.Carpenter, Job.Surgeon, Job.Sailmaker, Job.Cooper, Job.Cook })
                Hire(c, job);
            var profile = c.Rules.Data.Officers.Roster.Single(pair => pair.Value.Job == Job.Quartermaster && !pair.Value.Passenger);
            Require(Call(c, profile.Value.HireAt));
            var candidate = c.Candidates.Single(o => o.Id == profile.Key);
            var before = c.Purse;
            var rejected = !c.RecruitOfficer(candidate).Done;
            var loaded = Reload(c);
            Invariant("COM-055.trade.full_roster_away_command", new
            {
                rejected, noCharge = c.Purse == before,
                roster = loaded.State.Officers.Count,
                flagship = loaded.State.Officers.Count(loaded.IsAboard),
                commanded = loaded.State.Prizes.Any(prize => prize.Name == commanded.Name && loaded.Skipper(prize)?.Job == Job.Navigator)
            }, new { rejected = true, noCharge = true, roster = 6, flagship = 5, commanded = true },
                "A commanded prize leaves its specialist in the six-slot roster. A qualified seventh candidate cannot be hired.");
        }

        {
            var c = Start();
            var grizzled = Hire(c, Job.Quartermaster);
            grizzled.Loyalty = 7;
            grizzled.WarnedUntil = 90;
            var second = Hire(c, Job.Surgeon);
            second.Loyalty = 15;
            second.WarnedUntil = 90;
            var copper = Attach(c);
            copper.Name = "Copper";
            c.State.Prizes.Add(new Prize { Name = "Ivory", Kind = "frigate", Hull = 1, Sails = 1, Guns = 12, Ship = -1, Crew = 20 });
            Commission(c, "Gold", Job.Boatswain, "large_frigate");
            c.Player.Fit(crew: 50);
            c.Company.Chest = 2000;
            Require(c.LeavePort());
            c.Company.Morale = 5;
            c.Company.Grief = 40;
            c.Company.Began = c.Day - 1500;
            c.Pass(2);
            var story = c.Scene?.Now?.Story ?? throw new InvalidOperationException("No mutiny when checking priority.");
            c.Choose("go");
            var saved = Reload(c);
            Invariant("COM-046.trade.mutiny_target_selection", new
            {
                lowestLoyalty = story.Contains(grizzled.Name) && !story.Contains(second.Name),
                highestUncommanded = story.Contains("Ivory") && saved.State.Prizes.All(prize => prize.Name != "Ivory"),
                commandedSpared = saved.State.Prizes.Any(prize => prize.Name == "Gold"),
                cheaperSpared = saved.State.Prizes.Any(prize => prize.Name == "Copper")
            }, new { lowestLoyalty = true, highestUncommanded = true, commandedSpared = true, cheaperSpared = true },
                "An actual low-morale mutiny chooses one of two warned officers and one of three prizes. Let the mutineers leave before reloading.");
        }

        {
            var c = Start();
            var prize = Attach(c);
            c.Player.Fit(crew: 15);
            Require(c.LeavePort());
            c.Step();
            var escort = c.World.Find(prize.Ship)!;
            escort.MoveTo(c.Player.Position + new Vec2(30, 0), c.Player.Heading, 0);
            var available = c.QuotePrizeDisposal(prize, sale: false).HoldAfter;
            c.Company.Cargo[Good.Provisions] = available - 5;
            c.Company.Cargo[Good.Sugar] = 4;
            c.Company.Cargo[Good.Luxuries] = 4;
            var plan = c.CargoToShed(3);
            var food = c.Company.Cargo[Good.Provisions];
            Require(c.ScuttlePrize(prize));
            Invariant("COM-070.trade.jettison_priority", new
            {
                plan = plan.Single().Good.ToString(),
                sugar = c.Company.Cargo[Good.Sugar],
                protectedFood = c.Company.Cargo[Good.Provisions] == food,
                luxuries = c.Company.Cargo[Good.Luxuries],
                balanced = c.Laden <= c.Hold
            }, new { plan = "Sugar", sugar = 1, protectedFood = true, luxuries = 4, balanced = true },
                "Actually scuttle a travelling prize with three tons of resulting overflow. Cheapest nonfood cargo absorbs the entire jettison.");
        }
    }
}
