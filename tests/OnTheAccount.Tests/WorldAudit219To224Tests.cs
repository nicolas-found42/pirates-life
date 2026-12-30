using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

/// <summary>Comprehensive criterion-by-criterion tests and negative controls for World/Events Part 2 (#219–#224).</summary>
public sealed class WorldAudit219To224Tests
{
    private static Career NewAtSea(ulong seed = 7, int year = 1690)
    {
        var c = new Career(GameData.Rules, seed, startYear: year);
        c.State.Peace = double.MaxValue;
        Assert.True(c.LeavePort().Done);
        return c;
    }

    private static void SailToSettlement(Career c, Settlement s)
    {
        if (c.State.InPort is not null) Assert.True(c.LeavePort().Done);
        if (c.VisitingSettlement is not null) Assert.True(c.LeaveSettlement().Done);
        c.Player.MoveTo(c.Rules.Chart.Aim(s.Mark), 0, 0);
        Assert.True(c.VisitSettlement(s).Done);
    }

    private static void Jump(Career career, DateOnly date)
    {
        var day = date.DayNumber - Career.OpeningDate(career.StartYear).DayNumber;
        career.World.Skip(day - career.Day);
        career.State.Calendar = day;
        career.State.Moved = day;
    }

    private static void AwaitDeparture(Career c, Vessel ship)
    {
        if (ship.Lying) c.Pass(ship.SailsOn - c.Day + 0.4);
        Assert.False(ship.Lying);
    }

    private static void ForceArrival(Career c, Vessel ship)
    {
        AwaitDeparture(c, ship);
        Assert.NotEmpty(ship.Way);
        var total = 0.0;
        for (var i = 1; i < ship.Way.Length; i++) total += (ship.Way[i] - ship.Way[i - 1]).Length;
        ship.SailsOn = c.Day - 1;
        ship.Along = total + 100;
        c.Pass(0.2);
    }

    private static Vessel PrepareArrival(Career c, string target, Consignment kind, double payroll = 0,
        Leaning leaning = Leaning.None, string? nominee = null, Report? letter = null)
    {
        var ship = c.State.Vessels.First();
        ship.Dispatch = new Dispatch(target, kind, letter, Leaning: leaning,
            Recipient: c.RulerOf(target), Payroll: payroll, GovernorNominee: nominee);
        ship.From = c.ActivePorts.First(p => p != target);
        ship.To = target;
        ship.Lying = false;
        ship.Position = c.Rules.Chart.Places[target];
        ship.Way = [ship.Position];
        ship.Along = 0;
        return ship;
    }

    private static Ship BringIntoView(Career career, Vessel vessel)
    {
        var offset = new Vec2(65, 0);
        var pos = career.Rules.Chart.Clear(vessel.Position - offset);
        career.Player.MoveTo(pos, 90, 5);
        if (vessel.Ship >= 0)
            career.World.Find(vessel.Ship)!.MoveTo(pos + offset, 90, 5);
        else
        {
            vessel.Lying = false;
            vessel.Position = pos + offset;
            vessel.Way = career.Rules.Chart.RouteFrom(vessel.Position, vessel.To);
            vessel.Along = 0;
        }
        career.State.UntilLooked = 0;
        career.Step();
        return career.World.Find(vessel.Ship) ?? throw new InvalidOperationException("Vessel did not materialize nearby.");
    }

    private static (Career Career, Vessel[] Fleet, Dictionary<int, double> OriginalGold) StageConvoy(
        int year, string[] ports, bool triggerAssembly = true)
    {
        var c = NewAtSea(7);
        var spanish = c.State.Vessels.Where(v => v.Nation == Nation.Spain).ToArray();
        var fleet = spanish.Where(v => v.Trade == Trade.Merchant).Take(ports.Length - 1)
            .Append(spanish.First(v => v.Trade == Trade.Warship)).ToArray();
        foreach (var v in spanish) v.SailsOn = double.MaxValue;
        for (var i = 0; i < fleet.Length; i++)
        {
            var ship = fleet[i];
            ship.Lying = true;
            ship.From = ports[i];
            ship.To = ports[i];
            ship.SailsOn = 0;
            ship.Position = c.Rules.Chart.Places[ports[i]];
            ship.Way = [];
            ship.Dispatch = null;
            c.State.Missions.RemoveAll(m => m.Vessel == ship.Id);
        }
        Jump(c, new DateOnly(year, 3, 31));
        var gold = fleet.ToDictionary(v => v.Id, v => v.Gold);
        if (triggerAssembly) c.Pass(1);
        return (c, fleet, gold);
    }

    // -----------------------------------------------------------------------
    // ISSUE #219 — Civic patrons: escorts, amnesty, royal pardon, jobs, refuge, maps
    // -----------------------------------------------------------------------

    [Fact]
    public void Issue219_C1_Civic_escorts_rotate_across_30_days_offer_4_diverse_targets_and_lock_only_on_acceptance()
    {
        var c = NewAtSea(7);
        foreach (var pact in c.State.Pacts) { pact.Crown = false; pact.Local = null; }
        var patron = c.Settlements.First(s => s.Kind == SettlementKind.European);
        // Ensure plenty of idle vessels of the patron's nation so all 4 destinations get a real ship.
        foreach (var v in c.State.Vessels.Where(v => v.Nation == patron.Nation))
        {
            v.Lying = true;
            v.Dispatch = null;
            v.SailsOn = double.MaxValue;
        }

        // Find the Settlers phase and the Governor phase across one 30-day rotation.
        SailToSettlement(c, patron);
        var phase0 = c.CivicEscortOffers(patron).ToArray();
        Assert.True(c.LeaveSettlement().Done);
        c.Pass(30);
        SailToSettlement(c, patron);
        var phase1 = c.CivicEscortOffers(patron).ToArray();

        var settlers = phase0.FirstOrDefault()?.Kind == Consignment.Settlers ? phase0 : phase1;
        var governors = phase0.FirstOrDefault()?.Kind == Consignment.Governor ? phase0 : phase1;
        Assert.Equal(4, settlers.Length);
        Assert.Equal(4, settlers.Select(o => c.RulerOf(o.ToPort)).Distinct().Count());
        Assert.All(settlers, o => Assert.Equal(320, o.Pay));
        Assert.NotEmpty(governors);
        Assert.All(governors, o =>
        {
            Assert.Equal(420, o.Pay);
            Assert.Equal(patron.Nation, c.RulerOf(o.ToPort));
            Assert.False(string.IsNullOrWhiteSpace(o.Nominee));
            Assert.NotNull(o.MeetBy);
        });

        // Negative control 1: hostile ruler and warring crown are each excluded from settler offers.
        var excludedCrown = Career.Crowns.First(n => n != patron.Nation);
        var warringCrown = Career.Crowns.First(n => n != patron.Nation && n != excludedCrown);
        c.State.Standing[excludedCrown] = c.Rules.Data.Standing.Hostile - 5;
        c.PactOf(patron.Nation, warringCrown)!.Crown = true;
        if (phase1[0].Kind == Consignment.Governor)
        {
            Assert.True(c.LeaveSettlement().Done);
            c.Pass(30);
            SailToSettlement(c, patron);
        }
        var filtered = c.CivicEscortOffers(patron);
        Assert.DoesNotContain(filtered, o => c.RulerOf(o.ToPort) == excludedCrown);
        Assert.DoesNotContain(filtered, o => c.RulerOf(o.ToPort) == warringCrown);

        // Mission (Abbot) patron also rotates across 30 days between Governor (420) and 4-crown Settlers (320).
        var missionCheck = NewAtSea(7);
        foreach (var pact in missionCheck.State.Pacts) { pact.Crown = false; pact.Local = null; }
        var mission = missionCheck.Settlements.First(s => s.Kind == SettlementKind.Mission);
        foreach (var v in missionCheck.State.Vessels.Where(v => v.Nation == mission.Nation))
        {
            v.Lying = true;
            v.Dispatch = null;
            v.SailsOn = double.MaxValue;
        }
        SailToSettlement(missionCheck, mission);
        var m0 = missionCheck.CivicEscortOffers(mission).ToArray();
        Assert.True(missionCheck.LeaveSettlement().Done);
        missionCheck.Pass(30);
        SailToSettlement(missionCheck, mission);
        var m1 = missionCheck.CivicEscortOffers(mission).ToArray();
        var mSettlers = m0.FirstOrDefault()?.Kind == Consignment.Settlers ? m0 : m1;
        var mGovernors = m0.FirstOrDefault()?.Kind == Consignment.Governor ? m0 : m1;
        Assert.Equal(4, mSettlers.Length);
        Assert.Equal(4, mSettlers.Select(o => missionCheck.RulerOf(o.ToPort)).Distinct().Count());
        Assert.All(mSettlers, o => Assert.Equal(320, o.Pay));
        Assert.NotEmpty(mGovernors);
        Assert.All(mGovernors, o => Assert.Equal(420, o.Pay));

        // Negative control 2: inspecting and leaving without accepting (eligible standing) OR refusing while hostile
        // both preserve availability and do NOT start the 45-day lock.
        c.State.Standing[patron.Nation] = 0;
        Assert.True(c.LeaveSettlement().Done);
        SailToSettlement(c, patron);
        Assert.Equal(0, patron.CivicEscortUntil);
        Assert.NotEmpty(c.CivicEscortOffers(patron));

        c.State.Standing[patron.Nation] = c.Rules.Data.Standing.Hostile - 5;
        Assert.False(c.AcceptCivicEscort(patron, filtered[0].ToPort).Done);
        Assert.Equal(0, patron.CivicEscortUntil);
        Assert.NotEmpty(c.CivicEscortOffers(patron));

        // Positive: accepting names a real departure berth, meet-by date, applies the 45-day lock across reload,
        // and sailing from the named departure berth launches the escorted ship in company.
        c.State.Standing[patron.Nation] = 0;
        var chosen = c.CivicEscortOffers(patron)[0];
        var reply = c.AcceptCivicEscort(patron, chosen.ToPort);
        Assert.True(reply.Done, reply.Text);
        var ship = c.State.Vessels.Single(v => v.Id == chosen.Vessel);
        Assert.True(c.IsActivePort(ship.From));
        Assert.Contains(c.PlaceName(ship.From), reply.Text);
        Assert.Equal(chosen.MeetBy, c.ReportDay(ship.SailsOn));
        Assert.Equal(c.Day + 45, patron.CivicEscortUntil, 6);
        Assert.Empty(c.CivicEscortOffers(patron));

        Assert.True(c.LeaveSettlement().Done);
        var reloaded = Career.Load(GameData.Rules, c.Save(), "civic-escort-lock");
        var savedPatron = reloaded.ActiveSettlement(patron.Mark)!;
        Assert.Equal(patron.CivicEscortUntil, savedPatron.CivicEscortUntil, 6);
        Assert.Empty(reloaded.CivicEscortOffers(savedPatron));

        // Travel to the named departure berth before MeetBy and leave port -> SailInCompany launches the ship.
        Assert.True(NationTests.Call(c, ship.From).Done);
        Assert.True(c.LeavePort().Done);
        Assert.False(ship.Lying);
        Assert.Equal(chosen.ToPort, ship.To);

        reloaded.Pass(44);
        Assert.Empty(reloaded.CivicEscortOffers(savedPatron));
        reloaded.Pass(1);
        Assert.NotEmpty(reloaded.CivicEscortOffers(savedPatron));
    }

    [Fact]
    public void Issue219_C2_Mission_priest_voyage_interception_and_one_day_letter_control_local_vs_crown_access()
    {
        var c = NewAtSea(7);
        var mission = c.Settlements.First(s => s.Kind == SettlementKind.Mission);
        var nearest = c.NearestCrownHarbourTo(mission.Mark, Nation.Spain);
        var second = c.ActivePorts.First(p => p != nearest && c.RulerOf(p) == Nation.Spain);
        c.Company.Chest = 2000;
        c.State.Standing[Nation.Spain] = -50;
        c.State.Ports[nearest].Heat = 180;
        c.State.Ports[second].Heat = 180;

        // Verify relic-adjusted pricing across tiers 0, 1, 2.
        Assert.Equal((180, 220), (c.AbbotIntercedeCost, c.AmnestyVoyageCost));
        c.State.Equipment[Gear.Relic] = 1;
        Assert.Equal((90, 110), (c.AbbotIntercedeCost, c.AmnestyVoyageCost));
        c.State.Equipment[Gear.Relic] = 2;
        Assert.Equal((0, 0), (c.AbbotIntercedeCost, c.AmnestyVoyageCost));
        c.State.Equipment[Gear.Relic] = 1; // test with tier 1 discount (90 / 110)

        SailToSettlement(c, mission);
        var baseline = c.Save();

        // Branch A: One-day letter clears ONLY nearest port heat, lifts standing above hostile, locks for 90 days.
        var letterBranch = Career.Load(GameData.Rules, baseline, "letter-branch");
        var letterMission = letterBranch.ActiveSettlement(mission.Mark)!;
        SailToSettlement(letterBranch, letterMission);
        var purseBefore = letterBranch.Purse;
        var dayBefore = letterBranch.Day;
        Assert.True(letterBranch.AbbotIntercede(Nation.Spain).Done);
        Assert.Equal(90, purseBefore - letterBranch.Purse, 6);
        Assert.Equal(1, letterBranch.Day - dayBefore, 6);
        Assert.Equal(dayBefore + 90, letterMission.IntercededUntil, 6);
        Assert.Equal(0, letterBranch.State.Ports[nearest].Heat);
        Assert.True(letterBranch.State.Ports[second].Heat > 120);
        Assert.Null(letterBranch.Refusal(nearest));     // nearest harbour reopened!
        Assert.NotNull(letterBranch.Refusal(second));   // second harbour still shut by heat!
        Assert.NotNull(letterBranch.CannotAbbotIntercede(Nation.Spain));

        // Verify actual port entry succeeds at nearest and fails at second; 90-day lock stays shut before expiry and reopens at expiry.
        var lockCheck = Career.Load(GameData.Rules, letterBranch.Save(), "letter-lock");
        Assert.True(letterBranch.LeaveSettlement().Done);
        Assert.False(NationTests.Call(letterBranch, second).Done);
        Assert.True(NationTests.Call(letterBranch, nearest).Done);
        lockCheck.Pass(88);
        SailToSettlement(lockCheck, lockCheck.ActiveSettlement(mission.Mark)!);
        lockCheck.State.Standing[Nation.Spain] = -50;
        Assert.NotNull(lockCheck.CannotAbbotIntercede(Nation.Spain));
        Assert.True(lockCheck.LeaveSettlement().Done);
        lockCheck.Pass(1);
        SailToSettlement(lockCheck, lockCheck.ActiveSettlement(mission.Mark)!);
        Assert.Null(lockCheck.CannotAbbotIntercede(Nation.Spain));

        // Branch B: Priest voyage arrival clears crown-wide heat and restores full access at BOTH ports.
        var voyageBranch = Career.Load(GameData.Rules, baseline, "voyage-branch");
        var voyageMission = voyageBranch.ActiveSettlement(mission.Mark)!;
        SailToSettlement(voyageBranch, voyageMission);
        purseBefore = voyageBranch.Purse;
        Assert.True(voyageBranch.DispatchAmnestyPriest(Nation.Spain).Done);
        Assert.Equal(110, purseBefore - voyageBranch.Purse, 6);
        var priest = voyageBranch.State.Vessels.Single(v => v.Dispatch?.Purpose == Consignment.Amnesty);
        Assert.True(voyageBranch.LeaveSettlement().Done);
        AwaitDeparture(voyageBranch, priest);

        // Branch C (negative control): Intercepting the priest leaves standing hostile and both ports shut even past overdue.
        var lostBranch = Career.Load(GameData.Rules, voyageBranch.Save(), "priest-lost");
        lostBranch.State.Standing[Nation.Spain] = -50;
        lostBranch.State.Ports[nearest].Heat = 140;
        lostBranch.State.Ports[second].Heat = 140;
        var lostPriest = lostBranch.State.Vessels.Single(v => v.Id == priest.Id);
        var amnestyDest = lostPriest.Dispatch!.Destination;
        lostBranch.Lose(lostPriest, byPlayer: true);
        var due = lostBranch.State.Ports[amnestyDest].Expected.Single(e => e.LostKind == Consignment.Amnesty).Day;
        lostBranch.Pass(due - lostBranch.Day + 1);
        Assert.True(lostBranch.Hostile(Nation.Spain));
        Assert.NotNull(lostBranch.Refusal(nearest));
        Assert.NotNull(lostBranch.Refusal(second));
        Assert.False(NationTests.Call(lostBranch, nearest).Done);
        Assert.False(NationTests.Call(lostBranch, second).Done);

        // Complete priest arrival on Branch B and prove real entry + merchant access at BOTH ports.
        ForceArrival(voyageBranch, priest);
        Assert.False(voyageBranch.Hostile(Nation.Spain));
        Assert.Equal(0, voyageBranch.State.Ports[nearest].Heat);
        Assert.Equal(0, voyageBranch.State.Ports[second].Heat);
        Assert.Null(voyageBranch.Refusal(nearest));
        Assert.Null(voyageBranch.Refusal(second));
        Assert.Null(voyageBranch.MerchantRefusal(nearest));
        Assert.Null(voyageBranch.MerchantRefusal(second));
        Assert.True(NationTests.Call(voyageBranch, nearest).Done);
        Assert.True(voyageBranch.LeavePort().Done);
        Assert.True(NationTests.Call(voyageBranch, second).Done);
    }

