using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

internal static partial class Program
{
    private const string Shore = "On The Account Baracoa campaign actions from a synthetic career; PC evidence from 86862d1 ACN shore and infiltration rows.";
    private const string Social = "Career social rehearsal entry and resolved state with a synthetic contact at home; the Godot prompt, animation and timing layer is outside this probe.";

    private static ShoreWalk GateWalk(Career career) =>
        Enumerable.Range(-4, 9).Select(i => career.SendScouts(i * 13))
            .FirstOrDefault(walk => walk is not null && career.ShoreTownTarget(walk) == Target)
        ?? throw new InvalidOperationException("Baracoa fixture cannot reach the landward gate.");

    private static CoverPlan Cover(Career career, ShoreCover guise, ShoreWatch watch, ShoreBribe bribe = ShoreBribe.None,
        ShorePassage passage = ShorePassage.Quay) => career.PlanCover(guise, watch, bribe, passage)
        ?? throw new InvalidOperationException("Baracoa fixture did not offer covert entry.");

    private static Career CoverOutcome(ShoreCover guise, ShoreWatch watch, bool caught, int disguise = 0)
    {
        for (ulong seed = 1; seed <= 80; seed++)
        {
            var career = AtTown(seed: seed, hostile: true);
            if (disguise > 0) career.State.Equipment[Gear.Disguise] = disguise;
            career.EnterUnderCover(guise, watch, ShoreBribe.None);
            if (caught && career.ArrestAshore is not null || !caught && career.CoverPort == Target) return career;
        }
        throw new InvalidOperationException("No covert outcome of the requested type in fixed seeds 1–80.");
    }

    private static void ShoreApproaches()
    {
        var scouts = AtTown();
        var walked = GateWalk(scouts);
        var safeStep = Enumerable.Range(0, 8).Select(i => scouts.ShoreStep(walked, i * 45))
            .First(at => scouts.CannotWalkAshore(walked, at) is null);
        var length = (walked.Party - safeStep).Length;
        Require(scouts.WalkAshore(walked, safeStep));
        Control(25, "walk.discrete-order-distance", length, 32, Shore, 1e-8);
        var pos = walked.Party;
        var blocked = !scouts.WalkAshore(walked, walked.Beach + new Vec2(451, 0)).Done;
        Control(27, "walk.out-of-range-leaves-position", blocked && walked.Party == pos, true, Shore);
        Require(scouts.ReturnScouts(walked));
        Control(27, "walk.returns-to-same-ship", scouts.Player.Position == walked.Ship && !scouts.ReturnScouts(walked).Done, true, Shore);

        scouts = AtTown();
        var beach = GateWalk(scouts).Beach;
        var launch = Enumerable.Range(-4, 9).Select(i => i * 13).First(i => scouts.ShoreBeach(i) == beach);
        scouts.Player.Fit(crew: 10);
        var ten = scouts.SendScouts(launch) is not null;
        scouts.Player.Fit(crew: 13);
        var thirteen = scouts.SendScouts(launch) is not null;
        scouts.Player.Fit(crew: 14);
        var fourteen = scouts.SendScouts(launch) is not null;
        Measure(26, "walk.sloop-crew-threshold", new[] { ten, thirteen, fourteen }, new[] { true, true, true }, new[] { false, false, true }, Shore);

        foreach (var (defenders, expected) in new[] { (12, "The keeper at the gate"), (13, "Take the walls") })
        {
            var career = AtTown(defenders, 35);
            var route = GateWalk(career);
            var before = career.Day;
            Require(career.MarchOnTown(route, Target));
            Control(4, $"march.gate-{defenders}", career.Scene!.Now!.Heading, expected, Shore);
            Measure(4, $"march.garrison-{defenders}-has-shortcut", career.Scene.Now.Heading == "The keeper at the gate",
                true, defenders == 12, Shore + " PC small garrison dispatch includes both headcounts via its tier threshold.");
            if (defenders != 13) continue;
            Control(5, "march.additional-hours", (career.Day - before - route.TimeAshore) * 24, 6, Shore, 1e-8);
            Control(5, "march.bypasses-intact-battery", career.Bombarding is null && career.State.Ports[Target].Fort == 35, true, Shore);
            var silent = AtTown(defenders);
            Require(silent.MarchOnTown(GateWalk(silent), Target));
            Control(5, "march.intact-battery-reduces-odds", Chance(career.Scene, "walls-13") < Chance(silent.Scene!, "walls-13"), true, Shore);
            Control(3, "march.friendly-gate-enters-assault-instead-of-services",
                career.State.InPort is null && career.Scene.Now.Heading == "Take the walls", true, Shore);
        }

        CoverCrossings();
        Rehearsal();
    }

