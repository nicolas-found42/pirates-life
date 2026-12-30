using OnTheAccount.Sim;

internal static partial class Probe
{
    private static void RefugeChase()
    {
        for (ulong seed = 1; seed < 40; seed++)
        {
            var c = Start(seed);
            Require(c.OpenAccount());
            Require(c.Pursue(Subscriber.Insurer, "witness"));
            Require(Call(c, "portRoyal"));
            var beforeFailureClosed = !c.Pursue(Subscriber.Insurer, "whereabouts").Done;
            Require(c.Pursue(Subscriber.Insurer, "receipt"));
            Require(c.Pursue(Subscriber.Insurer, "confront"));
            var fight = c.Scene as FaceOff ?? throw new InvalidOperationException("The insurer's face-off did not open.");
            while (fight.Won < 2 && fight.Lost < 2) c.Choose("bluff");
            if (fight.Won == 2) continue;
            c = Reload(c);
            var freeBranch = Reload(c);
            var freePurse = freeBranch.Purse;
            var freeStops = new HashSet<string> { freeBranch.AccountDestination(Subscriber.Insurer)! };
            for (var move = 0; move < 2; move++)
            {
                freeBranch.Pass(15);
                var nextStop = freeBranch.AccountDestination(Subscriber.Insurer)!;
                if (!freeBranch.AccountLead(Subscriber.Insurer).Contains(freeBranch.PlaceName(nextStop)))
                    throw new InvalidOperationException("Free dossier lead did not track the 15-day refuge move.");
                freeStops.Add(nextStop);
            }
            var purse = c.Purse;
            var where = c.AccountDestination(Subscriber.Insurer)!;
            var purchased = c.Pursue(Subscriber.Insurer, "whereabouts");
            Require(purchased);
            Check("QST-004.trade.itinerary_price", purse - c.Purse, 1000,
                "Nominal prices of different offers. The PC relative lead and a live purchased itinerary after losing the insurer's face-off.", 120, 1e-8, "gold or pesos");
            Invariant("QST-004.trade.itinerary_once",
                purchased.Text.Contains(c.PlaceName(where)) && !c.Pursue(Subscriber.Insurer, "whereabouts").Done, true,
                "Actual itinerary purchase names the active destination and cannot be bought twice.");
            var stops = new HashSet<string> { where };
            for (var move = 0; move < 2; move++)
            {
                c.Pass(15);
                stops.Add(c.AccountDestination(Subscriber.Insurer)!);
            }
            Invariant("QST-003.trade.rotating_refuges", stops.Count, 3,
                "Live refuge route after a missed confrontation, at zero, fifteen and thirty additional days.");
            var reloadedPaid = Reload(c);
            Invariant("COM-102.trade.paid_itinerary_vs_free_lead", new
            {
                beforeFailureClosed,
                freeStops = freeStops.Count,
                freePurseUnchanged = Math.Abs(freeBranch.Purse - freePurse) < 1e-8,
                paidCost = purse - c.Purse,
                logged = reloadedPaid.Log.Any(entry => entry.Text == purchased.Text),
                itineraryInDossier = reloadedPaid.AccountLead(Subscriber.Insurer).Contains("15 days", StringComparison.Ordinal),
                repeatClosedAfterReload = !reloadedPaid.Pursue(Subscriber.Insurer, "whereabouts").Done
            }, new
            {
                beforeFailureClosed = true,
                freeStops = 3,
                freePurseUnchanged = true,
                paidCost = 120d,
                logged = true,
                itineraryInDossier = true,
                repeatClosedAfterReload = true
            }, "Compare the Good Intent dossier before and after Pellow's first escape: no paid lead before escape, free 15-day refuge rotation without spending, and a once-only 120-peso written itinerary persisted across reload.");
            return;
        }
        throw new InvalidOperationException("No fixture seed produced a lost first confrontation.");
    }

