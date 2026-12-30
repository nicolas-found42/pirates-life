using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

internal static partial class Program
{
    private static void CareerActionEncounters()
    {
        GrappleCondition();
        SocialDispute();
        CoverTreasure();
        FencingControls();
    }

    private static void GrappleCondition()
    {
        bool Surprise(double hour)
        {
            var career = new Career(GameData.Rules, 7);
            if (career.State.InPort is not null) Require(career.LeavePort());
            career.State.Peace = double.MaxValue;
            var vessel = career.State.Vessels.First(v => v is { Trade: Trade.Merchant, Nation: Nation.England });
            MakeNearby(career, vessel, new Vec2(-10472, -360), "nevis");
            var foe = career.World.Find(vessel.Ship)!;
            foe.Fit(crew: 80);
            career.Step(new Command.SetHour(hour));
            career.Step(new Command.CutClock(true), new Command.Engage(foe.Id, WithGunfire: false));
            foe.MoveTo(career.Player.Position + new Vec2(1, 0), career.Player.Heading, 0);
            career.Step();
            if (career.Scene is not Boarding board)
                throw new InvalidOperationException(
                    $"No offensive boarding at {hour}: scene {career.Scene?.GetType().Name ?? "none"}, prize {career.Spoils?.Name ?? "none"}, " +
                    $"engagement {career.World.Engagement is not null}, gap {(foe.Position - career.Player.Position).Length:F2}, " +
                    $"goal {career.World.Captains.FirstOrDefault(c => c.Ship == foe)?.Goal}, " +
                    $"events {string.Join(", ", career.World.Events.Select(e => e.GetType().Name))}.");

            return Choice(board, "surprise").Closed is null;
        }

        Control(146, "career-grapple.darkness-opens-surprise", new[] { Surprise(.5), Surprise(.94) }, new[] { false, true },
            "Actual Career sea contact in controlled daylight and darkness. Lighting itself, storm effects and PC stage art are outside this check.");
    }

    private static void SocialDispute()
    {
        var career = AtTown();
        var contact = career.Rules.Data.Partners.First();
        Enter(career, contact.Port);
        career.State.Partners.Add(new Partner
        {
            Id = contact.Id, Relationship = Relationship.Courtship, Memory = contact.Preference, Favour = true, Gift = true,
            LetterPort = contact.Correspondent, LetterRead = true, CrisisStarts = career.Day,
        });
        var choices = career.PartnerChoices(contact).Where(option => option.Key.StartsWith("dispute-", StringComparison.Ordinal)).ToArray();
        var notice = "Real contact dispute choice at home port after reading the letter and reaching its crisis date; PC in audit 86862d1 ACN-147.";
        Control(147, "dispute.clerk-offers-three-resolutions", choices.Length, 3, notice);
        var heat = career.State.Ports[contact.Port].Heat;
        Require(career.ChoosePartner(contact, "dispute-face"));
        Measure(147, "dispute.challenge-enters-duel", career.Scene is FaceOff, true, false, notice);
        Control(147, "dispute.challenge-recorded-and-heats-port", career.PartnerRecord(contact)?.DisputeHeard == true &&
            career.State.Ports[contact.Port].Heat - heat == 8, true, notice);

        career = AtTown();
        Enter(career, Target);
        var town = career.State.Ports[Target];
        town.Men = 40;
        town.Heat = 5;
        var below = career.GuardInterceptsTavern;
        town.Heat = 6;
        var at = career.GuardInterceptsTavern;
        career.State.Renown.Word = 54;
        var heard = career.SettleTavernGuard("testimony").Done;
        var guards = "Real tavern-watch campaign response, seeded willing recruits and heat boundary; no rendered tavern animation measured.";
        Control(148, "tavern.guard-intercept-heat-and-testimony", !below && at && !heard && town.Heat == 8 &&
            !career.GuardInterceptsTavern && career.Scene is null, true, guards);
    }

    private static void CoverTreasure()
    {
        var career = new Career(GameData.Rules, 7);
        var chart = career.State.Treasures.First();
        var mark = career.Rules.Chart.Aim(chart.Mark);
        Require(career.MatchTreasure(chart, chart.Mark));
        Require(career.LeavePort());
        career.Player.MoveTo(mark, 0, 0);
        var onMark = career.AtTreasure(chart);
        career.Player.MoveTo(mark + new Vec2(90.1, 0), 0, 0);
        Control(30, "treasure.ship-position-controls-expedition", onMark && !career.AtTreasure(chart) &&
            career.ExpeditionRoutes(chart).Count == 0, true,
            "Matched starting chart, actual ship position at aim and 90.1 m beyond; no beach walking or PC chest logic assumed.");
    }

    private static void FencingControls()
    {
        var situation = new FaceOffSituation(Grapple.Name, FaceOffTemperament.Proud, true, 0);
        foreach (var (finding, strike) in new[] { (85, "chop"), (86, "slash"), (87, "thrust"), (91, "taunt") })
        {
            var scene = new FaceOff(situation, 7);
            Measure(finding, $"faceoff.control-{strike}", Accepted(scene, strike), true, null,
                DuelEvidence + " Semantic action sent to live FaceOff dispatcher. PC action availability is documented; keyboard timing and reach are unmeasured.");
        }

        foreach (var (finding, guard) in new[] { (88, "duck"), (89, "jump"), (90, "parry") })
        {
            var scene = Committed(situation: Grapple with { Preparation = BoardingPreparation.Guarded });
            scene.Choose("exchange");
            Measure(finding, $"rail.control-{guard}", Accepted(scene, guard), true, null,
                Deck + " Semantic action sent to the active rail response dispatcher; the PC documented move availability is the comparison.");
        }
    }

    private static bool Accepted(IScene scene, string action)
    {
        try { scene.Choose(action); }
        catch (ArgumentException) { return false; }
        return true;
    }
}