    [Fact]
    public void Issue219_C3_Royal_pardon_window_petition_fee_drop_and_hornigold_patronage()
    {
        var c = NewAtSea(7);
        var hornigold = c.State.Rivals.FirstOrDefault(r => r.Id == "hornigold");
        if (hornigold is null)
        {
            var freePirate = c.State.Vessels.First(v => v.Trade == Trade.Pirate);
            if (c.RivalOf(freePirate) is { } prior) c.EndRival(prior, RivalStatus.Retired);
            freePirate.Lying = true;
            freePirate.SailsOn = double.MaxValue;
            hornigold = new Rival { Id = "hornigold", Home = "nassau", Status = RivalStatus.Active, Patron = null, Vessel = freePirate.Id };
            c.State.Rivals.Add(hornigold);
        }
        else
        {
            hornigold.Status = RivalStatus.Active;
            hornigold.Patron = null;
            if (c.RivalShip(hornigold) is null)
            {
                var freePirate = c.State.Vessels.First(v => v.Trade == Trade.Pirate && c.RivalOf(v) is null);
                freePirate.Lying = true;
                freePirate.SailsOn = double.MaxValue;
                hornigold.Vessel = freePirate.Id;
            }
        }

        // 31 Aug 1717 -> petition costs 750 (0 Expose verdicts), no royal amnesty or pardon yet.
        Jump(c, new DateOnly(1717, 8, 31));
        Assert.False(c.RoyalAmnesty);
        Assert.Equal(750, c.PetitionCost);
        Assert.False(c.PardonPending);

        // 1 Sep 1717 -> petition fee drops to 0 four days before proclamation.
        c.Pass(1);
        Assert.Equal(new DateOnly(1717, 9, 1), c.Date);
        Assert.True(c.RoyalAmnesty);
        Assert.Equal(0, c.PetitionCost);
        Assert.False(c.PardonPending);
        Assert.Null(hornigold.Patron);

        // Negative control: Hornigold already affiliated with Spain is NOT overwritten on 5 Sep 1717.
        var affiliatedCopy = Career.Load(GameData.Rules, c.Save(), "affiliated-hornigold");
        affiliatedCopy.State.Rivals.Single(r => r.Id == "hornigold").Patron = Nation.Spain;
        affiliatedCopy.Pass(4);
        Assert.Equal(Nation.Spain, affiliatedCopy.State.Rivals.Single(r => r.Id == "hornigold").Patron);

        // 5 Sep 1717 -> proclamation opens and unaffiliated active Hornigold takes English patronage.
        c.Pass(4);
        Assert.Equal(new DateOnly(1717, 9, 5), c.Date);
        Assert.True(c.PardonPending);
        Assert.Equal(new DateOnly(1718, 9, 5), c.RoyalPardonDeadline);
        Assert.Equal(Nation.England, hornigold.Patron);
        Assert.Equal(RivalGoal.Raid, hornigold.Goal);

        // 5 Sep 1718 is inclusive (both Accept and Refuse work once and reject repeats); 6 Sep 1718 expires and rejects answers.
        Jump(c, new DateOnly(1718, 9, 5));
        Assert.True(c.PardonPending);
        var acceptOnLastDay = Career.Load(GameData.Rules, c.Save(), "pardon-last-day-accept");
        acceptOnLastDay.State.Standing[Nation.England] = -50;
        Assert.True(acceptOnLastDay.AnswerRoyalPardon(true).Done);
        Assert.Equal(RoyalPardonAnswer.Accepted, acceptOnLastDay.State.RoyalPardon);
        Assert.False(acceptOnLastDay.Hostile(Nation.England));
        Assert.False(acceptOnLastDay.PardonPending);
        Assert.False(acceptOnLastDay.AnswerRoyalPardon(false).Done);

        var refuseOnLastDay = Career.Load(GameData.Rules, c.Save(), "pardon-last-day-refuse");
        refuseOnLastDay.State.Standing[Nation.England] = 0;
        Assert.True(refuseOnLastDay.AnswerRoyalPardon(false).Done);
        Assert.Equal(RoyalPardonAnswer.Refused, refuseOnLastDay.State.RoyalPardon);
        Assert.True(refuseOnLastDay.Hostile(Nation.England));
        Assert.False(refuseOnLastDay.PardonPending);
        Assert.False(refuseOnLastDay.AnswerRoyalPardon(true).Done);

        c.Pass(1);
        Assert.Equal(new DateOnly(1718, 9, 6), c.Date);
        Assert.False(c.PardonPending);
        Assert.Equal(RoyalPardonAnswer.Expired, c.State.RoyalPardon);
        Assert.False(c.AnswerRoyalPardon(true).Done);
        Assert.False(c.AnswerRoyalPardon(false).Done);
    }

    [Fact]
    public void Issue219_C4_Mayor_provisions_cloth_and_dispatch_jobs_pay_and_advance_prosperity_and_standing()
    {
        var seen = new HashSet<SettlementJobKind>();
        for (var month = 0; month < 3; month++)
        {
            var c = NewAtSea(7);
            var mayor = c.Settlements.First(s => s.Kind == SettlementKind.European);
            c.Pass(month * 30);
            c.State.Standing[mayor.Nation] = 0;
            mayor.Prosperity = SettlementProsperity.Poor;
            SailToSettlement(c, mayor);
            var job = Assert.IsType<SettlementJob>(mayor.Job);
            seen.Add(job.Kind);
            var chestBefore = c.Company.Chest;
            var missionsBefore = c.State.Deeds.Missions;
            var standingBefore = c.State.Standing[mayor.Nation];

            if (job.Kind == SettlementJobKind.MayorDispatch)
            {
                Assert.Equal(220, job.Pay);
                Assert.Equal(c.NearestCrownHarbourTo(mayor.Mark, mayor.Nation), job.TargetPort);
                Assert.True(c.ActOnMayorJob().Done);
                Assert.True(job.Accepted);
                Assert.True(c.LeaveSettlement().Done);

                // Negative control: visiting a different harbour does not settle the dispatch.
                var wrongPort = c.ActivePorts.First(p => p != job.TargetPort && c.Refusal(p) is null);
                Assert.True(NationTests.Call(c, wrongPort).Done);
                Assert.False(job.Completed);
                Assert.Equal(chestBefore, c.Company.Chest);

                // Delivering to the named nearest home port pays 220 + 1 mission + 1 prosperity + 4 standing.
                c.State.Standing[c.RulerOf(job.TargetPort)] = 0;
                standingBefore = c.State.Standing[mayor.Nation];
                Assert.True(NationTests.Call(c, job.TargetPort).Done);
                Assert.True(job.Completed);
                Assert.Equal(chestBefore + 220, c.Company.Chest);
                Assert.Equal(missionsBefore + 1, c.State.Deeds.Missions);
                Assert.Equal(standingBefore + 4, c.State.Standing[mayor.Nation], 6);

                // Negative control: calling at the dispatch port a second time does NOT pay, increment missions, or raise standing again.
                var standingAfterFirst = c.State.Standing[mayor.Nation];
                Assert.True(c.LeavePort().Done);
                Assert.True(NationTests.Call(c, job.TargetPort).Done);
                Assert.Equal(chestBefore + 220, c.Company.Chest);
                Assert.Equal(missionsBefore + 1, c.State.Deeds.Missions);
                Assert.True(c.State.Standing[mayor.Nation] <= standingAfterFirst);
            }
            else
            {
                var expectedTons = job.Kind == SettlementJobKind.SupplyProvisions ? 6 : 4;
                var expectedPay = job.Kind == SettlementJobKind.SupplyProvisions ? 180 : 340;
                Assert.Equal((expectedTons, expectedPay), (job.Tons, job.Pay));

                // Negative control: one ton short cannot redeem.
                c.Company.Cargo[job.Cargo!.Value] = expectedTons - 1;
                Assert.False(c.ActOnMayorJob().Done);
                Assert.False(job.Completed);

                c.Company.Cargo[job.Cargo.Value] = expectedTons;
                Assert.True(c.ActOnMayorJob().Done);
                Assert.True(job.Completed);
                Assert.Equal(0, c.Company.Cargo[job.Cargo.Value]);
                Assert.Equal(chestBefore + expectedPay, c.Company.Chest);
                Assert.Equal(standingBefore + 4, c.State.Standing[mayor.Nation], 6);
                Assert.False(c.ActOnMayorJob().Done);
            }

            Assert.Equal(missionsBefore + 1, c.State.Deeds.Missions);
            Assert.Equal(SettlementProsperity.Modest, mayor.Prosperity);
        }
        Assert.Equal(3, seen.Count);

        // Prosperity cap control: an already Prosperous settlement stays Prosperous ("up to one prosperity step").
        var capCase = NewAtSea(7);
        var capMayor = capCase.Settlements.First(s => s.Kind == SettlementKind.European);
        capMayor.Prosperity = SettlementProsperity.Prosperous;
        SailToSettlement(capCase, capMayor);
        var capJob = Assert.IsType<SettlementJob>(capMayor.Job);
        if (capJob.Cargo is { } g) capCase.Company.Cargo[g] = capJob.Tons;
        Assert.True(capCase.ActOnMayorJob().Done);
        if (capJob.Kind == SettlementJobKind.MayorDispatch)
        {
            Assert.True(capCase.LeaveSettlement().Done);
            Assert.True(NationTests.Call(capCase, capJob.TargetPort).Done);
        }
        Assert.Equal(SettlementProsperity.Prosperous, capMayor.Prosperity);
    }

    [Fact]
    public void Issue219_C5_Healing_at_mission_and_village_and_destitute_charity_reset()
    {
        var c = NewAtSea(7);
        var mission = c.Settlements.First(s => s.Kind == SettlementKind.Mission);
        var village = c.Settlements.First(s => s.Kind == SettlementKind.Village);
        var euro = c.Settlements.First(s => s.Kind == SettlementKind.European);

        // Exact scenario: morale 83, wound 5 -> morale 87, wound 2, once per site per day.
        SailToSettlement(c, mission);
        c.Company.Morale = 83;
        c.State.Wound = 5;
        Assert.Null(c.CannotTendAtSettlement(mission));
        Assert.True(c.TendAtSettlement().Done);
        Assert.Equal(87, c.Company.Morale);
        Assert.Equal(2, c.State.Wound);
        Assert.NotNull(c.CannotTendAtSettlement(mission));
        Assert.False(c.TendAtSettlement().Done);

        // Different eligible site on the same day succeeds; European settlement refuses.
        SailToSettlement(c, village);
        var moraleBeforeVillage = c.Company.Morale;
        var woundBeforeVillage = c.State.Wound;
        Assert.Null(c.CannotTendAtSettlement(village));
        Assert.True(c.TendAtSettlement().Done);
        Assert.Equal(moraleBeforeVillage + 4, c.Company.Morale, 6);
        Assert.Equal(Math.Floor(woundBeforeVillage * 0.5), c.State.Wound);

        SailToSettlement(c, euro);
        Assert.NotNull(c.CannotTendAtSettlement(euro));
        Assert.False(c.TendAtSettlement().Done);

        // Next day at the original mission works again.
        c.Pass(1);
        SailToSettlement(c, mission);
        Assert.Null(c.CannotTendAtSettlement(mission));

        // Destitute crew charity: 1 ton food, cash below 1 ton's price -> 2-ton grant + 30-day reset.
        c.Company.Cargo[Good.Provisions] = 1;
        c.Company.Chest = 0;
        c.Company.Fortune = 0;
        var price = c.QuoteSettlement(mission, Good.Provisions).Buy;
        Assert.True(price > 1);
        c.Company.Chest = Math.Floor(price) - 1;
        Assert.True(c.CanRequestSettlementCharity(mission));
        Assert.True(c.BuyAtSettlement(Good.Provisions, 1).Done);
        Assert.Equal(3, c.Company.Cargo[Good.Provisions]);

        // Negative control: blocked during 30-day cooldown including on day 29, then resets on day 30.
        c.Company.Cargo[Good.Provisions] = 1;
        Assert.False(c.CanRequestSettlementCharity(mission));
        Assert.False(c.BuyAtSettlement(Good.Provisions, 1).Done);

        Assert.True(c.LeaveSettlement().Done);
        c.Pass(29);
        SailToSettlement(c, mission);
        c.Company.Cargo[Good.Provisions] = 1;
        Assert.False(c.CanRequestSettlementCharity(mission));
        Assert.False(c.BuyAtSettlement(Good.Provisions, 1).Done);

        Assert.True(c.LeaveSettlement().Done);
        c.Pass(1);
        SailToSettlement(c, mission);
        c.Company.Cargo[Good.Provisions] = 1;
        Assert.True(c.CanRequestSettlementCharity(mission));
        Assert.True(c.BuyAtSettlement(Good.Provisions, 1).Done);
        Assert.Equal(3, c.Company.Cargo[Good.Provisions]);

        // Negative control: funded captain or captain with 2 tons gets no charity; non-refusing village gives no charity.
        c.Company.Cargo[Good.Provisions] = 2;
        Assert.False(c.CanRequestSettlementCharity(mission));
        c.Company.Cargo[Good.Provisions] = 1;
        c.Company.Chest = price + 5;
        Assert.False(c.CanRequestSettlementCharity(mission));
        c.Company.Chest = 0;
        SailToSettlement(c, village);
        Assert.False(c.CanRequestSettlementCharity(village));

        // Strict European settlement refusing trade grants emergency charity when destitute.
        var strict = c.Settlements.First(s => s.Kind == SettlementKind.European && s.StrictTrade);
        c.State.Standing[strict.Nation] = -20;
        SailToSettlement(c, strict);
        c.Company.Cargo[Good.Provisions] = 1;
        c.Company.Chest = 0;
        Assert.True(c.CanRequestSettlementCharity(strict));
        Assert.True(c.BuyAtSettlement(Good.Provisions, 1).Done);
        Assert.Equal(3, c.Company.Cargo[Good.Provisions]);
    }

