using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

/// <summary>Comprehensive audit verification for Quest/Story/Relationships/Equipment issues #179–#187 (all 43 criteria + negative controls).</summary>
public sealed class QuestAudit179To187Tests
{
    private static Career Reload(Career career, string label = "audit") =>
        Career.Load(career.Rules, career.Save(), label);

    private static PartnerProfile PartnerOf(Career career, string id) =>
        career.Rules.Data.Partners.Single(p => p.Id == id);

    private static void StageSubscriber(Career career, Subscriber id, SubscriberVerdict verdict, bool safeguard = false)
    {
        var hunt = career.State.Account.Hunts[id];
        hunt.Witness = true;
        hunt.WitnessSafeguarded = safeguard && id is Subscriber.Insurer or Subscriber.Banker;
        hunt.Attempts = 1;
        hunt.Repetitions = 1;
        hunt.LastMove = FaceOffApproach.Bargain;
        hunt.Verdict = verdict;
    }

    private static Career AdvancePartnerToCourtship(Career career, string partnerId)
    {
        var contact = PartnerOf(career, partnerId);
        career.Company.Fortune += 8000;
        Assert.True(NationTests.Call(career, contact.Port).Done);
        career.State.Ports[contact.Port].Visits = Math.Max(2, career.State.Ports[contact.Port].Visits);
        Assert.True(career.ChoosePartner(contact, "meet").Done);
        Assert.True(career.ChoosePartner(contact, contact.Preference == Confidence.Kept ? "private" : "public").Done);
        Assert.True(career.ChoosePartner(contact, "gift").Done);
        Assert.True(NationTests.Call(career, contact.Correspondent).Done);
        career.Company.Cargo[contact.FavourGood] = contact.FavourTons;
        Assert.True(career.ChoosePartner(contact, "favour").Done);
        Assert.True(NationTests.Call(career, contact.Port).Done);
        if (career.PartnerChoices(contact).Any(c => c.Key == "invitation" && c.Closed is null))
            Assert.True(career.ChoosePartner(contact, "invitation").Done);
        Assert.True(career.ChoosePartner(contact, "court").Done);
        return career;
    }

    private static Career AdvancePartnerToCrisis(Career career, string partnerId)
    {
        AdvancePartnerToCourtship(career, partnerId);
        var contact = PartnerOf(career, partnerId);
        Assert.True(NationTests.Call(career, contact.Correspondent).Done);
        Assert.True(career.ChoosePartner(contact, "write").Done);
        var record = career.PartnerRecord(contact)!;
        career.Pass(Math.Ceiling(record.LetterDue - career.Day));
        Assert.True(career.ChoosePartner(contact, "read").Done);
        Assert.True(NationTests.Call(career, contact.Port).Done);
        career.Pass(7);
        Assert.Equal(Relationship.Crisis, career.PartnerStatus(contact));
        return career;
    }

    private static (FugitiveWitness Trust, FugitiveExit First, FugitiveExit Second) Corroborate(Career career, Fugitive warrant)
    {
        var group = career.FugitiveClues(warrant).GroupBy(c => c.Place).Single(g => g.Count() >= 2);
        var exits = Enum.GetValues<FugitiveExit>().Where(exit =>
            group.Any(c => c.Testimony.Contains(Career.ExitName(exit), StringComparison.OrdinalIgnoreCase))).ToArray();
        Assert.Equal(2, exits.Length);
        return (group.First().Witness, exits[0], exits[1]);
    }

    private static Settlement VisitSettlement(Career career, SettlementKind kind, Settlement? exclude = null)
    {
        if (!career.AtSea) Assert.True(career.LeavePort().Done);
        var site = career.Settlements.First(s => s.Kind == kind && s != exclude);
        career.Stand(career.Rules.Chart.Aim(site.Mark), 0);
        Assert.True(career.VisitSettlement(site).Done);
        return site;
    }

    private static Career ClaimHideout(ulong seed = 7)
    {
        var career = NationTests.Start(seed);
        career.Company.Fortune += 20_000;
        Assert.True(career.LeavePort().Done);
        var cove = Career.Coves[0];
        career.Stand(career.Rules.Chart.Aim(cove.Mark), 0);
        Assert.True(career.FoundHideout(cove).Done);
        return career;
    }

    private static Vessel StageRaidPatrol(Career career, int guns = 22)
    {
        career.State.Standing[Nation.Spain] = -100;
        var attacker = career.State.Vessels.First(v => v is { Trade: Trade.Warship, Nation: Nation.Spain, Ship: < 0, Prey: null });
        attacker.Position = career.Player.Position;
        attacker.Lying = false;
        attacker.Along = 0;
        attacker.Guns = guns;
        attacker.Crew = 60;
        attacker.Hull = 1;
        attacker.Sails = .25;
        attacker.Way = career.Rules.Chart.RouteFrom(attacker.Position, attacker.To);
        return attacker;
    }

    private static Ship BringNear(Career career, Vessel vessel, Vec2 at, Vec2 offset)
    {
        career.Player.MoveTo(at, 90, 5);
        if (vessel.Ship >= 0) career.World.Find(vessel.Ship)!.MoveTo(at + offset, 90, 5);
        else
        {
            vessel.Lying = false;
            vessel.Position = at + offset;
            vessel.Way = career.Rules.Chart.RouteFrom(vessel.Position, vessel.To);
            vessel.Along = 0;
        }
        career.State.UntilLooked = 0;
        career.Step();
        var hull = career.World.Find(vessel.Ship) ?? throw new InvalidOperationException("Vessel did not spawn.");
        hull.MoveTo(at + offset, 90, 5);
        return hull;
    }

    // ==================== ISSUE #179 (5 criteria) ====================

