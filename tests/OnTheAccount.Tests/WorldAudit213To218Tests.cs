using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

/// <summary>
/// Comprehensive verification and negative-control suite covering World/Geography Part 1 audit issues #213–#218.
/// </summary>
public sealed class WorldAudit213To218Tests
{
    private static readonly string[] PermanentAdditions =
        ["baracoa", "trinidad", "trujillo", "cap", "grenada", "bonaire", "saba", "kalinago", "miskitu"];

    private static Career Start(ulong seed = 8, int year = 1660, Difficulty difficulty = Difficulty.AbleSeaman,
        CaptainProfile? profile = null, bool homePort = false)
    {
        var career = new Career(GameData.Rules, seed, profile: profile, difficulty: difficulty, homePort: homePort, startYear: year);
        career.State.Peace = double.MaxValue;
        return career;
    }

    private static void JumpTo(Career career, DateOnly date)
    {
        var target = date.DayNumber - Career.OpeningDate(career.StartYear).DayNumber;
        career.World.Skip(target - career.Day);
        career.State.Calendar = target;
        career.State.Moved = target;
    }

    private static void VisitMinor(Career career, Settlement site)
    {
        if (career.State.InPort is not null) Assert.True(career.LeavePort().Done);
        if (career.VisitingSettlement is not null) Assert.True(career.LeaveSettlement().Done);
        career.Stand(career.Rules.Chart.Aim(site.Mark), 0);
        Assert.True(career.VisitSettlement(site).Done);
    }

    private static void ArriveDispatch(Career career, Vessel ship)
    {
        if (ship.Lying) career.Pass(ship.SailsOn - career.Day + 0.4);
        Assert.False(ship.Lying);
        Assert.NotEmpty(ship.Way);
        var total = Enumerable.Range(1, ship.Way.Length - 1).Sum(i => (ship.Way[i] - ship.Way[i - 1]).Length);
        ship.Along = total + 100;
        ship.SailsOn = career.Day - 1;
        career.Pass(0.2);
    }

    // -------------------------------------------------------------------------
    // Issue #213: Charted markets and shore services
    // -------------------------------------------------------------------------

    [Fact]
    public void Issue213_C1_FiveCommonOpeningYearsHaveExpectedMarketsAdditionsAndMinorNetwork()
    {
        var expected = new (int Year, int Active, int Shared)[]
        {
            (1600, 37, 28),
            (1620, 41, 32),
            (1640, 48, 39),
            (1660, 52, 43),
            (1680, 51, 42),
        };

        foreach (var (year, activeCount, sharedCount) in expected)
        {
            var c = Start(seed: 8, year: year);
            var active = c.ActivePorts.ToHashSet();
            Assert.Equal(activeCount, active.Count);
            Assert.All(PermanentAdditions, add => Assert.Contains(add, active));
            Assert.Equal(sharedCount, active.Count(k => !PermanentAdditions.Contains(k)));

            Assert.Equal(34, c.Settlements.Count);
            Assert.Equal(34, c.Settlements.Select(s => s.Mark).Distinct().Count());
            foreach (var crown in Career.Crowns)
                Assert.Equal(4, c.Settlements.Count(s => s.Kind == SettlementKind.European && s.Nation == crown));
            Assert.Equal(6, c.Settlements.Count(s => s.Kind == SettlementKind.Mission));
            Assert.Equal(4, c.Settlements.Count(s => s.Kind == SettlementKind.Mission && s.Nation == Nation.Spain));
            Assert.Equal(2, c.Settlements.Count(s => s.Kind == SettlementKind.Mission && s.Nation == Nation.France));
            Assert.Equal(6, c.Settlements.Count(s => s.Kind == SettlementKind.Village));
            Assert.Equal(3, c.Settlements.Count(s => s.Kind == SettlementKind.Village && s.Nation == Nation.Kalinago));
            Assert.Equal(3, c.Settlements.Count(s => s.Kind == SettlementKind.Village && s.Nation == Nation.Miskitu));
            Assert.Equal(6, c.Settlements.Count(s => s.Kind == SettlementKind.Haven));
        }
    }

    [Fact]
    public void Issue213_C2_ShallowAndDeepVesselsRespectDepthAndDistinguishableBerths()
    {
        var c = Start(seed: 8, year: 1660);
        Assert.True(c.LeavePort().Done);
        var chart = c.Rules.Chart;

        // Verify all harbour berths lie in navigable water and neighboring approaches are distinguishable.
        var berths = chart.Map.Harbours.ToArray();
        Assert.All(berths, h => Assert.True(chart.FromShore(h.Value.Anchorage()) > 0, $"{h.Key} berth not in water"));
        foreach (var (a, b) in new[] { ("bonaire", "curacao"), ("bahama", "eleuthera"), ("martin", "eustatius") })
        {
            var gap = (chart.Aim(a) - chart.Aim(b)).Length;
            Assert.True(gap >= 162, $"{a}/{b} berths too close ({gap:0.#} m)");
            Assert.NotEqual(c.PortApproach(a), c.PortApproach(b));
            var route = chart.Route(a, b);
            Assert.Equal(chart.Aim(b), route[^1]);
            Assert.All(route, pt => Assert.Equal(pt, chart.Inside(pt)));
        }

        // Find an actual shoal spot (FromShoal < -5, FromShore > 15) and sail shallow vs deep across it.
        var bank = chart.Map.Banks.First();
        var shoalSpot = new Vec2(bank.X, bank.Z);
        Assert.True(chart.FromShoal(shoalSpot) < 0);

        var shallowCareer = Start(seed: 8, year: 1660);
        Assert.True(shallowCareer.LeavePort().Done);
        var shallow = shallowCareer.World.AddShip(shallowCareer.Rules.Ships["war_canoe"], shoalSpot, 90, "war_canoe");
        shallowCareer.World.TakeCommand(shallow, keepOld: false);

        var deepCareer = Start(seed: 8, year: 1660);
        Assert.True(deepCareer.LeavePort().Done);
        var deep = deepCareer.World.AddShip(deepCareer.Rules.Ships["treasure_galleon"], shoalSpot, 90, "treasure_galleon");
        deepCareer.World.TakeCommand(deep, keepOld: false);

        for (var i = 0; i < 15; i++)
        {
            shallowCareer.World.Step(new Command.HoldWind(270, 1));
            deepCareer.World.Step(new Command.HoldWind(270, 1));
        }
        Assert.Equal(1.0, shallow.Hull, 6);
        Assert.True(deep.Hull < 1.0, "Deep-draft hull crossing shoals must take hull damage.");

        // Negative control: same deep hull in clear deep water takes zero shoal harm.
        var deepOpenCareer = Start(seed: 8, year: 1660);
        Assert.True(deepOpenCareer.LeavePort().Done);
        var deepOpen = deepOpenCareer.World.AddShip(deepOpenCareer.Rules.Ships["treasure_galleon"], new Vec2(300, 2260), 90, "treasure_galleon");
        deepOpenCareer.World.TakeCommand(deepOpen, keepOld: false);
        Assert.True(chart.FromShoal(deepOpen.Position) > 50);
        for (var i = 0; i < 15; i++)
            deepOpenCareer.World.Step(new Command.HoldWind(270, 1));
        Assert.Equal(1.0, deepOpen.Hull, 6);
        Assert.False(deepOpen.InShoals);
    }

    [Theory]
    [InlineData("panama")]
    [InlineData("granada")]
    [InlineData("principe")]
    public void Issue213_C3_InlandPortsUseCoastalLandingExactTravelDaysYardAccessAndSeparateScouts(string port)
    {
        var c = Start(seed: 8, year: 1660);
        Assert.True(c.LeavePort().Done);
        var chart = c.Rules.Chart;
        var harbour = chart.Map.Harbours[port];
        Assert.NotNull(harbour.Inland);

        var expectedWalk = Math.Max(0.5, Math.Ceiling((harbour.Inland!.Value - harbour.Town()).Length / 125.0) / 2.0);
        Assert.Equal(expectedWalk, c.InlandJourneyDays(port), 6);

        // Peaceful market visit + shipyard repair via designated coastal landing.
        c.Stand(chart.Aim(port), harbour.Seaward);
        var before = c.Day;
        Assert.True(c.EnterPort().Done);
        Assert.Equal(before + c.Rules.Data.Trade.VisitDays + expectedWalk, c.Day, 4);

        c.Company.Chest = 5000;
        c.Player.Fit(0.75, 0.80);
        Assert.True(c.Town(port).Yard > 0);
        var quote = c.QuoteYardWork();
        Assert.Null(quote.Closed);
        Assert.True(c.RepairVessel(null, replaceGuns: true).Done);
        Assert.Equal(1.0, c.Player.Hull, 6);

        var arrived = c.Day;
        Assert.True(c.LeavePort().Done);
        Assert.Equal(arrived + expectedWalk, c.Day, 4);
        Assert.Equal(chart.Aim(port), c.Player.Position);

        // Separate scout party lands from the coastal berth and can return to the stationary boat.
        c.Player.Fit(crew: c.Flagship.Crew);
        var walk = c.SendScouts(0);
        Assert.NotNull(walk);
        var step = Enumerable.Range(0, 8).Select(i => c.ShoreStep(walk!, i * 45)).First(p => c.CannotWalkAshore(walk!, p) is null);
        Assert.True(c.WalkAshore(walk!, step).Done);
        Assert.Equal(walk!.Ship, c.Player.Position);
        // Negative control: scouts cannot step into water or 500 m beyond the boat.
        Assert.False(c.WalkAshore(walk!, walk.Beach + new Vec2(500, 0)).Done);
        Assert.True(c.ReturnScouts(walk!).Done);
        Assert.Equal(walk.Ship, c.Player.Position);
    }

    [Fact]
    public void Issue213_C4_FixedLandmarksVaryingMinorOccupationAndGulfFourthPassage()
    {
        var s8 = Start(seed: 8, year: 1660);
        var s9 = Start(seed: 9, year: 1660);
        Assert.Equal(200, s8.Rules.Chart.Marks.Count);
        Assert.Equal(s8.Rules.Chart.Marks, s9.Rules.Chart.Marks);
        Assert.NotEqual(s8.Settlements.Select(s => s.Mark), s9.Settlements.Select(s => s.Mark));

        var passages = s8.Rules.Chart.Map.Passages;
        var waypoints = s8.Rules.Chart.Map.Waypoints;
        Assert.Equal(4, passages.Count);
        Assert.Equal(6, waypoints.Count);
        Assert.Contains("yucatan", passages.Keys);
        Assert.Empty(passages.Keys.Intersect(waypoints.Keys));
        Assert.True(s8.Rules.Chart.Route("havana", "yucatan").Count > 1);

        // Verify offshore arrivals can actually enter via the Gulf passage (yucatan).
        var gulfOrigins = Enumerable.Range(1, 20)
            .SelectMany(seed => Start((ulong)seed, 1660).State.Vessels)
            .Count(v => v.From == "yucatan");
        Assert.True(gulfOrigins > 0, "Expected offshore arrivals entering via the Gulf passage (yucatan).");
    }