    [Fact]
    public void Issue219_C6_Lost_city_informants_pricing_waivers_and_per_city_uniqueness()
    {
        var c = NewAtSea(7);
        var mission = c.Settlements.First(s => s.Kind == SettlementKind.Mission);
        var village = c.Settlements.First(s => s.Kind == SettlementKind.Village);

        // Grammar & price check when unfunded (150 pesos).
        c.Company.Chest = 0;
        c.Company.Fortune = 0;
        SailToSettlement(c, mission);
        var brokeMission = c.CannotAskSettlementLostCity(mission)!;
        Assert.Contains("150", brokeMission);
        Assert.Contains("a holy relic", brokeMission);
        Assert.DoesNotContain("an holy", brokeMission);

        // Negative control: native artifact does NOT waive mission fee; relic does NOT waive village fee.
        c.State.Equipment[Gear.Artifact] = 1;
        Assert.Equal(150, c.LostCityInformantCost(mission: true));
        Assert.Equal(0, c.LostCityInformantCost(mission: false));
        c.State.Equipment.Remove(Gear.Artifact);
        c.State.Equipment[Gear.Relic] = 1;
        Assert.Equal(0, c.LostCityInformantCost(mission: true));
        Assert.Equal(150, c.LostCityInformantCost(mission: false));

        // Abbot waives fee with relic; contributes at most once per lost city, advances a second map on second ask.
        Assert.True(c.AskSettlementForLostCity(mission).Done);
        Assert.Single(c.LostCities[0].Pieces);
        Assert.Empty(c.LostCities[1].Pieces);
        Assert.True(c.AskSettlementForLostCity(mission).Done);
        Assert.Single(c.LostCities[0].Pieces); // did NOT add a second piece to city 0
        Assert.Single(c.LostCities[1].Pieces); // contributed to a different incomplete map

        // Mark cities 2 and 3 complete; abbot can no longer contribute while village chief still can for city 0.
        c.LostCities[2].Pieces.AddRange([0, 1, 2, 3]);
        c.LostCities[2].Informants.AddRange(["a", "b", "c", "d"]);
        c.LostCities[3].Pieces.AddRange([0, 1, 2, 3]);
        c.LostCities[3].Informants.AddRange(["a", "b", "c", "d"]);
        Assert.NotNull(c.CannotAskSettlementLostCity(mission));

        SailToSettlement(c, village);
        c.Company.Chest = 200;
        var cashBefore = c.Purse;
        Assert.True(c.AskSettlementForLostCity(village).Done); // still costs 150 with only Relic aboard
        Assert.Equal(150, cashBefore - c.Purse, 6);
        Assert.Equal(2, c.LostCities[0].Pieces.Count);

        // Symmetric check: Abbot without Relic charges 150 pesos; Village Chief with Artifact is free and advances 2 maps max 1 piece each.
        var sym = NewAtSea(7);
        var symMission = sym.Settlements.First(s => s.Kind == SettlementKind.Mission);
        var symVillage = sym.Settlements.First(s => s.Kind == SettlementKind.Village);
        sym.Company.Chest = 200;
        sym.Company.Fortune = 0;
        SailToSettlement(sym, symMission);
        var beforePaidAbbot = sym.Purse;
        Assert.True(sym.AskSettlementForLostCity(symMission).Done);
        Assert.Equal(150, beforePaidAbbot - sym.Purse, 6);
        Assert.Single(sym.LostCities[0].Pieces);

        sym.State.Equipment[Gear.Artifact] = 1;
        SailToSettlement(sym, symVillage);
        var beforeFreeChief = sym.Purse;
        Assert.True(sym.AskSettlementForLostCity(symVillage).Done);
        Assert.Equal(beforeFreeChief, sym.Purse, 6);
        Assert.Equal(2, sym.LostCities[0].Pieces.Count);
        Assert.True(sym.AskSettlementForLostCity(symVillage).Done);
        Assert.Equal(beforeFreeChief, sym.Purse, 6);
        Assert.Equal(2, sym.LostCities[0].Pieces.Count); // village chief contributed at most once to city 0
        Assert.Single(sym.LostCities[1].Pieces);          // advanced a second distinct incomplete map
    }

    // -----------------------------------------------------------------------
    // ISSUE #220 — Delivery and interception outcomes at the destination
    // -----------------------------------------------------------------------

    [Fact]
    public void Issue220_C1_Reinforcement_warship_and_troop_transport_caps_patrol_and_delayed_readiness_loss()
    {
        var c = NewAtSea(7);
        var mayor = c.Settlements.First(s => s.Kind == SettlementKind.European);
        var weakPort = c.ActivePorts.First(p => c.RulerOf(p) == mayor.Nation);
        var strongPort = c.ActivePorts.First(p => p != weakPort && c.RulerOf(p) == mayor.Nation);
        c.State.Ports[weakPort].Garrison = 90;
        c.State.Ports[weakPort].DefenceLoss = 0.35;
        c.State.Ports[strongPort].Garrison = 120;
        SailToSettlement(c, mayor);
        Assert.Contains(weakPort, c.SettlementReinforcementTargets(mayor));
        Assert.DoesNotContain(strongPort, c.SettlementReinforcementTargets(mayor));

        // Negative control: underfunded commission rejected without debit or launch.
        c.Company.Chest = 179;
        c.Company.Fortune = 0;
        Assert.False(c.DispatchReinforcement(mayor, weakPort).Done);
        Assert.Equal(179, c.Purse);

        c.Company.Chest = 500;
        Assert.True(c.DispatchReinforcement(mayor, weakPort).Done);
        Assert.Equal(320, c.Purse);
        var warship = c.State.Vessels.Single(v => v.Dispatch?.Purpose == Consignment.Reinforcement);
        Assert.True(c.LeaveSettlement().Done);
        AwaitDeparture(c, warship);
        c.State.Ports[weakPort].DefenceLoss = 0.35;
        ForceArrival(c, warship);
        Assert.Equal(weakPort, warship.PatrolHarbour);
        Assert.InRange(warship.PatrolUntil - c.Day, 179.5, 180.5);
        Assert.True(c.State.Ports[weakPort].Garrison >= 100);
        Assert.InRange(c.DefenceReadiness(weakPort), 0.84, 0.86);

        // Regular troop transport: +45 soldiers (up to cap, never shrinking above cap), +4 fort, +0.18 readiness.
        var t = NewAtSea(7);
        var port = t.State.Ports["baracoa"];
        port.Garrison = 90;
        port.Fort = 20;
        port.DefenceLoss = 0.30;
        PrepareArrival(t, "baracoa", Consignment.Soldiers);
        t.Pass(0.5);
        Assert.Equal(135, port.Garrison);
        Assert.Equal(24, port.Fort);
        Assert.Equal(0.88, t.DefenceReadiness("baracoa"), 6);

        // Negative control: troop arrival never shrinks a garrison already above base purse/8 and caps fort at 100.
        var cap = (int)t.Rules.Data.Towns["baracoa"].Purse / 8;
        port.Garrison = cap + 25;
        port.Fort = 98;
        PrepareArrival(t, "baracoa", Consignment.Soldiers);
        t.Pass(0.5);
        Assert.Equal(cap + 25, port.Garrison);
        Assert.Equal(100, port.Fort);

        // Intercepted troop sailing AND intercepted reinforcement warship: readiness loss occurs ONLY after overdue date passes.
        var intercepted = NewAtSea(7);
        var iPort = intercepted.State.Ports["baracoa"];
        iPort.DefenceLoss = 0;
        var troopShip = PrepareArrival(intercepted, "baracoa", Consignment.Soldiers);
        intercepted.Lose(troopShip, byPlayer: true);
        Assert.Equal(1.0, intercepted.DefenceReadiness("baracoa"), 6);
        var due = Assert.Single(iPort.Expected).Day;
        intercepted.Pass(due - intercepted.Day - 0.5);
        Assert.Equal(1.0, intercepted.DefenceReadiness("baracoa"), 6);
        intercepted.Pass(1.0);
        Assert.InRange(intercepted.DefenceReadiness("baracoa"), 0.81, 0.83);

        var lostReinforce = NewAtSea(7);
        var rPort = lostReinforce.State.Ports["baracoa"];
        rPort.DefenceLoss = 0;
        var rShip = PrepareArrival(lostReinforce, "baracoa", Consignment.Reinforcement);
        lostReinforce.Lose(rShip, byPlayer: true);
        Assert.Equal(1.0, lostReinforce.DefenceReadiness("baracoa"), 6);
        var rDue = Assert.Single(rPort.Expected).Day;
        lostReinforce.Pass(rDue - lostReinforce.Day + 0.5);
        Assert.InRange(lostReinforce.DefenceReadiness("baracoa"), 0.81, 0.83);
    }