    private static void OfficerFollowThrough()
    {
        var c = Start();
        c.Company.Fortune = 8000;
        var (id, profile) = c.Rules.Data.Officers.Roster.Single(pair => pair.Value.Job == Job.Navigator && !pair.Value.Passenger);
        Require(Call(c, profile.HireAt));
        var candidate = c.Candidates.Single(o => o.Id == id);
        var before = c.Purse;
        Require(c.RecruitOfficer(candidate));
        var officer = c.Aboard(Job.Navigator) ?? throw new InvalidOperationException("Navigator did not board.");
        Invariant("COM-053.trade.hired_ashore", Math.Abs(before - c.Purse - profile.Fee) < 1e-8
            && !c.RecruitOfficer(candidate).Done && Reload(c).Aboard(Job.Navigator)?.Id == id, true,
            "Named tavern candidate is paid once and joins the reloaded roster.");
        officer.Skill = 1;
        var prize = Attach(c);
        var sailing = c.SailingFactor;
        Require(c.Assign(prize, officer));
        var away = c.SailingFactor;
        Require(c.Assign(prize, null));
        Invariant("COM-059.trade.navigator_assignment", new[] { Math.Round(sailing / away, 6), Math.Round(c.SailingFactor / away, 6) },
            new[] { 1.035, 1.035 }, "Skill-one navigator's live flagship factor before assignment, during command and after recall.");
        Require(c.ChooseOfficer(officer, "promise"));
        Require(Call(c, profile.AskAt));
        Require(c.ChooseOfficer(officer, "ask"));
        c = Reload(c);
        officer = c.Aboard(Job.Navigator)!;
        var skill = officer.Skill;
        var loyalty = officer.Loyalty;
        if (profile.SettleAt is { } destination)
        {
            Require(Call(c, destination));
            if (profile.Good is { } good) c.Company.Cargo[good] = profile.Tons;
            Require(c.ChooseOfficer(officer, "settle"));
        }
        else
        {
            Require(c.Assign(c.State.Prizes.Single(), officer));
        }
        Invariant("COM-057.trade.promise_settlement", new
        {
            fulfilled = officer.Quest == OfficerQuest.Fulfilled,
            skill = officer.Skill - skill,
            loyalty = officer.Loyalty - loyalty,
            repeatRejected = !c.ChooseOfficer(officer, "settle").Done
        }, new { fulfilled = true, skill = 1, loyalty = 25, repeatRejected = true },
            "Navigator promise progresses through actual officer choices and survives a saved stop before settlement.");

        c = Start();
        officer = Hire(c, Job.MasterGunner);
        officer.Loyalty = 10;
        c.Company.Chest = 1000;
        Require(c.LeavePort());
        c.Pass(2);
        var warning = c.HasOfficerWarning(officer);
        c = Reload(c);
        officer = c.Aboard(Job.MasterGunner)!;
        c.Pass(officer.WarnedUntil - c.Day + 2);
        var stillAboard = c.Aboard(Job.MasterGunner) is not null;
        Require(Call(c, "tortuga"));
        Invariant("COM-056.trade.gunner_departure", new
        {
            warning,
            stillAboard,
            departed = c.State.DepartedOfficers.Contains(officer.Id),
            chest = c.Company.Chest
        }, new { warning = true, stillAboard = true, departed = true, chest = 820 },
            "An expired low-loyalty master gunner warning survives reload and the crew member leaves ashore with 18% of the chest.");
    }

    private static void TavernSightings()
    {
        var c = Start();
        foreach (var vessel in c.State.Vessels) vessel.Lying = true;
        var harbour = c.State.InPort!;
        const string destination = "baracoa";
        var here = c.Rules.Chart.Aim(harbour);
        Vessel Place(Trade trade, double distance)
        {
            var vessel = c.State.Vessels.First(v => v.Trade == trade && v.Lying);
            vessel.From = harbour;
            vessel.To = destination;
            vessel.Position = here + new Vec2(distance, 0);
            vessel.Way = [here, c.Rules.Chart.Aim(destination)];
            vessel.Cargo.Clear();
            vessel.Dispatch = null;
            vessel.Lying = false;
            return vessel;
        }

        var merchant = Place(Trade.Merchant, 80);
        merchant.Cargo[Good.Luxuries] = 12;
        var merchantGold = merchant.Gold;
        var transport = Place(Trade.Warship, 150);
        transport.Dispatch = new Dispatch(destination, Consignment.Soldiers, null);
        var pirate = Place(Trade.Pirate, 175);
        pirate.Gold = 260;
        var specialist = Place(Trade.Merchant, 140);
        specialist.Passenger = c.Rules.Data.Officers.Roster.First(pair => pair.Value.Passenger).Key;
        var count = c.State.Vessels.Count;
        var first = c.BarmaidLeads();
        Invariant("COM-089.trade.simultaneous_sightings", first.Select(lead => lead.Kind.ToString()).ToArray(),
            new[] { "Cargo", "Transport", "Pirate", "Specialist" }, "Actual local lead selection from four eligible ships just outside a major haven.");
        var goods = first.Single(lead => lead.Kind == BarmaidLeadKind.Cargo);
        Invariant("COM-090.trade.cargo_sighting", goods.VesselId == merchant.Id && goods.Quantity == 12 && merchant.Gold == merchantGold,
            true, "Barmaid reads and describes actual cargo and leaves target gold unchanged.");
        var passenger = first.Single(lead => lead.Kind == BarmaidLeadKind.Specialist);
        var passengerMatches = passenger.Passenger == specialist.Passenger;
        specialist.Passenger = null;
        Invariant("COM-091.trade.passenger_sighting", passengerMatches && !c.IsBarmaidLeadCurrent(passenger), true,
            "Barmaid reports an actual passenger and the lead expires if they leave the vessel.");
        var pirateLead = first.Single(lead => lead.Kind == BarmaidLeadKind.Pirate);
        Invariant("COM-092.trade.existing_pirate_sighting", pirateLead.VesselId == pirate.Id && c.State.Vessels.Count == count, true,
            "Barmaid selects the existing pirate without spawning another ship.");
        merchant.Cargo[Good.Luxuries] = 11;
        var cargoExpired = !c.IsBarmaidLeadCurrent(goods);
        c.World.Skip(30);
        var dayThirty = c.IsBarmaidLeadCurrent(pirateLead);
        c.World.Skip(1);
        Invariant("COM-096.trade.sighting_expiry", new { cargoExpired, dayThirty, dayThirtyOne = c.IsBarmaidLeadCurrent(pirateLead) },
            new { cargoExpired = true, dayThirty = true, dayThirtyOne = false },
            "Live freshness logic with explicit reduced cargo and calendar ages of exactly 30 and 31 days. Calendar changes without moving the vessel fixture.");
    }
}