    [Fact]
    public void Issue213_C5_MinorYardsByProsperityAndHavenHammockTwoVersusOneStaple()
    {
        var c = Start(seed: 8, year: 1660);
        var europeans = c.Settlements.Where(s => s.Kind == SettlementKind.European).ToArray();
        Assert.Equal(8, europeans.Count(s => s.Prosperity == SettlementProsperity.Modest));
        Assert.Equal(8, europeans.Count(s => s.Prosperity == SettlementProsperity.Poor));

        var poor = europeans.First(s => s.Prosperity == SettlementProsperity.Poor);
        var modest = europeans.First(s => s.Prosperity == SettlementProsperity.Modest);
        var haven = c.Settlements.First(s => s.Kind == SettlementKind.Haven);

        c.Company.Chest = 5000;
        c.Company.Fortune = 5000;
        var prize = new Prize { Name = "Captured Barque", Kind = "barque", Hull = 0.8, Sails = 0.8, Guns = 8, Ship = -1 };
        c.State.Prizes.Add(prize);
        c.Player.Fit(0.75, 0.80);

        // Poor European site: lacks both repairs and prize sales.
        VisitMinor(c, poor);
        Assert.False(c.HasSettlementYard(poor));
        Assert.NotNull(c.SettlementRepairQuote(poor).Blocked);
        Assert.False(c.RepairAtSettlement(poor).Done);
        Assert.NotNull(c.CannotSellSettlementPrize(poor, prize));
        Assert.False(c.SellSettlementPrize(poor, prize).Done);

        // Modest European site: repairs and prize sales work, hammocks blocked.
        VisitMinor(c, modest);
        Assert.True(c.HasSettlementYard(modest));
        Assert.Null(c.SettlementRepairQuote(modest).Blocked);
        Assert.True(c.RepairAtSettlement(modest).Done);
        Assert.Equal(1.0, c.Player.Hull, 6);
        Assert.Null(c.CannotSellSettlementPrize(modest, prize));
        Assert.NotNull(c.SettlementHammocksQuote(modest).Blocked);

        // Haven: repairs & prize sale work; hammocks withheld at 1 staple unit and offered at 2.
        c.Player.Fit(0.85, 0.85);
        VisitMinor(c, haven);
        Assert.True(c.HasSettlementYard(haven));
        Assert.Null(c.SettlementRepairQuote(haven).Blocked);
        Assert.Null(c.CannotSellSettlementPrize(haven, prize));
        Assert.True(c.SellSettlementPrize(haven, prize).Done);
        Assert.Empty(c.State.Prizes);

        // Negative control: 1 staple unit withholds hammocks without mutating fortune or stock.
        haven.StapleStock = 1;
        var fortuneBefore = c.Company.Fortune;
        Assert.NotNull(c.SettlementHammocksQuote(haven).Blocked);
        Assert.False(c.FitAtSettlementYard(haven).Done);
        Assert.Equal(fortuneBefore, c.Company.Fortune);
        Assert.Equal(1, haven.StapleStock);

        // Exactly 2 staple units permits hammocks and consumes 2 units.
        haven.StapleStock = 2;
        Assert.Null(c.SettlementHammocksQuote(haven).Blocked);
        Assert.True(c.FitAtSettlementYard(haven).Done);
        Assert.Contains(Fitting.Hammocks, c.State.Fittings);
        Assert.Equal(0, haven.StapleStock);
    }

    [Fact]
    public void Issue213_C6_FreshMinorSitesPreserveOpeningManifestsAndCreditPurseWithoutReroll()
    {
        var c = Start(seed: 8, year: 1660);
        c.Company.Chest = 5000;
        var expected = new (SettlementKind Kind, double Purse, double Provisions, int Recruits)[]
        {
            (SettlementKind.Haven, 420, 10, 10),
            (SettlementKind.Village, 220, 10, 0),
            (SettlementKind.Mission, 240, 14, 0),
            (SettlementKind.European, 320, 10, 6),
        };

        foreach (var (kind, openPurse, openProv, openRecruits) in expected)
        {
            var site = kind == SettlementKind.European
                ? c.Settlements.First(s => s.Kind == SettlementKind.European && s.Prosperity == SettlementProsperity.Poor)
                : c.Settlements.First(s => s.Kind == kind);

            Assert.Equal(openPurse, site.Purse);
            Assert.Equal(openProv, site.Provisions);
            Assert.Equal(openRecruits, site.Recruits);

            // First visit must NOT reroll or clamp opening purse, provisions, staple stock, or recruits.
            VisitMinor(c, site);
            Assert.Equal(openPurse, site.Purse);
            Assert.Equal(openProv, site.Provisions);
            Assert.Equal(12, site.StapleStock);
            Assert.Equal(openRecruits, site.Recruits);

            // Buy 2 tons of staple: stock drops by 2 and local purse increases by exact spend.
            var purseBefore = c.Purse;
            var reply = c.BuyAtSettlement(site.Staple, 2);
            Assert.True(reply.Done, reply.Text);
            var paid = purseBefore - c.Purse;
            Assert.True(paid > 0);
            Assert.Equal(10, site.StapleStock);
            Assert.Equal(openPurse + paid, site.Purse, 6);

            // Leave and return immediately (same day) and after 1 day: purchase credit is preserved, not clamped away.
            Assert.True(c.LeaveSettlement().Done);
            VisitMinor(c, site);
            Assert.Equal(10, site.StapleStock);
            Assert.Equal(openPurse + paid, site.Purse, 6);

            Assert.True(c.LeaveSettlement().Done);
            c.Pass(1);
            VisitMinor(c, site);
            Assert.True(site.Purse >= openPurse + paid - 1e-6, $"Purse shrank on return at {kind}: {site.Purse} < {openPurse + paid}");
            Assert.True(site.StapleStock < 12, "Spent stock must not immediately reset to full on revisit.");
            Assert.True(c.LeaveSettlement().Done);
        }

        // Negative control: empty purse cannot buy stock and leaves both stock and settlement purse unchanged.
        var poor = c.Settlements.Last(s => s.Kind == SettlementKind.Village);
        VisitMinor(c, poor);
        c.Company.Chest = 0;
        c.Company.Fortune = 0;
        var beforePurse = poor.Purse;
        var beforeStaple = poor.StapleStock;
        Assert.False(c.BuyAtSettlement(poor.Staple, 1).Done);
        Assert.Equal(beforePurse, poor.Purse);
        Assert.Equal(beforeStaple, poor.StapleStock);
    }

    // -------------------------------------------------------------------------
    // Issue #214: Open-water guidance, supervised helm, map edges, waterways, shore walk
    // -------------------------------------------------------------------------

    [Fact]
    public void Issue214_C1_PassageEstimatesRespondToWindCurrentVesselAndNavigationExpertise()
    {
        var c = Start(seed: 8, year: 1660);
        Assert.True(c.LeavePort().Done);
        c.Stand(c.Rules.Chart.Aim("santiago"), 270);

        // Opposing wind changes estimate in expected direction (available before committing course).
        c.Step(new Command.HoldWind(90, 1.0));
        var tailwind = c.PassageDays("havana");
        c.Step(new Command.HoldWind(270, 0.8));
        var headwind = c.PassageDays("havana");
        Assert.True(tailwind > 0 && headwind > tailwind, $"Expected headwind ({headwind}) > tailwind ({tailwind}).");

        // Vessel profile comparison: fore-and-aft sloop beats square-rigged trade galleon beating upwind,
        // while square-rigged trade galleon catches up downwind.
        c.Step(new Command.HoldWind(270, 1.0));
        var sloopUpwind = c.PassageDays("veracruz");
        var galleon = c.World.AddShip(c.Rules.Ships["trade_galleon"], c.Player.Position, c.Player.Heading, "trade_galleon");
        c.World.TakeCommand(galleon, keepOld: false);
        var galleonUpwind = c.PassageDays("veracruz");
        Assert.True(galleonUpwind > sloopUpwind, $"Expected trade galleon ({galleonUpwind}) slower upwind than sloop ({sloopUpwind}).");

        // Navigation expertise (Navigation specialty vs ordinary) improves passage time and uses finer survey.
        var plain = Start(seed: 8, year: 1660, profile: CaptainProfile.Original with { Specialty = Specialty.Gunnery });
        var expert = Start(seed: 8, year: 1660, profile: CaptainProfile.Original with { Specialty = Specialty.Navigation });
        Assert.True(plain.LeavePort().Done);
        Assert.True(expert.LeavePort().Done);
        plain.Stand(plain.Rules.Chart.Aim("cartagena"), 0);
        expert.Stand(expert.Rules.Chart.Aim("cartagena"), 0);
        plain.Step(new Command.HoldWind(90, 1.0));
        expert.Step(new Command.HoldWind(90, 1.0));
        Assert.True(expert.PassageDays("havana") < plain.PassageDays("havana"));
    }

    [Fact]
    public void Issue214_C2_SupervisedHelmSlowsAtExactThresholdsAndStopsOnStormOrAction()
    {
        var c = Start(seed: 8, year: 1660);
        Assert.True(c.LeavePort().Done);
        var chart = c.Rules.Chart;
        var pilot = new PassagePilot("havana");

        // Clear open water -> 5x pace.
        var clearSea = new Vec2(300, 2260);
        Assert.True(chart.FromShoal(clearSea) > 200);
        c.Stand(clearSea, 0);
        foreach (var existing in c.World.Captains.ToArray()) c.World.Remove(existing.Ship);
        Assert.Equal(5, pilot.Pace(c.World));
        Assert.Null(pilot.Stop(c.World));

        // Shoal threshold: < 38 m drops to 1x; >= 38 m remains 5x.
        var (insideShoalMargin, outsideShoalMargin) = (default(Vec2), default(Vec2));
        foreach (var b in chart.Map.Banks)
        {
            for (var deg = 0; deg < 360; deg += 15)
            {
                var pIn = new Vec2(b.X, b.Z) + Vec2.FromBearing(deg, b.Radius + 18);
                var pOut = new Vec2(b.X, b.Z) + Vec2.FromBearing(deg, b.Radius + 60);
                if (chart.FromShoal(pIn) is > 5 and < 36 && chart.FromShoal(pOut) >= 42 &&
                    (pIn - chart.Aim("havana")).Length > 200 && (pOut - chart.Aim("havana")).Length > 200)
                {
                    (insideShoalMargin, outsideShoalMargin) = (pIn, pOut);
                    break;
                }
            }
            if (insideShoalMargin != default) break;
        }
        Assert.True(chart.FromShoal(insideShoalMargin) < 38);
        Assert.True(chart.FromShoal(outsideShoalMargin) >= 38);
        c.Stand(insideShoalMargin, 0);
        Assert.Equal(1, pilot.Pace(c.World));
        c.Stand(outsideShoalMargin, 0);
        Assert.Equal(5, pilot.Pace(c.World));

        // Destination threshold: < 170 m drops to 1x; > 170 m in clear water remains 5x.
        var dest = chart.Aim("havana");
        var seaward = chart.Map.Harbours["havana"].Seaward;
        var closeDest = dest + Vec2.FromBearing(seaward, 140);
        var farDest = dest + Vec2.FromBearing(seaward, 220);
        Assert.True(chart.FromShoal(closeDest) >= 38 && chart.FromShoal(farDest) >= 38);
        c.Stand(closeDest, seaward + 180);
        Assert.Equal(1, pilot.Pace(c.World));
        c.Stand(farDest, seaward + 180);
        Assert.Equal(5, pilot.Pace(c.World));

        // Traffic threshold: eligible ship < 280 m drops to 1x; > 280 m or Follower/InCompany stays 5x.
        c.Stand(clearSea, 0);
        var other = c.World.AddShip(c.Rules.Ships["sloop"], clearSea + new Vec2(200, 0), 0, "sloop");
        var captain = c.World.AddCaptain(other, Behaviour.Trader, c.Rules.Temperaments.Values.First());
        Assert.Equal(1, pilot.Pace(c.World));

        // Negative control: Follower or InCompany ship within 280 m does NOT slow pace.
        captain.Behaviour = Behaviour.Follower;
        Assert.Equal(5, pilot.Pace(c.World));
        captain.Behaviour = Behaviour.Trader;
        captain.InCompany = true;
        Assert.Equal(5, pilot.Pace(c.World));
        captain.InCompany = false;
        other.MoveTo(clearSea + new Vec2(320, 0), 0, 0);
        Assert.Equal(5, pilot.Pace(c.World));

        // Storm stops supervised helm.
        c.Step(new Command.Brew(clearSea + new Vec2(50, 0), 250, 5000));
        Assert.Equal("Storm ahead", pilot.Stop(c.World));

        // Action / engagement clock stops supervised helm.
        c.Step(new Command.SetClock(ClockSpeed.Engagement));
        Assert.Equal("Action stations", pilot.Stop(c.World));
    }