    [Fact]
    public void Issue220_C2_Payroll_intact_half_and_lost_vs_relief_threshold_and_cargo()
    {
        static (double PurseDelta, double DefenceLoss, string Tidings) RunPayroll(string mode, double startLoss)
        {
            var c = NewAtSea(7);
            var port = c.State.Ports["baracoa"];
            port.Purse = 400;
            port.DefenceLoss = startLoss;
            var ship = PrepareArrival(c, "baracoa", Consignment.Payroll, payroll: 500);
            ship.Gold = mode == "half" ? 250 : 500;
            if (mode == "lost")
            {
                c.Lose(ship, byPlayer: true);
                var due = port.Expected.Single().Day;
                c.Pass(due - c.Day + 0.5);
                return (port.Purse - 400, port.DefenceLoss, port.Tidings);
            }
            c.Pass(0.5);
            return (port.Purse - 400, port.DefenceLoss, port.Tidings);
        }

        // From impaired readiness (0.25): intact restores -0.16 (to 0.09), half nets 0 (0.25), lost adds +0.16 (~0.40).
        var intact = RunPayroll("intact", 0.25);
        var half = RunPayroll("half", 0.25);
        var lost = RunPayroll("lost", 0.25);
        Assert.Equal(500, intact.PurseDelta, 6);
        Assert.Equal(0.09, intact.DefenceLoss, 6);
        Assert.Equal(250, half.PurseDelta, 6);
        Assert.Equal(0.25, half.DefenceLoss, 6);
        Assert.Contains("short of pay", half.Tidings);
        Assert.True(lost.PurseDelta < 50); // no payroll added (only tiny daily purse drift)
        Assert.True(lost.DefenceLoss > 0.39); // +0.16 minus 2 days of 0.003 daily recovery

        // From full readiness (0.00): intact 0.00, half 0.08 (exact 50% of 0.16), lost ~0.16.
        var intactFull = RunPayroll("intact", 0);
        var halfFull = RunPayroll("half", 0);
        var lostFull = RunPayroll("lost", 0);
        Assert.Equal(0, intactFull.DefenceLoss, 6);
        Assert.Equal(0.08, halfFull.DefenceLoss, 6);
        Assert.InRange(lostFull.DefenceLoss, 0.15, 0.161);

        // Relief carrier threshold: < 70% normal provisions or munitions & >= 5 tons triggers Supplies; >= 70% or < 5 tons does not.
        foreach (var (good, stockShare, cargoTons, expectRelief) in new[]
        {
            (Good.Provisions, 0.69, 5.0, true),
            (Good.Munitions, 0.69, 5.0, true),
            (Good.Provisions, 0.70, 5.0, false),
            (Good.Provisions, 1.00, 5.0, false),
            (Good.Provisions, 0.50, 4.0, false),
        })
        {
            var c = NewAtSea(7);
            c.State.Pacts.Clear();
            var target = "baracoa";
            c.State.Ports[target].Stores[Good.Provisions] = c.Rules.Data.Towns[target].Stores[Good.Provisions].Usual;
            c.State.Ports[target].Stores[Good.Munitions] = c.Rules.Data.Towns[target].Stores[Good.Munitions].Usual;
            c.State.Ports[target].Stores[good] = c.Rules.Data.Towns[target].Stores[good].Usual * stockShare;
            var merchant = c.State.Vessels.First(v => v.Trade == Trade.Merchant && v.Nation == c.RulerOf(target));
            merchant.From = "santiago";
            merchant.To = target;
            merchant.Lying = false;
            merchant.Dispatch = null;
            merchant.Cargo.Clear();
            merchant.Cargo[good] = cargoTons;
            typeof(Career).GetMethod("SealOrders", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .Invoke(c, [merchant]);
            Assert.Equal(expectRelief ? Consignment.Supplies : Consignment.None, merchant.Dispatch!.Purpose);
        }

        // Positive relief carrier delivery: lands 5+ t qualifying cargo, adds +Laden wealth (up to 2*Purse), restores +0.16 readiness.
        var delivered = NewAtSea(7);
        var dPort = delivered.State.Ports["baracoa"];
        dPort.DefenceLoss = 0.25;
        dPort.Wealth = 800;
        var provBefore = dPort.Stores[Good.Provisions];
        var reliefShip = PrepareArrival(delivered, "baracoa", Consignment.Supplies);
        reliefShip.Cargo.Clear();
        reliefShip.Cargo[Good.Provisions] = 8;
        delivered.Pass(0.5);
        Assert.True(dPort.Stores[Good.Provisions] >= provBefore + 7.5);
        Assert.Equal(808, dPort.Wealth, 6);
        Assert.Equal(0.09, dPort.DefenceLoss, 6);

        // Lost-at-sea relief carrier: incurs +0.16 readiness loss after overdue date passes.
        var lostRelief = NewAtSea(7);
        var lrPort = lostRelief.State.Ports["baracoa"];
        lrPort.DefenceLoss = 0;
        var lrShip = PrepareArrival(lostRelief, "baracoa", Consignment.Supplies);
        lrShip.Cargo[Good.Provisions] = 8;
        lostRelief.Lose(lrShip, byPlayer: true);
        var lrDue = lrPort.Expected.Single().Day;
        lostRelief.Pass(lrDue - lostRelief.Day + 0.5);
        Assert.InRange(lrPort.DefenceLoss, 0.15, 0.161);

        // Negative control: relief carrier arriving empty incurs readiness loss instead of wealth gain.
        var empty = NewAtSea(7);
        var ePort = empty.State.Ports["baracoa"];
        ePort.DefenceLoss = 0;
        var wealthBefore = ePort.Wealth;
        var emptyShip = PrepareArrival(empty, "baracoa", Consignment.Supplies);
        emptyShip.Cargo.Clear();
        empty.Pass(0.5);
        Assert.Equal(wealthBefore, ePort.Wealth, 6);
        Assert.Equal(0.16, ePort.DefenceLoss, 6);
    }

    [Fact]
    public void Issue220_C3_Settler_delivery_overdue_and_monthly_recovery_are_distinct_and_not_double_counted()
    {
        var c = NewAtSea(7);
        var target = "baracoa";
        var town = c.Rules.Data.Towns[target]; // base population 1350
        var port = c.State.Ports[target];
        port.Population = 1000; // strictly below base (1350) so monthly recovery is genuinely upward (+13)
        port.Men = 10;
        port.Stores[Good.Provisions] = town.Stores[Good.Provisions].Usual;

        // Branch A: Settler delivery adds exact +110 residents and +5 recruits.
        var deliver = Career.Load(GameData.Rules, c.Save(), "settlers-deliver");
        PrepareArrival(deliver, target, Consignment.Settlers);
        deliver.Pass(0.5);
        Assert.Equal(1110, deliver.State.Ports[target].Population);
        Assert.Equal(15, deliver.State.Ports[target].Men, 6);

        // Branch B: Overdue crossing records tidings with zero population cut or recruit gain.
        var overdue = Career.Load(GameData.Rules, c.Save(), "settlers-overdue");
        var lostShip = PrepareArrival(overdue, target, Consignment.Settlers);
        overdue.Lose(lostShip, byPlayer: true);
        var due = overdue.State.Ports[target].Expected.Single().Day;
        overdue.Pass(due - overdue.Day + 0.5);
        Assert.Equal(1000, overdue.State.Ports[target].Population);
        Assert.Contains("settlers", overdue.State.Ports[target].Tidings);

        // Branch C: Unassigned port across month boundary recovers upward by (base - pop)/26 once (+13) with no settler credit.
        var monthly = Career.Load(GameData.Rules, c.Save(), "settlers-monthly");
        var expectedMonthlyGain = (town.Population - 1000) / 26;
        Assert.True(expectedMonthlyGain > 0);
        Jump(monthly, monthly.Date.AddDays(29));
        monthly.Pass(1);
        Assert.Equal(1000 + expectedMonthlyGain, monthly.State.Ports[target].Population);

        // Branch D: Delivery followed by month boundary applies each gain once from the updated population (no double-credit).
        Jump(deliver, deliver.Date.AddDays(29));
        deliver.Pass(1);
        Assert.Equal(1110 + (town.Population - 1110) / 26, deliver.State.Ports[target].Population);

        // Cap control: population caps at 2 * base population.
        port.Population = town.Population * 2 - 20;
        PrepareArrival(c, target, Consignment.Settlers);
        c.Pass(0.5);
        Assert.Equal(town.Population * 2, port.Population);
    }

    [Fact]
    public void Issue220_C4_Governor_delivery_overdue_loss_and_unassigned_control()
    {
        var c = NewAtSea(7);
        var target = "baracoa";
        var town = c.Rules.Data.Towns[target];
        var port = c.State.Ports[target];
        port.Wealth = 1000;
        port.Heat = 25;
        var standingBefore = c.State.Standing[Nation.Spain];
        var incumbent = port.Governor;

        // Branch A: Installed governor replaces name, installs leaning, clears heat, adds 250 wealth, leaves standing unchanged.
        var arrive = Career.Load(GameData.Rules, c.Save(), "gov-arrive");
        PrepareArrival(arrive, target, Consignment.Governor, leaning: Leaning.Trader, nominee: "Governor Vega");
        arrive.Pass(0.5);
        var aPort = arrive.State.Ports[target];
        Assert.Equal("Governor Vega", aPort.Governor);
        Assert.Equal(Leaning.Trader, aPort.Leaning);
        Assert.Equal(0, aPort.Heat);
        Assert.Equal(1250, aPort.Wealth, 6);
        Assert.Equal(standingBefore, arrive.State.Standing[Nation.Spain], 6);

        // Branch B: Overdue nominee keeps incumbent, cuts wealth by 10% (down to 25% base purse floor), leaves standing unchanged.
        var overdue = Career.Load(GameData.Rules, c.Save(), "gov-overdue");
        var oPort = overdue.State.Ports[target];
        oPort.Expected.Add(new Overdue(overdue.Day + 1, "Lost Packet", "new governor", [], LostKind: Consignment.Governor));
        overdue.Pass(1.5);
        Assert.Equal(incumbent, oPort.Governor);
        Assert.InRange(oPort.Wealth, 895, 915); // 1000 * 0.90 plus tiny 1-day drift
        Assert.Equal(standingBefore, overdue.State.Standing[Nation.Spain], 6);

        // Floor negative control: low wealth cannot drop below quarter base purse.
        var floorCase = NewAtSea(7);
        var fPort = floorCase.State.Ports[target];
        fPort.Wealth = town.Purse * 0.26;
        fPort.Expected.Add(new Overdue(floorCase.Day + 1, "Lost Packet", "new governor", [], LostKind: Consignment.Governor));
        floorCase.Pass(1.5);
        Assert.True(fPort.Wealth >= town.Purse * 0.25);

        // Branch A2: Leaning.None arrival replaces governor & adds +250 wealth (capped at 2*Purse) while preserving leaning & heat.
        var neutralArrive = Career.Load(GameData.Rules, c.Save(), "gov-arrive-none");
        var nPort = neutralArrive.State.Ports[target];
        nPort.Leaning = Leaning.Soldier;
        nPort.Heat = 25;
        nPort.Wealth = town.Purse * 2 - 100;
        PrepareArrival(neutralArrive, target, Consignment.Governor, leaning: Leaning.None, nominee: "Governor Mora");
        neutralArrive.Pass(0.5);
        Assert.Equal("Governor Mora", nPort.Governor);
        Assert.Equal(Leaning.Soldier, nPort.Leaning);
        Assert.Equal(25, nPort.Heat, 6);
        Assert.Equal(town.Purse * 2, nPort.Wealth, 6);

        // Branch C: Unassigned appointment report without an assigned hull does not change governor, policy, heat, or wealth.
        port.Tidings = "Rumor of a new governor appointed for Baracoa";
        port.TidingsUntil = c.Day + 60;
        var leaningBefore = port.Leaning;
        Jump(c, c.Date.AddDays(29));
        var wealthBeforeMonth = port.Wealth;
        c.Pass(1);
        Assert.Equal(incumbent, port.Governor);
        Assert.Equal(leaningBefore, port.Leaning);
        Assert.True(port.Wealth - wealthBeforeMonth < 50);
        Assert.True(port.Wealth >= wealthBeforeMonth - 10);
        Assert.Equal(standingBefore, c.State.Standing[Nation.Spain], 6);
    }

    [Fact]
    public void Issue220_C5_Decree_delivery_scope_and_lost_courier_retry_window()
    {
        var c = NewAtSea(7);
        var pact = c.PactOf(Nation.England, Nation.Spain)!;
        var beforeWar = pact.War;
        var decree = new Decree(Nation.England, Nation.Spain, War: !beforeWar, Local: 180);
        var capital = c.Capital(Nation.Spain);
        var ship = c.State.Vessels.First(v => v.Nation == Nation.England && v.Trade == Trade.Warship);
        ship.From = c.Capital(Nation.England);
        ship.To = capital;
        ship.Position = c.Rules.Chart.Places[capital];
        ship.Way = [ship.Position];
        ship.Lying = false;
        ship.Dispatch = new Dispatch(capital, decree.War ? Consignment.War : Consignment.Peace, null, decree, Recipient: Nation.Spain);

        // Parallel save: destroy courier -> terms stay unchanged until replacement actually launches in [42, 84] days and arrives.
        var lost = Career.Load(GameData.Rules, c.Save(), "decree-lost");
        var lostDay = lost.Day;
        lost.Lose(lost.State.Vessels.Single(v => v.Id == ship.Id), byPlayer: true);
        Assert.Equal(beforeWar, lost.AtWar(Nation.England, Nation.Spain));
        var retry = Assert.Single(lost.State.Decrees, d => d.Decree.By == Nation.England && d.Decree.With == Nation.Spain);
        Assert.InRange(retry.Due - lostDay, 42, 84);
        Assert.Equal(1, retry.Decree.Lost);

        // Advance right before retry.Due -> still unchanged and replacement not yet launched.
        var beforeDue = retry.Due - lost.Day - 1;
        if (beforeDue > 0) lost.Pass(beforeDue);
        Assert.Equal(beforeWar, lost.AtWar(Nation.England, Nation.Spain));
        Assert.Contains(lost.State.Decrees, d => d.Decree.By == Nation.England && d.Decree.With == Nation.Spain && d.Decree.Lost == 1);

        // Stage an idle English warship at an English port so the replacement launches once retry.Due arrives.
        var replacementHull = lost.State.Vessels.First(v => v.Nation == Nation.England && v.Trade == Trade.Warship);
        replacementHull.From = replacementHull.To = lost.Capital(Nation.England);
        replacementHull.Position = lost.Rules.Chart.Places[replacementHull.From];
        replacementHull.Lying = true;
        replacementHull.Hunting = false;
        replacementHull.Dispatch = null;
        replacementHull.MinorHavenCall = null;
        replacementHull.SailsOn = double.MaxValue;
        replacementHull.Way = [];
        lost.Pass(2);
        Assert.Equal(beforeWar, lost.AtWar(Nation.England, Nation.Spain)); // still unchanged in transit
        var replacementCourier = Assert.Single(lost.State.Vessels, v => v.Dispatch?.Decree is { By: Nation.England, With: Nation.Spain, Lost: 1 });
        ForceArrival(lost, replacementCourier);
        Assert.Equal(!beforeWar, lost.AtWar(Nation.England, Nation.Spain));

        // Delivery branch: local decree activates immediately with 180-day expiry, then reverts to crown state after expiry.
        c.Pass(0.5);
        Assert.Equal(!beforeWar, c.AtWar(Nation.England, Nation.Spain));
        Assert.NotNull(pact.Local);
        Assert.InRange(pact.Until - c.Day, 179, 181);
        Jump(c, c.Date.AddDays(180));
        c.Pass(1);
        Assert.Null(pact.Local);
        Assert.Equal(pact.Crown, c.AtWar(Nation.England, Nation.Spain));

        // Crown decree (Local: 0) sets pact.Crown, clears any local term, and routes to Capital(By) for both war and peace.
        var crownCase = NewAtSea(7);
        var crownPact = crownCase.PactOf(Nation.England, Nation.Spain)!;
        crownPact.Crown = false;
        crownPact.Local = true;
        crownPact.Until = crownCase.Day + 100;
        var crownWar = new Decree(Nation.England, Nation.Spain, War: true, Local: 0);
        var engCap = crownCase.Capital(Nation.England);
        var cwShip = crownCase.State.Vessels.First(v => v.Nation == Nation.England && v.Trade == Trade.Warship);
        cwShip.From = "europe";
        cwShip.To = engCap;
        cwShip.Position = crownCase.Rules.Chart.Places[engCap];
        cwShip.Way = [cwShip.Position];
        cwShip.Lying = false;
        cwShip.Dispatch = new Dispatch(engCap, Consignment.War, null, crownWar, Recipient: Nation.England);
        crownCase.Pass(0.5);
        Assert.True(crownPact.Crown);
        Assert.Null(crownPact.Local);
        Assert.True(crownCase.AtWar(Nation.England, Nation.Spain));

        var crownPeace = new Decree(Nation.England, Nation.Spain, War: false, Local: 0);
        cwShip.From = "europe";
        cwShip.To = engCap;
        cwShip.Position = crownCase.Rules.Chart.Places[engCap];
        cwShip.Way = [cwShip.Position];
        cwShip.Lying = false;
        cwShip.Dispatch = new Dispatch(engCap, Consignment.Peace, null, crownPeace, Recipient: Nation.England);
        crownCase.Pass(0.5);
        Assert.False(crownPact.Crown);
        Assert.Null(crownPact.Local);
        Assert.False(crownCase.AtWar(Nation.England, Nation.Spain));
    }

    // -----------------------------------------------------------------------
    // ISSUE #221 — Medicine, seedling, and relic voyages
    // -----------------------------------------------------------------------

    [Fact]
    public void Issue221_C1_Malaria_outbreak_risk_medicine_recovery_and_overdue_branches()
    {
        // Before day 180, no autonomous outbreaks trigger even with zero food.
        var early = NewAtSea(7);
        foreach (var p in early.State.Ports.Values) p.Stores[Good.Provisions] = 0;
        early.Pass(170);
        Assert.Empty(early.MalariaPorts);

        // After day 180, low-food crown ports (< 45% usual) have much higher outbreak rate than well-stocked controls.
        var lowFoodOutbreaks = 0;
        var stockedOutbreaks = 0;
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var low = NewAtSea(seed);
            var full = NewAtSea(seed);
            _ = low.Save();
            _ = full.Save();
            Jump(low, Career.OpeningDate(1690).AddDays(180));
            Jump(full, Career.OpeningDate(1690).AddDays(180));
            foreach (var (k, p) in low.State.Ports)
            {
                p.Stores[Good.Provisions] = 0;
                full.State.Ports[k].Stores[Good.Provisions] = full.Rules.Data.Towns[k].Stores[Good.Provisions].Usual * 3;
            }
            for (var d = 0; d < 25; d++)
            {
                foreach (var p in low.State.Ports.Values) p.Stores[Good.Provisions] = 0;
                low.Pass(1);
                full.Pass(1);
            }
            lowFoodOutbreaks += low.MalariaPorts.Count();
            stockedOutbreaks += full.MalariaPorts.Count();
            // Non-crown ports (havens/independent) are never selected for autonomous malaria outbreaks.
            Assert.All(low.MalariaPorts, p => Assert.True(Career.Crowns.Contains(low.RulerOf(p)) && !low.Rules.Data.Towns[p].Haven));
        }
        Assert.True(lowFoodOutbreaks > stockedOutbreaks, $"Expected low-food outbreaks ({lowFoodOutbreaks}) > stocked ({stockedOutbreaks}).");

        // 90-day untreated course: active on day 89, clears at day 90 without intervention.
        var untreated = NewAtSea(7);
        untreated.TriggerMalariaOutbreak("baracoa");
        Assert.Equal(90, untreated.State.Ports["baracoa"].MalariaUntil - untreated.Day, 6);
        Jump(untreated, untreated.Date.AddDays(89));
        Assert.Contains("baracoa", untreated.MalariaPorts);
        untreated.Pass(1);
        Assert.DoesNotContain("baracoa", untreated.MalariaPorts);

        // 90-day untreated course + 120-peso medicine voyage delivery (+40 pop up to 2*base cap, +3 recruits) + overdue active vs resolved.
        var c = NewAtSea(7);
        var sick = "baracoa";
        c.TriggerMalariaOutbreak(sick);
        Assert.Equal(90, c.State.Ports[sick].MalariaUntil - c.Day, 6);
        var village = c.Settlements.First(s => s.Kind == SettlementKind.Village);
        c.Company.Chest = 500;
        SailToSettlement(c, village);
        var cashBefore = c.Purse;
        Assert.True(c.DispatchMedicine(sick).Done);
        Assert.Equal(120, cashBefore - c.Purse, 6);
        var ship = c.State.Vessels.Single(v => v.Dispatch?.Purpose == Consignment.Medicine);
        Assert.True(c.LeaveSettlement().Done);
        AwaitDeparture(c, ship);

        // Overdue while active: -35 pop down to 100 floor, ensures >= 45 days left.
        var activeLoss = Career.Load(GameData.Rules, c.Save(), "med-loss-active");
        activeLoss.State.Ports[sick].MalariaUntil = activeLoss.Day + 30;
        activeLoss.Lose(activeLoss.State.Vessels.Single(v => v.Id == ship.Id), byPlayer: true);
        var due = activeLoss.State.Ports[sick].Expected.Single(e => e.LostKind == Consignment.Medicine).Day;
        if (due - activeLoss.Day > 1) activeLoss.Pass(due - activeLoss.Day - 0.5);
        activeLoss.State.Ports[sick].Population = 120;
        activeLoss.State.Ports[sick].MalariaUntil = activeLoss.Day + 10;
        activeLoss.Pass(1.0);
        Assert.Equal(100, activeLoss.State.Ports[sick].Population); // floored at 100
        Assert.True(activeLoss.State.Ports[sick].MalariaUntil >= activeLoss.Day + 44);

        // Negative control: port already below 100 (80) must NOT gain population from overdue medicine loss.
        var lowPopLoss = NewAtSea(7);
        lowPopLoss.TriggerMalariaOutbreak(sick);
        lowPopLoss.State.Ports[sick].Population = 80;
        lowPopLoss.State.Ports[sick].Expected.Add(new Overdue(lowPopLoss.Day + 1, "Late Boat", "vital medicines", [], LostKind: Consignment.Medicine));
        lowPopLoss.Pass(2);
        Assert.True(lowPopLoss.State.Ports[sick].Population <= 80);

        // Delivery branch: clears malaria, adds +40 residents and +3 recruits.
        var popBefore = c.State.Ports[sick].Population;
        var menBefore = c.State.Ports[sick].Men;
        ForceArrival(c, ship);
        Assert.DoesNotContain(sick, c.MalariaPorts);
        Assert.Equal(popBefore + 40, c.State.Ports[sick].Population);
        Assert.True(c.State.Ports[sick].Men >= menBefore + 2.9);

        // Overdue after already resolved: does NOT restart malaria or apply the -35 mortality cut.
        var resolvedPop = c.State.Ports[sick].Population;
        c.State.Ports[sick].Expected.Add(new Overdue(c.Day + 1, "Late Boat", "vital medicines", [], LostKind: Consignment.Medicine));
        c.Pass(2);
        Assert.DoesNotContain(sick, c.MalariaPorts);
        Assert.True(c.State.Ports[sick].Population >= resolvedPop - 2);

        // Delivery population cap control: capped at 2 * base population.
        var popCapCase = NewAtSea(7);
        var capTown = popCapCase.Rules.Data.Towns[sick];
        popCapCase.TriggerMalariaOutbreak(sick);
        popCapCase.State.Ports[sick].Population = capTown.Population * 2 - 10;
        PrepareArrival(popCapCase, sick, Consignment.Medicine);
        popCapCase.Pass(0.5);
        Assert.Equal(capTown.Population * 2, popCapCase.State.Ports[sick].Population);
    }

    [Fact]
    public void Issue221_C2_Seedling_targets_exclude_foreign_and_capped_ports_and_deliver_exact_gains()
    {
        var c = NewAtSea(7);
        c.Company.Chest = 1000;
        var mayor = c.Settlements.First(s => s.Kind == SettlementKind.European && c.ActivePorts.Count(p => c.RulerOf(p) == s.Nation) >= 4);
        var homes = c.ActivePorts.Where(p => c.RulerOf(p) == mayor.Nation).ToArray();
        var foreign = c.ActivePorts.First(p => c.RulerOf(p) != mayor.Nation);

        foreach (var h in homes) c.State.Ports[h].SugarBonus = 1.85; // default capped
        c.State.Ports[homes[1]].SugarBonus = 0.2;
        c.State.Ports[homes[2]].SugarBonus = 0.6;
        c.State.Ports[homes[3]].SugarBonus = 1.75; // eligible, will cap at 2.0 on arrival
        c.State.Standing[mayor.Nation] = 0;

        SailToSettlement(c, mayor);
        var targets = c.SeedlingTargets(mayor).ToArray();
        Assert.Equal(3, targets.Length);
        Assert.DoesNotContain(homes[0], targets);
        Assert.DoesNotContain(foreign, targets);
        Assert.Equal(homes[1], targets[0]);
        Assert.Equal(homes[2], targets[1]);

        // Negative controls: foreign port and >= 1.8 port are rejected.
        Assert.NotNull(c.CannotDispatchSeedlings(mayor, foreign));
        Assert.NotNull(c.CannotDispatchSeedlings(mayor, homes[0]));

        // Launch to second eligible home port (targets[1]): 80 pesos, +3 standing, exact delivery gains.
        var chosen = targets[1];
        var port = c.State.Ports[chosen];
        var wealthBefore = port.Wealth;
        var sugarBefore = port.Stores[Good.Sugar];
        var purseBefore = c.Purse;
        Assert.True(c.DispatchSeedlings(mayor, chosen).Done);
        Assert.Equal(80, purseBefore - c.Purse, 6);
        Assert.Equal(3, c.State.Standing[mayor.Nation], 6);

        // Negative control: second simultaneous seedling charter to ANOTHER home port is blocked!
        Assert.NotNull(c.CannotDispatchSeedlings(mayor, targets[0]));
        Assert.False(c.DispatchSeedlings(mayor, targets[0]).Done);

        var ship = c.State.Vessels.Single(v => v.Dispatch?.Purpose == Consignment.Seedlings);
        mayor.Prosperity = SettlementProsperity.Poor;
        Assert.True(c.LeaveSettlement().Done);
        AwaitDeparture(c, ship);
        var sugarBeforeArrive = port.Stores[Good.Sugar];
        var wealthBeforeArrive = port.Wealth;
        ForceArrival(c, ship);
        Assert.Equal(1.05, port.SugarBonus, 6);
        Assert.True(port.Stores[Good.Sugar] >= sugarBeforeArrive + 5.5);
        Assert.InRange(port.Wealth - wealthBeforeArrive, 215, 225);
        Assert.Equal(SettlementProsperity.Modest, mayor.Prosperity);

        // Cap control: arriving at 1.75 bonus caps at 2.0 and wealth caps at 2 * base purse.
        var capTest = NewAtSea(7);
        var capTown = capTest.Rules.Data.Towns["baracoa"];
        var capPort = capTest.State.Ports["baracoa"];
        capPort.SugarBonus = 1.75;
        capPort.Wealth = capTown.Purse * 2 - 50;
        PrepareArrival(capTest, "baracoa", Consignment.Seedlings);
        capTest.Pass(0.5);
        Assert.Equal(2.0, capPort.SugarBonus, 6);
        Assert.Equal(capTown.Purse * 2, capPort.Wealth, 6);
    }