    [Fact]
    public void Criterion_179_1_Embarkation_optional_account_and_retirement_witness_and_dossier_distinction()
    {
        // Deferred voyage control: fresh captain never opens the Good Intent inquiry, sails & trades normally.
        var deferred = NationTests.Start(23);
        Assert.False(deferred.Investigating);
        Assert.Null(deferred.AccountDossierSummary);
        Assert.Empty(deferred.AccountWitnessOutcomes);
        Assert.Empty(deferred.AccountUnresolvedWitnessOutcomes);
        Assert.True(deferred.Buy(Good.Provisions, 1).Done);
        Assert.True(deferred.LeavePort().Done);
        deferred.Step();
        Assert.True(deferred.AtSea);
        Assert.True(NationTests.Call(deferred, "tortuga").Done);
        deferred.Company.Chest += 500;
        Assert.True(deferred.Retire().Done);
        var deferredLines = Reload(deferred).Epilogue!.Lines;
        Assert.DoesNotContain(deferredLines, l => l.Contains("Good Intent dossiers:", StringComparison.Ordinal));
        Assert.DoesNotContain(deferredLines, l => l.Contains("Mara Bell", StringComparison.Ordinal));

        // Opened inquiry with one safeguarded witness, one unresolved questioned witness, and mixed verdicts/unfinished dossiers.
        var opened = NationTests.Start(23);
        Assert.True(opened.OpenAccount().Done);
        Assert.False(opened.OpenAccount().Done); // negative control: cannot open twice
        Assert.Equal(5, opened.State.Account.Hunts.Count);
        Assert.True(NationTests.Call(opened, opened.AccountDestination(Subscriber.Insurer)!).Done);
        Assert.True(opened.Pursue(Subscriber.Insurer, "witness").Done);
        Assert.True(opened.Pursue(Subscriber.Insurer, "safeguard").Done);
        Assert.True(NationTests.Call(opened, opened.AccountDestination(Subscriber.Banker)!).Done);
        Assert.True(opened.Pursue(Subscriber.Banker, "witness").Done);
        // Leave Banker's lookout unsafeguarded; settle Pellow as exposed, leave remaining 4 unfinished.
        StageSubscriber(opened, Subscriber.Insurer, SubscriberVerdict.Expose, safeguard: true);
        opened.Company.Chest += 500;
        Assert.True(opened.Retire().Done);
        var loaded = Reload(opened);
        var lines = loaded.Epilogue!.Lines;
        Assert.Contains(lines, l => l.Contains("left the Good Intent’s account unfinished", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("Ambrose Pellow (exposed)", StringComparison.Ordinal)
            && l.Contains("Hendrika Vosmaer (unfinished)", StringComparison.Ordinal)
            && l.Contains("The unreadable signature (unfinished)", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("Mara Bell", StringComparison.Ordinal) && l.Contains("safe keeping", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("counting-house lookout", StringComparison.Ordinal) && l.Contains("without safe passage", StringComparison.Ordinal));
    }

    [Fact]
    public void Criterion_179_2_Pellow_free_refuge_lead_120_peso_itinerary_15_day_rotation_and_closed_second_failure()
    {
        for (ulong seed = 1; seed < 40; seed++)
        {
            var career = NationTests.Start(seed);
            career.Company.Fortune += 5000;
            Assert.True(career.OpenAccount().Done);
            Assert.True(career.Pursue(Subscriber.Insurer, "witness").Done);
            Assert.True(NationTests.Call(career, "portRoyal").Done);
            // Negative control: itinerary purchase is unavailable before the first failed confrontation.
            Assert.False(career.Pursue(Subscriber.Insurer, "whereabouts").Done);
            Assert.True(career.Pursue(Subscriber.Insurer, "receipt").Done);
            Assert.True(career.Pursue(Subscriber.Insurer, "confront").Done);
            var fight = Assert.IsType<FaceOff>(career.Scene);
            while (fight.Won < 2 && fight.Lost < 2) career.Choose("bluff");
            if (fight.Won == 2) continue;

            // Free refuge lead updates across 15-day rotation without paying.
            var freeCopy = Reload(career);
            var freePurse = freeCopy.Purse;
            var freeStops = new HashSet<string>();
            for (var step = 0; step < 3; step++)
            {
                var stop = freeCopy.AccountDestination(Subscriber.Insurer)!;
                Assert.Contains(freeCopy.PlaceName(stop), freeCopy.AccountLead(Subscriber.Insurer));
                freeStops.Add(stop);
                freeCopy.Pass(15);
            }
            Assert.Equal(3, freeStops.Count);
            Assert.Equal(freePurse, freeCopy.Purse);

            // Paid 120-peso written itinerary works once and rejects duplicate; insufficient funds negative control.
            var brokeCopy = Reload(career);
            brokeCopy.Company.Chest = 0;
            brokeCopy.Company.Fortune = 50;
            Assert.False(brokeCopy.Pursue(Subscriber.Insurer, "whereabouts").Done);

            var paidCopy = Reload(career);
            var before = paidCopy.Purse;
            Assert.True(paidCopy.Pursue(Subscriber.Insurer, "whereabouts").Done);
            Assert.Equal(before - 120, paidCopy.Purse);
            Assert.False(paidCopy.Pursue(Subscriber.Insurer, "whereabouts").Done);
            Assert.Contains("15 days", paidCopy.AccountLead(Subscriber.Insurer));

            // Fled Pellow itinerary must match actual Barbados/Antigua rotation (never listing Port Royal).
            var fledCopy = Reload(career);
            StageSubscriber(fledCopy, Subscriber.Silver, SubscriberVerdict.Expose);
            StageSubscriber(fledCopy, Subscriber.Paymaster, SubscriberVerdict.Expose);
            fledCopy.State.Account.Fled = Subscriber.Insurer;
            Assert.True(fledCopy.Pursue(Subscriber.Insurer, "whereabouts").Done);
            var fledVisited = new HashSet<string>();
            for (var step = 0; step < 6; step++)
            {
                fledVisited.Add(fledCopy.PlaceName(fledCopy.AccountDestination(Subscriber.Insurer)!));
                fledCopy.Pass(15);
            }
            Assert.DoesNotContain("Port Royal", fledVisited);
            Assert.DoesNotContain("Port Royal", fledCopy.AccountLead(Subscriber.Insurer));

            // Second failure permanently closes the case on revisit.
            var second = Reload(career);
            var dest = second.AccountDestination(Subscriber.Insurer)!;
            Assert.True(NationTests.Call(second, dest).Done);
            Assert.True(second.Pursue(Subscriber.Insurer, "receipt").Done);
            Assert.True(second.Pursue(Subscriber.Insurer, "confront").Done);
            var rematch = Assert.IsType<FaceOff>(second.Scene);
            while (rematch.Won < 2 && rematch.Lost < 2) second.Choose("bluff");
            if (rematch.Won == 2) continue;

            var closed = Reload(second);
            Assert.Null(closed.AccountDestination(Subscriber.Insurer));
            Assert.Empty(closed.AccountChoices(Subscriber.Insurer));
            Assert.Contains("Escaped twice", closed.AccountLead(Subscriber.Insurer));
            Assert.False(closed.Pursue(Subscriber.Insurer, "whereabouts").Done);
            return;
        }
        Assert.Fail("No deterministic seed produced two lost Pellow confrontations.");
    }

    [Fact]
    public void Criterion_179_3_Sworn_proof_costs_180_90_0_and_Banker_lookout_bypass_reaches_confrontation()
    {
        var baseCareer = NationTests.Start(7);
        baseCareer.Company.Fortune += 2000;
        Assert.True(baseCareer.OpenAccount().Done);
        Assert.True(NationTests.Call(baseCareer, baseCareer.AccountDestination(Subscriber.Banker)!).Done);
        Assert.True(baseCareer.Pursue(Subscriber.Banker, "witness").Done);
        Assert.True(NationTests.Call(baseCareer, baseCareer.AccountDestination(Subscriber.Banker)!).Done); // Curaçao

        // 1. Ordinary sworn proof: 180 pesos quoted & charged; Banker introduce blocked; watch takes 2 days.
        var ordinary = Reload(baseCareer);
        var proofChoice = ordinary.AccountChoices(Subscriber.Banker).Single(c => c.Key == "proof");
        Assert.Contains("180 pesos", proofChoice.Label);
        Assert.NotNull(ordinary.AccountChoices(Subscriber.Banker).Single(c => c.Key == "introduce").Closed);
        var purse0 = ordinary.Purse;
        Assert.True(ordinary.Pursue(Subscriber.Banker, "proof").Done);
        Assert.Equal(180, purse0 - ordinary.Purse);
        var watchDay = ordinary.Day;
        Assert.True(ordinary.Pursue(Subscriber.Banker, "watch").Done);
        Assert.Equal(2, ordinary.Day - watchDay, 6);

        // Negative control: insufficient funds blocks sworn proof without charging.
        var broke = Reload(baseCareer);
        broke.Company.Chest = 0;
        broke.Company.Fortune = 50;
        Assert.False(broke.Pursue(Subscriber.Banker, "proof").Done);
        Assert.Equal(50, broke.Purse);

        // 2. With a resolved fugitive warrant: 90 pesos quoted & charged.
        var withWarrant = Reload(baseCareer);
        Assert.True(NationTests.Call(withWarrant, "tortuga").Done);
        var lead = Assert.Single(withWarrant.FugitiveLeads);
        Assert.True(withWarrant.OpenFugitiveCase(lead.Id).Done);
        var warrant = Assert.Single(withWarrant.FugitiveCasesKnown);
        Assert.True(NationTests.Call(withWarrant, withWarrant.FugitiveHidingPort(warrant)).Done);
        foreach (var w in Enum.GetValues<FugitiveWitness>())
            Assert.True(withWarrant.QuestionFugitiveWitness(warrant, w).Done);
        var (trust, ex1, ex2) = Corroborate(withWarrant, warrant);
        Assert.True(withWarrant.SearchForFugitive(warrant, trust, ex1, ex2).Done);
        Assert.True(NationTests.Call(withWarrant, withWarrant.FugitivePort(warrant)).Done);
        Assert.True(withWarrant.ResolveFugitive(warrant, "hand-in").Done);
        Assert.True(NationTests.Call(withWarrant, withWarrant.AccountDestination(Subscriber.Banker)!).Done);
        Assert.Contains("90 pesos", withWarrant.AccountChoices(Subscriber.Banker).Single(c => c.Key == "proof").Label);
        var purse90 = withWarrant.Purse;
        Assert.True(withWarrant.Pursue(Subscriber.Banker, "proof").Done);
        Assert.Equal(90, purse90 - withWarrant.Purse);

        // 3. With trusted local contact (Sacha van der Linde in Curaçao): 0 pesos and bypasses 2-day lookout wait!
        var withContact = Reload(baseCareer);
        var sacha = PartnerOf(withContact, "van-der-linde");
        withContact.State.Ports[sacha.Port].Visits = 2;
        Assert.True(withContact.ChoosePartner(sacha, "meet").Done);
        // Negative control: wrong confidence means NOT trusted -> still 180 and introduce closed.
        Assert.True(withContact.ChoosePartner(sacha, "private").Done);
        Assert.Null(withContact.TrustedPartnerName);
        Assert.Contains("180 pesos", withContact.AccountChoices(Subscriber.Banker).Single(c => c.Key == "proof").Label);
        Assert.NotNull(withContact.AccountChoices(Subscriber.Banker).Single(c => c.Key == "introduce").Closed);

        Assert.True(withContact.ChoosePartner(sacha, "reconcile").Done);
        Assert.Equal(sacha.Name, withContact.TrustedPartnerName);
        var freeChoice = withContact.AccountChoices(Subscriber.Banker).Single(c => c.Key == "proof");
        Assert.DoesNotContain("pesos", freeChoice.Label);
        var purseFree = withContact.Purse;
        Assert.True(withContact.Pursue(Subscriber.Banker, "proof").Done);
        Assert.Equal(purseFree, withContact.Purse);
        var dayBefore = withContact.Day;
        Assert.True(withContact.Pursue(Subscriber.Banker, "introduce").Done);
        Assert.Equal(dayBefore, withContact.Day, 6); // 0 days elapsed (bypassed 2-day wait!)
        Assert.True(withContact.Pursue(Subscriber.Banker, "confront").Done);
        var duel = Assert.IsType<FaceOff>(withContact.Scene);
        // Banker is Cautious -> Bargain is Strong -> sworn proof makes opening Bargain 100%.
        Assert.Equal(1.0, duel.Now!.Choices.Single(c => c.Key == "bargain").Chance);
    }

    [Fact]
    public void Criterion_179_4_Identify_signer_from_evidence_and_compare_gate_vs_boat_refuge_routes()
    {
        var career = NationTests.Start(23);
        career.Company.Fortune += 2000;
        Assert.True(career.OpenAccount().Done);
        foreach (var sub in new[] { Subscriber.Insurer, Subscriber.Silver, Subscriber.Paymaster, Subscriber.Banker })
            StageSubscriber(career, sub, SubscriberVerdict.Expose);

        Assert.Equal(2, career.SignatureRefugeEvidence().Count());
        // Negative controls: wrong guesses do not identify the signer.
        Assert.False(career.Pursue(Subscriber.Signature, "tailor").Done);
        Assert.False(career.Pursue(Subscriber.Signature, "hangman").Done);
        Assert.False(career.State.Account.Identified);

        Assert.True(career.Pursue(Subscriber.Signature, "captain").Done);
        Assert.True(career.State.Account.Identified);
        Assert.Equal("Gideon Marsh", career.SubscriberName(Subscriber.Signature));

        Assert.True(NationTests.Call(career, career.AccountDestination(Subscriber.Signature)!).Done);
        Assert.True(career.Pursue(Subscriber.Signature, "witness").Done);
        Assert.True(NationTests.Call(career, career.AccountDestination(Subscriber.Signature)!).Done);

        // Negative control: confrontation blocked until an entry route is chosen.
        Assert.False(career.Pursue(Subscriber.Signature, "confront").Done);
        var choices = career.AccountChoices(Subscriber.Signature);
        Assert.Contains("no pesos", choices.Single(c => c.Key == "front").Detail, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("120 pesos", choices.Single(c => c.Key == "landing").Detail, StringComparison.OrdinalIgnoreCase);

        // Gate route: +2 days, 0 pesos.
        var gate = Reload(career);
        var gateDay = gate.Day;
        var gatePurse = gate.Purse;
        Assert.True(gate.Pursue(Subscriber.Signature, "front").Done);
        Assert.Equal(2.0, gate.Day - gateDay, 6);
        Assert.Equal(gatePurse, gate.Purse);
        Assert.Equal("front", Reload(gate).State.Account.FinalApproach);

        // Boat route: +0.5 days, 120 pesos (and blocked when purse < 120).
        var broke = Reload(career);
        broke.Company.Chest = 0;
        broke.Company.Fortune = 50;
        Assert.False(broke.Pursue(Subscriber.Signature, "landing").Done);

        var boat = Reload(career);
        var boatDay = boat.Day;
        var boatPurse = boat.Purse;
        Assert.True(boat.Pursue(Subscriber.Signature, "landing").Done);
        Assert.Equal(0.5, boat.Day - boatDay, 6);
        Assert.Equal(120, boatPurse - boat.Purse);
        Assert.Equal("landing", Reload(boat).State.Account.FinalApproach);
    }

    [Fact]
    public void Criterion_179_5_Settlement_petition_and_network_payouts_and_retirement_verdict_witness_persistence()
    {
        for (var count = 0; count <= 3; count++)
        {
            var pardon = NationTests.Start(7);
            pardon.Company.Fortune += 3000;
            Assert.True(pardon.OpenAccount().Done);
            pardon.State.Account.Identified = true;
            foreach (var sub in Enum.GetValues<Subscriber>())
                StageSubscriber(pardon, sub, (int)sub < count ? SubscriberVerdict.Expose : SubscriberVerdict.Settle,
                    safeguard: sub == Subscriber.Insurer);

            var expectedPetition = 250 * (3 - count);
            Assert.Equal(expectedPetition, pardon.PetitionCost);
            var purseBefore = pardon.Purse;
            Assert.True(pardon.SettleAccount(AccountEnding.Pardon).Done);
            Assert.Equal(expectedPetition, purseBefore - pardon.Purse);
            Assert.False(pardon.SettleAccount(AccountEnding.Pardon).Done); // negative control: once only

            // Retirement reflects verdicts, settlement, Mara Bell safeguarded AND Banker lookout unresolved.
            pardon.Company.Chest += 500;
            Assert.True(pardon.Retire().Done);
            var loaded = Reload(pardon);
            var lines = loaded.Epilogue!.Lines;
            Assert.Contains(pardon.AccountEpilogue, lines);
            Assert.Contains(lines, l => l.Contains("Good Intent dossiers:", StringComparison.Ordinal)
                && l.Contains(count > 0 ? "(exposed)" : "(settled)", StringComparison.Ordinal));
            Assert.Contains(lines, l => l.Contains("Mara Bell", StringComparison.Ordinal) && l.Contains("safe keeping", StringComparison.Ordinal));
            Assert.Contains(lines, l => l.Contains("counting-house lookout", StringComparison.Ordinal) && l.Contains("without safe passage", StringComparison.Ordinal));

            var blackmail = NationTests.Start(7);
            blackmail.Company.Fortune += 3000;
            Assert.True(blackmail.OpenAccount().Done);
            blackmail.State.Account.Identified = true;
            foreach (var sub in Enum.GetValues<Subscriber>())
                StageSubscriber(blackmail, sub, (int)sub < count ? SubscriberVerdict.Blackmail : SubscriberVerdict.Settle);
            var expectedProceeds = 750 + 250 * count;
            Assert.Equal(expectedProceeds, blackmail.NetworkProceeds);
            var beforeBlackmail = blackmail.Purse;
            Assert.True(blackmail.SettleAccount(AccountEnding.Blackmail).Done);
            Assert.Equal(expectedProceeds, blackmail.Purse - beforeBlackmail);
        }

        // Royal amnesty on 1 Sep 1717 zeroes petition cost even with 0 exposures.
        var amnesty = NationTests.Start(7);
        Assert.True(amnesty.OpenAccount().Done);
        amnesty.State.Account.Identified = true;
        foreach (var sub in Enum.GetValues<Subscriber>()) StageSubscriber(amnesty, sub, SubscriberVerdict.Settle);
        amnesty.Company.Chest = 0;
        amnesty.Company.Fortune = 0;
        Assert.Equal(750, amnesty.PetitionCost);
        Assert.False(amnesty.SettleAccount(AccountEnding.Pardon).Done);
        var sep1 = new DateOnly(1717, 9, 1);
        amnesty.Pass(sep1.DayNumber - amnesty.Date.DayNumber);
        Assert.True(amnesty.RoyalAmnesty);
        Assert.Equal(0, amnesty.PetitionCost);
        Assert.True(amnesty.SettleAccount(AccountEnding.Pardon).Done);
    }

    // ==================== ISSUE #180 (7 criteria) ====================

    [Fact]
    public void Criterion_180_1_All_six_contacts_introduction_routes_and_Mara_Vale_rank_vs_work_invitation()
    {
        var career = NationTests.Start(7);
        career.Company.Fortune += 5000;
        Assert.Equal(6, career.Rules.Data.Partners.Length);
        foreach (var profile in career.Rules.Data.Partners)
        {
            Assert.True(NationTests.Call(career, profile.Port).Done);
            var town = career.Rules.Data.Towns[profile.Port];
            if (!town.Haven && !town.Independent)
                career.State.Ports[profile.Port].Visits = Math.Max(2, career.State.Ports[profile.Port].Visits);
            Assert.True(career.ChoosePartner(profile, "meet").Done, profile.Id);
            Assert.Equal(Relationship.Acquaintance, career.PartnerStatus(profile));
        }

        // Mara Vale: recognized rank opens courtship immediately vs untitled work route takes 1 day.
        var valeBase = NationTests.Start(7);
        valeBase.Company.Fortune += 5000;
        var vale = PartnerOf(valeBase, "vale");
        Assert.True(valeBase.ChoosePartner(vale, "meet").Done);
        Assert.True(valeBase.ChoosePartner(vale, "private").Done);
        Assert.True(valeBase.ChoosePartner(vale, "gift").Done);
        Assert.True(NationTests.Call(valeBase, vale.Correspondent).Done);
        valeBase.Company.Cargo[vale.FavourGood] = vale.FavourTons;
        Assert.True(valeBase.ChoosePartner(vale, "favour").Done);
        Assert.True(NationTests.Call(valeBase, vale.Port).Done);

        // Negative control: untitled captain without work invitation cannot jump straight to courtship.
        Assert.False(valeBase.ChoosePartner(vale, "court").Done);

        var ranked = Reload(valeBase);
        ranked.With(ranked.RulerOf(ranked.InvitationPort(vale))).Rank = 1;
        var rankedDay = ranked.Day;
        Assert.True(ranked.ChoosePartner(vale, "court").Done);
        Assert.Equal(rankedDay, ranked.Day, 6);

        var untitled = Reload(valeBase);
        var untitledDay = untitled.Day;
        Assert.True(untitled.ChoosePartner(vale, "invitation").Done);
        Assert.Equal(1.0, untitled.Day - untitledDay, 6);
        Assert.True(untitled.ChoosePartner(vale, "court").Done);

        // Charm specialty discount matches PartnerGiftCost exactly.
        var charming = new Career(GameData.Rules, 7, profile: new CaptainProfile(Gender.Woman, 0, Nation.England, Specialty.Charm));
        var baptiste = PartnerOf(charming, "baptiste");
        Assert.Equal(64, charming.PartnerGiftCost(baptiste));
        Assert.Equal(80, valeBase.PartnerGiftCost(baptiste));
    }

    [Fact]
    public void Criterion_180_2_Public_welcome_courtesy_thresholds_across_ordinary_and_formal_ports()
    {
        bool CanPublicMeet(int garrison, int shoesTier, int hatTier)
        {
            var c = NationTests.Start(7);
            var contact = PartnerOf(c, "reid"); // Port Royal (crown port)
            Assert.True(NationTests.Call(c, contact.Port).Done);
            c.State.Ports[contact.Port].Visits = 1;
            c.State.Ports[contact.Port].Garrison = garrison;
            if (shoesTier > 0) c.State.Equipment[Gear.Shoes] = shoesTier;
            if (hatTier > 0) c.State.Equipment[Gear.Hat] = hatTier;
            return c.PartnerChoices(contact).Single(a => a.Key == "public-meet").Closed is null;
        }

        // Ordinary port (garrison 80, base 1 courtesy)
        Assert.False(CanPublicMeet(80, 0, 0));
        Assert.True(CanPublicMeet(80, 1, 0));  // Town shoes -> 1+1 = 2
        Assert.True(CanPublicMeet(80, 2, 0));  // Polished shoes -> 1+2 = 3
        Assert.True(CanPublicMeet(80, 0, 1));  // Cockaded hat
        Assert.True(CanPublicMeet(80, 0, 2));  // Dress hat

        // Formal port (garrison 150, base 0 courtesy)
        Assert.False(CanPublicMeet(150, 0, 0));
        Assert.False(CanPublicMeet(150, 1, 0)); // Town shoes only 0+1 = 1
        Assert.False(CanPublicMeet(150, 0, 1)); // Cockaded hat insufficient
        Assert.False(CanPublicMeet(150, 1, 1)); // Negative control: Town shoes + Cockaded hat still insufficient
        Assert.True(CanPublicMeet(150, 2, 0));  // Polished shoes -> 0+2 = 2
        Assert.True(CanPublicMeet(150, 0, 2));  // Dress hat
    }

    [Fact]
    public void Criterion_180_3_Public_confidence_contact_jewelry_and_priced_personal_gift()
    {
        var baseCareer = NationTests.Start(7);
        var contact = PartnerOf(baseCareer, "baptiste"); // Shared preference
        Assert.True(NationTests.Call(baseCareer, contact.Port).Done);
        baseCareer.State.Ports[contact.Port].Visits = 2;
        baseCareer.Company.Fortune += 2000;
        Assert.True(baseCareer.ChoosePartner(contact, "meet").Done);
        Assert.True(baseCareer.ChoosePartner(contact, "public").Done);

        // Basic ruby ring refused and preserved.
        var ringCopy = Reload(baseCareer);
        ringCopy.State.Equipment[Gear.Jewelry] = 1;
        Assert.False(ringCopy.ChoosePartner(contact, "jewelry").Done);
        Assert.Equal(1, ringCopy.Tier(Gear.Jewelry));
        Assert.False(ringCopy.PartnerRecord(contact)!.Gift);

        // Diamond necklace accepted, consumes equipment category, marks gift delivered, grants +2 base Word (scaled by current Word).
        var necklaceCopy = Reload(baseCareer);
        necklaceCopy.State.Equipment[Gear.Jewelry] = 2;
        var wordBefore = necklaceCopy.State.Renown.Word;
        var expectedWord = Math.Clamp(wordBefore + 2 * (1.3 - wordBefore / 100), 0, 100);
        Assert.Contains($"Word {wordBefore:0.#} → {expectedWord:0.#}", necklaceCopy.PartnerChoices(contact).Single(a => a.Key == "jewelry").Text);
        Assert.True(necklaceCopy.ChoosePartner(contact, "jewelry").Done);
        var reloadedNecklace = Reload(necklaceCopy);
        Assert.Equal(0, reloadedNecklace.Tier(Gear.Jewelry));
        Assert.True(reloadedNecklace.PartnerRecord(contact)!.Gift);
        Assert.Equal(expectedWord, reloadedNecklace.State.Renown.Word, 6);

        // Priced personal gift completes requirement and charges exact quoted amount.
        var giftCopy = Reload(baseCareer);
        var quoted = giftCopy.PartnerGiftCost(contact);
        Assert.Equal(80, quoted);
        var choice = giftCopy.PartnerChoices(contact).Single(a => a.Key == "gift");
        Assert.Contains("80 pesos", choice.Text);
        var purseBefore = giftCopy.Purse;
        Assert.True(giftCopy.ChoosePartner(contact, "gift").Done);
        Assert.Equal(quoted, purseBefore - giftCopy.Purse);
        Assert.True(giftCopy.PartnerRecord(contact)!.Gift);
        Assert.False(giftCopy.ChoosePartner(contact, "gift").Done); // negative control: cannot buy twice
    }

    [Fact]
    public void Criterion_180_4_Correspondent_letter_bounds_7_day_crisis_120_day_deadline_and_clerk_dispute()
    {
        foreach (var partnerId in new[] { "vale", "reid" })
        {
            var c = AdvancePartnerToCourtship(NationTests.Start(7), partnerId);
            var contact = PartnerOf(c, partnerId);
            Assert.True(NationTests.Call(c, contact.Correspondent).Done);
            Assert.True(c.ChoosePartner(contact, "write").Done);
            var rec = c.PartnerRecord(contact)!;
            var delay = rec.LetterDue - c.Day;
            Assert.InRange(delay, 6.0, 85.0);
            Assert.False(c.ChoosePartner(contact, "read").Done); // negative control: early read blocked
            c.Pass(Math.Ceiling(delay));
            Assert.True(c.ChoosePartner(contact, "read").Done);
            Assert.Equal(7.0, rec.CrisisStarts - c.Day, 6);
        }

        var crisis = AdvancePartnerToCrisis(NationTests.Start(7), "vale");
        var vale = PartnerOf(crisis, "vale");
        // 120-day help deadline check
        var lateCopy = Reload(crisis);
        var recLate = lateCopy.PartnerRecord(vale)!;
        lateCopy.Pass(Math.Floor(recLate.CrisisStarts + 119 - lateCopy.Day));
        Assert.Null(lateCopy.PartnerChoices(vale).Single(a => a.Key == "help").Closed);
        lateCopy.Pass(Math.Ceiling(recLate.CrisisStarts + 120 - lateCopy.Day));
        Assert.NotNull(lateCopy.PartnerChoices(vale).Single(a => a.Key == "help").Closed);
        Assert.False(lateCopy.ChoosePartner(vale, "help").Done);

        // Compare all three clerk dispute branches on matched copies.
        var face = Reload(crisis);
        var faceWord = face.State.Renown.Word;
        var faceExpectedWord = Math.Clamp(faceWord + 2 * (1.3 - faceWord / 100), 0, 100);
        var faceHeat = face.State.Ports[vale.Port].Heat;
        Assert.True(face.ChoosePartner(vale, "dispute-face").Done);
        Assert.Equal(faceExpectedWord, face.State.Renown.Word, 6);
        Assert.Equal(faceHeat + 8, face.State.Ports[vale.Port].Heat, 6);
        Assert.False(face.ChoosePartner(vale, "dispute-face").Done); // negative control: once only

        var negotiate = Reload(crisis);
        var negPurse = negotiate.Purse;
        var negHeat = negotiate.State.Ports[vale.Port].Heat;
        Assert.True(negotiate.ChoosePartner(vale, "dispute-negotiate").Done);
        Assert.Equal(90, negPurse - negotiate.Purse);
        Assert.Equal(negHeat, negotiate.State.Ports[vale.Port].Heat, 6);

        var leave = Reload(crisis);
        var leavePurse = leave.Purse;
        Assert.True(leave.ChoosePartner(vale, "dispute-leave").Done);
        Assert.Equal(leavePurse, leave.Purse);
        Assert.Equal(vale.Name, leave.TrustedPartnerName);
    }

    [Fact]
    public void Criterion_180_5_Courtship_equipment_reward_and_one_time_committed_city_fragment()
    {
        var career = NationTests.Start(7);
        var vale = PartnerOf(career, "vale");
        Assert.Equal(0, career.Tier(Gear.Rutter));
        AdvancePartnerToCourtship(career, "vale");
        Assert.Equal(1, Reload(career).Tier(Gear.Rutter)); // authored RewardGear appears in Sea chest

        // Negative control: uncommitted courting contact cannot grant expedition-lead yet.
        Assert.False(career.ChoosePartner(vale, "expedition-lead").Done);

        var committed = AdvancePartnerToCrisis(NationTests.Start(7), "vale");
        Assert.True(committed.ChoosePartner(vale, "help").Done);
        Assert.True(committed.ChoosePartner(vale, "commit").Done);
        var beforeCount = committed.LostCities.Sum(city => city.Pieces.Count);
        Assert.True(committed.ChoosePartner(vale, "expedition-lead").Done);
        var reloaded = Reload(committed);
        Assert.Equal(beforeCount + 1, reloaded.LostCities.Sum(city => city.Pieces.Count));
        Assert.Single(reloaded.LostCities, city => city.Informants.Contains("contact:vale"));
        Assert.False(reloaded.ChoosePartner(vale, "expedition-lead").Done); // no duplicate on revisit
    }

    [Fact]
    public void Criterion_180_6_Relationship_outcomes_betrayal_mediation_and_governor_succession()
    {
        var crisis = AdvancePartnerToCrisis(NationTests.Start(7), "vale");
        var vale = PartnerOf(crisis, "vale");

        // Friendship branch
        var friends = Reload(crisis);
        Assert.True(friends.ChoosePartner(vale, "friend").Done);
        Assert.Equal(Relationship.Friends, Reload(friends).PartnerStatus(vale));

        // Partnership & leaving branch
        var partner = Reload(crisis);
        Assert.True(partner.ChoosePartner(vale, "help").Done);
        Assert.True(partner.ChoosePartner(vale, "commit").Done);
        Assert.Equal(Relationship.Partners, Reload(partner).PartnerStatus(vale));
        Assert.True(partner.ChoosePartner(vale, "leave").Done);
        var left = Reload(partner);
        Assert.Equal(Relationship.Estranged, left.PartnerStatus(vale));
        Assert.False(left.PartnerRecord(vale)!.Betrayed);

        // Marriage, mediation (50-day cooldown), governor succession, and betrayal
        var married = Reload(crisis);
        Assert.True(married.ChoosePartner(vale, "help").Done);
        Assert.True(married.ChoosePartner(vale, "marry").Done);
        Assert.Equal(Relationship.Married, Reload(married).PartnerStatus(vale));

        // Mediation reduces correspondent heat by 45 and observes 50-day reuse interval.
        married.State.Ports[vale.Correspondent].Heat = 95;
        Assert.True(married.ChoosePartner(vale, "mediation").Done);
        Assert.Equal(50, married.State.Ports[vale.Correspondent].Heat, 6);
        married.Pass(49);
        Assert.False(married.ChoosePartner(vale, "mediation").Done); // day 49 blocked
        married.Pass(1);
        Assert.True(married.ChoosePartner(vale, "mediation").Done);  // day 50 open
        Assert.True(married.State.Ports[vale.Correspondent].Heat < 50);

        // Governor succession preserves trust & records both officials on next visit.
        var oldGov = married.State.Ports[vale.Port].Governor;
        married.State.Ports[vale.Port].Governor = "Governor Laurent";
        Assert.True(married.LeavePort().Done);
        Assert.True(NationTests.Call(married, vale.Port).Done);
        var afterSuccession = Reload(married);
        Assert.Equal(vale.Name, afterSuccession.TrustedPartnerName);
        Assert.Equal("Governor Laurent", afterSuccession.PartnerRecord(vale)!.LastGovernor);
        Assert.Contains(afterSuccession.Log, l => l.Text.Contains(oldGov) && l.Text.Contains("Governor Laurent") && l.Text.Contains(vale.Name));

        // Betrayal adds 250 pesos, loses 11 Word, raises correspondent heat by 45.
        var fortune = afterSuccession.Company.Fortune;
        var word = afterSuccession.State.Renown.Word;
        var heat = afterSuccession.State.Ports[vale.Correspondent].Heat;
        Assert.True(afterSuccession.ChoosePartner(vale, "betray").Done);
        var betrayed = Reload(afterSuccession);
        Assert.Equal(fortune + 250, betrayed.Company.Fortune);
        Assert.Equal(word - 11, betrayed.State.Renown.Word, 6);
        Assert.Equal(heat + 45, betrayed.State.Ports[vale.Correspondent].Heat, 6);
        Assert.True(betrayed.PartnerRecord(vale)!.Betrayed);
        Assert.Equal(Relationship.Estranged, betrayed.PartnerStatus(vale));
    }

    [Fact]
    public void Criterion_180_7_Wedding_ceremony_replay_persists_immutable_record_across_reload()
    {
        var career = AdvancePartnerToCrisis(NationTests.Start(31), "vale");
        var vale = PartnerOf(career, "vale");
        Assert.True(career.ChoosePartner(vale, "help").Done);
        Assert.True(career.ChoosePartner(vale, "marry").Done);
        var wedding = Assert.IsType<CeremonyRecord>(career.WeddingCeremony);
        career.AcknowledgeCeremony();
        var purseBefore = career.Purse;
        var equipCount = career.State.Equipment.Count;
        var statusBefore = career.PartnerStatus(vale);

        // Even after later governor change and reload, recorded ceremony details remain intact.
        career.State.Ports[vale.Port].Governor = "Successor Governor";
        var loaded = Reload(career);
        var replay = Assert.IsType<CeremonyRecord>(loaded.WeddingCeremony);
        Assert.Equal(wedding.CaptainName, replay.CaptainName);
        Assert.Equal(vale.Id, replay.PartnerId);
        Assert.Equal(wedding.Officiant, replay.Officiant);
        Assert.Equal(wedding.Day, replay.Day);
        Assert.Equal(wedding.Place, replay.Place);
        Assert.Equal(purseBefore, loaded.Purse);
        Assert.Equal(equipCount, loaded.State.Equipment.Count);
        Assert.Equal(statusBefore, loaded.PartnerStatus(vale));
    }

    // ==================== ISSUE #181 (4 criteria) ====================

    [Fact]
    public void Criterion_181_1_Mendoza_abduction_12_percent_roll_courting_14_day_gate_and_exclusivity()
    {
        // 1. Courting contact before vs after 14 days past CrisisStarts; find passing and failing seeds.
        bool sawPass = false, sawFail = false;
        for (ulong seed = 1; seed <= 60 && (!sawPass || !sawFail); seed++)
        {
            var c = AdvancePartnerToCourtship(NationTests.Start(seed), "reid");
            var reid = PartnerOf(c, "reid");
            Assert.True(NationTests.Call(c, reid.Correspondent).Done);
            Assert.True(c.ChoosePartner(reid, "write").Done);
            var rec = c.PartnerRecord(reid)!;
            c.Pass(Math.Ceiling(rec.LetterDue - c.Day));
            Assert.True(c.ChoosePartner(reid, "read").Done);
            Assert.True(c.LeavePort().Done);
            // At CrisisStarts + 13 (before 14 days): never triggers!
            var earlyDays = Math.Floor(rec.CrisisStarts + 13 - c.Day);
            if (earlyDays > 0) c.Pass(earlyDays);
            Assert.Null(c.ActiveKidnapping);

            // Advance one day to CrisisStarts + 14 at sea and check 12% roll.
            var beforeRoll = Reload(c);
            c.Pass(1);
            if (c.ActiveKidnapping is not null)
            {
                sawPass = true;
                // Reopening preserves the exact abduction outcome.
                var reopened = Reload(c);
                Assert.NotNull(reopened.ActiveKidnapping);
                Assert.Equal(reid.Id, reopened.ActiveKidnapping!.PartnerId);
                // Re-running the saved state before the roll produces the same abduction deterministically.
                beforeRoll.Pass(1);
                Assert.NotNull(beforeRoll.ActiveKidnapping);
                // Exclusivity: cannot trigger a second active captive.
                var vale = PartnerOf(reopened, "vale");
                Assert.False(reopened.TriggerKidnapping(vale).Done);
            }
            else
            {
                sawFail = true;
                beforeRoll.Pass(1);
                Assert.Null(beforeRoll.ActiveKidnapping);
            }
        }
        Assert.True(sawPass, "Expected a seed passing the 12% courting abduction roll at day +14.");
        Assert.True(sawFail, "Expected a seed failing the 12% courting abduction roll at day +14.");

        // 2. Qualifying Partner roll passes/fails across seeds, and already-rescued partner is excluded.
        var partnerCareer = AdvancePartnerToCrisis(NationTests.Start(7), "reid");
        var contact = PartnerOf(partnerCareer, "reid");
        Assert.True(partnerCareer.ChoosePartner(contact, "help").Done);
        Assert.True(partnerCareer.ChoosePartner(contact, "commit").Done);
        Assert.True(partnerCareer.TriggerKidnapping(contact).Done);
        partnerCareer.Lose(partnerCareer.MendozaVessel!, byPlayer: true);
        Assert.True(partnerCareer.WasPartnerRescued(contact));
        Assert.False(partnerCareer.TriggerKidnapping(contact).Done); // already rescued excluded!
    }

    [Fact]
    public void Criterion_181_2_Shore_rescue_180_pesos_or_6_hands_35_day_window_and_expiry_to_sea()
    {
        var baseCareer = AdvancePartnerToCourtship(NationTests.Start(29), "reid");
        var reid = PartnerOf(baseCareer, "reid");
        Assert.True(baseCareer.TriggerKidnapping(reid).Done);
        var ship = Assert.IsType<Vessel>(baseCareer.MendozaVessel);
        for (var d = 0; d < 60 && !ship.Lying; d++) baseCareer.Pass(1);
        var shorePort = Assert.IsType<string>(baseCareer.RescueShorePort);
        Assert.Equal(35, Math.Round(baseCareer.ActiveKidnapping!.ShoreUntil - baseCareer.Day));

        // Branch A: rescue by paying 180 pesos (and negative control when broke).
        var paid = Reload(baseCareer);
        Assert.True(NationTests.Call(paid, shorePort).Done);
        paid.Company.Chest = 0;
        paid.Company.Fortune = 50;
        Assert.False(paid.RescueAshore(payTheWatch: true).Done);
        paid.Company.Fortune = 500;
        var chestBefore = paid.Company.Chest;
        Assert.True(paid.RescueAshore(payTheWatch: true).Done);
        Assert.Equal(320, paid.Company.Fortune);
        Assert.Equal(chestBefore + Career.MendozaRescueReward, paid.Company.Chest);
        Assert.True(paid.WasPartnerRescued(reid));
        Assert.False(paid.RescueAshore(payTheWatch: true).Done);

        // Branch B: rescue with 6 spare hands (0 pesos, negative control at MinCrew + 5).
        var hands = Reload(baseCareer);
        Assert.True(NationTests.Call(hands, shorePort).Done);
        hands.Player.Fit(crew: hands.Flagship.MinCrew + 5);
        Assert.False(hands.RescueAshore(payTheWatch: false).Done);
        hands.Player.Fit(crew: hands.Flagship.MinCrew + 6);
        var purseBefore = hands.Purse;
        Assert.True(hands.RescueAshore(payTheWatch: false).Done);
        Assert.Equal(purseBefore + Career.MendozaRescueReward, hands.Purse);
        Assert.True(hands.WasPartnerRescued(reid));

        // Branch C: 35-day window expires -> shore lead closes, ship carries captive again, dossier knows new route!
        var expired = Reload(baseCareer);
        expired.Pass(36);
        Assert.Null(expired.RescueShorePort);
        Assert.NotNull(expired.ActiveKidnapping);
        Assert.True(expired.ActiveKidnapping!.LeadGiven);
        Assert.False(expired.MendozaVessel!.Lying);
        Assert.NotEqual(shorePort, expired.MendozaVessel.To);
        Assert.Equal(expired.MendozaVessel.To, expired.ActiveKidnapping.ToPort);
        Assert.False(expired.RescueAshore(payTheWatch: true).Done);
    }

    [Fact]
    public void Criterion_181_3_Sea_boarding_and_credited_sinking_vs_non_player_loss_and_route_closure()
    {
        var baseCareer = AdvancePartnerToCourtship(NationTests.Start(29), "reid");
        var reid = PartnerOf(baseCareer, "reid");
        Assert.True(baseCareer.TriggerKidnapping(reid).Done);
        Assert.True(baseCareer.LeavePort().Done);

        // Branch A: boarding capture pays 1,500 once and closes shore & duplicate sea routes.
        var boarded = Reload(baseCareer);
        var bShip = boarded.MendozaVessel!;
        var hull = BringNear(boarded, bShip, boarded.Rules.Chart.Clear(bShip.Position + new Vec2(-80, 0)), new Vec2(80, 0));
        var chestBefore = boarded.Company.Chest;
        boarded.Take(hull);
        var afterTake = boarded.Company.Chest;
        Assert.True(boarded.WasPartnerRescued(reid));
        Assert.Null(boarded.ActiveKidnapping);
        Assert.True(afterTake >= chestBefore + Career.MendozaRescueReward);
        Assert.True(boarded.DecidePrize(PrizeFate.Sink).Done); // sinking prize must NOT pay a second rescue!
        Assert.Equal(afterTake, boarded.Company.Chest);
        Assert.Single(boarded.Ceremonies, c => c.Kind == CeremonyKind.Rescue);
        Assert.False(boarded.RescueAshore(true).Done);

        // Branch B: player-credited sinking pays 1,500 once and logs water recovery.
        var sunk = Reload(baseCareer);
        var sunkChest = sunk.Company.Chest;
        sunk.Lose(sunk.MendozaVessel!, byPlayer: true);
        Assert.True(sunk.WasPartnerRescued(reid));
        Assert.Equal(sunkChest + Career.MendozaRescueReward, sunk.Company.Chest);
        Assert.Contains(sunk.Ceremonies.Single(c => c.Kind == CeremonyKind.Rescue).Lines,
            l => l.Contains("drifting spar", StringComparison.OrdinalIgnoreCase));

        // Branch C: non-player loss resolves by self-escape with no reward, ceremony, or reunion.
        var thirdParty = Reload(baseCareer);
        var tpChest = thirdParty.Company.Chest;
        thirdParty.Lose(thirdParty.MendozaVessel!, byPlayer: false);
        Assert.Null(thirdParty.ActiveKidnapping);
        Assert.False(thirdParty.WasPartnerRescued(reid));
        Assert.Equal(tpChest, thirdParty.Company.Chest);
        Assert.DoesNotContain(thirdParty.Ceremonies, c => c.Kind == CeremonyKind.Rescue);
        Assert.True(NationTests.Call(thirdParty, reid.Port).Done);
        Assert.False(thirdParty.ChoosePartner(reid, "reunion").Done);
    }

    [Fact]
    public void Criterion_181_4_Home_reunion_grants_missing_city_fragment_once_across_reload()
    {
        var career = AdvancePartnerToCourtship(NationTests.Start(29), "reid");
        var reid = PartnerOf(career, "reid");
        Assert.True(career.TriggerKidnapping(reid).Done);
        career.Lose(career.MendozaVessel!, byPlayer: true);
        Assert.True(NationTests.Call(career, reid.Port).Done);

        var purseBefore = career.Purse;
        Assert.True(career.ChoosePartner(reid, "reunion").Done);
        var reloaded = Reload(career);
        Assert.Equal(purseBefore, reloaded.Purse);
        Assert.Single(reloaded.LostCities[0].Pieces);
        Assert.Contains("reunion:reid", reloaded.LostCities[0].Informants);
        Assert.False(reloaded.ChoosePartner(reid, "reunion").Done); // repeat blocked
        Assert.Single(reloaded.LostCities[0].Pieces);
    }

    // ==================== ISSUE #182 (4 criteria) ====================

    [Fact]
    public void Criterion_182_1_Warrant_fields_and_stolen_papers_move_within_closest_three_plus_170_pesos()
    {
        var sawMoved = false;
        var sawLocal = false;
        for (ulong seed = 1; seed <= 25; seed++)
        {
            var c = NationTests.Start(seed);
            var lead = Assert.Single(c.FugitiveLeads);
            Assert.True(c.OpenFugitiveCase(lead.Id).Done);
            var w = Assert.Single(c.FugitiveCasesKnown);
            var docket = c.Rules.Data.Fugitives[w.Id];
            var issuing = c.FugitivePort(w);
            var hiding = c.FugitiveHidingPort(w);
            Assert.False(string.IsNullOrWhiteSpace(c.FugitiveName(w)));
            Assert.Equal("tortuga", issuing);
            Assert.Equal(c.Date.AddDays(45), c.FugitiveWarrantExpires(w));

            if (hiding != issuing)
            {
                sawMoved = true;
                var closestThree = c.Rules.Data.Towns.Keys
                    .Where(k => k != docket.Port && k != docket.Refuge && c.IsActivePort(k) && c.PortAllowsEntry(k))
                    .OrderBy(k => (c.Rules.Chart.Aim(k) - c.Rules.Chart.Aim(docket.Port)).Length)
                    .Take(3).ToHashSet();
                Assert.Contains(hiding, closestThree);
                Assert.Contains("stolen transit papers", c.FugitiveCharge(w));
                Assert.Equal(docket.Reward + 170, c.FugitiveBounty(w));
            }
            else
            {
                sawLocal = true;
                Assert.Equal(docket.Reward, c.FugitiveBounty(w));
            }
        }
        Assert.True(sawMoved && sawLocal);
    }

    [Fact]
    public void Criterion_182_2_Witness_testimony_spare_hands_exits_arrest_and_failed_pursuit_recovery()
    {
        var career = Enumerable.Range(1, 30).Select(seed =>
        {
            var c = NationTests.Start((ulong)seed);
            Assert.True(c.OpenFugitiveCase(c.FugitiveLeads.Single().Id).Done);
            return (Career: c, Warrant: c.FugitiveCasesKnown.Single());
        }).First(x => x.Warrant.PaidWitness is not null);

        var (c, w) = career;
        Assert.True(NationTests.Call(c, c.FugitiveHidingPort(w)).Done);
        // Negative control: cannot search before hearing all 3 witnesses.
        Assert.False(c.SearchForFugitive(w, FugitiveWitness.Lamplighter, FugitiveExit.NorthGate, FugitiveExit.MarketArch).Done);
        foreach (var witness in Enum.GetValues<FugitiveWitness>())
            Assert.True(c.QuestionFugitiveWitness(w, witness).Done);

        var (trust, ex1, ex2) = Corroborate(c, w);
        // Negative controls: duplicate exits & < 4 spare hands blocked.
        Assert.False(c.SearchForFugitive(w, trust, ex1, ex1).Done);
        var shortHanded = Reload(c);
        shortHanded.Player.Fit(crew: shortHanded.Flagship.MinCrew + 3);
        Assert.False(shortHanded.SearchForFugitive(shortHanded.FugitiveCasesKnown.Single(), trust, ex1, ex2).Done);

        // Matched copy A: corroborated arrest catches fugitive.
        var caughtCopy = Reload(c);
        var cw = caughtCopy.FugitiveCasesKnown.Single();
        Assert.True(caughtCopy.SearchForFugitive(cw, trust, ex1, ex2).Done);
        Assert.Equal(FugitiveStatus.Caught, cw.Status);

        // Matched copy B: trusting paid witness launches recoverable sea pursuit.
        var fledCopy = Reload(c);
        var fw = fledCopy.FugitiveCasesKnown.Single();
        Assert.True(fledCopy.SearchForFugitive(fw, fw.PaidWitness!.Value, ex1, ex2).Done);
        Assert.Equal(FugitiveStatus.Fled, fw.Status);
        var reloadedFled = Reload(fledCopy);
        Assert.Single(reloadedFled.FugitivePursuits);
    }

    [Fact]
    public void Criterion_182_3_Unresolved_45_day_hunt_shifts_to_assigned_ship_and_prevents_duplicate_bounty()
    {
        var career = NationTests.Start(7);
        var lead = Assert.Single(career.FugitiveLeads);
        Assert.True(career.OpenFugitiveCase(lead.Id).Done);
        var warrant = Assert.Single(career.FugitiveCasesKnown);
        var hidingPort = career.FugitiveHidingPort(warrant);
        var issuingPort = career.FugitivePort(warrant);
        var expectedShip = career.Rules.Data.Fugitives[warrant.Id].Ship;

        // Negative control: at day 44, warrant is still Investigating and no getaway ship exists.
        career.Pass(44);
        Assert.Equal(FugitiveStatus.Investigating, warrant.Status);
        Assert.Empty(career.FugitivePursuits);

        // At day 45 unresolved, fugitive shifts to assigned getaway ship at sea!
        career.Pass(1);
        Assert.Equal(FugitiveStatus.Fled, warrant.Status);
        var pursuit = Assert.Single(career.FugitivePursuits);
        Assert.Equal(expectedShip, pursuit.Name);

        // Survives save/reload even with 0 witnesses heard!
        var loaded = Reload(career);
        var vessel = Assert.Single(loaded.FugitivePursuits);
        Assert.Equal(pursuit.Id, vessel.Id);
        Assert.True(loaded.LeavePort().Done);
        var hull = BringNear(loaded, vessel, loaded.Rules.Chart.Clear(vessel.Position + new Vec2(-65, 0)), new Vec2(65, 0));
        loaded.Take(hull);

        var caught = Assert.Single(loaded.FugitiveCasesKnown);
        Assert.Equal(FugitiveStatus.Caught, caught.Status);
        Assert.Empty(loaded.FugitivePursuits);
        Assert.True(NationTests.Call(loaded, issuingPort).Done);
        var chestBefore = loaded.Company.Chest;
        var bounty = loaded.FugitiveBounty(caught);
        Assert.True(loaded.ResolveFugitive(caught, "hand-in").Done);
        Assert.Equal(chestBefore + bounty, loaded.Company.Chest);

        // Revisiting former hiding town and reloading cannot pay duplicate bounty or reopen old confrontation.
        Assert.True(NationTests.Call(loaded, hidingPort).Done);
        var revisited = Reload(loaded);
        var doneCase = Assert.Single(revisited.FugitiveCasesKnown);
        Assert.False(revisited.CanInvestigate(doneCase));
        Assert.False(revisited.ResolveFugitive(doneCase, "hand-in").Done);
        Assert.False(revisited.OpenFugitiveCase(doneCase.Id).Done);

        // Fault control: tampering a fresh (< 45d) save to Caught with 0 witnesses heard MUST fail validation!
        var tampered = NationTests.Start(7);
        Assert.True(tampered.OpenFugitiveCase(tampered.FugitiveLeads.Single().Id).Done);
        tampered.FugitiveCasesKnown.Single().Status = FugitiveStatus.Caught;
        Assert.Throws<DataFileException>(() => Reload(tampered, "tampered early capture"));
    }

    [Fact]
    public void Criterion_182_4_Fugitive_settlement_cash_recruit_and_one_use_8_or_12_ton_credit()
    {
        (Career Career, Fugitive Warrant) Caught(bool moved)
        {
            for (ulong seed = 1; seed <= 40; seed++)
            {
                var c = NationTests.Start(seed);
                Assert.True(c.OpenFugitiveCase(c.FugitiveLeads.Single().Id).Done);
                var w = c.FugitiveCasesKnown.Single();
                if ((c.FugitiveHidingPort(w) != c.FugitivePort(w)) != moved) continue;
                Assert.True(NationTests.Call(c, c.FugitiveHidingPort(w)).Done);
                foreach (var witness in Enum.GetValues<FugitiveWitness>())
                    Assert.True(c.QuestionFugitiveWitness(w, witness).Done);
                var (t, a, b) = Corroborate(c, w);
                Assert.True(c.SearchForFugitive(w, t, a, b).Done);
                return (c, w);
            }
            throw new InvalidOperationException("No matching seed.");
        }

        // 8-ton credit on local fugitive, 12-ton credit on moved fugitive; one-use redemption persists.
        foreach (var (moved, expectedCredit) in new[] { (false, 8), (true, 12) })
        {
            var (c, w) = Caught(moved);
            Assert.Equal(expectedCredit, c.FugitiveSupplyCredit(w));

            // Cash bounty once at issuing port only.
            var cashCopy = Reload(c);
            var cw = cashCopy.FugitiveCasesKnown.Single();
            if (moved) Assert.False(cashCopy.ResolveFugitive(cw, "hand-in").Done); // wrong port blocked
            Assert.True(NationTests.Call(cashCopy, cashCopy.FugitivePort(cw)).Done);
            var chest = cashCopy.Company.Chest;
            Assert.True(cashCopy.ResolveFugitive(cw, "hand-in").Done);
            Assert.Equal(chest + cashCopy.FugitiveBounty(cw), cashCopy.Company.Chest);
            Assert.False(cashCopy.ResolveFugitive(cw, "hand-in").Done);

            // Recruit into open role (and negative control when role already filled).
            var recruitCopy = Reload(c);
            var rw = recruitCopy.FugitiveCasesKnown.Single();
            var role = recruitCopy.Rules.Data.Officers.Roster[rw.Id].Job;
            Assert.True(recruitCopy.ResolveFugitive(rw, "recruit").Done);
            Assert.Contains(Reload(recruitCopy).State.Officers, o => o.Id == rw.Id && o.Job == role);

            // Release grants one-use supplier credit for 8 or 12 tons.
            var releaseCopy = Reload(c);
            var lw = releaseCopy.FugitiveCasesKnown.Single();
            releaseCopy.Company.Cargo[Good.Provisions] = 0;
            releaseCopy.State.Ports[releaseCopy.State.InPort!].Stores[Good.Provisions] = 40;
            Assert.True(releaseCopy.ResolveFugitive(lw, "release").Done);
            Assert.True(releaseCopy.ResolveFugitive(lw, "favour").Done);
            Assert.Equal(expectedCredit, releaseCopy.Company.Cargo[Good.Provisions], 6);
            var loaded = Reload(releaseCopy);
            Assert.True(loaded.FugitiveCasesKnown.Single().FavourUsed);
            Assert.False(loaded.ResolveFugitive(loaded.FugitiveCasesKnown.Single(), "favour").Done);
        }
    }

    // ==================== ISSUE #183 (7 criteria) ====================

    [Fact]
    public void Criterion_183_1_Rival_cache_five_nearest_unused_sites_aliases_and_four_piece_clues()
    {
        var marks = new HashSet<string>();
        var aliases = new HashSet<string>();
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var c = NationTests.Start(seed);
            var cache = c.RivalCaches[0];
            var chart = c.Rules.Chart;
            var home = c.State.InPort!;
            var treasureUsed = c.State.Treasures.Select(h => h.Mark).ToHashSet();
            var nearestFive = chart.Marks.Where(p => !p.Value.Offshore() && !treasureUsed.Contains(p.Key))
                .OrderBy(p => (chart.Aim(p.Key) - chart.Places[home]).Length)
                .Take(5).Select(p => p.Key).ToHashSet();
            Assert.Contains(cache.Hunt.Mark, nearestFive);
            marks.Add(cache.Hunt.Mark);
            var alias = c.CacheLandmarkName(cache, cache.Hunt.Reference);
            Assert.Contains(c.PlaceName(cache.Hunt.Reference), alias);
            aliases.Add(alias.Split(" (")[0]);

            for (var i = 0; i < 4; i++) cache.Fragments.Add(i);
            var pieces = c.CachePieces(cache);
            Assert.Contains(c.Nearest(chart.Marks[cache.Hunt.Mark].Spot()), pieces[0].Clue!);
            Assert.Contains(alias, pieces[1].Clue!);
            Assert.Contains(chart.Marks[cache.Hunt.Mark].Kind.ToLowerInvariant(), pieces[2].Clue!);
            Assert.Contains($"{cache.Hunt.ShownBearing:000}°", pieces[3].Clue!);
            Assert.NotEmpty(c.OtherCacheSearchSites(cache));
        }
        Assert.True(marks.Count > 1);
        Assert.True(aliases.Count > 1);
    }

    [Fact]
    public void Criterion_183_2_Cache_fragment_pricing_formula_50_minimum_and_final_bearing_without_duplicates()
    {
        var career = NationTests.Start(7);
        career.Company.Fortune += 20_000;
        // Verify exact pricing formula across caches and piece counts, including 50-peso floor.
        foreach (var cache in career.RivalCaches.Take(5))
        {
            var reserve = career.CacheStakes(cache);
            for (var idx = 0; idx < 4; idx++)
            {
                var expected = Math.Max(50, 75 + 35 * idx + reserve / 30 - 10 * cache.Fragments.Count);
                Assert.Equal(expected, career.CachePieces(cache)[idx].Price);
            }
        }
        // Explicitly verify the 50-peso floor: lowest reserve (200 -> 200/30 = 6), index=0, 4 fragments held -> 75 + 6 - 40 = 41 -> clamped 50.
        var lowCache = career.RivalCaches.MinBy(career.CacheStakes)!;
        lowCache.Fragments.AddRange([0, 1, 2, 3]);
        Assert.Equal(50, career.CachePieces(lowCache)[0].Price);

        // Final bearing through rival (0 fee, no duplicate) vs staffed hideout tavern (single fee, no duplicate).
        var rivalCopy = NationTests.Start(7);
        var cacheA = rivalCopy.RivalCaches[0];
        var rival = rivalCopy.State.Rivals.Single(r => r.Id == cacheA.Rival);
        Assert.False(rivalCopy.ObtainCacheFromRival(cacheA).Done); // negative control: not yet brought to terms
        rival.Encounters.Dealt = true;
        var purseBefore = rivalCopy.Purse;
        Assert.True(rivalCopy.ObtainCacheFromRival(cacheA).Done);
        Assert.Equal(purseBefore, rivalCopy.Purse);
        Assert.Contains(3, cacheA.Fragments);
        Assert.False(rivalCopy.ObtainCacheFromRival(cacheA).Done);
        Assert.True(NationTests.Call(rivalCopy, cacheA.Sources[3]).Done);
        Assert.False(rivalCopy.ReadCacheFragment(cacheA, 3).Done); // tavern cannot charge duplicate fee!

        var hideoutCopy = ClaimHideout(7);
        var cacheB = hideoutCopy.RivalCaches[0];
        // Negative control: unbuilt tavern cannot sell final bearing.
        Assert.False(hideoutCopy.ReadCacheFragment(cacheB, 3).Done);
        Assert.True(hideoutCopy.UpgradeHideout(HideoutBuilding.Tavern).Done);
        var quote3 = hideoutCopy.CachePieces(cacheB)[3].Price;
        var purseHideout = hideoutCopy.Purse;
        Assert.True(hideoutCopy.ReadCacheFragment(cacheB, 3).Done);
        Assert.Equal(quote3, purseHideout - hideoutCopy.Purse);
        Assert.False(hideoutCopy.ReadCacheFragment(cacheB, 3).Done);
        hideoutCopy.State.Rivals.Single(r => r.Id == cacheB.Rival).Encounters.Dealt = true;
        Assert.False(hideoutCopy.ObtainCacheFromRival(cacheB).Done); // rival cannot duplicate either!
    }

    [Fact]
    public void Criterion_183_3_Cache_search_6_hands_provisions_3_legs_and_City_2_3_4_piece_progression()
    {
        // Cache search: requires 6 spare hands and 1t provisions; wrong approach survives save; correct opens 3 legs.
        var c = NationTests.Start(7);
        var cache = c.RivalCaches[0];
        cache.Fragments.Add(0);
        var wrongMark = c.OtherCacheSearchSites(cache).First();
        c.Stand(c.Rules.Chart.Aim(wrongMark), 0);

        // Negative controls: < 6 spare hands and < 1t provisions blocked.
        c.Player.Fit(crew: c.Flagship.MinCrew + 5);
        Assert.False(c.InvestigateCacheShore(cache, wrongMark).Done);
        c.Player.Fit(crew: c.Flagship.MinCrew + 6);
        c.Company.Cargo[Good.Provisions] = 0.5;
        Assert.False(c.InvestigateCacheShore(cache, wrongMark).Done);

        c.Company.Cargo[Good.Provisions] = 5;
        Assert.True(c.InvestigateCacheShore(cache, wrongMark).Done);
        var reloaded = Reload(c);
        var restoredCache = reloaded.RivalCaches[0];
        Assert.Contains(wrongMark, restoredCache.Dug);
        Assert.False(reloaded.InvestigateCacheShore(restoredCache, wrongMark).Done);

        reloaded.Stand(reloaded.Rules.Chart.Aim(restoredCache.Hunt.Mark), 0);
        Assert.True(reloaded.InvestigateCacheShore(restoredCache, restoredCache.Hunt.Mark).Done);
        Assert.True(restoredCache.Hunt.Matched);
        for (var leg = 0; leg < Career.ExpeditionLegs; leg++)
        {
            foreach (var route in reloaded.ExpeditionRoutes(restoredCache.Hunt))
            {
                Assert.True(reloaded.FollowExpedition(restoredCache.Hunt, route.Index).Done);
                if (restoredCache.Hunt.Expedition.Leg > leg) break;
            }
        }
        Assert.True(restoredCache.Hunt.Solved);

        // Lost City progression: 1 piece -> none; 2 -> 7 plausible & NearbyLostCities; 3 -> bearing; 4 -> exact site.
        var lc = NationTests.Start(19);
        lc.Company.Fortune += 2000;
        var city = lc.LostCities[0];
        var v1 = VisitSettlement(lc, SettlementKind.Village);
        Assert.True(lc.AskSettlementForLostCity(v1).Done);
        Assert.True(lc.LeaveSettlement().Done);
        Assert.Empty(lc.CitySearchSites(city));

        var v2 = VisitSettlement(lc, SettlementKind.Village, exclude: v1);
        Assert.True(lc.AskSettlementForLostCity(v2).Done);
        Assert.True(lc.LeaveSettlement().Done);
        var twoSites = lc.CitySearchSites(city).ToArray();
        Assert.Equal(7, twoSites.Length);
        Assert.Contains(city.Mark, twoSites);
        lc.Stand(lc.Rules.Chart.Aim(city.Mark), 0);
        Assert.Contains(city, lc.NearbyLostCities);

        var m1 = VisitSettlement(lc, SettlementKind.Mission);
        Assert.True(lc.AskSettlementForLostCity(m1).Done);
        Assert.True(lc.LeaveSettlement().Done);
        Assert.NotNull(lc.LostCityPieces(city)[2].Clue);
        Assert.Contains("°", lc.LostCityPieces(city)[2].Clue);

        Assert.True(NationTests.Call(lc, "kalinago").Done);
        Assert.True(lc.AskIndependentPortForLostCity().Done);
        Assert.Equal([city.Mark], lc.CitySearchSites(city).ToArray());
    }

    [Fact]
    public void Criterion_183_4_Cache_payout_reserve_cap_and_non_allied_rival_grudge_plus_30_cap_100()
    {
        var c = NationTests.Start(7);
        foreach (var cache in c.RivalCaches)
        {
            var stakes = c.CacheStakes(cache);
            Assert.Equal(0, stakes % 100);
            Assert.InRange(stakes, 0, 900);
        }

        // Active non-allied rival: Grudge rises by +30 (capped at 100) and theft appears in rival reports.
        var target = c.RivalCaches.First(cache => c.State.Rivals.Any(r => r.Id == cache.Rival && r.Status == RivalStatus.Active));
        var rival = c.State.Rivals.Single(r => r.Id == target.Rival);
        rival.ToPlayer.Grudge = 85;
        target.Fragments.Add(0);
        Assert.True(c.MatchTreasure(target.Hunt, target.Hunt.Mark).Done);
        Assert.True(c.LeavePort().Done);
        c.Stand(c.Rules.Chart.Aim(target.Hunt.Mark), 0);
        var chestBefore = c.Company.Chest;
        var expectedPayout = target.Hunt.Reward + c.CacheStakes(target);
        Assert.True(c.RecoverTreasure(target.Hunt).Done);
        Assert.Equal(expectedPayout, c.Company.Chest - chestBefore);
        Assert.Equal(100, rival.ToPlayer.Grudge); // 85 + 30 capped at 100
        Assert.Contains(c.State.RivalChronicle, r => r.RivalId == rival.Id && r.Text.Contains("dug up the cache", StringComparison.OrdinalIgnoreCase));

        // Negative control: allied rival's Grudge does NOT rise.
        var alliedCareer = NationTests.Start(7);
        var alliedCache = alliedCareer.RivalCaches.First(cache => cache.Rival == target.Rival);
        var alliedRival = alliedCareer.State.Rivals.Single(r => r.Id == alliedCache.Rival);
        alliedRival.Encounters.Allied = true;
        alliedRival.ToPlayer.Grudge = 10;
        alliedCache.Fragments.Add(0);
        Assert.True(alliedCareer.MatchTreasure(alliedCache.Hunt, alliedCache.Hunt.Mark).Done);
        Assert.True(alliedCareer.LeavePort().Done);
        alliedCareer.Stand(alliedCareer.Rules.Chart.Aim(alliedCache.Hunt.Mark), 0);
        Assert.True(alliedCareer.RecoverTreasure(alliedCache.Hunt).Done);
        Assert.Equal(10, alliedRival.ToPlayer.Grudge);
    }

    [Fact]
    public void Criterion_183_5_Lost_city_informants_artifact_relic_waiver_without_consumption_and_skipping()
    {
        var c = NationTests.Start(19);
        c.Company.Fortune += 2000;
        var city0 = c.LostCities[0];

        // 1. Chief without artifact pays 150.
        var v1 = VisitSettlement(c, SettlementKind.Village);
        var p1 = c.Purse;
        Assert.True(c.AskSettlementForLostCity(v1).Done);
        Assert.Equal(150, p1 - c.Purse);
        Assert.True(c.LeaveSettlement().Done);

        // 2. Chief with Artifact waives 150 without consuming Artifact.
        c.State.Equipment[Gear.Artifact] = 1;
        var v2 = VisitSettlement(c, SettlementKind.Village, exclude: v1);
        var p2 = c.Purse;
        Assert.True(c.AskSettlementForLostCity(v2).Done);
        Assert.Equal(p2, c.Purse);
        Assert.Equal(1, c.Tier(Gear.Artifact));
        Assert.True(c.LeaveSettlement().Done);

        // 3. Abbot with Relic waives 150 without consuming Relic.
        c.State.Equipment[Gear.Relic] = 1;
        var m1 = VisitSettlement(c, SettlementKind.Mission);
        var p3 = c.Purse;
        Assert.True(c.AskSettlementForLostCity(m1).Done);
        Assert.Equal(p3, c.Purse);
        Assert.Equal(1, c.Tier(Gear.Relic));
        Assert.True(c.LeaveSettlement().Done);

        // 4. Independent port (Kalinago) with Artifact waives 150 and completes city0.
        Assert.True(NationTests.Call(c, "kalinago").Done);
        var p4 = c.Purse;
        Assert.True(c.AskIndependentPortForLostCity().Done);
        Assert.Equal(p4, c.Purse);
        Assert.True(city0.Complete);

        // 5. Same independent port skips completed city0 and moves to city1; repeat on same city skipped!
        var city1 = c.LostCities[1];
        Assert.True(c.AskIndependentPortForLostCity().Done);
        Assert.Single(city1.Pieces);
        Assert.Contains("port:kalinago", city1.Informants);

        // 6. Committed contact grants a piece toward city1 (skips completed city0!).
        var contactCareer = AdvancePartnerToCrisis(NationTests.Start(19), "vale");
        var vale = PartnerOf(contactCareer, "vale");
        Assert.True(contactCareer.ChoosePartner(vale, "help").Done);
        Assert.True(contactCareer.ChoosePartner(vale, "commit").Done);
        contactCareer.LostCities[0].Discovered = true;
        contactCareer.LostCities[0].Pieces.AddRange([0, 1]);
        contactCareer.LostCities[0].Informants.AddRange(["port:kalinago", "port:miskitu"]);
        Assert.True(contactCareer.ChoosePartner(vale, "expedition-lead").Done);
        Assert.Single(contactCareer.LostCities[1].Pieces);
        Assert.Contains("contact:vale", contactCareer.LostCities[1].Informants);
    }

    [Fact]
    public void Criterion_183_6_Lost_city_catalog_ridge_vs_river_tradeoff_and_ceremony_replay()
    {
        var baseCareer = NationTests.Start(19);
        Assert.Equal(["Cíbola", "El Dorado", "The Lost Aztec City", "The Lost Incan City"],
            baseCareer.LostCities.Select(c => c.Name).ToArray());
        Assert.All(baseCareer.LostCities, c => Assert.False(string.IsNullOrWhiteSpace(c.Subtitle)));

        // Gather 2 fragments for Cíbola.
        var v1 = VisitSettlement(baseCareer, SettlementKind.Village);
        Assert.True(baseCareer.AskSettlementForLostCity(v1).Done);
        Assert.True(baseCareer.LeaveSettlement().Done);
        var v2 = VisitSettlement(baseCareer, SettlementKind.Village, exclude: v1);
        Assert.True(baseCareer.AskSettlementForLostCity(v2).Done);
        Assert.True(baseCareer.LeaveSettlement().Done);
        baseCareer.Stand(baseCareer.Rules.Chart.Aim(baseCareer.LostCities[0].Mark), 0);

        // Matched copy A: Ridge (1.5 days, 0 provisions).
        var ridge = Reload(baseCareer);
        var ridgeDay = ridge.Day;
        var ridgeFood = ridge.Company.Cargo[Good.Provisions];
        Assert.True(ridge.SearchCityApproach(ridge.LostCities[0], ridge.LostCities[0].Mark, followRidge: true).Done);
        Assert.Equal(1.5, ridge.Day - ridgeDay, 6);
        Assert.True(ridge.Company.Cargo[Good.Provisions] > ridgeFood - 0.5); // no 1-ton expedition charge
        var ridgeCeremony = Reload(ridge).Ceremonies.Single(c => c.Kind == CeremonyKind.LostCity);
        Assert.Contains("Cíbola", ridgeCeremony.Title);
        Assert.Contains(ridgeCeremony.Lines, l => l.Contains("followed the ridge", StringComparison.Ordinal));
        Assert.Contains(ridgeCeremony.Lines, l => l.Contains("12,000", StringComparison.Ordinal));
        Assert.Contains("2 local-informant", ridge.AchievementRecaps().Single(r => r.Title == "Cíbola").Detail);

        // Matched copy B: River (1.0 day, 1 ton provisions; negative control blocked if < 1 ton).
        var noFood = Reload(baseCareer);
        noFood.Company.Cargo[Good.Provisions] = 0.5;
        Assert.False(noFood.SearchCityApproach(noFood.LostCities[0], noFood.LostCities[0].Mark, followRidge: false).Done);

        var river = Reload(baseCareer);
        var riverDay = river.Day;
        var riverFood = river.Company.Cargo[Good.Provisions];
        Assert.True(river.SearchCityApproach(river.LostCities[0], river.LostCities[0].Mark, followRidge: false).Done);
        Assert.Equal(1.0, river.Day - riverDay, 6);
        Assert.True(riverFood - river.Company.Cargo[Good.Provisions] >= 1.0);
        var riverCeremony = Reload(river).Ceremonies.Single(c => c.Kind == CeremonyKind.LostCity);
        Assert.Contains(riverCeremony.Lines, l => l.Contains("followed the river", StringComparison.Ordinal));
    }

    [Fact]
    public void Criterion_183_7_All_four_lost_cities_payouts_and_two_finds_shared_fame_cap()
    {
        var c = NationTests.Start(19);
        int[] expectedRewards = [12000, 13500, 14000, 15000];
        Assert.True(c.LeavePort().Done);
        for (var i = 0; i < 4; i++)
        {
            var city = c.LostCities[i];
            city.Pieces.AddRange([0, 1, 2, 3]);
            city.Informants.AddRange(["a", "b", "c", "d"]);
            c.Stand(c.Rules.Chart.Aim(city.Mark), 0);
            var chestBefore = c.Company.Chest;
            var fameBefore = c.Fame.Single(f => f.Source == "Treasure and legends").Earned;
            Assert.True(c.SearchCityApproach(city, city.Mark, followRidge: true).Done);
            Assert.Equal(expectedRewards[i], c.Company.Chest - chestBefore);
            var fameAfter = c.Fame.Single(f => f.Source == "Treasure and legends").Earned;
            Assert.Equal(2.0 / TreasureHunt.Count * 10.0, fameAfter - fameBefore, 5);
            // Negative control: retry cannot credit gold or fame again.
            Assert.False(c.SearchCityApproach(city, city.Mark, followRidge: true).Done);
            Assert.Equal(chestBefore + expectedRewards[i], c.Company.Chest);
            Assert.Equal(fameAfter, c.Fame.Single(f => f.Source == "Treasure and legends").Earned, 6);
        }

        // Cap check: solving all treasures plus 4 cities never exceeds weight 10 (at 1.0x Able Seaman).
        foreach (var h in c.State.Treasures) h.Solved = true;
        Assert.Equal(10.0, c.Fame.Single(f => f.Source == "Treasure and legends").Earned, 6);
    }

    // ==================== ISSUE #184 (3 criteria) ====================

    [Fact]
    public void Criterion_184_1_Sea_legends_independent_of_lost_cities_subscribers_and_rival_caches()
    {
        var c = NationTests.Start(23);
        Assert.False(c.LegendsAvailable);
        // Solve the first ordinary treasure chart to unlock all 4 sea legends.
        var first = c.State.Treasures[0];
        Assert.True(c.MatchTreasure(first, first.Mark).Done);
        Assert.True(c.LeavePort().Done);
        c.Stand(c.Rules.Chart.Aim(first.Mark), 0);
        Assert.True(c.RecoverTreasure(first).Done);
        Assert.True(c.LegendsAvailable);

        // Complete all 5 chapters of legend 0 and answer its mystery.
        foreach (var chapter in c.State.Treasures.Where(h => h.Legend == 0))
        {
            Assert.True(c.HasChart(chapter));
            Assert.True(c.MatchTreasure(chapter, chapter.Mark).Done);
            c.Stand(c.Rules.Chart.Aim(chapter.Mark), 0);
            Assert.True(c.RecoverTreasure(chapter).Done);
        }
        var tale = SeaLegends.All[0];
        var wrongAnswer = (tale.Answer + 1) % tale.Answers.Length;
        Assert.False(c.AnswerLegend(0, wrongAnswer).Done); // negative control
        var chestBefore = c.Company.Chest;
        Assert.True(c.AnswerLegend(0, tale.Answer).Done);
        Assert.Equal(chestBefore + Career.LegendReward, c.Company.Chest);
        Assert.False(c.AnswerLegend(0, tale.Answer).Done);

        // Independence check: Lost Cities, Subscribers, and Rival Caches are completely unaffected.
        Assert.False(c.Investigating);
        Assert.All(c.LostCities, city => Assert.False(city.Discovered));
        Assert.All(c.RivalCaches, cache => Assert.False(cache.Hunt.Solved));
    }

    [Fact]
    public void Criterion_184_2_Wreck_18_degree_stations_quarter_day_casts_half_day_dive_and_4_hands_gate()
    {
        var c = NationTests.Start(23);
        var wreck = c.State.Treasures.Single(t => t.Id == 1);
        Assert.True(wreck.AtSea);
        Assert.True(c.MatchTreasure(wreck, wreck.Mark).Done);
        Assert.True(c.LeavePort().Done);
        c.World.Weather!.Restore(new WeatherState(.32, 1000, null));
        c.Stand(c.Rules.Chart.Aim(wreck.Mark), 0);

        Assert.False(c.SoundWreck(wreck, DiveSite.One).Done); // negative control: bearings first
        var day0 = c.Day;
        Assert.True(c.TakeWreckBearings(wreck).Done);
        Assert.Equal(0.25, c.Day - day0, 6);

        var stations = c.SalvageSites(wreck).ToArray();
        Assert.Equal(4, stations.Length);
        for (var i = 0; i < 3; i++)
            Assert.Equal(18, (stations[i + 1].Bearing - stations[i].Bearing + 360) % 360);

        // Negative control: cannot dive an unsounded station.
        Assert.False(c.DiveWreck(wreck, DiveSite.One).Done);

        foreach (var st in stations)
        {
            var beforeCast = c.Day;
            var cast = c.SoundWreck(wreck, st.Site);
            Assert.True(cast.Done);
            Assert.Equal(0.25, c.Day - beforeCast, 6);
            Assert.Contains("fathoms over", cast.Text);
        }

        var clue = c.WreckClue(wreck);
        var sounded = c.SalvageSites(wreck).ToArray();
        var correct = sounded.Single(s => s.Fathoms == clue.Fathoms && s.Bottom == clue.Trace
            && (s.Bearing - clue.First + 360) % 360 <= (clue.Last - clue.First + 360) % 360);

        // Negative control: MinCrew + 3 hands explains why 4 spare hands are needed.
        c.Player.Fit(crew: c.Flagship.MinCrew + 3);
        var shortMsg = c.CannotDiveWreck(wreck, correct.Site);
        Assert.NotNull(shortMsg);
        Assert.Contains("four spare hands", shortMsg, StringComparison.OrdinalIgnoreCase);
        Assert.False(c.DiveWreck(wreck, correct.Site).Done);

        c.Player.Fit(crew: c.Flagship.MinCrew + 4);
        var beforeDive = c.Day;
        Assert.True(c.DiveWreck(wreck, correct.Site).Done);
        Assert.Equal(0.5, c.Day - beforeDive, 6);
    }

    [Fact]
    public void Criterion_184_3_Expiring_wreck_monthly_twelfth_decay_360_day_cutoff_and_single_saved_payout()
    {
        var c = NationTests.Start(7);
        var wreckDate = new DateOnly(1715, 7, 31);
        void JumpTo(Career target, DateOnly date)
        {
            var elapsed = date.DayNumber - Career.OpeningDate(target.StartYear).DayNumber;
            target.World.Skip(elapsed - target.Day);
            target.State.Calendar = (long)target.Day;
            target.State.Moved = target.Day;
        }

        JumpTo(c, wreckDate.AddDays(-1));
        Assert.Null(c.State.FleetWreck);
        c.Pass(1);
        var wreck = Assert.IsType<TreasureHunt>(c.State.FleetWreck);
        var opening = c.TreasureValue(wreck);
        Assert.Equal(12000, opening);

        // Day 29: still opening; Day 30: -1/12; Day 60: -2/12; Day 359: -11/12; Day 360: 0 (expired!).
        JumpTo(c, wreckDate.AddDays(29));
        Assert.Equal(opening, c.TreasureValue(wreck));
        JumpTo(c, wreckDate.AddDays(30));
        Assert.Equal(opening - opening / 12, c.TreasureValue(wreck));
        JumpTo(c, wreckDate.AddDays(60));
        var at60 = c.TreasureValue(wreck);
        Assert.Equal(opening - 2 * (opening / 12), at60);

        var expiring = Reload(c);
        JumpTo(expiring, wreckDate.AddDays(359));
        Assert.Equal(opening - 11 * (opening / 12), expiring.TreasureValue(expiring.State.FleetWreck!));
        JumpTo(expiring, wreckDate.AddDays(360));
        Assert.Equal(0, expiring.TreasureValue(expiring.State.FleetWreck!));
        Assert.DoesNotContain(expiring.TreasureCourses, h => h.Id == wreck.Id);
        Assert.NotNull(expiring.WreckWindow(expiring.State.FleetWreck!));

        // Recover at day 60, reload, advance past day 360: actual paid amount preserved once!
        Assert.True(c.LeavePort().Done);
        c.World.Weather!.Restore(new WeatherState(.32, 1000, null));
        c.Stand(c.Rules.Chart.Aim(wreck.Mark), 0);
        Assert.True(c.TakeWreckBearings(wreck).Done);
        foreach (var st in c.SalvageSites(wreck).ToArray()) Assert.True(c.SoundWreck(wreck, st.Site).Done);
        var clue = c.WreckClue(wreck);
        var site = c.SalvageSites(wreck).Single(s => s.Fathoms == clue.Fathoms && s.Bottom == clue.Trace
            && (s.Bearing - clue.First + 360) % 360 <= (clue.Last - clue.First + 360) % 360).Site;
        var chestBefore = c.Company.Chest;
        Assert.True(c.DiveWreck(wreck, site).Done);
        Assert.Equal(at60, c.Company.Chest - chestBefore);

        var reloaded = Reload(c);
        JumpTo(reloaded, wreckDate.AddDays(400));
        Assert.Equal(at60, reloaded.State.FleetWreck!.SalvagedPesos);
        Assert.Equal(at60, reloaded.TreasureValue(reloaded.State.FleetWreck));
        Assert.False(reloaded.DiveWreck(reloaded.State.FleetWreck, site).Done);
    }

    // ==================== ISSUE #185 (2 criteria) ====================

    [Fact]
    public void Criterion_185_1_Hideout_founding_services_and_single_purse_inventory_updates()
    {
        // Negative control: protected savings cannot fund cove founding!
        var lockedFunds = NationTests.Start(7);
        lockedFunds.Company.Fortune = 1000;
        lockedFunds.Company.ProtectedSavings = 700; // only 300 spendable < 600
        Assert.True(lockedFunds.LeavePort().Done);
        lockedFunds.Stand(lockedFunds.Rules.Chart.Aim(Career.Coves[0].Mark), 0);
        Assert.False(lockedFunds.FoundHideout(Career.Coves[0]).Done);

        var c = ClaimHideout(7);
        var reloaded = Reload(c);
        Assert.Equal(Career.Coves[0], reloaded.HomeCove);
        Assert.True(reloaded.VisitHideout().Done);

        // Upgrades deduct spendable fortune once each.
        foreach (var b in Enum.GetValues<HideoutBuilding>())
        {
            var cost = reloaded.HideoutUpgradeCost(b);
            var fortuneBefore = reloaded.Company.Fortune;
            Assert.True(reloaded.UpgradeHideout(b).Done);
            Assert.Equal(fortuneBefore - cost, reloaded.Company.Fortune);
            Assert.Equal(1, reloaded.HideoutLevel(b));
        }

        // Storehouse gold & cargo transactions update purse/inventory once.
        reloaded.Company.Chest = 500;
        reloaded.Company.Cargo[Good.Sugar] = 5;
        Assert.True(reloaded.StoreHideoutGold(300).Done);
        Assert.Equal(200, reloaded.Company.Chest);
        Assert.Equal(300, reloaded.State.Hideout.Gold);
        Assert.True(reloaded.StoreHideoutGood(Good.Sugar, 3).Done);
        Assert.Equal(2, reloaded.Company.Cargo[Good.Sugar]);
        Assert.Equal(3, reloaded.State.Hideout.Goods[Good.Sugar]);

        // Repair updates purse once and restores flagship.
        reloaded.Player.Fit(hull: 0.7, sails: 0.8);
        var repairCost = reloaded.HideoutRepairCost;
        var purseBefore = reloaded.Purse;
        Assert.True(reloaded.RepairAtHideout().Done);
        Assert.Equal(purseBefore - repairCost, reloaded.Purse);
        Assert.Equal(1.0, reloaded.Player.Hull, 6);
        Assert.NotNull(reloaded.CannotRepairAtHideout); // sound flagship cannot repair again

        // Tavern recruits and rumours work once.
        Assert.True(reloaded.HearHideoutRumours().Done);
        Assert.False(reloaded.HearHideoutRumours().Done); // once per day
        Assert.True(Reload(reloaded).State.Hideout.Gold == 300);
    }

    [Fact]
    public void Criterion_185_2_Hideout_raid_timing_defense_win_and_loss_consequences_persist_across_reload()
    {
        var baseCove = ClaimHideout(7);
        baseCove.State.Hideout.Storehouse = 2;
        baseCove.State.Hideout.Lookout = 2;
        baseCove.State.Hideout.Gold = 1000;
        baseCove.State.Hideout.Goods[Good.Logwood] = 12;
        baseCove.State.Hideout.Exposure = 80;
        baseCove.Player.Fit(crew: baseCove.BerthLimit);
        StageRaidPatrol(baseCove, guns: 15);
        baseCove.Pass(1);

        var raid = Assert.IsType<HideoutRaid>(baseCove.Raid);
        Assert.True(raid.Due > baseCove.Day);
        Assert.True(baseCove.HereDefence > baseCove.HideoutDefence);
        Assert.NotEmpty(baseCove.HideoutLookout());
        Assert.Equal(2, baseCove.HideoutRaidChoices().Count);

        // Branch A: successful defense -> stores intact, LastRaidOutcome records victory & persists across reload!
        var winCopy = Reload(baseCove);
        Assert.True(winCopy.VisitHideout().Done);
        Assert.True(winCopy.ChooseHideoutRaid("defend").Done);
        var winLoaded = Reload(winCopy);
        Assert.Null(winLoaded.Raid);
        Assert.Equal(1000, winLoaded.State.Hideout.Gold);
        Assert.Equal(12, winLoaded.State.Hideout.Goods[Good.Logwood]);
        Assert.Equal(2, winLoaded.State.Hideout.Storehouse);
        Assert.Contains("drove off", winLoaded.State.Hideout.LastRaidOutcome!, StringComparison.OrdinalIgnoreCase);

        // Branch B: loss (unattended raid while away) -> gold/goods/building reduced, LastRaidOutcome persisted on next visit & reload!
        var lossCopy = Reload(baseCove);
        StageRaidPatrol(lossCopy, guns: 22);
        Assert.True(NationTests.Call(lossCopy, "tortuga").Done);
        Assert.False(lossCopy.ChooseHideoutRaid("defend").Done); // negative control: cannot defend from Tortuga
        while (lossCopy.Day < raid.Due) lossCopy.Pass(0.5);
        var lossLoaded = Reload(lossCopy);
        Assert.Null(lossLoaded.Raid);
        Assert.Equal(550, lossLoaded.State.Hideout.Gold);
        Assert.Equal(6, lossLoaded.State.Hideout.Goods[Good.Logwood]);
        Assert.Equal(1, lossLoaded.State.Hideout.Storehouse);
        Assert.Contains("broke through", lossLoaded.State.Hideout.LastRaidOutcome!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("storehouse lost a level", lossLoaded.State.Hideout.LastRaidOutcome!, StringComparison.OrdinalIgnoreCase);

        // Fault control: tampered LastRaidOutcome with no HomeCove fails validation.
        var tampered = NationTests.Start(7);
        tampered.State.Hideout.LastRaidOutcome = "bogus";
        Assert.Throws<DataFileException>(() => Reload(tampered, "tampered hideout outcome"));
    }

    // ==================== ISSUE #186 (4 criteria) ====================

    [Fact]
    public void Criterion_186_1_Sword_tiers_add_5_and_10_points_to_Strike_before_caps_and_match_Sea_chest_text()
    {
        var baseSit = new FaceOffSituation("Rival", FaceOffTemperament.Proud, true, 0);
        double StrikeChance(int tier, double advantage = 0) =>
            new FaceOff(baseSit with { SwordTier = tier, Advantage = advantage }, 10)
                .Now!.Choices.Single(c => c.Key == "strike").Chance!.Value;

        Assert.Equal(0.05, StrikeChance(1) - StrikeChance(0), 6);
        Assert.Equal(0.10, StrikeChance(2) - StrikeChance(0), 6);
        // Bluff/Bargain unaffected.
        Assert.Equal(
            new FaceOff(baseSit with { SwordTier = 0 }, 10).Now!.Choices.Single(c => c.Key == "bluff").Chance,
            new FaceOff(baseSit with { SwordTier = 2 }, 10).Now!.Choices.Single(c => c.Key == "bluff").Chance);
        // Normal upper cap (0.95) still applies after sword bonus.
        var high = new FaceOff(new FaceOffSituation("Rival", FaceOffTemperament.Calculating, true, 0.19, SwordTier: 2), 10);
        Assert.Equal(0.95, high.Now!.Choices.Single(c => c.Key == "strike").Chance!.Value, 6);
        // Sea chest text describes actual circumstance.
        Assert.Contains("+5 points to Strike in a face-off before caps", Career.GearEffect(Gear.Sword, 1));
        Assert.Contains("+10 points to Strike in a face-off before caps", Career.GearEffect(Gear.Sword, 2));
    }

    [Fact]
    public void Criterion_186_2_Pistol_tiers_add_7_and_14_points_to_opening_Strike_only()
    {
        var baseSit = new FaceOffSituation("Rival", FaceOffTemperament.Proud, true, 0);
        var f0 = new FaceOff(baseSit with { PistolTier = 0 }, 10);
        var f1 = new FaceOff(baseSit with { PistolTier = 1 }, 10);
        var f2 = new FaceOff(baseSit with { PistolTier = 2 }, 10);
        double Strike(FaceOff f) => f.Now!.Choices.Single(c => c.Key == "strike").Chance!.Value;

        Assert.Equal(0.07, Strike(f1) - Strike(f0), 6);
        Assert.Equal(0.14, Strike(f2) - Strike(f0), 6);

        // Open with Bargain instead: later Strike receives 0 pistol bonus.
        f0.Choose("bargain");
        f1.Choose("bargain");
        f2.Choose("bargain");
        Assert.Equal(Strike(f0), Strike(f1), 6);
        Assert.Equal(Strike(f0), Strike(f2), 6);
    }

    [Fact]
    public void Criterion_186_3_Armor_tiers_prevent_wounds_across_25_and_50_percent_thresholds_while_crew_casualties_unchanged()
    {
        // Find deterministic seeds where Exchange 1 Strike loses and protection roll falls in <0.25, [0.25,0.50), and >=0.50.
        ulong? below25 = null, between25And50 = null, above50 = null;
        var baseSit = new FaceOffSituation("Rival", FaceOffTemperament.Vain, true, -0.19, DifficultyPressure: 0.10);
        for (ulong seed = 1; seed <= 500 && (below25 is null || between25And50 is null || above50 is null); seed++)
        {
            var probe = new FaceOff(baseSit, seed);
            probe.Choose("strike");
            if (probe.Lost != 1) continue; // must be a lost Strike!
            var roll = new SimRandom(seed ^ 0x94D049BB133111EBUL).NextDouble();
            if (roll < 0.25 && below25 is null) below25 = seed;
            else if (roll is >= 0.25 and < 0.50 && between25And50 is null) between25And50 = seed;
            else if (roll >= 0.50 && above50 is null) above50 = seed;
        }
        Assert.NotNull(below25);
        Assert.NotNull(between25And50);
        Assert.NotNull(above50);

        bool WoundedOnFirstLostStrike(ulong seed, int armorTier)
        {
            var f = new FaceOff(baseSit with { ArmorTier = armorTier }, seed);
            f.Choose("strike");
            // Force a second exchange outcome (non-Strike so only exchange 1 determines Wounded!)
            while (f.Result is null) f.Choose(f.Won == 2 ? "deal" : "bluff");
            return f.Result.Wounded;
        }

        // Roll < 0.25: Tier 0 wounds, Tier 1 & Tier 2 prevent.
        Assert.True(WoundedOnFirstLostStrike(below25!.Value, 0));
        Assert.False(WoundedOnFirstLostStrike(below25.Value, 1));
        Assert.False(WoundedOnFirstLostStrike(below25.Value, 2));

        // Roll in [0.25, 0.50): Tier 0 & Tier 1 wound, Tier 2 prevents.
        Assert.True(WoundedOnFirstLostStrike(between25And50!.Value, 0));
        Assert.True(WoundedOnFirstLostStrike(between25And50.Value, 1));
        Assert.False(WoundedOnFirstLostStrike(between25And50.Value, 2));

        // Roll >= 0.50: all tiers wound.
        Assert.True(WoundedOnFirstLostStrike(above50!.Value, 0));
        Assert.True(WoundedOnFirstLostStrike(above50.Value, 1));
        Assert.True(WoundedOnFirstLostStrike(above50.Value, 2));

        // Crew casualties in boarding are unchanged by Armor tier.
        var losses = new[] { 0, 1, 2 }.Select(tier =>
        {
            var c = NationTests.Start(11);
            c.State.Equipment[Gear.Armor] = tier;
            var board = new Boarding(new BoardingSituation
            {
                Name = "Test", Story = "Test",
                Yours = new BoardingSide { Crew = 40, Morale = 3, Officers = c.BoardingStrength, Condition = 1, Guns = 8 },
                Theirs = new BoardingSide { Crew = 40, Morale = 3, Officers = 1, Condition = 1, Guns = 8 },
                Hidden = false, Trust = 0.5, Fear = 0.5, Suspicion = 0,
            }, c.Rules.Boarding, 77);
            board.Choose("broadside");
            board.Choose("all");
            if (board.Now is not null) board.Choose("press");
            return board.Result!.YourLosses;
        }).ToArray();
        Assert.Equal(losses[0], losses[1]);
        Assert.Equal(losses[0], losses[2]);
    }

    [Fact]
    public void Criterion_186_4_Jacket_tiers_add_4_and_8_points_when_switching_to_Strike_only()
    {
        var baseSit = new FaceOffSituation("Rival", FaceOffTemperament.Proud, true, 0);
        double Strike(FaceOff f) => f.Now!.Choices.Single(c => c.Key == "strike").Chance!.Value;

        // Opening Strike: 0 jacket bonus.
        var open0 = new FaceOff(baseSit with { JacketTier = 0 }, 10);
        var open1 = new FaceOff(baseSit with { JacketTier = 1 }, 10);
        var open2 = new FaceOff(baseSit with { JacketTier = 2 }, 10);
        Assert.Equal(Strike(open0), Strike(open1), 6);
        Assert.Equal(Strike(open0), Strike(open2), 6);

        // Repeating Strike consecutively: 0 jacket bonus.
        open0.Choose("strike");
        open1.Choose("strike");
        open2.Choose("strike");
        Assert.Equal(Strike(open0), Strike(open1), 6);
        Assert.Equal(Strike(open0), Strike(open2), 6);

        // Switching from Bargain to Strike: exact +4 and +8 points!
        var sw0 = new FaceOff(baseSit with { JacketTier = 0 }, 10);
        var sw1 = new FaceOff(baseSit with { JacketTier = 1 }, 10);
        var sw2 = new FaceOff(baseSit with { JacketTier = 2 }, 10);
        sw0.Choose("bargain");
        sw1.Choose("bargain");
        sw2.Choose("bargain");
        Assert.Equal(0.04, Strike(sw1) - Strike(sw0), 6);
        Assert.Equal(0.08, Strike(sw2) - Strike(sw0), 6);
    }

    // ==================== ISSUE #187 (7 criteria) ====================

    [Fact]
    public void Criterion_187_1_Sea_chest_tiers_rule_effects_encyclopedia_links_and_trading_persistence()
    {
        var c = NationTests.Start(7);
        c.Company.Fortune += 20_000;
        Assert.Empty(c.State.Equipment);

        var book = EncyclopediaBook.Build(c.Rules);
        Assert.NotNull(book.Find("gear:guide"));
        foreach (var kind in Enum.GetValues<Gear>())
        {
            for (var tier = 1; tier <= 2; tier++)
            {
                var article = book.Find($"gear:{kind.ToString().ToLowerInvariant()}:{tier}");
                Assert.NotNull(article);
                Assert.Equal(Career.GearName(kind, tier), article!.Title);
                Assert.Contains(Career.GearEffect(kind, tier), article.Paragraphs);
            }
        }

        // Buy Tier 1 and Tier 2 from trading view, verify quotes, save/reload, and negative control when broke.
        var offer1 = c.GearOffers().First();
        var broke = Reload(c);
        broke.Company.Chest = 0;
        broke.Company.Fortune = 0;
        Assert.False(broke.BuyGear(offer1).Done);

        var purseBefore = c.Purse;
        Assert.True(c.BuyGear(offer1).Done);
        Assert.Equal(offer1.Price, purseBefore - c.Purse);
        Assert.False(c.BuyGear(offer1).Done); // stale offer rejected
        var after1 = Reload(c);
        Assert.Equal(1, after1.Tier(offer1.Kind));

        var offer2 = after1.GearOffers().Single(o => o.Kind == offer1.Kind);
        Assert.Equal(2, offer2.Tier);
        Assert.Equal(offer1.Price * 3, offer2.Price);
        Assert.True(after1.BuyGear(offer2).Done);
        var after2 = Reload(after1);
        Assert.Equal(2, after2.Tier(offer1.Kind));
        Assert.DoesNotContain(after2.GearOffers(), o => o.Kind == offer1.Kind);
    }

    [Fact]
    public void Criterion_187_2_Spyglass_20_and_40_percent_visibility_and_Rutter_settlement_charting()
    {
        var baseCareer = NationTests.Start(7);
        Assert.True(baseCareer.LeavePort().Done);
        baseCareer.World.Weather!.Restore(new WeatherState(.32, 1000, null));
        baseCareer.Step();
        var baseSight = baseCareer.Sight;

        var g1 = Reload(baseCareer);
        g1.State.Equipment[Gear.Spyglass] = 1;
        g1.World.Weather!.Restore(new WeatherState(.32, 1000, null));
        var g2 = Reload(baseCareer);
        g2.State.Equipment[Gear.Spyglass] = 2;
        g2.World.Weather!.Restore(new WeatherState(.32, 1000, null));

        Assert.Equal(1.2, g1.Sight / baseSight, 6);
        Assert.Equal(1.4, g2.Sight / baseSight, 6);

        // Actual target visibility at boundary distances (1.1× baseSight and 1.3× baseSight).
        bool SeesAt(Career career, double range)
        {
            var openWater = new Vec2(4300, 1230);
            career.Player.MoveTo(openWater, 90, 5);
            var ship = career.World.AddShip(career.Rules.Ships["merchantman"], openWater + new Vec2(range, 0), 90, "merchantman");
            return career.VisibleToLookout(ship);
        }
        Assert.False(SeesAt(Reload(baseCareer), baseSight * 1.1));
        Assert.True(SeesAt(Reload(g1), baseSight * 1.1));
        Assert.False(SeesAt(Reload(g1), baseSight * 1.3));
        Assert.True(SeesAt(Reload(g2), baseSight * 1.3));

        // Rutters: Tier 0 sees nearby only; Tier 1 (Dutch) exposes distant European; Tier 2 (Spanish) exposes all 4 kinds.
        var rutter = NationTests.Start(7);
        Assert.True(rutter.LeavePort().Done);
        var distantByKind = Enum.GetValues<SettlementKind>().ToDictionary(kind => kind, kind =>
            rutter.Settlements.First(s => s.Kind == kind && !s.Discovered &&
                (rutter.Rules.Chart.Marks[s.Mark].Spot() - rutter.Player.Position).Length > rutter.Sight &&
                (rutter.Rules.Chart.Aim(s.Mark) - rutter.Player.Position).Length > rutter.Sight));

        Assert.All(distantByKind.Values, s => Assert.False(rutter.HasSettlementOnChart(s)));
        rutter.State.Equipment[Gear.Rutter] = 1;
        Assert.True(rutter.HasSettlementOnChart(distantByKind[SettlementKind.European]));
        Assert.False(rutter.HasSettlementOnChart(distantByKind[SettlementKind.Mission]));
        Assert.False(rutter.HasSettlementOnChart(distantByKind[SettlementKind.Haven]));
        Assert.False(rutter.HasSettlementOnChart(distantByKind[SettlementKind.Village]));

        rutter.State.Equipment[Gear.Rutter] = 2;
        Assert.All(distantByKind.Values, s => Assert.True(rutter.HasSettlementOnChart(s)));

        // Nearby settlement visibility remains intact without any rutter.
        rutter.State.Equipment.Remove(Gear.Rutter);
        var nearby = distantByKind[SettlementKind.Mission];
        rutter.Stand(rutter.Rules.Chart.Aim(nearby.Mark), 0);
        Assert.True(rutter.HasSettlementOnChart(nearby));
    }

    [Fact]
    public void Criterion_187_3_Barometer_5_and_10_percent_storm_safe_edges_and_Instrument_15_and_30_percent_morale_relief()
    {
        bool[] HarmedAt(int barometerTier)
        {
            var c = NationTests.Start(7);
            c.State.Equipment[Gear.Barometer] = barometerTier;
            Assert.True(c.LeavePort().Done);
            c.Step();
            var w = c.World.Weather!;
            var pos = c.Player.Position;
            const double radius = 400;
            w.Brew(pos, radius, 60);
            var band = w.Tuning.StormCore;
            return new[] { 0.0, band - 0.08, band - 0.03 }
                .Select(f => w.HarmAt(pos + new Vec2(radius * f, 0), c.World.StormEdgeAllowance) > 0)
                .ToArray();
        }

        Assert.Equal([true, true, true], HarmedAt(0));
        Assert.Equal([true, true, false], HarmedAt(1)); // 5% safe edge
        Assert.Equal([true, false, false], HarmedAt(2)); // 10% safe edge; center still hazardous!

        // Instrument: 15% and 30% reduction to low-share discontent; hunger & grief preserved; 0 when shares sufficient.
        double[] ReliefPct = [0, 15, 30];
        for (var tier = 0; tier <= 2; tier++)
        {
            var c = NationTests.Start(7);
            if (tier > 0) c.State.Equipment[Gear.Instrument] = tier;
            c.Company.Began = -120;
            c.Company.Grief = 13;
            c.Company.Hungry = 2;
            var causes = c.MoraleCauses;
            var debt = -causes.Single(x => x.Why.StartsWith("Each man has only", StringComparison.Ordinal)).Points;
            var relief = causes.Where(x => x.Why.Contains("fiddle", StringComparison.OrdinalIgnoreCase)
                || x.Why.Contains("concertina", StringComparison.OrdinalIgnoreCase)).Sum(x => x.Points);
            Assert.Equal(ReliefPct[tier], Math.Round(relief / debt * 100));
            Assert.Contains(causes, x => x.Why.Contains("mourn", StringComparison.OrdinalIgnoreCase) && x.Points < 0);
            Assert.Contains(causes, x => x.Why.Contains("hungry", StringComparison.OrdinalIgnoreCase) && x.Points < 0);

            // Negative control: when plunder exceeds expectations, instrument adds no bonus.
            c.Company.Chest = 200_000;
            Assert.DoesNotContain(c.MoraleCauses, x => x.Why.Contains("fiddle", StringComparison.OrdinalIgnoreCase)
                || x.Why.Contains("concertina", StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public void Criterion_187_4_Disguise_cover_and_reluctant_merchant_plus_Artifact_Relic_margins_and_mission_quotes()
    {
        // 1. Disguise: reluctant merchant access + merchant cover exposure (-7 / -14 pts) + 3t provisions at 25% / 15% / 5% markup.
        var c0 = NationTests.Start(7);
        Assert.True(NationTests.Call(c0, "antigua").Done);
        c0.State.Ports["antigua"].Heat = 12;
        Assert.NotNull(c0.MerchantRefusal("antigua"));
        c0.State.Equipment[Gear.Disguise] = 1;
        Assert.Null(c0.MerchantRefusal("antigua"));

        var coverBase = NationTests.Start(7);
        Assert.True(NationTests.Call(coverBase, "havana").Done);
        Assert.True(coverBase.LeavePort().Done);
        coverBase.State.Standing[Nation.Spain] = -90;
        var exp0 = coverBase.PlanCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None)!.Exposure;
        coverBase.State.Equipment[Gear.Disguise] = 1;
        var exp1 = coverBase.PlanCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None)!.Exposure;
        coverBase.State.Equipment[Gear.Disguise] = 2;
        var exp2 = coverBase.PlanCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None)!.Exposure;
        Assert.Equal(0.07, exp0 - exp1, 6);
        Assert.Equal(0.14, exp0 - exp2, 6);

        // Provisions markup & 3-ton cap under merchant cover.
        double[] expectedMarkups = [1.25, 1.15, 1.05];
        for (var tier = 0; tier <= 2; tier++)
        {
            var cov = NationTests.Start(19);
            cov.Company.Fortune += 2000;
            Assert.True(NationTests.Call(cov, "havana").Done);
            Assert.True(cov.LeavePort().Done);
            cov.State.Standing[Nation.Spain] = -90;
            if (tier > 0) cov.State.Equipment[Gear.Disguise] = tier;
            for (var attempt = 0; attempt < 10 && cov.CoverPort is null; attempt++)
            {
                cov.EnterUnderCover(ShoreCover.Merchant, ShoreWatch.Night, ShoreBribe.Generous, ShorePassage.BackLane);
                if (cov.ArrestAshore is not null) Assert.True(cov.ResolveArrest(ArrestChoice.Wait).Done);
            }
            Assert.Equal("havana", cov.CoverPort);
            var basePrice = cov.Ask("havana", Good.Provisions).Buy;
            var quote = cov.QuoteCoverProvisions()!;
            Assert.Equal(Math.Ceiling(basePrice * expectedMarkups[tier]), quote.Cost);
            for (var ton = 0; ton < 3; ton++) Assert.True(cov.BuyCoverProvisions().Done);
            Assert.False(cov.BuyCoverProvisions().Done); // 4th ton blocked!
        }

        // 2. Artifact & Relic residual margin cuts (20% / 40%), map gift waiver, and mission 90/0 & 110/0 quotes.
        var art = NationTests.Start(7);
        var village = VisitSettlement(art, SettlementKind.Village);
        var vBuy0 = art.QuoteSettlement(village, village.Staple).Buy;
        var vSell0 = art.QuoteSettlement(village, village.Staple).Sell;
        var basePays = art.Rules.Data.Trade.Pays;
        art.State.Equipment[Gear.Artifact] = 1;
        var vSell1 = art.QuoteSettlement(village, village.Staple).Sell;
        art.State.Equipment[Gear.Artifact] = 2;
        var vSell2 = art.QuoteSettlement(village, village.Staple).Sell;
        Assert.Equal((basePays + (1 - basePays) * 0.20) / basePays, vSell1 / vSell0, 6);
        Assert.Equal((basePays + (1 - basePays) * 0.40) / basePays, vSell2 / vSell0, 6);
        Assert.Equal(0, art.LostCityInformantCost(mission: false));

        var rel = NationTests.Start(7);
        var mission = VisitSettlement(rel, SettlementKind.Mission);
        var mSell0 = rel.QuoteSettlement(mission, mission.Staple).Sell;
        Assert.Equal(180, rel.AbbotIntercedeCost);
        Assert.Equal(220, rel.AmnestyVoyageCost);
        Assert.Equal(150, rel.LostCityInformantCost(mission: true));

        rel.State.Equipment[Gear.Relic] = 1;
        Assert.Equal((basePays + (1 - basePays) * 0.20) / basePays, rel.QuoteSettlement(mission, mission.Staple).Sell / mSell0, 6);
        Assert.Equal(90, rel.AbbotIntercedeCost);
        Assert.Equal(110, rel.AmnestyVoyageCost);
        Assert.Equal(0, rel.LostCityInformantCost(mission: true));

        rel.State.Equipment[Gear.Relic] = 2;
        Assert.Equal((basePays + (1 - basePays) * 0.40) / basePays, rel.QuoteSettlement(mission, mission.Staple).Sell / mSell0, 6);
        Assert.Equal(0, rel.AbbotIntercedeCost);
        Assert.Equal(0, rel.AmnestyVoyageCost);
        Assert.Equal(0, rel.LostCityInformantCost(mission: true));
    }

    [Fact]
    public void Criterion_187_5_Medicine_1_25_and_1_5_recovery_multipliers_and_unchanged_retirement_calendar()
    {
        var rates = new double[3];
        var days = new int[3];
        var deadlines = new DateOnly[3];
        for (var tier = 0; tier <= 2; tier++)
        {
            var c = new Career(GameData.Rules, 7, profile: new CaptainProfile(Gender.Woman, 0, Nation.England, Specialty.Medicine));
            c.Company.Fortune += 5000;
            OfficerTests.Hire(c, Job.Surgeon);
            if (tier > 0) c.State.Equipment[Gear.Medicine] = tier;
            c.State.Wound = 30;
            rates[tier] = c.WoundRecoveryRate;
            days[tier] = c.WoundDays;
            deadlines[tier] = Career.LastDayFor(c.StartYear);
        }

        Assert.Equal(1.25, rates[1] / rates[0], 6);
        Assert.Equal(1.50, rates[2] / rates[0], 6);
        Assert.True(days[2] < days[1] && days[1] < days[0]);
        Assert.Equal(deadlines[0], deadlines[1]);
        Assert.Equal(deadlines[0], deadlines[2]);
    }

    [Fact]
    public void Criterion_187_6_Lockpicks_town_jail_half_quarter_and_sea_capture_20_40_time_13_26_odds()
    {
        // 1. Town jail lockpick timing: Tier 0 blocked, Tier 1 = half term (14d), Tier 2 = quarter term (7d).
        foreach (var (tier, expectedDays) in new[] { (0, (int?)null), (1, 14), (2, 7) })
        {
            var c = NationTests.Start(19);
            Assert.True(NationTests.Call(c, "havana").Done);
            Assert.True(c.LeavePort().Done);
            c.State.Standing[Nation.Spain] = -90;
            if (tier > 0) c.State.Equipment[Gear.Lockpicks] = tier;
            for (var attempt = 0; attempt < 20 && c.ArrestAshore is null; attempt++)
            {
                c.EnterUnderCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None);
                if (c.CoverPort is not null) Assert.True(c.LeaveCover().Done);
            }
            Assert.NotNull(c.ArrestAshore);
            Assert.Equal(28, c.ArrestAshore!.JailDays);
            Assert.Equal(expectedDays, c.LockpickDays);
            var dayBefore = c.Day;
            var purseBefore = c.Purse;
            var pick = c.ResolveArrest(ArrestChoice.PickLock);
            if (tier == 0)
            {
                Assert.False(pick.Done);
            }
            else
            {
                Assert.True(pick.Done);
                Assert.Equal(expectedDays!.Value, c.Day - dayBefore, 6);
                Assert.Equal(purseBefore, c.Purse);
            }
        }

        // 2. Sea capture: retained Lockpicks reduce time by 20%/40% and raise escape odds by +13/+26 pts.
        double[] odds = new double[3];
        double[] tryDays = new double[3];
        for (var tier = 0; tier <= 2; tier++)
        {
            var c = new Career(GameData.Rules, 7, difficulty: Difficulty.Landsman);
            Assert.True(c.LeavePort().Done);
            if (tier > 0) c.State.Equipment[Gear.Lockpicks] = tier;
            var warship = c.State.Vessels.First(v => v is { Trade: Trade.Warship, Nation: Nation.Spain });
            var ship = BringNear(c, warship, new Vec2(300, -300), new Vec2(80, 0));
            c.Defeated(ship, sunk: false);
            var escape = c.Scene!.Now!.Choices.Single(o => o.Key == "escape");
            odds[tier] = escape.Chance!.Value;
            tryDays[tier] = Math.Ceiling(c.Rules.Data.Loss.TryDays * (1 - 0.20 * tier));
            Assert.Contains($"{tryDays[tier]:0} days", escape.Detail);
        }
        Assert.Equal(0.13, odds[1] - odds[0], 6);
        Assert.Equal(0.26, odds[2] - odds[0], 6);
        Assert.Equal(48, tryDays[1]);
        Assert.Equal(36, tryDays[2]);
    }

    [Fact]
    public void Criterion_187_7_Signal_mirror_and_flare_marooning_odds_time_and_prior_loss_removal()
    {
        double[] odds = new double[3];
        double[] tryDays = new double[3];
        for (var tier = 0; tier <= 2; tier++)
        {
            var c = new Career(GameData.Rules, 7, difficulty: Difficulty.Landsman);
            Assert.True(c.LeavePort().Done);
            if (tier > 0) c.State.Equipment[Gear.Signal] = tier;
            var warship = c.State.Vessels.First(v => v is { Trade: Trade.Warship, Nation: Nation.Spain });
            var ship = BringNear(c, warship, new Vec2(300, -300), new Vec2(80, 0));
            c.Defeated(ship, sunk: true); // marooned
            var fire = c.Scene!.Now!.Choices.Single(o => o.Key == "fire");
            odds[tier] = fire.Chance!.Value;
            tryDays[tier] = Math.Ceiling(c.Rules.Data.Loss.TryDays * (1 - 0.20 * tier));
            Assert.Contains($"{tryDays[tier]:0} days", fire.Detail);
        }
        Assert.Equal(0.13, odds[1] - odds[0], 6);
        Assert.Equal(0.26, odds[2] - odds[0], 6);
        Assert.Equal(48, tryDays[1]);
        Assert.Equal(36, tryDays[2]);

        // Prior loss on Terror removes benefit and falls back to ordinary fire prompt.
        bool sawLost = false;
        for (ulong seed = 1; seed <= 40 && !sawLost; seed++)
        {
            var c = new Career(GameData.Rules, seed, difficulty: Difficulty.Terror);
            Assert.True(c.LeavePort().Done);
            c.State.Equipment[Gear.Signal] = 2;
            var warship = c.State.Vessels.First(v => v is { Trade: Trade.Warship, Nation: Nation.Spain });
            var ship = BringNear(c, warship, new Vec2(300, -300), new Vec2(80, 0));
            c.Defeated(ship, sunk: true);
            if (c.Tier(Gear.Signal) != 0) continue;
            sawLost = true;
            var step = c.Scene!.Now!;
            Assert.Contains("Lost before this chance to escape", step.Story);
            Assert.Contains("Signal flare", step.Story);
            var fire = step.Choices.Single(o => o.Key == "fire");
            Assert.Equal("Keep a fire burning", fire.Label);
            Assert.Contains($"{c.Rules.Data.Loss.TryDays:0} days", fire.Detail);
        }
        Assert.True(sawLost, "Expected a Terror seed where Signal flare is lost prior to marooning.");
    }
}