    [Fact]
    public void Issue214_C3_LandsmanOpenWaterGuidanceAndChartBoundaryWarning()
    {
        var openWater = new Vec2(300, 2260);
        var landsman = Start(seed: 8, year: 1660, difficulty: Difficulty.Landsman);
        Assert.True(landsman.LeavePort().Done);
        landsman.Stand(openWater, 0);

        Assert.True(landsman.IsFarAtSea);
        var guides = landsman.OpenWaterReturnCourses(5);
        Assert.Equal(5, guides.Count);
        Assert.All(guides, g => Assert.True(g.PassageDays > 0 && g.DistanceMetres > 0));
        var prompt = landsman.LandsmanOpenWaterPrompt(currentCourse: null);
        Assert.NotNull(prompt);
        Assert.Equal(guides[0].Harbour, prompt!.Harbour);

        // Negative controls for proactive prompt: setting a course, higher difficulty, or being near shore suppresses it.
        Assert.Null(landsman.LandsmanOpenWaterPrompt(currentCourse: "havana"));
        var able = Start(seed: 8, year: 1660, difficulty: Difficulty.AbleSeaman);
        Assert.True(able.LeavePort().Done);
        able.Stand(openWater, 0);
        Assert.Null(able.LandsmanOpenWaterPrompt(currentCourse: null));
        landsman.Stand(landsman.Rules.Chart.Aim("havana"), 0);
        Assert.False(landsman.IsFarAtSea);
        Assert.Null(landsman.LandsmanOpenWaterPrompt(currentCourse: null));

        // Map boundary: sailing north against the top edge stops movement with AtChartEdge and a clear inward bearing.
        var map = landsman.Rules.Chart.Map;
        var nearNorthEdge = new Vec2(-1220, map.North + 2);
        landsman.Stand(nearNorthEdge, 0); // heading due north (0 deg) into boundary
        for (var i = 0; i < 6; i++)
            landsman.Step(new Command.HoldWind(180, 1.0));
        Assert.True(landsman.Player.AtChartEdge);
        Assert.Equal(map.North, landsman.Player.Position.Z, 4);
        var warning = landsman.ChartEdgeWarning();
        Assert.NotNull(warning);
        Assert.Contains("south", warning!, StringComparison.OrdinalIgnoreCase);

        // Turning onto a navigable southward course clears AtChartEdge and moves into charted water.
        landsman.Stand(new Vec2(-1220, map.North + 300), 180);
        landsman.Step(new Command.HoldWind(0, 1.0));
        Assert.False(landsman.Player.AtChartEdge);
        Assert.Null(landsman.ChartEdgeWarning());
    }

    [Fact]
    public void Issue214_C4_NamedWaterwayLabelsSitInOpenWaterGapsDistinctFromPassagesAndWaypoints()
    {
        var chart = GameData.Chart;
        Assert.Equal(11, chart.Waterways.Count);
        Assert.Contains(chart.Waterways, w => w.Name == "Mona Passage");
        Assert.Contains(chart.Waterways, w => w.Name == "Windward Passage");

        var passageKeys = chart.Map.Passages.Keys.ToHashSet();
        var waypointKeys = chart.Map.Waypoints.Keys.ToHashSet();
        foreach (var w in chart.Waterways)
        {
            Assert.DoesNotContain(w.Key, passageKeys);
            Assert.DoesNotContain(w.Key, waypointKeys);
            Assert.False(chart.Places.ContainsKey(w.Key), $"Waterway {w.Key} must not be a route destination.");
            Assert.True(chart.FromShore(w.Position) > 0, $"{w.Name} at {w.Position} is on land (shore={chart.FromShore(w.Position):0.#}).");
            Assert.True(chart.StillToSail("havana", w.Position) < 1e6, $"{w.Name} is not in navigable water.");
        }

        // Verify Mona Passage lies between Hispaniola (Santo Domingo) and Puerto Rico (San Juan).
        var mona = chart.Waterways.Single(w => w.Key == "mona_passage").Position;
        var santoDomingo = chart.Map.Harbours["santoDomingo"].Town();
        var sanJuan = chart.Map.Harbours["sanJuan"].Town();
        Assert.True(mona.X > santoDomingo.X && mona.X < sanJuan.X);

        // Verify Windward Passage lies between eastern Cuba (Baracoa) and Hispaniola (Port-de-Paix).
        var windward = chart.Waterways.Single(w => w.Key == "windward_passage").Position;
        var baracoa = chart.Map.Harbours["baracoa"].Town();
        var portDePaix = chart.Map.Harbours["portDePaix"].Town();
        Assert.True(windward.X > baracoa.X && windward.X < portDePaix.X);
    }

    [Fact]
    public void Issue214_C5_ScoutWalkKeepsStationaryFlagshipAndReturnsToRecordedBoat()
    {
        var c = Start(seed: 8, year: 1660);
        Assert.True(c.LeavePort().Done);
        var harbour = c.Rules.Chart.Map.Harbours["baracoa"];
        c.Stand(harbour.Anchorage(), harbour.Seaward);
        c.Player.Fit(crew: c.Flagship.Crew);

        var walk = c.SendScouts(0);
        Assert.NotNull(walk);
        var shipAnchor = walk!.Ship;
        for (var stepIndex = 0; stepIndex < 2; stepIndex++)
        {
            var next = Enumerable.Range(0, 8)
                .Select(i => c.ShoreStep(walk, i * 45))
                .First(p => c.CannotWalkAshore(walk, p) is null && !walk.Trail.Any(prev => (prev - p).Length < 5));
            Assert.True(c.WalkAshore(walk, next).Done);
        }

        Assert.Equal(3, walk.Trail.Count);
        Assert.Equal(shipAnchor, c.Player.Position);
        Assert.NotEqual(walk.Beach, walk.Party);
        Assert.True(c.ReturnScouts(walk).Done);
        Assert.Equal(shipAnchor, c.Player.Position);
        // Negative control: returning twice is refused.
        Assert.False(c.ReturnScouts(walk).Done);
    }

    // -------------------------------------------------------------------------
    // Issue #215: Identifiable traffic, treasure ships & wartime smugglers
    // -------------------------------------------------------------------------

    [Fact]
    public void Issue215_C1_DamagedMerchantPersistsAcrossBoundarySaveReloadAndReplacementSchedule()
    {
        var c = Start(seed: 8, year: 1660);
        Assert.True(c.LeavePort().Done);
        c.Pass(15);
        var merchant = c.State.Vessels.First(v => v.Trade == Trade.Merchant && !v.Lying);

        // Enter near boundary and damage the merchant.
        c.Stand(merchant.Position, 0);
        c.State.UntilLooked = 0;
        c.Step();
        var live = Assert.Single(c.World.Ships, s => c.VesselOf(s) == merchant);
        live.Fit(hull: 0.72, sails: 0.68);
        var origName = merchant.Name;
        var origTo = merchant.To;
        var origCargo = merchant.Cargo.ToDictionary();

        // Sail beyond far boundary -> vessel dematerializes while preserving damage and route.
        c.Stand(c.Rules.Chart.Aim("yucatan"), 0);
        c.State.UntilLooked = 0;
        c.Step();
        Assert.Equal(-1, merchant.Ship);

        var reloaded = Career.Load(GameData.Rules, c.Save(), "wld-215-c1");
        var same = reloaded.State.Vessels.Single(v => v.Id == merchant.Id);
        Assert.Equal(origName, same.Name);
        Assert.Equal(origTo, same.To);
        Assert.Equal(0.72, same.Hull, 4);
        Assert.Equal(0.68, same.Sails, 4);
        Assert.Equal(origCargo, same.Cargo);

        // Sight again -> live hull retains damage.
        reloaded.Stand(same.Position, 0);
        reloaded.State.UntilLooked = 0;
        reloaded.Step();
        var reappeared = Assert.Single(reloaded.World.Ships, s => reloaded.VesselOf(s) == same);
        Assert.Equal(0.72, reappeared.Hull, 4);
        Assert.Equal(0.68, reappeared.Sails, 4);

        // Loss schedules replacement in 34–100 days and launches a new ship ID without restoring the old one.
        var beforeReplacements = reloaded.State.Replacements.Count;
        var lostDay = reloaded.Day;
        reloaded.Lose(same, byPlayer: true);
        Assert.DoesNotContain(reloaded.State.Vessels, v => v.Id == merchant.Id);
        Assert.Equal(beforeReplacements + 1, reloaded.State.Replacements.Count);
        var sched = reloaded.State.Replacements[^1];
        Assert.InRange(sched.Day - lostDay, 34, 100);
        reloaded.Pass(sched.Day - reloaded.Day + 1.5);
        Assert.DoesNotContain(reloaded.State.Vessels, v => v.Id == merchant.Id);
    }