    [Fact]
    public void Issue221_C3_Seedling_single_active_shipment_autonomous_cadence_and_no_phantom_loss()
    {
        // Automatic seedling launch never occurs before day 180 (negative control at day 90),
        // DOES occur on day >= 180 (% 90 == 0), and is blocked when a player seedling charter is already active.
        ulong autoSeed = 0;
        for (ulong seed = 1; seed <= 40 && autoSeed == 0; seed++)
        {
            var early = NewAtSea(seed);
            Jump(early, Career.OpeningDate(1690).AddDays(89));
            early.Pass(1);
            Assert.DoesNotContain(early.State.Vessels, v => v.Dispatch?.Purpose == Consignment.Seedlings);

            var c = NewAtSea(seed);
            _ = c.Save();
            Jump(c, Career.OpeningDate(1690).AddDays(179));
            c.Pass(1);
            if (c.State.Vessels.Any(v => v.Dispatch?.Purpose == Consignment.Seedlings)) autoSeed = seed;
        }
        Assert.True(autoSeed > 0, "Expected an automatic seedling dispatch across 40 seeds at day 180.");

        // Single active shipment: a player seedling charter already in transit blocks the same seed's day-180 automatic launch.
        var blocked = NewAtSea(autoSeed);
        blocked.Company.Chest = 1000;
        var mayor = blocked.Settlements.First(s => s.Kind == SettlementKind.European && blocked.SeedlingTargets(s).Any());
        var targetPort = blocked.SeedlingTargets(mayor).First();
        SailToSettlement(blocked, mayor);
        Assert.True(blocked.DispatchSeedlings(mayor, targetPort).Done);
        Assert.True(blocked.LeaveSettlement().Done);
        var playerShip = Assert.Single(blocked.State.Vessels, v => v.Dispatch?.Purpose == Consignment.Seedlings);
        playerShip.SailsOn = double.MaxValue; // keep player charter active across day 180
        Jump(blocked, Career.OpeningDate(1690).AddDays(179));
        blocked.Pass(1);
        Assert.Single(blocked.State.Vessels, v => v.Dispatch?.Purpose == Consignment.Seedlings);

        // Overdue seedling loss imposes NO one-third wealth penalty; unresolved crop story expires with no gain or penalty.
        var lossCase = NewAtSea(7);
        var port = lossCase.State.Ports["baracoa"];
        port.Wealth = 1200;
        port.Expected.Add(new Overdue(lossCase.Day + 1, "Lost Coaster", "sugar seedlings", [], LostKind: Consignment.Seedlings));
        lossCase.Pass(1.5);
        Assert.True(port.Wealth > 1100); // NO one-third wealth cut
        Assert.Equal(0, port.SugarBonus);

        // Unresolved crop story without an assigned ship expires after 60 days with zero sugar gain and zero wealth penalty.
        var storyCase = NewAtSea(7);
        var sPort = storyCase.State.Ports["baracoa"];
        sPort.Wealth = 1200;
        sPort.Tidings = "Rumor of sugar seedlings bound for Baracoa";
        sPort.TidingsUntil = storyCase.Day + 60;
        Jump(storyCase, storyCase.Date.AddDays(61));
        storyCase.Pass(1);
        Assert.True(sPort.TidingsUntil <= storyCase.Day);
        Assert.Equal(0, sPort.SugarBonus);
        Assert.True(sPort.Wealth > 1100);

        // Delivered seedling story expires after 60 days without reverting SugarBonus.
        PrepareArrival(lossCase, "baracoa", Consignment.Seedlings);
        lossCase.Pass(0.5);
        Assert.Equal(0.45, port.SugarBonus, 6);
        Assert.True(port.TidingsUntil > lossCase.Day);
        Jump(lossCase, lossCase.Date.AddDays(61));
        Assert.True(port.TidingsUntil <= lossCase.Day);
        Assert.Equal(0.45, port.SugarBonus, 6);
    }

    [Fact]
    public void Issue221_C4_Relic_custody_no_duplicate_in_transit_delivery_loss_and_autonomous_launch()
    {
        var c = NewAtSea(7);
        var donors = c.Settlements.Where(s => s.Kind == SettlementKind.Mission && s.HasHolyRelic).ToArray();
        Assert.Equal(2, donors.Length);
        var receiver = c.HolyRelicDestinations(donors[0]).First();
        var reportPort = c.NearestHarbourTo(receiver.Mark);
        var wealthBefore = c.State.Ports[reportPort].Wealth;
        var prosBefore = receiver.Prosperity;

        SailToSettlement(c, donors[0]);
        Assert.True(c.DispatchHolyRelic(donors[0], receiver).Done);
        Assert.True(donors[0].RelicInTransit);
        // Duplicate transfer from same donor or to same recipient blocked while in transit.
        Assert.False(c.DispatchHolyRelic(donors[0], receiver).Done);
        SailToSettlement(c, donors[1]);
        Assert.False(c.DispatchHolyRelic(donors[1], receiver).Done);
        Assert.True(c.LeaveSettlement().Done);

        var ship = c.State.Vessels.Single(v => v.Dispatch?.Purpose == Consignment.Relic);
        AwaitDeparture(c, ship);

        // Loss branch: donor loses custody, recipient gets nothing, reporting harbour records failure with no marker or wealth.
        var lost = Career.Load(GameData.Rules, c.Save(), "relic-lost");
        var lostWealthBefore = lost.State.Ports[reportPort].Wealth;
        lost.Lose(lost.State.Vessels.Single(v => v.Id == ship.Id), byPlayer: true);
        Assert.False(lost.ActiveSettlement(donors[0].Mark)!.HasHolyRelic);
        Assert.False(lost.ActiveSettlement(donors[0].Mark)!.RelicInTransit);
        Assert.False(lost.ActiveSettlement(receiver.Mark)!.HasHolyRelic);
        Assert.Equal(prosBefore, lost.ActiveSettlement(receiver.Mark)!.Prosperity);
        Assert.False(lost.State.Ports[reportPort].HasHolyRelic);
        Assert.Equal(lostWealthBefore, lost.State.Ports[reportPort].Wealth, 6);
        var relicDue = lost.State.Ports[reportPort].Expected.Single(e => e.LostKind == Consignment.Relic).Day;
        lost.Pass(relicDue - lost.Day + 0.5);
        Assert.Contains("holy relic", lost.State.Ports[reportPort].Tidings, StringComparison.OrdinalIgnoreCase);
        Assert.False(lost.State.Ports[reportPort].HasHolyRelic);

        // Delivery branch: donor loses custody, recipient gains custody & prosperity, reporting harbour gains marker & +200 wealth.
        var wealthBeforeDeliver = c.State.Ports[reportPort].Wealth;
        ForceArrival(c, ship);
        Assert.False(donors[0].HasHolyRelic);
        Assert.False(donors[0].RelicInTransit);
        Assert.True(receiver.HasHolyRelic);
        Assert.True(receiver.Prosperity > prosBefore || prosBefore == SettlementProsperity.Prosperous);
        Assert.True(c.State.Ports[reportPort].HasHolyRelic);
        Assert.InRange(c.State.Ports[reportPort].Wealth - wealthBeforeDeliver, 195, 205);

        // Autonomous relic launch: never before day 180 (negative control at day 120), fires on day 240 (% 120 == 0),
        // and is blocked while a manual relic transfer is already in transit.
        ulong autoRelicSeed = 0;
        for (ulong seed = 1; seed <= 40 && autoRelicSeed == 0; seed++)
        {
            var early = NewAtSea(seed);
            Jump(early, Career.OpeningDate(1690).AddDays(119));
            early.Pass(1);
            Assert.DoesNotContain(early.State.Vessels, v => v.Dispatch?.Purpose == Consignment.Relic);

            var probe = NewAtSea(seed);
            Jump(probe, Career.OpeningDate(1690).AddDays(239));
            probe.Pass(1);
            if (probe.State.Vessels.Any(v => v.Dispatch?.Purpose == Consignment.Relic))
            {
                autoRelicSeed = seed;
                var autoShip = Assert.Single(probe.State.Vessels, v => v.Dispatch?.Purpose == Consignment.Relic);
                var autoDonor = probe.ActiveSettlement(autoShip.Dispatch!.SourceMark!)!;
                Assert.True(autoDonor.RelicInTransit);
            }
        }
        Assert.True(autoRelicSeed > 0, "Expected an autonomous relic launch across 40 seeds at day 240.");

        var blockedRelic = NewAtSea(autoRelicSeed);
        var bDonor = blockedRelic.Settlements.First(s => s.Kind == SettlementKind.Mission && s.HasHolyRelic);
        var bRecv = blockedRelic.HolyRelicDestinations(bDonor).First();
        SailToSettlement(blockedRelic, bDonor);
        Assert.True(blockedRelic.DispatchHolyRelic(bDonor, bRecv).Done);
        Assert.True(blockedRelic.LeaveSettlement().Done);
        var manualRelicShip = Assert.Single(blockedRelic.State.Vessels, v => v.Dispatch?.Purpose == Consignment.Relic);
        manualRelicShip.SailsOn = double.MaxValue;
        Jump(blockedRelic, Career.OpeningDate(1690).AddDays(239));
        blockedRelic.Pass(1);
        Assert.Single(blockedRelic.State.Vessels, v => v.Dispatch?.Purpose == Consignment.Relic);
    }

    // -----------------------------------------------------------------------
    // ISSUE #222 — Dated eyewitness reports vs live port conditions
    // -----------------------------------------------------------------------

    [Fact]
    public void Issue222_C1_Dated_market_reports_round_to_fives_age_at_90_days_delay_loss_2_to_365_and_minor_refresh()
    {
        var c = NewAtSea(11);
        var origin = "santiago";
        var dest = "tortuga";
        var rawPrices = Career.Goods.ToDictionary(g => g, _ => 43);
        var letter = new Report(origin, "HMS Courier", 0, 5000, 70, 25, 4200, "Governor", "Busy trade", rawPrices);
        var ship = PrepareArrival(c, dest, Consignment.None, letter: letter);
        c.Pass(0.5);

        // Returning visitor gets exact unrounded prices (43, Approximate == false) vs first-visit stranger (45, Approximate == true).
        var returning = Career.Load(GameData.Rules, c.Save(), "returning-visitor");
        returning.State.Ports[dest].Visits = 1;
        Assert.True(NationTests.Call(returning, dest).Done);
        var exactHeard = returning.Knows(origin)!;
        Assert.False(exactHeard.Approximate);
        Assert.Equal(43, exactHeard.Prices[Good.Cocoa]);

        // First visit stranger gets approximate prices rounded to 5s (43 -> 45).
        c.State.Ports[dest].Visits = 0;
        Assert.True(NationTests.Call(c, dest).Done);
        var heard = c.Knows(origin)!;
        Assert.True(heard.Approximate);
        Assert.All(heard.Prices.Values, p => Assert.Equal(0, p % 5));
        Assert.Equal(45, heard.Prices[Good.Cocoa]);
        Assert.Equal("HMS Courier", heard.Source);
        Assert.Equal(Career.OpeningDate(1690), c.ReportDate(heard));

        // Changing live origin market does NOT mutate the dated eyewitness report; ages past day 90.
        c.State.Ports[origin].Stores[Good.Cocoa] = 0;
        Assert.Equal(45, c.Knows(origin)!.Prices[Good.Cocoa]);
        Jump(c, c.ReportDate(heard).AddDays(90));
        Assert.False(c.Stale(heard));
        Jump(c, c.ReportDate(heard).AddDays(91));
        Assert.True(c.Stale(heard));

        // Intercepted messenger: close loss clamps to 2 days, healthy distant loss sits strictly inside (2, 365),
        // crippled distant loss clamps strictly to 365 days, letter never delivered, and notice waits until due date.
        var intercept = NewAtSea(7);
        var closeShip = PrepareArrival(intercept, dest, Consignment.Soldiers, letter: letter);
        closeShip.Position = intercept.Rules.Chart.Places[dest];
        var day0 = intercept.Day;
        intercept.Lose(closeShip, byPlayer: true);
        Assert.DoesNotContain(origin, intercept.State.Ports[dest].Post.Keys);
        var closeDue = Assert.Single(intercept.State.Ports[dest].Expected).Day - day0;
        Assert.Equal(2, closeDue, 6);

        var midShip = intercept.State.Vessels.First(v => v.Trade == Trade.Merchant);
        midShip.From = "barbados";
        midShip.To = "veracruz";
        midShip.Position = intercept.Rules.Chart.Places["barbados"];
        midShip.Way = intercept.Rules.Chart.Route("barbados", "veracruz").ToArray();
        midShip.Along = 0;
        midShip.Lying = false;
        midShip.Sails = 1.0;
        midShip.Dispatch = new Dispatch("veracruz", Consignment.Soldiers, null, Recipient: intercept.RulerOf("veracruz"));
        intercept.Lose(midShip, byPlayer: true);
        var midDue = intercept.State.Ports["veracruz"].Expected.Last().Day - day0;
        Assert.True(midDue > 2 && midDue < 365, $"Expected un-clamped distant delay strictly in (2, 365), got {midDue:0.###}");

        var farShip = intercept.State.Vessels.First(v => v.Trade == Trade.Merchant);
        farShip.From = "veracruz";
        farShip.To = "barbados";
        farShip.Position = intercept.Rules.Chart.Places["veracruz"];
        farShip.Way = intercept.Rules.Chart.Route("veracruz", "barbados").ToArray();
        farShip.Along = 0;
        farShip.Lying = false;
        farShip.Sails = 0.01;
        farShip.Dispatch = new Dispatch("barbados", Consignment.Soldiers, null, Recipient: intercept.RulerOf("barbados"));
        intercept.Lose(farShip, byPlayer: true);
        var farDue = intercept.State.Ports["barbados"].Expected.Last().Day - day0;
        Assert.Equal(365, farDue, 6);

        // Notice arrival check: Tortuga has NO overdue tidings before day +2 and receives them once day +2 passes.
        intercept.Pass(1.5);
        Assert.Single(intercept.State.Ports[dest].Expected);
        Assert.DoesNotContain(closeShip.Name, intercept.State.Ports[dest].Tidings);
        intercept.Pass(1.0);
        Assert.Empty(intercept.State.Ports[dest].Expected);
        Assert.Contains(closeShip.Name, intercept.State.Ports[dest].Tidings);

        // Minor site refreshes nearest major harbour.
        var site = intercept.Settlements.First();
        var near = intercept.NearestHarbourTo(site.Mark);
        intercept.State.Notebook.Remove(near);
        SailToSettlement(intercept, site);
        Assert.True(intercept.AskSettlementNews().Done);
        var refreshed = intercept.Knows(near);
        Assert.NotNull(refreshed);
        Assert.Contains(site.Leader, refreshed!.Source);
    }

