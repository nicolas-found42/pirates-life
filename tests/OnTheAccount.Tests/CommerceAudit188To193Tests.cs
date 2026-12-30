using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class CommerceAudit188To193Tests
{
    private static Career Start(ulong seed = 7)
    {
        var career = new Career(GameData.Rules, seed);
        career.State.Peace = double.MaxValue;
        return career;
    }

    private static Career Reload(Career career) => Career.Load(career.Rules, career.Save(), "Commerce audit 188-193");

    private static Reply Call(Career career, string port)
    {
        if (career.State.InPort == port) return Reply.Yes("Already here.");
        if (!career.AtSea) Assert.True(career.LeavePort().Done);
        career.Player.MoveTo(GameData.Chart.Places[port], 0, 0);
        return career.EnterPort();
    }

    private static Officer Hire(Career career, Job job)
    {
        var (id, entry) = career.Rules.Data.Officers.Roster.First(pair => pair.Value.Job == job);
        var officer = new Officer { Id = id, Name = entry.Name, Job = job, Temperament = entry.Temperament, Loyalty = 100 };
        career.State.Officers.Add(officer);
        return officer;
    }

    private static Prize Attach(Career career, string name = "Dryad", string kind = "brigantine", double hull = .5, double sails = .6, int guns = 8, double crew = 12)
    {
        var prize = new Prize { Name = name, Kind = kind, Hull = hull, Sails = sails, Guns = guns, Ship = -1, Crew = crew };
        career.State.Prizes.Add(prize);
        return prize;
    }

    private static Ship Lay(Career career, Vessel vessel, Vec2 at, Vec2 apart)
    {
        career.Player.MoveTo(at, 90, 5);
        if (vessel.Ship >= 0) career.World.Find(vessel.Ship)!.MoveTo(at + apart, 90, 5);
        else
        {
            vessel.Lying = false;
            vessel.Position = at + apart;
            vessel.Way = career.Rules.Chart.RouteFrom(vessel.Position, vessel.To);
            vessel.Along = 0;
        }
        career.State.UntilLooked = 0;
        career.Step();
        var hull = career.World.Find(vessel.Ship) ?? throw new InvalidOperationException("Fixture ship did not spawn.");
        hull.MoveTo(at + apart, 90, 5);
        return hull;
    }

    private static (Career Career, Vessel Vessel, Ship Hull) TakeFixture(string kind = "brigantine", bool damaged = false, double gold = 145, ulong seed = 7)
    {
        var c = Start(seed);
        Assert.True(c.LeavePort().Done);
        var vessel = c.State.Vessels.First(v => v.Nation == Nation.Spain && v.Trade == Trade.Merchant);
        vessel.Kind = kind;
        vessel.Cargo.Clear();
        vessel.Cargo[Good.Provisions] = 4;
        vessel.Cargo[Good.Sugar] = 10;
        vessel.Cargo[Good.Tobacco] = 6;
        vessel.Cargo[Good.Luxuries] = 3;
        vessel.Gold = gold;
        var hull = Lay(c, vessel, new Vec2(400, -1000), new Vec2(155, 0));
        if (damaged) hull.Fit(hull: .5, sails: .5);
        c.Take(hull);
        return (c, vessel, hull);
    }

    private static Dictionary<Good, int> FullPrices(Career career, params (Good Good, int Price)[] overrides)
    {
        var map = Career.Goods.ToDictionary(g => g, g => (int)Math.Round(career.Rules.Data.Goods[g].Price));
        foreach (var (good, price) in overrides) map[good] = price;
        return map;
    }

    private static Settlement VisitSettlement(Career career, SettlementKind kind)
    {
        if (!career.AtSea) Assert.True(career.LeavePort().Done);
        var site = career.Settlements.First(s => s.Kind == kind);
        career.Stand(career.Rules.Chart.Aim(site.Mark), 0);
        Assert.True(career.VisitSettlement(site).Done);
        return site;
    }

    // ==================== ISSUE #188 ====================

    [Fact]
    public void Issue188_Crit1_SixCommandSlots_DetachedCruise_HideoutGuard_And_EscortInBattle()
    {
        var c = Start(3);
        Assert.True(Call(c, "portRoyal").Done);
        c.Company.Fortune = 5000;

        var trading = Attach(c, "Sea Lark", "sloop", 1, 1, 12, 24);
        Assert.True(c.Assign(trading, Hire(c, Job.Navigator)).Done);
        var guarding = Attach(c, "Coast Keeper", "sloop", 1, 1, 12, 24);
        Assert.True(c.Assign(guarding, Hire(c, Job.Carpenter)).Done);
        var escort = Attach(c, "Escort One", "sloop", 1, 1, 12, 24);
        Assert.True(c.Assign(escort, Hire(c, Job.Boatswain)).Done);
        var spare = Attach(c, "Spare Two", "sloop", 1, 1, 12, 12);

        // 1 flagship + 4 prizes = 5 slots. Dispatch 1 on trade cruise -> still 5 slots.
        var dest = c.CruiseDestinations(CruiseTask.Trade).First();
        Assert.True(c.DispatchPrize(trading, CruiseTask.Trade, dest).Done);
        var cruise = Assert.Single(c.State.Cruises);
        Assert.Equal(5, c.FleetCount);

        // Found hideout and post guard -> still 5 slots (1 flag + 2 alongside + 1 cruise + 1 guard).
        Assert.True(c.LeavePort().Done);
        var cove = Career.Coves[0];
        c.Stand(c.Rules.Chart.Aim(cove.Mark), 0);
        Assert.True(c.FoundHideout(cove).Done);
        Assert.True(c.OrderHideoutGuard(guarding).Done);
        Assert.Equal(5, c.FleetCount);
        Assert.True(c.LeaveHideout().Done);

        // Officer-led escort within help range joins battle and accepts Attack; uncommanded prize refused.
        var at = new Vec2(400, -1000);
        var prey = c.State.Vessels.First(v => v.Nation == Nation.Spain && v.Trade == Trade.Merchant);
        var enemy = Lay(c, prey, at, new Vec2(155, 0));
        var escortHull = c.World.Find(escort.Ship)!;
        escortHull.MoveTo(at + new Vec2(-90, 30), 0, 0);
        c.Step(new Command.Engage(enemy.Id, true), new Command.CutClock(true));
        Assert.Contains(escortHull, c.World.Engagement!.Allies);
        Assert.True(c.OrderPrize(escort, FleetOrder.Attack, enemy).Done);
        Assert.False(c.OrderPrize(spare, FleetOrder.Attack, enemy).Done); // Negative control: uncommanded cannot take orders.

        // Capture fills the 6th slot cleanly, then a 7th capture is blocked by the 6-slot cap.
        c.Player.Fit(crew: c.Flagship.MinCrew + enemy.Class.MinCrew + 20);
        c.Take(enemy);
        Assert.Null(c.CannotKeep);
        Assert.True(c.DecidePrize(PrizeFate.Keep).Done);
        Assert.Equal(6, c.FleetCount);

        var secondPrey = c.State.Vessels.First(v => v.Nation == Nation.Spain && v.Trade == Trade.Merchant && v.Id != prey.Id);
        var secondHull = Lay(c, secondPrey, new Vec2(400, -1000), new Vec2(155, 0));
        c.Player.Fit(crew: c.Flagship.MinCrew + secondHull.Class.MinCrew + 20);
        c.Take(secondHull);
        Assert.NotNull(c.CannotKeep);
        Assert.Contains("hideout guards", c.CannotKeep!, StringComparison.OrdinalIgnoreCase);
        Assert.False(c.DecidePrize(PrizeFate.Keep).Done); // Negative control: 7th ship blocked.
        Assert.Equal(6, c.FleetCount);
        Assert.True(c.DecidePrize(PrizeFate.LetGo).Done);

        // Detached cruise recall branch on a separate copy + full completion/rejoin branch on main copy.
        var recallCopy = Reload(c);
        var recallCruise = Assert.Single(recallCopy.State.Cruises);
        recallCopy.Player.MoveTo(recallCopy.CruisePosition(recallCruise) + new Vec2(20, 0), 0, 0);
        Assert.Null(recallCopy.CannotRecall(recallCruise));
        Assert.True(recallCopy.RecallCruise(recallCruise).Done);
        Assert.Equal(CruisePhase.Homeward, recallCruise.Phase);

        for (var day = 0; day < 365 && cruise.Phase != CruisePhase.Waiting; day++) c.Pass(1);
        Assert.Equal(CruisePhase.Waiting, cruise.Phase);
        Assert.True(Call(c, cruise.Port).Done);
        var chestBefore = c.Company.Chest;
        var expectedEarnings = cruise.Earnings;
        Assert.True(c.RejoinCruise(cruise).Done);
        Assert.Equal(chestBefore + expectedEarnings, c.Company.Chest, 8);
        Assert.False(c.RejoinCruise(cruise).Done); // Negative control: no double rejoin/payout.
        Assert.Equal(6, c.FleetCount);
    }

    [Fact]
    public void Issue188_Crit2_MissingHands_VolunteerForecast_DamagedShipOfTheLine_And_Towing()
    {
        foreach (var damaged in new[] { false, true })
        {
            var (c, _, hull) = TakeFixture("ship_of_the_line", damaged);
            Assert.Equal(16, hull.Class.MinCrew);
            // 1 hand short of combined minimum.
            c.Player.Fit(crew: c.Flagship.MinCrew + 16 - 1);
            c.Spoils!.Volunteers = 3;
            var forecast = c.QuotePrizeKeep()!;
            Assert.Equal(16, forecast.PrizeMinCrew);
            Assert.Equal(1, forecast.MissingHands);
            Assert.True(forecast.VolunteersCloseGap);
            Assert.True(forecast.CanKeepAfterVolunteers);
            Assert.Contains("Missing 1 hand", forecast.Summary, StringComparison.Ordinal);
            Assert.Contains("makes keeping her possible", forecast.Summary, StringComparison.Ordinal);
            Assert.NotNull(c.CannotKeep);

            var crewBefore = c.Player.Crew;
            var fleetBefore = c.FleetCount;
            Assert.False(c.DecidePrize(PrizeFate.Keep).Done); // Negative control: blocked while short-handed.
            Assert.Equal(crewBefore, c.Player.Crew);
            Assert.Equal(fleetBefore, c.FleetCount);

            // Negative control: with 0 volunteers, forecast explains gap cannot be closed.
            c.Spoils.Volunteers = 0;
            var noVol = c.QuotePrizeKeep()!;
            Assert.False(noVol.VolunteersCloseGap);
            Assert.False(noVol.CanKeepAfterVolunteers);
            Assert.Contains("No available volunteers", noVol.Summary, StringComparison.Ordinal);

            // Accepting volunteers closes shortfall and makes keeping possible.
            c.Spoils.Volunteers = 2;
            Assert.True(c.TakeMen(1).Done);
            Assert.Null(c.CannotKeep);
            Assert.True(c.DecidePrize(PrizeFate.Keep).Done);
            Assert.Equal(16, c.PrizeCrew(c.State.Prizes.Single()));
        }

        // Negative control: volunteers close crew shortfall, but 6/6 slots still blocks keep.
        var (full, _, sol) = TakeFixture("ship_of_the_line", damaged: false);
        for (var i = 0; i < 5; i++) Attach(full, $"Hull {i}");
        full.Player.Fit(crew: full.Flagship.MinCrew + sol.Class.MinCrew - 1);
        full.Spoils!.Volunteers = 4;
        var fullForecast = full.QuotePrizeKeep()!;
        Assert.True(fullForecast.FleetFull);
        Assert.True(fullForecast.VolunteersCloseGap);
        Assert.False(fullForecast.CanKeepAfterVolunteers);
        Assert.Contains("command slots are full", fullForecast.Summary, StringComparison.Ordinal);

        // Towing threshold control: 69 m idle vs 71 m towed outside battle.
        var tow = Start();
        var follower = Attach(tow);
        Assert.True(tow.LeavePort().Done);
        var station = new Vec2(1200, 3000);
        tow.Stand(station, 0);
        tow.State.Wake.Clear();
        tow.State.Wake.Add(station);
        tow.Step(new Command.CutClock(true), new Command.HoldWind(0, 0));
        double TowDelta(double dist)
        {
            var normal = Reload(tow);
            var worldOnly = Reload(tow);
            foreach (var run in new[] { normal, worldOnly })
            {
                var ship = run.World.Find(follower.Ship)!;
                ship.Fit(sails: 0);
                ship.MoveTo(station + new Vec2(dist, 0), 0, 0);
            }
            var calm = new Command.HoldWind(0, 0);
            normal.Step(calm);
            worldOnly.World.Step([calm]);
            return worldOnly.World.Find(follower.Ship)!.Position.X - normal.World.Find(follower.Ship)!.Position.X;
        }
        Assert.Equal(0, TowDelta(69), 8);
        Assert.True(TowDelta(71) > 1e-8);
    }

    [Fact]
    public void Issue188_Crit3_FlagTransferAndScuttle_179mVs181m_And_DistinctBlockers()
    {
        var c = Start();
        var prize = Attach(c, "Dryad", "brigantine", .8, .8, 10, 12);
        c.Player.Fit(crew: c.Flagship.MinCrew + 4);
        Assert.True(c.LeavePort().Done);
        c.Step();
        var ship = c.World.Find(prize.Ship)!;

        // 181 m: proximity blocks both flag transfer and scuttle without mutating state.
        ship.MoveTo(c.Player.Position + new Vec2(181, 0), 0, 0);
        var beforeFar = c.Save();
        var proxFlag = c.CannotShiftFlag(prize);
        var proxScuttle = c.QuotePrizeDisposal(prize, sale: false).Closed;
        Assert.Contains("180 metres", proxFlag!, StringComparison.Ordinal);
        Assert.Contains("180 metres", proxScuttle!, StringComparison.Ordinal);
        Assert.False(c.ShiftFlag(prize).Done);
        Assert.False(c.ScuttlePrize(prize).Done);
        Assert.Equal(beforeFar, c.Save());

        // 179 m: distinguish crew, berth/carrying capacity, and hold blocks!
        ship.MoveTo(c.Player.Position + new Vec2(179, 0), 0, 0);

        // (a) Crew minimum block
        var lowCrew = Reload(c);
        var lowPrize = lowCrew.State.Prizes.Single();
        lowCrew.World.Find(lowPrize.Ship)!.MoveTo(lowCrew.Player.Position + new Vec2(179, 0), 0, 0);
        lowCrew.Player.Fit(crew: lowCrew.Flagship.MinCrew - 1);
        var crewReason = lowCrew.CannotShiftFlag(lowPrize);
        Assert.Contains("too few men", crewReason!, StringComparison.OrdinalIgnoreCase);
        Assert.NotEqual(proxFlag, crewReason);
        Assert.False(lowCrew.ShiftFlag(lowPrize).Done);

        // (b) Berth/carrying capacity block (small war canoe can carry far fewer hands than a loaded sloop)
        var small = Start();
        var canoe = Attach(small, "Tiny Canoe", "war_canoe", 1, 1, 2, 6);
        small.Company.Cargo[Good.Provisions] = 0;
        small.Player.Fit(crew: small.CarryingCrewLimit(small.Player.Kind, small.State.Fittings));
        Assert.True(small.LeavePort().Done);
        small.Step();
        small.World.Find(canoe.Ship)!.MoveTo(small.Player.Position + new Vec2(179, 0), 0, 0);
        var beforeCanoe = small.Save();
        var berthReason = small.CannotShiftFlag(canoe);
        Assert.Contains("can carry", berthReason!, StringComparison.OrdinalIgnoreCase);
        Assert.False(small.ShiftFlag(canoe).Done);
        Assert.Equal(beforeCanoe, small.Save());

        // (c) Hold space block (target takes reserves that push Laden > HoldAfter)
        var packed = Start();
        var pinnace = Attach(packed, "Tight Pinnace", "pinnace", 1, 1, 4, 10);
        var pinnaceBerths = packed.Capacity("pinnace", pinnace.Fittings);
        // Set flagship crew so swapped crew > pinnaceBerths (creates reserves on pinnace) while <= CarryingCrewLimit
        packed.Player.Fit(crew: pinnaceBerths + packed.Flagship.MinCrew + 4 - 10);
        Assert.True(packed.LeavePort().Done);
        packed.Step();
        packed.World.Find(pinnace.Ship)!.MoveTo(packed.Player.Position + new Vec2(179, 0), 0, 0);
        packed.Company.Cargo[Good.Sugar] = packed.Hold - packed.Company.Cargo[Good.Provisions]; // 0 t free!
        var beforeHold = packed.Save();
        var holdReason = packed.CannotShiftFlag(pinnace);
        Assert.Contains("hold", holdReason!, StringComparison.OrdinalIgnoreCase);
        Assert.False(packed.ShiftFlag(pinnace).Done);
        Assert.Equal(beforeHold, packed.Save());

        // Valid transfer at 179 m preserves crew & fleet, then valid scuttle preview accounts for departing sailors.
        var menBefore = c.Men;
        Assert.Null(c.CannotShiftFlag(prize));
        Assert.True(c.ShiftFlag(prize).Done);
        Assert.Equal("Dryad", c.State.Flagship);
        Assert.Equal(menBefore, c.Men);

        var oldFlag = c.State.Prizes.Single();
        c.Step();
        c.World.Find(oldFlag.Ship)!.MoveTo(c.Player.Position + new Vec2(179, 0), 0, 0);
        // Fill flagship carrying limit to force some sailors to depart in boats!
        c.Player.Fit(crew: c.CarryingCrewLimit(c.Player.Kind, c.State.Fittings) - 2);
        var scuttleQuote = c.QuotePrizeDisposal(oldFlag, sale: false);
        Assert.Null(scuttleQuote.Closed);
        Assert.Equal((int)c.PrizeCrew(oldFlag), scuttleQuote.Returned + scuttleQuote.Discharged);
        Assert.True(scuttleQuote.Discharged > 0);
        var crewBeforeScuttle = c.Player.Crew;
        Assert.True(c.ScuttlePrize(oldFlag).Done);
        Assert.Equal(crewBeforeScuttle + scuttleQuote.Returned, c.Player.Crew);
        Assert.Equal(1, Reload(c).FleetCount);
    }

    [Fact]
    public void Issue188_Crit4_FleetCrewComparison_And_PortTransferWithReserves()
    {
        var c = Start();
        var prize = Attach(c, "Dryad", "brigantine", .7, .8, 10, 12);
        c.Player.Fit(crew: c.BerthLimit + 6); // 6 reserves occupying 3 t of hold
        c.Company.Cargo[Good.Sugar] = 20;

        var flagBefore = c.InspectFleetCrew();
        var prizeBefore = c.InspectFleetCrew(prize);
        Assert.Equal(c.BerthLimit + 6, flagBefore.CurrentHands);
        Assert.Equal(c.BerthLimit, flagBefore.FightingHands);
        Assert.Equal(6, flagBefore.ReserveHands);
        Assert.Equal(3.0, flagBefore.ReserveTons, 8);
        Assert.Equal(c.Flagship.MinCrew, flagBefore.MinCrew);
        Assert.Equal(c.CarryingCrewLimit(c.Player.Kind, c.State.Fittings), flagBefore.MaxCarryingHands);

        Assert.Equal(12, prizeBefore.CurrentHands);
        Assert.Equal(12, prizeBefore.FightingHands);
        Assert.Equal(c.Capacity("brigantine", prize.Fittings), prizeBefore.FightingBerths);
        Assert.Equal(c.Rules.Ships["brigantine"].MinCrew, prizeBefore.MinCrew);
        Assert.Equal(c.CarryingCrewLimit("brigantine", prize.Fittings), prizeBefore.MaxCarryingHands);

        var menBefore = c.Men;
        var roomBefore = c.Room;
        var saved = c.Save();

        // Negative controls: below minimum crew, over max limit, and reserve hold overflow.
        Assert.False(c.SetPrizeCrew(prize, prizeBefore.MinCrew - 1).Done);
        Assert.False(c.SetPrizeCrew(prize, prizeBefore.MaxCarryingHands + 1).Done);
        Assert.Equal(saved, c.Save());

        // Transfer 6 reserves from flagship to prize's open fighting berths -> frees 3 t of hold!
        Assert.True(c.SetPrizeCrew(prize, 18).Done);
        var loaded = Reload(c);
        var flagAfter = loaded.InspectFleetCrew();
        var prizeAfter = loaded.InspectFleetCrew(loaded.State.Prizes.Single());
        Assert.Equal(menBefore, loaded.Men);
        Assert.Equal(flagBefore.CurrentHands - 6, flagAfter.CurrentHands);
        Assert.Equal(0, flagAfter.ReserveHands);
        Assert.Equal(18, prizeAfter.CurrentHands);
        Assert.Equal(roomBefore + 3.0, loaded.Room, 8);
    }

    [Fact]
    public void Issue188_Crit5_RenamePrize_32CharsPunctuation_And_InvalidControls()
    {
        var c = Start();
        var prize = Attach(c, "Dryad");
        var before = c.Save();

        // Negative controls: blank, whitespace, embedded control chars, >32 chars.
        var blank = c.RenameFleetVessel(prize, "");
        var spaces = c.RenameFleetVessel(prize, "    ");
        var newline = c.RenameFleetVessel(prize, "Test\nVessel");
        var tab = c.RenameFleetVessel(prize, "Test\tVessel");
        var bell = c.RenameFleetVessel(prize, "Bell\u0007Ship");
        var tooLong = c.RenameFleetVessel(prize, new string('A', 33));
        Assert.All(new[] { blank, spaces, newline, tab, bell, tooLong }, r => Assert.False(r.Done));
        Assert.Contains("between 1 and 32", blank.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("control", newline.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("control", tab.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("32 characters", tooLong.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(before, c.Save());

        // Valid 32-character name with spaces and punctuation persists through save/reload.
        const string valid = "Lady Jane's Pride, Western Star!";
        Assert.Equal(32, valid.Length);
        Assert.True(c.RenameFleetVessel(prize, valid).Done);
        Assert.Equal(valid, Reload(c).State.Prizes.Single().Name);
    }

    // ==================== ISSUE #189 ====================

    [Theory]
    [InlineData(Colours.Own)]
    [InlineData(Colours.Black)]
    [InlineData(Colours.Nation)]
    public void Issue189_Crit1_RefusingNoQuarterLeavesThePrizeAndExcessCargoUntouched(Colours colours)
    {
        var (c, _, hull) = TakeFixture();
        c.State.Flag = colours == Colours.Nation ? new(colours, Nation.England) : new(colours);
        c.Company.Cargo[Good.Provisions] = c.Hold + 1;
        var before = DataFile.Write(c.State);
        var prize = c.Spoils;

        var refused = c.DecidePrize(PrizeFate.NoQuarter);

        Assert.False(refused.Done);
        Assert.Contains("red flag", refused.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Same(prize, c.Spoils);
        Assert.Same(hull, c.World.Find(hull.Id));
        Assert.Equal(before, DataFile.Write(c.State));
    }

    [Fact]
    public void Issue189_Crit1_CaptureFates_Survivors_Reputation_And_HideoutExposure()
    {
        static Career PrepareWithHideout(Colours flag = Colours.Own)
        {
            var c = Start(11);
            c.Company.Fortune = 2000;
            Assert.True(c.LeavePort().Done);
            var cove = Career.Coves[0];
            c.Stand(c.Rules.Chart.Aim(cove.Mark), 0);
            Assert.True(c.FoundHideout(cove).Done);
            Assert.True(c.LeaveHideout().Done);
            c.State.Flag = new Ensign(flag);
            var vessel = c.State.Vessels.First(v => v.Nation == Nation.Spain && v.Trade == Trade.Merchant);
            var hull = Lay(c, vessel, new Vec2(400, -1000), new Vec2(155, 0));
            c.Take(hull);
            return c;
        }

        var letGo = PrepareWithHideout();
        var sink = PrepareWithHideout();
        var noQuarter = PrepareWithHideout(Colours.Red);

        // Previews explain survivors + standing/word/fear/hideout exposure and are pure.
        var (lgStand, lgWord, lgFear, lgExp) = (letGo.State.Standing[Nation.Spain], letGo.State.Renown.Word, letGo.State.Renown.Fear, letGo.HideoutExposure);
        var letGoPreview = letGo.PrizeFatePreview(PrizeFate.LetGo);
        var sinkPreview = sink.PrizeFatePreview(PrizeFate.Sink);
        var nqPreview = noQuarter.PrizeFatePreview(PrizeFate.NoQuarter);
        Assert.Equal((lgStand, lgWord, lgFear, lgExp), (letGo.State.Standing[Nation.Spain], letGo.State.Renown.Word, letGo.State.Renown.Fear, letGo.HideoutExposure));
        Assert.Contains("10 hideout exposure", letGoPreview, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("surviving", letGoPreview, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("boats", sinkPreview, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("No survivors", nqPreview, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("standing", nqPreview, StringComparison.OrdinalIgnoreCase);

        // Kept-terms control: sinking a ship surrendered on terms (Held > 0) discloses the kept-terms Word gain.
        var terms = PrepareWithHideout();
        var termsShip = Lay(terms, terms.State.Vessels.First(v => v.Nation == Nation.Spain && v.Trade == Trade.Merchant), new Vec2(450, -1000), new Vec2(160, 0));
        terms.Take(termsShip, share: 0.75);
        if (terms.Spoils is { Held: > 0 })
            Assert.Contains("Word", terms.PrizeFatePreview(PrizeFate.Sink), StringComparison.OrdinalIgnoreCase);

        var (skStand, skWord, skFear, skExp) = (sink.State.Standing[Nation.Spain], sink.State.Renown.Word, sink.State.Renown.Fear, sink.HideoutExposure);
        var (nqStand, nqWord, nqFear, nqExp) = (noQuarter.State.Standing[Nation.Spain], noQuarter.State.Renown.Word, noQuarter.State.Renown.Fear, noQuarter.HideoutExposure);

        Assert.True(letGo.DecidePrize(PrizeFate.LetGo).Done);
        Assert.True(sink.DecidePrize(PrizeFate.Sink).Done);
        Assert.True(noQuarter.DecidePrize(PrizeFate.NoQuarter).Done);

        var expectedExpDelta = 10 * (1.35 - Career.Coves[0].Secrecy * .15);
        Assert.Equal(expectedExpDelta, letGo.HideoutExposure - lgExp, 8);
        Assert.True(letGo.State.Standing[Nation.Spain] > lgStand);
        Assert.True(letGo.State.Renown.Word > lgWord);
        Assert.Equal(lgFear, letGo.State.Renown.Fear, 8);

        Assert.Equal(skStand, sink.State.Standing[Nation.Spain], 8);
        Assert.Equal(skWord, sink.State.Renown.Word, 8);
        Assert.Equal(skFear, sink.State.Renown.Fear, 8);
        Assert.Equal(skExp, sink.HideoutExposure, 8);

        Assert.True(noQuarter.State.Renown.Fear > nqFear);
        Assert.True(noQuarter.State.Renown.Word < nqWord);
        Assert.True(noQuarter.State.Standing[Nation.Spain] < nqStand);
        Assert.Equal(nqExp, noQuarter.HideoutExposure, 8);

        // Negative control: second DecidePrize fails with no extra mutations.
        var afterSettled = noQuarter.Save();
        Assert.False(noQuarter.DecidePrize(PrizeFate.NoQuarter).Done);
        Assert.Equal(afterSettled, noQuarter.Save());
    }

    [Fact]
    public void Issue189_Crit2_MixedPrizeStrip_DeclinePreview_And_SafeReversals()
    {
        var (c, _, _) = TakeFixture("brigantine", damaged: false, gold: 145);
        c.Player.Fit(guns: c.Flagship.Guns - 2);
        c.Company.Cargo[Good.Provisions] = c.Hold - 10; // 10 t free
        var startFood = c.Company.Cargo[Good.Provisions];

        // TakeAllPrizeCargo strips highest-value goods first: 3 t Luxuries + 6 t Tobacco + 1 t Sugar = 10 t!
        var strip = c.TakeAllPrizeCargo();
        Assert.True(strip.Done);
        Assert.Equal(0, c.Room, 8);
        Assert.Equal(3, c.Company.Cargo[Good.Luxuries], 8);
        Assert.Equal(6, c.Company.Cargo[Good.Tobacco], 8);
        Assert.Equal(1, c.Company.Cargo[Good.Sugar], 8);
        Assert.Equal(startFood, c.Company.Cargo[Good.Provisions], 8); // Provisions preserved untouched!

        // Spare mounts filled without touching cargo space.
        var gunsBefore = c.Player.Guns;
        Assert.True(c.TakePrizeGuns().Done);
        Assert.Equal(gunsBefore + 2, c.Player.Guns);
        Assert.Equal(0, c.Room, 8);

        // Decline summary names what remains on the prize.
        var summary = c.PrizeDeclineSummary();
        Assert.Contains("9 t sugar", summary, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("4 t provisions", summary, StringComparison.OrdinalIgnoreCase);

        // Negative controls: blocked transfer when full, NaN transfer, reversal clamps cleanly.
        Assert.False(c.TakeCargo(Good.Sugar, 5).Done);
        Assert.False(c.TakeCargo(Good.Sugar, double.NaN).Done);
        Assert.Equal(0, c.Room, 8);

        // Reverse 2 t of tobacco back onto prize, then take 2 t of sugar instead.
        Assert.True(c.TakeCargo(Good.Tobacco, -2).Done);
        Assert.Equal(2, c.Room, 8);
        Assert.True(c.TakeCargo(Good.Sugar, 2).Done);
        Assert.Equal(3, c.Company.Cargo[Good.Sugar], 8);
        Assert.Equal(4, c.Company.Cargo[Good.Tobacco], 8);

        // Keep transfers remaining prize cargo exactly once (no double transfer).
        var expectedSugar = c.Company.Cargo[Good.Sugar] + c.Spoils!.Cargo[Good.Sugar];
        Assert.True(c.DecidePrize(PrizeFate.Keep).Done);
        Assert.Equal(expectedSugar, c.Company.Cargo[Good.Sugar], 8);
        Assert.False(c.DecidePrize(PrizeFate.Keep).Done); // Negative control: cannot apply twice.
        Assert.Equal(expectedSugar, c.Company.Cargo[Good.Sugar], 8);
    }

    [Fact]
    public void Issue189_Crit2_ReturningCargoCannotOverfillAReleasedPrize()
    {
        var (c, vessel, hull) = TakeFixture("pinnace");
        var free = hull.Class.Hold - vessel.Laden;
        Assert.Equal(7, free);
        var totalFood = c.Company.Cargo[Good.Provisions] + vessel.Cargo[Good.Provisions];

        Assert.True(c.TakeCargo(Good.Provisions, -10).Done);
        Assert.Equal(hull.Class.Hold, vessel.Laden);
        Assert.Equal(4 + free, vessel.Cargo[Good.Provisions]);
        Assert.Equal(totalFood, c.Company.Cargo[Good.Provisions] + vessel.Cargo[Good.Provisions], 8);
        var before = DataFile.Write(c.State);
        Assert.False(c.TakeCargo(Good.Provisions, -1).Done);
        Assert.Equal(before, DataFile.Write(c.State));

        Assert.True(c.TakeCargo(Good.Provisions, free).Done);
        Assert.Equal(4, vessel.Cargo[Good.Provisions]);
        Assert.True(c.DecidePrize(PrizeFate.LetGo).Done);
        Assert.Equal(totalFood, c.Company.Cargo[Good.Provisions] + vessel.Cargo[Good.Provisions], 8);
    }

    [Theory]
    [InlineData(PrizeFate.LetGo)]
    [InlineData(PrizeFate.Sink)]
    [InlineData(PrizeFate.NoQuarter)]
    public void Issue189_Crit2_DeclineSettlesTheAdvertisedExcessOnce_ProvisionsLast(PrizeFate fate)
    {
        var (c, vessel, _) = TakeFixture();
        if (fate == PrizeFate.NoQuarter) c.State.Flag = new(Colours.Red);
        c.Company.Cargo[Good.Provisions] = c.Hold + 1;
        c.Company.Cargo[Good.Sugar] = .75;
        c.Company.Cargo[Good.Luxuries] = 2;
        var before = DataFile.Write(c.State);
        const string loss = "0.75 t sugar, 2 t luxuries, 1 t provisions";
        Assert.Contains(loss, c.PrizeDeclineSummary());
        Assert.Contains(loss, c.PrizeFatePreview(fate));
        Assert.DoesNotContain(loss, c.PrizeFatePreview(PrizeFate.Keep));
        Assert.False(c.TakeAllPrizeCargo().Done);
        Assert.False(c.TakeCargo(Good.Tobacco, 1).Done);
        Assert.Equal(before, DataFile.Write(c.State));

        var answer = c.DecidePrize(fate);
        Assert.True(answer.Done);
        Assert.Contains(loss, answer.Text);
        Assert.Contains(c.State.Log, line => line.Text.Contains(loss, StringComparison.Ordinal));
        Assert.Equal(c.Hold, c.Laden);
        Assert.Equal(c.Hold, c.Company.Cargo[Good.Provisions]);
        Assert.Equal(0, c.Company.Cargo[Good.Sugar]);
        Assert.Equal(0, c.Company.Cargo[Good.Luxuries]);
        if (fate == PrizeFate.LetGo) Assert.Equal(23, vessel.Laden);
        var after = c.Save();
        Assert.False(c.DecidePrize(fate).Done);
        Assert.Equal(after, c.Save());
    }

    [Fact]
    public void Issue189_Crit2_OnlyTheCheapestRequiredTonnageLeavesTheFleet()
    {
        var (c, _, _) = TakeFixture();
        c.Company.Cargo[Good.Provisions] = c.Hold - 2;
        c.Company.Cargo[Good.Sugar] = 1.25;
        c.Company.Cargo[Good.Luxuries] = 1.75;
        var before = DataFile.Write(c.State);
        Assert.False(c.DecidePrize((PrizeFate)99).Done);
        Assert.Equal(before, DataFile.Write(c.State));
        Assert.Contains("jettison 1 t sugar (provisions last)", c.PrizeDeclineSummary());

        Assert.True(c.DecidePrize(PrizeFate.Sink).Done);
        Assert.Equal(.25, c.Company.Cargo[Good.Sugar]);
        Assert.Equal(1.75, c.Company.Cargo[Good.Luxuries]);
        Assert.Equal(c.Hold - 2, c.Company.Cargo[Good.Provisions]);
        Assert.Equal(c.Hold, c.Laden);
    }

    [Fact]
    public void Issue189_Crit2_ReversingOrKeepingBeforeConfirmationCancelsTheLoss()
    {
        var (c, vessel, _) = TakeFixture();
        c.Company.Cargo[Good.Provisions] = c.Hold - 1;
        c.Company.Cargo[Good.Sugar] = 1;
        c.Company.Cargo[Good.Luxuries] = 1;
        Assert.Contains("jettison 1 t sugar (provisions last)", c.PrizeDeclineSummary());
        Assert.True(c.TakeCargo(Good.Luxuries, -1).Done);
        Assert.DoesNotContain("jettison", c.PrizeDeclineSummary());
        Assert.True(c.DecidePrize(PrizeFate.LetGo).Done);
        Assert.Equal(4, vessel.Cargo[Good.Luxuries]);
        Assert.Equal(1, c.Company.Cargo[Good.Sugar]);
        Assert.Equal(c.Hold, c.Laden);

        var (keep, prize, _) = TakeFixture();
        keep.Company.Cargo[Good.Provisions] = keep.Hold + 1;
        var total = keep.Laden + prize.Laden;
        Assert.Contains("jettison 1 t provisions", keep.PrizeDeclineSummary());
        Assert.True(keep.DecidePrize(PrizeFate.Keep).Done);
        Assert.Equal(total, keep.Laden);
    }

    [Fact]
    public void Issue189_Crit3_SettledPlunder145Pesos_SingleCreditAndReconciliation()
    {
        var c = Start();
        var chestBefore = c.Company.Chest;
        Assert.True(c.LeavePort().Done);
        var vessel = c.State.Vessels.First(v => v.Nation == Nation.Spain && v.Trade == Trade.Merchant);
        vessel.Gold = 145;
        var hull = Lay(c, vessel, new Vec2(400, -1000), new Vec2(155, 0));
        c.Take(hull);

        Assert.Equal(145, c.Spoils!.Gold);
        Assert.Equal(chestBefore + 145, c.Company.Chest, 8);
        Assert.True(c.DecidePrize(PrizeFate.Sink).Done);
        Assert.Equal(chestBefore + 145, c.Company.Chest, 8);
        Assert.Equal(chestBefore + 145, Reload(c).Company.Chest, 8); // Negative control: reload leaves single credit.
    }

    // ==================== ISSUE #190 ====================

    [Fact]
    public void Issue190_Crit1_HullVsRigBills_Partial2PercentBoundary_And_GunSplit()
    {
        var c = Start();
        Assert.True(Call(c, "portRoyal").Done);
        var hullDamaged = Attach(c, "Hull Ship", "brigantine", .6, 1, 16, 12);
        var rigDamaged = Attach(c, "Rig Ship", "brigantine", 1, .6, 16, 12);

        var hullBill = c.QuoteYardWork(hullDamaged, replaceGuns: false, affordable: false).Labour;
        var rigBill = c.QuoteYardWork(rigDamaged, replaceGuns: false, affordable: false).Labour;
        Assert.True(hullBill > rigBill && rigBill > 0);
        Assert.Equal(2.25, hullBill / rigBill, 1);

        // Partial repair boundary: just below 2% rejected, exact 2% accepted with 1-day minimum!
        c.Company.Chest = 0;
        c.Company.Fortune = hullBill * 0.0199;
        var below = c.QuoteYardWork(hullDamaged, replaceGuns: false);
        Assert.NotNull(below.Closed);
        Assert.Equal(0, below.Days);
        Assert.False(c.RepairVessel(hullDamaged, replaceGuns: false).Done); // Negative control.
        Assert.Equal(.6, hullDamaged.Hull, 8);

        c.Company.Fortune = hullBill * 0.02;
        var atLimit = c.QuoteYardWork(hullDamaged, replaceGuns: false);
        Assert.Null(atLimit.Closed);
        Assert.Equal(1, atLimit.Days); // One-day minimum for accepted work!
        Assert.Equal(0.02, c.YardRepairShare(hullDamaged, replaceGuns: false), 4);
        Assert.True(c.RepairVessel(hullDamaged, replaceGuns: false).Done);
        Assert.Equal(.6 + .4 * .02, hullDamaged.Hull, 6);

        // Distinguish restoration already paid for vs replacement guns remaining purse can buy.
        var brigMaxGuns = c.Rules.Ships["brigantine"].Guns;
        var rearm = Attach(c, "Gun Ship", "brigantine", .8, 1, brigMaxGuns - 2, 12); // 2 missing guns
        var full = c.QuoteYardWork(rearm, replaceGuns: true, affordable: false);
        Assert.Equal(2, full.Guns);
        c.Company.Chest = 0;
        c.Company.Fortune = full.Labour + full.GunPrice; // Exactly full restoration + 1 of 2 guns
        var split = c.QuoteYardWork(rearm, replaceGuns: true);
        Assert.Equal(full.Labour, split.Labour, 8);
        Assert.Equal(1, split.Guns);
        Assert.True(c.RepairVessel(rearm, replaceGuns: true).Done);
        Assert.Equal(1, rearm.Hull, 8);
        Assert.Equal(brigMaxGuns - 1, rearm.Guns);

        // Negative control: sound ship with 1 missing gun and insufficient purse is refused.
        c.Company.Fortune = full.GunPrice - 1;
        Assert.False(c.RepairVessel(rearm, replaceGuns: true).Done);
        Assert.Equal(brigMaxGuns - 1, rearm.Guns);
    }

    [Fact]
    public void Issue190_Crit2_Fittings_AmmoVsStructural_RankDiscounts_ExactAndZeroBalance()
    {
        var c = Start();
        Assert.True(Call(c, "portRoyal").Done);
        var offers = c.FittingOffers.ToArray();
        Assert.Equal(6, offers.Length);
        Assert.Contains(Fitting.ChainShot, offers);
        Assert.Contains(Fitting.CopperPlating, offers);
        Assert.DoesNotContain(Fitting.StrongFrames, offers);

        // Compare ammo vs structural cost and days at low rank.
        var chainLow = c.FittingCost(Fitting.ChainShot);
        var copperLow = c.FittingCost(Fitting.CopperPlating);
        Assert.True(copperLow > chainLow && chainLow > 0);
        Assert.Equal(1, c.FittingDays(Fitting.ChainShot));
        Assert.Equal(4, c.FittingDays(Fitting.CopperPlating));

        // Negative controls: unstocked fitting and 1 peso short of exact balance fail cleanly.
        Assert.NotNull(c.CannotFit(Fitting.StrongFrames));
        c.Company.Chest = 0;
        c.Company.Fortune = chainLow - 1;
        Assert.False(c.FitShip(Fitting.ChainShot).Done);
        Assert.False(c.Fitted(Fitting.ChainShot));
        Assert.Equal(chainLow - 1, c.Company.Fortune, 8);

        // Exact spendable balance succeeds and leaves protected savings intact.
        c.Company.ProtectedSavings = 100;
        c.Company.Fortune = 100 + chainLow;
        Assert.True(c.FitShip(Fitting.ChainShot).Done);
        Assert.True(c.Fitted(Fitting.ChainShot));
        Assert.Equal(100, c.Company.Fortune, 8);
        Assert.Equal(0, c.SpendableFortune, 8);
        Assert.False(c.FitShip(Fitting.ChainShot).Done); // Negative control: duplicate blocked.

        // High rank discounts: Knight 75%, Vice-Admiral 50%, Lieutenant-Governor 0% (free with 0 spendable!).
        c.With(Nation.England).Rank = 4;
        Assert.Equal(Math.Ceiling(copperLow * 0.75), c.FittingCost(Fitting.CopperPlating));
        c.With(Nation.England).Rank = 5;
        Assert.Equal(Math.Ceiling(copperLow * 0.50), c.FittingCost(Fitting.CopperPlating));
        c.With(Nation.England).Rank = 6;
        Assert.Equal(0, c.FittingCost(Fitting.CopperPlating));
        Assert.Equal(0, c.SpendableFortune, 8);
        Assert.True(c.FitShip(Fitting.CopperPlating).Done);
        Assert.True(c.Fitted(Fitting.CopperPlating));
        Assert.Equal(100, c.Company.Fortune, 8); // Zero extra gold taken!
    }

    [Fact]
    public void Issue190_Crit3_PrizeSale_CommandedAndOverflowBlockers_And_FlagShiftToSellOldFlagship()
    {
        var c = Start();
        Assert.True(Call(c, "portRoyal").Done);
        var officer = Hire(c, Job.Carpenter);
        var prize = Attach(c, "Dryad", "brigantine", .7, .7, 8, 12);
        Assert.True(c.Assign(prize, officer).Done);
        c.Company.Cargo[Good.Sugar] = c.Hold - c.Company.Cargo[Good.Provisions] - 1; // Forces excess > 0.01 t!

        // Both captain and overflow present: quote names BOTH prerequisites and sale is blocked cleanly.
        var both = c.QuotePrizeDisposal(prize, sale: true);
        Assert.NotNull(both.Closed);
        Assert.Contains("Recall", both.Closed!, StringComparison.Ordinal);
        Assert.Contains("unload", both.Closed!, StringComparison.OrdinalIgnoreCase);
        Assert.True(both.Excess > 0.01);
        Assert.Equal(12, both.Returned + both.Discharged);
        var saved = c.Save();
        Assert.False(c.SellPrize(prize).Done);
        Assert.Equal(saved, c.Save());

        // Recall captain -> still blocked by excess > 0.01 t.
        Assert.True(c.Assign(prize, null).Done);
        var stillOver = c.QuotePrizeDisposal(prize, sale: true);
        Assert.Contains("unload", stillOver.Closed!, StringComparison.OrdinalIgnoreCase);
        Assert.False(c.SellPrize(prize).Done);

        // Clear cargo excess, shift flag to prize, and sell the original flagship cleanly.
        c.Company.Cargo[Good.Sugar] = 0;
        var originalFlag = c.State.Flagship;
        Assert.True(c.ShiftFlag(prize).Done);
        Assert.Equal("Dryad", c.State.Flagship);
        var former = Assert.Single(c.State.Prizes);
        Assert.Equal(originalFlag, former.Name);
        var quote = c.QuotePrizeDisposal(former, sale: true);
        Assert.Null(quote.Closed);
        var chestBefore = c.Company.Chest;
        Assert.True(c.SellPrize(former).Done);
        Assert.Equal(chestBefore + quote.Payout, c.Company.Chest, 8);
        Assert.Empty(c.State.Prizes);
    }

    [Fact]
    public void Issue190_Crit4_ResalePolicy_ClassAndConditionOnly_AgreementAtRanksAndFittings()
    {
        var c = Start();
        Assert.True(Call(c, "portRoyal").Done);
        var bareSound = Attach(c, "Bare Sound", "brigantine", 1, 1, 16, 12);
        var fittedSound = Attach(c, "Fitted Sound", "brigantine", 1, 1, 16, 12);
        fittedSound.Fittings.AddRange([Fitting.Hammocks, Fitting.CopperPlating]);
        var damagedFitted = Attach(c, "Damaged Fitted", "brigantine", .5, .6, 16, 12);
        damagedFitted.Fittings.Add(Fitting.BronzeCannon);

        var lowRank = (c.Fetches(bareSound), c.Fetches(fittedSound), c.Fetches(damagedFitted));
        c.With(Nation.England).Rank = 5; // Vice-Admiral free repair privileges
        var highRank = (c.Fetches(bareSound), c.Fetches(fittedSound), c.Fetches(damagedFitted));

        Assert.Equal((990d, 990d, 683d), lowRank);
        Assert.Equal(lowRank, highRank);

        var quote = c.QuotePrizeDisposal(damagedFitted, sale: true);
        Assert.Equal(683, quote.Payout);
        var chestBefore = c.Company.Chest;
        Assert.True(c.SellPrize(damagedFitted).Done);
        Assert.Equal(chestBefore + 683, c.Company.Chest, 8);
    }

    [Fact]
    public void Issue190_Crit5_EuropeanSettlementYard_And_HavenHammocks()
    {
        var c = Start();
        var euro = VisitSettlement(c, SettlementKind.European);
        var prize = Attach(c, "Dryad", "brigantine", .5, .6, 8, 12);
        c.Company.Fortune = 8000;
        c.Player.Fit(.74, .68, guns: c.Flagship.Guns - 1);

        // Poor European settlement cannot repair or buy prizes.
        euro.Prosperity = SettlementProsperity.Poor;
        Assert.False(c.HasSettlementYard(euro));
        Assert.False(c.RepairAtSettlement(euro).Done); // Negative control.
        Assert.False(c.SellSettlementPrize(euro, prize).Done); // Negative control.

        // Modest European settlement repairs flagship only at 125% base labor and caps prize bids.
        euro.Prosperity = SettlementProsperity.Modest;
        Assert.True(c.HasSettlementYard(euro));
        var quote = c.SettlementRepairQuote(euro);
        var expectedCost = Math.Ceiling(c.Flagship.Price * (c.Rules.Data.Yard.Hull * (1 - .74) + c.Rules.Data.Yard.Sails * (1 - .68)) * 1.25);
        Assert.Equal(expectedCost, quote.Cost, 8);
        Assert.True(c.RepairAtSettlement(euro).Done);
        Assert.Equal(1, c.Player.Hull, 8);
        Assert.Equal(.5, prize.Hull, 8); // Prize untouched.
        Assert.Equal(c.Flagship.Guns - 1, c.Player.Guns); // Missing gun untouched.

        var expectedBid = Math.Min(Math.Floor(euro.Purse * .6), Math.Floor(c.Fetches(prize) * .65));
        Assert.Equal(expectedBid, c.SettlementPrizeBid(euro, prize), 8);
        Assert.True(c.SellSettlementPrize(euro, prize).Done);
        Assert.Empty(c.State.Prizes);
        Assert.True(c.LeaveSettlement().Done);

        // Minor haven hammocks: 2 t staple, 125% base price, 3 days, clear feedback when staple short or duplicate.
        var haven = VisitSettlement(c, SettlementKind.Haven);
        c.Company.Fortune = 2000;
        haven.StapleStock = 1;
        var shortQuote = c.SettlementHammocksQuote(haven);
        Assert.NotNull(shortQuote.Blocked);
        Assert.Contains(c.Rules.Data.Goods[haven.Staple].Name, shortQuote.Blocked!, StringComparison.OrdinalIgnoreCase);
        Assert.False(c.FitAtSettlementYard(haven).Done); // Negative control.

        haven.StapleStock = 2;
        var okQuote = c.SettlementHammocksQuote(haven);
        Assert.Null(okQuote.Blocked);
        Assert.Equal(3, okQuote.Days);
        var dayBefore = c.Day;
        Assert.True(c.FitAtSettlementYard(haven).Done);
        Assert.Equal(dayBefore + 3, c.Day, 8);
        Assert.Equal(0, haven.StapleStock, 8);
        Assert.True(c.Fitted(Fitting.Hammocks));
        Assert.Contains("already", c.SettlementHammocksQuote(haven).Blocked!, StringComparison.OrdinalIgnoreCase);
        Assert.False(c.FitAtSettlementYard(haven).Done); // Negative control: duplicate blocked.
    }

    // ==================== ISSUE #191 ====================

    [Fact]
    public void Issue191_Crit1_NineCommodities_Reserves2_5t_And_CannonLeavesHoldUnchanged()
    {
        var c = Start();
        var port = c.State.Ports[c.State.InPort!];
        c.Company.Chest = 10_000;
        c.Player.Fit(crew: c.BerthLimit + 5, guns: c.Flagship.Guns - 2);
        port.CannonStock = 4;
        port.CannonStockDay = (int)c.Day;
        c.Company.Cargo[Good.Provisions] = 5;
        c.Company.Cargo[Good.Sugar] = 3;

        Assert.Equal(9, Career.Goods.Length);
        var before = c.InspectMerchantHold();
        Assert.Equal(5, before.ReserveHands);
        Assert.Equal(2.5, before.ReserveTons, 8);
        Assert.Equal(8, before.LadenTons, 8);

        Assert.True(c.BuyCannon().Done);
        var after = c.InspectMerchantHold();
        Assert.Equal(before.LadenTons, after.LadenTons, 8);
        Assert.Equal(before.FreeHoldTons, after.FreeHoldTons, 8);
        Assert.Equal(before.ReserveTons, after.ReserveTons, 8);
        Assert.Equal(before.MountedGuns + 1, after.MountedGuns);
        Assert.Equal(before.CannonStock - 1, after.CannonStock);

        // Negative control: full gunports block cannon purchase without changing hold or purse.
        c.Player.Fit(guns: c.Flagship.Guns);
        var saved = c.Save();
        Assert.False(c.BuyCannon().Done);
        Assert.Equal(saved, c.Save());
    }

    [Fact]
    public void Issue191_Crit2_OneAndTenTonLots_NextTonQuote_0_05tRemainder_And_Spread()
    {
        var c = Start();
        var harbour = c.State.InPort!;
        var port = c.State.Ports[harbour];
        c.Company.Chest = 20_000;
        port.Purse = 20_000;
        port.Stores[Good.Sugar] = 20;

        var buy1 = c.QuoteCargo(Good.Sugar, 1, buying: true);
        var buy10 = c.QuoteCargo(Good.Sugar, 10, buying: true);
        var nextBuy = c.QuoteNextTonAfter(Good.Sugar, 10, buying: true);
        Assert.True(buy10.Pesos > buy1.Pesos * 10);
        var purseBefore = c.Purse;
        Assert.True(c.Buy(Good.Sugar, 10).Done);
        Assert.Equal(purseBefore - buy10.Pesos, c.Purse, 8);
        Assert.Equal(nextBuy!.Value, c.Ask(Good.Sugar).Buy, 8);

        var sell1 = c.QuoteCargo(Good.Sugar, 1, buying: false);
        var sell10 = c.QuoteCargo(Good.Sugar, 10, buying: false);
        var nextSell = c.QuoteNextTonAfter(Good.Sugar, 10, buying: false);
        Assert.True(sell10.Pesos < sell1.Pesos * 10);
        Assert.True(sell10.Pesos < buy10.Pesos); // Buyback loss from bid spread!
        var chestBefore = c.Company.Chest;
        Assert.True(c.Sell(Good.Sugar, 10).Done);
        Assert.Equal(chestBefore + sell10.Pesos, c.Company.Chest, 8);
        Assert.Equal(nextSell!.Value, c.Ask(Good.Sugar).Sell, 8);

        // 0.05 t remainder handled cleanly even on float-tricky values like 2.05 t.
        c.Company.Cargo[Good.Sugar] = 2.05;
        Assert.Equal(2.05, c.QuoteCargo(Good.Sugar, 2.05, buying: false).Tons, 8);
        Assert.True(c.Sell(Good.Sugar, 2.05).Done);
        Assert.Equal(0, c.Company.Cargo[Good.Sugar], 8);

        // Negative control: 0.04 t below the 0.05 t minimum cannot be sold.
        c.Company.Cargo[Good.Sugar] = 0.04;
        Assert.Equal(0, c.QuoteCargo(Good.Sugar, 1, buying: false).Tons);
        Assert.False(c.Sell(Good.Sugar, 1).Done);

        // Spread summary explains the bid rate and modifiers.
        var summary = c.MerchantSpreadSummary(harbour);
        Assert.Contains($"{0.88:P0}", summary, StringComparison.Ordinal);
        Assert.Contains("spread", summary, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Issue191_Crit3_UnderfundedMixedSale_DisplayedOrder_Exclusion_And_PursePersistence()
    {
        var c = Start();
        var harbour = c.State.InPort!;
        var port = c.State.Ports[harbour];
        var foodBefore = c.Company.Cargo[Good.Provisions];
        c.Company.Cargo[Good.Sugar] = 5;
        c.Company.Cargo[Good.Tobacco] = 5;
        c.Company.Cargo[Good.Cloth] = 5;

        // Exclude Sugar (highest-priority line in Goods order); fund Tobacco fully and only 1 ton of Cloth.
        var tobaccoAll = c.QuoteCargo(Good.Tobacco, 5, buying: false).Pesos;
        var clothOne = c.QuoteCargo(Good.Cloth, 1, buying: false).Pesos;
        port.Purse = tobaccoAll + clothOne + 0.25;

        Good[] selected = [Good.Tobacco, Good.Cloth, Good.Provisions];
        var plan = c.QuoteCargoSale(selected);
        Assert.Equal(2, plan.Count); // Provisions excluded automatically!
        Assert.Equal(5, plan[0].Lot.Tons, 8);
        Assert.Equal(1, plan[1].Lot.Tons, 8);

        var chestBefore = c.Company.Chest;
        Assert.True(c.SellCargo(selected).Done);
        Assert.Equal(chestBefore + plan.Sum(s => s.Lot.Pesos), c.Company.Chest, 8);
        Assert.Equal(5, c.Company.Cargo[Good.Sugar], 8); // Excluded line stayed aboard.
        Assert.Equal(0, c.Company.Cargo[Good.Tobacco], 8);
        Assert.Equal(4, c.Company.Cargo[Good.Cloth], 8);
        Assert.Equal(foodBefore, c.Company.Cargo[Good.Provisions], 8);
        Assert.Equal(0.25, port.Purse, 6);
        Assert.True(port.Purse >= 0);

        // Purse persists on save/reload same day, and a 0-peso merchant refuses further mixed sales.
        var reloaded = Reload(c);
        Assert.Equal(0.25, reloaded.State.Ports[harbour].Purse, 6);
        reloaded.State.Ports[harbour].Purse = 0;
        var zeroBefore = reloaded.Save();
        Assert.False(reloaded.SellCargo([Good.Sugar]).Done); // Negative control.
        Assert.Equal(zeroBefore, reloaded.Save());
    }

    [Fact]
    public void Issue191_Crit4_CannonPricingAtSixVsBelowSix_ThreeDayRestock_And_MaxStock64()
    {
        var c = Start();
        var harbour = c.State.InPort!;
        var port = c.State.Ports[harbour];
        c.Company.Chest = 10_000;
        port.Purse = 10_000;
        c.Player.Fit(guns: c.Flagship.Guns - 2);
        port.Stores[Good.Munitions] = c.Rules.Data.Towns[harbour].Stores[Good.Munitions].Usual;

        port.CannonStock = 6;
        port.CannonStockDay = (int)c.Day;
        var atSix = c.QuoteCannon();

        port.CannonStock = 2;
        var belowSix = c.QuoteCannon();
        Assert.True(belowSix.Buy > atSix.Buy);
        Assert.True(belowSix.Sell <= 22 && belowSix.Sell < belowSix.Buy);

        // Restock moves 1 gun toward normal only after 3 full days (not after 2 days).
        c.Pass(2);
        Assert.Equal(2, c.QuoteCannon().Stock); // Negative control: 2 days too soon.
        c.Pass(1);
        Assert.Equal(3, c.QuoteCannon().Stock);

        // Buy updates mounts, stock, and purse consistently.
        var quote = c.QuoteCannon();
        var purseBefore = c.Purse;
        var gunsBefore = c.Player.Guns;
        Assert.True(c.BuyCannon().Done);
        Assert.Equal(gunsBefore + 1, c.Player.Guns);
        Assert.Equal(quote.Stock - 1, c.QuoteCannon().Stock);
        Assert.Equal(purseBefore - quote.Buy, c.Purse, 8);

        // Negative control: selling into a merchant already at 64 stock is rejected.
        port.CannonStock = 64;
        port.CannonStockDay = (int)c.Day;
        Assert.NotNull(c.QuoteCannon().CannotSell);
        Assert.False(c.SellCannon().Done);
    }

    // ==================== ISSUE #192 ====================

    [Fact]
    public void Issue192_Crit1_EqualRelativeStock_SupplyRepricing_And_DailyProductionPersistence()
    {
        var c = Start();
        var ports = new[] { "portRoyal", "havana" };
        foreach (var key in ports)
        {
            var usual = c.Rules.Data.Towns[key].Stores[Good.Sugar].Usual;
            c.State.Ports[key].Stores[Good.Sugar] = usual * 0.7;
            c.State.Ports[key].RaidUntil[Good.Sugar] = 0;
            c.State.Ports[key].TreatyUntil = 0;
        }
        var prBuy = c.Ask("portRoyal", Good.Sugar).Buy;
        var hvBuy = c.Ask("havana", Good.Sugar).Buy;
        Assert.Equal(prBuy, hvBuy, 8);

        // Trade changes stock & price; 1 day of production/consumption persists and moves stock.
        Assert.True(Call(c, "portRoyal").Done);
        c.State.Ports["portRoyal"].Stores[Good.Sugar] = c.Rules.Data.Towns["portRoyal"].Stores[Good.Sugar].Usual * 0.7;
        c.Company.Chest = 5000;
        var beforeTrade = c.Ask("portRoyal", Good.Sugar).Buy;
        Assert.True(c.Buy(Good.Sugar, 5).Done);
        var afterTrade = c.Ask("portRoyal", Good.Sugar).Buy;
        Assert.True(afterTrade > beforeTrade);

        var stockAfterTrade = c.State.Ports["portRoyal"].Stores[Good.Sugar];
        c.Pass(1);
        var stockAfterDay = c.State.Ports["portRoyal"].Stores[Good.Sugar];
        Assert.True(stockAfterDay > 0 && Math.Abs(stockAfterDay - stockAfterTrade) > 1e-6);
    }

    [Fact]
    public void Issue192_Crit2_SmallSettlement_ProsperousVsPoor_ThreeGoods_And_FloorSellableStock()
    {
        var c = Start();
        var settlements = c.Settlements.Where(s => s.Kind == SettlementKind.European).Take(2).ToArray();
        var prosperous = settlements[0];
        var poor = settlements[1];
        prosperous.Prosperity = SettlementProsperity.Prosperous;
        poor.Prosperity = SettlementProsperity.Poor;
        prosperous.TradeStocks.Clear();
        poor.TradeStocks.Clear();

        var prospGoods = c.SettlementGoods(prosperous).ToArray();
        var poorGoods = c.SettlementGoods(poor).ToArray();
        Assert.Equal(3, prospGoods.Length);
        Assert.Equal(3, poorGoods.Length);
        Assert.Contains(Good.Provisions, prospGoods);
        Assert.Contains(prosperous.Staple, prospGoods);

        var prospThird = prospGoods.First(g => g != Good.Provisions && g != prosperous.Staple);
        var poorThird = poorGoods.First(g => g != Good.Provisions && g != poor.Staple);
        Assert.Equal(5, c.QuoteSettlement(prosperous, prospThird).Stock);
        Assert.Equal(2, c.QuoteSettlement(poor, poorThird).Stock);
        // Same specialty good has strictly lower scarcity price when prosperous (5 t) than poor (2 t).
        Assert.True(c.QuoteSettlement(prosperous, prospThird).Buy / c.Rules.Data.Goods[prospThird].Price
            < c.QuoteSettlement(poor, poorThird).Buy / c.Rules.Data.Goods[poorThird].Price);

        // Listed integer sellable stock (Floor) matches actual BuyAtSettlement behavior on fractional 0.75 t.
        Assert.True(c.LeavePort().Done);
        c.Stand(c.Rules.Chart.Aim(poor.Mark), 0);
        Assert.True(c.VisitSettlement(poor).Done);
        poor.Provisions = 0.75;
        c.Company.Chest = 500;
        Assert.Equal(0, (int)Math.Floor(c.QuoteSettlement(poor, Good.Provisions).Stock));
        Assert.False(c.BuyAtSettlement(Good.Provisions, 1).Done); // Negative control: 0.75 t cannot buy 1 ton.

        // Negative control: unlisted good cannot be traded.
        var unlisted = Career.Goods.First(g => !poorGoods.Contains(g));
        Assert.False(c.BuyAtSettlement(unlisted, 1).Done);
    }

    [Fact]
    public void Issue192_Crit3_ChartReportHeader_OutsideBuyerLead_And_LandsmanLocalSaleCue()
    {
        var c = Start();
        c.State.Difficulty = Difficulty.Landsman;
        c.State.Prizes.Add(new Prize { Name = "Trade Galleon", Kind = "trade_galleon", Hull = 1, Sails = 1, Guns = 10, Ship = -1, Crew = 16 });
        var here = c.State.InPort!;
        c.State.Ports[here].Purse = 10_000;
        c.Company.Cargo[Good.Sugar] = 100;

        var freshReport = new Report("antigua", "Arriving sloop", (int)c.Day, 1000, 0, 0, 250,
            "Council", "", FullPrices(c, (Good.Sugar, 60)));
        var approxReport = freshReport with { Approximate = true, Day = Math.Max(0, (int)c.Day - 5) };
        c.Pass(5);
        Assert.Contains("5 days old", c.FormatReportHeader(freshReport), StringComparison.Ordinal);
        Assert.Contains("Arriving sloop", c.FormatReportHeader(freshReport), StringComparison.Ordinal);
        Assert.DoesNotContain("approx.", c.FormatReportHeader(freshReport), StringComparison.Ordinal);
        Assert.Contains("approx.", c.FormatReportHeader(approxReport), StringComparison.Ordinal);

        c.Pass(90);
        Assert.Contains("OLD NEWS", c.FormatReportHeader(freshReport), StringComparison.Ordinal);

        var currentFresh = freshReport with { Day = (int)c.Day };
        c.State.Notebook["antigua"] = currentFresh;
        var outside = c.CargoBuyer();
        var local = c.DepartureTradeReminder();
        Assert.NotNull(outside);
        Assert.Equal("antigua", outside!.Port);
        Assert.NotEqual(here, outside.Port);
        Assert.NotNull(local);
        Assert.Equal(100, local!.TradeTons, 8);
        Assert.True(local.FundedTons > 0 && local.FundedPesos > 0);

        // Negative controls for DepartureTradeReminder: <= 99 t, non-Landsman, 0 purse, refused counter.
        c.Company.Cargo[Good.Sugar] = 99;
        Assert.Null(c.DepartureTradeReminder());
        c.Company.Cargo[Good.Sugar] = 100;
        c.State.Difficulty = Difficulty.AbleSeaman;
        Assert.Null(c.DepartureTradeReminder());
        c.State.Difficulty = Difficulty.Landsman;
        c.State.Ports[here].Purse = 0;
        Assert.Null(c.DepartureTradeReminder());
        c.State.Ports[here].Purse = 10_000;
        Assert.True(Reload(c).LeavePort().Done); // Non-blocking when within hold.
    }

    [Fact]
    public void Issue192_Crit4_TavernCargoBuyer_0_05tStack_115PercentThreshold_ApproxClosedAndDistanceTieBreak()
    {
        var c = Start();
        Assert.True(Call(c, "portRoyal").Done);
        c.State.Notebook.Clear();

        // Cocoa base = 60 -> exact 115% is 69 (excluded!), 70 is > 115% (included!).
        // Luxuries base = 160 -> exact 115% is 184 (excluded!), 185 is > 115% (included!).
        c.Company.Cargo[Good.Cocoa] = 0.05;
        c.State.Notebook["havana"] = new Report("havana", "Ship", (int)c.Day, 1000, 0, 0, 250, "Gov", "",
            new Dictionary<Good, int> { [Good.Cocoa] = 69 });
        Assert.Null(c.CargoBuyer()); // Negative control: exact 115% threshold excluded.

        c.Company.Cargo[Good.Cocoa] = 0;
        c.Company.Cargo[Good.Luxuries] = 0.05;
        c.State.Notebook["havana"] = new Report("havana", "Ship", (int)c.Day, 1000, 0, 0, 250, "Gov", "",
            new Dictionary<Good, int> { [Good.Luxuries] = 184 });
        Assert.Null(c.CargoBuyer()); // Negative control: exact 115% on Luxuries excluded.

        // Above threshold (185 > 184): approximate excluded, closed buyer excluded, fresh open included!
        c.State.Notebook["havana"] = new Report("havana", "Ship", (int)c.Day, 1000, 0, 0, 250, "Gov", "",
            new Dictionary<Good, int> { [Good.Luxuries] = 185 }, Approximate: true);
        Assert.Null(c.CargoBuyer()); // Negative control: approximate report excluded.

        c.State.Notebook["havana"] = c.State.Notebook["havana"] with { Approximate = false };
        c.State.Ports["havana"].Heat = 10; // Refused merchant!
        Assert.Null(c.CargoBuyer()); // Negative control: closed buyer excluded.

        c.State.Ports["havana"].Heat = 0;
        var lead = c.CargoBuyer();
        Assert.NotNull(lead);
        Assert.Equal("havana", lead!.Port);

        // Equal price ratios tie-break by shorter sailing distance from Port Royal (santiago is closer than barbados).
        c.State.Notebook.Clear();
        c.State.Notebook["santiago"] = new Report("santiago", "Ship", (int)c.Day, 1000, 0, 0, 250, "Gov", "",
            new Dictionary<Good, int> { [Good.Luxuries] = 240 });
        c.State.Notebook["barbados"] = new Report("barbados", "Ship", (int)c.Day, 1000, 0, 0, 250, "Gov", "",
            new Dictionary<Good, int> { [Good.Luxuries] = 240 });
        Assert.Equal("santiago", c.CargoBuyer()!.Port);

        // Negative control: Provisions never trigger CargoBuyer even at high reported price.
        c.Company.Cargo[Good.Luxuries] = 0;
        c.Company.Cargo[Good.Provisions] = 10;
        c.State.Notebook["santiago"] = new Report("santiago", "Ship", (int)c.Day, 1000, 0, 0, 250, "Gov", "",
            new Dictionary<Good, int> { [Good.Provisions] = 50 });
        Assert.Null(c.CargoBuyer());
    }

    // ==================== ISSUE #193 ====================

    [Fact]
    public void Issue193_Crit1_TradeGate_StandingMinus15_Heat10_Exemptions_And_ClearTerms()
    {
        var c = Start();
        Assert.True(Call(c, "antigua").Done);
        var port = c.State.Ports["antigua"];
        var nation = c.RulerOf("antigua");

        // Standing gate: -14 open vs -15 refused (harbour still admitted!).
        port.Heat = 0;
        c.State.Standing[nation] = -14;
        Assert.Null(c.MerchantRefusal("antigua"));
        c.State.Standing[nation] = -15;
        Assert.Null(c.Refusal("antigua"));
        var standRefusal = c.MerchantRefusal("antigua");
        Assert.NotNull(standRefusal);
        Assert.Contains("−15", standRefusal!, StringComparison.Ordinal);

        // Heat gate: 9 open vs 10 refused (harbour still admitted!).
        c.State.Standing[nation] = 0;
        port.Heat = 9;
        Assert.Null(c.MerchantRefusal("antigua"));
        port.Heat = 10;
        Assert.Null(c.Refusal("antigua"));
        var heatRefusal = c.MerchantRefusal("antigua");
        Assert.NotNull(heatRefusal);
        Assert.Contains("10", heatRefusal!, StringComparison.Ordinal);

        // MerchantTerms explains refusal cleanly without misdirecting to a nonexistent cover menu.
        var terms = c.MerchantTerms("antigua");
        Assert.Contains("counter is closed", terms, StringComparison.Ordinal);
        Assert.DoesNotContain("cover menu", terms, StringComparison.OrdinalIgnoreCase);

        // Refusal preserves goods, guns, and funds intact.
        c.Company.Cargo[Good.Sugar] = 5;
        c.Company.Chest = 1000;
        var saved = c.Save();
        Assert.False(c.Buy(Good.Sugar, 1).Done);
        Assert.False(c.Sell(Good.Sugar, 1).Done);
        Assert.False(c.SellCargo([Good.Sugar]).Done);
        Assert.False(c.BuyCannon().Done);
        Assert.False(c.SellCannon().Done);
        Assert.Equal(saved, c.Save());

        // Legal exemptions reopen the counter in the same port: treaty, rank, disguise, Charm (within bounds).
        port.TreatyUntil = c.Day + 10;
        Assert.Null(c.MerchantRefusal("antigua"));
        Assert.Contains("trade treaty", c.MerchantTerms("antigua"), StringComparison.Ordinal);
        port.TreatyUntil = 0;

        c.With(nation).Rank = 1;
        Assert.Null(c.MerchantRefusal("antigua"));
        c.With(nation).Rank = 0;

        c.State.Equipment[Gear.Disguise] = 1;
        Assert.Null(c.MerchantRefusal("antigua"));
        c.State.Equipment.Remove(Gear.Disguise);

        // Negative control: Charm exempts at heat 14, NOT at heat 15!
        var charm = new Career(GameData.Rules, 7, profile: CaptainProfile.Original with { Specialty = Specialty.Charm });
        charm.State.Ports["antigua"].Heat = 14;
        Assert.Null(charm.MerchantRefusal("antigua"));
        charm.State.Ports["antigua"].Heat = 15;
        Assert.NotNull(charm.MerchantRefusal("antigua"));
    }

    [Fact]
    public void Issue193_Crit2_ClosedHarbourBoatSale_10tVsTwo5t_ScrutinyPersistence_And_RemainingReport()
    {
        static Career PrepareSmuggle(ulong seed = 15)
        {
            var c = Start(seed);
            Assert.True(c.LeavePort().Done);
            c.Stand(c.Rules.Chart.Places["havana"], 0);
            c.State.Standing[Nation.Spain] = -75;
            c.State.Ports["havana"].Inspection = 0;
            c.State.Ports["havana"].Purse = 10_000;
            c.Company.Cargo[Good.Sugar] = 20;
            return c;
        }

        var singleTen = PrepareSmuggle();
        var splitFive = PrepareSmuggle();

        var quoteTen = singleTen.Boatload(Good.Sugar, 10)!;
        var quoteFive1 = splitFive.Boatload(Good.Sugar, 5)!;
        Assert.Equal(10, quoteTen.Tons, 8);
        Assert.Equal(5, quoteFive1.Tons, 8);
        Assert.True(quoteTen.Risk > quoteFive1.Risk);
        Assert.Equal(145, (int)Math.Round(singleTen.Boatload(Good.Sugar, 1)!.Pesos / singleTen.Ask("havana", Good.Sugar).Sell * 100));

        // Execute first 5-ton lot; second 5-ton lot reflects +5 inspection (same risk exponent as 10-ton lot!).
        var firstReply = splitFive.Smuggle(Good.Sugar, 5);
        Assert.Contains("remain aboard", firstReply.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("chest", firstReply.Text, StringComparison.OrdinalIgnoreCase);
        Assert.True(splitFive.State.Ports["havana"].Inspection >= 5 - 0.5); // 0.25d passes, inspection += 5!
        var quoteFive2 = splitFive.Boatload(Good.Sugar, 5)!;
        Assert.True(quoteFive2.Risk > quoteFive1.Risk);

        // Forced seizure: increases inspection, costs cargo, pays nothing, and reports remaining goods & chest.
        var seized = PrepareSmuggle();
        seized.State.Ports["havana"].Inspection = 2000;
        var chestBefore = seized.Company.Chest;
        var seizureReply = seized.Smuggle(Good.Sugar, 5);
        Assert.False(seizureReply.Done);
        Assert.Equal(chestBefore, seized.Company.Chest, 8);
        Assert.Equal(15, seized.Company.Cargo[Good.Sugar], 8);
        Assert.Equal(2005, seized.State.Ports["havana"].Inspection, 8);
        Assert.Contains("15 t of sugar remain aboard", seizureReply.Text, StringComparison.Ordinal);
        Assert.Contains($"{chestBefore:0} pesos remain in the chest", seizureReply.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Issue193_Crit3_EmergencyProvisions_RegularAndRefused_HoldCheck_OncePerVisit()
    {
        foreach (var heat in new[] { 9, 10 })
        {
            var c = Start();
            Assert.True(Call(c, "antigua").Done);
            var port = c.State.Ports["antigua"];
            port.Heat = heat;
            c.Company.Chest = c.Company.Fortune = 0;
            c.Company.Cargo[Good.Provisions] = 1;

            // Negative control: full hold (< 3 t free) refuses cleanly without burning Charity or overloading.
            c.Company.Cargo[Good.Sugar] = c.Hold - 1;
            Assert.False(c.CanRequestPortCharity);
            var fullReply = c.Buy(Good.Provisions, 1);
            Assert.False(fullReply.Done);
            Assert.Contains("3 tons", fullReply.Text, StringComparison.OrdinalIgnoreCase);
            Assert.False(port.Charity);
            Assert.Equal(1, c.Company.Cargo[Good.Provisions], 8);

            // Free 3 tons -> succeeds, adds 3 t, reports resulting 4 tons.
            c.Company.Cargo[Good.Sugar] = c.Hold - 4;
            Assert.True(c.CanRequestPortCharity);
            var granted = c.Buy(Good.Provisions, 1);
            Assert.True(granted.Done);
            Assert.Equal(4, c.Company.Cargo[Good.Provisions], 8);
            Assert.Contains("4 tons of provisions", granted.Text, StringComparison.Ordinal);

            // Negative control: repeat request in same visit fails with clear already-granted message.
            Assert.False(c.CanRequestPortCharity);
            var repeat = c.Buy(Good.Provisions, 1);
            Assert.False(repeat.Done);
            Assert.Contains("already granted", repeat.Text, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(4, c.Company.Cargo[Good.Provisions], 8);
        }

        // Negative control: >= 2 t provisions does not trigger emergency gift.
        var enoughFood = Start();
        Assert.True(Call(enoughFood, "antigua").Done);
        enoughFood.Company.Chest = enoughFood.Company.Fortune = 0;
        enoughFood.Company.Cargo[Good.Provisions] = 2;
        Assert.False(enoughFood.CanRequestPortCharity);
        Assert.False(enoughFood.Buy(Good.Provisions, 1).Done);
    }

    [Fact]
    public void Issue193_Crit4_TavernWatch_Heat5Vs6_StepAside_Rank_Word54Vs55_FormulaAndPersistence()
    {
        // Heat 5 vs 6 boundary with identical willing recruits.
        var c = Start();
        Assert.True(Call(c, "antigua").Done);
        var port = c.State.Ports["antigua"];
        port.Men = 20;
        port.Heat = 5;
        Assert.False(c.GuardInterceptsTavern);
        port.Heat = 6;
        Assert.True(c.GuardInterceptsTavern);

        // Step aside: 0 heat added, 0 recruits added, persists across reload.
        var leaveCopy = Reload(c);
        var menBeforeLeave = leaveCopy.State.Ports["antigua"].Men;
        Assert.True(leaveCopy.SettleTavernGuard("leave").Done);
        Assert.Equal(6, leaveCopy.State.Ports["antigua"].Heat, 8);
        Assert.Equal(menBeforeLeave, leaveCopy.State.Ports["antigua"].Men, 8);
        Assert.False(Reload(leaveCopy).GuardInterceptsTavern);
        Assert.False(leaveCopy.SettleTavernGuard("testimony").Done); // Negative control: no second resolution.

        // Rank papers: fails without rank (+2 heat), succeeds with rank.
        var noRank = Reload(c);
        Assert.False(noRank.SettleTavernGuard("papers").Done);
        Assert.Equal(8, noRank.State.Ports["antigua"].Heat, 8);
        Assert.False(noRank.GuardInterceptsTavern);

        var withRank = Reload(c);
        withRank.With(withRank.RulerOf("antigua")).Rank = 1;
        var rankMenBefore = withRank.State.Ports["antigua"].Men;
        var expectedRankBoost = Math.Max(8, 5 / Math.Max(0.1, withRank.RecruitingAppeal));
        Assert.True(withRank.SettleTavernGuard("papers").Done);
        Assert.Equal(6, withRank.State.Ports["antigua"].Heat, 8);
        Assert.Equal(rankMenBefore + expectedRankBoost, withRank.State.Ports["antigua"].Men, 8);

        // Word 54 (fails, +2 heat) vs Word 55 (succeeds with exact formula including 0.1 floor).
        var word54 = Reload(c);
        word54.State.Renown.Word = 54;
        Assert.False(word54.SettleTavernGuard("testimony").Done);
        Assert.Equal(8, word54.State.Ports["antigua"].Heat, 8);

        var word55 = Reload(c);
        word55.State.Renown.Word = 55;
        word55.State.Ports["antigua"].Men = 100; // Keep Willing > 0 even at very low RecruitingAppeal.
        word55.Company.Repute = 0.05; // Forces RecruitingAppeal below 0.1 -> tests 0.1 floor (5 / 0.1 = 50)!
        word55.Company.Morale = 0;
        Assert.True(word55.RecruitingAppeal < 0.1);
        Assert.True(word55.GuardInterceptsTavern);
        var lowMenBefore = word55.State.Ports["antigua"].Men;
        Assert.True(word55.SettleTavernGuard("testimony").Done);
        Assert.Equal(lowMenBefore + 50, word55.State.Ports["antigua"].Men, 8);
        Assert.False(Reload(word55).GuardInterceptsTavern);
    }

    [Fact]
    public void Issue193_Crit5_BartenderRemainsReachableDuringWatch_And_ClearsOnResolution()
    {
        var c = Start();
        Assert.True(Call(c, "antigua").Done);
        var port = c.State.Ports["antigua"];
        port.Heat = 6;
        port.Men = 20;
        Assert.True(c.GuardInterceptsTavern);

        // Bartender remains reachable while the watch is present (preserving COM-088 design decision).
        Assert.True(c.CanConsultBartender);
        Assert.NotNull(c.BartenderService());
        Assert.NotNull(c.BartenderFitting(Fitting.CleanHull));

        // Settling the watch clears the interruption while keeping bartender advice available.
        Assert.True(c.SettleTavernGuard("leave").Done);
        Assert.False(c.GuardInterceptsTavern);
        Assert.False(Reload(c).GuardInterceptsTavern);
        Assert.True(c.CanConsultBartender);
        Assert.NotNull(c.BartenderService());

        // Negative control: bartender is unavailable at sea.
        Assert.True(c.LeavePort().Done);
        Assert.False(c.CanConsultBartender);
        Assert.Null(c.BartenderService());
    }
}