    [Fact]
    public void Issue215_C2_SeededTrafficDensityAndOfficialOrderMixConsumeNoPhantomShips()
    {
        var officialSeen = new HashSet<Consignment>();
        foreach (var seed in new ulong[] { 8, 9, 10 })
        {
            var c = Start(seed: seed, year: 1660);
            Assert.True(c.LeavePort().Done);
            var havana = c.Rules.Chart.Aim("havana");
            var veracruz = c.Rules.Chart.Aim("veracruz");
            var havanaShips = new HashSet<int>();
            var veracruzShips = new HashSet<int>();
            var havanaArrivals = 0;
            var veracruzArrivals = 0;
            // Sample the same year on both coasts. Count a dispatch only on actual landfall.
            for (var step = 0; step < 365 * 4; step++)
            {
                var inbound = c.State.Vessels
                    .Where(v => !v.Lying && v.Dispatch is { Purpose: not Consignment.None } mail && v.To == mail.Destination)
                    .Select(v => (Ship: v, Destination: v.To)).ToArray();
                c.Pass(.25);
                var underway = c.State.Vessels.Where(v => !v.Lying).ToArray();
                Assert.Equal(underway.Length, underway.Select(v => v.Id).Distinct().Count());
                foreach (var v in underway)
                {
                    if ((v.Position - havana).Length < 1800) havanaShips.Add(v.Id);
                    if ((v.Position - veracruz).Length < 1800) veracruzShips.Add(v.Id);
                    if (v.Trade == Trade.Warship && v.Dispatch is { Purpose: not Consignment.None } mail)
                        officialSeen.Add(mail.Purpose);
                }
                foreach (var (ship, destination) in inbound)
                {
                    if (!ship.Lying || ship.From != destination) continue;
                    if ((ship.Position - havana).Length < 1800) havanaArrivals++;
                    if ((ship.Position - veracruz).Length < 1800) veracruzArrivals++;
                }
            }
            Assert.NotEmpty(veracruzShips);
            Assert.True(havanaShips.Count > veracruzShips.Count, $"Seed {seed}: Havana {havanaShips.Count}, Veracruz {veracruzShips.Count}");
            Assert.True(havanaArrivals > 0);
            Assert.True(veracruzArrivals > 0);
        }
        Assert.Contains(Consignment.Soldiers, officialSeen);
        Assert.Contains(Consignment.Settlers, officialSeen);
        Assert.Contains(Consignment.Governor, officialSeen);
        Assert.Contains(Consignment.Payroll, officialSeen);
        Assert.Contains(Consignment.Treaty, officialSeen);
    }

    [Fact]
    public void Issue215_C3_SeenVsUnseenOfficialArrivalsApplySameEffectsWithDistinctKnowledge()
    {
        var baseCareer = Start(seed: 8, year: 1660);
        Assert.True(baseCareer.LeavePort().Done);
        var target = "baracoa";
        baseCareer.State.Ports[target].Garrison = 30;
        baseCareer.State.Ports[target].Fort = 10;
        var ship = baseCareer.State.Vessels.First(v => v.Nation == Nation.Spain && v.Trade == Trade.Warship);
        ship.From = "santiago";
        ship.To = target;
        ship.Lying = false;
        ship.Position = baseCareer.Rules.Chart.Aim(target);
        ship.Way = [baseCareer.Rules.Chart.Aim("santiago"), baseCareer.Rules.Chart.Aim(target)];
        ship.Along = (ship.Way[1] - ship.Way[0]).Length - 1;
        ship.Cargo[Good.Provisions] = 5;
        ship.Dispatch = new Dispatch(target, Consignment.Soldiers, new Report("santiago", ship.Name, 0, 5000, 150, 40, 4500, "Governor", "", Career.Goods.ToDictionary(g => g, _ => 35)), Recipient: Nation.Spain);

        var seenBranch = Career.Load(GameData.Rules, baseCareer.Save(), "seen");
        var unseenBranch = Career.Load(GameData.Rules, baseCareer.Save(), "unseen");

        // Position player right next to arrival on seenBranch, far away on unseenBranch.
        seenBranch.Stand(seenBranch.Rules.Chart.Aim(target), 0);
        unseenBranch.Stand(unseenBranch.Rules.Chart.Aim("veracruz"), 0);

        var seenLogsBefore = seenBranch.Log.Count;
        var unseenLogsBefore = unseenBranch.Log.Count;
        seenBranch.Pass(0.5);
        unseenBranch.Pass(0.5);

        // Identical destination military/postal effects on both branches and after reload.
        Assert.Equal(75, seenBranch.State.Ports[target].Garrison);
        Assert.Equal(75, unseenBranch.State.Ports[target].Garrison);
        Assert.Equal(14, seenBranch.State.Ports[target].Fort);
        Assert.Equal(14, unseenBranch.State.Ports[target].Fort);
        Assert.True(seenBranch.State.Ports[target].Post.ContainsKey("santiago"));
        Assert.True(unseenBranch.State.Ports[target].Post.ContainsKey("santiago"));

        // Knowledge differs: seen branch logged the cargo arrival at sea; unseen branch stayed silent until visiting port.
        Assert.Contains(seenBranch.Log.Skip(seenLogsBefore), l => l.Kind == LogKind.Trade && l.Text.Contains(ship.Name));
        Assert.DoesNotContain(unseenBranch.Log.Skip(unseenLogsBefore), l => l.Text.Contains(ship.Name));

        var reloadedUnseen = Career.Load(GameData.Rules, unseenBranch.Save(), "unseen-reload");
        Assert.Equal(75, reloadedUnseen.State.Ports[target].Garrison);
        Assert.Null(reloadedUnseen.Knows("santiago"));
        reloadedUnseen.Stand(reloadedUnseen.Rules.Chart.Aim(target), 0);
        Assert.True(reloadedUnseen.EnterPort().Done);
        Assert.NotNull(reloadedUnseen.Knows("santiago"));
    }

    [Fact]
    public void Issue215_C4_IndependentTreasureSailingsGenerateBetweenWealthyPortsOutsideConvoySeason()
    {
        // Start in July (strictly outside April–May silver convoy season) and let ordinary Spanish merchants sail between rich ports.
        var rich = Start(seed: 8, year: 1660);
        Assert.True(rich.LeavePort().Done);
        JumpTo(rich, new DateOnly(1660, 7, 1));
        Assert.Null(rich.State.SilverConvoy);

        rich.Pass(45);
        var treasureShips = rich.State.Vessels
            .Where(v => v.Dispatch?.Purpose == Consignment.Treasure && rich.State.SilverConvoy?.Includes(v.Id) != true)
            .ToArray();
        Assert.NotEmpty(treasureShips);
        var treasure = treasureShips[0];
        Assert.Equal("treasure ship", rich.Purpose(treasure));
        Assert.True(treasure.Dispatch!.Payroll >= 1200, $"Expected measurable extra bullion (>=1200), got {treasure.Dispatch.Payroll}.");
        Assert.True(treasure.Gold >= treasure.Dispatch.Payroll);

        // Barmaid can report an independent treasure ship in nearby waters.
        var harbour = treasure.From;
        rich.Stand(rich.Rules.Chart.Aim(harbour), 0);
        Assert.True(rich.EnterPort().Done);
        treasure.Position = rich.Rules.Chart.Aim(harbour) + new Vec2(200, 0);
        treasure.Lying = false;
        treasure.Way = [rich.Rules.Chart.Aim(harbour), rich.Rules.Chart.Aim(treasure.To)];
        var leads = rich.BarmaidLeads();
        Assert.Contains(leads, l => l.Kind == BarmaidLeadKind.Transport && l.Transport == Consignment.Treasure && l.VesselId == treasure.Id);

        // Negative control: depress ALL port wealths below the rich-route threshold -> zero autonomous treasure ships launch!
        var poor = Start(seed: 8, year: 1660);
        Assert.True(poor.LeavePort().Done);
        JumpTo(poor, new DateOnly(1660, 7, 1));
        foreach (var p in poor.State.Ports.Values)
        {
            p.Wealth = 1200;
            p.Purse = 1200;
        }
        foreach (var v in poor.State.Vessels)
            if (v.Dispatch?.Purpose == Consignment.Treasure) v.Dispatch = null;
        poor.Pass(45);
        Assert.DoesNotContain(poor.State.Vessels, v => v.Dispatch?.Purpose == Consignment.Treasure);
    }

    [Fact]
    public void Issue215_C5_WartimeSmugglersHaveDistinctSightingRoleWhilePreservingPlayerBoatSmuggling()
    {
        // Active war (1660 opens with England/Spain, France/Spain, England/Netherlands wars) generates NPC smugglers.
        var war = Start(seed: 8, year: 1660);
        Assert.True(war.LeavePort().Done);
        Vessel? runner = null;
        for (var d = 0; d < 45 && runner is null; d++)
        {
            war.Pass(1);
            runner = war.State.Vessels.FirstOrDefault(v => v.Dispatch?.Purpose == Consignment.Smuggler && !v.Lying);
        }
        Assert.NotNull(runner);
        Assert.Equal("smuggler", war.Purpose(runner!));
        Assert.True(war.AtWar(runner.Nation, war.RulerOf(runner.To)), "Smuggler destination must be an enemy crown harbour.");

        // Barmaid can report a nearby wartime smuggler in local waters.
        var smugglerOrigin = runner.From;
        var smugglerCopy = Career.Load(GameData.Rules, war.Save(), "smuggler-barmaid");
        var copiedRunner = smugglerCopy.State.Vessels.Single(v => v.Id == runner.Id);
        smugglerCopy.Stand(smugglerCopy.Rules.Chart.Aim(smugglerOrigin), 0);
        if (smugglerCopy.EnterPort().Done)
        {
            copiedRunner.Position = smugglerCopy.Rules.Chart.Aim(smugglerOrigin) + new Vec2(200, 0);
            copiedRunner.Lying = false;
            copiedRunner.Way = [smugglerCopy.Rules.Chart.Aim(smugglerOrigin), smugglerCopy.Rules.Chart.Aim(copiedRunner.To)];
            Assert.Contains(smugglerCopy.BarmaidLeads(), l => l.Kind == BarmaidLeadKind.Transport && l.Transport == Consignment.Smuggler);
        }

        // Routine merchant in equivalent waters keeps ordinary "merchant" sighting label.
        var ordinary = war.State.Vessels.First(v => v.Trade == Trade.Merchant && v.Dispatch is null or { Purpose: Consignment.None } && war.State.SilverConvoy?.Includes(v.Id) != true);
        Assert.Equal("merchant", war.Purpose(ordinary));

        // Arrival delivers contraband into the enemy port and immediately sends the smuggler back out.
        var targetPort = war.State.Ports[runner.To];
        var deliveriesBefore = targetPort.Deliveries;
        ArriveDispatch(war, runner);
        Assert.True(targetPort.Deliveries > deliveriesBefore);
        Assert.Contains("smuggler", targetPort.Tidings, StringComparison.OrdinalIgnoreCase);

        // Negative control 1: under universal peace, zero autonomous smugglers launch across all 45 daily ticks.
        var peace = Start(seed: 8, year: 1660);
        Assert.True(peace.LeavePort().Done);
        foreach (var pact in peace.State.Pacts) { pact.Crown = false; pact.Local = false; pact.Until = 0; }
        foreach (var v in peace.State.Vessels)
            if (v.Dispatch?.Purpose == Consignment.Smuggler) v.Dispatch = null;
        for (var d = 0; d < 45; d++)
        {
            peace.Pass(1);
            Assert.DoesNotContain(peace.State.Vessels, v => v.Dispatch?.Purpose == Consignment.Smuggler);
        }

        // Negative control 2: player's own boat-based smuggling at a closed harbour remains intact.
        var smuggleCareer = Start(seed: 8, year: 1660);
        Assert.True(smuggleCareer.LeavePort().Done);
        smuggleCareer.State.Standing[Nation.Spain] = -100;
        smuggleCareer.Stand(smuggleCareer.Rules.Chart.Aim("havana"), 0);
        smuggleCareer.Company.Cargo[Good.Luxuries] = 5;
        Assert.Equal("havana", smuggleCareer.ClosedHarbour);
        var boat = smuggleCareer.Boatload(Good.Luxuries, 2);
        Assert.NotNull(boat);
        Assert.True(boat!.Pesos > 0 && boat.Risk > 0);
    }