    [Fact]
    public void Issue222_C2_Chart_events_distinguish_ongoing_conditions_from_dated_incidents_and_never_leak_unknown_ports()
    {
        var c = NewAtSea(7);
        var unknown = "santiago";
        var incidentPort = "baracoa";
        c.State.Notebook.Remove(unknown);
        c.State.Notebook.Remove(incidentPort);

        // Negative control: unobserved live malaria, storm, treaty and tidings NEVER leak on ChartEventFor or ChartPortDetail.
        var live = c.State.Ports[unknown];
        live.MalariaUntil = c.Day + 90;
        live.StormUntil = c.Day + 35;
        live.TreatyUntil = c.Day + 120;
        live.Tidings = "Secret outbreak";
        live.TidingsUntil = c.Day + 60;
        Assert.Null(c.Knows(unknown));
        Assert.Null(c.ChartEventFor(unknown));
        var unknownInfo = c.ChartPortDetail(unknown);
        Assert.Null(unknownInfo.Report);
        Assert.Null(unknownInfo.Assessment);

        // Once a dated report arrives via visit/letter, ongoing conditions are distinguished from a completed incident,
        // and port strength Assessment stays available alongside the event notice.
        var condReport = new Report(unknown, "Packet Swift", (int)c.Day, live.Population, live.Garrison, live.Fort,
            (int)live.Wealth, live.Governor, "", Career.Goods.ToDictionary(g => g, _ => 30),
            Malaria: true, Storm: true, Treaty: false);
        c.State.Notebook[unknown] = condReport;
        var condNotice = c.ChartEventFor(unknown);
        Assert.NotNull(condNotice);
        Assert.Equal(PortChartEventKind.OngoingCondition, condNotice!.Kind);
        Assert.True(condNotice.Malaria && condNotice.Storm && !condNotice.Treaty);
        Assert.False(condNotice.HasDatedIncident);
        Assert.False(condNotice.Live);
        Assert.False(condNotice.Stale);
        Assert.NotNull(c.ChartPortDetail(unknown).Assessment);

        // Combined ongoing condition + dated incident preserves both summaries; live visit sets Live == true.
        var bothPort = "portRoyal";
        c.State.Notebook[bothPort] = new Report(bothPort, "Kingston Packet", (int)c.Day, 2400, 115, 30, 2100, "Governor",
            "The earthquake destroyed the harbourfront", Career.Goods.ToDictionary(g => g, _ => 40), Storm: true);
        var bothNotice = c.ChartEventFor(bothPort)!;
        Assert.Equal(PortChartEventKind.OngoingCondition, bothNotice.Kind);
        Assert.True(bothNotice.HasOngoingCondition && bothNotice.HasDatedIncident);
        Assert.Equal("storm damage", bothNotice.ConditionSummary);
        Assert.Contains("earthquake", bothNotice.Incident!, StringComparison.OrdinalIgnoreCase);

        // Recently completed incident without ongoing condition reports as DatedIncident.
        var incReport = new Report(incidentPort, "Merchant Dove", (int)c.Day, 1200, 30, 10, 1500, "Governor",
            "Merchant Dove brought settlers", Career.Goods.ToDictionary(g => g, _ => 30));
        c.State.Notebook[incidentPort] = incReport;
        var incNotice = c.ChartEventFor(incidentPort);
        Assert.NotNull(incNotice);
        Assert.Equal(PortChartEventKind.DatedIncident, incNotice!.Kind);
        Assert.False(incNotice.HasOngoingCondition);
        Assert.True(incNotice.HasDatedIncident);
        Assert.Equal("Merchant Dove brought settlers", incNotice.Incident);

        // Live in-port observation marks Live == true and Stale == false.
        var liveVisit = Career.Load(GameData.Rules, c.Save(), "chart-event-live");
        Assert.True(NationTests.Call(liveVisit, unknown).Done);
        var liveNotice = liveVisit.ChartEventFor(unknown)!;
        Assert.True(liveNotice.Live);
        Assert.False(liveNotice.Stale);
        Assert.True(liveNotice.Malaria && liveNotice.Storm && liveNotice.Treaty);

        // Save/reload preserves dated condition flags and staleness past 90 days.
        var reloaded = Career.Load(GameData.Rules, c.Save(), "chart-event-persist");
        Assert.Equal(condNotice, reloaded.ChartEventFor(unknown));
        Assert.Equal(incNotice, reloaded.ChartEventFor(incidentPort));
        reloaded.Pass(91);
        Assert.True(reloaded.ChartEventFor(unknown)!.Stale);
        Assert.True(reloaded.ChartEventFor(incidentPort)!.Stale);
    }

    [Fact]
    public void Issue222_C3_Asking_for_news_is_idempotent_and_never_spawns_or_rerolls_voyages()
    {
        var c = new Career(GameData.Rules, 7);
        c.State.Peace = double.MaxValue;
        foreach (var v in c.State.Vessels) v.Dispatch = null;

        // With an assigned transport hull: asking twice returns the exact same vessel and never spawns/rerolls.
        var target = c.State.Vessels.First();
        target.From = "tortuga";
        target.To = "baracoa";
        target.Position = c.Rules.Chart.Aim("tortuga");
        target.Lying = false;
        target.Spared = false;
        target.Way = c.Rules.Chart.Route("tortuga", "baracoa").ToArray();
        target.Dispatch = new Dispatch("baracoa", Consignment.Soldiers, null, Recipient: Nation.Spain);

        var idsBefore = c.State.Vessels.Select(v => v.Id).ToArray();
        var first = Assert.Single(c.BarmaidLeads(), l => l.Kind == BarmaidLeadKind.Transport);
        var second = Assert.Single(c.BarmaidLeads(), l => l.Kind == BarmaidLeadKind.Transport);
        Assert.Equal(target.Id, first.VesselId);
        Assert.Equal(first, second);
        Assert.Equal(idsBefore, c.State.Vessels.Select(v => v.Id).ToArray());

        // Without an assigned hull (unassigned port tidings/outbreak/overdue): asking twice spawns ZERO ships.
        target.Dispatch = null;
        c.TriggerMalariaOutbreak("baracoa");
        c.State.Ports["baracoa"].Tidings = "Unassigned rumour";
        c.State.Ports["baracoa"].TidingsUntil = c.Day + 60;
        Assert.DoesNotContain(c.BarmaidLeads(), l => l.Kind == BarmaidLeadKind.Transport);
        _ = c.Rumours();
        Assert.DoesNotContain(c.BarmaidLeads(), l => l.Kind == BarmaidLeadKind.Transport);
        _ = c.Rumours();
        Assert.Equal(idsBefore, c.State.Vessels.Select(v => v.Id).ToArray());
    }

    [Fact]
    public void Issue222_C4_Sixty_day_news_expiry_preserves_active_conditions_and_overdue_resolutions_across_reload()
    {
        var c = NewAtSea(7);
        var key = "baracoa";
        var port = c.State.Ports[key];
        Assert.True(NationTests.Call(c, key).Done);
        // Keep autonomous relief ships out of the isolated 60-day tidings expiry fixture.
        c.State.Vessels.Clear();
        c.State.Replacements.Clear();
        c.TriggerMalariaOutbreak(key); // 90 days from current day
        port.TreatyUntil = c.Day + 120;
        port.Tidings = "Temporary headline";
        port.TidingsUntil = c.Day + 60;
        port.Expected.Clear();
        port.Expected.Add(new Overdue(c.Day + 75, "Late Frigate", "reinforcements", [Good.Sugar], Consignment.Soldiers, c.RulerOf(key), Consignment.Soldiers));

        // Cross day 60: tidings expire, while malaria, treaty, and day-75 overdue entry stay active across reload.
        c.Pass(61);
        var reloaded = Career.Load(GameData.Rules, c.Save(), "post-60-expiry");
        var rPort = reloaded.State.Ports[key];
        Assert.Equal("", reloaded.Knows(key)!.Event);
        Assert.True(rPort.MalariaUntil > reloaded.Day);
        Assert.True(rPort.TreatyUntil > reloaded.Day);
        var notice = reloaded.ChartEventFor(key)!;
        Assert.Equal(PortChartEventKind.OngoingCondition, notice.Kind);
        Assert.True(notice.Malaria && notice.Treaty && !notice.HasDatedIncident);
        Assert.Single(rPort.Expected);

        // Cross day 75: scheduled overdue defence AND cargo resolution still execute cleanly!
        var lossBefore = rPort.DefenceLoss;
        reloaded.Pass(16);
        Assert.Empty(rPort.Expected);
        Assert.True(rPort.DefenceLoss > lossBefore + 0.10);
        Assert.True(rPort.RaidUntil.GetValueOrDefault(Good.Sugar) > reloaded.Day);
        Assert.Contains("Late Frigate", rPort.Tidings);
    }

    // -----------------------------------------------------------------------
    // ISSUE #223 — Annual Spanish treasure convoy interception
    // -----------------------------------------------------------------------

    [Fact]
    public void Issue223_C1_Convoy_route_annual_window_and_fallbacks_for_blockade_invalid_stop_and_missing_hulls()
    {
        // Blocked Havana defers assembly.
        var (blocked, _, _) = StageConvoy(1692, ["cumana", "cartagena", "santiago", "veracruz"], triggerAssembly: false);
        blocked.State.Missions.Add(new Mission
        {
            Id = blocked.State.NextMission++, Kind = Errand.Blockade, Giver = Giver.Governor, For = Nation.France,
            Against = Nation.Spain, From = "tortuga", To = "havana", Title = "Blockade", Story = "Hold station.",
            Pay = 0, Standing = 0, Days = 10, Until = blocked.Day + 30, State = Progress.Taken, Along = 1,
        });
        blocked.Stand(blocked.Rules.Chart.Aim("havana"), 0);
        blocked.Pass(1);
        Assert.Null(blocked.State.SilverConvoy);
        Assert.Contains("blockade", blocked.SilverSeasonReport(), StringComparison.OrdinalIgnoreCase);

        // Non-Spanish Havana prevents assembly.
        var (capturedHavana, _, _) = StageConvoy(1692, ["cumana", "cartagena", "santiago", "veracruz"], triggerAssembly: false);
        capturedHavana.State.Ports["havana"].Ruler = Nation.England;
        capturedHavana.Pass(1);
        Assert.Null(capturedHavana.State.SilverConvoy);
        Assert.Contains("outside Spanish hands", capturedHavana.SilverSeasonReport());

        // Missing warship prevents assembly.
        var (noEscort, fleet, _) = StageConvoy(1692, ["cumana", "cartagena", "santiago", "veracruz"], triggerAssembly: false);
        foreach (var w in noEscort.State.Vessels.Where(v => v.Nation == Nation.Spain && v.Trade == Trade.Warship))
            w.SailsOn = double.MaxValue;
        noEscort.Pass(1);
        Assert.Null(noEscort.State.SilverConvoy);
        Assert.Contains("waiting for ships", noEscort.SilverSeasonReport(), StringComparison.OrdinalIgnoreCase);

        // Missing merchant prevents assembly.
        var (noMerchant, _, _) = StageConvoy(1692, ["cumana", "cartagena", "santiago", "veracruz"], triggerAssembly: false);
        foreach (var m in noMerchant.State.Vessels.Where(v => v.Nation == Nation.Spain && v.Trade == Trade.Merchant))
            m.SailsOn = double.MaxValue;
        noMerchant.Pass(1);
        Assert.Null(noMerchant.State.SilverConvoy);
        Assert.Contains("waiting for ships", noMerchant.SilverSeasonReport(), StringComparison.OrdinalIgnoreCase);

        // Minimum 1-merchant + 1-escort convoy assembles cleanly.
        var (minConvoy, _, _) = StageConvoy(1692, ["santiago", "santiago"]);
        Assert.NotNull(minConvoy.State.SilverConvoy);
        Assert.Single(minConvoy.State.SilverConvoy!.Transports);
        Assert.NotNull(minConvoy.State.SilverConvoy.Escort);

        // Valid April assembly creates 3 transports + 1 escort ending at Havana -> Florida Channel, once per year,
        // reroutes around an invalid intermediate stop, and completes cleanly on Florida arrival without re-assembling in May.
        var (ok, _, _) = StageConvoy(1692, ["cumana", "cartagena", "veracruz", "santiago"]);
        var convoy = Assert.IsType<SilverConvoy>(ok.State.SilverConvoy);
        Assert.Equal(3, convoy.Transports.Count);
        Assert.NotNull(convoy.Escort);
        Assert.Equal("havana", convoy.Stops[^1]);
        Assert.Equal(1692, ok.State.LastSilverConvoyYear);
        Assert.True(convoy.Stops.Count >= 3);

        // Arrive at gathering stop -> launches Coasting leg toward Stops[1]; capture Stops[1] -> reroutes to Stops[2] and marks lead Changed.
        foreach (var id in convoy.Transports.Append(convoy.Escort!.Value))
        {
            var v = ok.State.Vessels.Single(s => s.Id == id);
            if (!v.Lying) ForceArrival(ok, v);
        }
        ok.Pass(1);
        Assert.Equal(SilverConvoyLeg.Coasting, convoy.Leg);
        var invalidStop = convoy.Stops[convoy.StopIndex];
        var nextStop = convoy.Stops[convoy.StopIndex + 1];
        ok.State.SilverConvoyLead = new SilverConvoyLead(convoy.Stops[0], invalidStop, ok.Date, 4, "Test witness");
        ok.State.Ports[invalidStop].Ruler = Nation.England;
        ok.Pass(1);
        Assert.Equal(nextStop, convoy.Stops[convoy.StopIndex]);
        Assert.All(convoy.Transports.Append(convoy.Escort!.Value),
            id => Assert.Equal(nextStop, ok.State.Vessels.Single(v => v.Id == id).To));
        Assert.True(ok.State.SilverConvoyLead!.Changed);
        Assert.Equal(nextStop, ok.State.SilverConvoyLead.RedirectedTo);

        // Advance through remaining stops onto Outbound -> Florida Channel, finish convoy, verify no second convoy in May 1692.
        for (var guard = 0; guard < 10 && ok.State.SilverConvoy is not null; guard++)
        {
            var active = ok.State.SilverConvoy;
            foreach (var id in active.Transports.Append(active.Escort!.Value))
            {
                var v = ok.State.Vessels.Single(s => s.Id == id);
                if (!v.Lying) ForceArrival(ok, v);
            }
            ok.Pass(1);
        }
        Assert.Null(ok.State.SilverConvoy);
        Jump(ok, new DateOnly(1692, 5, 10));
        foreach (var v in ok.State.Vessels.Where(v => v.Nation == Nation.Spain)) { v.Lying = true; v.From = v.To = "santiago"; v.SailsOn = 0; }
        ok.Pass(1);
        Assert.Null(ok.State.SilverConvoy);
    }