    private static void CoverCrossings()
    {
        var career = AtTown(hostile: true);
        var day = Cover(career, ShoreCover.Merchant, ShoreWatch.Daylight);
        var night = Cover(career, ShoreCover.Merchant, ShoreWatch.Night);
        double Difference(ShoreCover guise) => Cover(career, guise, ShoreWatch.Daylight).Exposure - Cover(career, guise, ShoreWatch.Night).Exposure;
        Control(114, "cover.guise-watch-risk-deltas", new[] { Difference(ShoreCover.Merchant), Difference(ShoreCover.Fisherman), Difference(ShoreCover.Envoy) }.Select(n => Math.Round(n, 2)).ToArray(),
            new[] { .17, .04, -.17 }, Shore);
        Control(114, "cover.day-and-night-hours", new[] { day.Delay * 24, night.Delay * 24 }, new[] { 6, 12 }, Shore);
        var dayLane = Cover(career, ShoreCover.Merchant, ShoreWatch.Daylight, passage: ShorePassage.BackLane);
        var nightLane = Cover(career, ShoreCover.Merchant, ShoreWatch.Night, passage: ShorePassage.BackLane);
        Control(101, "cover.back-lane-risk-and-hours", new[] { day.Exposure - dayLane.Exposure, night.Exposure - nightLane.Exposure,
            (dayLane.Delay - day.Delay) * 24, (nightLane.Delay - night.Delay) * 24 }.Select(n => Math.Round(n, 2)).ToArray(),
            new[] { .06, .11, 6, 6 }, Shore);
        var discreet = Cover(career, ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.Discreet);
        var generous = Cover(career, ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.Generous);
        career.State.Equipment[Gear.Disguise] = 2;
        var disguised = Cover(career, ShoreCover.Merchant, ShoreWatch.Daylight);
        Control(115, "cover.bribe-and-disguise-reductions", new[] { day.Exposure - discreet.Exposure, day.Exposure - generous.Exposure, day.Exposure - disguised.Exposure }.Select(n => Math.Round(n, 2)).ToArray(),
            new[] { .09, .19, .14 }, Shore);
        var cash = career.Purse;
        career.EnterUnderCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.Generous);
        Control(115, "cover.commit-charges-up-front", cash - career.Purse, 120, Shore);

        var watches = new[] { 0, 60, 6_000 }.Select(garrison => Cover(AtTown(garrison, hostile: true), ShoreCover.Merchant, ShoreWatch.Daylight).Exposure).ToArray();
        Control(100, "cover.garrison-exposure-and-cap", new[] { watches[1] - watches[0], watches[2] - watches[0] }.Select(n => Math.Round(n, 2)).ToArray(), new[] { .01, .24 }, Shore);

        var caught = CoverOutcome(ShoreCover.Envoy, ShoreWatch.Night, true);
        var entered = CoverOutcome(ShoreCover.Envoy, ShoreWatch.Night, false);
        Control(105, "cover.commit-and-discovery-inspection", new[] { entered.State.Ports[Target].Inspection, caught.State.Ports[Target].Inspection },
            new[] { 2, 5 }, Shore);
        Measure(107, "cover.discovery-instantly-arrests", caught.ArrestAshore is not null && caught.CoverPort is null,
            false, true, Shore + " PC separates a detection pulse from close capture.");
        Control(111, "cover.envoy-governor-only", entered.CanVisitUnderCover(Giver.Governor) && !entered.CanVisitUnderCover(Giver.Tavern)
            && entered.AskCoverNews().Done && !entered.AskCoverNews().Done, true, Shore);
        var fisherman = CoverOutcome(ShoreCover.Fisherman, ShoreWatch.Daylight, false);
        Control(112, "cover.fisherman-tavern-and-contacts", fisherman.CanVisitUnderCover(Giver.Tavern) && !fisherman.CanVisitUnderCover(Giver.Governor)
            && fisherman.CanVisitContactsUnderCover && fisherman.AskCoverTavernNews().Done && !fisherman.AskCoverTavernNews().Done,
            true, Shore);
        var ret = fisherman.LeaveCover();
        Measure(113, "cover.exit-requires-physical-walk", !ret.Done || !fisherman.AtSea, true, false, Shore);
        Control(113, "cover.exit-settles-once", ret.Done && fisherman.CanSave && !fisherman.LeaveCover().Done, true, Shore);