    // -------------------------------------------------------------------------
    // Issue #216: Five opening eras
    // -------------------------------------------------------------------------

    [Fact]
    public void Issue216_C1_C2_OpeningMatrixAndConsistentEraFlagsAndAccess()
    {
        // C1: Active shared counts 28/32/39/43/42 + 9 permanent additions across 1600..1680.
        var expectedShared = new Dictionary<int, int> { [1600] = 28, [1620] = 32, [1640] = 39, [1660] = 43, [1680] = 42 };
        foreach (var (year, count) in expectedShared)
        {
            var c = Start(seed: 8, year: year);
            var shared = c.ActivePorts.Where(k => !PermanentAdditions.Contains(k)).ToArray();
            Assert.Equal(count, shared.Length);
            Assert.All(shared, k =>
            {
                var p = c.State.Ports[k];
                Assert.True(p.Population >= 300 && p.Wealth >= 400 && p.Garrison >= 0);
            });
        }

        // C2: 1620 Curaçao (Spain) vs 1640 Curaçao (Netherlands); 1640 Petit-Goâve (Spain) vs 1660 Petit-Goâve (France); pirate refuges open even when hostile.
        var c1620 = Start(seed: 8, year: 1620);
        Assert.Equal(Nation.Spain, c1620.RulerOf("curacao"));
        Assert.Equal(Nation.Spain, c1620.ChartPortDetail("curacao").Nation);
        c1620.State.Standing[Nation.Spain] = -100;
        Assert.NotNull(c1620.Refusal("curacao"));
        Assert.Equal("shut to you", c1620.ChartPortDetail("curacao").Access);
        // Pirate refuge Tortuga stays open even when hostile to Spain & France.
        c1620.State.Standing[Nation.France] = -100;
        Assert.Equal(Nation.Pirates, c1620.RulerOf("tortuga"));
        Assert.Null(c1620.Refusal("tortuga"));
        Assert.Equal("takes anyone", c1620.ChartPortDetail("tortuga").Access);

        var c1640 = Start(seed: 8, year: 1640);
        Assert.Equal(Nation.Netherlands, c1640.RulerOf("curacao"));
        Assert.Equal(Nation.Spain, c1640.RulerOf("petitGoave"));
        Assert.Equal(Nation.England, c1640.RulerOf("montserrat"));
        Assert.Equal(Nation.France, c1640.RulerOf("martin"));

        var c1660 = Start(seed: 8, year: 1660);
        Assert.Equal(Nation.France, c1660.RulerOf("petitGoave"));
        Assert.Equal(Nation.Pirates, c1660.RulerOf("catalina"));
        Assert.Equal(Nation.Pirates, c1660.RulerOf("keys"));
        Assert.Equal(Nation.Pirates, c1660.RulerOf("bahama"));
    }

    [Fact]
    public void Issue216_C3_SeedRepeatabilityAndFixedVsVaryingOpeningFields()
    {
        foreach (var year in new[] { 1600, 1620, 1640, 1660, 1680 })
        {
            var a1 = Start(seed: 8, year: year);
            var a2 = Start(seed: 8, year: year);
            var b1 = Start(seed: 9, year: year);

            // Repeatability: same seed produces identical opening port and settlement state.
            Assert.Equal(a1.Settlements.Select(s => s.Mark), a2.Settlements.Select(s => s.Mark));
            foreach (var port in new[] { "havana", "eleuthera" })
            {
                Assert.Equal(a1.State.Ports[port].Population, a2.State.Ports[port].Population);
                Assert.Equal(a1.State.Ports[port].Wealth, a2.State.Ports[port].Wealth);
                Assert.Equal(a1.State.Ports[port].Garrison, a2.State.Ports[port].Garrison);
                Assert.Equal(a1.State.Ports[port].Stores[Good.Sugar], a2.State.Ports[port].Stores[Good.Sugar], 8);

                // Across seeds: population, wealth, and garrison are fixed era baselines while stores & settlements vary.
                Assert.Equal(a1.State.Ports[port].Population, b1.State.Ports[port].Population);
                Assert.Equal(a1.State.Ports[port].Wealth, b1.State.Ports[port].Wealth);
                Assert.Equal(a1.State.Ports[port].Garrison, b1.State.Ports[port].Garrison);
            }
            Assert.NotEqual(a1.Settlements.Select(s => s.Mark), b1.Settlements.Select(s => s.Mark));
            Assert.NotEqual(a1.State.Ports["havana"].Stores[Good.Sugar], b1.State.Ports["havana"].Stores[Good.Sugar]);
        }
    }

    [Fact]
    public void Issue216_C4_OpeningDateSeasonalWindowsMonthEndLeapDayAndClockPaces()
    {
        foreach (var year in new[] { 1600, 1620, 1640, 1660, 1680 })
        {
            var c = Start(seed: 8, year: year);
            Assert.Equal(new DateOnly(year, 3, 1), c.Date);
            Assert.False(Passage.HurricaneSeason(c.Date));
            Assert.True(Passage.HurricaneSeason(new DateOnly(year, 6, 1)));
        }

        var cal = Start(seed: 8, year: 1640);
        Assert.True(cal.LeavePort().Done);
        // Ordinary month end: 31 March -> 1 April.
        JumpTo(cal, new DateOnly(1640, 3, 31));
        cal.Pass(1);
        Assert.Equal(new DateOnly(1640, 4, 1), cal.Date);

        // Leap day: 28 Feb 1644 -> 29 Feb 1644 -> 1 Mar 1644.
        JumpTo(cal, new DateOnly(1644, 2, 28));
        cal.Pass(1);
        Assert.Equal(new DateOnly(1644, 2, 29), cal.Date);
        cal.Pass(1);
        Assert.Equal(new DateOnly(1644, 3, 1), cal.Date);

        // Travel vs Engagement documented pace (2.5 s/day vs 180 s/day, with exponential easing over ~1 s).
        Assert.Equal(2.5, cal.Rules.Tuning.Clock.TravelSecondsPerDay, 6);
        Assert.Equal(180.0, cal.Rules.Tuning.Clock.EngagementSecondsPerDay, 6);
        cal.World.Step(new Command.SetClock(ClockSpeed.Travel));
        for (var i = 0; i < 60; i++) cal.World.Step();
        var dayBefore = cal.Day;
        for (var i = 0; i < 30; i++) cal.World.Step();
        var travelStep = cal.Day - dayBefore;
        cal.World.Step(new Command.SetClock(ClockSpeed.Engagement));
        for (var i = 0; i < 120; i++) cal.World.Step();
        dayBefore = cal.Day;
        for (var i = 0; i < 30; i++) cal.World.Step();
        var battleStep = cal.Day - dayBefore;
        Assert.True(travelStep > battleStep * 50, $"Expected travel pace ({travelStep}) >> engagement pace ({battleStep}).");
    }

    // -------------------------------------------------------------------------
    // Issue #217: Chart and town audience strength, symbols, detail panel, romance & rivals
    // -------------------------------------------------------------------------

    [Fact]
    public void Issue217_C1_LocalWealthAndPolicyGarrisonRecoveryLeaveUnrelatedTownsUntouched()
    {
        var c = Start(seed: 8, year: 1660);
        Assert.True(c.LeavePort().Done);
        foreach (var p in c.State.Ports.Values)
            p.StormUntil = c.Day + 120; // isolate from random storm rolls

        // Keep control port healthy; give shocked port a wealth drop; deplete soldier port; starve hungry port; sicken ill port.
        var shocked = c.State.Ports["baracoa"];
        var soldierPort = c.State.Ports["trinidad"];
        var hungryPort = c.State.Ports["trujillo"];
        var illPort = c.State.Ports["campeche"];
        var unrelated = c.State.Ports["antigua"];

        shocked.Wealth = 500;
        shocked.Leaning = Leaning.Trader;
        soldierPort.Garrison = 25;
        soldierPort.Fort = 10;
        soldierPort.Leaning = Leaning.Soldier;
        hungryPort.Stores[Good.Provisions] = 0;
        hungryPort.Garrison = 100;
        illPort.Garrison = 100;
        c.TriggerMalariaOutbreak("campeche");

        var unrelatedBefore = unrelated.Wealth;
        var unrelatedExpectedBase = c.Rules.Data.Towns["antigua"].Purse;
        // Set unrelated to its exact baseline so local recovery keeps it stable despite Baracoa's shock.
        unrelated.Wealth = unrelatedExpectedBase;
        unrelated.Stores[Good.Provisions] = c.Rules.Data.Towns["antigua"].Stores[Good.Provisions].Usual;

        // Verify audience drivers explain the active state.
        Assert.Contains("Trader policy", c.AssessPort("baracoa").Drivers);
        Assert.Contains("Soldier policy", c.AssessPort("trinidad").Drivers);
        Assert.Contains("Food shortage", c.AssessPort("trujillo").Drivers);
        Assert.Contains("Malaria", c.AssessPort("campeche").Drivers);

        // Advance cleanly to day 29, preserve hunger and active malaria right into the day-30 tick (isolating from medicine delivery).
        foreach (var v in c.State.Vessels) v.Lying = true;
        foreach (var v in c.State.Vessels) v.SailsOn = double.MaxValue;
        c.Pass(29);
        hungryPort.Stores[Good.Provisions] = 0;
        illPort.MalariaUntil = c.Day + 60;
        c.Pass(1);

        Assert.True(shocked.Wealth > 500, "Trader shocked port should recover locally.");
        Assert.Equal(33, soldierPort.Garrison);
        Assert.Equal(11, soldierPort.Fort);
        Assert.True(hungryPort.Garrison < 100, "Hungry port should lose garrison on monthly tick.");
        Assert.True(illPort.Garrison < 100, "Malaria port should lose garrison on monthly tick.");
        Assert.Equal(unrelatedExpectedBase, unrelated.Wealth, 2);
        Assert.True(unrelatedBefore > 0);
    }