    [Fact]
    public void Issue223_C2_Convoy_interception_at_assembly_first_call_and_final_call_verifies_payout_and_timing_tradeoff()
    {
        var (baseCareer, fleet, originalGold) = StageConvoy(1692, ["cumana", "cartagena", "veracruz", "santiago"]);
        var convoy = Assert.IsType<SilverConvoy>(baseCareer.State.SilverConvoy);
        // Pick an underway transport converging to the gathering port (isolated from the escort's route).
        var transportId = convoy.Transports.First(id => !baseCareer.State.Vessels.Single(v => v.Id == id).Lying);
        var expectedPayout = Math.Round(originalGold[transportId] + 6000);

        static void AdvanceConvoyLeg(Career career)
        {
            var c = career.State.SilverConvoy!;
            foreach (var id in c.Transports.Append(c.Escort!.Value))
            {
                var v = career.State.Vessels.Single(s => s.Id == id);
                if (!v.Lying) ForceArrival(career, v);
            }
            career.Pass(1);
        }

        // Branch A: Clean interception during assembly (Gathering): transport is isolated from escort on its own leg,
        // actual prize Take() pays originalGold + 6000, and releasing zeroes vault to prevent re-farming.
        var atAssembly = Career.Load(GameData.Rules, baseCareer.Save(), "convoy-assembly");
        atAssembly.Pass(1); // clear initial 0.2–0.6 day staggered harbour departure
        var assemblyShip = atAssembly.State.Vessels.Single(v => v.Id == transportId);
        var assemblyEscort = atAssembly.State.Vessels.Single(v => v.Id == atAssembly.State.SilverConvoy!.Escort!.Value);
        Assert.Equal(SilverConvoyLeg.Gathering, atAssembly.State.SilverConvoy!.Leg);
        Assert.NotEqual(assemblyShip.From, assemblyEscort.From);
        var assemblyChest = atAssembly.Company.Chest;
        atAssembly.Take(BringIntoView(atAssembly, assemblyShip));
        Assert.Equal(expectedPayout, atAssembly.Company.Chest - assemblyChest);
        Assert.Equal(expectedPayout, atAssembly.Spoils!.Gold);
        Assert.True(atAssembly.DecidePrize(PrizeFate.LetGo).Done);
        Assert.Equal(0, assemblyShip.Gold);
        Assert.Equal("silver convoy transport", atAssembly.Purpose(assemblyShip));

        // Branch B: After first call (Coasting): real Arrive() transitions to Coasting where transport sails WITH escort
        // on the same leg carrying regional cargo, and actual prize Take() pays full originalGold + 6000 + prize cargo.
        var afterFirst = Career.Load(GameData.Rules, baseCareer.Save(), "convoy-coasting");
        AdvanceConvoyLeg(afterFirst);
        afterFirst.Pass(1); // clear staggered harbour departure so ships are underway on the Coasting leg
        var cB = afterFirst.State.SilverConvoy!;
        Assert.Equal(SilverConvoyLeg.Coasting, cB.Leg);
        var coastShip = afterFirst.State.Vessels.Single(v => v.Id == transportId);
        var escortB = afterFirst.State.Vessels.Single(v => v.Id == cB.Escort!.Value);
        Assert.Equal(coastShip.From, escortB.From);
        Assert.Equal(coastShip.To, escortB.To);
        Assert.Equal(originalGold[transportId] + 6000, coastShip.Gold);
        Assert.True(coastShip.Laden > 0, $"First-call Coasting transport must carry regional cargo, got Laden={coastShip.Laden}");
        var coastChest = afterFirst.Company.Chest;
        var coastLadenBefore = afterFirst.Laden;
        afterFirst.Take(BringIntoView(afterFirst, coastShip));
        Assert.Equal(expectedPayout, afterFirst.Company.Chest - coastChest);
        Assert.Equal(expectedPayout, afterFirst.Spoils!.Gold);
        Assert.True(afterFirst.Spoils.Cargo.Values.Sum() > 0);
        Assert.True(afterFirst.TakeAllPrizeCargo().Done);
        Assert.True(afterFirst.Laden > coastLadenBefore);
        Assert.True(afterFirst.DecidePrize(PrizeFate.LetGo).Done);
        Assert.Equal(0, coastShip.Gold);

        // Branch C: After final call (Outbound Havana -> Florida): real Arrive() transitions through Havana to Outbound
        // sailing WITH escort carrying Havana export cargo, and actual prize Take() pays full originalGold + 6000 + cargo.
        var afterFinal = Career.Load(GameData.Rules, baseCareer.Save(), "convoy-outbound");
        for (var guard = 0; guard < 8 && afterFinal.State.SilverConvoy!.Leg != SilverConvoyLeg.Outbound; guard++)
            AdvanceConvoyLeg(afterFinal);
        afterFinal.Pass(1); // clear staggered harbour departure so ships are underway on the Outbound leg
        var cC = afterFinal.State.SilverConvoy!;
        Assert.Equal(SilverConvoyLeg.Outbound, cC.Leg);
        var outShip = afterFinal.State.Vessels.Single(v => v.Id == transportId);
        var escortC = afterFinal.State.Vessels.Single(v => v.Id == cC.Escort!.Value);
        Assert.Equal("havana", outShip.From);
        Assert.Equal("florida", outShip.To);
        Assert.Equal("florida", escortC.To);
        Assert.Equal(originalGold[transportId] + 6000, outShip.Gold);
        Assert.True(outShip.Laden > 0, $"Outbound Havana->Florida transport must carry export cargo, got Laden={outShip.Laden}");
        var outChest = afterFinal.Company.Chest;
        var outLadenBefore = afterFinal.Laden;
        afterFinal.Take(BringIntoView(afterFinal, outShip));
        Assert.Equal(expectedPayout, afterFinal.Company.Chest - outChest);
        Assert.Equal(expectedPayout, afterFinal.Spoils!.Gold);
        Assert.True(afterFinal.Spoils.Cargo.Values.Sum() > 0);
        Assert.True(afterFinal.TakeAllPrizeCargo().Done);
        Assert.True(afterFinal.Laden > outLadenBefore);
    }

    [Fact]
    public void Issue223_C3_Convoy_lead_2300m_range_seven_day_staleness_and_unchanged_dwell()
    {
        // Stage player ALREADY docked at Santiago before April 1 so DepartAt stagger is actively pending when Coasting launches!
        var c = NewAtSea(7);
        Jump(c, new DateOnly(1691, 3, 27));
        Assert.True(NationTests.Call(c, "santiago").Done); // 3 VisitDays -> 30 Mar 1691
        var spanish = c.State.Vessels.Where(v => v.Nation == Nation.Spain).ToArray();
        var fleet = spanish.Where(v => v.Trade == Trade.Merchant).Take(2)
            .Append(spanish.First(v => v.Trade == Trade.Warship)).ToArray();
        foreach (var v in spanish) v.SailsOn = double.MaxValue;
        foreach (var ship in fleet)
        {
            ship.Lying = true;
            ship.From = ship.To = "santiago";
            ship.SailsOn = c.Day + 3; // stays lying through 31 Mar, ready on 1 Apr (<= Day + 4)
            ship.Position = c.Rules.Chart.Places["santiago"];
            ship.Way = [];
            ship.Dispatch = null;
            ship.Passenger = null;
            c.State.Missions.RemoveAll(m => m.Vessel == ship.Id);
        }
        c.Pass(2); // 1 Apr 1691 -> Gathering at Santiago
        c.Pass(1); // 2 Apr 1691 -> Coasting launches with active staggered DepartAt (0, 0.2, 0.4 d)
        var convoy = Assert.IsType<SilverConvoy>(c.State.SilverConvoy);
        Assert.Contains(fleet, v => c.ConvoyWaitingToDepart(v));

        // Exact 2,300 m boundary: 2300.01 m fails; 2300.00 m succeeds.
        var boundary = Career.Load(GameData.Rules, c.Save(), "convoy-boundary");
        var santiagoPos = boundary.Rules.Chart.Places["santiago"];
        foreach (var id in boundary.State.SilverConvoy!.Transports.Append(boundary.State.SilverConvoy.Escort!.Value))
            boundary.State.Vessels.Single(v => v.Id == id).Position = santiagoPos + new Vec2(2300.01, 0);
        Assert.False(boundary.AskAboutSilverConvoy().Done);
        boundary.State.Vessels.Single(v => v.Id == boundary.State.SilverConvoy.Transports[0]).Position = santiagoPos + new Vec2(2300.0, 0);
        Assert.True(boundary.AskAboutSilverConvoy().Done);

        // Far port outside 2,300 m fails.
        var far = Career.Load(GameData.Rules, c.Save(), "convoy-far");
        Assert.True(far.LeavePort().Done);
        Assert.True(NationTests.Call(far, "puertoEspana").Done);
        Assert.True((far.Rules.Chart.Places["puertoEspana"] - far.Rules.Chart.Places["santiago"]).Length > 2300);
        Assert.False(far.AskAboutSilverConvoy().Done);

        // Compare port dwell and staggered departures on copies with vs without AskAboutSilverConvoy().
        var withoutAsk = Career.Load(GameData.Rules, c.Save(), "convoy-no-ask");
        var departBefore = convoy.DepartAt.OrderBy(kv => kv.Key).ToArray();
        Assert.True(c.AskAboutSilverConvoy().Done);
        var lead = Assert.IsType<SilverConvoyLead>(c.SilverConvoyLead);
        Assert.Equal(("santiago", "havana", 3), (lead.From, lead.To, lead.Ships));
        Assert.Equal(c.Date, lead.Observed);
        Assert.NotNull(lead.SeenAt);
        Assert.False(string.IsNullOrWhiteSpace(lead.Vessel));
        Assert.Equal(departBefore, convoy.DepartAt.OrderBy(kv => kv.Key).ToArray());

        foreach (var step in new[] { 0.15, 0.20, 1.65 })
        {
            c.Pass(step);
            withoutAsk.Pass(step);
            foreach (var id in convoy.Transports.Append(convoy.Escort!.Value))
            {
                var a = c.State.Vessels.Single(v => v.Id == id);
                var b = withoutAsk.State.Vessels.Single(v => v.Id == id);
                Assert.Equal((b.Lying, b.To, b.Position, withoutAsk.ConvoyWaitingToDepart(b)),
                    (a.Lying, a.To, a.Position, c.ConvoyWaitingToDepart(a)));
            }
        }

        // Exact 7-day staleness boundary: day +7 fresh, day +8 stale.
        var freshLead = lead with { Observed = c.Date.AddDays(-7), To = c.State.Vessels.Single(v => v.Id == convoy.Transports[0]).To };
        var staleLead = lead with { Observed = c.Date.AddDays(-8), To = freshLead.To };
        Assert.False(c.SilverLeadStale(freshLead));
        Assert.True(c.SilverLeadStale(staleLead));
    }

    [Fact]
    public void Issue223_C4_1715_Florida_wreck_decay_expiry_and_independent_ordinary_convoy()
    {
        var (c, _, _) = StageConvoy(1715, ["havana", "havana", "havana"]);
        Jump(c, new DateOnly(1715, 7, 23));
        c.Pass(1);
        Jump(c, new DateOnly(1715, 7, 30));
        Assert.Null(c.State.FleetWreck);
        c.Pass(1); // 31 July 1715
        var wreck = Assert.IsType<TreasureHunt>(c.State.FleetWreck);
        Assert.Equal(12000, c.TreasureValue(wreck));

        // Full bullion retrieval on a copy at day +30 (12,000 -> 11,000): bearings, soundings, wrong-station rejection,
        // matching-station dive crediting 11,000 into Company.Chest, Solved persisted across reload, repeat dive blocked.
        var salvage = Career.Load(GameData.Rules, c.Save(), "fleet-wreck-salvage");
        Jump(salvage, new DateOnly(1715, 7, 31).AddDays(30));
        var sWreck = salvage.State.FleetWreck!;
        Assert.Equal(11000, salvage.TreasureValue(sWreck));
        salvage.World.Weather!.Restore(new WeatherState(0, 10000, null));
        salvage.State.Vessels.Clear();
        salvage.Player.Fit(crew: salvage.Flagship.MinCrew + 6);
        salvage.Stand(salvage.Rules.Chart.Aim(sWreck.Mark), 0);
        Assert.Null(salvage.WreckWindow(sWreck));
        Assert.True(salvage.TakeWreckBearings(sWreck).Done);
        foreach (var site in Enum.GetValues<DiveSite>()) Assert.True(salvage.SoundWreck(sWreck, site).Done);
        var clue = salvage.WreckClue(sWreck);
        var soundings = salvage.SalvageSites(sWreck).ToArray();
        var right = soundings.Single(s => (s.Bearing == clue.First || s.Bearing == clue.Last) && s.Fathoms == clue.Fathoms && s.Bottom == clue.Trace).Site;
        var wrong = soundings.First(s => s.Site != right).Site;
        var chestBefore = salvage.Company.Chest;
        var miss = salvage.DiveWreck(sWreck, wrong);
        Assert.False(miss.Done);
        Assert.Contains("stones and weed", miss.Text);
        Assert.Equal(chestBefore, salvage.Company.Chest);
        Assert.False(sWreck.Solved);
        var hit = salvage.DiveWreck(sWreck, right);
        Assert.True(hit.Done, hit.Text);
        Assert.True(sWreck.Solved);
        Assert.Equal(11000, salvage.Company.Chest - chestBefore);
        Assert.False(salvage.DiveWreck(sWreck, right).Done);
        var reloadedSalvage = Career.Load(GameData.Rules, salvage.Save(), "fleet-wreck-salvaged");
        Assert.True(reloadedSalvage.State.FleetWreck!.Solved);
        Assert.Equal(11000, reloadedSalvage.TreasureValue(reloadedSalvage.State.FleetWreck));

        // Non-divisible opening value verifies floor(opening / 12) decay per 30 days and day-360 expiry + salvage block.
        c.State.FleetSilverAvailable = 6005;
        Assert.Equal(6005, c.TreasureValue(wreck));
        Jump(c, new DateOnly(1715, 7, 31).AddDays(29));
        Assert.Equal(6005, c.TreasureValue(wreck));
        Jump(c, new DateOnly(1715, 7, 31).AddDays(30));
        Assert.Equal(6005 - 500, c.TreasureValue(wreck)); // floor(6005 / 12) = 500
        Jump(c, new DateOnly(1715, 7, 31).AddDays(359));
        Assert.Equal(6005 - 11 * 500, c.TreasureValue(wreck));
        Jump(c, new DateOnly(1715, 7, 31).AddDays(360));
        Assert.Equal(0, c.TreasureValue(wreck));
        Assert.DoesNotContain(wreck, c.TreasureCourses);
        c.Stand(c.Rules.Chart.Aim(wreck.Mark), 0);
        Assert.Contains("cleared the bank", c.WreckWindow(wreck)!);

        // Ordinary April 1716 convoy assembles independently even while 1715 wreck is still open!
        var (yr1716, _, _) = StageConvoy(1715, ["havana", "havana", "havana"]);
        Jump(yr1716, new DateOnly(1715, 7, 30));
        yr1716.Pass(1);
        Assert.NotNull(yr1716.State.FleetWreck);
        var spanish = yr1716.State.Vessels.Where(v => v.Nation == Nation.Spain).ToArray();
        var ready = spanish.Where(v => v.Trade == Trade.Merchant).Take(2)
            .Append(spanish.First(v => v.Trade == Trade.Warship)).ToArray();
        foreach (var v in ready)
        {
            v.Lying = true;
            v.From = v.To = "santiago";
            v.Position = yr1716.Rules.Chart.Places["santiago"];
            v.Way = [];
            v.Dispatch = null;
            v.SailsOn = 0;
        }
        Jump(yr1716, new DateOnly(1716, 3, 31));
        yr1716.Pass(1);
        Assert.NotNull(yr1716.State.SilverConvoy);
        Assert.Equal(1716, yr1716.State.SilverConvoy!.Year);
    }

    // -----------------------------------------------------------------------
    // ISSUE #224 — Storms and Port Royal earthquake trade reshaping
    // -----------------------------------------------------------------------

    [Fact]
    public void Issue224_C1_Port_Royal_earthquake_ratios_and_single_application_across_reload()
    {
        var c = NewAtSea(7);
        Jump(c, new DateOnly(1692, 6, 6));
        var pr = c.State.Ports["portRoyal"];
        pr.Population = 10000;
        pr.Garrison = 200;
        pr.Fort = 80;
        pr.Wealth = 5000;
        pr.Purse = 4000;
        pr.Men = 50;
        foreach (var g in Career.Goods) pr.Stores[g] = 100;

        c.Pass(1); // 7 June 1692
        Assert.Equal(4600, pr.Population);
        Assert.Equal(100, pr.Garrison);
        Assert.Equal(40, pr.Fort);
        Assert.InRange(pr.Wealth, 1790, 1850); // 36% = 1800 + 1-day TendTowns drift
        Assert.InRange(pr.Purse, 1580, 1640);  // 40% = 1600 + 1-day drift
        Assert.InRange(pr.Men, 19.5, 22);      // 40% = 20 + 1-day drift
        Assert.InRange(pr.Stores[Good.Provisions], 5, 13); // 10% = 10 ± 1-day prod/use
        Assert.InRange(pr.Stores[Good.Sugar], 24, 33);     // 28% = 28 ± 1-day prod/use
        Assert.InRange(pr.Stores[Good.Cocoa], 24, 33);     // 28% = 28 ± 1-day prod/use
        Assert.NotNull(c.State.EarthquakeWreck);

        // Reload and pass additional days: earthquake must NOT re-apply!
        var reloaded = Career.Load(GameData.Rules, c.Save(), "post-quake");
        Assert.NotNull(reloaded.State.EarthquakeWreck);
        var popAfter = reloaded.State.Ports["portRoyal"].Population;
        var fortAfter = reloaded.State.Ports["portRoyal"].Fort;
        reloaded.Pass(3);
        Assert.Equal(popAfter, reloaded.State.Ports["portRoyal"].Population);
        Assert.Equal(fortAfter, reloaded.State.Ports["portRoyal"].Fort);
    }