        var merchant = CoverOutcome(ShoreCover.Merchant, ShoreWatch.Daylight, false);
        var betterPapers = CoverOutcome(ShoreCover.Merchant, ShoreWatch.Daylight, false, disguise: 2);
        var merchantPrice = merchant.QuoteCoverProvisions()!.Cost;
        var betterPrice = betterPapers.QuoteCoverProvisions()!.Cost;
        var cargo = merchant.Company.Cargo[Good.Provisions];
        for (var i = 0; i < 3; i++) Require(merchant.BuyCoverProvisions());
        Control(116, "cover.provisions-limit-and-disguise-price", !merchant.BuyCoverProvisions().Done
            && merchant.Company.Cargo[Good.Provisions] == cargo + 3 && betterPrice < merchantPrice, true, Shore);

        var other = CoverOutcome(ShoreCover.Fisherman, ShoreWatch.Night, true);
        var escapeDay = CoverOutcome(ShoreCover.Envoy, ShoreWatch.Daylight, true);
        Control(117, "arrest.quay-delay-and-guise-chances", new[] { escapeDay.EscapeChance(EscapePassage.Quay),
            caught.EscapeChance(EscapePassage.Quay), other.EscapeChance(EscapePassage.Quay), caught.EscapeChance(EscapePassage.WaitForRelief) }
            .Select(n => Math.Round(n, 2)).ToArray(), new[] { .28, .50, .70, .64 }, Shore);
        var before = caught.Day;
        var result = caught.ResolveArrest(ArrestChoice.Run, EscapePassage.WaitForRelief);
        Control(117, "arrest.delay-and-one-attempt", Math.Abs(caught.Day - before - .25) < 1e-8 &&
            (result.Done ? caught.AtSea && caught.ArrestAshore is null :
                caught.ArrestAshore?.TriedToRun == true && caught.WoundDays > 0 && !caught.ResolveArrest(ArrestChoice.Run).Done), true, Shore);
    }

    private static void Rehearsal()
    {
        var career = AtTown();
        var contact = career.Rules.Data.Partners.First();
        AtHarbour(career, contact.Port);
        Require(career.EnterPort());
        var stranger = career.CanRehearseWith(contact);
        career.State.Partners.Add(new Partner { Id = contact.Id, Relationship = Relationship.Confidant, Memory = contact.Preference });
        var invited = career.CanRehearseWith(contact);
        var start = career.Day;
        Require(career.FinishSocialRehearsal(contact, false));
        var noReport = career.Knows(contact.Correspondent)?.Source != contact.Name;
        var firstHours = (career.Day - start) * 24;
        start = career.Day;
        Require(career.FinishSocialRehearsal(contact, true));
        Control(121, "rehearsal.eligibility-and-relationship", !stranger && invited && career.PartnerStatus(contact) == Relationship.Confidant, true, Social);
        Control(121, "rehearsal.time-both-outcomes", new[] { firstHours, (career.Day - start) * 24 }, new[] { 6.0, 6.0 }, Social);
        Control(134, "rehearsal.only-success-yields-contact-report", noReport && career.Knows(contact.Correspondent)?.Source == contact.Name, true, Social);
        AtHarbour(career, Target);
        Control(121, "rehearsal.offsite-cannot-finish", !career.CanRehearseWith(contact) && !career.FinishSocialRehearsal(contact, true).Done, true, Social);
    }
}