    [Fact]
    public void Issue217_C2_DynamicPortAssessmentChangesBetweenLeanAndFlourishingWhileRetainingStory()
    {
        var c = Start(seed: 8, year: 1660);
        const string port = "havana";
        var originalStory = c.Town(port).Story;
        Assert.False(string.IsNullOrWhiteSpace(originalStory));

        // Lean state.
        var p = c.State.Ports[port];
        p.Wealth = 900;
        p.Population = 800;
        p.Garrison = 40;
        var lean = c.AssessPort(port);

        // Flourishing state.
        p.Wealth = 6500;
        p.Population = 12000;
        p.Garrison = 260;
        var flourishing = c.AssessPort(port);

        Assert.Equal(0, lean.WealthBand);
        Assert.Equal(4, flourishing.WealthBand);
        Assert.NotEqual(lean.ArrivalNote, flourishing.ArrivalNote);
        Assert.NotEqual(lean.SettlementClass, flourishing.SettlementClass);
        Assert.Equal("Small settlement", lean.SettlementClass);
        Assert.Equal("Grand citadel", flourishing.SettlementClass);
        Assert.Equal("Struggling", lean.Inhabitants);
        Assert.Equal("Affluent", flourishing.Inhabitants);
        Assert.Equal(originalStory, c.Town(port).Story);

        // Negative control: malaria outbreak degrades inhabitants to Hard-pressed even when wealthy.
        c.TriggerMalariaOutbreak(port);
        Assert.Equal("Hard-pressed", c.AssessPort(port).Inhabitants);
    }