    [Fact]
    public void Issue224_C2_Distant_storm_damage_cuts_fort_floor_35_day_protection_and_seasonal_rate()
    {
        // Negative control: HarmAt <= 0.6 causes ZERO storm damage when outside hurricane season
        // (placed west of Baracoa so easterly trade winds carry it away and HarmAt stays <= 0.6).
        var mild = NewAtSea(7);
        var mPort = mild.State.Ports["baracoa"];
        mPort.Fort = 12;
        mPort.StormUntil = 0;
        var mildCentre = mild.Rules.Chart.Places["baracoa"] + new Vec2(-550, 0);
        mild.Step(new Command.Brew(mildCentre, 900, 10000));
        var harm = mild.World.Weather!.HarmAt(mild.Rules.Chart.Places["baracoa"]);
        Assert.InRange(harm, 0.01, 0.6);
        mild.Pass(1);
        Assert.True(mild.World.Weather.HarmAt(mild.Rules.Chart.Places["baracoa"]) <= 0.6);
        Assert.Equal(12, mPort.Fort);
        Assert.Equal(0, mPort.StormUntil);

        var c = NewAtSea(7);
        var key = "baracoa";
        var port = c.State.Ports[key];
        port.Fort = 12;
        port.Wealth = 1000;
        port.Stores[Good.Provisions] = 100;
        c.Step(new Command.Brew(c.Rules.Chart.Aim(key), 900, 10000));
        c.Pass(1);
        Assert.Equal(8, port.Fort);
        Assert.InRange(port.Stores[Good.Provisions], 48, 56); // 52% remaining (48% cut)
        Assert.InRange(port.Wealth, 870, 895);                // 88% remaining (12% cut)
        Assert.InRange(port.StormUntil - c.Day, 34.5, 35.5);

        // Negative control: overlapping storm inside the 35-day protection causes ZERO additional cut.
        var fortAfterFirst = port.Fort;
        c.Step(new Command.Brew(c.Rules.Chart.Aim(key), 900, 10000));
        c.Pass(5);
        Assert.Equal(fortAfterFirst, port.Fort);

        // After 35 days expire, another storm hits and floors fort at 0 (never negative).
        port.Fort = 2;
        c.Pass(31);
        c.Step(new Command.Brew(c.Rules.Chart.Aim(key), 900, 10000));
        c.Pass(1);
        Assert.Equal(0, port.Fort);

        // Hurricane season spans June–November and background storm hits occur more often in-season than off-season.
        Assert.Equal([6, 7, 8, 9, 10, 11], Enumerable.Range(1, 12).Where(m => Passage.HurricaneSeason(new DateOnly(1690, m, 1))));
        var inSeason = 0;
        var offSeason = 0;
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var sIn = NewAtSea(seed);
            Jump(sIn, new DateOnly(1690, 8, 1));
            sIn.World.Weather!.Restore(new WeatherState(0, 10000, null));
            for (var d = 0; d < 30; d++)
            {
                var before = sIn.State.Ports.Values.Count(p => p.StormUntil > sIn.Day);
                sIn.Pass(1);
                inSeason += Math.Max(0, sIn.State.Ports.Values.Count(p => p.StormUntil > sIn.Day) - before);
            }

            var sOff = NewAtSea(seed);
            Jump(sOff, new DateOnly(1691, 2, 1));
            sOff.World.Weather!.Restore(new WeatherState(0, 10000, null));
            for (var d = 0; d < 30; d++)
            {
                var before = sOff.State.Ports.Values.Count(p => p.StormUntil > sOff.Day);
                sOff.Pass(1);
                offSeason += Math.Max(0, sOff.State.Ports.Values.Count(p => p.StormUntil > sOff.Day) - before);
            }
        }
        Assert.True(inSeason > offSeason, $"Expected hurricane-season storm hits ({inSeason}) > off-season ({offSeason}).");
    }

    [Fact]
    public void Issue224_C3_Port_Royal_earthquake_relief_10_tons_reward_and_all_negative_controls()
    {
        var c = NewAtSea(7);
        Assert.True(NationTests.Call(c, "portRoyal").Done);
        Jump(c, new DateOnly(1692, 6, 6));
        c.Company.Cargo[Good.Provisions] = 15;
        // Negative control 1: before 7 June 1692 cannot deliver.
        Assert.False(c.BringEarthquakeRelief().Done);

        c.Pass(1); // 7 June 1692
        var ruler = c.RulerOf("portRoyal");
        c.State.Standing[ruler] = 0;

        // Negative control 2: 9 tons rejected.
        c.Company.Cargo[Good.Provisions] = 9;
        Assert.False(c.BringEarthquakeRelief().Done);

        // Negative control 3: wrong port rejected without charging provisions or paying.
        var wrongPort = Career.Load(GameData.Rules, c.Save(), "quake-wrong-port");
        Assert.True(wrongPort.LeavePort().Done);
        Assert.True(NationTests.Call(wrongPort, "havana").Done);
        wrongPort.Company.Cargo[Good.Provisions] = 15;
        Assert.False(wrongPort.BringEarthquakeRelief().Done);
        Assert.Equal(15, wrongPort.Company.Cargo[Good.Provisions]);

        // Positive boundary: day 179 (3 Dec 1692, PortRoyalReliefDeadline) is inclusive.
        var lastDay = Career.Load(GameData.Rules, c.Save(), "quake-last-day");
        lastDay.Company.Cargo[Good.Provisions] = 12;
        Jump(lastDay, new DateOnly(1692, 6, 7).AddDays(179));
        Assert.Equal(lastDay.PortRoyalReliefDeadline, lastDay.Date);
        Assert.True(lastDay.BringEarthquakeRelief().Done);

        // Negative control 4: day 180 (expired window) rejected.
        var expired = Career.Load(GameData.Rules, c.Save(), "quake-expired");
        expired.Company.Cargo[Good.Provisions] = 15;
        Jump(expired, new DateOnly(1692, 6, 7).AddDays(180));
        Assert.False(expired.BringEarthquakeRelief().Done);

        // Positive: 10 tons inside window pays 400 pesos + 8 favour once; repeat fails before and after reload.
        c.Company.Cargo[Good.Provisions] = 12;
        var fortuneBefore = c.Company.Fortune;
        Assert.True(c.BringEarthquakeRelief().Done);
        Assert.Equal(2, c.Company.Cargo[Good.Provisions]);
        Assert.Equal(fortuneBefore + 400, c.Company.Fortune, 6);
        Assert.Equal(8, c.State.Standing[ruler], 6);
        Assert.False(c.BringEarthquakeRelief().Done);

        var reloaded = Career.Load(GameData.Rules, c.Save(), "quake-relief-done");
        reloaded.Company.Cargo[Good.Provisions] = 20;
        Assert.False(reloaded.BringEarthquakeRelief().Done);
    }

    [Fact]
    public void Issue224_C4_Port_Royal_shipping_delays_timers_trade_weight_recovery_and_dated_intelligence()
    {
        var c = NewAtSea(7);
        // Captures pre-quake dated report on 6 June 1692 while sailing away from Port Royal (EnterPort spends 3 VisitDays).
        Jump(c, new DateOnly(1692, 6, 3));
        Assert.True(NationTests.Call(c, "portRoyal").Done);
        Assert.Equal(new DateOnly(1692, 6, 6), c.Date);
        Assert.True(c.LeavePort().Done);
        c.Stand(c.Rules.Chart.Aim("havana"), 0);
        Assert.Equal(1.0, c.PortTradeWeight("portRoyal"), 6);

        var idleMerchant = c.State.Vessels.First(v => v.Trade == Trade.Merchant);
        idleMerchant.From = idleMerchant.To = "portRoyal";
        idleMerchant.Position = c.Rules.Chart.Places["portRoyal"];
        idleMerchant.Way = [];
        idleMerchant.Lying = true;
        idleMerchant.Dispatch = null;
        idleMerchant.Passenger = null;
        idleMerchant.SailsOn = c.Day + 1;

        c.Pass(1); // 7 June 1692 out of sight of Port Royal
        var pr = c.State.Ports["portRoyal"];
        Assert.True(idleMerchant.SailsOn >= c.Day + 13.9);
        Assert.InRange(pr.StormUntil - c.Day, 44.5, 45.5);
        Assert.InRange(pr.RaidUntil[Good.Provisions] - c.Day, 89.5, 90.5);
        Assert.Equal(0.35, c.PortTradeWeight("portRoyal"), 6);
        Assert.Equal(1.0, c.PortTradeWeight("havana"), 6);

        // Snapshot right on 7 June 1692 (before the 3-day Havana visit) to verify exact 14-day merchant delay,
        // 45-day storm timer, and 90-day food disruption boundaries cleanly.
        var delayCheck = Career.Load(GameData.Rules, c.Save(), "quake-delay");
        var timerCheck = Career.Load(GameData.Rules, c.Save(), "quake-timers");

        // Before dated intelligence arrives, captain's chart still holds the 6 June pre-quake report (no storm/quake leak!).
        Assert.Null(c.ChartEventFor("portRoyal"));

        // Market observation clearly explains earthquake food disruption & rebuilding traffic (not raided shipping!).
        var quote = c.Ask("portRoyal", Good.Provisions);
        Assert.Contains("Storm damage", quote.Why);
        Assert.Contains("Earthquake food disruption", quote.Why);
        Assert.Contains("Harbour rebuilding", quote.Why);
        Assert.DoesNotContain("Raided shipping", quote.Why);

        // Once dated intelligence arrives from Port Royal, chart report communicates storm & earthquake incident.
        var messenger = PrepareArrival(c, "havana", Consignment.None,
            letter: new Report("portRoyal", "Kingston Packet", (int)c.Day, pr.Population, pr.Garrison, pr.Fort,
                (int)pr.Wealth, pr.Governor, pr.Tidings,
                Career.Goods.ToDictionary(g => g, g => (int)Math.Round(c.PriceAt("portRoyal", g, pr.Stores[g]))),
                Storm: true));
        c.Pass(0.5);
        Assert.True(NationTests.Call(c, "havana").Done);
        var notice = c.ChartEventFor("portRoyal");
        Assert.NotNull(notice);
        Assert.Equal(PortChartEventKind.OngoingCondition, notice!.Kind);
        Assert.True(notice.Storm);
        Assert.Contains("earthquake", notice.Incident!, StringComparison.OrdinalIgnoreCase);

        // Verify idle Port Royal merchant stays delayed through day 13 and departs on day 14.
        var delayedShip = delayCheck.State.Vessels.Single(v => v.Id == idleMerchant.Id);
        delayCheck.Pass(13);
        Assert.True(delayedShip.Lying);
        delayCheck.Pass(1.5);
        Assert.False(delayedShip.Lying);

        // Verify 45-day storm status (active at day 44, cleared at day 45) and 90-day food disruption (active at day 89, cleared at day 90).
        var tPort = timerCheck.State.Ports["portRoyal"];
        Jump(timerCheck, new DateOnly(1692, 6, 7).AddDays(44));
        Assert.Contains("Storm damage", timerCheck.Ask("portRoyal", Good.Provisions).Why);
        Assert.Contains("Earthquake food disruption", timerCheck.Ask("portRoyal", Good.Provisions).Why);
        Jump(timerCheck, new DateOnly(1692, 6, 7).AddDays(45));
        tPort.StormUntil = Math.Min(tPort.StormUntil, timerCheck.Day); // isolate from any fresh random storm
        Assert.DoesNotContain("Storm damage", timerCheck.Ask("portRoyal", Good.Provisions).Why);
        Assert.Contains("Earthquake food disruption", timerCheck.Ask("portRoyal", Good.Provisions).Why);
        Jump(timerCheck, new DateOnly(1692, 6, 7).AddDays(89));
        Assert.Contains("Earthquake food disruption", timerCheck.Ask("portRoyal", Good.Provisions).Why);
        Jump(timerCheck, new DateOnly(1692, 6, 7).AddDays(90));
        timerCheck.Pass(1);
        Assert.DoesNotContain("Earthquake food disruption", timerCheck.Ask("portRoyal", Good.Provisions).Why);
        Assert.DoesNotContain("Raided shipping", timerCheck.Ask("portRoyal", Good.Provisions).Why);

        // Verify trade weight recovery from 0.35 to 1.0 over 720 days.
        Jump(c, new DateOnly(1692, 6, 7).AddDays(360));
        Assert.Equal(0.675, c.PortTradeWeight("portRoyal"), 6);
        Jump(c, new DateOnly(1692, 6, 7).AddDays(720));
        Assert.Equal(1.0, c.PortTradeWeight("portRoyal"), 6);
    }

    [Fact]
    public void Issue224_C4_Plunder_outlasting_the_quake_by_hours_remains_a_raid_after_reload()
    {
        var c = NewAtSea();
        var quake = new DateOnly(1692, 6, 7);
        Jump(c, quake.AddDays(-1));
        c.Pass(0.20);
        c.Pass(1);
        var town = c.State.Ports["portRoyal"];
        var quakeExpiry = town.RaidUntil[Good.Provisions];

        // Plunder on day 65.50 expires on day 90.50, just after the quake expires on day 90.20.
        Jump(c, quake.AddDays(65));
        c.Pass(0.50);
        var harbour = GameData.Chart.Map.Harbours["portRoyal"];
        c.Player.MoveTo(harbour.Anchorage(), harbour.Seaward, 0);
        town.Fort = 0;
        town.Garrison = 5;
        Assert.True(c.BeginAssault("portRoyal").Done);
        foreach (var prefix in new[] { "walls-", "treasury-" })
            c.Choose(c.Scene!.Now!.Choices.Last(choice => choice.Key.StartsWith(prefix, StringComparison.Ordinal)).Key);
        c.Choose("land");
        c.Choose(c.Scene!.Now!.Choices.Where(choice => choice.Chance.HasValue).MaxBy(choice => choice.Chance)!.Key);
        Assert.Equal("Set terms", c.Scene!.Now!.Heading);
        c.Choose("plunder");
        Assert.Equal(quakeExpiry + 0.30, town.RaidUntil[Good.Provisions], 6);

        var restored = Career.Load(GameData.Rules, c.Save(), "plunder-after-quake");
        Assert.Equal(quakeExpiry, restored.State.EarthquakeFoodUntil);
        Jump(restored, quake.AddDays(90));
        restored.Pass(0.30);
        var why = restored.Ask("portRoyal", Good.Provisions).Why;
        Assert.Contains("Raided shipping", why);
        Assert.DoesNotContain("Earthquake food disruption", why);
        restored.Pass(0.20);
        var cleared = restored.Ask("portRoyal", Good.Provisions).Why;
        Assert.DoesNotContain("Raided shipping", cleared);
        Assert.DoesNotContain("Earthquake food disruption", cleared);
    }

    [Fact]
    public void Issue224_C4_Fractional_day_90_earthquake_food_disruption_is_not_mislabelled_as_raid()
    {
        // Regression test: when 7 June 1692 is crossed at a fractional Day (e.g. +0.20), RaidUntil[Provisions]
        // lands at quakeDay + 90.20 (on 5 Sep 1692 = Earthquake.AddDays(90)). Before the fix, Day 90 morning
        // fell through IsEarthquakeFoodDisruption and falsely reported "Raided shipping".
        var c = NewAtSea(7);
        Jump(c, new DateOnly(1692, 6, 6));
        c.Pass(0.20); // fractional day before midnight
        c.Pass(1.00); // crosses into 7 June 1692 at fractional Day = quakeDay + 0.20
        Assert.Equal(new DateOnly(1692, 6, 7), c.Date);
        var pr = c.State.Ports["portRoyal"];
        var quakeDay = new DateOnly(1692, 6, 7).DayNumber - Career.OpeningDate(1690).DayNumber;
        Assert.InRange(pr.RaidUntil[Good.Provisions] - quakeDay, 90.15, 90.25);

        // A pre-change save has only the shared market timer. It still opens without replaying damage.
        var legacy = System.Text.Json.Nodes.JsonNode.Parse(c.Save())!;
        Assert.True(legacy["career"]!.AsObject().Remove("earthquakeFoodUntil"));
        var loaded = Career.Load(GameData.Rules, legacy.ToJsonString(), "legacy-quake");
        Assert.Equal(pr.Population, loaded.State.Ports["portRoyal"].Population);
        Assert.Contains("Earthquake food disruption", loaded.Ask("portRoyal", Good.Provisions).Why);

        // Advance to 5 September 1692 morning (quakeDay + 90.05 < RaidUntil): must STILL say Earthquake food disruption!
        c.Pass(89.85);
        Assert.Equal(new DateOnly(1692, 9, 5), c.Date);
        Assert.True(pr.RaidUntil[Good.Provisions] > c.Day);
        var day90Morning = c.Ask("portRoyal", Good.Provisions).Why;
        Assert.Contains("Earthquake food disruption", day90Morning);
        Assert.DoesNotContain("Raided shipping", day90Morning);
        var reloaded = Career.Load(GameData.Rules, c.Save(), "day90-quake");
        Assert.Equal(day90Morning, reloaded.Ask("portRoyal", Good.Provisions).Why);

        // Negative control 1: a genuine raid extending RaidUntil past quakeDay + 91 reports "Raided shipping".
        var raided = Career.Load(GameData.Rules, c.Save(), "day90-real-raid");
        raided.State.Ports["portRoyal"].RaidUntil[Good.Provisions] = raided.Day + 25;
        var raidedWhy = raided.Ask("portRoyal", Good.Provisions).Why;
        Assert.Contains("Raided shipping", raidedWhy);
        Assert.DoesNotContain("Earthquake food disruption", raidedWhy);

        // Negative control 2: raided Sugar on Day 90 still reports "Raided shipping", and after 90.20 elapses Provisions clears.
        pr.RaidUntil[Good.Sugar] = c.Day + 10;
        Assert.Contains("Raided shipping", c.Ask("portRoyal", Good.Sugar).Why);
        c.Pass(0.25);
        var cleared = c.Ask("portRoyal", Good.Provisions).Why;
        Assert.DoesNotContain("Earthquake food disruption", cleared);
        Assert.DoesNotContain("Raided shipping", cleared);
    }
}