    [Fact]
    public void Issue217_C3_GradedMapThresholdsEarlyErasAndLayerTrafficVisibility()
    {
        // Exact boundary checks: 4,999 vs 5,000 wealth; 120 vs 150 soldiers; population tiers.
        Assert.Equal(0, ChartSymbols.WealthTier(1499));
        Assert.Equal(1, ChartSymbols.WealthTier(1500));
        Assert.Equal(2, ChartSymbols.WealthTier(4999));
        Assert.Equal(3, ChartSymbols.WealthTier(5000));

        Assert.Equal(0, ChartSymbols.GarrisonTier(99));
        Assert.Equal(1, ChartSymbols.GarrisonTier(120));
        Assert.Equal(2, ChartSymbols.GarrisonTier(150));
        Assert.Equal(3, ChartSymbols.GarrisonTier(250));

        // 1600 and 1620 openings must now show non-zero wealth rings (previously 0 at >=5000).
        foreach (var year in new[] { 1600, 1620 })
        {
            var early = Start(seed: 8, year: year);
            var ringed = early.ActivePorts.Count(k => ChartSymbols.WealthTier(early.State.Ports[k].Wealth) >= 2);
            Assert.True(ringed > 0, $"Expected >0 wealth-ringed ports in {year}, got {ringed}.");
        }

        // Population dot tier distinguishes large capital from small settlement.
        var c = Start(seed: 8, year: 1660);
        var meanPop = c.ActiveMeanPopulation;
        Assert.True(ChartSymbols.PopulationTier(c.State.Ports["havana"].Population, meanPop) >
                    ChartSymbols.PopulationTier(c.State.Ports["eleuthera"].Population, meanPop));

        // Traffic layer filter clarity.
        var filters = new ChartFilterState();
        Assert.True(filters.ShowsVessel(isMilitary: true));
        Assert.True(filters.ShowsVessel(isMilitary: false));
        filters.Soldiers = false;
        Assert.False(filters.ShowsVessel(isMilitary: true));
        Assert.True(filters.ShowsVessel(isMilitary: false));
        filters.Wealth = false;
        Assert.False(filters.ShowsVessel(isMilitary: false));
        Assert.Contains("warships", filters.LayerLegend, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("merchants", filters.LayerLegend, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Issue217_C4_ChartPortDetailRespectsKnowledgeLevelAndYardlessHarbour()
    {
        var c = Start(seed: 8, year: 1660);
        Assert.True(c.LeavePort().Done);
        c.State.Notebook.Clear();

        // Unknown town: access, approach, export and yard presence known; strength & prices gated behind report!
        var unknown = c.ChartPortDetail("havana");
        Assert.Null(unknown.Report);
        Assert.Null(unknown.Assessment);
        Assert.True(unknown.HasYard);
        Assert.Contains("Shipyard", unknown.YardSummary);
        Assert.False(string.IsNullOrWhiteSpace(unknown.Approach));

        // Harbor without a yard explicitly says "No shipyard".
        var yardlessKey = c.ActivePorts.First(k => c.Town(k).Yard <= 0);
        var yardless = c.ChartPortDetail(yardlessKey);
        Assert.False(yardless.HasYard);
        Assert.Equal("No shipyard", yardless.YardSummary);

        // Obtain a dated report by visiting Havana, then leaving and inspecting again.
        c.Stand(c.Rules.Chart.Aim("havana"), 0);
        Assert.True(c.EnterPort().Done);
        Assert.True(c.LeavePort().Done);
        var known = c.ChartPortDetail("havana");
        Assert.NotNull(known.Report);
        Assert.NotNull(known.Assessment);
        Assert.Equal(c.State.Ports["havana"].Population, known.Report!.Population);
        Assert.Equal(c.State.Ports["havana"].Garrison, known.Report.Garrison);
        Assert.Equal(c.State.Ports["havana"].Fort, known.Report.Fort);
        Assert.Equal(Career.Goods.Length, known.Report.Prices.Count);
        Assert.Contains("rating", known.YardSummary);
    }

    [Fact]
    public void Issue217_C5_PartnerProgressStagesAndThreeStateRivalAndPursuitChartPins()
    {
        // Partner progress stages 1..4 vs estranged (0).
        Assert.Equal(1, ChartSymbols.PartnerStage(Relationship.Acquaintance));
        Assert.Equal(2, ChartSymbols.PartnerStage(Relationship.Confidant));
        Assert.Equal(3, ChartSymbols.PartnerStage(Relationship.Courtship));
        Assert.Equal(3, ChartSymbols.PartnerStage(Relationship.Crisis));
        Assert.Equal(4, ChartSymbols.PartnerStage(Relationship.Partners));
        Assert.Equal(4, ChartSymbols.PartnerStage(Relationship.Married));
        Assert.Equal(0, ChartSymbols.PartnerStage(Relationship.Estranged));
        Assert.Equal(0, ChartSymbols.PartnerStage(null));

        var c = Start(seed: 8, year: 1690);
        var p1 = c.Rules.Data.Partners[0];
        var p2 = c.Rules.Data.Partners[1];
        c.State.Partners.Add(new Partner { Id = p1.Id, Relationship = Relationship.Acquaintance });
        c.State.Partners.Add(new Partner { Id = p2.Id, Relationship = Relationship.Courtship, Memory = p2.Preference, Favour = true, Gift = true });
        Assert.True(ChartSymbols.PartnerStage(c.PartnerStatus(p2)) > ChartSymbols.PartnerStage(c.PartnerStatus(p1)));

        // Three-state rival chart pins: Travelling, LastSeen, HomeOnly (and sighting expiry fallback to HomeOnly).
        var rival = c.State.Rivals.First(r => c.RivalShip(r) is not null);
        var ship = c.RivalShip(rival)!;
        ship.Lying = false;
        ship.From = rival.Home;
        ship.To = "havana";
        ship.Way = c.Rules.Chart.Route(ship.From, ship.To).ToArray();
        ship.Position = ship.Way[0];

        // 1) Home-only intelligence (no sea sighting).
        rival.Encounters.Intel = new RivalIntel(ship.Position, c.Day, "Rumour", null, "", RivalStatus.Active, HasSighting: false);
        var homePin = Assert.Single(c.RivalChartPins(), p => p.Captain == rival);
        Assert.Equal(RivalChartState.HomeOnly, homePin.State);
        Assert.Equal(rival.Home, homePin.Harbour);

        // 2) Fresh sighting without destination -> LastSeen.
        rival.Encounters.Intel = new RivalIntel(ship.Position, c.Day, "Tavern", null, "", RivalStatus.Active, HasSighting: true);
        var seenPin = Assert.Single(c.RivalChartPins(), p => p.Captain == rival);
        Assert.Equal(RivalChartState.LastSeen, seenPin.State);

        // 3) Fresh sighting with destination -> Travelling.
        rival.Encounters.Intel = new RivalIntel(ship.Position, c.Day, "Tavern", null, "", RivalStatus.Active, ReportedDestination: "havana", HasSighting: true);
        var travelPin = Assert.Single(c.RivalChartPins(), p => p.Captain == rival);
        Assert.Equal(RivalChartState.Travelling, travelPin.State);
        Assert.Equal("havana", travelPin.Destination);

        // 4) Expire sighting past 90 days -> falls back cleanly to HomeOnly with SightingExpired == true!
        c.World.Skip(95);
        c.State.Calendar = (long)c.Day;
        c.State.Moved = c.Day;
        var expiredPin = Assert.Single(c.RivalChartPins(), p => p.Captain == rival);
        Assert.Equal(RivalChartState.HomeOnly, expiredPin.State);
        Assert.True(expiredPin.SightingExpired);

        // Kidnapping route appears in ActivePursuitTracks ONLY once LeadGiven == true.
        var mendoza = c.State.Vessels.First(v => v != ship);
        mendoza.Lying = false;
        mendoza.From = "santiago";
        mendoza.To = "havana";
        mendoza.Way = c.Rules.Chart.Route("santiago", "havana").ToArray();
        c.State.Kidnapping = new KidnappingCase
        {
            PartnerId = p2.Id, CaptorName = Career.MendozaName, VesselId = mendoza.Id, VesselName = mendoza.Name,
            FromPort = "santiago", ToPort = "havana", StartedDay = c.Day, LeadGiven = false,
        };
        Assert.DoesNotContain(c.ActivePursuitTracks(), t => t.Vessel.Id == mendoza.Id);
        c.State.Kidnapping.LeadGiven = true;
        Assert.Contains(c.ActivePursuitTracks(), t => t.Vessel.Id == mendoza.Id);
    }

    // -------------------------------------------------------------------------
    // Issue #218: Provoking, repelling and preventing raids and conquest + bartender advice
    // -------------------------------------------------------------------------

    [Fact]
    public void Issue218_C1_RaidCommissionsDecliningChargesCooldownsAndTwoSortieLimit()
    {
        var c = Start(seed: 8, year: 1660);
        c.Company.Chest = 5000;

        // Village chief: inspecting / declining costs nothing and offers identical targets on same day.
        var village = c.Settlements.First(s => s.Kind == SettlementKind.Village);
        VisitMinor(c, village);
        var targets1 = c.HavenRaidTargets(c.Rules.Chart.Aim(village.Mark)).ToArray();
        Assert.True(c.LeaveSettlement().Done);
        VisitMinor(c, village);
        var targets2 = c.HavenRaidTargets(c.Rules.Chart.Aim(village.Mark)).ToArray();
        Assert.Equal(targets1, targets2);
        Assert.Equal(0, village.RaidCooldownUntil);

        // Accept 160-peso canoe sortie -> exact charge and 60-day cooldown.
        var purseBefore = c.Purse;
        var day = c.Day;
        Assert.True(c.CommissionVillageRaid(village, targets1[0]).Done);
        Assert.Equal(Career.VillageRaidCost, purseBefore - c.Purse);
        Assert.Equal(day + 60, village.RaidCooldownUntil, 6);
        Assert.NotNull(c.CannotCommissionVillageRaid(village, targets1[0]));

        // Two-sortie village limit: a second village can launch a 2nd sortie, but a 3rd is refused.
        var village2 = c.Settlements.Where(s => s.Kind == SettlementKind.Village && s != village)
            .First(v => c.HavenRaidTargets(c.Rules.Chart.Aim(v.Mark)).Any(t => t != targets1[0]));
        VisitMinor(c, village2);
        var t2 = c.HavenRaidTargets(c.Rules.Chart.Aim(village2.Mark)).First(t => t != targets1[0]);
        Assert.True(c.CommissionVillageRaid(village2, t2).Done);
        var village3 = c.Settlements.Where(s => s.Kind == SettlementKind.Village && s != village && s != village2)
            .First(v => c.HavenRaidTargets(c.Rules.Chart.Aim(v.Mark)).Any());
        VisitMinor(c, village3);
        var t3 = c.HavenRaidTargets(c.Rules.Chart.Aim(village3.Mark)).First();
        Assert.False(c.CommissionVillageRaid(village3, t3).Done);

        // Haven captain: garrison & fear adjusted price, 45-day minor cooldown, 2-sortie cap.
        var haven = c.Settlements.First(s => s.Kind == SettlementKind.Haven);
        VisitMinor(c, haven);
        var hTarget = c.HavenRaidTargets(c.Rules.Chart.Aim(haven.Mark)).First();
        c.State.Ports[hTarget].Garrison = 100;
        c.State.Renown.Fear = 0;
        var priceNoFear = c.HavenRaidCost(hTarget);
        Assert.Equal(560, priceNoFear); // 360 + 200
        c.State.Renown.Fear = 100; // 35% cap -> 560 * 0.65 = 364 -> 360
        var priceHighFear = c.HavenRaidCost(hTarget);
        Assert.Equal(360, priceHighFear);
        Assert.True(priceHighFear < priceNoFear);

        var pBefore = c.Purse;
        var hDay = c.Day;
        Assert.True(c.CommissionHavenRaid(hTarget).Done);
        Assert.Equal(priceHighFear, pBefore - c.Purse);
        Assert.Equal(hDay + 45, haven.RaidCooldownUntil, 6);
        Assert.False(c.CommissionHavenRaid(hTarget).Done);
    }

    [Fact]
    public void Issue218_C2_CanoeAndPirateRaidHitVersusRepulseAndLegiblePrePaymentBrief()
    {
        var c = Start(seed: 8, year: 1660);
        c.Company.Chest = 5000;
        var village = c.Settlements.First(s => s.Kind == SettlementKind.Village);
        VisitMinor(c, village);
        var target = c.HavenRaidTargets(c.Rules.Chart.Aim(village.Mark)).First();

        // Pre-payment outcome rule is legible for both canoe and pirate commissions.
        var canoeBrief = c.RaidBrief(target, villageCanoe: true);
        var pirateBrief = c.RaidBrief(target, villageCanoe: false);
        Assert.Contains("116", canoeBrief);
        Assert.Contains("repulse deals no damage", canoeBrief, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("garrison", pirateBrief, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("repulse deals no damage", pirateBrief, StringComparison.OrdinalIgnoreCase);

        // Fresh canoe vs weak (40g/20f -> score 80 <= 116 -> HIT) vs strong (200g/0f -> score 200 > 116 -> REPULSE).
        c.State.Ports[target].Garrison = 40;
        c.State.Ports[target].Fort = 20;
        Assert.True(c.CommissionVillageRaid(village, target).Done);
        var canoe = c.State.Vessels.Single(v => v.Dispatch?.Purpose == Consignment.VillageRaid);
        Assert.True(c.LeaveSettlement().Done);

        var strongClone = Career.Load(GameData.Rules, c.Save(), "strong-canoe");
        strongClone.State.Ports[target].Garrison = 200;
        strongClone.State.Ports[target].Fort = 0;
        ArriveDispatch(strongClone, strongClone.State.Vessels.Single(v => v.Id == canoe.Id));
        Assert.Equal(200, strongClone.State.Ports[target].Garrison);
        Assert.Equal(0, strongClone.State.Ports[target].Fort);
        Assert.Contains("repelled", strongClone.State.Ports[target].Tidings, StringComparison.OrdinalIgnoreCase);

        ArriveDispatch(c, canoe);
        Assert.Equal(28, c.State.Ports[target].Garrison);
        Assert.Equal(17, c.State.Ports[target].Fort);

        // Paid pirate ship vs weak vs strong garrison.
        var pCareer = Start(seed: 8, year: 1660);
        pCareer.Company.Chest = 5000;
        var haven = pCareer.Settlements.First(s => s.Kind == SettlementKind.Haven);
        VisitMinor(pCareer, haven);
        var pTarget = pCareer.HavenRaidTargets(pCareer.Rules.Chart.Aim(haven.Mark)).First();
        pCareer.State.Ports[pTarget].Garrison = 40;
        pCareer.State.Ports[pTarget].Fort = 10;
        pCareer.State.Ports[pTarget].StormUntil = pCareer.Day + 120;
        var startWealth = pCareer.State.Ports[pTarget].Wealth;
        Assert.True(pCareer.CommissionHavenRaid(pTarget).Done);
        var raider = pCareer.State.Vessels.Single(v => v.Dispatch?.Purpose == Consignment.PirateRaid);
        Assert.True(pCareer.LeaveSettlement().Done);

        var strongPirate = Career.Load(GameData.Rules, pCareer.Save(), "strong-pirate");
        strongPirate.State.Ports[pTarget].Garrison = 2000;
        strongPirate.State.Ports[pTarget].Fort = 50;
        strongPirate.State.Ports[pTarget].StormUntil = strongPirate.Day + 120;
        var strongShip = strongPirate.State.Vessels.Single(v => v.Id == raider.Id);
        if (strongShip.Lying) strongPirate.Pass(strongShip.SailsOn - strongPirate.Day + 0.4);
        var strongWealthBeforeArrival = strongPirate.State.Ports[pTarget].Wealth;
        ArriveDispatch(strongPirate, strongShip);
        Assert.Equal(2000, strongPirate.State.Ports[pTarget].Garrison);
        Assert.Equal(strongWealthBeforeArrival, strongPirate.State.Ports[pTarget].Wealth, 0);
        Assert.Contains("repelled", strongPirate.State.Ports[pTarget].Tidings, StringComparison.OrdinalIgnoreCase);

        ArriveDispatch(pCareer, raider);
        Assert.Equal(22, pCareer.State.Ports[pTarget].Garrison);
        Assert.Equal(4, pCareer.State.Ports[pTarget].Fort);
        Assert.True(pCareer.State.Ports[pTarget].Wealth < startWealth);
        Assert.True(pCareer.State.Ports[pTarget].RaidUntil[Good.Luxuries] > pCareer.Day);
    }

    [Fact]
    public void Issue218_C3_UncommissionedScheduleBeforeAndAfterDay179AndExpiredWarningsNeverDamage()
    {
        // Before day 180: no autonomous invasions or uncommissioned raids even with weakened enemy port.
        var early = Start(seed: 8, year: 1660);
        Assert.True(early.LeavePort().Done);
        foreach (var p in early.State.Ports.Values)
        {
            p.Garrison = 20;
            p.Fort = 5;
        }
        early.Pass(179);
        Assert.DoesNotContain(early.State.Vessels, v => v.Dispatch?.Purpose is Consignment.Invasion or Consignment.PirateRaid or Consignment.VillageRaid);

        // After day 179 (day 180, 270, ...): autonomous invasion can launch against <=40 garrison, <=20 fort wartime target,
        // but NEVER uncommissioned pirate/canoe raids.
        var sawInvasion = false;
        var sawUncommissionedRaid = false;
        for (ulong seed = 1; seed <= 25 && !sawInvasion; seed++)
        {
            var c = Start(seed: seed, year: 1660);
            Assert.True(c.LeavePort().Done);
            foreach (var p in c.State.Ports.Values)
            {
                p.Garrison = 20;
                p.Fort = 5;
            }
            c.World.Skip(179 - c.Day);
            c.State.Calendar = 179;
            c.State.Moved = 179;
            c.Pass(1);
            sawInvasion |= c.State.Vessels.Any(v => v.Dispatch?.Purpose == Consignment.Invasion);
            sawUncommissionedRaid |= c.State.Vessels.Any(v => v.Dispatch?.Purpose is Consignment.PirateRaid or Consignment.VillageRaid);
        }
        Assert.True(sawInvasion, "Expected autonomous invasion launch on day 180 across seeds 1..25.");
        Assert.False(sawUncommissionedRaid);

        // Intercepted raid and intercepted invasion overdue notices NEVER deal damage to wealth, garrison, or fort!
        var warn = Start(seed: 8, year: 1660);
        Assert.True(warn.LeavePort().Done);
        var portKey = warn.ActivePorts.First(k => warn.RulerOf(k) == Nation.Spain && warn.CanChangeRuler(k));
        var port = warn.State.Ports[portKey];
        port.Garrison = 40;
        port.Fort = 20;
        port.StormUntil = warn.Day + 120;
        var wealthBefore = port.Wealth;
        var inv = warn.LaunchAutonomousInvasion(Nation.France, portKey)!;
        if (inv.Lying) warn.Pass(inv.SailsOn - warn.Day + 0.4);
        warn.Lose(inv, byPlayer: true);
        var due = Assert.Single(port.Expected, e => e.LostKind == Consignment.Invasion);
        // Freeze other traffic so only the overdue timer resolves.
        foreach (var v in warn.State.Vessels) { v.Lying = true; v.SailsOn = double.MaxValue; }
        warn.Pass(due.Day - warn.Day + 1.1);
        Assert.Contains("intercepted", port.Tidings, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(40, port.Garrison);
        Assert.Equal(20, port.Fort);
        Assert.Equal(Nation.Spain, warn.RulerOf(portKey));
        Assert.True(Math.Abs(port.Wealth - wealthBefore) < 50); // no 50% raid/warning slash!
    }

    [Fact]
    public void Issue218_C4_InvasionIntactVsWeakenedProtectedPortsAndCourtshipTransferEffects()
    {
        var c = Start(seed: 8, year: 1690);
        Assert.True(c.LeavePort().Done);
        // Use a partner's Spanish port (e.g., Santiago or Cartagena) if available and conquerable.
        var partner = c.Rules.Data.Partners.First(p => c.RulerOf(p.Port) == Nation.Spain && c.CanChangeRuler(p.Port));
        var target = partner.Port;
        c.State.Partners.Add(new Partner { Id = partner.Id, Relationship = Relationship.Courtship, Memory = partner.Preference, Favour = true, Gift = true, LastGovernor = c.State.Ports[target].Governor });
        var port = c.State.Ports[target];
        port.Garrison = 40;
        port.Fort = 20;
        port.Leaning = Leaning.Trader;
        port.TreatyUntil = c.Day + 60;
        port.Heat = 18;
        port.Inspection = 6;
        var oldGovernor = port.Governor;

        // Current player port protection: if player is anchored in target, invasion cannot launch/capture.
        c.Stand(c.Rules.Chart.Aim(target), 0);
        Assert.True(c.EnterPort().Done);
        Assert.Null(c.LaunchAutonomousInvasion(Nation.France, target));
        Assert.True(c.LeavePort().Done);

        // Launch intact French invasion, clone and weaken one copy below 70 attack power.
        var invader = c.LaunchAutonomousInvasion(Nation.France, target)!;
        var weakened = Career.Load(GameData.Rules, c.Save(), "weakened-invasion");
        var hurtShip = weakened.State.Vessels.Single(v => v.Id == invader.Id);
        hurtShip.Crew = 10;
        hurtShip.Guns = 4; // 14 + 12 = 26 < 70 defence -> repulsed!
        ArriveDispatch(weakened, hurtShip);
        Assert.Equal(Nation.Spain, weakened.RulerOf(target));
        Assert.Contains("repelled", weakened.State.Ports[target].Tidings, StringComparison.OrdinalIgnoreCase);

        // Intact invasion succeeds despite established courtship, resetting governor/policy/treaty/heat/inspection while keeping relationship intact.
        invader.Crew = 100;
        invader.Guns = 20; // 140 + 60 = 200 >= 70 -> conquest!
        ArriveDispatch(c, invader);
        Assert.Equal(Nation.France, c.RulerOf(target));
        Assert.NotEqual(oldGovernor, port.Governor);
        Assert.Equal(Leaning.None, port.Leaning);
        Assert.Equal(0, port.TreatyUntil);
        Assert.Equal(0, port.Heat);
        Assert.Equal(0, port.Inspection);
        Assert.Equal(Relationship.Courtship, c.PartnerRecord(partner)!.Relationship);

        // Final crown port protection: reduce Netherlands to 1 home port -> CanChangeRuler becomes false.
        var dutchHomes = c.ActivePorts.Where(k => c.RulerOf(k) == Nation.Netherlands).ToArray();
        foreach (var extra in dutchHomes.Skip(1)) c.State.Ports[extra].Ruler = Nation.Spain;
        Assert.False(c.CanChangeRuler(dutchHomes[0]));
        Assert.Null(c.LaunchAutonomousInvasion(Nation.France, dutchHomes[0]));
    }

    [Fact]
    public void Issue218_C5_ColonialExpeditionVisitedVsUnvisitedVillageAndEuropeanSettlementScope()
    {
        var c = Start(seed: 8, year: 1660);
        Assert.True(c.LeavePort().Done);
        var village = c.Settlements.First(s => s.Kind == SettlementKind.Village);

        // Unvisited weak village converts on arrival.
        var ship = c.LaunchColonialExpedition(Nation.Spain, village)!;
        var visitedClone = Career.Load(GameData.Rules, c.Save(), "visited-village");

        // Visited village resists conversion!
        var visitedSite = visitedClone.ActiveSettlement(village.Mark)!;
        VisitMinor(visitedClone, visitedSite);
        ArriveDispatch(visitedClone, visitedClone.State.Vessels.Single(v => v.Id == ship.Id));
        Assert.Equal(SettlementKind.Village, visitedSite.Kind);

        // Unvisited strong village (damaged expedition crew*hull < resistance) resists!
        var strongClone = Career.Load(GameData.Rules, c.Save(), "strong-village");
        var weakShip = strongClone.State.Vessels.Single(v => v.Id == ship.Id);
        weakShip.Crew = 5;
        weakShip.Hull = 0.5;
        ArriveDispatch(strongClone, weakShip);
        Assert.Equal(SettlementKind.Village, strongClone.ActiveSettlement(village.Mark)!.Kind);

        // Unvisited weak village converts to Poor European settlement with 220 purse and 4 recruits.
        ship.Crew = 120;
        ship.Hull = 1.0;
        ArriveDispatch(c, ship);
        Assert.Equal(SettlementKind.European, village.Kind);
        Assert.Equal(Nation.Spain, village.Nation);
        Assert.Equal(SettlementProsperity.Poor, village.Prosperity);
        Assert.Equal(220, village.Purse);
        Assert.Equal(4, village.Recruits);

        // Existing European minor settlements are NOT eligible for colonial conversion or raid commissions.
        Assert.Null(c.LaunchColonialExpedition(Nation.France, village));
        Assert.DoesNotContain(village.Mark, c.HavenRaidTargets(c.Rules.Chart.Aim(village.Mark)));
    }

    [Fact]
    public void Issue218_C6_BartenderRegionalAdvicePointsToRealSponsorsWhilePreservingCriticalNeeds()
    {
        var c = Start(seed: 8, year: 1660);
        // Find a crown town within 2800 m of BOTH a minor haven and an Indigenous village (or test each separately).
        var haven = c.Settlements.First(s => s.Kind == SettlementKind.Haven);
        var wealthyPort = c.HavenRaidTargets(c.Rules.Chart.Aim(haven.Mark)).First();
        var village = c.Settlements.First(s => s.Kind == SettlementKind.Village);
        var defendedPort = c.HavenRaidTargets(c.Rules.Chart.Aim(village.Mark)).First();

        // 1) Wealthy crown town -> suggests pirate haven raid sponsor.
        Assert.True(NationTests.Call(c, wealthyPort).Done);
        c.State.Ports[wealthyPort].Wealth = 6000;
        c.State.Missions.Clear();
        c.Player.Fit(1, 1, crew: c.CarryingCrewLimit(c.Player.Kind, c.State.Fittings), guns: c.Flagship.Guns);
        c.Company.Cargo[Good.Provisions] = 20;
        c.State.Standing[c.RulerOf(wealthyPort)] = 0; // no rank promotion ready
        var wealthyTip = c.BartenderRegionalOpportunity();
        Assert.NotNull(wealthyTip);
        Assert.NotNull(wealthyTip!.Port);
        Assert.Contains("raiders", wealthyTip.Text, StringComparison.OrdinalIgnoreCase);

        // When ship is sound and well-fed with no urgent local business, BartenderService surfaces the regional tip.
        Assert.Equal(wealthyTip, c.BartenderService());

        // Negative control 1: damaged flagship -> shipwright repair advice still takes priority over regional tip!
        c.Player.Fit(hull: 0.7);
        var repairTip = c.BartenderService();
        Assert.NotNull(repairTip);
        Assert.Contains("shipwright", repairTip!.Text, StringComparison.OrdinalIgnoreCase);
        c.Player.Fit(hull: 1.0);

        // Negative control 2: low provisions -> larder/provisions advice takes priority!
        c.Company.Cargo[Good.Provisions] = 0.5;
        var foodTip = c.BartenderService();
        Assert.NotNull(foodTip);
        Assert.Contains("provisions", foodTip!.Text, StringComparison.OrdinalIgnoreCase);
        c.Company.Cargo[Good.Provisions] = 20;

        // 2) Underpopulated non-wealthy crown town -> suggests nearby settler sponsor.
        c.State.Ports[wealthyPort].Wealth = 2000;
        c.State.Ports[wealthyPort].Population = 400;
        var settlerTip = c.BartenderRegionalOpportunity();
        Assert.NotNull(settlerTip);
        Assert.Contains("settlers", settlerTip!.Text, StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(c.ActiveSettlement(settlerTip.Port!));

        // 3) Well-defended above-average-population non-wealthy town near a village -> suggests canoe sortie sponsor.
        Assert.True(NationTests.Call(c, defendedPort).Done);
        c.State.Ports[defendedPort].Wealth = 2000;
        c.State.Ports[defendedPort].Population = 20000;
        c.State.Ports[defendedPort].Garrison = 180;
        var canoeTip = c.BartenderRegionalOpportunity();
        Assert.NotNull(canoeTip);
        Assert.Contains("canoe", canoeTip!.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(SettlementKind.Village, c.ActiveSettlement(canoeTip.Port!)?.Kind);

        // Negative control 3: pirate haven returns null for BartenderRegionalOpportunity.
        Assert.True(NationTests.Call(c, "tortuga").Done);
        Assert.Null(c.BartenderRegionalOpportunity());

        // Negative control 4: underpopulated town with no live matching settler offer does NOT falsely promise settlers.
        Assert.True(NationTests.Call(c, wealthyPort).Done);
        c.State.Ports[wealthyPort].Wealth = 2000;
        c.State.Ports[wealthyPort].Population = 400;
        foreach (var s in c.State.Settlements) s.CivicEscortUntil = c.Day + 90;
        var noOfferTip = c.BartenderRegionalOpportunity();
        if (noOfferTip is not null)
            Assert.DoesNotContain("settlers", noOfferTip.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Issue215_CodexControls_SaveDoesNotAlterRouteSeed_AndEscortedMerchantsAreNeverReroutedAsSmugglers()
    {
        // Control 1: calling Save() mid-career must not alter subsequent autonomous treasure/smuggler routing.
        var unsaved = Start(seed: 8, year: 1660);
        var saved = Start(seed: 8, year: 1660);
        Assert.True(unsaved.LeavePort().Done);
        Assert.True(saved.LeavePort().Done);
        unsaved.Pass(5);
        saved.Pass(5);
        _ = saved.Save();
        unsaved.Pass(20);
        saved.Pass(20);
        var unsavedRoutes = unsaved.State.Vessels.Select(v => (v.Id, v.To, v.Dispatch?.Purpose)).ToArray();
        var savedRoutes = saved.State.Vessels.Select(v => (v.Id, v.To, v.Dispatch?.Purpose)).ToArray();
        Assert.Equal(unsavedRoutes, savedRoutes);

        // Control 2: an accepted escort merchant is never rerouted into an enemy port as a wartime smuggler.
        var war = Start(seed: 8, year: 1660);
        Assert.True(war.LeavePort().Done);
        Vessel? candidate = null;
        for (var d = 0; d < 45 && candidate is null; d++)
        {
            war.Pass(1);
            candidate = war.State.Vessels.FirstOrDefault(v => v.Dispatch?.Purpose == Consignment.Smuggler && !v.Lying);
        }
        Assert.NotNull(candidate);
        var seal = typeof(Career).GetMethod("SealOrders", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var escorted = Start(seed: 8, year: 1660);
        var ship = escorted.State.Vessels.Single(v => v.Id == candidate!.Id);
        ship.From = candidate!.From;
        var friendlyDest = escorted.ActivePorts.First(p => p != ship.From && escorted.RulerOf(p) == ship.Nation);
        ship.To = friendlyDest;
        ship.Dispatch = null;
        ship.Lying = false;
        escorted.State.Missions.Add(new Mission
        {
            Id = escorted.State.NextMission++,
            Kind = Errand.Escort,
            Giver = Giver.Merchant,
            For = ship.Nation,
            From = ship.From,
            To = friendlyDest,
            Vessel = ship.Id,
            Ship = ship.Name,
            Title = "Escort merchant",
            Story = "See her safely to port.",
            Pay = 250,
            Standing = 2,
            Days = 10,
            Until = escorted.Day + 10,
            State = Progress.Taken,
        });
        for (var cal = 0; cal < 60; cal++)
        {
            escorted.State.Calendar = cal;
            ship.To = friendlyDest;
            ship.Dispatch = null;
            seal.Invoke(escorted, [ship]);
            Assert.Equal(friendlyDest, ship.To);
            Assert.NotEqual(Consignment.Smuggler, ship.Dispatch?.Purpose);
        }
    }
}
